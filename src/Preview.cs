using EditorIntegration;
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace U8Edit
{
    internal sealed class Preview : IDisposable
    {
        public readonly DockPanel Panel = new DockPanel();
        readonly WebView2 web = new WebView2();
        readonly TextBlock status = new TextBlock
        {
            Text = Ui.Text["Preview.Load"]
        };
        readonly Sheet sheet;
        readonly string profile = Path.Combine(Path.GetTempPath(), "u8edit-preview-" + Guid.NewGuid().ToString("N"));
        static bool loaderConfigured;
        readonly SemaphoreSlim gate = new SemaphoreSlim(1);
        readonly TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<JObject> reply;
        int id;
        bool disposed, scheduled;
        public Preview(Sheet owner, Action close)
        {
            sheet = owner;
            var divider = new Border { Width = 1 };
            divider.SetResourceReference(Border.BackgroundProperty, "Outline");
            DockPanel.SetDock(divider, Dock.Left);
            Panel.Children.Add(divider);
            var header = new PaneHeader(status, "Preview.Close", close) { BorderThickness = new Thickness(0, 0, 0, 1) };
            DockPanel.SetDock(header, Dock.Top);
            Panel.Children.Add(header);
            Panel.Children.Add(web);
            Initialize();
        }

        async void Initialize()
        {
            try
            {
                const string args = "--disable-background-networking --disable-component-update --disable-sync --no-first-run --disable-breakpad --disable-features=msSmartScreenProtection";
                CoreWebView2Environment env;
                using (var loader = EmbeddedFiles.OpenNativeLoader())
                {
                    if (!loaderConfigured)
                    {
                        CoreWebView2Environment.SetLoaderDllFolderPath(Path.GetDirectoryName(loader.Name));
                        loaderConfigured = true;
                    }
                    env = await CoreWebView2Environment.CreateAsync(null, profile, new CoreWebView2EnvironmentOptions(args));
                }
                if (disposed)
                {
                    Cleanup();
                    return;
                }

                env.BrowserProcessExited += (s, e) => Cleanup();
                var options = env.CreateCoreWebView2ControllerOptions();
                options.IsInPrivateModeEnabled = true;
                await web.EnsureCoreWebView2Async(env, options);
                if (disposed)
                    return;
                var core = web.CoreWebView2;
                core.Settings.AreHostObjectsAllowed = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsPasswordAutosaveEnabled = false;
                core.Settings.IsGeneralAutofillEnabled = false;
                core.Settings.AreDefaultScriptDialogsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.NewWindowRequested += (s, e) => e.Handled = true;
                core.DownloadStarting += (s, e) => e.Cancel = true;
                core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
                const string origin = "https://u8edit.invalid/";
                bool first = true;
                core.NavigationStarting += (s, e) =>
                {
                    if (!first || e.Uri != origin + "preview.html")
                        e.Cancel = true;
                    else
                        first = false;
                };
                core.FrameNavigationStarting += (s, e) => e.Cancel = true;
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                string[] files =
                {
                    "preview.html",
                    "preview.js",
                    "preview.css",
                    "marked.umd.js",
                    "mermaid.min.js",
                    "purify.min.js"
                };
                core.WebResourceRequested += (s, e) =>
                {
                    string file = files.FirstOrDefault(x => e.Request.Uri == origin + x);
                    if (file == null)
                    {
                        e.Response = env.CreateWebResourceResponse(null, 403, "Blocked", "");
                        return;
                    }

                    string mime = file.EndsWith(".js") ? "application/javascript" : file.EndsWith(".css") ? "text/css" : "text/html";
                    e.Response = env.CreateWebResourceResponse(EmbeddedFiles.Open("assets/" + file), 200, "OK", "Content-Type: " + mime + "; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                };
                core.WebMessageReceived += async (s, e) =>
                {
                    if (e.Source != origin + "preview.html")
                        return;
                    var m = JObject.Parse(e.WebMessageAsJson);
                    if ((bool? )m["ready"] == true)
                    {
                        ready.TrySetResult(true);
                        ApplyTheme();
                    }
                    else if ((int? )m["id"] == id && m["paths"] is JArray)
                    {
                        int request = id;
                        string path = sheet.Path;
                        var paths = m["paths"].Values<string>().ToArray();
                        try
                        {
                            var images = await Task.Run(() => ReadImages(path, paths));
                            if (!disposed && id == request)
                                core.PostWebMessageAsJson(JsonConvert.SerializeObject(new { images }));
                        }
                        catch (Exception ex)
                        {
                            if (request == id)
                                reply?.TrySetException(ex);
                        }
                    }
                    else if ((int? )m["id"] == id)
                        reply?.TrySetResult(m);
                };
                core.ProcessFailed += (s, e) =>
                {
                    var ex = new IOException(Ui.Text["Preview.Stopped"]);
                    ready.TrySetException(ex);
                    reply?.TrySetException(ex);
                };
                core.Navigate(origin + "preview.html");
            }
            catch (Exception ex)
            {
                ready.TrySetException(ex);
                if (!disposed)
                    status.Text = Ui.Text["Preview.Unavailable"] + ": " + ex.Message;
            }
        }

        internal void ApplyTheme()
        {
            if (!disposed && ready.Task.Status == TaskStatus.RanToCompletion)
            {
                var p = sheet.ColourTheme;
                var colours = p == null ? null : new { paper = p.Paper, ink = p.Ink, surface = p.Surface,
                    line = p.Outline, muted = p.Muted, link = p.Accent };
                web.CoreWebView2.PostWebMessageAsJson(JsonConvert.SerializeObject(new { dark = sheet.Dark, colours }));
            }
        }

        static Dictionary<string, string> ReadImages(string document, string[] references)
        {
            var images = new Dictionary<string, string>(StringComparer.Ordinal);
            if (document == null || document.StartsWith(@"\\", StringComparison.Ordinal))
                return images;
            string root = Path.GetDirectoryName(Path.GetFullPath(document)).TrimEnd('\\') + "\\";
            long budget = 32L * 1024 * 1024;
            foreach (string reference in references)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(reference))
                        continue;
                    string relative = Uri.UnescapeDataString(reference.Split('?', '#')[0]).Replace('/', '\\');
                    if (Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
                        continue;
                    string path = Path.GetFullPath(Path.Combine(root, relative));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                        continue;
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    string mime = ext == ".png" ? "png" : ext == ".jpg" || ext == ".jpeg" ? "jpeg" : ext == ".gif" ? "gif" : ext == ".webp" ? "webp" : null;
                    if (mime == null)
                        continue;
                    bool linked = false;
                    for (string p = path; p != null && p.Length >= root.Length; p = Path.GetDirectoryName(p))
                        if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                        {
                            linked = true;
                            break;
                        }

                    if (linked)
                        continue;
                    using (var file = File.OpenRead(path))
                    {
                        if (file.Length > Math.Min(budget, 16L * 1024 * 1024))
                            continue;
                        using (var reader = new BinaryReader(file))
                        {
                            var bytes = reader.ReadBytes((int)file.Length);
                            if (!Raster(bytes, mime))
                                continue;
                            budget -= bytes.Length;
                            images[reference] = "data:image/" + mime + ";base64," + Convert.ToBase64String(bytes);
                        }
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (ArgumentException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }

            return images;
        }

        static bool Raster(byte[] b, string mime)
        {
            if (b.Length < 12)
                return false;
            if (mime == "jpeg")
                return b[0] == 255 && b[1] == 216 && b[2] == 255;
            if (mime == "png")
                return b.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            if (mime == "gif")
                return Encoding.ASCII.GetString(b, 0, 6) == "GIF87a" || Encoding.ASCII.GetString(b, 0, 6) == "GIF89a";
            return Encoding.ASCII.GetString(b, 0, 4) == "RIFF" && Encoding.ASCII.GetString(b, 8, 4) == "WEBP";
        }

        public async void Schedule()
        {
            if (scheduled || disposed)
                return;
            scheduled = true;
            try
            {
                int version;
                do
                {
                    version = sheet.Revision;
                    await Use(null, null);
                }
                while (!disposed && version != sheet.Revision);
            }
            catch (Exception ex)
            {
                if (!disposed)
                    status.Text = ex.Message;
            }
            finally
            {
                scheduled = false;
            }
        }

        public async Task Use(string action, string path)
        {
            byte[] expected = path != null && File.Exists(path) ? await Task.Run(() => DiskFile.HashFile(path)) : null;
            await gate.WaitAsync();
            try
            {
                await Wait(ready.Task, 25);
                if (disposed)
                    throw new OperationCanceledException();
                status.Text = Ui.Text["Preview.Rendering"];
                int rev = sheet.Revision;
                var snapshot = sheet.Doc.CreateSnapshot();
                var messages = new
                {
                    language = Ui.Language.Tag,
                    rtl = Ui.Language.RightToLeft,
                    load = Ui.Text["Preview.MermaidLoad"],
                    disabled = Ui.Text["Preview.Disabled"],
                    diagram = Ui.Text["Preview.Diagram"],
                    invalid = Ui.Text["Preview.Invalid"]
                };
                string message = await Task.Run(() => JsonConvert.SerializeObject(new { id = ++id, text = snapshot.Text, messages }));
                if (disposed)
                    throw new OperationCanceledException();
                reply = new TaskCompletionSource<JObject>(TaskCreationOptions.RunContinuationsAsynchronously);
                web.CoreWebView2.PostWebMessageAsJson(message);
                var result = await Wait(reply.Task, 90);
                if (result["error"] != null)
                    throw new IOException((string)result["error"]);
                status.Text = Ui.Text["Markdown.Preview"];
                if (action == null)
                    return;
                if (sheet.Revision != rev)
                    throw new IOException(Ui.Text["Preview.Changed"]);
                string body = (string)result["html"];
                string style = EmbeddedFiles.Text("assets/preview.css");
                if (action == "Copy")
                {
                    var data = new DataObject();
                    data.SetData(DataFormats.Html, ClipboardHtml("<main>" + body + "</main>"));
                    data.SetData(DataFormats.UnicodeText, (string)result["plain"]);
                    Clipboard.SetDataObject(data, true);
                    return;
                }

                string tmp = Path.Combine(Path.GetDirectoryName(path), ".u8edit-" + Guid.NewGuid().ToString("N") + (action == "PDF" ? ".pdf" : ".tmp"));
                try
                {
                    if (action == "PDF")
                    {
                        if (!await web.CoreWebView2.PrintToPdfAsync(tmp))
                            throw new IOException(Ui.Text["Preview.Pdf"]);
                    }
                    else
                        File.WriteAllText(tmp, "<!doctype html><html><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none';style-src 'unsafe-inline';img-src data:;base-uri 'none';form-action 'none'\"><title>Markdown</title><style>" + style + "</style></head><body><main>" + body + "</main></body></html>", new UTF8Encoding(false));
                    await Task.Run(() => DiskFile.Commit(tmp, path, expected));
                }
                finally
                {
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }
            }
            finally
            {
                gate.Release();
            }
        }

        static async Task<T> Wait<T>(Task<T> task, int seconds)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(seconds))) != task)
                throw new TimeoutException(Ui.Text["Preview.Timeout"]);
            return await task;
        }

        internal static string ClipboardHtml(string fragment)
        {
            const string format = "Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
            const string start = "<html><body><!--StartFragment-->", end = "<!--EndFragment--></body></html>";
            int a = string.Format(format, 0, 0, 0, 0).Length, b = a + start.Length, c = b + Encoding.UTF8.GetByteCount(fragment);
            return string.Format(format, a, c + end.Length, b, c) + start + fragment + end;
        }

        void Cleanup()
        {
            try
            {
                if (Directory.Exists(profile))
                    Directory.Delete(profile, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            ready.TrySetCanceled();
            reply?.TrySetCanceled();
            Process process = null;
            try
            {
                if (web.CoreWebView2 != null)
                    process = Process.GetProcessById((int)web.CoreWebView2.BrowserProcessId);
            }
            catch (ArgumentException)
            {
            }

            web.Dispose();
            if (process != null)
            {
                using (process)
                    process.WaitForExit(2500);
            }

            Cleanup();
        }
    }
}
