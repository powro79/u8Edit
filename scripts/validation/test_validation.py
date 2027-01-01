"""Regression cases for the checks themselves, with no writes to the translation sources."""
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

from application import LOCALE_FILE, TAGS, VISIBLE_CS, catalog, forms, listing, literals, registry, resources, sources, xaml
from checks import ROOT, Report, exact, message, read_json
from listings import PUB, Page, content, copy_checks, notes_for, product_info

sys.path.insert(0, str(PUB))
import build


class ValidationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.english = resources(ROOT / "localization/strings/en-US.resx")
        cls.french = resources(ROOT / "localization/strings/fr.resx")

    def test_bad_encoding_and_duplicate_json(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "data.json"
            for raw in (b'{"nested":{"one":"a","one":"b"}}', b'{"a":"\xff"}', b'{"a":', b'[]'):
                with self.subTest(raw=raw), self.assertRaises(ValueError):
                    path.write_bytes(raw)
                    read_json(path)

    def test_resx(self):
        raw = (ROOT / "localization/strings/en-US.resx").read_text(encoding="utf-8-sig")
        for broken in (raw.replace("About.Notices", "About.Description"), raw.replace("</root>", ""),
                       raw.replace('xml:space="preserve">', 'xml:space="preserve"><b>Example</b>', 1),
                       raw.replace('encoding="utf-8"', 'encoding="utf-16"')):
            with patch("checks.read", return_value=broken), self.assertRaises((ValueError, ET.ParseError)):
                resources(None)

    def test_unfinished_and_invalid_text(self):
        for text in ("", " ", "TODO", "unfinished \ufffd", "bad \ud800", "e\u0301", "abc\u202e", "<strong>Text</strong>"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                message("test", text)
        message("test", "می\u200cشود")

    def test_format_signatures(self):
        message("test", "Éléments {1:N0} pour {0} {{exemple}}", "{0} has {1:N0} items")
        for text in ("Test {0}", "Test {1:N0} {0} {0}", "Test {0} {1}", "Test {1:N0} {0}}",
                     "{1:N0} {0}", "Test {0} {1:Q}", "Test {0} {{1:N0}}"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                message("test", text, "{0} has {1:N0} items")

    def test_plural_inventory(self):
        self.assertEqual(len(forms("ar")), 12)
        self.assertEqual(len(forms("ja")), 2)
        self.assertNotIn("Search.Matches.other", forms("pl"))
        broken = self.french.copy()
        del broken["Search.Matches.many"]
        broken["Search.Replaced.zero"] = "{0:N0} remplacement"
        report = Report()
        catalog(report, "fr", broken, self.english)
        self.assertIn("missing Search.Matches.many", report.errors[0]["issue"])
        self.assertIn("unknown or obsolete Search.Replaced.zero", report.errors[0]["issue"])

    def test_obsolete_key_and_unknown_lookup(self):
        for data in ({**self.english, "Menu.Abandoned": "Old"}, {k: v for k, v in self.english.items() if k != "Menu.File"}):
            with self.assertRaisesRegex(ValueError, "source lookups"):
                sources(Report(), data)

    def test_broken_translation(self):
        for key, value in (("Encoding.First", "Limite {0}"), ("Settings.Invalid", "Limites de 7 à 12"),
                           ("Common.About", "{0}"), ("Crypto.History", self.english["Crypto.History"])):
            with self.subTest(key=key):
                report = Report()
                catalog(report, "fr", {**self.french, key: value}, self.english)
                self.assertTrue(any(key in e["issue"] for e in report.errors))

    def test_reviewed_equality_and_new_warning(self):
        report = Report()
        for tag in ("fr", "ar", "en-GB"):
            report.translated(tag, "Common.Ok", "OK", "OK", "test")
        self.assertEqual([e["tag"] for e in report.warnings], ["ar"])

    def test_literal_scan(self):
        report = Report()
        literals(report, ROOT / "src/example.cs", 'Title = "Open"; MessageBox.Show(this, "Échec");', VISIBLE_CS)
        with patch("application.read", return_value='<Button ToolTip="Open">Select</Button>'):
            xaml(report, ROOT / "example.xaml")
        self.assertEqual(len(report.warnings), 4)

    def test_registry_conflicts(self):
        for field, value in (("aliases", "pa-IN"), ("dir", "ltr"), ("script", "Guru"), ("plural", "other")):
            with self.subTest(field=field):
                root = ET.parse(LOCALE_FILE).getroot()
                root.find("locale[@tag='pa-Arab']").set(field, value)
                report = Report()
                report.rows = {tag: {} for tag in TAGS}
                with patch("application.xml", return_value=root), report.inspect("locales"):
                    registry(report)
                self.assertTrue(any(error["tag"] == "pa-Arab" for error in report.errors))

    def test_coverage_and_store_mapping(self):
        with self.assertRaises(ValueError):
            exact((TAGS.keys() - {"uz-Cyrl"}) | {"uz"}, TAGS, "locales")
        self.assertEqual(listing("tl", {"listing": "fil-PH"}), "fil-PH")
        self.assertEqual(listing("pa-Guru", {"listing": "pa-IN"}), "pa-IN")
        for tag, record in (("tl", {"listing": "pa-IN"}), ("my", {}), ("fr", {"listing": "fr-CA"}),
                            ("pa-Guru", {"store": "review", "candidate": "pa-Arab"})):
            with self.assertRaises(ValueError):
                listing(tag, record)

    def test_required_fields_and_tokens(self):
        data = build.load("locales/fr")
        del data["captions"]["regex"]
        with self.assertRaisesRegex(ValueError, "regex"):
            content(data)
        for key, value in [("web.whatsNew", "Nouveautés"), ("files", "{explorer} et {explorer}"),
                           ("services", "Contact {about}"), ("shortDescription", "Essai https://example.invalid")]:
            with self.assertRaises(ValueError):
                copy_checks(Report(), "test", "fr", {key: value}, {})

    def test_character_limits(self):
        self.assertEqual(build.limit("😀\na", 5, "test"), "😀\na")
        for value in ("😀\na", "     ", "=42", "12345"):
            with self.assertRaises(ValueError):
                build.limit(value, 4, "test")
        for terms in (["word"] * 7, ["one two three four " + str(i) for i in range(7)]):
            data = build.load("locales/fr")
            data["keywords"] = terms
            with self.assertRaisesRegex(ValueError, "search terms"):
                build.store_fields("fr", data, "Description", build.gallery)

    def test_missing_version_and_incorrect_target(self):
        with self.assertRaisesRegex(ValueError, "missing 99.0.0"):
            notes_for("fr", [*build.versions, "99.0.0"])
        with self.assertRaisesRegex(ValueError, "privacy"):
            product_info({**build.product, "privacy": "https://example.invalid/"})

    def test_page_markup_and_links(self):
        ui = self.french
        data = build.load("locales/fr")
        labels = build.ui_labels(ui, "fr")
        page = build.render("fr", ui, data, [p.format_map(labels) for p in data["description"]],
                            build.gallery, build.load("releases/fr"), labels, "fr-FR",
                            {scene: (1600, 900) for scene in build.gallery})
        for broken in (page.replace("</bdi>", "</p>", 1), page.replace("hl=fr-FR", "hl=fr-CA"),
                       page.replace("#guide", "#oops"), page.replace('value="ar.html"', 'value="bad.html"')):
            with self.assertRaises(ValueError):
                Page().verify(broken, "fr", "fr-FR", build.versions)

    def test_png_dimensions_and_integrity(self):
        data = (PUB / "media/icon.png").read_bytes()
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "tile.png"
            path.write_bytes(data)
            with self.assertRaisesRegex(ValueError, "dimensions"):
                build.check_png(path)
            for raw in (data[:24], data[:-12], data[:50] + bytes([data[50] ^ 1]) + data[51:], data + b"x"):
                with self.assertRaises(ValueError):
                    path.write_bytes(raw)
                    build.check_png(path, (300, 300))


if __name__ == "__main__":
    unittest.main()
