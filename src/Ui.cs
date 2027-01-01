using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace EditorIntegration
{
    // The active catalog is shared with background jobs and replaced on language changes.
    // Do not change CurrentCulture: numbers, file formats and document data are independent.
    internal static class Ui
    {
        internal static UiLocale Language { get; private set; }
        internal static LocalizedText Text { get; private set; }
        internal static UiLocale Preference { get; private set; }

        static Ui()
        {
            Initialize(null, UiLocale.Reference.Tag);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool GetUserPreferredUILanguages(uint flags, out uint count,
                                                               [Out] char[] buffer, ref uint length);

        internal static void Start(string preference)
        {
            const uint languageNames = 8;
            uint count, length = 0;
            string[] windows = { CultureInfo.CurrentUICulture.Name };
            if (GetUserPreferredUILanguages(languageNames, out count, null, ref length) && length > 1)
            {
                var buffer = new char[length];
                if (GetUserPreferredUILanguages(languageNames, out count, buffer, ref length))
                    windows = new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
            }
            Initialize(preference, windows);
        }

        internal static void Initialize(string preference, params string[] windows)
        {
            Preference = UiLocale.Match(preference);
            Language = UiLocale.Resolve(preference, windows);
            Text = new LocalizedText(Language);
        }

        internal static void Save(UiLocale selection, Action<UiLocale> save)
        {
            save(selection);
            Preference = selection;
        }

        internal static string Access(string title, char key, char marker)
        {
            // Preserve the accelerator, even if the script has no Latin letters.
            int at = title.IndexOf(key.ToString(), StringComparison.OrdinalIgnoreCase);
            return at < 0 ? title + " (" + marker + char.ToUpperInvariant(key) + ")"
                          : title.Insert(at, marker.ToString());
        }

        internal static string ThemeName(string name)
        {
            return Text["Theme." + name.Replace(" ", "").Replace("&", "")];
        }

        internal static string Technical(string value)
        {
            return Language.RightToLeft ? "\u2066" + value + "\u2069" : value;
        }
    }
}
