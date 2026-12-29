// Sunshine como host (ADR 0120). Decide o estado a partir de observacoes independentes: instalacao, servico, processo, porta em
// escuta e resposta do protocolo. "Pronto" so com resposta valida; instalado, processo aberto ou porta aberta nao bastam.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace XGBP.RemotePlay
{
    public sealed class SunshineProvider : IRemotePlayProvider
    {
        // Versao cujo codigo-fonte foi lido. Outras podem funcionar: a resposta e validada sempre, mas a interface avisa.
        public const string CheckedVersion = "2026.914.233613";
        const int ReplyTimeoutMs = 1500, AdministrationOffset = 1; // confighttp::PORT_HTTPS
        public const int VideoOffset = 9, ControlOffset = 10; // stream::VIDEO_STREAM_PORT e CONTROL_PORT (src/stream.h)
        readonly IRemotePlayMachine machine;
        readonly IRemotePlayTransport transport;
        static readonly RemotePlayCapabilities Known = new RemotePlayCapabilities { OpensAdministration = true, StartsHost = true, ReportsAppOpen = true,
            ReportsStreaming = true };

        public SunshineProvider() : this(new SunshineMachine(), new LocalHttpTransport()) { }
        public SunshineProvider(IRemotePlayMachine machine, IRemotePlayTransport transport) { this.machine = machine; this.transport = transport; }
        public string Name { get { return "Sunshine"; } }
        public RemotePlayCapabilities Capabilities { get { return Known; } }

        public RemotePlayHostSnapshot Read(string folder, CancellationToken ct)
        {
            var watch = Stopwatch.StartNew();
            var host = new RemotePlayHostSnapshot();
            try { Observe(host, folder, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // O detalhe pode conter pasta: so o tipo do erro segue adiante.
                host.State = RemotePlayHostState.Error; host.Reason = RemotePlayReason.ReadFailed; host.Source = ex.GetType().Name;
            }
            host.ElapsedMs = watch.ElapsedMilliseconds;
            return host;
        }
        void Observe(RemotePlayHostSnapshot host, string folder, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var install = machine.FindInstall(folder);
            host.Service = machine.Service();
            if (install == null) { host.State = RemotePlayHostState.NotInstalled; return; }
            host.Folder = install.Folder; host.Source = install.Source; host.Version = install.Version ?? "";
            host.VersionChecked = host.Version == CheckedVersion;
            host.Portable = host.Service == RemotePlayService.Missing;

            var configuration = SunshineConfiguration.Parse(install.Folder == null ? null : machine.ReadHostConfiguration(install.Folder));
            host.Port = configuration.Port; host.AdminPort = configuration.Port + AdministrationOffset;
            host.Display = configuration.Display; host.UpnpEnabled = configuration.Upnp;
            host.MaxBitrateKbps = configuration.Known ? configuration.MaxBitrateKbps : (int?)null;
            var address = Address(configuration.BindAddress, host);
            ct.ThrowIfCancellationRequested();

            bool stopped = host.Service == RemotePlayService.Stopped || host.Service == RemotePlayService.Missing || host.Service == RemotePlayService.Stopping;
            if (stopped && !machine.ProcessRunning())
            {
                host.State = RemotePlayHostState.Stopped;
                host.CanStart = install.FromService && host.Service == RemotePlayService.Stopped;
                return;
            }
            host.AdminListening = machine.Listening(address, host.AdminPort);
            // Porta sem ninguem em escuta: nem chega a fazer o pedido.
            if (!machine.Listening(address, host.Port))
            {
                host.State = host.Service == RemotePlayService.Starting ? RemotePlayHostState.Starting : RemotePlayHostState.Unavailable;
                host.Reason = RemotePlayReason.NotListening; return;
            }
            Judge(host, transport.Get(address, host.Port, "/serverinfo", ReplyTimeoutMs, ct));
            host.Streaming = Streaming(host.Port);
            // "Nenhuma transmissao" depende dos numeros das portas, conferidos so nesta versao. Porta aberta pelo Sunshine vale em qualquer uma.
            if (host.Streaming == false && !host.VersionChecked) host.Streaming = null;
            ct.ThrowIfCancellationRequested();
        }
        // O Sunshine abre video e controle no inicio da primeira sessao e os fecha no fim da ultima (src/stream.cpp, start_broadcast e
        // end_broadcast). As duas portas precisam concordar; no meio da abertura ou do fechamento, a resposta e "nao confirmado".
        bool? Streaming(int port)
        {
            bool? video = machine.HostOwnsUdp(port + VideoOffset), control = machine.HostOwnsUdp(port + ControlOffset);
            return video.HasValue && control.HasValue && video.Value == control.Value ? video : null;
        }
        static void Judge(RemotePlayHostSnapshot host, RemotePlayReply reply)
        {
            if (reply.Kind == RemotePlayReplyKind.TimedOut || reply.Kind == RemotePlayReplyKind.Failed)
            { host.State = RemotePlayHostState.Unknown; host.Reason = RemotePlayReason.NoReply; return; } // uma falha isolada nao decide
            if (reply.Kind == RemotePlayReplyKind.Refused) { host.State = RemotePlayHostState.Unavailable; host.Reason = RemotePlayReason.NotListening;
                return; }
            host.State = RemotePlayHostState.Error;
            if (reply.Kind == RemotePlayReplyKind.Http)
            { host.Reason = reply.Status == 401 || reply.Status == 403 ? RemotePlayReason.Refused : RemotePlayReason.HttpError; return; }
            if (reply.Kind != RemotePlayReplyKind.Ok) { host.Reason = RemotePlayReason.Unrecognized; return; }
            var info = SunshineServerInfo.Parse(reply.Body);
            if (info.Problem != RemotePlayReason.None) { host.Reason = info.Problem; return; }
            host.State = RemotePlayHostState.Ready; host.Session = info.Session; host.Codecs = info.Codecs;
        }
        // bind_address so vale se for um endereco deste PC; qualquer outro valor nunca vira destino de rede.
        IPAddress Address(string bind, RemotePlayHostSnapshot host)
        {
            IPAddress address;
            if (!IPAddress.TryParse(bind ?? "", out address) || address.AddressFamily != AddressFamily.InterNetwork || address.Equals(IPAddress.Any))
                return IPAddress.Loopback;
            if (IPAddress.IsLoopback(address)) return address;
            if (!machine.IsLocalAddress(address)) return IPAddress.Loopback;
            host.AdminHost = address.ToString();
            return address;
        }

        // Paginas conferidas em src/confighttp.cpp. O navegador pede a senha do Sunshine; ela nao passa pela barra.
        public string AdministrationUrl(RemotePlayHostSnapshot host, RemotePlayPage page)
        {
            if (host == null || !host.Installed || host.AdminPort <= 0) return null;
            string path = page == RemotePlayPage.Pairing ? "/pin" : page == RemotePlayPage.Clients ? "/clients" : page == RemotePlayPage.Settings ? "/config" :
                page == RemotePlayPage.Applications ? "/apps" : "/";
            return "https://" + host.AdminHost + ":" + host.AdminPort.ToString(CultureInfo.InvariantCulture) + path;
        }
        // O atalho do menu Iniciar do proprio Sunshine: se o servico estiver parado, ele pede administrador e o inicia.
        // A pasta vem de uma leitura nova do servico (HKLM), nunca das preferencias nem do que a tela mostrava.
        public void Start(RemotePlayHostSnapshot host)
        {
            var install = machine.FindInstall(null);
            if (install == null || !install.FromService || machine.Service() != RemotePlayService.Stopped)
                throw new InvalidOperationException("O serviço do Sunshine não está parado ou não foi encontrado.");
            machine.Launch(Path.Combine(install.Folder, SunshineMachine.Executable), "--shortcut");
        }
        public string FindRunningFolder() { return machine.ProcessFolder(); }
    }
}
