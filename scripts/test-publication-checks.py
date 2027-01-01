"""Exercise Store validation on synthetic CSV files without Partner Center credentials."""
import csv
from pathlib import Path
import runpy
import tempfile
import unittest

check = runpy.run_path(str(Path(__file__).with_name("check-publication.py")))


class ListingTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.csv = Path(folder.name) / "export.csv"
        self.header = ["Field", "ID", "Type (Type)", "default", "en-us", "fr-fr"]
        self.codes = {"en-us", "fr-fr"}
        self.fields = {"Title": "Demo", "Description": "Description", "ReleaseNotes": "New",
                       "DesktopScreenshot1": "https://example.org/a", "DesktopScreenshotCaption1": "A",
                       "DesktopScreenshot2": "https://example.org/b", "DesktopScreenshotCaption2": "B"}
        self.expected = self.csv.with_name("expected.csv")
        self.write(self.expected)

    def write(self, path, extra=()):
        with path.open("w", encoding="utf-8-sig", newline="") as stream:
            out = csv.writer(stream)
            out.writerow(self.header)
            out.writerows([[key, "", "", "", value, value] for key, value in self.fields.items()])
            out.writerows(extra)

    def compare(self):
        check["compare"](self.expected, self.csv, self.codes)

    def test_blank_group_separators_and_reordered_images(self):
        for prefix in ("DesktopScreenshot", "DesktopScreenshotCaption"):
            a, b = prefix + "1", prefix + "2"
            self.fields[a], self.fields[b] = self.fields[b], self.fields[a]
        self.write(self.csv, [[""] * 6] * 24)
        self.compare()

    def test_invalid_rows(self):
        for row in (["Title"] + [""] * 5, [""] * 5 + ["orphan"], ["ShortDescription"]):
            with self.subTest(row=row), self.assertRaises(ValueError):
                self.write(self.csv, [row])
                self.compare()

    def test_batch_coverage_and_extra_files(self):
        folder = self.expected.parent / "part1"
        folder.mkdir()
        self.write(folder / "listings.csv")
        check["batches"](self.expected.parent, self.codes)
        (folder / "unrelated.txt").write_text("extra", encoding="utf-8")
        with self.assertRaises(ValueError):
            check["batches"](self.expected.parent, self.codes)

    def test_missing_market(self):
        self.header[-1] = "EN-US"
        self.write(self.csv)
        with self.assertRaises(ValueError):
            self.compare()

    def test_swapped_captions_without_images(self):
        self.fields.update(DesktopScreenshotCaption1="B", DesktopScreenshotCaption2="A")
        self.write(self.csv)
        with self.assertRaises(ValueError):
            self.compare()


if __name__ == "__main__":
    unittest.main()
