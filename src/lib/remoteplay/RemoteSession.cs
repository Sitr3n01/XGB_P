// Prova de que ha uma sessao do Sunshine agora (ADR 0123), para aceitar o controle do aparelho remoto. Mais rigida que o "Em sessao" do
// painel: as portas de video e controle precisam ser do MESMO processo, filho do processo do SunshineService. O nome nao basta.
// So leitura, sem administrador e sem trafego. Qualquer resposta ausente ou contraditoria e "nao confirmada", nunca aberta.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XGBP.RemotePlay
{
    public enum RemoteSessionState { Closed, Open, Unknown }
    public enum RemoteSessionProblem { None, Service, Version, Ports, Process }

    public interface IRemoteSessionSystem
    {
        int? ServiceProcess();            // 0: ausente ou parado. Nulo: o Windows nao informou.
        int? HostPort();                  // porta base; nulo sem o servico instalado ou com versao do Sunshine nao conferida
        HashSet<int> UdpOwners(int port); // nulo: o Windows nao informou
        int ParentProcess(int pid);       // 0: nao encontrado
    }

    public sealed class RemoteSession
    {
        readonly IRemoteSessionSystem system;
        readonly object gate = new object();
        int service, provenOwner;
        int? port;
        public RemoteSession(IRemoteSessionSystem system) { this.system = system; }
        public RemoteSessionProblem Problem { get; private set; }

        public bool Proven() { return Read() == RemoteSessionState.Open; }
        public RemoteSessionState Read()
        {
            // Varredura e aperto do PS chegam de threads diferentes.
            lock (gate)
            {
                int? current = system.ServiceProcess();
                if (!current.HasValue) return Unknown(RemoteSessionProblem.Service);
                // Outro processo do servico: porta e dono sao conferidos de novo.
                if (current.Value != service) { service = current.Value; provenOwner = 0; port = null; }
                if (service <= 0) { Problem = RemoteSessionProblem.Service; return RemoteSessionState.Closed; }
                if (!port.HasValue) port = system.HostPort();
                if (!port.HasValue) return Unknown(RemoteSessionProblem.Version);
                var video = system.UdpOwners(port.Value + SunshineProvider.VideoOffset);
                var control = system.UdpOwners(port.Value + SunshineProvider.ControlOffset);
                if (video == null || control == null) return Unknown(RemoteSessionProblem.Ports);
                if (video.Count == 0 && control.Count == 0) { provenOwner = 0; Problem = RemoteSessionProblem.None; return RemoteSessionState.Closed; }
                if (video.Count != 1 || !video.SetEquals(control)) return Unknown(RemoteSessionProblem.Ports);
                int owner = 0; foreach (int pid in video) owner = pid;
                // O dono nao muda enquanto as portas seguem abertas; provar uma vez por dono evita listar processos a cada leitura.
                if (owner != provenOwner && (owner <= 0 || system.ParentProcess(owner) != service)) return Unknown(RemoteSessionProblem.Process);
                provenOwner = owner; Problem = RemoteSessionProblem.None;
                return RemoteSessionState.Open;
            }
        }
        RemoteSessionState Unknown(RemoteSessionProblem problem) { provenOwner = 0; Problem = problem; return RemoteSessionState.Unknown; }
    }

    public sealed class WindowsRemoteSession : IRemoteSessionSystem
    {
        readonly SunshineMachine machine = new SunshineMachine();
        public int? HostPort()
        {
            var install = machine.FindInstall(null);
            if (install == null || !install.FromService || install.Version != SunshineProvider.CheckedVersion) return null;
            var configuration = SunshineConfiguration.Parse(machine.ReadHostConfiguration(install.Folder));
            return configuration.Known ? configuration.Port : (int?)null;
        }
        public HashSet<int> UdpOwners(int port) { return XGBP.RemotePlay.UdpOwners.Of(port); }
        public int? ServiceProcess()
        {
            const int DoesNotExist = 1060, Running = 4;
            IntPtr manager = OpenSCManager(null, null, 1); // SC_MANAGER_CONNECT
            if (manager == IntPtr.Zero) return null;
            try
            {
                IntPtr service = OpenService(manager, SunshineMachine.ServiceName, 4); // SERVICE_QUERY_STATUS
                if (service == IntPtr.Zero) return Marshal.GetLastWin32Error() == DoesNotExist ? 0 : (int?)null;
                try
                {
                    var status = new ServiceProcessStatus(); int needed;
                    if (!QueryServiceStatusEx(service, 0, ref status, Marshal.SizeOf(typeof(ServiceProcessStatus)), out needed)) return null;
                    return status.CurrentState == Running ? status.ProcessId : 0;
                }
                finally { CloseServiceHandle(service); }
            }
            finally { CloseServiceHandle(manager); }
        }
        public int ParentProcess(int pid)
        {
            IntPtr list = CreateToolhelp32Snapshot(2, 0); // TH32CS_SNAPPROCESS
            if (list == new IntPtr(-1)) return 0;
            try
            {
                var entry = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
                for (bool ok = Process32First(list, ref entry); ok; ok = Process32Next(list, ref entry)) if (entry.ProcessId == pid) return entry.ParentId;
                return 0;
            }
            finally { CloseHandle(list); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ServiceProcessStatus { public int ServiceType, CurrentState, Accepted, Win32Exit, ServiceExit, CheckPoint, WaitHint, ProcessId, Flags; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ProcessEntry
        {
            public int Size, Usage, ProcessId; public IntPtr DefaultHeap; public int ModuleId, Threads, ParentId, BasePriority, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
        }
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr OpenSCManager(string machine, string database,
            int access);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr OpenService(IntPtr manager, string name, int access);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool QueryServiceStatusEx(IntPtr service, int level, ref ServiceProcessStatus status, int size, out int needed);
        [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr list,
            ref ProcessEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr list,
            ref ProcessEntry entry);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
