using EditorIntegration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace U8Edit
{
    internal static class EmbeddedFiles
    {
        static readonly Assembly executable = typeof(EmbeddedFiles).Assembly;
        static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        public static void RegisterAssemblies()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
        }

        static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name);
            lock (loaded)
            {
                Assembly dependency;
                if (!loaded.TryGetValue(name.Name, out dependency))
                {
                    using (var stream = executable.GetManifestResourceStream("managed/" + name.Name + ".dll"))
                    {
                        if (stream == null) return null;
                        using (var reader = new BinaryReader(stream))
                            dependency = Assembly.Load(reader.ReadBytes(checked((int)stream.Length)));
                    }
                    loaded.Add(name.Name, dependency);
                }
                return dependency;
            }
        }

        public static Stream Open(string name)
        {
            return executable.GetManifestResourceStream(name) ?? throw new FileNotFoundException(Ui.Text["Embedded.Missing"] + ": " + name);
        }

        public static string Text(string name)
        {
            using (var reader = new StreamReader(Open(name))) return reader.ReadToEnd();
        }

        public static string LicenseNotices()
        {
            var names = executable.GetManifestResourceNames().Where(n => n.StartsWith("licenses/", StringComparison.Ordinal));
            return string.Join("\r\n\r\n", names.OrderBy(n => n, StringComparer.Ordinal).Select(n => Path.GetFileName(n) + "\r\n\r\n" + Text(n)));
        }

        // The Windows loader requires a filesystem path. Publish complete, versioned
        // binaries atomically so independent editor processes can share the same copy.
        public static FileStream OpenNativeLoader()
        {
            string arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
            const string fileName = "WebView2Loader.dll";
            if (EditorIntegration.PackageIdentity.Family != null)
                return File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName));
            using (var resource = Open("native/" + arch + "/" + fileName))
            using (var sha = SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(resource);
                string directory = Path.Combine(Path.GetTempPath(), "u8Edit-native", BitConverter.ToString(expected).Replace("-", ""));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, fileName);
                var existing = OpenVerified(path, expected);
                if (existing != null) return existing;

                string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    resource.Position = 0;
                    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        resource.CopyTo(output);
                    try
                    {
                        if (File.Exists(path)) File.Replace(temp, path, null);
                        else File.Move(temp, path);
                    }
                    catch (IOException)
                    {
                        // Another instance may have finished extracting and loading this DLL.
                        var other = OpenVerified(path, expected);
                        if (other != null) return other;
                        throw;
                    }
                    return OpenVerified(path, expected) ?? throw new IOException(Ui.Text["Embedded.Loader"]);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }

        static FileStream OpenVerified(string path, byte[] expected)
        {
            FileStream file;
            try { file = File.OpenRead(path); }
            catch (FileNotFoundException) { return null; }
            try
            {
                using (var sha = SHA256.Create())
                    if (sha.ComputeHash(file).SequenceEqual(expected)) return file;
            }
            catch { file.Dispose(); throw; }
            file.Dispose();
            return null;
        }
    }
}
