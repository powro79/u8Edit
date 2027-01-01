using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text.RegularExpressions;

namespace EditorIntegration
{
    internal static class LocalizationTests
    {
        internal static void Run(Action<bool, string> check)
        {
            var locales = UiLocale.All;
            var resources = typeof(UserGuide).Assembly.GetManifestResourceNames();
            bool hex = typeof(UserGuide).Assembly.GetType("ZeroXEdit.MainForm") != null;
            if (hex) check(resources.Contains("ZeroXEdit.LICENSE"), "Embedded 0xEdit license");
            string[] shortcuts = { "Ctrl+O", "Ctrl+N", "Ctrl+S", "Ctrl+Shift+S", "Ctrl+Z",
                                   "Ctrl+Y", "Ctrl+F", "Ctrl+H", "Microsoft Store" };
            string[] technical = hex
                ? new[] { "Tab", "Insert", "ASCII", "Ctrl+E", "Ctrl+Shift+F", "49 44 ?? 00", "Esc",
                          "Ctrl+G", "SHA-256", "Ctrl+Shift+C", "Shift+F7" }
                : new[] { "Shift+F3", "Markdown", "Mermaid", "Microsoft Edge WebView2 Runtime", "HTML", "PDF", "GCM" };
            foreach (var locale in locales)
            {
                var guide = new UserGuide(locale);
                check(resources.Contains("localization/" + locale.Tag + ".resources"),
                      "Embedded UI catalog " + locale.Tag);
                check(resources.Contains("help/" + locale.Tag + ".md") &&
                      !string.IsNullOrWhiteSpace(guide.Title) &&
                      shortcuts.Concat(technical).All(guide.Body.Contains),
                      "Embedded guide and command examples " + locale.Tag);
            }
            check(locales.Count == 53 && locales.Select(l => l.Tag.Split('-')[0]).Distinct().Count() == 47,
                  "Target locales and languages");
            check(UiLocale.Reference.Tag == "en-US", "Reference language");
            check(locales.Select(l => l.NativeName).Distinct().Count() == locales.Count, "Distinct native names");
            foreach (var locale in locales)
            {
                check(Regex.IsMatch(locale.Tag, @"^[a-z]{2}(?:-([A-Z]{2}|[0-9]{3}|[A-Z][a-z]{3}))?$") &&
                      Regex.IsMatch(locale.Script, @"^[A-Z][a-z]{3}$") &&
                      !string.IsNullOrWhiteSpace(locale.NativeName) && !locale.NativeName.Contains("\uFFFD"),
                      "Locale metadata " + locale.Tag);
                check(UiLocale.Resolve(locale.Tag.ToLowerInvariant(), "de-DE") == locale,
                      "Canonical tag takes priority " + locale.Tag);
                check(locale.RightToLeft == new[] { "ar", "fa", "pa-Arab", "ur" }.Contains(locale.Tag),
                      "Text direction " + locale.Tag);
            }

            check(UiLocale.Resolve(null) == UiLocale.Reference &&
                  UiLocale.Resolve("invalid", "", "xx-YY") == UiLocale.Reference, "Unknown language fallback");
            check(UiLocale.Resolve("de", "fr-FR").Tag == "de" &&
                  UiLocale.Resolve(null, "xx", "fr_BE", "de").Tag == "fr", "Preference and ordered system languages");
            check(UiLocale.Resolve("fr-FR-u-nu-latn").Tag == "fr" &&
                  UiLocale.Resolve("en-AU").Tag == "en-GB" &&
                  UiLocale.Resolve("en").Tag == "en-US", "Windows variants");
            check(UiLocale.Resolve("es-MX").Tag == "es-419" &&
                  UiLocale.Resolve("es-Latn-AR").Tag == "es-419" &&
                  UiLocale.Resolve("es").Tag == "es-ES" &&
                  UiLocale.Resolve("pt-AO").Tag == "pt-PT" &&
                  UiLocale.Resolve("pt-BR").Tag == "pt-BR", "Regional defaults");
            check(UiLocale.Resolve("zh-HK").Tag == "zh-Hant" &&
                  UiLocale.Resolve("zh-Hans-TW").Tag == "zh-Hans" &&
                  UiLocale.Resolve("zh-CHT").Tag == "zh-Hant" &&
                  UiLocale.Resolve("pa-PK").Tag == "pa-Arab" &&
                  UiLocale.Resolve("pa-IN").Tag == "pa-Guru" &&
                  UiLocale.Resolve("uz-Cyrl-UZ").Tag == "uz-Cyrl", "Distinct scripts");
            check(UiLocale.Resolve(null, "pa-Deva-IN", "zh-Latn", "uz-AF", "fr").Tag == "fr",
                  "Unsupported or ambiguous scripts do not select a different script");
            check(UiLocale.Resolve(null, "fil-PH", "tl-PH").Tag == "tl" &&
                  UiLocale.Resolve("fil-PH", "it").Tag == "tl" && UiLocale.Resolve("en-IN").Tag == "en-GB", "Regional display languages");

            CheckCounts(check);
            CheckLanguageSelection(check);
            var embedded = new LocalizedText(UiLocale.Reference);
            check(embedded.Format("Explorer.EditWith", "Editor") == "Edit with Editor" &&
                  embedded.Count("Search.Matches", 1) == "1 match" &&
                  embedded.Count("Search.Matches", 2) == "2 matches", "Embedded reference and placeholders");
            var english = Catalog("Probe", "A {0:N1}", "OnlyReference", "B", "Blank", "C");
            var other = Catalog("Probe", "Ω {0:N1}", "Blank", "   ", "Stale", "X");
            Func<string, Stream> open = path =>
            {
                if (path == "localization/en-US.resources") return new MemoryStream(english);
                if (path == "localization/fr.resources") return new MemoryStream(other);
                return null;
            };
            var culture = CultureInfo.CurrentCulture;
            var text = new LocalizedText(UiLocale.Resolve("fr-CA"), open);
            check(text.Format("Probe", 1234.5) == "Ω " + 1234.5.ToString("N1", culture) &&
                  CultureInfo.CurrentCulture.Equals(culture), "Translated format keeps regional preferences");
            check(text["OnlyReference"] == "B" && text["Blank"] == "C", "Per-key fallback");
            check(new LocalizedText(UiLocale.Resolve("ar"), open)["Probe"] == "A {0:N1}", "Missing catalog");
            Missing(() => text["Stale"], check);
            Missing(() => text["probe"], check);
            Missing(() => new LocalizedText(UiLocale.Reference, path => null), check);
        }

        private static void CheckLanguageSelection(Action<bool, string> check)
        {
            var region = CultureInfo.CurrentCulture;
            try
            {
                Ui.Start("fr");
                check(Ui.Language.Tag == "fr" && Ui.Text["File.Save"] == "Enregistrer" &&
                      Ui.Preference == Ui.Language, "Manual UI language overrides Windows");
                Ui.Initialize(null, "xx", "fr-BE");
                check(Ui.Preference == null && Ui.Text.Count("Search.Matches", 2) == "2 occurrences",
                      "Automatic UI language follows the ordered Windows list");
                UiLocale persisted = null;
                Ui.Save(UiLocale.Resolve("ar"), selected => persisted = selected);
                check(persisted == Ui.Preference && Ui.Language.Tag == "fr",
                      "Saving the next language preserves the active editing session");
                Ui.Initialize(persisted.Tag, "fr");
                check(Ui.Language.RightToLeft && Ui.Technical("0xA1") == "\u20660xA1\u2069",
                      "Technical display values remain LTR in RTL locales");
                Ui.Save(null, selected => persisted = selected);
                Ui.Initialize(null, "xx");
                check(persisted == null && Ui.Language == UiLocale.Reference &&
                      CultureInfo.CurrentCulture.Equals(region), "Automatic reset keeps the regional format");
                foreach (var locale in UiLocale.All)
                {
                    Ui.Initialize(locale.Tag);
                    check(Ui.Text.Format("Explorer.EditWith", "Editor").Contains("Editor") &&
                          Ui.Text.Format("File.SaveChanges", "a_b & {0}.txt").Contains("a_b & {0}.txt") &&
                          Ui.Text["Menu.View"].Length > 0 && Ui.ThemeName("Black & White").Length > 0,
                          "Localized UI and literal arguments " + locale.Tag);
                }
            }
            finally { Ui.Initialize(null, UiLocale.Reference.Tag); }
        }

        private static void CheckCounts(Action<bool, string> check)
        {
            foreach (var locale in UiLocale.All)
                check(new long[] { 0, 1, 2, 3, 5, 11, 21, 1000000, long.MaxValue }.All(n =>
                    !string.IsNullOrEmpty(Cardinals.Category(locale.PluralRule, n))), "Count rule " + locale.Tag);

            var reference = Catalog("Items.one", "one {0}", "Items.other", "other {0}",
                                    "Scope.other.one", "{0} matches in {1} document",
                                    "Scope.other.other", "{0} matches in {1} documents");
            var partial = Catalog("Items.two", "dual {0}", "Items.few", "  ", "Items.many", "many {0}",
                                  "Scope.two.one", "{1} / {0}");
            Func<string, Stream> open = path => new MemoryStream(
                path == "localization/en-US.resources" ? reference : partial);
            var arabic = new LocalizedText(UiLocale.Resolve("ar"), open);
            check(arabic.Count("Items", 2) == "dual 2" && arabic.Count("Items", 11) == "many 11",
                  "Target can require categories absent in English");
            check(arabic.Count("Items", 0) == "other 0" && arabic.Count("Items", 3) == "other 3" &&
                  new LocalizedText(UiLocale.Resolve("ja"), open).Count("Items", 1) == "one 1",
                  "Missing or blank count form uses the reference language rule");
            check(arabic.Count("Scope", 2, 1) == "1 / 2" &&
                  arabic.Count("Scope", 5, 2) == "5 matches in 2 documents",
                  "Multiple counts allow reordering and fall back as a complete message");

            Func<string, long, string> form = (tag, count) => Cardinals.Category(UiLocale.Resolve(tag).PluralRule, count);
            check(form("ar", 0) == "zero" && form("ar", 102) == "other" && form("ar", 103) == "few", "Arabic");
            check(form("pt-BR", 0) == "one" && form("pt-PT", 0) == "other" &&
                  form("fr", 1000000) == "many" && form("es-419", 2000000) == "many", "Regional and million rules");
            check(form("mt", 2) == "two" && form("mt", 102) == "other" &&
                  form("ga", 6) == "few" && form("ga", 7) == "many", "Maltese and Irish boundaries");
            check(form("pl", 21) == "many" && form("ru", 21) == "one" && form("uk", 12) == "many" &&
                  form("hr", 12) == "other" && form("sl", 102) == "two" && form("sk", 22) == "other", "Slavic counts");
            check(form("lv", 11) == "zero" && form("lt", 11) == "other" &&
                  form("ro", 101) == "few" && form("tl", 16) == "other", "Other integer boundaries");
        }

        private static byte[] Catalog(params string[] pairs)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new ResourceWriter(stream))
                    for (int i = 0; i < pairs.Length; i += 2)
                        writer.AddResource(pairs[i], pairs[i + 1]);
                return stream.ToArray();
            }
        }

        private static void Missing(Func<object> read, Action<bool, string> check)
        {
            try { read(); }
            catch (MissingManifestResourceException) { check(true, "Missing reference detected"); return; }
            throw new Exception("Missing reference should be reported");
        }
    }
}
