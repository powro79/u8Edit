using System;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace EditorIntegration
{
    internal sealed class UserSettingsFile
    {
        internal readonly string FileName;
        private readonly string directory, mutexName;
        private readonly Func<XElement> readLegacy;

        internal UserSettingsFile(string app, Func<XElement> readLegacy, string localAppData = null)
        {
            directory = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), app);
            FileName = Path.Combine(directory, "settings.xml");
            using (var user = WindowsIdentity.GetCurrent())
                mutexName = @"Global\" + app + "-Profile-Settings-" + user.User.Value;
            this.readLegacy = readLegacy;
        }

        internal static XElement ReadXml(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    return XElement.Load(stream);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (XmlException) { return null; }
        }

        internal XElement Load()
        {
            return File.Exists(FileName) ? ReadXml(FileName) : Update(null);
        }

        internal XElement Update(Func<XElement, XElement> change)
        {
            using (var mutex = new Mutex(false, mutexName))
            {
                try
                {
                    if (!mutex.WaitOne(3000)) throw new IOException("The settings file is busy.");
                }
                catch (AbandonedMutexException) { }

                try
                {
                    bool exists = File.Exists(FileName);
                    string marker = Path.Combine(directory, ".legacy-imported");
                    XElement settings = exists ? ReadXml(FileName) : null;
                    bool importing = false;
                    if (!exists && !File.Exists(marker))
                    {
                        settings = readLegacy();
                        importing = settings != null;
                    }
                    if (change != null) settings = change(settings);
                    if (change != null || importing)
                    {
                        Directory.CreateDirectory(directory);
                        string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                        try
                        {
                            settings.Save(temp);
                            if (exists) File.Replace(temp, FileName, null);
                            else File.Move(temp, FileName);
                        }
                        finally { if (File.Exists(temp)) File.Delete(temp); }

                        // Deleting settings.xml after an import should reset even if the old file still exists.
                        if (importing) File.WriteAllText(marker, "");
                    }
                    return settings;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
