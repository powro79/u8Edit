using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace U8Edit
{
    internal sealed class Preferences
    {
        public string Font = "Consolas";
        public double Size = 11;
        public string ThemeName = "Light";
        public bool Dark
        {
            get { return Palette.Find(ThemeName)?.Dark ?? (ThemeName == "Dark"); }
            set { ThemeName = value ? "Dark" : "Light"; }
        }
        public int Tab = 4;
        public List<string> Recent = new List<string>();
        internal static string FileName { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "u8Edit.config.xml");
        public static Preferences Load()
        {
            var p = new Preferences();
            if (!File.Exists(FileName))
                return p;
            try
            {
                var root = XElement.Load(FileName);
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
            }
            catch (System.Xml.XmlException)
            {
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return p;
        }

        public static Preferences Update(Action<Preferences> change)
        {
            using (var mutex = new Mutex(false, @"Local\u8Edit-Portable-Preferences"))
            {
                try
                {
                    if (!mutex.WaitOne(3000))
                        throw new IOException("The settings file is busy.");
                }
                catch (AbandonedMutexException)
                {
                }

                string tmp = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    var p = Load();
                    change(p);
                    new XElement("u8Edit", new XElement("fontFamily", p.Font), new XElement("fontSize", p.Size), new XElement("theme", p.ThemeName), new XElement("tabWidth", p.Tab), new XElement("recentFiles", p.Recent.Take(20).Select(f => new XElement("file", f)))).Save(tmp);
                    if (File.Exists(FileName))
                        File.Replace(tmp, FileName, null);
                    else
                        File.Move(tmp, FileName);
                    return p;
                }
                finally
                {
                    mutex.ReleaseMutex();
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }
            }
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
