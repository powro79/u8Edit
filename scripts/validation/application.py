"""u8Edit resource contracts and source checks, independent of installed Windows languages."""
from collections import Counter
import re
import xml.etree.ElementTree as ET

from checks import ROOT, REFERENCE, exact, files, message, numbers, read, require, unique, xml

# Regression fixture for the approved language set and reachable integer forms (CLDR 49).
RULES = {
    "one": ("bg da de el en-GB en-US et fi ha hu mr nl sv sw ta te tr ur uz-Cyrl uz-Latn", "one other"),
    "zeroOne": ("bn fa hi pa-Arab pa-Guru vi", "one other"),
    "other": ("id ja ko my th zh-Hans zh-Hant", "other"),
    "oneMillion": ("es-419 es-ES it pt-PT", "one many other"),
    "zeroOneMillion": ("fr pt-BR", "one many other"),
    "arabic": ("ar", "zero one two few many other"),
    "croatian": ("hr", "one few other"),
    "czech": ("cs sk", "one few other"),
    "eastSlavic": ("ru uk", "one few many"),
    "irish": ("ga", "one two few many other"),
    "latvian": ("lv", "zero one other"),
    "lithuanian": ("lt", "one few other"),
    "maltese": ("mt", "one two few many other"),
    "polish": ("pl", "one few many"),
    "romanian": ("ro", "one few other"),
    "slovenian": ("sl", "one two few other"),
    "tagalog": ("tl", "one other"),
}
TAGS = {tag: rule for rule, (tags, _) in RULES.items() for tag in tags.split()}
COUNTS = ("Search.Matches", "Search.Replaced")
RTL = {"ar", "fa", "pa-Arab", "ur"}
SCRIPTS = {
    "Arab": RTL, "Cyrl": {"bg", "ru", "uk", "uz-Cyrl"}, "Deva": {"hi", "mr"},
    "Beng": {"bn"}, "Grek": {"el"}, "Jpan": {"ja"}, "Kore": {"ko"}, "Mymr": {"my"},
    "Guru": {"pa-Guru"}, "Taml": {"ta"}, "Telu": {"te"}, "Thai": {"th"},
    "Hans": {"zh-Hans"}, "Hant": {"zh-Hant"},
}
ALIASES = {
    "en-GB": "en-IE en-AU en-NZ en-ZA", "en-US": "en",
    "es-419": "es-AR es-BO es-BR es-BZ es-CL es-CO es-CR es-CU es-DO es-EC es-GT es-HN es-MX es-NI es-PA es-PE es-PR es-PY es-SV es-US es-UY es-VE",
    "es-ES": "es", "pa-Arab": "pa-PK", "pa-Guru": "pa pa-IN", "pt-PT": "pt", "uz-Latn": "uz uz-UZ",
    "zh-Hans": "zh zh-CN zh-SG zh-MY zh-CHS", "zh-Hant": "zh-TW zh-HK zh-MO zh-CHT",
}
LISTINGS = {"fr": "fr-FR", "de": "de-DE", "nl": "nl-NL"}
PENDING = {"my": ("unlisted", None), "tl": ("review", "fil-PH"), "pa-Guru": ("review", "pa-IN")}
TECH = re.compile(r"Windows|MIT|CBC|IV|GCM|PBKDF2|3DES|WebView2|Markdown|Mermaid|PDF|DOS|Base64|JSON|XML|URL")
SHORTCUTS = re.compile(r"Ctrl\+(?:Shift\+)?[A-Z]|(?:Shift\+)?F3|Microsoft Edge WebView2 Runtime|"
                       r"Microsoft Store|Markdown|Mermaid|HTML|PDF|GCM|Windows")
LOCALE_FILE = ROOT / "localization/locales.xml"
RANGES = {"Crypto.Authenticated": "96", "Crypto.GcmLength": "1216", "Crypto.IterationsRange": "110000000",
          "Crypto.NonceLength": "8128", "Crypto.SaltLength": "81024", "Settings.Invalid": "672116",
          "Transform.Depth": "512"}


def listing(tag, attrs):
    expected = PENDING.get(tag, (None, None))
    require((attrs.get("store"), attrs.get("candidate")) == expected and
            attrs.get("listing") == LISTINGS.get(tag), f"{tag} — unexpected Store mapping")
    return None if tag in PENDING else attrs.get("listing", tag)


def registry(report):
    root = xml(LOCALE_FILE)
    require(root.tag == "locales" and root.get("reference") == REFERENCE and root.get("cldr") == "49",
            "expected locales with en-US reference and CLDR 49")
    require(all(e.tag == "locale" and not len(e) for e in root), "invalid locale element")
    locales = unique((e.attrib["tag"], e.attrib) for e in root)
    exact(locales, TAGS, "locale registry")
    require(len(locales) == 53 and len({t.split("-")[0] for t in locales}) == 47, "expected 53 locales / 47 languages")
    unique((item["name"], tag) for tag, item in locales.items())
    codes = set()
    seen = set()
    for tag, entry in locales.items():
        with report.inspect("localization/locales.xml", tag):
            message("name", entry["name"])
            require(entry["plural"] == TAGS[tag], f"expected integer rule {TAGS[tag]}")
            script = next((name for name, members in SCRIPTS.items() if tag in members), "Latn")
            require(entry["script"] == script, f"expected script {script}")
            require(entry.get("dir", "ltr") == ("rtl" if tag in RTL else "ltr"), "invalid direction")
            aliases = entry.get("aliases", "").split()
            exact(aliases, ALIASES.get(tag, "").split(), "Windows aliases")
            for alias in [tag] + aliases:
                require(alias.lower() not in seen, f"duplicate alias or tag {alias}")
                seen.add(alias.lower())
            code = listing(tag, entry)
            if code:
                require(code.lower() not in codes, f"duplicate Store column {code}")
                codes.add(code.lower())
            report.rows[tag]["store"] = code or entry["store"]
    require(len(codes) == 50, "expected 50 documented Store columns")
    return locales


def resources(path):
    root = xml(path)
    require(root.tag == "root" and all(e.tag in ("data", "resheader") for e in root), "invalid ResX structure")
    headers = unique((e.attrib["name"], e.findtext("value")) for e in root.findall("resheader"))
    require(all(headers.values()) and headers["resmimetype"] == "text/microsoft-resx" and headers["version"] == "2.0"
            and headers["reader"].startswith("System.Resources.ResXResourceReader,")
            and headers["writer"].startswith("System.Resources.ResXResourceWriter,"), "invalid ResX headers")
    pairs = []
    for e in root.findall("data"):
        key = e.attrib["name"]
        require(re.fullmatch(r"[A-Za-z]\w*(?:\.[A-Za-z]\w*)+", key, re.ASCII), f"invalid key {key!r}")
        require(e.attrib == {"name": key, "{http://www.w3.org/XML/1998/namespace}space": "preserve"} and
                [child.tag for child in e] in (["value"], ["value", "comment"]) and
                not any(len(child) or child.attrib for child in e),
                f"{key} — expected one plain string with xml:space preserved")
        pairs.append((key, e[0].text or ""))
    return unique(pairs)


def forms(tag):
    return {f"{base}.{suffix}": base for base in COUNTS for suffix in RULES[TAGS[tag]][1].split()}


def catalog(report, tag, data, reference):
    area = f"localization/strings/{tag}.resx"
    plural = forms(tag)
    expected = (reference.keys() - forms(REFERENCE).keys()) | plural.keys()
    with report.inspect(area, tag):
        exact(data, expected, "catalog including integer forms")
    for key in sorted(expected & data.keys()):
        with report.inspect(area, tag):
            original = reference[plural[key] + ".other" if key in plural else key]
            value = data[key]
            message(key, value, "{0:N0}" if key in plural else original)
            if key == "Encoding.Edit" and tag in RTL:
                require("→" not in value, f"{key} — reversed menu path")
            if key in RANGES:
                require(numbers(value) == RANGES[key], f"{key} — check numeric limits")
            for term in set(TECH.findall(original)):
                require(term in value, f"{key} — missing {term}")
            report.translated(tag, key, value, reference.get(key, original), area)
    for key, label in (("Encoding.Edit", "Menu.Tools"), ("Encoding.Edit", "Encoding.Change"),
                       ("Crypto.Complete", "Common.Apply")):
        with report.inspect(area, tag):
            require(data[label].rstrip("…") in data[key], f"{key} — check {label} label")


def guide(tag):
    parts = read(ROOT / "docs/help" / (tag + ".md")).rstrip("\n").split("\n\n")
    require(len(parts) == 9 and parts[0].startswith("# "), "expected a title and eight plain paragraphs")
    parts[0] = parts[0][2:]
    for i, part in enumerate(parts):
        message(f"paragraph {i}", part)
        require(not re.search(r"^#|\]\(|\*\*", part), f"paragraph {i} — unexpected Markdown")
    return parts


def application(report):
    directory = ROOT / "localization/strings"
    for folder, suffix in ((directory, ".resx"), (ROOT / "docs/help", ".md")):
        with report.inspect(folder.relative_to(ROOT)):
            files(folder, suffix, TAGS)
    catalogs = {}
    guides = {}
    for tag in sorted(TAGS):
        with report.inspect(f"localization/strings/{tag}.resx", tag):
            catalogs[tag] = resources(directory / (tag + ".resx"))
            report.rows[tag]["strings"] = len(catalogs[tag])
        with report.inspect(f"docs/help/{tag}.md", tag):
            guides[tag] = guide(tag)
            report.rows[tag]["guide"] = True
    if REFERENCE in catalogs:
        for tag, data in catalogs.items():
            catalog(report, tag, data, catalogs[REFERENCE])
        with report.inspect("src"):
            sources(report, catalogs[REFERENCE])
    if REFERENCE in guides:
        for tag, parts in guides.items():
            area = f"docs/help/{tag}.md"
            with report.inspect(area, tag):
                for i, (part, original) in enumerate(zip(parts, guides[REFERENCE])):
                    require(Counter(SHORTCUTS.findall(part)) == Counter(SHORTCUTS.findall(original)),
                            f"paragraph {i} — check shortcuts and product names")
                    report.translated(tag, f"paragraph {i}", part, original, area)
                for i, key in ((6, "Menu.Tools"), (8, "Menu.View")):
                    require(catalogs[tag][key] in parts[i], f"paragraph {i} — check {key}")
    return catalogs


# Signatures supplied by editor call sites, including conditional resource names.
FORMATS = {
    "{0}": ("Common.About Compare.Disk Compare.Tab Crypto.IvLength Crypto.KeyLength Crypto.TagLength "
            "Crypto.TripleLength Encoding.Still Encoding.Supported Explorer.EditWith Export.Action Export.Files "
            "File.Reload File.Removed File.SaveChanges File.Untitled Status.Dirty Transform.Invalid"),
    "{0:N0}": "Encoding.First Search.Limit Search.Skipped Status.Selected",
    "{0} {1:N0}": "Encoding.Unsupported",
    "{0:N0} {1:N0}": "Search.Confirm",
    "{0} {1}": "Status.Position",
}
VISIBLE_CS = re.compile(
    r'(?:\b(?:Title|Header|Content|ToolTip|Text|Filter|Description|Message)\s*=|'
    r'\b(?:MessageBox\.Show|DialogMessage\.Show|Prompt|FormWindow)\(\s*(?:\w+,\s*)?|'
    r'\b(?:Error|Warn|Label|AddButton|Button|Field|Note|Confirm|ShowError|Ui\.Access)\(|'
    r'\b(?:Command|Group|Item|Toggle|SetName|SetHelpText)\(\s*\w+,|'
    r'throw new (?:IO|Format|InvalidOperation|NotSupported|InvalidData)Exception\()'
    r'\s*[$@]*"([^"]+)"')
VISIBLE_JS = re.compile(r"""(?:\.(?:innerText|textContent|title|alt)\s*=|setAttribute\(['"]aria-label['"],)\s*['"]([^'"]+)['"]""")
TECH_LABELS = {"u8Edit", "Markdown", "Windows (CRLF)", "Unix (LF)"}


def literals(report, path, source, pattern):
    for match in pattern.finditer(source):
        value = match[1].strip()
        if value in TECH_LABELS or not any(c.isalpha() for c in value):
            continue
        if (path.name, value) in {("Cardinals.cs", "Unknown plural rule:"),
                                 ("Localization.cs", "localization/locales.xml: missing")}:
            continue
        line = source.count("\n", 0, match.start()) + 1
        report.warn(f"{path.relative_to(ROOT)}:{line}", f"possible visible literal {value[:80]!r}")


def xaml(report, path):
    root = ET.fromstring(read(path))
    labels = {"Title", "Content", "Header", "Text", "ToolTip", "AutomationProperties.Name", "AutomationProperties.HelpText"}
    for e in root.iter():
        values = [v for k, v in e.attrib.items() if k in labels]
        if e.get("Property") in labels:
            values.append(e.get("Value", ""))
        if e.tag.split("}")[-1] in {"TextBlock", "Run", "Label", "Button", "ToolTip", "MenuItem"}:
            values.append(e.text or "")
        for value in values:
            if not value.startswith("{") and any(c.isalpha() for c in value):
                report.warn(path.relative_to(ROOT), f"possible visible literal {value[:80]!r}")


def sources(report, reference):
    contents = []
    for path in sorted((ROOT / "src").rglob("*.cs")):
        code = re.sub(r"^[ \t]*//.*$", "", read(path), flags=re.MULTILINE)
        literals(report, path, code, VISIBLE_CS)
        contents.append(code)
    code = "\n".join(contents)
    for path in (ROOT / "assets/preview.js", ROOT / "publication/site/site.js"):
        literals(report, path, read(path), VISIBLE_JS)
    for path in (ROOT / "assets").rglob("*.xaml"):
        xaml(report, path)
        code += "\n" + read(path)

    # Literal and indirect lookups. Tabs.NewTip is composed from Tabs.New and Ctrl+N.
    prefixes = {k.partition(".")[0] for k in reference}
    keys = {k for k in re.findall(r'"(\w+(?:\.\w+)+)"', code) if k.partition(".")[0] in prefixes}
    keys.update(re.findall(r'Ui\.Text(?:\[|\.Format\(|\.Count\()\s*"([^"]+)"(?!\s*\+)', code))
    keys.update(re.findall(r"\{DynamicResource (\w+\.\w+)\}", code))
    keys.discard("Tabs.NewTip")
    for group, name in re.findall(r'new Palette\("([^"]+)",\s*"([^"]+)"', code):
        keys.update("Theme." + re.sub("[ &]", "", x) for x in (group, name))
    keys.update("Theme." + k for k in re.findall(r'addTheme\(themes,\s*"([^"]+)"', code))
    for prefix, pattern in (("Transform.", r"Groups\s*=\s*\{(.*?)\};"),
                            ("View.", r"direction in new\[\]\s*\{(.*?)\}")):
        block = re.search(pattern, code, re.S)
        require(block, f"check dynamic key discovery for {prefix}")
        keys.update(prefix + k.replace(" ", "") for k in re.findall(r'"([^"]+)"', block[1]))
    for base in COUNTS:
        require(base in keys, f"obsolete count key {base}")
        keys.remove(base)
    keys.update(forms(REFERENCE))
    exact(reference, keys, "en-US vs source lookups")
    signatures = {k: spec for spec, names in FORMATS.items() for k in names.split()}
    for key in reference.keys() - forms(REFERENCE).keys():
        message(key, reference[key], signatures.get(key, ""))
