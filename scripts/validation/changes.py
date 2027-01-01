"""Local translation maintenance against a reviewed u8Edit commit. Never edits the sources."""
import argparse
from collections import Counter
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET

from application import COUNTS, RULES, TAGS
from checks import ROOT, REFERENCE, read_json, require, unique

OUTPUT = ROOT / "bin/Validation"
SOURCES = ("localization/locales.xml", "localization/strings", "docs/help", "PRIVACY.md",
           "publication/locales", "publication/privacy", "publication/releases",
           "publication/policy-text.json", "publication/platforms",
           "publication/product.json", "publication/history/github", "publication/store-fields.csv")
POLICY = {"processing": (0, 1, 2, 3), "files": (2, 3, 4), "preview": (2, 5),
          "preferences": (6, 7, 8), "control": (6, 8, 9), "services": (10, 11, 12)}


def git(*args, data=None):
    result = subprocess.run(["git", "--no-lazy-fetch", *args], cwd=ROOT, input=data, capture_output=True,
                            env=dict(os.environ, GIT_TERMINAL_PROMPT="0", GIT_NO_LAZY_FETCH="1"))
    require(result.returncode == 0, "Cannot read the local Git baseline. Check the revision and available objects.")
    return result.stdout


def revision(name):
    return git("rev-parse", "--verify", "--end-of-options", name + "^{commit}").decode("ascii").strip()


def archived(commit):
    # Batch read only text blobs. No checkout, filters, network or change to the user's index.
    tree = git("ls-tree", "-rz", commit, "--", *SOURCES)
    paths, hashes = [], []
    for row in tree.split(b"\0"):
        if row:
            metadata, name = row.split(b"\t", 1)
            mode, kind, oid = metadata.split()
            require(kind == b"blob" and mode.startswith(b"100"), "Expected regular source files")
            paths.append(name.decode("utf-8"))
            hashes.append(oid)
    blobs = io.BytesIO(git("cat-file", "--batch", data=b"\n".join(hashes) + b"\n"))
    files = {}
    for path, oid in zip(paths, hashes):
        head = blobs.readline().split()
        require(len(head) == 3 and head[:2] == [oid, b"blob"], "Missing local blob for " + path)
        files[path] = blobs.read(int(head[2])).decode("utf-8-sig").replace("\r\n", "\n")
        require(blobs.read(1) == b"\n", "Incomplete baseline for " + path)
    return files


def working():
    files = {}
    for name in SOURCES:
        path = ROOT / name
        for file in path.glob("*") if path.is_dir() else [path]:
            if file.is_file():
                require(not file.is_symlink() and file.resolve().is_relative_to(ROOT), "Expected local sources")
                files[file.relative_to(ROOT).as_posix()] = file.read_text(encoding="utf-8-sig")
    return files


def xml(raw):
    require("<!DOCTYPE" not in raw, "DOCTYPE not supported")
    return ET.fromstring(raw)


def flatten(prefix, data):
    if isinstance(data, dict):
        for key, value in data.items():
            yield from flatten(prefix + "." + key, value)
    elif isinstance(data, list):
        for i, value in enumerate(data, 1):
            yield from flatten(prefix + "." + str(i), value)
    else:
        require(isinstance(data, str), "Expected text in " + prefix)
        yield prefix, data


def catalog(raw, reference):
    entries = unique((e.attrib["name"], e) for e in xml(raw).findall("data"))
    values = {}
    for key, element in entries.items():
        value = element.findtext("value") or ""
        if reference and element.findtext("comment"):
            value = dict(text=value, context=element.findtext("comment"))
        base, _, suffix = key.rpartition(".")
        if base in COUNTS:
            values.setdefault("ui." + base, {})[suffix] = value
        else:
            values["ui." + key] = value
    return values


def policy(raw):
    # The English policy and the six adapted paragraphs have different structures.
    parts = raw.strip().split("\n\n")
    if len(parts) != 13 or [i for i, part in enumerate(parts) if part.startswith("#")] != [0, 2, 6, 10]:
        return {"privacy." + key: raw for key in POLICY}
    return {"privacy." + key: "\n\n".join(parts[i] for i in indices) for key, indices in POLICY.items()}


def inventory(files):
    registry = xml(files["localization/locales.xml"])
    require(registry.get("reference") == REFERENCE, "Expected the u8Edit en-US registry")
    tags = unique((e.attrib["tag"], e.attrib) for e in registry)
    require(REFERENCE in tags, "Missing en-US")
    result = {tag: {} for tag in tags}
    shared = {"registry." + tag: attrs for tag, attrs in tags.items()}
    for path, raw in files.items():
        tag = Path(path).stem
        if path == "PRIVACY.md":
            result[REFERENCE].update(policy(raw))
        elif path == "publication/store-fields.csv":
            shared["store.fields"] = raw
        elif path.startswith("publication/history/github/") and path.endswith(".md"):
            shared["original." + tag.removeprefix("v")] = raw.rstrip("\n")
        elif path.startswith("localization/strings/") and path.endswith(".resx"):
            result.setdefault(tag, {}).update(catalog(raw, tag == REFERENCE))
        elif path.startswith("docs/help/") and path.endswith(".md"):
            result.setdefault(tag, {}).update({f"guide.{i}": part for i, part in
                                               enumerate(raw.rstrip("\n").split("\n\n"))})
        elif path.endswith(".json"):
            data = json.loads(raw, object_pairs_hook=unique)
            if path == "publication/policy-text.json":
                for locale, headings in data.items():
                    result.setdefault(locale, {}).update(unique(flatten("privacy.web", headings)))
            elif path.startswith("publication/platforms/"):
                shared.update(dict(flatten("store." + tag, data)))
            elif path == "publication/product.json":
                shared.update(dict(flatten("product", data)))
            elif path == "publication/releases/unreleased.json":
                for locale, draft in data.items():
                    result.setdefault(locale, {}).update(dict(flatten("draft", draft)))
            else:
                section = {"locales": "listing", "privacy": "privacy", "releases": "release"}[Path(path).parent.name]
                result.setdefault(tag, {}).update(unique(flatten(section, data)))
    require(any(k.startswith("ui.") for k in result[REFERENCE]), "Choose a revision with English resources")
    result["shared"] = shared
    return result


def destinations(key):
    if key.startswith("ui."):
        extra = {
            "ui.Explorer.EditWith": "Explorer, Store, site, privacy",
            "ui.Menu.File": "privacy", "ui.File.Recent": "privacy", "ui.File.ClearHistory": "privacy",
            "ui.Menu.Help": "privacy", "ui.Common.About": "privacy",
            "ui.Language.Menu": "site", "ui.Menu.View": "site", "ui.Common.Next": "site",
            "ui.Common.Previous": "site", "ui.Common.Close": "site",
        }
        return "app, check screenshots" + (", " + extra[key] if key in extra else "")
    if key.startswith("guide."):
        return "app, site" + (", MSIX" if key == "guide.1" else "")
    if key.startswith(("listing.web.", "privacy.", "draft.badge")):
        return "site"
    if key.startswith(("listing.keywords.", "store.")):
        return "Store"
    if key.startswith("listing."):
        return "Store, site"
    if key.startswith(("release.", "original.", "draft.note")):
        return "GitHub, site, Store notes"
    return "shared metadata, check affected outputs"


def incomplete(key, value, tag):
    if value is None or isinstance(value, str) and not value.strip():
        return True
    if key.removeprefix("ui.") in COUNTS and tag in TAGS:
        return not isinstance(value, dict) or any(
            incomplete("form", value.get(form), tag) for form in RULES[TAGS[tag]][1].split())
    return isinstance(value, dict) and "text" in value and not value["text"].strip()


def changes(before, after):
    """Treat plural families as single decisions. Never equate a changed translation with a reviewed one."""
    rows = []
    for tag in sorted(before.keys() | after.keys()):
        old, new = before.get(tag, {}), after.get(tag, {})
        ref = "shared" if tag == "shared" else REFERENCE
        previous, current = before[ref], after[ref]
        active = tag == "shared" or "registry." + tag in after["shared"]
        for key in sorted(previous.keys() | current.keys() | old.keys() | new.keys()):
            source, target = current.get(key), new.get(key)
            source_changed = source != previous.get(key)
            original = "original." + key.removeprefix("release.")
            history_changed = (key.startswith("release.") and
                               before["shared"].get(original) != after["shared"].get(original))
            if not active or source is None:
                if target is not None:
                    status = "obsolete"
                elif key in old:
                    status = "removed"
                else:
                    continue
            elif incomplete(key, target, tag):
                status = "missing"
            elif old.get(key) != target:
                status = "changed" if key in old else "added"
            elif source_changed or history_changed:
                status = "unchanged"
            else:
                continue
            row = dict(tag=tag, key=key, status=status, affects=destinations(key),
                       sourceBefore=previous.get(key), source=source, before=old.get(key), current=target)
            if history_changed:
                row["original"] = after["shared"].get(original)
            rows.append(row)
    return rows


def review(rows, path, decisions, note):
    # The file belongs to this base commit. Any new wording or context invalidates the decision.
    log = read_json(path) if path.exists() else {}
    requested = set(map(tuple, decisions))
    require(not requested or note.strip(), "Supply the rationale with --note")
    for row in rows:
        tag, key = row["tag"], row["key"]
        if row["status"] in ("missing", "obsolete"):
            continue
        if row["status"] == "removed" and tag not in (REFERENCE, "shared"):
            continue
        digest = hashlib.sha256(json.dumps(row, sort_keys=True).encode()).hexdigest()
        if (tag, key) in requested:
            requested.remove((tag, key))
            log.setdefault(tag, {})[key] = dict(digest=digest, note=note.strip())
        entry = log.get(tag, {}).get(key, {})
        if entry.get("digest") == digest and entry.get("note"):
            row["review"] = entry["note"]
    require(not requested, "Unknown, missing, obsolete or already removed translation: " + str(sorted(requested)))
    if decisions:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(log, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def pending(row):
    return "review" not in row and (row["status"] != "removed" or row["tag"] in (REFERENCE, "shared"))


def report(commit, rows, out):
    counts = Counter(row["status"] for row in rows)
    total = sum(map(pending, rows))
    summary = f"{len(rows)} affected units, {total} pending"
    print(summary)
    for name in sorted(counts):
        print(f"  {name}: {counts[name]}")
    out.mkdir(parents=True, exist_ok=True)
    data = dict(base=commit, pending=total, counts=counts, changes=rows)
    (out / "changes.json").write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    lines = ["# u8Edit · Translation changes", "", commit, "", summary, "",
             "Read changes.json for the old and current texts. Check the original context before recording a review.",
             "", "| Locale | Unit | Change | Review | Used by |", "| --- | --- | --- | --- | --- |"]
    for row in rows:
        state = "reviewed" if "review" in row else "pending" if pending(row) else "removed"
        lines.append(f'| {row["tag"]} | {row["key"]} | {row["status"]} | {state} | {row["affects"]} |')
    (out / "changes.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(out / "changes.md")
    return total


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("--base", required=True, help="fully reviewed local Git commit, tag or branch")
    parser.add_argument("--review", nargs=2, metavar=("LOCALE", "UNIT"), action="append", default=[],
                        help="record a completed linguistic review of this exact pair")
    parser.add_argument("--note", default="", help="reason for the recorded decision")
    parser.add_argument("--check", action="store_true", help="run strict technical checks and fail if reviews remain")
    args = parser.parse_args()
    commit = revision(args.base)
    rows = changes(inventory(archived(commit)), inventory(working()))
    review(rows, ROOT / "localization/reviews" / (commit + ".json"), args.review, args.note)
    remaining = report(commit, rows, OUTPUT)
    if args.check:
        import validate
        checks = validate.validate()
        validate.save(checks, OUTPUT)
        return int(bool(remaining or checks.errors or checks.warnings))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, TypeError, ET.ParseError, AttributeError) as error:
        sys.exit(f"Translation review failed: {error}")
