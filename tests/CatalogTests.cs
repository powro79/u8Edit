using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Xml.Linq;
using EditorIntegration;

namespace U8Edit
{
    internal static class CatalogTests
    {
        private static readonly string[] Counts = { "Search.Matches", "Search.Replaced" };

        private static Dictionary<string, string> Read(UiLocale locale)
        {
            string path = "localization/" + locale.Tag + ".resources";
            using (var stream = typeof(LocalizedText).Assembly.GetManifestResourceStream(path))
            using (var reader = new ResourceReader(stream))
                return reader.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value);
        }

        internal static void Run(Action<bool, string> check)
        {
            var assembly = typeof(LocalizedText).Assembly;
            using (var stream = assembly.GetManifestResourceStream("localization/locales.xml"))
            {
                foreach (var item in XElement.Load(stream).Elements("locale"))
                {
                    string tag = (string)item.Attribute("tag");
                    var aliases = ((string)item.Attribute("aliases") ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string alias in aliases)
                        check(UiLocale.Resolve(null, "xx", alias.ToLowerInvariant().Replace('-', '_')).Tag == tag,
                              "Windows alias " + alias + " for " + tag);
                }
            }

            var english = Read(UiLocale.Reference);
            var fixedKeys = english.Keys.Where(k => !Counts.Any(c => k.StartsWith(c + ".", StringComparison.Ordinal))).ToArray();
            var samples = Enumerable.Range(0, 200).Select(i => (long)i)
                .Concat(new long[] { 999999, 1000000, 1000001, 2000000, long.MaxValue }).ToArray();
            var culture = CultureInfo.CurrentCulture;
            foreach (var locale in UiLocale.All)
            {
                var bundle = Read(locale);
                var actual = new LocalizedText(locale);
                // Simulate an absent catalog without changing any files or the active UI.
                var fallback = new LocalizedText(locale, path =>
                    path == "localization/en-US.resources" ? assembly.GetManifestResourceStream(path) : null);
                var covered = new HashSet<string>();
                foreach (string key in fixedKeys)
                {
                    string raw;
                    if (!bundle.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw) ||
                        actual[key] != raw || fallback[key] != english[key] ||
                        actual.Format(key, 12345L, 6789L) != string.Format(culture, raw, 12345L, 6789L))
                        throw new Exception("Embedded text, format or fallback failed for " + locale.Tag + "/" + key);
                    covered.Add(key);
                }
                check(fixedKeys.Length > 0, "Compiled strings and English fallback " + locale.Tag);

                foreach (string name in Counts)
                {
                    foreach (long n in samples)
                    {
                        string key = name + "." + Cardinals.Category(locale.PluralRule, n);
                        string referenceKey = name + (n == 1 ? ".one" : ".other");
                        string raw;
                        if (!bundle.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw) ||
                            actual.Count(name, n) != string.Format(culture, raw, n) ||
                            fallback.Count(name, n) != string.Format(culture, english[referenceKey], n))
                            throw new Exception("Compiled plural or fallback failed for " + locale.Tag + "/" + key + " at " + n);
                        covered.Add(key);
                    }
                }
                check(covered.SetEquals(bundle.Keys), "All compiled keys reachable in " + locale.Tag);
            }
        }
    }
}
