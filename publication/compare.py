"""Compare selected local artifacts with explicit snapshots, without network access."""
import csv
import hashlib
import json
from pathlib import Path
import re

import build
from read_published import STORE_ID, github_release


def digest(value):
    return hashlib.sha256(value.read_bytes() if isinstance(value, Path) else value).hexdigest()


def result(source):
    return dict(source=source, matched=0, differences=[], unverified=[], preserved=[])


def check(report, key, old, new):
    # Markdown files in Git conventionally have a terminal LF. Keep other whitespace significant.
    def normalized(text):
        return text.replace("\r\n", "\n").replace("\r", "\n").removesuffix("\n")
    if old is not None and normalized(old) == normalized(new):
        report["matched"] += 1
    else:
        report["differences"].append(dict(key=key, before=old, after=new))


def github(path, version):
    tag = "v" + (build.latest if build.is_preview(version) else version)
    snapshot = json.loads(build.read(path))
    data = github_release(snapshot, tag)
    report = result("GitHub · " + tag)
    if "retrieved" in snapshot:
        report["retrieved"] = snapshot["retrieved"]
    original = build.read(build.BASE / "history/github" / (tag + ".md"))
    check(report, tag + "/body", data["body"], original)
    if report["matched"]:
        report["original"] = original
    return report


def listing_columns(path):
    with (build.BASE / "store-fields.csv").open(newline="", encoding="utf-8-sig") as file:
        header, *schema = csv.reader(file)
    known = {row[0]: row[1:3] for row in schema}
    if path.suffix.lower() == ".json":
        data = json.loads(build.read(path))
        if data.get("product") != STORE_ID:
            raise ValueError("Expected a published Store snapshot for u8Edit")
        columns = data["listings"]
        if data.get("source") == "public":
            report = result("Microsoft Store · pages publiques")
            report["partial"] = True
        elif re.fullmatch("[0-9]+", data.get("submission", "")):
            report = result("Partner Center · " + data["submission"])
            report["preserved"].extend(code + "/platformOverrides" for code in data["overrides"])
        else:
            raise ValueError("Expected a Store submission or public listing snapshot")
        if "retrieved" in data:
            report["retrieved"] = data["retrieved"]
    else:
        report = result("Partner Center · CSV")
        with path.open(newline="", encoding="utf-8-sig") as file:
            rows = csv.reader(file, strict=True)
            names = next(rows, [])
            if names[:4] != header or len(names) <= 4 or len(set(names)) != len(names):
                raise ValueError("Invalid Store CSV header")
            columns = {code: {} for code in names[4:]}
            seen = set()
            for row in rows:
                # Partner Center separates field groups with rows of empty cells.
                if len(row) == len(names) and not any(row):
                    continue
                if len(row) != len(names) or not row[0] or row[0] in seen:
                    raise ValueError("Invalid or duplicate Store CSV row")
                field = row[0]
                seen.add(field)
                if field not in known:
                    report["preserved"].append(field)
                    continue
                if row[1:3] != known[field]:
                    raise ValueError("Unexpected Store field ID or type for " + field)
                if row[2] == "Text":
                    for code, value in zip(names[4:], row[4:]):
                        columns[code][field] = value or row[3]
            if not set(known).intersection(seen):
                raise ValueError("No matching Store fields")
    if not columns or len({code.lower() for code in columns}) != len(columns):
        raise ValueError("Missing or repeated Store languages")
    for code, fields in columns.items():
        if not re.fullmatch(r"[a-zA-Z]{2,3}(?:-[a-zA-Z0-9]{2,8})*", code):
            raise ValueError("Invalid Store language code")
        if not isinstance(fields, dict) or not all(isinstance(s, str) for s in fields.values()):
            raise ValueError("Invalid snapshot fields")
    return {code.lower(): fields for code, fields in columns.items()}, report


def store(path, records):
    columns, report = listing_columns(path)
    for tag, record in records.items():
        if not record["store"]:
            report["unverified"].append(tag + "/Store")
            continue
        code = record["store"].lower()
        if code not in columns:
            if report.get("partial"):
                report["unverified"].append(code + "/Store")
            else:
                report["differences"].append(dict(key=code, before=None, after=tag))
            continue
        old = columns.pop(code)
        for field, text in record["fields"].items():
            key = code + "/" + field
            # A URL or filename cannot establish image equality. Never open paths from a CSV.
            if field not in old or re.fullmatch(r"DesktopScreenshot\d+|StoreLogo300x300", field):
                report["unverified"].append(key)
                continue
            check(report, key, old[field], text)
        report["preserved"].extend(code + "/" + k for k in sorted(old.keys() - record["fields"].keys()))
    report["preserved"].extend(sorted(columns))
    return report


def site(directory, files):
    root = directory.resolve(strict=True)
    if not root.is_dir():
        raise ValueError("Expected a local site directory")
    report = result("Site · SHA-256")
    for key, value in files.items():
        if not key.startswith("site/"):
            continue
        path = (root / key[5:]).resolve()
        if not path.is_relative_to(root):
            raise ValueError("Site reference points outside its directory")
        check(report, key, digest(path) if path.is_file() else None, digest(value))
    return report
