// Leituras do Windows para o Sunshine (ADR 0120): registro, estado do servico, processo, portas em escuta e o sunshine.conf.
// Nada e escrito, nenhum servico e controlado por aqui, e nenhum arquivo de credencial ou de clientes pareados e aberto.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace XGBP.RemotePlay
{
    public sealed class SunshineMachine : IRemotePlayMachine
    {
        public const string Executable = "sunshine.exe";
        public const string ServiceName = "SunshineService"; // src_assets/windows/misc/service/install-service.bat
        const int MaxConfiguration = 256 * 1024;
        readonly object gate = new object();
        string versionPath, versionText; DateTime versionTime;

        public RemotePlayInstall FindInstall(string preferredFolder)
        {
            string service = ServiceFolder();
            if (HasHost(service)) return Found(service, "servico", true);
            if (RemotePlayStore.LocalFolder(preferredFolder) && HasHost(preferredFolder)) return Found(preferredFolder, "pasta escolhida", false);
            string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Sunshine");
            if (HasHost(standard)) return Found(standard, "pasta padrao", false);
            if (!ProcessRunning()) return null;
            string running = ProcessFolder();
            return running != null ? Found(running, "programa aberto", false) : new RemotePlayInstall { Source = "programa aberto" };
        }
        static bool HasHost(string folder)
        {
            try { return folder != null && File.Exists(Path.Combine(folder, Executable)); }
            catch (ArgumentException) { return false; }
        }
        RemotePlayInstall Found(string folder, string source, bool service)
        { return new RemotePlayInstall { Folder = folder, Source = source, FromService = service, Version = VersionOf(Path.Combine(folder, Executable)) }; }
        // A versao so e relida quando o arquivo muda.
        string VersionOf(string file)
        {
            try
            {
                var time = File.GetLastWriteTimeUtc(file);
                lock (gate)
                {
                    if (file != versionPath || time != versionTime)
                    { versionText = (FileVersionInfo.GetVersionInfo(file).ProductVersion ?? "").Trim(); versionPath = file; versionTime = time; }
                    return versionText.Length > 40 ? versionText.Substring(0, 40) : versionText;
                }
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
        // ImagePath: "<pasta>\tools\sunshinesvc.exe".
        static string ServiceFolder()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName))
                    return key == null ? null : FolderFromImagePath(key.GetValue("ImagePath") as string);
            }
            catch (System.Security.SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
        public static string FolderFromImagePath(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string text = value.Trim();
            int end = text[0] == '"' ? text.IndexOf('"', 1) : text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (end < 0) return null;
            string file = text[0] == '"' ? text.Substring(1, end - 1) : text.Substring(0, end + 4);
            try
            {
                string tools = Path.GetDirectoryName(file), root = tools == null ? null : Path.GetDirectoryName(tools);
                if (!string.Equals(Path.GetFileName(tools), "tools", StringComparison.OrdinalIgnoreCase)) return null;
                return RemotePlayStore.LocalFolder(root) ? root : null;
            }
            catch (ArgumentException) { return null; }
        }

        public RemotePlayService Service()
        {
            IntPtr manager = OpenSCManager(null, null, 1); // SC_MANAGER_CONNECT
            if (manager == IntPtr.Zero) return RemotePlayService.Unreadable;
            try
            {
                IntPtr service = OpenService(manager, ServiceName, 4); // SERVICE_QUERY_STATUS
                if (service == IntPtr.Zero) return Marshal.GetLastWin32Error() == 1060 ? RemotePlayService.Missing : RemotePlayService.Unreadable;
                try
                {
                    ServiceStatus status;
                    if (!QueryServiceStatus(service, out status)) return RemotePlayService.Unreadable;
                    switch (status.CurrentState)
                    {
                        case 1: return RemotePlayService.Stopped;
                        case 2: return RemotePlayService.Starting;
                        case 3: return RemotePlayService.Stopping;
                        case 4: return RemotePlayService.Running;
                    }
                    return RemotePlayService.Unreadable;
                }
                finally { CloseServiceHandle(service); }
            }
            finally { CloseServiceHandle(manager); }
        }
        public bool ProcessRunning()
        {
            var found = Process.GetProcessesByName("sunshine");
            foreach (var p in found) p.Dispose();
            return found.Length > 0;
        }
        public string ProcessFolder()
        {
            string folder = null;
            foreach (var p in Process.GetProcessesByName("sunshine"))
                using (p)
                {
                    string path = XGBP.Desktop.DesktopWindows.ProcessPath((uint)p.Id);
                    string candidate = string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(path);
                    if (folder == null && RemotePlayStore.LocalFolder(candidate) && HasHost(candidate)) folder = candidate;
                }
            return folder;
        }
        // Tabela de portas do Windows: nenhuma conexao e aberta.
        public bool Listening(IPAddress address, int port)
        {
            foreach (var end in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                if (end.Port == port && (end.Address.Equals(address) || end.Address.Equals(IPAddress.Any) ||
                    end.Address.Equals(IPAddress.IPv6Any))) return true;
            return false;
        }
        public bool? HostOwnsUdp(int port)
        {
            var owners = UdpOwners.Of(port);
            if (owners == null) return null;
            if (owners.Count == 0) return false;
            bool own = false;
            foreach (var p in Process.GetProcessesByName("sunshine")) using (p) own |= owners.Contains(p.Id);
            return own ? true : (bool?)null;
        }
        public bool IsLocalAddress(IPAddress address)
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                foreach (var unicast in adapter.GetIPProperties().UnicastAddresses) if (unicast.Address.Equals(address)) return true;
            return false;
        }
        public string ReadHostConfiguration(string folder)
        {
            string file = Path.Combine(folder, "config", "sunshine.conf");
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > MaxConfiguration) return null;
                    using (var reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return FolderReadable(Path.GetDirectoryName(file)) ? "" : null; }
            catch (DirectoryNotFoundException) { return ""; }
            catch (UnauthorizedAccessException) { return null; }
            catch (IOException) { return null; }
        }
        // Sem permissao na pasta, "arquivo nao encontrado" nao prova que ele nao existe.
        static bool FolderReadable(string folder)
        {
            try { Directory.GetFiles(folder, "sunshine.conf"); return true; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }
        public void Launch(string executable, string arguments)
        {
            using (Process.Start(new ProcessStartInfo { FileName = executable, Arguments = arguments, UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(executable), WindowStyle = ProcessWindowStyle.Minimized })) { }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ServiceStatus { public int ServiceType, CurrentState, ControlsAccepted, Win32ExitCode, SpecificExitCode, CheckPoint, WaitHint; }
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string machine, string database,
            uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenService(IntPtr manager, string name, uint access);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool QueryServiceStatus(IntPtr service, out ServiceStatus status);
        [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
    }

    // GET limitado: sem proxy, redirecionamento, cookie ou credencial, com prazo total e tamanho maximo.
    public sealed class LocalHttpTransport : IRemotePlayTransport
    {
        const int MaxBody = 64 * 1024;
        public RemotePlayReply Get(IPAddress address, int port, string path, int timeoutMs, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var request = (HttpWebRequest)WebRequest.Create(new UriBuilder("http", address.ToString(), port, path).Uri);
            request.Method = "GET"; request.Proxy = null; request.AllowAutoRedirect = false; request.KeepAlive = false;
            request.Timeout = request.ReadWriteTimeout = timeoutMs; request.UseDefaultCredentials = false; request.PreAuthenticate = false;
            // ReadWriteTimeout vale por leitura: um servidor que pinga bytes nao pode prender o worker.
            using (var total = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                total.CancelAfter(timeoutMs);
                using (total.Token.Register(request.Abort))
                {
                    try { using (var response = (HttpWebResponse)request.GetResponse()) return Accept(response); }
                    catch (WebException ex)
                    {
                        ct.ThrowIfCancellationRequested();
                        using (var response = ex.Response as HttpWebResponse)
                            if (response != null) return new RemotePlayReply { Kind = RemotePlayReplyKind.Http, Status = (int)response.StatusCode };
                        var socket = ex.InnerException as SocketException;
                        if (socket != null && socket.SocketErrorCode == SocketError.ConnectionRefused) return new RemotePlayReply {
                            Kind = RemotePlayReplyKind.Refused };
                        bool late = ex.Status == WebExceptionStatus.Timeout || ex.Status == WebExceptionStatus.RequestCanceled || total.IsCancellationRequested;
                        return new RemotePlayReply { Kind = late ? RemotePlayReplyKind.TimedOut : RemotePlayReplyKind.Failed, Detail = ex.Status.ToString() };
                    }
                    catch (IOException) { ct.ThrowIfCancellationRequested(); return new RemotePlayReply { Kind = Late(total) }; }
                    catch (ObjectDisposedException) { ct.ThrowIfCancellationRequested(); return new RemotePlayReply { Kind = Late(total) }; }
                }
            }
        }
        static RemotePlayReplyKind Late(CancellationTokenSource total)
        { return total.IsCancellationRequested ? RemotePlayReplyKind.TimedOut : RemotePlayReplyKind.Failed; }
        static RemotePlayReply Accept(HttpWebResponse response)
        {
            if (response.StatusCode != HttpStatusCode.OK) return new RemotePlayReply { Kind = RemotePlayReplyKind.Http, Status = (int)response.StatusCode };
            if (response.ContentLength > MaxBody) return new RemotePlayReply { Kind = RemotePlayReplyKind.TooLarge };
            using (var stream = response.GetResponseStream())
            {
                var buffer = new byte[MaxBody + 1]; int count = 0, read;
                while (count < buffer.Length && (read = stream.Read(buffer, count, buffer.Length - count)) > 0) count += read;
                if (count > MaxBody) return new RemotePlayReply { Kind = RemotePlayReplyKind.TooLarge };
                return new RemotePlayReply { Kind = RemotePlayReplyKind.Ok, Status = 200, Body = Encoding.UTF8.GetString(buffer, 0, count) };
            }
        }
    }
}
