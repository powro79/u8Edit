"""Offline release checks. Run with Python 3.10+ from any working directory."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import re
from xml.etree import ElementTree as ET
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
TABLE = "localization/publication.tsv"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def registry(root):
    folder = root / "localization"
    if (folder / "locales.xml").exists():
        locales = [node.attrib for node in ET.parse(folder / "locales.xml").getroot()]
        column = "editor"
    else:
        locales = json.loads(read(folder / "locales.json"))["locales"]
        column = "regional"
    rows = list(csv.DictReader(read(root / TABLE).splitlines(), delimiter="\t"))
    by_tag = {row["tag"]: row for row in rows}
    require(len(rows) == len(by_tag) == len(locales) == 53 and
            {item["tag"] for item in locales} == set(by_tag), "Locale set or duplicates")
    codes, strings = set(), {}
    for item in locales:
        tag = item["tag"]
        row = by_tag[tag]
        if column == "editor":
            code = "" if item.get("store") == "unlisted" else item.get("listing", tag)
            values = {e.attrib["name"]: e.findtext("value") for e in
                      ET.parse(folder / "strings" / (tag + ".resx")).iter("data")}
            strings[tag] = values
            pair = values["Language.Menu"], values["Menu.Help"]
        else:
            code = item.get("store") or ""
            values = json.loads(read(folder / "app" / (tag + ".json")))
            pair = values["Language"], values["Help"]
        require(pair == (row["language"], row["help"]), f"Glossary mismatch in {tag}")
        require(code.lower() == row[column] and bool(code) == (tag != "my"), f"Mapping for {tag}")
        if code:
            codes.add(code.lower())
    require(len(codes) == 52, "Duplicate or missing Store market")
    return codes, strings


def suite(directory):
    editors = []
    for name in ("0xEdit", "u8Edit", "center"):
        root = directory / name
        for file in (TABLE, "scripts/check-publication.py"):
            require(read(ROOT / file) == read(root / file), f"{name} differs in {file}")
        _, strings = registry(root)
        if strings:
            editors.append(strings)
    a, b = editors
    reference = "en-US"
    shared = {key for key, value in a[reference].items() if b[reference].get(key) == value}
    require(len(shared) >= 91, "Check missing or changed shared English commands")
    for tag in a:
        for key in shared:
            require(a[tag].get(key) == b[tag].get(key), f"Shared command {tag} {key}")
    print(f"Shared commands checked: {len(shared)} in {len(a)} locales")


def package(path, codes, portable):
    identity = ET.parse(ROOT / "store/AppxManifest.xml").find("{*}Identity")
    with ZipFile(path) as archive:
        manifest = ET.fromstring(archive.read("AppxManifest.xml"))
        actual = manifest.find("{*}Identity")
        for key in ("Name", "Publisher", "Version", "ProcessorArchitecture"):
            require(identity.get(key) == actual.get(key), f"MSIX identity {key}")
        langs = [r.get("Language").lower() for r in manifest.findall("{*}Resources/{*}Resource")
                 if r.get("Language")]
        require(len(langs) == len(codes) and set(langs) == codes, "MSIX languages")
        if portable:
            # The native utility has separate portable and Store targets.
            if (ROOT / "localization/locales.xml").exists():
                require(archive.read(portable.name) == portable.read_bytes(), "Portable executable differs")
            print("Portable SHA-256", hashlib.sha256(portable.read_bytes()).hexdigest())
        require(archive.testzip() is None, "MSIX CRC error")
        print("MSIX", actual.get("Version"), hashlib.sha256(path.read_bytes()).hexdigest())


def listings(path, codes):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        header, *rows = [r for r in csv.reader(stream) if r]
    tags = [s.lower() for s in header[4:]]
    require(header[0] == "Field" and len(tags) == len(codes) and set(tags) == codes,
            "Unexpected or duplicate Store columns")
    # Partner Center inserts unnamed separator rows between groups of fields.
    require(all(r[0] or not any(r[4:]) for r in rows), "Unnamed field with localized values")
    rows = [r for r in rows if r[0]]
    require(len({r[0] for r in rows}) == len(rows) and all(len(r) == len(header) for r in rows),
            "Repeated field or ragged CSV")
    return {tag: {r[0]: " ".join(r[i].split()) for r in rows if r[i].strip()}
            for i, tag in enumerate(tags, 4)}


def compare(expected, actual, codes):
    reference, result = listings(expected, codes), listings(actual, codes)
    errors = []
    for tag, fields in reference.items():
        remote = result[tag]
        for field in fields.keys() | remote.keys():
            if field.startswith("DesktopScreenshotCaption"):
                continue
            if re.fullmatch(r"DesktopScreenshot\d+|StoreLogo\d+x\d+", field):
                same = bool(fields.get(field)) and remote.get(field, "").startswith("https://")
            else:
                same = fields.get(field) == remote.get(field)
            if not same:
                errors.append(f"{tag}/{field}")
        # Reordering in Partner Center is harmless if the caption stays attached.
        def media(values):
            return {v: values.get(k.replace("Screenshot", "ScreenshotCaption"))
                    for k, v in values.items() if re.fullmatch(r"DesktopScreenshot\d+", k)}

        old, new = media(fields), media(remote)
        if len(new) != sum(bool(re.fullmatch(r"DesktopScreenshot\d+", k)) for k in remote):
            errors.append(f"{tag}/duplicate screenshot")
        if any(url not in new or new[url] != caption for url, caption in old.items()
               if url.startswith("https://")):
            errors.append(f"{tag}/existing image and caption")

        def captions(values):
            return sorted(v for k, v in values.items() if k.startswith("DesktopScreenshotCaption"))
        if captions(fields) != captions(remote):
            errors.append(f"{tag}/captions")
        for key in ("Title", "Description", "ReleaseNotes", "DesktopScreenshot1"):
            if not remote.get(key):
                errors.append(f"{tag}/missing {key}")
    require(not errors, f"{len(errors)} mismatches: {', '.join(sorted(errors)[:12])}")
    print(f"Store: {len(codes)} listings, text, caption sets and media references checked.")
    print("Inspect image contents and caption order separately.")


def batches(directory, codes):
    """Check prepared folders offline. Never open paths supplied by the CSV."""
    expected = listings(directory / "expected.csv", codes)
    seen = set()
    for path in sorted(directory.glob("*/listings.csv")):
        folder = path.parent
        with path.open(encoding="utf-8-sig", newline="") as stream:
            tags = {s.lower() for s in next(csv.reader(stream))[4:]}
        require(tags and tags <= codes and not tags & seen, f"Unexpected or repeated markets in {folder.name}")
        seen.update(tags)
        assets = set()
        for tag, fields in listings(path, tags).items():
            require(fields.keys() == expected[tag].keys(), f"Missing or extra fields in {tag}")
            for field, value in fields.items():
                source = expected[tag][field]
                if re.fullmatch(r"DesktopScreenshot\d+|StoreLogo\d+x\d+", field) and not source.startswith("https://"):
                    parts = value.replace("\\", "/").split("/")
                    require(len(parts) == 2 and parts[0] == folder.name and
                            parts[1].lower().endswith(".png"), f"Invalid local media in {tag}/{field}")
                    assets.add(parts[1])
                else:
                    require(value == source, f"Changed {tag}/{field} in {folder.name}")
        files = list(folder.iterdir())
        require(all(p.is_file() and not p.is_symlink() for p in files) and
                {p.name for p in files} == assets | {"listings.csv"}, f"Check files in {folder.name}")
        for image in files:
            if image.name in assets:
                with image.open("rb") as stream:
                    require(stream.read(8) == b"\x89PNG\r\n\x1a\n", f"Not a PNG: {image.name}")
    require(seen == codes, "Missing Store batches")
    print(f"Checked import folders for {len(seen)} markets")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--suite", type=Path, help="directory with the three sibling repositories")
    parser.add_argument("--msix", type=Path)
    parser.add_argument("--portable", type=Path)
    parser.add_argument("--batches", type=Path, help="directory with expected.csv and CSV/PNG subfolders")
    parser.add_argument("--store", nargs=2, type=Path, metavar=("EXPECTED", "EXPORTED"))
    args = parser.parse_args()
    codes, _ = registry(ROOT)
    if args.suite:
        suite(args.suite)
    if args.portable and not args.msix:
        parser.error("--portable requires --msix")
    if args.msix:
        package(args.msix, codes, args.portable)
    if args.batches:
        batches(args.batches, codes)
    if args.store:
        compare(*args.store, codes)
    print("OK: 53 locales, 52 Store languages")


if __name__ == "__main__":
    main()
