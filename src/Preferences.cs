using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace U8Edit
{
    internal sealed class Preferences
    {
        public string Font = "Consolas";
        public double Size = 11;
        public string ThemeName = "Light";
        // Absent in older profiles and in automatic mode. Keep unknown future
        // tags intact when rewriting the profile after a theme or MRU change.
        internal string UiLanguage;
        public bool Dark
        {
            get { return Palette.Find(ThemeName)?.Dark ?? (ThemeName == "Dark"); }
            set { ThemeName = value ? "Dark" : "Light"; }
        }
        public int Tab = 4;
        public List<string> Recent = new List<string>();
        internal static UserSettingsFile Store = new UserSettingsFile("u8Edit",
            () => UserSettingsFile.ReadXml(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "u8Edit.config.xml")));

        public static Preferences Load()
        {
            try { return FromXml(Store.Load()); }
            catch (IOException) { return new Preferences(); }
            catch (UnauthorizedAccessException) { return new Preferences(); }
        }

        static Preferences FromXml(XElement root)
        {
            var p = new Preferences();
            if (root == null) return p;
            p.UiLanguage = (string)root.Element("uiLanguage");
            p.Font = (string)root.Element("fontFamily") ?? p.Font;
            double n;
            int t;
            if (double.TryParse((string)root.Element("fontSize"), NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n >= 6 && n <= 72)
                p.Size = n;
            string theme = (string)root.Element("theme");
            if (theme == "Dark" || Palette.Find(theme) != null) p.ThemeName = theme;
            if (int.TryParse((string)root.Element("tabWidth"), out t) && t >= 1 && t <= 16)
                p.Tab = t;
            p.Recent = root.Elements("recentFiles").Elements("file").Select(e => e.Value).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
            return p;
        }

        public static Preferences Update(Action<Preferences> change)
        {
            Preferences p = null;
            Store.Update(root =>
            {
                p = FromXml(root);
                change(p);
                return new XElement("u8Edit", new XElement("fontFamily", p.Font), new XElement("fontSize", p.Size),
                    new XElement("theme", p.ThemeName), new XElement("tabWidth", p.Tab),
                    string.IsNullOrWhiteSpace(p.UiLanguage) ? null : new XElement("uiLanguage", p.UiLanguage),
                    new XElement("recentFiles", p.Recent.Take(20).Select(f => new XElement("file", f))));
            });
            return p;
        }

        internal static void SaveLanguage(UiLocale language)
        {
            Update(p => p.UiLanguage = language == null ? null : language.Tag);
        }

        public static Preferences Remember(string path) => Update(p =>
        {
            p.Recent.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
            p.Recent.Insert(0, path);
            if (p.Recent.Count > 20)
                p.Recent.RemoveRange(20, p.Recent.Count - 20);
        });
    }
}
