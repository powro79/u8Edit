"""Shared offline checks. One bad file should not hide failures in other locales."""
from collections import Counter
from contextlib import contextmanager
import csv
import json
from pathlib import Path
import re
import unicodedata
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
REFERENCE = "en-US"

# Reviewed cognates, loanwords and technical labels. Match the exact text as well as the key.
SHARED = {
    ("File.Explorer", "Explorer-Integration"): "de",
    ("Crypto.Hash", "PBKDF2-hash"): "da nl",
    ("Crypto.Hash", "PBKDF2-Hash"): "de",
    ("Crypto.Padding", "CBC-Padding"): "de",
    ("Crypto.Salt", "PBKDF2-salt (hex)"): "da nl",
    ("Crypto.Salt", "PBKDF2-Salt (hex)"): "de",
    ("Preview.Diagram", "Mermaid-diagram"): "da hu nl sv",
    ("Common.Email", "Email"): "id it mt tl vi",
    ("Common.Folder", "Folder"): "id pl ro tl",
    ("Common.Ok", "OK"): "cs da de el et fi fr hu id it ja mt nl pl pt-BR pt-PT ro sk sv tl uz-Cyrl uz-Latn",
    ("Common.Text", "Text"): "cs de ro sk sv",
    ("Common.Website", "Website"): "de nl tl",
    ("Compare.Disk", "{0} (disk)"): "da hr id sk sl sv tl tr",
    ("Crypto.Algorithm", "Algorithm"): "tl",
    ("Crypto.Hex", "Hexadecimal"): "da es-419 es-ES ha pt-BR pt-PT tl",
    ("Crypto.Password", "Password (PBKDF2)"): "it mt tl",
    ("Menu.Edit", "Edit"): "id",
    ("Menu.File", "File"): "it tl",
    ("Menu.Help", "Help"): "nl",
    ("Preview.Rendering", "Rendering…"): "it",
    ("Search.Find", "Find"): "da",
    ("Search.Regex", "Regular expression"): "tl",
    ("Settings.Title", "Settings"): "mt",
    ("Stats.Bytes", "Bytes"): "de es-419 es-ES mt nl pt-BR pt-PT",
    ("Theme.Air", "Air"): "fr",
    ("Theme.Halloween", "Halloween"): "cs da de es-419 es-ES et fi fr ha hu id it mt nl pl ro sk sv sw tl vi",
    ("Theme.Sepia", "Sepia"): "da de es-419 es-ES ha id nl pl ro sv",
    ("Theme.Water", "Water"): "nl",
    ("Theme.Winter", "Winter"): "de nl",
    ("Transform.FormatJSON", "Format JSON"): "id",
    ("Transform.FormatXML", "Format XML"): "id",
    ("View.Horizontal", "Horizontal"): "de es-419 es-ES id pt-BR pt-PT",
    ("View.Vertical", "Vertical"): "es-419 es-ES pt-BR pt-PT ro",
    ("web.contact", "Contact"): "fr nl ro",
    ("web.privacy", "Privacy"): "it nl tl",
    ("web.source", "Source code"): "tl",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def exact(actual, expected, context):
    missing = sorted(set(expected) - set(actual))
    extra = sorted(set(actual) - set(expected))
    if missing or extra:
        issues = []
        if missing:
            issues.append("missing " + ", ".join(missing))
        if extra:
            issues.append("unknown or obsolete " + ", ".join(extra))
        raise ValueError(context + " — " + " / ".join(issues))


def unique(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, f"duplicate key {key!r}")
        result[key] = value
    return result


def read(path):
    raw = path.read_text(encoding="utf-8-sig")
    require(raw.strip(), "empty file")
    return raw


def read_json(path):
    data = json.loads(read(path), object_pairs_hook=unique)
    require(isinstance(data, dict), "expected a JSON object")
    return data


def xml(path):
    raw = read(path)
    require("<!DOCTYPE" not in raw, "DOCTYPE not supported")
    encoding = re.match(r"""<\?xml\s+[^?]*encoding\s*=\s*['"]([^'"]+)""", raw, re.I)
    require(not encoding or encoding[1].lower() == "utf-8", "XML encoding must be UTF-8")
    return ET.fromstring(raw)


def files(directory, suffix, names):
    exact([p.name for p in directory.iterdir() if p.suffix.lower() == suffix],
          [name + suffix for name in names], str(directory.relative_to(ROOT)))


# Both .NET composite formats used by the app and simple named publication tokens.
TOKEN = re.compile(r"\{(?:\d+(?:,-?\d+)?(?::[A-Za-z]\d*)?|[a-z]+)\}")
BAD = re.compile(r"[\x00-\x1f\x7f-\x9f\ud800-\udfff\ufffd\ufeff\u200b\u202a-\u202e\u2066-\u2069]"
                 r"|Ã[\x80-\xbf]|Â[\x80-\xbf]|â€[œž™]|ï¿½")
UNFINISHED = re.compile(r"\b(?:TODO|FIXME|TBD|TRANSLATE_ME|UNTRANSLATED|LOREM IPSUM)\b")


def numbers(text):
    return "".join(str(unicodedata.decimal(c)) for c in text if c.isdecimal())


def message(key, value, template=""):
    require(isinstance(value, str) and value.strip(), f"{key} — empty or invalid text")
    require(value == value.strip(), f"{key} — leading or trailing whitespace")
    require(not BAD.search(value), f"{key} — invalid Unicode, control or damaged encoding")
    require(unicodedata.is_normalized("NFC", value), f"{key} — expected NFC")
    require(not re.search(r"[<>]", value), f"{key} — markup in plain text")
    require(not UNFINISHED.search(value), f"{key} — unfinished translation")
    # Literal braces in .NET formats are doubled. Count argument repetitions and format specifiers.
    pattern = re.sub(r"\{\{|\}\}", "", value)
    expected = Counter(TOKEN.findall(re.sub(r"\{\{|\}\}", "", template)))
    body = TOKEN.sub("", pattern)
    require("{" not in body and "}" not in body and Counter(TOKEN.findall(pattern)) == expected,
            f"{key} — malformed or mismatched placeholders, expected {sorted(expected.elements())}")
    require(any(c.isalnum() for c in body), f"{key} — no text around placeholders")


class Report:
    def __init__(self):
        self.errors = []
        self.warnings = []
        self.rows = {}

    @contextmanager
    def inspect(self, area, tag=""):
        try:
            yield
        except (ValueError, KeyError, TypeError, IndexError, OSError, ET.ParseError, csv.Error) as exc:
            self.errors.append(dict(tag=tag, area=str(area), issue=str(exc)))

    def warn(self, area, issue, tag=""):
        self.warnings.append(dict(tag=tag, area=str(area), issue=issue))

    def translated(self, tag, key, value, original, area):
        if tag.startswith("en-") or not original:
            return
        if tag in SHARED.get((key, value), "").split():
            return
        def words(s):
            return " ".join(re.findall(r"\w+", TOKEN.sub("", s).casefold()))
        source = words(original)
        if source and source == words(value):
            if key == "keyword" and value in ("Markdown", "Unicode", "regex", "JSON", "XML", "HTML", "PDF"):
                return
            issue = f"{key} — identical to English"
            require(len(source) < 20 and len(source.split()) < 4, issue)
            self.warn(area, issue, tag)
        elif len(source) >= 60 and source in words(value):
            self.warn(area, f"{key} — embedded English text", tag)
