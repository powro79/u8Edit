using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EditorIntegration
{
    internal static class PackageIdentity
    {
        internal static readonly string Family = FindFamily();

        private static string FindFamily()
        {
            // Portable builds can also run on systems predating package identity.
            try
            {
                var name = new StringBuilder(128);
                int length = name.Capacity;
                return GetCurrentPackageFamilyName(ref length, name) == 0 ? name.ToString() : null;
            }
            catch (EntryPointNotFoundException) { return null; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetCurrentPackageFamilyName(ref int length, StringBuilder family);
    }
}
