"""Offline export and comparison tests. No account, external request or real listing required."""
import contextlib
import base64
import csv
import hashlib
import io
import json
import re
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
import zipfile

from listings import PUB

sys.path.insert(0, str(PUB))
import build
import candidate
import compare
import policy
import prepare
import preview
import read_published as reader


def options(*args):
    return prepare.arguments(["plan", "--platform", *args])


class ExportTests(unittest.TestCase):
    def test_standalone_privacy_page(self):
        page = policy.render()
        sections = re.findall(r'<article id="([^"]+)" lang="([^"]+)" dir="([^"]+)"[^>]*>(.*?)</article>', page, re.S)
        self.assertCountEqual([row[0] for row in sections], build.locales)
        self.assertEqual(sections[0][0], build.reference)
        self.assertIn('<h2 id="en">', sections[0][3])
        for tag, lang, direction, article in sections:
            with self.subTest(tag=tag):
                self.assertEqual(lang, tag)
                self.assertEqual(direction, build.locales[tag].get("dir", "ltr"))
                self.assertIn(f'<a href="#{tag}" lang="{tag}"', page)
                self.assertIn(f'<time datetime="{build.product["privacyEffective"]}"', article)
                self.assertIn('href="mailto:' + build.product["support"] + '"', article)
                self.assertIn('href="https://privacy.microsoft.com/privacystatement"', article)
                self.assertEqual(article.count("settings.xml"), 2)
                self.assertNotRegex(article, r"\{[a-z]+\}")

    def test_candidate_detects_invalid_payload_blocks(self):
        body = b"u" * 65536 + b"8"
        hashes = [base64.b64encode(hashlib.sha256(part).digest()).decode() for part in (body[:-1], body[-1:])]
        xml = ('<BlockMap HashMethod="http://www.w3.org/2001/04/xmlenc#sha256">'
               f'<File Name="u8Edit.exe" Size="{len(body)}">'
               f'<Block Hash="{hashes[0]}"/><Block Hash="{hashes[1]}"/></File></BlockMap>')
        for data in (body, body[:-1], body + b"x", body[:-1] + b"9"):
            archive = io.BytesIO()
            with zipfile.ZipFile(archive, "w") as package:
                package.writestr("AppxBlockMap.xml", xml)
                package.writestr("u8Edit.exe", data)
            with zipfile.ZipFile(archive) as package:
                if data == body:
                    self.assertEqual(candidate.verify_blocks(package), 2)
                else:
                    with self.assertRaises(ValueError):
                        candidate.verify_blocks(package)

    def test_candidate_uses_the_draft_without_fabricating_a_published_release(self):
        drafts = {tag: dict(d, note="Demo " + tag) for tag, d in build.drafts.items()}
        with patch.object(build, "candidate", "98.0.0"), patch.object(build, "drafts", drafts):
            args = options("all", "--version", "98.0.0", "--locales", "fr", "tl")
            files, records, _ = prepare.plan(args, build)
            manifest = json.loads(files["manifest.json"])
            self.assertEqual(manifest["content"], "candidate")
            self.assertEqual(manifest["latestPublished"], build.latest)
            self.assertIn(b"98.0.0", files["site/fr.html"])
            self.assertIn(b"98.0.0", files["index.html"])
            self.assertNotIn(b"/tag/v98.0.0", files["github/98.0.0/fr.md"])
            self.assertNotIn("github/98.0.0/original.md", files)
            self.assertIn(b"u8Edit.exe", files["github/98.0.0/release.md"])
            self.assertEqual(records["fr"]["note"], build.drafts["fr"]["note"])
            self.assertEqual(len(records["fr"]["fields"]), 30)
            self.assertEqual(records["tl"]["store"], "fil-PH")

    def test_selection_rejected(self):
        for tags in [["fr-FR"], ["fr", "fr"], ["../fr"], ["fil-PH"]]:
            with self.subTest(tags=tags), self.assertRaises(ValueError):
                prepare.selection(options("store", "--version", "unreleased", "--locales", *tags), build)
        with self.assertRaises(ValueError):
            prepare.selection(options("site", "--version", "99.0.0"), build)
        with contextlib.redirect_stderr(io.StringIO()):
            for name in ["..", "x/y", "NUL", ".git", "C:\\", ""]:
                with self.subTest(name=name), self.assertRaises(SystemExit):
                    prepare.arguments(["export", "--platform", "site", "--version", "unreleased", "--name", name])
            with self.assertRaises(SystemExit):
                options("github", "--version", "unreleased", "--site-baseline", "local")

    def test_archive_has_no_draft_or_unselected_pages(self):
        for version in build.versions:
            if build.is_current(version):
                continue
            args = options("all", "--version", version, "--locales", "ar", "fr")
            files, records, _ = prepare.plan(args, build)
            self.assertEqual(list(records), ["ar", "fr"])
            self.assertEqual(set(records["fr"]["fields"]), {"ReleaseNotes"})
            self.assertNotIn("site/index.html", files)
            self.assertIn(b'dir="rtl"', files["site/ar.html"])
            self.assertIn(b'href="fr.html"', files["site/ar.html"])
            self.assertFalse(any(k.endswith(".png") or "unreleased" in k for k in files))
            self.assertEqual(files[f"github/{version}/original.md"].name, "v" + version + ".md")
            rows = list(csv.reader(io.StringIO(files["u8Edit-draft/listings.csv"].decode("utf-8-sig"))))
            self.assertEqual(rows[0][4:], ["ar", "fr-fr"])
            self.assertEqual(len(rows), 2)
            self.assertEqual(rows[1][0], "ReleaseNotes")
            self.assertEqual(rows[1][-1], build.load("releases/fr")[version])

    def test_manual_locales_never_in_store_csv(self):
        manual = ["my"]
        files, records = build.generate(["store"], manual)
        self.assertFalse(any(k.startswith(("u8Edit-draft/", "site/", "github/")) for k in files))
        for tag in manual:
            self.assertIsNone(records[tag]["store"])
            item = json.loads(files[f"review/{tag}.json"])
            self.assertEqual(len(item["gallery"]), 6)
            for key, path in item["fields"].items():
                if path.endswith(".png"):
                    self.assertIn(path.removeprefix("../"), files, key)

    def test_full_subset_site_and_store(self):
        files, records = build.generate(["site", "store"], ["fr", "tl"])
        self.assertFalse(any(k.startswith("github/") for k in files))
        self.assertEqual(files["site/fr.html"].count(b"<option "), 2)
        self.assertNotIn(b'value="index.html"', files["site/fr.html"])
        self.assertIn(b'value="tl.html"', files["site/fr.html"])
        self.assertIn(b"hl=fil-PH", files["site/tl.html"])
        self.assertEqual(records["fr"]["store"], "fr-FR")
        rows = list(csv.reader(io.StringIO(files["u8Edit-draft/listings.csv"].decode("utf-8-sig"))))
        self.assertEqual(rows[0][4:], ["fil-ph", "fr-fr"])
        for row in rows[1:]:
            for i, tag in enumerate(["tl", "fr"], 4):
                self.assertEqual(row[i], records[tag]["fields"][row[0]])
                if row[2] != "Text":
                    self.assertIn(row[i], files)

    def test_published_release_includes_current_media_and_original_notes(self):
        with patch.object(build, "candidate", None):
            version = build.latest
            files, records, _ = prepare.plan(options("all", "--version", version, "--locales", "fr", "ar"), build)
            self.assertEqual(json.loads(files["manifest.json"])["content"], "current")
            for tag in records:
                page = files[f"site/{tag}.html"].decode()
                self.assertIn(f"/download/v{version}/u8Edit.exe", page)
                self.assertIn(build.product["privacy"] + "#" + tag, page)
                self.assertNotIn('id="available"', page)
                self.assertEqual(records[tag]["fields"]["ReleaseNotes"], build.load("releases/" + tag)[version])
                self.assertEqual(page.count('class="thumb"'), 6)
            self.assertIn(f"github/{version}/original.md", files)

    def test_no_recycling_of_published_notes_as_pending(self):
        with patch.object(build, "drafts", {"fr": {"badge": "Essai"}}):
            with self.assertRaisesRegex(ValueError, "No pending release notes"):
                prepare.plan(options("github", "--version", "unreleased", "--locales", "fr"), build)

    def test_new_notes_are_separate_from_published_notes(self):
        drafts = {tag: dict(d, note="Demo " + tag) for tag, d in build.drafts.items()}
        with patch.object(build, "drafts", drafts), patch.object(build, "candidate", None):
            self.assertEqual(build.review_version(), "unreleased")
            for version, note in [("unreleased", "Demo fr"), (build.latest, build.load("releases/fr")[build.latest])]:
                files, records, _ = prepare.plan(options("all", "--version", version, "--locales", "fr"), build)
                self.assertEqual(records["fr"]["fields"]["ReleaseNotes"], note)
                self.assertIn(note.encode(), files[f"github/{version}/release.md"])
                self.assertEqual(b"Demo fr" in files["site/fr.html"], version == "unreleased")

    def test_plan_and_export(self):
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            with patch.object(build, "OUTPUT", root), patch.object(build, "materialize", side_effect=AssertionError):
                files, records, _ = prepare.plan(options("github", "--version", build.latest), build)
                self.assertEqual(len(records), 53)
                self.assertFalse(list(root.iterdir()))
                self.assertFalse(any(k.startswith(("site/", "u8Edit-draft/", "review/")) for k in files))
                self.assertEqual(files[f"github/{build.latest}/release.md"].decode().count("## "), 53)
            folder = prepare.export(root, "first", files, build)
            with self.assertRaises(FileExistsError):
                prepare.export(root, "first", files, build)
            self.assertEqual((folder / "index.html").read_bytes(), files["index.html"])
            files["index.html"] = b"changed"
            with self.assertRaises(ValueError):
                prepare.export(root, "second", files, build)
            self.assertEqual(list(root.iterdir()), [folder])

    def test_warning_blocks_export(self):
        report = prepare.validate.Report()
        report.warnings.append(dict(tag="fr", area="test", issue="incomplete"))
        with patch.object(prepare.validate, "validate", return_value=report), patch.object(prepare, "plan") as plan, \
                patch.object(sys, "argv", ["prepare", "export", "--platform", "all", "--version", "unreleased"]), \
                contextlib.redirect_stderr(io.StringIO()), self.assertRaises(ValueError):
            prepare.main()
        plan.assert_not_called()


class ComparisonTests(unittest.TestCase):
    def test_public_snapshot_is_partial(self):
        path = self.root / "public.json"
        path.write_bytes(prepare.json_bytes(dict(source="public", product=reader.STORE_ID,
                                                listings={"fr-fr": {"Title": "u8Edit"}})))
        report = compare.store(path, {"fr": dict(store="fr-FR", fields=dict(Title="u8Edit", SearchTerm1="test")),
                                      "ar": dict(store="ar", fields=dict(Title="u8Edit"))})
        self.assertEqual(report["matched"], 1)
        self.assertFalse(report["differences"])
        self.assertEqual(set(report["unverified"]), {"ar/Store", "fr-fr/SearchTerm1"})
        self.assertNotIn("Partner Center", report["source"])

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)

    def test_store_defaults_changes_and_omissions(self):
        path = self.root / "current.csv"
        path.write_bytes(build.table([
            ["Field", "ID", "Type (Type)", "default", "FR-fr", "ja"],
            ["Title", "4", "Text", "u8Edit", "", ""],
            ["Description", "2", "Text", "", "<script>old</script>", ""],
            ["DesktopScreenshot1", "100", "Relative path (or URL to file in Partner Center)", "",
             "https://example.invalid/?sig=secret", ""],
            ["Trailer", "999", "Text", "", "", ""]]))
        report = compare.store(path, {
            "fr": dict(store="fr-FR", fields=dict(Description="new", Title="u8Edit", DesktopScreenshot1="x",
                                                 Feature1="extra")),
            "ar": dict(store="ar", fields=dict(Title="u8Edit")),
            "my": dict(store=None)})
        self.assertEqual(report["matched"], 1)
        self.assertEqual([d["key"] for d in report["differences"]], ["fr-fr/Description", "ar"])
        self.assertEqual(set(report["preserved"]), {"ja", "Trailer"})
        self.assertEqual(set(report["unverified"]), {"fr-fr/DesktopScreenshot1", "my/Store", "fr-fr/Feature1"})
        rendered = preview.comparisons({"store": report})
        self.assertNotIn("secret", rendered)
        self.assertNotIn("<script>", rendered)
        self.assertIn("&lt;script&gt;", rendered)

    def test_only_empty_full_width_separator_rows_are_ignored(self):
        path = self.root / "fields.csv"
        header = "Field,ID,Type (Type),default,fr-fr\nTitle,4,Text,,u8Edit\n"
        path.write_text(header + ",,,,\n", encoding="utf-8")
        columns, _ = compare.listing_columns(path)
        self.assertEqual(columns, {"fr-fr": {"Title": "u8Edit"}})
        for separator in [",,,", ",,,,x", ",,,,,"]:
            path.write_text(header + separator + "\n", encoding="utf-8")
            with self.assertRaises(ValueError):
                compare.listing_columns(path)

    def test_malformed_csv(self):
        path = self.root / "bad.csv"
        header = "Field,ID,Type (Type),default,fr-fr"
        for data in ["", header + ",FR-FR\nTitle,4,Text,,x,x", header + "\nTitle,5,Text,,x",
                     header + "\nTitle,4,Text,,x\nTitle,4,Text,,x", header + "\nTitle,4,Text,"]:
            path.write_text(data, encoding="utf-8")
            with self.subTest(data=data), self.assertRaises(ValueError):
                compare.listing_columns(path)

    def test_store_only_published_and_no_credentials(self):
        app = dict(id=reader.STORE_ID, lastPublishedApplicationSubmission=dict(id="123"),
                   pendingApplicationSubmission=dict(id="456"))
        listing = dict(description="test", features=["one"], keywords=["two"], images=[
            dict(imageType="Icon", description="icon"),
            dict(imageType="Screenshot", description="caption", url="private")])
        submission = dict(id="123", listings={"fr-fr": dict(baseListing=listing, platformOverrides={"Xbox": {}})},
                          fileUploadUrl="private")
        with patch.object(reader, "get_json", side_effect=[app, submission]) as get:
            data = reader.published_store("token")
        self.assertEqual([c.args[0] for c in get.call_args_list],
                         [reader.STORE_URL, reader.STORE_URL + "/submissions/123"])
        path = self.root / "store.json"
        path.write_bytes(prepare.json_bytes(data))
        for value in (b"private", b"token", b"456"):
            self.assertNotIn(value, path.read_bytes())
        report = compare.store(path, {"fr": dict(store="fr-FR", fields=dict(
            Description="test", DesktopScreenshotCaption1="caption", Feature1="one", SearchTerm1="two"))})
        self.assertEqual(report["matched"], 4)
        self.assertEqual(report["preserved"], ["fr-fr/platformOverrides"])
        with patch.object(reader, "get_json", return_value=dict(id=reader.STORE_ID)), self.assertRaises(ValueError):
            reader.published_store("token")

    def test_get_only_without_redirect(self):
        with patch.object(reader.urllib.request, "build_opener") as opener:
            opener.return_value.open.return_value.__enter__.return_value = io.BytesIO(b"{}")
            reader.get_json(reader.STORE_URL, "fake")
            request = opener.return_value.open.call_args.args[0]
            self.assertEqual(request.get_method(), "GET")
            self.assertIsNone(request.data)
            self.assertIsNone(opener.call_args.args[0].redirect_request())
            with self.assertRaises(ValueError):
                reader.get_json(reader.GITHUB_URL, "fake")

    def test_release_identity_and_drift(self):
        tag = "v" + build.latest
        path = self.root / "current.json"
        body = build.read(PUB / "history/github" / (tag + ".md")).rstrip("\n").replace("\n", "\r\n")
        data = dict(tagName=tag, url=reader.REPOSITORY + "/releases/tag/" + tag, isDraft=False, body=body)
        path.write_bytes(prepare.json_bytes(data))
        self.assertEqual(compare.github(path, "unreleased")["matched"], 1)
        path.write_bytes(prepare.json_bytes(dict(data, body="edited")))
        self.assertEqual(compare.github(path, build.latest)["differences"][0]["before"], "edited")
        for change in [dict(isDraft=True), dict(url="other"), dict(tagName="v0")]:
            with self.assertRaises(ValueError):
                reader.github_release(dict(data, **change), tag)

    def test_local_site_diff(self):
        (self.root / "fr.html").write_bytes(b"edited")
        (self.root / "site.css").write_bytes(b"same")
        report = compare.site(self.root, {"site/fr.html": b"local", "site/site.css": b"same",
                                          "site/ar.html": b"new", "coverage.csv": b"unused"})
        self.assertEqual(report["matched"], 1)
        self.assertEqual([r["key"] for r in report["differences"]], ["site/fr.html", "site/ar.html"])
