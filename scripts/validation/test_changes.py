"""Translation maintenance on small in-memory revisions, without Git or network access."""
from copy import deepcopy
import json
from pathlib import Path
import tempfile
import unittest

from changes import changes, inventory, pending, review


def sample():
    return {
        "localization/locales.xml": '<locales reference="en-US"><locale tag="en-US"/><locale tag="fr"/></locales>',
        "localization/strings/en-US.resx": '<root><data name="File.Save"><value>Save</value></data></root>',
        "localization/strings/fr.resx": '<root><data name="File.Save"><value>Enregistrer</value></data></root>',
        "docs/help/en-US.md": "# Help\n\nSave a file.",
        "docs/help/fr.md": "# Aide\n\nEnregistrer un fichier.",
        "publication/locales/en-US.json": '{"web":{"free":"Free"},"description":["One","Two"]}',
        "publication/locales/fr.json": '{"web":{"free":"Gratuit"},"description":["Un","Deux"]}',
        "publication/releases/en-US.json": '{"1.2.3":"Fixed"}',
        "publication/releases/fr.json": '{"1.2.3":"Corrigé"}',
        "publication/history/github/v1.2.3.md": "Original",
        "publication/releases/unreleased.json": '{"fr":{"note":"Bientôt"},"en-US":{"note":"Soon"}}',
    }


class IncrementalTests(unittest.TestCase):
    def setUp(self):
        self.files = sample()
        self.before = inventory(self.files)
        self.after = deepcopy(self.before)

    def test_no_source_rewrite_or_format_noise(self):
        self.files["publication/locales/fr.json"] = '{ "description": ["Un", "Deux"], "web": {"free":"Gratuit"} }'
        self.files["docs/help/fr.md"] += "\n"
        self.assertEqual(changes(self.before, inventory(self.files)), [])

    def test_add_edit_delete_and_target_only(self):
        en, fr = self.after["en-US"], self.after["fr"]
        en["ui.File.New"] = "New"
        del en["listing.description.2"]
        en["guide.1"] = "Save your document."
        fr["draft.note"] = "Prochainement"
        rows = changes(self.before, self.after)
        by_key = {(r["tag"], r["key"]): r for r in rows}
        self.assertEqual(len(rows), 7)
        self.assertEqual(by_key["en-US", "ui.File.New"]["status"], "added")
        self.assertEqual(by_key["fr", "ui.File.New"]["status"], "missing")
        self.assertEqual(by_key["fr", "listing.description.2"]["status"], "obsolete")
        self.assertEqual(by_key["fr", "draft.note"]["status"], "changed")
        self.assertEqual(by_key["fr", "guide.1"]["status"], "unchanged")
        self.assertIn("MSIX", by_key["fr", "guide.1"]["affects"])
        del fr["listing.description.2"]
        removed = [r for r in changes(self.before, self.after) if r["status"] == "removed"]
        self.assertEqual(len(removed), 2)
        self.assertEqual([r["tag"] for r in removed if pending(r)], ["en-US"])

    def test_context_and_missing_locale(self):
        self.files["localization/strings/en-US.resx"] = self.files["localization/strings/en-US.resx"].replace(
            "</data>", "<comment>Menu command</comment></data>")
        self.files["localization/locales.xml"] = self.files["localization/locales.xml"].replace(
            "</locales>", '<locale tag="de"/></locales>')
        rows = changes(self.before, inventory(self.files))
        self.assertEqual([r["status"] for r in rows if r["tag"] == "fr"], ["unchanged"])
        missing = [r for r in rows if r["tag"] == "de"]
        self.assertEqual(len(missing), len(self.before["en-US"]))
        self.assertTrue(all(r["status"] == "missing" for r in missing))

    def test_plural_family(self):
        for tag, forms in [("en-US", ["one", "other"]), ("fr", ["one", "many", "other"])]:
            raw = "".join(f'<data name="Search.Matches.{f}"><value>{f}</value></data>' for f in forms)
            self.files[f"localization/strings/{tag}.resx"] = f"<root>{raw}</root>"
        old = inventory(self.files)
        new = deepcopy(old)
        new["en-US"]["ui.Search.Matches"]["one"] = "revised"
        self.assertEqual([r["status"] for r in changes(old, new)], ["changed", "unchanged"])
        del new["fr"]["ui.Search.Matches"]["many"]
        self.assertEqual(changes(old, new)[1]["status"], "missing")

    def test_release_archive_and_product(self):
        self.files["publication/history/github/v1.2.3.md"] = "Edited"
        self.files["publication/product.json"] = '{"store":{"id":"product"}}'
        rows = changes(self.before, inventory(self.files))
        self.assertEqual([r["key"] for r in rows if r["tag"] == "fr"], ["release.1.2.3"])
        self.assertEqual({r["key"] for r in rows if r["tag"] == "shared"},
                         {"original.1.2.3", "product.store.id"})

    def test_policy_is_scoped_and_conservative_on_structure_change(self):
        parts = ["# Policy", "intro", "## Files", "open", "save", "preview", "## Settings",
                 "settings", "import", "delete", "## Services", "services", "contact"]
        self.files["PRIVACY.md"] = "\n\n".join(parts)
        self.files["publication/privacy/fr.json"] = json.dumps(
            {k: "texte" for k in ("processing", "files", "preferences", "control", "services", "preview")})
        old = inventory(self.files)
        self.files["PRIVACY.md"] = self.files["PRIVACY.md"].replace("import", "migration")
        self.assertEqual([r["key"] for r in changes(old, inventory(self.files)) if r["tag"] == "fr"],
                         ["privacy.control", "privacy.preferences"])
        self.files["PRIVACY.md"] += "\n\nnew paragraph"
        self.assertEqual(len(changes(old, inventory(self.files))), 12)

    def test_decisions_are_explicit_and_expire_on_either_edit(self):
        with tempfile.TemporaryDirectory() as folder:
            log = Path(folder) / "reviews.json"
            self.after["en-US"]["ui.File.Save"] = "Save now"
            rows = changes(self.before, self.after)
            with self.assertRaises(ValueError):
                review(rows, log, [("fr", "ui.File.Save")], "")
            review(rows, log, [("fr", "ui.File.Save")], "Context already clear")
            reread = changes(self.before, self.after)
            review(reread, log, [], "")
            self.assertEqual([r["tag"] for r in reread if pending(r)], ["en-US"])
            for tag in ("fr", "en-US"):
                edited = deepcopy(self.after)
                edited[tag]["ui.File.Save"] += "!"
                rows = changes(self.before, edited)
                review(rows, log, [], "")
                self.assertTrue(all(map(pending, rows)))

    def test_missing_and_orphan_cannot_be_approved(self):
        del self.after["fr"]["ui.File.Save"]
        del self.after["en-US"]["guide.1"]
        with tempfile.TemporaryDirectory() as folder:
            log = Path(folder) / "reviews.json"
            for key in ["ui.File.Save", "guide.1", "unknown"]:
                with self.subTest(key=key), self.assertRaises(ValueError):
                    review(changes(self.before, self.after), log, [("fr", key)], "review")
            self.assertFalse(log.exists())

    def test_duplicate_keys_rejected(self):
        self.files["publication/locales/en-US.json"] = '{"title":"X","title":"Y"}'
        with self.assertRaises(ValueError):
            inventory(self.files)
