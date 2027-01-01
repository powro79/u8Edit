using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace EditorIntegration
{
    internal sealed class ExplorerCommand
    {
        private readonly string label, keyPath, executable;

        internal ExplorerCommand(string editor)
        {
            label = Ui.Text.Format("Explorer.EditWith", editor);
            keyPath = @"Software\Classes\*\shell\" + editor + ".Edit";
            executable = Path.GetFullPath(Assembly.GetEntryAssembly().Location);
        }

        private string CommandLine { get { return "\"" + executable + "\" \"%1\""; } }

        internal bool Registered
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(keyPath))
                    return key != null;
            }
        }

        internal bool PointsHere
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(keyPath + @"\command"))
                    return key != null && string.Equals(key.GetValue(null) as string, CommandLine,
                                                        StringComparison.OrdinalIgnoreCase);
            }
        }

        internal void SetEnabled(bool enable)
        {
            if (enable)
            {
                using (var key = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    key.SetValue(null, label);
                    key.SetValue("Icon", "\"" + executable + "\",0");
                    key.SetValue("MultiSelectModel", "Player");
                    using (var command = key.CreateSubKey("command"))
                        command.SetValue(null, CommandLine);
                }
            }
            else
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, false);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int change, uint flags, IntPtr item1, IntPtr item2);
    }
}
