"""Check publication sources and render draft pages in memory. Never contact an endpoint."""
import csv
from datetime import date
from html.parser import HTMLParser
import re
import sys

from application import TAGS, RTL, listing
from checks import ROOT, REFERENCE, exact, files, message, numbers, read, read_json, require, unique

PUB = ROOT / "publication"
SCENES = "markdown encoding compare regex split dark".split()
ART = {"icon": (300, 300), "square": (1080, 1080), "poster": (720, 1080)}
FEATURES = "save encoding markdown search views inspect".split()
WEB = "slogan free store enlarge whatsNew features privacy effectiveDate contact source explore".split()
PRIVACY = "processing files preview preferences control services".split()
POLICY_TERMS = {"processing": ("u8Edit", "Windows"), "preview": ("WebView2",),
                "preferences": ("Windows", "20"), "services": ("Windows", "WebView2")}
TOKENS = {"description.3": "{explorer}", "web.whatsNew": "{version}", "files": "{explorer}",
          "control": "{recent} {clear}", "services": "{contact} {about}"}
# Pin the approved destinations. A syntactically valid URL may point to a different application.
ENDPOINTS = {"support": "info@u8edit.com", "site": "https://powro79.github.io/u8Edit/",
             "repository": "https://github.com/powro79/u8Edit",
             "privacy": "https://powro79.github.io/privacy-policies/u8edit/"}
MICROSOFT = "https://privacy.microsoft.com/privacystatement"
STORE_ID = "9NLVNH1NRFT0"


def product_info(product):
    exact(product, [*ENDPOINTS, "title", "publisher", "latestPublished", "privacyEffective", "store", "preferences"], "product")
    effective = product["privacyEffective"]
    require(date.fromisoformat(effective).isoformat() == effective, "invalid privacy effective date")
    for field, url in ENDPOINTS.items():
        require(product[field] == url, f"invalid {field} destination")
    require(product["title"] == "u8Edit" and product["publisher"] == "Andre Powroznik", "product identity")
    store = product["store"]
    require(isinstance(store, dict) and isinstance(product["preferences"], dict), "expected product objects")
    require(store["id"] == STORE_ID and store["architecture"] == "x64" and
            store["category"] == "Developer tools", "Store identity, architecture or category")
    require(isinstance(store["order"], dict) and store["order"].keys() <= TAGS.keys(), "gallery override locales")
    for order in [store["gallery"], *store["order"].values()]:
        require(isinstance(order, list) and sorted(order) == sorted(SCENES), "missing or repeated gallery scene")
    exact(product["preferences"], ["portable", "store"], "settings paths")
    policy = read(ROOT / "PRIVACY.md")
    require(policy.startswith("# u8Edit ") and policy.count("\n## ") >= 3, "missing policy sections")
    for path in product["preferences"].values():
        require(isinstance(path, str) and path.startswith("%LOCALAPPDATA%\\") and path.endswith("\\settings.xml")
                and f"`{path}`" in policy, "check settings paths against PRIVACY.md")
    for link in (MICROSOFT, "mailto:" + product["support"]):
        require(f"]({link})" in policy, f"missing policy link {link}")


def inventory():
    expected = {"Description": 2, "ReleaseNotes": 3, "Title": 4, "ShortDescription": 8, "StoreLogo300x300": 602}
    for prefix, first, n in [("DesktopScreenshot", 100, 6), ("DesktopScreenshotCaption", 150, 6),
                             ("Feature", 700, 6), ("SearchTerm", 900, 7)]:
        expected.update({prefix + str(i + 1): first + i for i in range(n)})
    with (PUB / "store-fields.csv").open(newline="", encoding="utf-8-sig") as src:
        header, *rows = csv.reader(src, strict=True)
    require(header == ["Field", "ID", "Type (Type)", "default"], "unexpected CSV header")
    fields = unique((name, rest) for name, *rest in rows)
    exact(fields, expected, "CSV fields")
    for name, number in expected.items():
        kind = "Relative path (or URL to file in Partner Center)" if 100 <= number <= 105 or number == 602 else "Text"
        require(fields[name] == [str(number), kind, ""], f"{name} — check ID, type and blank default")
    return fields


def content(data):
    exact(data, ["shortDescription", "description", "features", "keywords", "captions", "web"], "listing")
    flat = {"shortDescription": data["shortDescription"]}
    for name, keys in (("captions", SCENES), ("web", WEB), ("features", FEATURES)):
        require(isinstance(data[name], dict), f"{name} must be an object")
        exact(data[name], keys, name)
        flat.update((name + "." + k, v) for k, v in data[name].items())
    for name, count in (("description", 3), ("keywords", 7)):
        items = data[name]
        require(isinstance(items, list) and len(items) == count, f"expected {count} {name} entries")
        flat.update((f"{name}.{i}", v) for i, v in enumerate(items, 1))
    return flat


def copy_checks(report, area, tag, data, original):
    for key, value in data.items():
        message(key, value, TOKENS.get(key, ""))
        require("{{" not in value and "}}" not in value, f"{key} — unexpected braces")
        if key == "features.markdown":
            require(all(term in value for term in ("Markdown", "Mermaid", "HTML", "PDF")), f"{key} — missing format")
        if key == "description.3":
            require("Microsoft Edge WebView2 Runtime" in value, f"{key} — check runtime requirement")
        if key == "1.7.0":
            require(numbers(value) == str(len(TAGS)), "check locale count in 1.7.0 notes")
        require(not re.search(r"https?://|www\.|\]\(", value, re.I), f"{key} — unexpected link")
        if key.startswith("keywords."):
            if value in [v for k, v in original.items() if k.startswith("keywords.")]:
                report.translated(tag, "keyword", value, value, area)
        else:
            report.translated(tag, key, value, original.get(key), area)


def notes_for(tag, versions):
    notes = read_json(PUB / "releases" / (tag + ".json"))
    exact(notes, versions, "release notes")
    for version, text in notes.items():
        message(version, text)
        for mentioned in re.findall(r"(?<!\d)\d+\.\d+\.\d+(?!\d)", text):
            require(mentioned == version, f"{version} — check reference to {mentioned}")
    return notes


class Page(HTMLParser):
    def __init__(self):
        super().__init__()
        self.stack = []
        self.ids = set()
        self.urls = set()
        self.options = {}
        self.selected = []
        self.root = {}

    def handle_starttag(self, name, attrs):
        values = unique(attrs)
        if name not in ("meta", "img", "link", "br"):
            self.stack.append(name)
        if name == "html":
            self.root = values
        if "id" in values:
            require(values["id"] not in self.ids, f"duplicate id {values['id']}")
            self.ids.add(values["id"])
        for attr in ("src", "href"):
            if attr in values:
                require(values[attr], f"empty {attr}")
                self.urls.add(values[attr])
        if name == "option":
            lang = values["lang"]
            require(lang not in self.options, f"duplicate language {lang}")
            self.options[lang] = values["value"]
            if "selected" in values:
                self.selected.append(lang)

    def handle_endtag(self, name):
        require(self.stack and self.stack.pop() == name, f"unexpected closing tag {name}")

    def verify(self, html, tag, code, versions):
        self.feed(html)
        self.close()
        require(not self.stack, f"unclosed tags {self.stack}")
        require(self.root.get("lang") == tag and self.root.get("dir") == ("rtl" if tag in RTL else "ltr"),
                "wrong HTML language or direction")
        pages = {t: "index.html" if t == REFERENCE else t + ".html" for t in TAGS}
        require(self.options == pages and self.selected == [tag], "invalid language selector destinations")
        require({"guide", "privacy"} <= self.ids, "missing internal anchor")
        repo = ENDPOINTS["repository"]
        required = {repo, ENDPOINTS["privacy"] + "#" + tag, "mailto:" + ENDPOINTS["support"], MICROSOFT,
                    f"{repo}/releases/download/v{versions[0]}/u8Edit.exe",
                    f"https://apps.microsoft.com/detail/{STORE_ID}?hl={code or REFERENCE}",
                    "icon.png", "site.css", "site.js", "#guide", "#privacy", pages[tag]}
        required.update(f"{repo}/releases/tag/v{v}" for v in versions)
        required.update(f"media/{tag}/{scene}.png" for scene in SCENES)
        exact(self.urls, required, "page links and media")


def publication(report, catalogs, locales):
    for folder, tags in (("locales", TAGS), ("releases", [*TAGS, "unreleased"]),
                         ("privacy", TAGS.keys() - {REFERENCE})):
        with report.inspect("publication/" + folder):
            files(PUB / folder, ".json", tags)
    for name in ("site.js", "site.css"):
        with report.inspect("publication/site/" + name):
            read(PUB / "site" / name)
    fields = {}
    with report.inspect("publication/store-fields.csv"):
        fields = inventory()

    product = drafts = versions = None
    with report.inspect("publication/product.json + PRIVACY.md"):
        config = read_json(PUB / "product.json")
        product_info(config)
        product = config
    with report.inspect("publication/releases/unreleased.json"):
        drafts = read_json(PUB / "releases/unreleased.json")
        exact(drafts, TAGS, "next release")
    with report.inspect("publication/history/github"):
        history = {}
        for file in (PUB / "history/github").glob("*.md"):
            require(re.fullmatch(r"v\d+\.\d+\.\d+", file.stem), f"invalid version in {file.name}")
            history[file.stem[1:]] = read(file)
        versions = sorted(history, key=lambda v: tuple(map(int, v.split("."))), reverse=True)
        require(versions and product and versions[0] == product["latestPublished"], "check latest published version")
    if not (product and drafts and versions and locales):
        return

    # Import the same functions used by the local preview only after checking their global inputs.
    sys.path.insert(0, str(PUB))
    import build
    media = PUB / "media"
    with report.inspect("publication/media"):
        files(media, ".png", ART)
        exact([p.name for p in (media / "desktop").iterdir()], TAGS, "screenshot directories")
    for art, dimensions in ART.items():
        with report.inspect(f"publication/media/{art}.png"):
            build.check_png(media / (art + ".png"), dimensions)

    english = {}
    source_notes = {}
    english_policy = read(ROOT / "PRIVACY.md").split("\n\n")
    for tag in [REFERENCE] + sorted(TAGS.keys() - {REFERENCE}):
        row = report.rows[tag]
        sizes = {}
        directory = media / "desktop" / tag
        with report.inspect(directory.relative_to(ROOT), tag):
            exact([p.name for p in directory.iterdir()], [s + ".png" for s in SCENES], "gallery")
        for scene in SCENES:
            path = directory / (scene + ".png")
            with report.inspect(path.relative_to(ROOT), tag):
                sizes[scene] = build.check_png(path)
        row["screenshots"] = len(sizes)
        if tag == REFERENCE:
            row["privacy"] = True
        else:
            area = f"publication/privacy/{tag}.json"
            with report.inspect(area, tag):
                policy = read_json(ROOT / area)
                exact(policy, PRIVACY, "privacy sections")
                copy_checks(report, area, tag, policy, {})
                for key, terms in POLICY_TERMS.items():
                    require(all(term in policy[key] for term in terms), f"{key} — check {', '.join(terms)}")
                if not tag.startswith("en-"):
                    for key, value in policy.items():
                        require(not any(p in value for p in english_policy if len(p) > 60),
                                f"{key} — copied English policy paragraph")
                row["privacy"] = True
        with report.inspect("publication/releases/unreleased.json", tag):
            draft = drafts[tag]
            require(isinstance(draft, dict), "expected draft object")
            pending = build.review_version() == "unreleased"
            exact(draft, ("badge", "note") if pending else ("badge",), "draft")
            require(isinstance(drafts[REFERENCE], dict), "invalid reference draft")
            copy_checks(report, "unreleased", tag, draft, drafts[REFERENCE])
            row["draft"] = pending
        notes = {}
        area = f"publication/releases/{tag}.json"
        with report.inspect(area, tag):
            notes = notes_for(tag, versions)
            if tag == REFERENCE:
                source_notes = notes
            copy_checks(report, area, tag, notes, source_notes)
            row["versions"] = len(notes)
        area = f"publication/locales/{tag}.json"
        with report.inspect(area, tag):
            data = read_json(ROOT / area)
            flat = content(data)
            if tag == REFERENCE:
                english = flat
            copy_checks(report, area, tag, flat, english)
            ui = catalogs[tag]
            labels = build.ui_labels(ui, tag)
            paragraphs = [line.format_map(labels) for line in data["description"]]
            store = product["store"]
            order = store["order"].get(tag, store["gallery"])
            values = build.store_fields(tag, data, "\n\n".join(paragraphs), order)
            exact(values, fields, "Store columns")
            require(values["StoreLogo300x300"] == "u8Edit-draft/icon.png", "logo path")
            for i, scene in enumerate(order, 1):
                require(values[f"DesktopScreenshot{i}"] == f"u8Edit-draft/{tag}/{scene}.png",
                        f"wrong path for {scene}")
            row["fields"] = len(values)
            if len(sizes) == len(SCENES) and notes and "draft" in row and row.get("privacy"):
                with report.inspect("publication/site", tag):
                    code = listing(tag, locales[tag])
                    html = build.render(tag, ui, data, paragraphs, order, notes, labels, code, sizes)
                    Page().verify(html, tag, code, versions)
                    row["page"] = True
