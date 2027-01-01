"""Build offline review artifacts. No network, secrets, partner session or uploader."""
import csv
import io
import json
from html import escape as h
from pathlib import Path
import re
import shutil
import struct
import xml.etree.ElementTree as ET
import zlib

BASE = Path(__file__).resolve().parent
ROOT = BASE.parent
OUTPUT = ROOT / "bin" / "Publication"
SITE = OUTPUT / "site"
FOLDER = OUTPUT / "u8Edit-draft"
MEDIA = BASE / "media"


def read(path):
    return path.read_text(encoding="utf-8-sig")


def load(name):
    return json.loads(read(BASE / f"{name}.json"))


product = load("product")
store = product["store"]
latest = product["latestPublished"]
drafts = load("releases/unreleased")
registry = ET.parse(ROOT / "localization/locales.xml").getroot()
locales = {e.attrib["tag"]: e.attrib for e in registry}
reference = registry.attrib["reference"]
gallery = store["gallery"]
versions = sorted((p.stem[1:] for p in (BASE / "history/github").glob("v*.md")),
                  key=lambda v: tuple(map(int, v.split("."))), reverse=True)


def candidate_version():
    """Only a synchronized build newer than the published history can use the full draft."""
    assembly = read(ROOT / "src/AssemblyInfo.cs")
    match = re.search(r'AssemblyInformationalVersion\("([0-9]+\.[0-9]+\.[0-9]+)"\)', assembly)
    if not match:
        raise ValueError("Check the assembly product version")
    version = match[1]
    file_version = version + ".0"
    if (f'AssemblyFileVersion("{file_version}")' not in assembly
            or ET.parse(ROOT / "app.manifest").find("{*}assemblyIdentity").get("version") != file_version
            or ET.parse(ROOT / "store/AppxManifest.xml").find("{*}Identity").get("Version") != file_version):
        raise ValueError("Application and MSIX versions must match")
    if tuple(map(int, version.split("."))) < tuple(map(int, latest.split("."))):
        raise ValueError("The application version predates the latest published release")
    return None if version == latest else version


candidate = candidate_version()


def is_preview(version):
    return version == "unreleased" or (candidate is not None and version == candidate)


def is_current(version):
    return version == latest and candidate is None


def review_version():
    pending = any(isinstance(row, dict) and "note" in row for row in drafts.values())
    return "unreleased" if candidate or pending else latest


def release_note(tag, version, notes):
    if not is_preview(version):
        return notes[version]
    if not drafts[tag].get("note"):
        raise ValueError(f"No pending release notes for {tag}. For the published version use {latest}.")
    return drafts[tag]["note"]


def page(tag):
    return "index.html" if tag == reference else tag + ".html"


def check_png(path, size=None):
    # The checked-in art and desktop captures are 8-bit, non-interlaced RGB or RGBA.
    if path.stat().st_size > 50_000_000:
        raise ValueError(f"Bad PNG or size: {path}")
    data = path.read_bytes()
    if not data.startswith(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR") or len(data) < 33:
        raise ValueError(f"Bad PNG header: {path}")
    width, height, depth, color, compression, filtering, interlace = struct.unpack(">IIBBBBB", data[16:29])
    if depth != 8 or color not in (2, 6) or compression or filtering or interlace:
        raise ValueError(f"Expected non-interlaced RGB(A) 8-bit PNG: {path}")
    if size and (width, height) != size:
        raise ValueError(f"Expected {size} for {path}")
    if not size and not (1366 <= width <= 3840 and 768 <= height <= 2160 and width > height):
        raise ValueError(f"Unexpected desktop screenshot dimensions for {path}")
    offset = 8
    pixels = bytearray()
    while offset + 12 <= len(data):
        length, kind = struct.unpack_from(">I4s", data, offset)
        end = offset + 8 + length
        if end + 4 > len(data) or zlib.crc32(data[offset + 4:end]) != int.from_bytes(data[end:end + 4], "big"):
            raise ValueError(f"Truncated PNG or bad CRC: {path}")
        if kind == b"IDAT":
            pixels.extend(data[offset + 8:end])
        elif kind == b"IEND":
            if length or end + 4 != len(data):
                raise ValueError(f"Bad PNG end: {path}")
            break
        elif not kind[0] & 32 and not (kind == b"IHDR" and offset == 8 or kind == b"PLTE" and not pixels):
            raise ValueError(f"Unexpected critical PNG chunk: {path}")
        offset = end + 4
    else:
        raise ValueError(f"Missing PNG end: {path}")
    stride = 1 + width * (4 if color == 6 else 3)
    decoder = zlib.decompressobj()
    try:
        raw = decoder.decompress(pixels, stride * height + 1)
    except zlib.error as exc:
        raise ValueError(f"Bad PNG data: {path}") from exc
    if not decoder.eof or decoder.unused_data or len(raw) != stride * height or max(raw[::stride]) > 4:
        raise ValueError(f"Bad PNG scanlines: {path}")
    return width, height


def limit(value, length, context):
    # Conservative UTF-16 counts including Windows line endings.
    if not value.strip() or len(value.replace("\n", "\r\n").encode("utf-16-le")) > length * 2:
        raise ValueError(f"Empty or too long ({length}): {context}")
    if re.search(r"[\x00-\x08\x0b-\x1f\ufffd]|^\s*[=+@-]", value):
        raise ValueError(f"Check control character or spreadsheet prefix in {context}")
    return value


def store_fields(tag, data, description, order, note=None):
    if note is None:
        note = release_note(tag, review_version(), load("releases/" + tag))
    short = load("platforms/fil-PH")["shortDescription"] if tag == "tl" else data["shortDescription"]
    fields = {"Title": product["title"], "ShortDescription": limit(short, 1000, tag),
              "Description": limit(description, 10000, tag),
              "ReleaseNotes": limit(note, 1500, tag),
              "StoreLogo300x300": f"{FOLDER.name}/icon.png"}
    for index, key in enumerate(("save", "encoding", "markdown", "search", "views", "inspect"), 1):
        fields[f"Feature{index}"] = limit(data["features"][key], 200, tag + "/" + key)
    terms = data["keywords"]
    if len(terms) != 7 or len({t.casefold() for t in terms}) != 7 or len(" ".join(terms).split()) > 21:
        raise ValueError(f"Check search terms in {tag}")
    for i, term in enumerate(terms, 1):
        fields[f"SearchTerm{i}"] = limit(term, 40, tag + "/keyword")
    for i, name in enumerate(order, 1):
        fields[f"DesktopScreenshot{i}"] = f"{FOLDER.name}/{tag}/{name}.png"
        fields[f"DesktopScreenshotCaption{i}"] = limit(data["captions"][name], 200, tag + "/" + name)
    return fields


def privacy(tag, labels):
    # The English policy is maintained once, at the existing repository URL.
    if tag == reference:
        parts = []
        for paragraph in read(ROOT / "PRIVACY.md").strip().split("\n\n")[1:]:
            text = h(paragraph)
            if text.startswith("## "):
                parts.append("<h3>" + text[3:] + "</h3>")
                continue
            text = re.sub(r"\*\*(.*?)\*\*", r"<strong>\1</strong>", text)
            text = re.sub(r"`([^`]+)`", r"<code>\1</code>", text)
            text = re.sub(r"\[(.*?)\]\(((?:https://|mailto:)[^)]+)\)", r'<a href="\2">\1</a>', text)
            if text.startswith("- "):
                parts.append("<ul>" + "".join("<li>" + line[2:] + "</li>" for line in text.splitlines()) + "</ul>")
            else:
                parts.append("<p>" + text.replace("\n", "<br>") + "</p>")
        return "".join(parts)
    msg = load(f"privacy/{tag}")
    tokens = {k: "<bdi>" + h(v) + "</bdi>" for k, v in labels.items()}
    tokens["contact"] = f'<a href="mailto:{product["support"]}">{product["support"]}</a>'
    fields = ("processing", "files", "preview", "preferences", "control", "services")
    headings = load("policy-text")[tag]
    html = []
    for key in fields:
        if key in ("files", "preferences", "services"):
            html.append("<h3>" + h(headings[key]) + "</h3>")
        html.append("<p>" + h(msg[key]).format_map(tokens) + "</p>")
        if key == "preferences":
            for edition, path in product["preferences"].items():
                label = "Microsoft Store" if edition == "store" else "u8Edit.exe"
                html.append(f'<p dir="ltr">{label} · <code>{h(path)}</code></p>')
    html.append('<a href="https://privacy.microsoft.com/privacystatement">Microsoft · '
                + h(load(f"locales/{tag}")["web"]["privacy"]) + "</a>")
    return "".join(html)


def render(tag, ui, data, paragraphs, order, notes, labels, code, sizes, selection=None, version=None):
    w = {k: h(v) for k, v in data["web"].items()}
    lang = locales[tag]
    version = version or review_version()
    current = is_current(version)
    badge = f"u8Edit {latest}" if current else drafts[tag]["badge"]
    if version == candidate:
        badge += f" · {version}"
    heading = w["whatsNew"].format(version=latest) if current else h(badge)
    note = release_note(tag, version, notes)
    links = []
    for identifier in selection or locales:
        item = locales[identifier]
        selected = " selected" if identifier == tag else ""
        links.append(f'<option value="{page(identifier)}" lang="{identifier}" dir="auto"{selected}>{h(item["name"])}</option>')
    shots = []
    for key in order:
        title = h(data["captions"][key])
        src = f"media/{tag}/{key}.png"
        width, height = sizes[key]
        shots.append(f'<button class="thumb" aria-label="{title}"><img width="{width}" height="{height}" src="{src}" alt=""></button>')
    guide = read(ROOT / "docs/help" / (tag + ".md")).strip().split("\n\n")
    guide_title = h(guide[0].removeprefix("# "))
    instructions = "".join("<p>" + h(s) + "</p>" for s in guide[1:])
    history = "".join(f'<details><summary><bdi>{version}</bdi></summary><p>{h(notes[version])}</p>'
                      f'<a href="{product["repository"]}/releases/tag/v{version}">GitHub · v{version}</a></details>'
                      for version in versions)
    features = "".join("<li>" + h(v) + "</li>" for v in data["features"].values())
    description = "".join("<p>" + h(v) + "</p>" for v in paragraphs)
    store_url = f'https://apps.microsoft.com/detail/{store["id"]}?hl={code or reference}'
    top = order[0]
    return f"""<!doctype html>
<html lang="{tag}" dir="{lang.get('dir', 'ltr')}">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex"><meta name="referrer" content="no-referrer">
<title>u8Edit · {w['slogan']}</title><meta name="description" content="{h(data['shortDescription'])}">
<link rel="icon" href="icon.png"><link rel="stylesheet" href="site.css"><script defer src="site.js"></script></head>
<body><header><a class="brand" href="{page(tag)}"><img src="icon.png" alt="" width="34" height="34">u8Edit</a>
<nav><a href="#guide">{guide_title}</a><a href="#privacy">{w['privacy']}</a></nav>
<label>{h(ui['Language.Menu'])} <select>{''.join(links)}</select></label></header>
<main><section class="hero"><article><div class="kicker">{w['free']}</div>
<h1>{w['slogan']}</h1><p>{h(data['shortDescription'])}</p>
<a class="store" href="{store_url}">{w['store']} ↗</a>
<small><bdi>Windows 10 (2004+) / 11 · {store['architecture']}</bdi> ·
<a href="{product['repository']}/releases/download/v{latest}/u8Edit.exe"><bdi>u8Edit.exe · {latest}</bdi></a></small></article>
<figure><div class="ruler"><span><bdi>{h(badge)}</bdi> · <bdi>{h(lang['name'])}</bdi></span><span id="counter" dir="ltr">01 / 06</span></div>
<button id="enlarge" aria-label="{w['enlarge']}"><img id="shot" src="media/{tag}/{top}.png" alt="{h(data['captions'][top])}"></button>
<figcaption><span aria-live="polite">{h(data['captions'][top])}</span>
<button id="prev" aria-label="{h(ui['Common.Previous'])}">←</button><button id="next" aria-label="{h(ui['Common.Next'])}">→</button></figcaption>
<div class="strip">{''.join(shots)}</div></figure></section>
<section class="update"><h2>{heading}</h2><div>{h(note)}<br>
<bdi>{h(ui['Menu.View'])} {labels['arrow']} {h(ui['Language.Menu'])}</bdi> · <a href="#guide">{guide_title}</a></div></section>
<section class="columns"><article><h2>{w['explore']}</h2>{description}</article>
<aside><h2>{w['features']}</h2><ol>{features}</ol></aside></section>
<section class="history"><h2><bdi>u8Edit · GitHub</bdi></h2>{history}</section>
<details id="guide"><summary>{guide_title}</summary>{instructions}</details>
<details id="privacy"><summary>{w['privacy']}</summary>{privacy(tag, labels)}</details></main>
<footer><strong>u8Edit · {h(product['publisher'])}</strong><a href="{product['repository']}">{w['source']}</a>
<a href="mailto:{product['support']}">{w['contact']}</a><a href="{product['privacy']}#{tag}">{w['privacy']} · {product['privacyEffective']}</a></footer>
<dialog><button id="close" aria-label="{h(ui['Common.Close'])}">×</button><img id="full" alt=""></dialog></body></html>"""


def ui_labels(ui, tag):
    arrow = "←" if locales[tag].get("dir") == "rtl" else "→"
    return dict(arrow=arrow, explorer=ui["Explorer.EditWith"].format(product["title"]),
                recent=ui["Menu.File"] + f" {arrow} " + ui["File.Recent"],
                clear=ui["File.ClearHistory"],
                about=ui["Menu.Help"] + f" {arrow} " + ui["Common.About"].format(product["title"]))


def release_markdown(tag, version, note):
    title = drafts[tag]["badge"] if version == "unreleased" else version
    link = "" if is_preview(version) else f'\n\n[GitHub · v{version}]({product["repository"]}/releases/tag/v{version})'
    return f"# u8Edit · {title}\n\n{note}{link}\n"


def archive_page(tag, version, note, selection):
    # Only the release notes are archived in every language. Never backdate the draft UI or privacy policy.
    nav = " ".join(f'<a href="{page(t)}" lang="{t}" dir="auto">{h(locales[t]["name"])}</a>' for t in selection)
    return f"""<!doctype html>
<html lang="{tag}" dir="{locales[tag].get('dir', 'ltr')}"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1"><meta name="robots" content="noindex">
<title>u8Edit · {version}</title><link rel="stylesheet" href="site.css"></head>
<body><main><h1><bdi>u8Edit · {version}</bdi></h1><p>{h(note)}</p>
<p><a href="{product['repository']}/releases/tag/v{version}">GitHub · v{version}</a></p></main>
<footer>{nav}</footer></body></html>"""


def table(rows):
    stream = io.StringIO(newline="")
    csv.writer(stream).writerows(rows)
    return stream.getvalue().encode("utf-8-sig")


def listing_csv(columns):
    with (BASE / "store-fields.csv").open(newline="", encoding="utf-8-sig") as src:
        header, *rows = csv.reader(src)
    fields = set(next(iter(columns.values())))
    inventory = {row[0] for row in rows}
    if fields not in (inventory, {"ReleaseNotes"}) or any(set(col) != fields for col in columns.values()):
        raise ValueError("Mismatch with Store field inventory")
    keys = sorted(columns, key=lambda x: (x != reference.lower(), x))
    return table([header + keys] + [row + [columns[key][row[0]] for key in keys]
                                   for row in rows if row[0] in fields])


def generate(platforms, selection, version=None, *, include_history=False):
    """Plan all output in memory. Paths refer only to existing local assets."""
    files, columns, records = {}, {}, {}
    mapping = [["Locale", "Language", "Store", "Status", "Candidate", "Site", "Screenshots"]]
    version = version or review_version()
    full = is_preview(version) or is_current(version)
    if "site" in platforms:
        files["site/site.css"] = BASE / "site/site.css"
        if full:
            files["site/site.js"] = BASE / "site/site.js"
            files["site/icon.png"] = MEDIA / "icon.png"
    for tag in selection:
        locale = locales[tag]
        code = None if locale.get("store") else locale.get("listing", tag)
        notes = load("releases/" + tag)
        note = release_note(tag, version, notes)
        order = store["order"].get(tag, gallery)
        fields = {}
        website = ""
        if full and ("site" in platforms or "store" in platforms):
            data = load("locales/" + tag)
            ui = {item.attrib["name"]: item.findtext("value") for item in
                  ET.parse(ROOT / "localization/strings" / (tag + ".resx")).findall("data")}
            labels = ui_labels(ui, tag)
            paragraphs = [line.format_map(labels) for line in data["description"]]
            sizes = {}
            for scene in order:
                image = MEDIA / "desktop" / tag / (scene + ".png")
                sizes[scene] = check_png(image)
                if "site" in platforms:
                    files[f"site/media/{tag}/{image.name}"] = image
            if "store" in platforms:
                fields = store_fields(tag, data, "\n\n".join(paragraphs), order, note)
            if "site" in platforms:
                website = render(tag, ui, data, paragraphs, order, notes, labels, code, sizes, selection, version)
        elif not full:
            if "store" in platforms:
                fields = {"ReleaseNotes": limit(note, 1500, tag + "/" + version)}
            if "site" in platforms:
                website = archive_page(tag, version, note, selection)

        if website:
            files["site/" + page(tag)] = (website + "\n").encode()
        if fields:
            if code:
                if code.lower() in columns:
                    raise ValueError("Duplicate Store column: " + code)
                columns[code.lower()] = fields
            review = fields.copy()
            if full:
                # A deferred locale must never create an import folder or a candidate column.
                asset_root = FOLDER.name if code else "manual"
                if code or not website:
                    files[asset_root + "/icon.png"] = MEDIA / "icon.png"
                    for scene in order:
                        files[f"{asset_root}/{tag}/{scene}.png"] = MEDIA / "desktop" / tag / (scene + ".png")
                logo, directory = ("site", "site/media") if website else (asset_root, asset_root)
                review["StoreLogo300x300"] = f"../{logo}/icon.png"
                for i, scene in enumerate(order, 1):
                    review[f"DesktopScreenshot{i}"] = f"../{directory}/{tag}/{scene}.png"
            doc = dict(store=code, fields=review, gallery=order if full else [])
            files[f"review/{tag}.json"] = (json.dumps(doc, ensure_ascii=False, indent=2) + "\n").encode()
            if not code:
                fields = review
        if "github" in platforms:
            summaries = {**notes, version: note} if include_history else {version: note}
            for release, text in summaries.items():
                files[f"github/{release}/{tag}.md"] = release_markdown(tag, release, text).encode()
        records[tag] = dict(store=code, status=locale.get("store", "listed"), fields=fields, note=note)
        mapping.append([tag, locale["name"], code or "", locale.get("store", "listed"),
                        locale.get("candidate", ""), page(tag) if website else "",
                        len(order) if full and (website or fields) else 0])

    if columns:
        files[FOLDER.name + "/listings.csv"] = listing_csv(columns)
    files["coverage.csv"] = table(mapping)
    return files, records


def materialize(output, files):
    for name, value in files.items():
        path = output / name
        path.parent.mkdir(parents=True, exist_ok=True)
        if isinstance(value, Path):
            shutil.copyfile(value, path)
        else:
            path.write_bytes(value)


def main():
    if len(locales) != 53 or set(drafts) != set(locales) or latest != versions[0]:
        raise ValueError("Check registry, draft coverage and release history")
    for art, size in {"icon": (300, 300), "square": (1080, 1080), "poster": (720, 1080)}.items():
        check_png(MEDIA / (art + ".png"), size)
    for tag in locales:
        notes = load("releases/" + tag)
        if set(notes) != set(versions) or not all(v.strip() for v in notes.values()):
            raise ValueError("Missing version: " + tag)
        order = store["order"].get(tag, gallery)
        if sorted(order) != sorted(gallery) or set(load("locales/" + tag)["captions"]) != set(gallery):
            raise ValueError("Missing or repeated scene: " + tag)
    files, records = generate(["store", "site", "github"], locales, include_history=True)
    if sum(bool(r["store"]) for r in records.values()) != 50:
        raise ValueError("Review Microsoft locale mapping before changing the export")
    materialize(OUTPUT, files)
    print(f"{len(locales)} locales, 50 Store columns, {len(versions)} versions, {len(locales)*len(gallery)} screenshots")


if __name__ == "__main__":
    main()
