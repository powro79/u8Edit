using EditorIntegration;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace U8Edit
{
    internal sealed class ExternalOpen : IDisposable
    {
        private readonly string pipeName;
        private readonly SecurityIdentifier user;
        private readonly Mutex instance;
        private bool ownsInstance;
        private NamedPipeServerStream server;

        internal ExternalOpen(string application)
        {
            using (var identity = WindowsIdentity.GetCurrent())
                user = identity.User;
            // A Store command must reach its own editor even if a portable copy is open.
            if (EditorIntegration.PackageIdentity.Family != null)
                application = EditorIntegration.PackageIdentity.Family;
            using (var process = Process.GetCurrentProcess())
                pipeName = application + ".OpenFiles." + process.SessionId + "." + user.Value;

            instance = new Mutex(false, @"Local\" + pipeName);
        }

        // If the previous instance exits during handoff, the next caller can take over.
        internal bool TakeOwnershipOrForward(string[] paths)
        {
            var elapsed = Stopwatch.StartNew();
            do
            {
                try { ownsInstance = instance.WaitOne(0); }
                catch (AbandonedMutexException) { ownsInstance = true; }
                if (ownsInstance)
                    return true;

                using (var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut,
                    PipeOptions.None, TokenImpersonationLevel.Identification))
                {
                    try
                    {
                        client.Connect(200);
                        uint processId;
                        if (GetNamedPipeServerProcessId(client.SafePipeHandle, out processId))
                            AllowSetForegroundWindow(processId);

                        using (var writer = new BinaryWriter(client))
                        {
                            writer.Write(paths.Length);
                            foreach (string path in paths)
                                writer.Write(path);
                            writer.Flush();
                            if (client.ReadByte() == 1)
                                return false;
                        }
                    }
                    catch (TimeoutException) { }
                    catch (IOException) { }
                }
            } while (elapsed.Elapsed < TimeSpan.FromSeconds(10));

            throw new IOException(Ui.Text["Open.RequestRejected"]);
        }

        internal static void ResolvePaths(string[] paths)
        {
            // A relative argument belongs to the launching process's working directory.
            for (int i = 0; i < paths.Length; i++)
            {
                try { paths[i] = Path.GetFullPath(paths[i]); }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
                catch (IOException) { }
                catch (System.Security.SecurityException) { }
            }
        }

        internal void Listen(Action<string[]> dispatch)
        {
            var security = new PipeSecurity();
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                PipeAccessRights.FullControl, AccessControlType.Deny));
            security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
            server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous, 0, 0, security);
            var connection = server;
            Task.Run(() => Receive(connection, dispatch));
        }

        private static async Task Receive(NamedPipeServerStream connection, Action<string[]> dispatch)
        {
            while (true)
            {
                try
                {
                    await connection.WaitForConnectionAsync().ConfigureAwait(false);
                    // The Windows command line is limited to 32,767 characters.
                    var reader = new BinaryReader(connection);
                    int count = reader.ReadInt32();
                    if (count < 0 || count > 32767)
                        throw new IOException(Ui.Text["Open.InvalidRequest"]);
                    var paths = new string[count];
                    for (int i = 0; i < count; i++)
                        paths[i] = reader.ReadString();
                    try { dispatch(paths); }
                    catch (InvalidOperationException) { continue; } // The UI is shutting down.
                    connection.WriteByte(1);
                    connection.WaitForPipeDrain();
                }
                catch (ObjectDisposedException) { return; }
                catch (IOException) { }
                finally
                {
                    if (connection.IsConnected)
                    {
                        try { connection.Disconnect(); }
                        catch (ObjectDisposedException) { }
                        catch (IOException) { }
                    }
                }
            }
        }

        public void Dispose()
        {
            if (server != null)
                server.Dispose();
            if (ownsInstance)
                instance.ReleaseMutex();
            instance.Dispose();
        }

        internal static void BringToForeground(IntPtr window)
        {
            if (IsIconic(window))
                ShowWindow(window, 9); // SW_RESTORE

            IntPtr popup = GetLastActivePopup(window);
            SetForegroundWindow(IsWindowVisible(popup) ? popup : window);
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern IntPtr GetLastActivePopup(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);
    }
}
