"""Verify the two locally built x64 MSIX files and freeze a new, offline candidate folder."""
import argparse
import base64
import csv
import hashlib
from html import escape
import io
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile

import build
from compare import digest


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify_blocks(package):
    """Match uncompressed payload blocks to the package's own AppxBlockMap."""
    index = ET.fromstring(package.read("AppxBlockMap.xml"))
    require(index.get("HashMethod") == "http://www.w3.org/2001/04/xmlenc#sha256", "Unexpected block hash")
    members = set(package.namelist())
    require(len(members) == len(package.namelist()), "Repeated package entry")
    members -= {"AppxBlockMap.xml", "[Content_Types].xml"}
    blocks = 0
    for entry in index.findall("{*}File"):
        name = entry.attrib["Name"].replace("\\", "/")
        require(name in members, "Unexpected block map entry: " + name)
        members.remove(name)
        with package.open(name) as stream:
            size = 0
            for block in entry.findall("{*}Block"):
                chunk = stream.read(65536)
                require(chunk and hashlib.sha256(chunk).digest() == base64.b64decode(block.attrib["Hash"], validate=True),
                        "Block mismatch: " + name)
                size += len(chunk)
                blocks += 1
            require(not stream.read(1) and size == int(entry.attrib["Size"]), "Wrong size: " + name)
    require(not members, "Unexpected unindexed files")
    return blocks


def verify_package(data, local, exe, version):
    with zipfile.ZipFile(io.BytesIO(data)) as package:
        blocks = verify_blocks(package)
        doc = ET.fromstring(package.read("AppxManifest.xml"))
        identity = doc.find("{*}Identity")
        name, publisher = (("LocalTest.U8Edit", "CN=Local Test") if local else
                           ("36682AndrePowroznik.u8Edit", "CN=390D0937-5C7E-49E6-80A5-07E285A31D7F"))
        require(identity.get("Name") == name and identity.get("Publisher") == publisher, "Wrong package identity")
        require(identity.get("Version") == version + ".0" and identity.get("ProcessorArchitecture") == "x64",
                "Wrong package version or architecture")
        app = doc.find("{*}Applications/{*}Application")
        require(app.get("Executable") == "u8Edit.exe" and package.read("u8Edit.exe") == exe,
                "Packaged and portable executables differ")
        require(package.read("WebView2Loader.dll") == (build.ROOT / "lib/x64/WebView2Loader.dll").read_bytes(),
                "Wrong WebView2 loader")
        require(package.read("resources.pri") and package.read("ExplorerCommand.dll"), "Missing package resources")
        require([node.get("Name") for node in doc.findall("{*}Capabilities/*")] == ["runFullTrust"],
                "Unexpected capabilities")
        languages = [r.attrib["Language"] for r in doc.findall("{*}Resources/{*}Resource")]
        expected = [tag if local else item.get("listing", tag) for tag, item in build.locales.items() if local or "store" not in item]
        require(sorted(languages) == sorted(expected), "Wrong package language qualifiers")
        return len(languages), blocks


def verify_export(root, version):
    manifest = json.loads(build.read(root / "manifest.json"))
    require(manifest["content"] == "candidate" and manifest["version"] == version
            and manifest["latestPublished"] == build.latest, "Wrong export version")
    require(sorted(manifest["locales"]) == sorted(build.locales)
            and sorted(manifest["platforms"]) == ["github", "site", "store"], "Expected the complete export")
    require({p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file()}
            == set(manifest["sha256"]) | {"manifest.json"}, "Export inventory changed")
    for path, expected in manifest["sha256"].items():
        require(digest(root / path) == expected, "Export changed: " + path)
    expected = sorted(item.get("listing", tag).lower() for tag, item in build.locales.items() if "store" not in item)
    with (root / build.FOLDER.name / "listings.csv").open(newline="", encoding="utf-8-sig") as file:
        header, *rows = csv.reader(file)
    require(sorted(header[4:]) == expected and len(rows) == 30, "Check Store columns and fields")
    for tag in build.locales:
        note = build.drafts[tag]["note"]
        review = json.loads(build.read(root / "review" / (tag + ".json")))
        site = build.read(root / "site" / build.page(tag))
        require(review["fields"]["ReleaseNotes"] == note and version in site and escape(note) in site
                and note in build.read(root / "github" / version / (tag + ".md")), "Wrong candidate copy: " + tag)
    return (root / "github" / version / "release.md").read_bytes()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("export", type=Path, help="directory generated by prepare.py export --platform all")
    parser.add_argument("--name", help="new folder name under bin/Candidates, defaults to product version")
    args = parser.parse_args()
    version = build.candidate
    require(version, "No build newer than the last release")
    root = build.ROOT / "bin"
    name = args.name if args.name is not None else version
    require(re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9._-]{0,62}[a-zA-Z0-9]", name), "Invalid folder name")
    destination = root / "Candidates" / name
    require(not destination.exists() and not destination.is_symlink(), "Choose a new candidate folder")
    exe = (root / "Release/u8Edit.exe").read_bytes()
    info = subprocess.check_output(
        ["powershell.exe", "-NoProfile", "-NonInteractive", "-Command",
         "$v = (Get-Item -LiteralPath 'bin/Release/u8Edit.exe').VersionInfo; $v.ProductVersion; $v.FileVersion"],
        cwd=build.ROOT, text=True)
    require(info.splitlines() == [version, version + ".0"], "Check executable version")
    output = {"u8Edit.exe": exe, "release.md": verify_export(args.export, version)}
    for kind in ("LocalTest", "Submission"):
        filename = f"u8Edit-{version}.0-x64-{kind}.msix"
        data = (root / "Store" / kind / filename).read_bytes()
        languages, blocks = verify_package(data, kind == "LocalTest", exe, version)
        print(f"{kind}: {languages} languages, {blocks} blocks checked")
        if kind == "Submission":
            output[filename] = data
    hashes = {key: digest(value) for key, value in output.items()}
    output["SHA256SUMS.txt"] = "".join(f"{sha}  {key}\n" for key, sha in hashes.items()).encode()
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        stage = Path(temp) / "files"
        build.materialize(stage, output)
        require(all((stage / k).read_bytes() == v for k, v in output.items()), "Copy error")
        stage.rename(destination)
    print(destination)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, ET.ParseError, zipfile.BadZipFile, subprocess.CalledProcessError) as exc:
        sys.exit(f"Candidate preparation failed: {exc}")
