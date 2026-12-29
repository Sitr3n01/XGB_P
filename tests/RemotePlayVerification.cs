// Verificacao do nucleo do Remote Play (ADR 0120): host, resposta, configuracao, coordenacao e preferencias, tudo com substitutos.
// Nenhum servico, processo, porta, navegador ou arquivo real do Sunshine e tocado; os arquivos ficam na pasta de relatorios.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    // Computador de mentira: cada leitura tem um valor ajustavel, e a unica acao so e registrada.
    sealed class RemoteFixtureMachine : IRemotePlayMachine
    {
        public RemotePlayInstall Install = new RemotePlayInstall { Folder = @"C:\Teste\Sunshine", Source = "servico", FromService = true,
            Version = SunshineProvider.CheckedVersion };
        public RemotePlayService State = RemotePlayService.Running;
        public bool Process = true, LocalBind;
        public string Running, Configuration = "";
        public List<int> Ports = new List<int> { 47989, 47990 };
        public readonly List<string> Launched = new List<string>();
        public Exception Failure;
        public string AskedFolder;
        public RemotePlayInstall FindInstall(string preferredFolder) { AskedFolder = preferredFolder; if (Failure != null) throw Failure; return Install; }
        public RemotePlayService Service() { return State; }
        public bool ProcessRunning() { return Process; }
        public string ProcessFolder() { return Running; }
        public Dictionary<int, bool?> Udp = new Dictionary<int, bool?>();
        public void Stream(bool on) { Udp[47998] = Udp[47999] = on; }
        public bool? HostOwnsUdp(int port) { bool? owned; return Udp.TryGetValue(port, out owned) ? owned : false; }
        public bool Listening(IPAddress address, int port) { return Ports.Contains(port); }
        public bool IsLocalAddress(IPAddress address) { return LocalBind; }
        public string ReadHostConfiguration(string folder) { return Configuration; }
        public void Launch(string executable, string arguments) { Launched.Add(executable + " " + arguments); }
    }
    sealed class RemoteFixtureTransport : IRemotePlayTransport
    {
        public RemotePlayReply Reply = Info("SUNSHINE_SERVER_FREE", 0, 0x30301);
        public readonly List<string> Asked = new List<string>();
        public static RemotePlayReply Info(string state, int app, int codecs)
        {
            return Ok("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root status_code=\"200\"><hostname>PC-DE-TESTE</hostname>" +
                "<appversion>7.1.431.-1</appversion>" +
                "<uniqueid>0123456789ABCDEF</uniqueid><HttpsPort>47984</HttpsPort><ServerCodecModeSupport>" + codecs +
                    "</ServerCodecModeSupport><PairStatus>0</PairStatus>" +
                "<currentgame>" + app + "</currentgame><state>" + state + "</state></root>");
        }
        public static RemotePlayReply Ok(string body) { return new RemotePlayReply { Kind = RemotePlayReplyKind.Ok, Status = 200, Body = body }; }
        public RemotePlayReply Get(IPAddress address, int port, string path, int timeoutMs, CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); Asked.Add(address + ":" + port + path); return Reply; }
    }
    sealed class RemoteFixtureStore : IRemotePlayStore
    {
        public RemotePlaySettings Saved; public int Writes; public bool Fail;
        public string Problem { get { return null; } }
        public RemotePlaySettings Load() { return Saved.Copy(); }
        public void Save(RemotePlaySettings settings) { if (Fail) throw new IOException("bloqueio de teste"); Saved = settings.Copy(); Writes++; }
    }

    sealed partial class Preview
    {
        RemoteFixtureMachine remoteMachine; RemoteFixtureTransport remoteTransport; RemoteFixtureStore remoteFixtureStore;
        // Um tipo com limites conhecidos (Notebook na TV) e os dois do celular.
        static List<RemotePlayDevice> ExampleRemoteDevices()
        {
            var list = new List<RemotePlayDevice>();
            foreach (var kind in new[] { "notebook-tv", "phone", "phone-tv" }) list.Add(RemotePlayCatalog.Create(kind, list));
            return list;
        }
        // Estado usado pelas demais suites: Sunshine pronto, tres perfis sugeridos e uma tela ultrawide.
        void ExampleRemotePlay()
        {
            remoteMachine = new RemoteFixtureMachine(); remoteTransport = new RemoteFixtureTransport();
            remoteFixtureStore = new RemoteFixtureStore { Saved = new RemotePlaySettings { Enabled = true, Devices = ExampleRemoteDevices() } };
            remoteFacts = new HostFacts { Addresses = new List<HostAddress> { new HostAddress { Kind = "Ethernet", Address = "192.168.0.10",
                LinkMbps = 1000 } },
                Displays = new List<HostDisplay> { new HostDisplay { Width = 3440, Height = 1440, Hz = 240, Primary = true } } };
            var facts = remoteFacts; remoteFactsRead = delegate { return facts; };
            remoteBrowse = delegate { return "teste"; }; remoteStartNotice = remoteUnsaved = null; remoteSlider = false;
            remotePage = "main"; remoteOpen = remoteConfirm = null;
            ConfigureRemotePlay(new SunshineProvider(remoteMachine, remoteTransport), remoteFixtureStore, work => work(), work => work());
            remotePlay.Refresh();
        }

        public void VerifyRemotePlay()
        {
            var checks = new List<string>();
            Action<bool, string> check = delegate(bool ok, string why) { if (!ok) throw new Exception("Remote Play: " + why); checks.Add("OK: " + why); };
            VerifyRemoteHost(check); VerifyRemoteSources(check); VerifyRemoteTransport(check); VerifyRemoteUdp(check);
            VerifyRemoteController(check); VerifyRemoteStore(check); VerifyRemoteProfiles(check);
            try { VerifyRemotePanel(check); VerifyRemotePads(check); } finally { ExampleRemotePlay(); SetPanel(0); }
            File.WriteAllText(Path.Combine(Output, "remote-play-verificacao.txt"), "Remote Play: " + checks.Count + " verificacoes aprovadas.\r\n" +
                string.Join("\r\n", checks) +
                "\r\nSubstitutos: nenhum Sunshine, Moonlight, servico, navegador ou aparelho real. Nao comprova transmissao, pareamento ou qualidade de " +
                    "imagem.\r\n", Encoding.UTF8);
        }

        void VerifyRemoteHost(Action<bool, string> check)
        {
            var machine = new RemoteFixtureMachine(); var transport = new RemoteFixtureTransport(); var provider = new SunshineProvider(machine, transport);
            Func<RemotePlayHostSnapshot> read = delegate { return provider.Read(null, CancellationToken.None); };
            var host = read();
            check(host.State == RemotePlayHostState.Ready && host.Session == RemotePlaySession.NoApp && host.VersionChecked && host.AdminListening,
                "resposta valida e o unico caminho para Pronto");
            check(host.Codecs == (RemotePlayCodecs.H264 | RemotePlayCodecs.Hevc | RemotePlayCodecs.Hevc10 | RemotePlayCodecs.Av1 | RemotePlayCodecs.Av110),
                "codecs vem do anuncio do host");
            check(transport.Asked.Count == 1 && transport.Asked[0] == "127.0.0.1:47989/serverinfo", "um pedido so, no proprio PC");
            check(!host.CanStart, "servico em execucao nao oferece iniciar");
            string log = host.Describe();
            check(!log.Contains("PC-DE-TESTE") && !log.Contains("0123456789ABCDEF") && !log.Contains("Teste") && !log.Contains("127.0.0.1"),
                "log sem nome do PC, identificador, pasta ou endereco");

            transport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_BUSY", 7, 1);
            check(read().Session == RemotePlaySession.AppOpen, "aplicativo aberto aparece como aplicativo aberto");
            // Sessao aberta (ADR 0121): so com as duas portas do proprio Sunshine; uma so, ou de outro programa, nao decide.
            check(read().Streaming == false, "sem portas de video e controle nao ha transmissao");
            machine.Stream(true); host = read();
            check(host.Streaming == true && host.Describe().Contains("transmissao=aberta"), "video e controle abertos pelo Sunshine: transmissao aberta");
            machine.Udp[47999] = false; check(!read().Streaming.HasValue, "so uma das portas aberta fica nao confirmada");
            machine.Udp[47998] = machine.Udp[47999] = null; check(!read().Streaming.HasValue, "porta de outro programa ou ilegivel fica nao confirmada");
            machine.Stream(true); machine.Configuration = "port = 48100"; machine.Ports.Add(48100);
            check(read().Streaming == false, "portas da transmissao acompanham a porta configurada");
            machine.Udp[48109] = machine.Udp[48110] = true; check(read().Streaming == true, "porta base diferente: base + 9 e base + 10");
            machine.Udp.Clear(); machine.Configuration = ""; machine.Ports.Remove(48100);
            machine.Install.Version = "2030.1.1"; check(!read().Streaming.HasValue, "versao nao conferida: portas fechadas nao provam ausencia de transmissao");
            machine.Stream(true); check(read().Streaming == true, "versao nao conferida: portas abertas pelo Sunshine ainda valem");
            machine.Udp.Clear(); machine.Install.Version = SunshineProvider.CheckedVersion;
            transport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_BUSY", 0, 1);
            check(read().State == RemotePlayHostState.Ready && read().Session == RemotePlaySession.Unknown,
                "campos contraditorios deixam a sessao desconhecida");
            transport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_FREE", 0, 0);
            check(!read().Codecs.HasValue, "codecs zerados sao nao anunciados, nao uma lista vazia");
            transport.Reply = RemoteFixtureTransport.Info("MJOLNIR_STATE_SERVER_AVAILABLE", 0, 1);
            host = read(); check(host.State == RemotePlayHostState.Error && host.Reason == RemotePlayReason.OtherServer,
                "outro host GameStream nao passa por Sunshine");
            foreach (string body in new[] { "", "nao e xml", "<html><body>ola</body></html>", "<root status_code=\"200\"></root>",
                "<root status_code=\"401\"><state>SUNSHINE_SERVER_FREE</state></root>",
                "<root status_code=\"200\"><state>SUNSHINE_SERVER_FREE</state><currentgame>x</currentgame></root>",
                "<!DOCTYPE r [<!ENTITY a \"b\">]><root status_code=\"200\"><state>&a;</state></root>",
                    "<root status_code=\"200\"><state>SUNSHINE_SERVER_FREE</state>" })
            {
                transport.Reply = RemoteFixtureTransport.Ok(body); host = read();
                check(host.State == RemotePlayHostState.Error && host.Reason == RemotePlayReason.Unrecognized && !host.Codecs.HasValue,
                    "resposta malformada recusada: " + body.Length + " caracteres");
            }
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.Http, Status = 401 };
            check(read().Reason == RemotePlayReason.Refused, "leitura recusada (401) nao vira pronto");
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.Http, Status = 500 };
            check(read().Reason == RemotePlayReason.HttpError, "erro HTTP nao vira pronto");
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.TooLarge };
            check(read().State == RemotePlayHostState.Error, "resposta grande demais recusada");
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.TimedOut }; host = read();
            check(host.State == RemotePlayHostState.Unknown && host.Reason == RemotePlayReason.NoReply && host.AdminListening,
                "porta aberta sem resposta fica nao confirmada");

            transport.Asked.Clear(); machine.Ports.Clear(); host = read();
            check(host.State == RemotePlayHostState.Unavailable && host.Reason == RemotePlayReason.NotListening && transport.Asked.Count == 0,
                "processo sem porta: sem resposta e sem pedido");
            machine.State = RemotePlayService.Starting; check(read().State == RemotePlayHostState.Starting, "servico subindo aparece como iniciando");
            machine.State = RemotePlayService.Stopped; machine.Process = false; host = read(); check(!host.Streaming.HasValue,
                "parado: transmissao nao e afirmada nem negada");
            check(host.State == RemotePlayHostState.Stopped && host.CanStart && transport.Asked.Count == 0, "servico parado pode ser iniciado");
            provider.Start(host);
            check(machine.Launched.Count == 1 && machine.Launched[0] == @"C:\Teste\Sunshine\sunshine.exe --shortcut",
                "inicio pelo atalho oficial, a partir da pasta do servico");
            machine.State = RemotePlayService.Running;
            check(Throws(delegate { provider.Start(host); }) && machine.Launched.Count == 1, "host ja em execucao nunca e iniciado de novo");
            machine.State = RemotePlayService.Missing; machine.Install = new RemotePlayInstall { Folder = @"D:\Portatil", Source = "pasta escolhida",
                Version = "2025.1.1" }; host = read();
            check(host.State == RemotePlayHostState.Stopped && host.Portable && !host.CanStart && !host.VersionChecked,
                "versao portatil parada: sem botao de iniciar e versao marcada");
            check(Throws(delegate { provider.Start(host); }) && machine.Launched.Count == 1, "pasta das preferencias nunca e executada");
            machine.Install = null; host = read();
            check(host.State == RemotePlayHostState.NotInstalled && !host.Installed && provider.AdministrationUrl(host, RemotePlayPage.Home) == null,
                "sem instalacao nao ha pagina de administracao");
            machine.Failure = new IOException(@"C:\Users\alguem\segredo"); host = read();
            check(host.State == RemotePlayHostState.Error && !host.Describe().Contains("alguem"), "falha do Windows nao vaza caminho no log");
            var cancelled = new CancellationTokenSource(); cancelled.Cancel(); machine.Failure = null; bool stopped = false;
            try { provider.Read(null, cancelled.Token); } catch (OperationCanceledException) { stopped = true; }
            check(stopped, "leitura cancelada para antes de consultar o Windows");
        }
        static bool Throws(Action action) { try { action(); return false; } catch (Exception) { return true; } }

        void VerifyRemoteSources(Action<bool, string> check)
        {
            var c = SunshineConfiguration.Parse(null);
            check(!c.Known && !c.Display.Known && c.Port == 47989, "configuracao ilegivel: so a porta padrao, resto desconhecido");
            c = SunshineConfiguration.Parse("");
            check(c.Known && c.Display.Configuration == "disabled" && !c.Display.ChangesDisplay, "arquivo ausente usa os padroes documentados");
            c = SunshineConfiguration.Parse("# comentario\r\nport = 48100 # outra\r\nport = 1\r\nupnp = enabled\r\nmax_bitrate = 40000\r\nbind_address = " +
                "192.168.0.10\r\n" +
                "dd_configuration_option = ensure_primary\r\ndd_hdr_option=disabled\r\ndd_config_revert_on_disconnect = enabled\r\nsemvalor =\r\n= " +
                    "x\r\nsunshine_name = segredo\r\n");
            check(c.Port == 48100 && c.Upnp && c.MaxBitrateKbps == 40000 && c.BindAddress == "192.168.0.10",
                "chaves lidas com as regras do Sunshine (comentario, primeira ocorrencia)");
            check(c.Display.FollowsClientResolution && c.Display.Hdr == "disabled" && c.Display.RevertOnDisconnect, "opcoes de tela lidas");
            check(SunshineConfiguration.Parse("port = 80").Port == 47989 && SunshineConfiguration.Parse("port = 99999").Port == 47989 &&
                SunshineConfiguration.Parse("port = -5").Port == 47989, "porta fora do intervalo documentado e ignorada");
            check(SunshineConfiguration.Parse("output_name = {77f67f3e-754f-5d31-af64-ee037e18100a}").Display.ChoosesScreen &&
                !SunshineConfiguration.Parse("output_name =").Display.ChoosesScreen,
                "tela escolhida no Sunshine e reconhecida, sem guardar o identificador");
            var modeOnly = SunshineConfiguration.Parse("dd_configuration_option = verify_only").Display;
            check(modeOnly.ChangesDisplay && modeOnly.FollowsClientResolution, "verify_only nao mexe nas telas ligadas, mas ainda muda a resolucao");
            check(!SunshineConfiguration.Parse("dd_configuration_option = verify_only\ndd_resolution_option = disabled\ndd_refresh_rate_option = disabled\n" +
                "dd_hdr_option = disabled").Display.ChangesDisplay, "verify_only com tudo desligado nao muda nada");
            var unknown = SunshineConfiguration.Parse("dd_configuration_option = novidade").Display;
            check(!unknown.ChangesDisplay && !unknown.FollowsClientResolution, "opcao desconhecida nao afirma mudanca");
            check(SunshineConfiguration.Parse("dd_configuration_option = novidade").Display.Configuration == "unknown", "opcao nova nao e adivinhada");
            check(SunshineMachine.FolderFromImagePath("\"C:\\Program Files\\Sunshine\\tools\\sunshinesvc.exe\"") == @"C:\Program Files\Sunshine" &&
                SunshineMachine.FolderFromImagePath(@"C:\S\tools\sunshinesvc.exe -x") == @"C:\S", "pasta vem do caminho do servico");
            check(SunshineMachine.FolderFromImagePath(@"\\servidor\s\tools\sunshinesvc.exe") == null &&
                SunshineMachine.FolderFromImagePath(@"C:\S\outro\svc.exe") == null &&
                SunshineMachine.FolderFromImagePath("\"C:\\S") == null && SunshineMachine.FolderFromImagePath("") == null,
                    "caminho de rede ou inesperado recusado");

            var machine = new RemoteFixtureMachine { Configuration = "bind_address = 8.8.8.8" }; var transport = new RemoteFixtureTransport();
                var provider = new SunshineProvider(machine, transport);
            var host = provider.Read(null, CancellationToken.None);
            check(transport.Asked[0].StartsWith("127.0.0.1:", StringComparison.Ordinal) && host.AdminHost == "localhost",
                "endereco que nao e deste PC nunca vira destino");
            machine.LocalBind = true; machine.Configuration = "bind_address = 192.168.0.10\nport = 48100"; machine.Ports = new List<int> { 48100, 48101 };
                host = provider.Read(null, CancellationToken.None);
            check(transport.Asked[1] == "192.168.0.10:48100/serverinfo" && provider.AdministrationUrl(host,
                RemotePlayPage.Pairing) == "https://192.168.0.10:48101/pin", "porta e endereco configurados sao respeitados");
            check(!host.Describe().Contains("192.168"), "endereco configurado fica fora do log");
        }

        // Tabela real do Windows, com portas abertas pelo proprio teste no loopback.
        void VerifyRemoteUdp(Action<bool, string> check)
        {
            int self = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var address in new[] { IPAddress.Loopback, IPAddress.IPv6Loopback })
            {
                int port;
                using (var socket = new Socket(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Bind(new IPEndPoint(address, 0)); port = ((IPEndPoint)socket.LocalEndPoint).Port;
                    var owners = UdpOwners.Of(port);
                    check(owners != null && owners.Contains(self), "porta UDP " + address.AddressFamily + " identificada pelo processo dono");
                    check(!new SunshineMachine().HostOwnsUdp(port).HasValue, "porta aberta por outro programa nao vira sessao do Sunshine");
                }
                var after = UdpOwners.Of(port); check(after != null && !after.Contains(self), "porta UDP " + address.AddressFamily +
                    " fechada deixa de constar");
            }
        }
        // Transporte real contra um servidor local do proprio teste, em porta livre do loopback.
        void VerifyRemoteTransport(Action<bool, string> check)
        {
            var transport = new LocalHttpTransport(); string seen = null;
            var reply = Serve("HTTP/1.1 200 OK\r\nContent-Length: 5\r\nConnection: close\r\n\r\nola!!", 0, transport, 1500, CancellationToken.None, ref seen);
            check(reply.Kind == RemotePlayReplyKind.Ok && reply.Body == "ola!!" && seen.StartsWith("GET /serverinfo HTTP/1.1", StringComparison.Ordinal),
                "GET local completo");
            check(seen.IndexOf("Authorization", StringComparison.OrdinalIgnoreCase) < 0 && seen.IndexOf("Cookie", StringComparison.OrdinalIgnoreCase) < 0,
                "pedido sem credencial nem cookie");
            reply = Serve("HTTP/1.1 302 Found\r\nLocation: http://example.invalid/\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", 0, transport, 1500,
                CancellationToken.None, ref seen);
            check(reply.Kind == RemotePlayReplyKind.Http && reply.Status == 302, "redirecionamento nao e seguido");
            reply = Serve("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", 0, transport, 1500, CancellationToken.None, ref seen);
            check(reply.Kind == RemotePlayReplyKind.Http && reply.Status == 403, "recusa HTTP preserva o codigo");
            reply = Serve("HTTP/1.1 200 OK\r\nContent-Length: 9000000\r\nConnection: close\r\n\r\n", 0, transport, 1500, CancellationToken.None, ref seen);
            check(reply.Kind == RemotePlayReplyKind.TooLarge, "resposta grande demais nao e lida");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            reply = Serve(null, 1500, transport, 300, CancellationToken.None, ref seen);
            check(reply.Kind == RemotePlayReplyKind.TimedOut && watch.ElapsedMilliseconds < 5000, "servidor mudo termina no prazo");
            using (var cancel = new CancellationTokenSource(150))
            {
                bool cancelled = false; try { Serve(null, 1500, transport, 5000, cancel.Token, ref seen); } catch (OperationCanceledException) {
                    cancelled = true; }
                check(cancelled, "cancelamento interrompe um pedido em andamento");
            }
        }
        static RemotePlayReply Serve(string answer, int holdMs, LocalHttpTransport transport, int timeoutMs, CancellationToken ct, ref string seen)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(1); string request = "";
            var server = Task.Factory.StartNew(delegate {
                try
                {
                    using (var client = listener.AcceptTcpClient())
                    using (var stream = client.GetStream())
                    {
                        var buffer = new byte[4096]; int n = stream.Read(buffer, 0, buffer.Length); request = Encoding.ASCII.GetString(buffer, 0, n);
                        if (answer == null) { Thread.Sleep(holdMs); return; }
                        var bytes = Encoding.ASCII.GetBytes(answer); stream.Write(bytes, 0, bytes.Length);
                    }
                }
                catch (IOException) { } catch (SocketException) { }
            });
            try { return transport.Get(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, "/serverinfo", timeoutMs, ct); }
            finally { listener.Stop(); server.Wait(4000); seen = request; }
        }

        void VerifyRemoteController(Action<bool, string> check)
        {
            var machine = new RemoteFixtureMachine(); var transport = new RemoteFixtureTransport(); var queue = new List<Action>();
                DateTime now = DateTime.UtcNow; int changes = 0;
            Action drain = delegate { while (queue.Count > 0) { var next = queue[0]; queue.RemoveAt(0); next(); } };
            var c = new RemotePlayController(new SunshineProvider(machine, transport), queue.Add, work => work(), delegate { return now; });
                c.Changed = delegate { changes++; };
            check(!c.Refresh() && queue.Count == 0 && c.Current.State == RemotePlayHostState.Disabled, "desligada: nenhuma leitura");
            check(!c.Run(p => { }, e => { }) && queue.Count == 0, "desligada: nenhuma acao");
            c.Configure(true, @"D:\Portatil"); check(c.Refresh() && !c.Refresh() && queue.Count == 1, "uma leitura por vez, sem fila");
            drain(); check(c.Current.State == RemotePlayHostState.Ready && c.Current.LastReadyAt == now && !c.Reading &&
                machine.AskedFolder == @"D:\Portatil", "leitura aceita e datada");
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.TimedOut };
            c.Refresh(); drain(); check(c.Current.State == RemotePlayHostState.Unknown && c.Current.LastReadyAt == now, "uma falha isolada nao derruba o host");
            c.Refresh(); drain(); check(c.Current.State == RemotePlayHostState.Unavailable, "segunda falha seguida vira sem resposta");
            transport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_FREE", 0, 1); c.Refresh(); drain();
            transport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.TimedOut }; c.Refresh(); drain();
            check(c.Current.State == RemotePlayHostState.Unknown, "sucesso zera a contagem de falhas");

            c.Refresh(); int before = changes; c.Configure(false, null); drain();
            check(c.Current.State == RemotePlayHostState.Disabled && changes == before + 1, "resposta atrasada nao religa a integracao desligada");
            c.Configure(true, null); c.Refresh(); now = now.AddSeconds(RemotePlayController.ReadDeadlineSeconds + 3);
            check(c.Refresh() && queue.Count == 2, "leitura presa e abandonada e outra comeca");
            now = now.AddSeconds(RemotePlayController.ReadDeadlineSeconds + 3); check(!c.Refresh() && queue.Count == 2 &&
                c.Current.Reason == RemotePlayReason.Stuck, "leituras presas tem limite");
            transport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_FREE", 0, 1); drain();
            check(c.Current.Reason == RemotePlayReason.Stuck && c.Refresh(), "respostas abandonadas sao descartadas e liberam novas leituras"); drain();
            check(c.Current.State == RemotePlayHostState.Ready, "leitura volta depois das presas");

            int done = 0; Exception seen = null;
            check(c.Run(p => { throw new IOException("x"); }, e => { done++; seen = e; }) && !c.Run(p => { }, e => { }), "uma acao por vez");
            drain(); check(done == 1 && seen is IOException && !c.Acting, "erro da acao volta para a interface");
            c.Refresh(); c.Run(p => { }, e => { done++; }); c.Dispose(); drain();
            check(done == 1 && !c.Refresh() && machine.Launched.Count == 0, "encerrar descarta respostas e nao toca no host");
        }

        void VerifyRemoteStore(Action<bool, string> check)
        {
            string folder = Path.Combine(Output, "remoteplay-" + Guid.NewGuid().ToString("N")), path = Path.Combine(folder, "remoteplay.json");
            try
            {
                Directory.CreateDirectory(folder); var store = new RemotePlayStore(path); var s = store.Load();
                check(!s.Enabled && s.Devices.Count == 2 && !s.Devices.Exists(d => d.Edited) && !File.Exists(path) && store.Problem == null,
                    "primeira abertura: desligada, com sugestoes e sem gravar");
                s.Enabled = true; s.Devices[0].Name = "Sala"; s.Devices[0].Edited = true; s.HostFolder = @"D:\Sunshine"; store.Save(s);
                    s = new RemotePlayStore(path).Load();
                check(s.Enabled && s.Devices[0].Name == "Sala" && s.Devices[0].Edited && s.HostFolder == @"D:\Sunshine", "preferencias voltam iguais");
                string text = File.ReadAllText(path);
                check(text.IndexOf("senha", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("password", StringComparison.OrdinalIgnoreCase) < 0 &&
                    !text.Contains("192.168"), "arquivo sem campo de senha ou endereco");
                store.Save(s); File.WriteAllText(path, "{quebrado"); store = new RemotePlayStore(path); s = store.Load();
                check(s.Enabled && s.Devices[0].Name == "Sala" && store.Problem.Contains("backup") && File.ReadAllText(path) == "{quebrado",
                    "arquivo invalido usa o backup sem ser sobrescrito");
                File.WriteAllText(path + ".bak", "tambem nao"); store = new RemotePlayStore(path); s = store.Load();
                check(!s.Enabled && s.Devices.Count == 2 && File.ReadAllText(path) == "{quebrado", "sem backup: padrao com a integracao desligada");
                store.Save(s); check(File.ReadAllText(path + ".invalido") == "{quebrado" && !new RemotePlayStore(path).Load().Enabled,
                    "original invalido e guardado antes da nova gravacao");
                File.WriteAllText(path, "{\"Version\":9,\"Enabled\":true}"); store = new RemotePlayStore(path); s = store.Load();
                check(!s.Enabled && Throws(delegate { store.Save(s); }) && File.ReadAllText(path).Contains("9"), "arquivo de versao mais nova nao e alterado");
                File.WriteAllText(path, "{\"Version\":1}"); s = new RemotePlayStore(path).Load(); check(!s.Enabled && s.Devices.Count == 2,
                    "campos ausentes recebem o padrao");
                var many = new StringBuilder("{\"Version\":1,\"HostFolder\":\"\\\\\\\\servidor\\\\pasta\",\"Devices\":[null");
                for (int i = 0; i < 40; i++) many.Append(",{\"Id\":\"igual\",\"Kind\":\"x\",\"Name\":\"A\\u0007B" + new string('z', 80) +
                    "\",\"Profile\":{\"Width\":1,\"Height\":-1,\"Fps\":999,\"Codec\":77,\"BitrateMbps\":99999}}");
                File.WriteAllText(path, many + "]}"); s = new RemotePlayStore(path).Load(); var d0 = s.Devices[0]; var ids = new HashSet<string>();
                    foreach (var d in s.Devices) ids.Add(d.Id);
                check(s.Devices.Count == RemotePlayCatalog.MaxDevices && ids.Count == s.Devices.Count && s.HostFolder == null,
                    "excesso cortado, IDs unicos e pasta de rede recusada");
                check(d0.Kind == "computer" && d0.Profile.Width == 1920 && d0.Profile.Fps == 60 && d0.Profile.BitrateMbps == RemotePlayCatalog.MaxBitrate &&
                    d0.Name.Length <= RemotePlayCatalog.MaxName && d0.Name.StartsWith("AB", StringComparison.Ordinal),
                    "valores fora das opcoes voltam a sugestao");
                foreach (string bad in new[] { null, "", "relativa", @"\\rede\x", @"C:", @"C:\a\..\b", "C:/x",
                    @"1:\x" }) check(!RemotePlayStore.LocalFolder(bad), "pasta recusada: " + (bad ?? "nula"));
            }
            finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
        }

        void VerifyRemoteProfiles(Action<bool, string> check)
        {
            foreach (var kind in RemotePlayCatalog.Kinds)
                foreach (var suggestion in kind.Suggestions)
                { var d = new RemotePlayDevice { Kind = kind.Key, Name = "x", Profile = suggestion.Profile.Copy() }; check(!RemotePlayCatalog.Normalize(d) &&
                    d.Profile.Same(suggestion.Profile), "sugestao valida: " + kind.Key + " " + suggestion.Label); }
            check(RemotePlayText.Aspect(3840, 2160) == "16:9" && RemotePlayText.Aspect(3120, 1440) == "19,5:9" && RemotePlayText.Aspect(2340,
                1080) == "19,5:9", "proporcoes legiveis");
            var tv = RemotePlayCatalog.Create("notebook-tv", null); var screen = new HostDisplay { Width = 3840, Height = 2160, Primary = true };
            check(tv.Profile.CodecChoice == RemotePlayCodec.Hevc && RemotePlayCatalog.Warnings(tv, null, null).Count == 0 && RemotePlayCatalog.Warnings(tv,
                null, screen).Count == 0, "sem leitura do host nao ha aviso inventado");
            tv.Profile.Codec = (int)RemotePlayCodec.Av1; tv.Profile.Width = 3840; tv.Profile.Height = 2160; tv.Profile.Fps = 120;
                var notes = RemotePlayCatalog.Warnings(tv, null, screen);
            check(notes.Count == 2 && notes[0].Contains("Placas mais antigas") && notes[1].Contains("30 Hz"),
                "AV1 em placa antiga e 4K acima de 30 FPS pela HDMI do notebook avisam");
            tv.Profile.Codec = (int)RemotePlayCodec.Hevc; tv.Profile.Width = 1920; tv.Profile.Height = 1080; tv.Profile.Fps = 60;
            check(RemotePlayCatalog.Warnings(tv, null, screen).Count == 0, "1080p60 no notebook nao recebe o aviso do 4K");
            tv.Profile.Fps = 120; notes = RemotePlayCatalog.Warnings(tv, null, screen); check(notes.Count == 1 && notes[0].Contains("60 Hz"),
                "acima de 60 FPS vale o limite da TV");
            var dex = RemotePlayCatalog.Create("phone-tv", null); check(dex.Profile.Fps == 60 && RemotePlayCatalog.Warnings(dex, null, screen).Count == 0,
                "limite do notebook nao vale para outro aparelho na TV");
            tv = RemotePlayCatalog.Create("notebook-tv", null); screen.Width = 3440; screen.Height = 1440;
            var host = new RemotePlayHostSnapshot { State = RemotePlayHostState.Ready, Codecs = RemotePlayCodecs.H264, MaxBitrateKbps = 20000 };
                host.Display.Known = true; tv.Profile.Hdr = true; tv.Profile.FollowClient = true; tv.Profile.BitrateMbps = 35;
            string all = string.Join("|", RemotePlayCatalog.Warnings(tv, host, screen).ToArray());
            check(all.Contains("não anuncia HEVC") && all.Contains("10 bits") && all.Contains("20 Mbps") && all.Contains("desligada no Sunshine") &&
                all.Contains("faixas"), "desejado e comparado com o anunciado, o limite e a tela");
            host.Display.Configuration = "ensure_active"; check(!string.Join("|", RemotePlayCatalog.Warnings(tv, host, screen).ToArray()).Contains("faixas"),
                "tela que acompanha o aparelho nao avisa faixas");
            // Tela real do PC (21,5:9): quase cabe no celular e perde um quarto numa TV 16:9.
            check(RemotePlayText.BarsPercent(3120, 1440, 3440, 1440) == 9 && RemotePlayText.BarsPercent(2340, 1080, 3440, 1440) == 9 &&
                RemotePlayText.BarsPercent(3840, 2160, 3440, 1440) == 26 && RemotePlayText.BarsPercent(1920, 1080, 3840, 2160) == 0,
                    "tamanho das faixas por aparelho");
            var phone = RemotePlayCatalog.Create("phone", null); var wide = new HostDisplay { Width = 3440, Height = 1440, Primary = true };
            var phoneNotes = RemotePlayCatalog.Warnings(phone, null, wide); check(phoneNotes.Count == 1 && phoneNotes[0].Contains("cerca de 9%"),
                "celular avisa faixas finas");
            // Avaliacao: so da pessoa, com data, e so para os valores testados.
            var judged = RemotePlayCatalog.Create("phone", null); check(judged.ResultChoice == RemotePlayResult.Untested && judged.Status() == "sugestão",
                "perfil novo comeca nao testado");
            judged.Judge(RemotePlayResult.Approved, new DateTime(2026, 12, 28)); check(judged.Status() == "aprovado" && judged.ResultOn == "2026-12-28" &&
                !RemotePlayCatalog.Normalize(judged), "avaliacao com data volta igual do disco");
            judged.Changed(); check(judged.ResultChoice == RemotePlayResult.Untested && judged.ResultOn == null && judged.Edited,
                "mudar o perfil descarta a avaliacao antiga");
            foreach (var bad in new[] { new { Result = 1, On = (string)null }, new { Result = 9, On = "2026-12-28" }, new { Result = 2, On = "28/12" } })
            { judged.Result = bad.Result; judged.ResultOn = bad.On; check(RemotePlayCatalog.Normalize(judged) && judged.Result == 0,
                "avaliacao invalida no disco volta a nao testado: " + bad.Result + " " + bad.On); }
            judged.Judge(RemotePlayResult.Approved, new DateTime(2026, 12, 28)); judged.Profile.Fps = 77; check(RemotePlayCatalog.Normalize(judged) &&
                judged.Result == 0, "valores corrigidos nao herdam a aprovacao");
                        // Cabo em rede privada e Wi-Fi do mesh em rede publica, listado antes pelo Windows.
            var facts = new HostFacts { Addresses = HostFacts.Arrange(new List<HostAddress> {
                new HostAddress { Kind = "Wi-Fi", Address = "192.168.68.9", LinkMbps = 2400, PublicNetwork = true },
                new HostAddress { Kind = "Wi-Fi", Address = "192.168.1.9", LinkMbps = 2400, PublicNetwork = false },
                new HostAddress { Kind = "Ethernet", Address = "192.168.0.10", LinkMbps = 1000 } }) };
            check(facts.Best.Address == "192.168.0.10" && facts.Addresses[1].Address == "192.168.1.9" && facts.Addresses[2].PublicNetwork == true,
                "endereco sugerido: cabo primeiro e rede publica por ultimo");
            check(new HostFacts().Best == null && new HostFacts { Addresses = new List<HostAddress>() }.Best == null, "sem endereco nada e sugerido");
            var list = RemotePlayCatalog.Defaults(); check(RemotePlayCatalog.Create("phone", list).Name == list[0].Name + " 2" &&
                list.TrueForAll(d => d.Kind == "phone" || d.Kind == "phone-tv"), "nomes repetidos recebem numero");
        }
    }
}
