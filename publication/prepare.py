"""Plan or export selected u8Edit listings locally. Does not connect to any service."""
import argparse
import csv
from datetime import datetime, timezone
import json
from pathlib import Path
import re
import sys
import tempfile
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
BASE = Path(__file__).resolve().parent
sys.path.insert(0, str(BASE.parent / "scripts/validation"))
import validate

PLATFORMS = ("store", "github", "site")


def arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("mode", choices=["plan", "export"], help="plan never writes files")
    parser.add_argument("--platform", required=True, choices=(*PLATFORMS, "all"))
    parser.add_argument("--version", required=True, help="current release, archive, candidate or unreleased draft")
    parser.add_argument("--locales", nargs="+", help="registry tags, e.g. en-US fr ar (default: all)")
    parser.add_argument("--name", help="new directory under bin/Publication/exports (export only)")
    parser.add_argument("--details", action="store_true", help="also print selected copy and differences")
    for platform in PLATFORMS:
        parser.add_argument("--" + platform + "-baseline", type=Path, help="local reference for " + platform)
    args = parser.parse_args(argv)
    args.platforms = PLATFORMS if args.platform == "all" else (args.platform,)
    args.references = {}
    for platform in PLATFORMS:
        path = getattr(args, platform + "_baseline")
        if path is not None:
            if platform not in args.platforms:
                parser.error("Reference outside selected platforms: " + platform)
            if path.drive.startswith("\\\\"):
                parser.error("Use a local snapshot")
            args.references[platform] = path
    if args.name is not None:
        if (args.mode != "export" or not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9_-]{0,63}", args.name)
                or re.fullmatch(r"(?i)con|prn|aux|nul|com\d|lpt\d", args.name)):
            parser.error("Use a new simple directory name with export only")
    return args


def selection(args, build):
    if not build.is_preview(args.version) and args.version not in build.versions:
        raise ValueError("Choose unreleased or " + ", ".join(filter(None, [build.candidate, *build.versions])))
    tags = args.locales or list(build.locales)
    if len(set(tags)) != len(tags) or any(t not in build.locales for t in tags):
        raise ValueError("Expected distinct registry tags from localization/locales.xml")
    return tags


def json_bytes(data):
    return (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode()


def plan(args, build):
    import compare
    import preview

    tags = selection(args, build)
    version = args.version
    content = ("current" if build.is_current(version) else "candidate" if version == build.candidate
               else "draft" if version == "unreleased" else "release-notes-only")
    files, records = build.generate(args.platforms, tags, version)
    if "github" in args.platforms:
        # GitHub has one release body per tag. Keep the archived original separate from the proposal.
        sections = [f'## {build.locales[tag]["name"]} ({tag})\n\n{row["note"]}' for tag, row in records.items()]
        files[f"github/{version}/release.md"] = ("\n\n".join(sections) + "\n").encode()
        if content in ("candidate", "current"):
            body = (f"# u8Edit {version}\n\nDownload **u8Edit.exe** to run the portable editor on Windows. "
                    "It requires .NET Framework 4.8. Markdown preview and export also require "
                    "the Microsoft Edge WebView2 Runtime.\n\n")
            files[f"github/{version}/release.md"] = body.encode() + files[f"github/{version}/release.md"]
        if not build.is_preview(version):
            files[f"github/{version}/original.md"] = build.BASE / "history/github" / f"v{version}.md"

    reports = dict.fromkeys(args.platforms)
    for platform, path in args.references.items():
        if platform == "store":
            reports[platform] = compare.store(path, records)
        elif platform == "github":
            reports[platform] = compare.github(path, version)
        else:
            reports[platform] = compare.site(path, files)
    if args.references:
        files["comparison.json"] = json_bytes(reports)
    files["index.html"] = preview.render(version, records, files, reports)
    files["manifest.json"] = json_bytes(dict(
        product=build.product["title"], version=version, platforms=args.platforms,
        content=content, latestPublished=build.latest,
        validatedLocales=len(build.locales), locales=tags,
        references={key: report["source"] if report else None for key, report in reports.items()},
        sha256={k: compare.digest(v) for k, v in sorted(files.items())}))
    return files, records, reports


def export(root, name, files, build):
    import compare

    destination = root / name
    if destination.exists() or destination.is_symlink():
        raise FileExistsError("Choose a new export name. Already exists: " + name)
    root.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=root) as work:
        stage = Path(work) / "preview"
        build.materialize(stage, files)
        # Detect a changed asset or incomplete copy before making the folder visible.
        for key, expected in json.loads(files["manifest.json"])["sha256"].items():
            if compare.digest(stage / key) != expected:
                raise ValueError("Export verification failed: " + key)
        stage.rename(destination)
    return destination


def main():
    args = arguments()
    report = validate.validate()
    if report.errors or report.warnings:
        for line in validate.diagnostics(report.errors + report.warnings):
            print(line, file=sys.stderr)
        raise ValueError("Strict validation failed. No export created.")
    import build

    files, records, comparisons = plan(args, build)
    print(f"{args.mode} · {args.platform} · {args.version} · {len(report.rows)} locales validated")
    if not build.is_preview(args.version) and not build.is_current(args.version):
        print("Historical selection: release notes only.")
    print(f"{len(files)} files · {len(records)} locales · " + ", ".join(records))
    if "store" in args.platforms:
        held = [tag for tag, record in records.items() if not record["store"]]
        print(f"Store columns: {len(records) - len(held)}. Manual only: " + (", ".join(held) or "—"))
    for platform, comparison in comparisons.items():
        if comparison is None:
            print(platform + ": no baseline, not compared")
        else:
            print(comparison["source"], "·", ", ".join(
                [f'{comparison["matched"]} matched'] +
                [f"{len(comparison[k])} {k}" for k in ("differences", "unverified", "preserved")]))
    if args.details:
        print(json_bytes(dict(locales=records, comparisons=comparisons)).decode())
    if args.mode == "export":
        now = datetime.now(timezone.utc)
        name = args.name or f"{args.platform}-{args.version.replace('.', '-')}-{now:%Y%m%dT%H%M%SZ}"
        print(export(build.OUTPUT / "exports", name, files, build) / "index.html")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, TypeError, AttributeError, OSError, csv.Error, ET.ParseError) as error:
        sys.exit(f"Preparation failed: {error}")
