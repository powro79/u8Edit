using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EditorIntegration
{
    // One entry per target, independent of installed language packs and numeric LCIDs.
    internal sealed class UiLocale
    {
        internal readonly string Tag, NativeName, Script, PluralRule;
        internal readonly bool RightToLeft;

        internal static readonly ReadOnlyCollection<UiLocale> All;
        internal static readonly UiLocale Reference;
        private static readonly Dictionary<string, UiLocale> matches =
            new Dictionary<string, UiLocale>(StringComparer.OrdinalIgnoreCase);

        private static string Required(XElement element, string attribute)
        {
            string value = (string)element.Attribute(attribute);
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidDataException("localization/locales.xml: missing " + attribute + " on " + element.Name);
            return value;
        }

        private UiLocale(XElement entry)
        {
            Tag = Required(entry, "tag");
            NativeName = Required(entry, "name");
            Script = Required(entry, "script");
            PluralRule = Required(entry, "plural");
            RightToLeft = (string)entry.Attribute("dir") == "rtl";
        }

        static UiLocale()
        {
            XElement root;
            using (var stream = typeof(UiLocale).Assembly.GetManifestResourceStream("localization/locales.xml"))
                root = XElement.Load(stream);

            var locales = new List<UiLocale>();
            foreach (var entry in root.Elements("locale"))
            {
                var locale = new UiLocale(entry);
                locales.Add(locale);
                matches.Add(locale.Tag, locale);
                string aliases = (string)entry.Attribute("aliases") ?? "";
                foreach (string alias in aliases.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    matches.Add(alias, locale);
            }
            All = locales.AsReadOnly();
            Reference = matches[Required(root, "reference")];
        }

        // Match Windows language tags, without using the user's country or changing CurrentCulture.
        internal static UiLocale Match(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            tag = tag.Trim().Replace('_', '-');
            UiLocale locale;
            if (matches.TryGetValue(tag, out locale)) return locale;

            var parts = Regex.Match(tag,
                @"\A([a-zA-Z]{2,3})(?:-([a-zA-Z]{4}))?(?:-([a-zA-Z]{2}|[0-9]{3}))?(?:-[uUxX](?:-[a-zA-Z0-9]{2,8})+)?\z");
            if (!parts.Success) return null;
            string language = parts.Groups[1].Value;
            string script = parts.Groups[2].Value;
            string region = parts.Groups[3].Value;

            // An explicit script wins over the territory, even for e.g. zh-Hant-CN.
            if (script.Length != 0 && matches.TryGetValue(language + "-" + script, out locale))
                return locale;
            if (region.Length == 0 || !matches.TryGetValue(language + "-" + region, out locale))
            {
                if (!matches.TryGetValue(language, out locale)) return null;
                // A region outside the aliases of a multi-script language is ambiguous.
                if (region.Length != 0 && locale.Tag.EndsWith("-" + locale.Script, StringComparison.Ordinal))
                    return null;
            }

            return script.Length == 0 || string.Equals(script, locale.Script, StringComparison.OrdinalIgnoreCase)
                ? locale : null;
        }

        internal static UiLocale Resolve(string preference, params string[] systemLanguages)
        {
            var selected = Match(preference);
            if (selected != null) return selected;
            if (systemLanguages == null) return Reference;
            foreach (string language in systemLanguages)
            {
                selected = Match(language);
                if (selected != null) return selected;
            }
            return Reference;
        }
    }

    // One immutable bundle per language selection. Read only the chosen catalog and its reference.
    internal sealed class LocalizedText
    {
        private readonly UiLocale language;
        private readonly Dictionary<string, string> reference, translated;

        internal LocalizedText(UiLocale locale)
            : this(locale, typeof(LocalizedText).Assembly.GetManifestResourceStream) { }

        internal LocalizedText(UiLocale locale, Func<string, Stream> open)
        {
            language = locale;
            reference = Read(open, UiLocale.Reference);
            if (locale != UiLocale.Reference) translated = Read(open, locale);
        }

        private static Dictionary<string, string> Read(Func<string, Stream> open, UiLocale locale)
        {
            var strings = new Dictionary<string, string>(StringComparer.Ordinal);
            string path = "localization/" + locale.Tag + ".resources";
            using (var stream = open(path))
            {
                if (stream == null)
                {
                    if (locale == UiLocale.Reference) throw new MissingManifestResourceException(path);
                    return null;
                }
                using (var reader = new ResourceReader(stream))
                {
                    var entries = reader.GetEnumerator();
                    while (entries.MoveNext())
                    {
                        string key = (string)entries.Key;
                        string value = (string)entries.Value;
                        if (string.IsNullOrWhiteSpace(value)) continue;
                        strings.Add(key, value);
                    }
                }
            }
            return strings;
        }

        private string Lookup(string sourceKey, string targetKey)
        {
            string source, value;
            if (!reference.TryGetValue(sourceKey, out source)) throw new MissingManifestResourceException(sourceKey);
            return translated != null && translated.TryGetValue(targetKey, out value) ? value : source;
        }

        internal string this[string key] { get { return Lookup(key, key); } }

        // Append one category per count, in placeholder order, even when the
        // translation changes the word order (e.g. matches in documents).
        private static string CountKey(string key, UiLocale locale, long[] counts)
        {
            foreach (long count in counts)
                key += "." + Cardinals.Category(locale.PluralRule, count);
            return key;
        }

        internal string Count(string key, params long[] counts)
        {
            if (counts == null || counts.Length == 0) throw new ArgumentException("Expected a count.", "counts");
            // A missing Arabic "two" needs English "other". Recompute on fallback.
            string source = CountKey(key, UiLocale.Reference, counts);
            string target = CountKey(key, language, counts);
            return string.Format(CultureInfo.CurrentCulture, Lookup(source, target),
                                 Array.ConvertAll(counts, n => (object)n));
        }

        internal string Format(string key, params object[] arguments)
        {
            return string.Format(CultureInfo.CurrentCulture, this[key], arguments);
        }
    }
}
