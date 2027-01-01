"""Run from any directory with Python 3.10+ and the standard library."""
import argparse
from datetime import datetime, timezone
import json

from application import TAGS, LOCALE_FILE, application, registry
from checks import ROOT, Report
from listings import publication

OUTPUT = ROOT / "bin/Validation"


def diagnostics(entries):
    for entry in entries:
        text = " · ".join(str(entry[key]) for key in ("tag", "area", "issue") if entry[key])
        yield text.encode("utf-8", "backslashreplace").decode("utf-8")


def save(report, output):
    output.mkdir(parents=True, exist_ok=True)
    created = datetime.now(timezone.utc).isoformat(timespec="seconds")
    # Keep diagnostics printable even for malformed JSON containing a lone surrogate.
    data = {"created": created, "errors": report.errors, "warnings": report.warnings, "locales": report.rows}
    (output / "report.json").write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    totals = (f"{len(report.rows)} locales checked, {sum(r.get('strings', 0) for r in report.rows.values())} strings, "
              f"{sum(r.get('screenshots', 0) for r in report.rows.values())} screenshots")
    lines = ["# u8Edit · Offline validation", "", created, "", totals, "",
             "Source checks only. Run the .NET tests for executable resources and fallback. "
             "External destinations are checked locally without connecting.", ""]
    print(totals)
    for name, entries in [("Blocking errors", report.errors), ("Warnings", report.warnings)]:
        print(f"{name} ({len(entries)})")
        lines.extend([f"## {name} ({len(entries)})", ""])
        for i, issue in enumerate(diagnostics(entries)):
            if i < 10:
                print("  " + issue)
            lines.append("- " + issue.replace("<", "&lt;").replace("\n", " "))
        lines.extend([""] if entries else ["None", ""])
    lines.extend(["## Coverage", "",
                  "Counts show readable source entries or generated fields. See errors above for failures. "
                  "A dash means a check could not complete. The Store column shows confirmed mappings "
                  "in the project inventory or their documented exceptions.", "",
                  "| Locale | UI | Help | Fields | Store | PNG | Site | Privacy | Versions | Draft | Errors | Warnings |",
                  "| --- | ---: | --- | ---: | --- | ---: | --- | --- | ---: | --- | ---: | ---: |"])
    for tag, row in report.rows.items():
        values = [tag]
        for key in ("strings", "guide", "fields", "store", "screenshots", "page", "privacy", "versions", "draft"):
            value = row.get(key, "—")
            values.append("OK" if value is True else "None" if key == "draft" and value is False else str(value))
        values.extend(str(sum(e["tag"] == tag for e in items)) for items in (report.errors, report.warnings))
        lines.append("| " + " | ".join(values) + " |")
    (output / "report.md").write_text("\n".join(lines) + "\n", encoding="utf-8", errors="backslashreplace")
    print(output / "report.md")


def validate():
    report = Report()
    report.rows = {tag: {} for tag in sorted(TAGS)}
    locales = catalogs = {}
    with report.inspect(LOCALE_FILE.relative_to(ROOT)):
        locales = registry(report)
    with report.inspect("application"):
        catalogs = application(report)
    with report.inspect("publication"):
        publication(report, catalogs, locales)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--strict", action="store_true", help="also fail on warnings")
    args = parser.parse_args()
    result = validate()
    save(result, OUTPUT)
    raise SystemExit(1 if result.errors or (args.strict and result.warnings) else 0)
