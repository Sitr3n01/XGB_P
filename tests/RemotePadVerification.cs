// Verificacao da barra pelo controle do aparelho (ADR 0123): formato, origem, prova da sessao, vida do controle e dono da barra.
// Sessao, processos, portas, dispositivos, foco e relogio sao substitutos. Nenhum controle ou Sunshine real e lido.
using System;
using System.Collections.Generic;
using System.Windows.Input;
using XGBP.Input;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    // Sunshine de mentira: servico 100, transmissao pelo processo 200, filho dele.
    sealed class RemoteFixtureSession : IRemoteSessionSystem
    {
        public int? Service = 100, Port = 47989;
        public int ParentReads, PortReads;
        public readonly Dictionary<int, int> Parents = new Dictionary<int, int> { { 200, 100 }, { 300, 4 } };
        public readonly Dictionary<int, HashSet<int>> Owners = new Dictionary<int, HashSet<int>>();
        public void Stream(params int[] pids) { Owners[47998] = new HashSet<int>(pids); Owners[47999] = new HashSet<int>(pids); }
        public int? ServiceProcess() { return Service; }
        public int? HostPort() { PortReads++; return Port; }
        public HashSet<int> UdpOwners(int port) { HashSet<int> found; return Owners.TryGetValue(port, out found) ? found : new HashSet<int>(); }
        public int ParentProcess(int pid) { ParentReads++; int parent; return Parents.TryGetValue(pid, out parent) ? parent : 0; }
    }

    sealed partial class Preview
    {
        // Primeiros bytes reais do controle em repouso: 01-7F-81-7F-81-08-00-00-00-00.
        static byte[] RemoteReport(params string[] pressed)
        {
            var r = new byte[64]; r[0] = 1; r[1] = r[3] = 0x7F; r[2] = r[4] = 0x81; r[5] = 8;
            foreach (string button in pressed)
                switch (button)
                {
                    case "PS": r[7] |= 1; break;
                    case "TOUCHPAD": r[7] |= 2; break;
                    case "QUADRADO": r[5] |= 0x10; break;
                    case "X": r[5] |= 0x20; break;
                    case "CIRCULO": r[5] |= 0x40; break;
                    case "TRIANGULO": r[5] |= 0x80; break;
                    case "L1": r[6] |= 1; break;
                    case "R1": r[6] |= 2; break;
                    case "L2": r[6] |= 4; r[8] = 255; break;
                    case "R2": r[6] |= 8; r[9] = 255; break;
                    case "CREATE": r[6] |= 0x10; break;
                    case "OPTIONS": r[6] |= 0x20; break;
                    case "L3": r[6] |= 0x40; break;
                    case "R3": r[6] |= 0x80; break;
                    case "CIMA": r[5] = (byte)(r[5] & 0xF0); break;
                    case "DIREITA": r[5] = (byte)(r[5] & 0xF0 | 2); break;
                    case "BAIXO": r[5] = (byte)(r[5] & 0xF0 | 4); break;
                    case "ESQUERDA": r[5] = (byte)(r[5] & 0xF0 | 6); break;
                    default: throw new ArgumentException(button);
                }
            return r;
        }
        void VerifyRemotePads(Action<bool, string> check)
        {
            VerifyRemotePadFormat(check); VerifyRemoteSessionProof(check); VerifyRemotePadLife(check); VerifyRemotePadBar(check);
        }

        void VerifyRemotePadFormat(Action<bool, string> check)
        {
            Buttons b;
            check(RemotePadReport.Decode(RemoteReport(), 0, 64, out b) && b.Pressed() == "" && b.Hat == 8, "repouso medido no controle real nao aperta nada");
            foreach (string button in new[] { "PS", "TOUCHPAD", "QUADRADO", "X", "CIRCULO", "TRIANGULO", "L1", "R1", "L2", "R2", "CREATE", "OPTIONS", "L3",
                "R3",
                "CIMA", "DIREITA", "BAIXO", "ESQUERDA" })
                check(RemotePadReport.Decode(RemoteReport(button), 0, 64, out b) && b.Pressed() == button, "botao do DualShock 4: " + button);
            var shifted = new byte[130]; RemoteReport("X").CopyTo(shifted, 64);
            check(RemotePadReport.Decode(shifted, 64, 64, out b) && b.Cross && !RemotePadReport.Decode(shifted, 67, 64, out b),
                "deslocamento lido e truncado recusado");
            var other = RemoteReport("PS"); other[0] = 0x11;
            check(!RemotePadReport.Decode(other, 0, 64, out b) && !RemotePadReport.Decode(null, 0, 64, out b) && !RemotePadReport.Decode(RemoteReport(), 0,
                63, out b),
                "outro relatorio, nulo ou com outro tamanho e recusado");

            var events = new List<string>(); DateTime at = new DateTime(2026, 12, 28, 21, 0, 0);
            var feed = new RemotePadFeed("Remoto#0-DS4", e => events.Add(e.Button + (e.Down ? "+" : "-") + (e.Gesture == "SEGURADO" ? "s" : "")));
            Action<int, byte[]> send = delegate(int ms, byte[] r) { at = at.AddMilliseconds(ms); feed.Update(r, 0, r.Length, at); };
            send(0, RemoteReport("PS")); send(50, RemoteReport("PS")); check(events.Count == 0, "botao ja apertado no inicio da leitura nao vale");
            send(50, RemoteReport()); send(50, RemoteReport("BAIXO")); send(2900, RemoteReport("BAIXO"));
            check(string.Join(" ", events) == "BAIXO+", "segurar por menos de 3 s continua apertado");
            send(100, RemoteReport("BAIXO")); send(5000, RemoteReport("BAIXO"));
            check(string.Join(" ", events) == "BAIXO+ BAIXO-", "estado repetido por 3 s, como numa queda de rede, conta como solto uma vez");
            send(100, RemoteReport()); send(100, RemoteReport("X")); check(events[events.Count - 1] == "X+" && events.Count == 3, "mudanca real volta a valer");
            send(100, RemoteReport()); events.Clear(); send(100, RemoteReport("PS")); send(2000, RemoteReport("PS")); send(1100, RemoteReport("PS"));
            check(string.Join(" ", events) == "PS+ PS+s PS-", "PS preso tambem se solta");

            check(PadOrigin.FromViGEmBus(new[] { "HidUsb", "ViGEmBus" }) && !PadOrigin.FromViGEmBus(new[] { "HidUsb", "USBHUB3", "nssvpd" }) &&
                !PadOrigin.FromViGEmBus(null) && !PadOrigin.FromViGEmBus(new[] { "ViGEmBus2", "", null }), "origem pelo nome exato do servico");
            check(PadOrigin.Refusal(new HidDevice { FromViGEmBus = true }) != null && PadOrigin.Refusal(new HidDevice()) == null,
                "DualSense criado no ViGEmBus e recusado; o fisico e o do DSX nao");
            check(Hid.DualSenseKind(@"\\?\hid#vid_054c&pid_0ce6&mi_03#1") == "USB" && Hid.DualSenseKind("vid&0002054c_pid&0df2") == "BT" &&
                Hid.DualSenseKind(@"\\?\hid#vid_054c&pid_05c4&rev_0100#1") == null, "leitura local continua so com DualSense e Edge");
            check(Hid.RemotePadKind(@"\\?\hid#vid_054c&pid_05c4&rev_0100#1") == "DS4" && Hid.RemotePadKind("vid_054c&pid_0ce6") == null &&
                Hid.RemotePadKind("vid&0002054c_pid&05c4") == null, "leitura remota so com o DualShock 4 por USB");
        }

        void VerifyRemoteSessionProof(Action<bool, string> check)
        {
            var system = new RemoteFixtureSession(); var session = new RemoteSession(system);
            check(session.Read() == RemoteSessionState.Closed && session.Problem == RemoteSessionProblem.None, "sem portas nao ha sessao");
            system.Stream(200); check(session.Proven(), "duas portas do filho do servico provam a sessao");
            int reads = system.ParentReads; session.Read(); session.Read(); check(system.ParentReads == reads && system.PortReads == 1,
                "dono provado nao e listado a cada leitura");
            system.Stream(300); check(session.Read() == RemoteSessionState.Unknown && session.Problem == RemoteSessionProblem.Process,
                "processo fora do servico, mesmo com as portas certas, nao prova");
            system.Stream(200); check(session.Proven(), "dono volta a ser provado");
            system.Owners[47999] = new HashSet<int> { 300 }; check(!session.Proven() && session.Problem == RemoteSessionProblem.Ports,
                "portas de processos diferentes nao provam");
            system.Owners[47999] = new HashSet<int>(); check(session.Read() == RemoteSessionState.Unknown, "so a porta de video nao prova");
            system.Stream(200, 300); check(!session.Proven(), "porta dividida com outro processo nao prova");
            system.Owners[47998] = null; check(session.Read() == RemoteSessionState.Unknown, "Windows sem resposta nao vira sessao");
            system.Stream(200); system.Service = null; check(session.Read() == RemoteSessionState.Unknown, "servico ilegivel nao prova");
            system.Service = 0; check(session.Read() == RemoteSessionState.Closed && session.Problem == RemoteSessionProblem.Service,
                "servico parado: sem sessao");
            system.Service = 101; check(!session.Proven() && session.Problem == RemoteSessionProblem.Process, "servico novo exige provar o dono de novo");
            system.Parents[200] = 101; check(session.Proven(), "filho do servico novo volta a valer");
            system.Service = 102; system.Port = null; check(!session.Proven() && session.Problem == RemoteSessionProblem.Version,
                "versao nao conferida nunca prova");
            system.Port = 48100; system.Parents[200] = 102; check(session.Read() == RemoteSessionState.Closed, "portas acompanham a porta configurada");
            system.Owners[48109] = system.Owners[48110] = new HashSet<int> { 200 }; check(session.Proven(), "porta base diferente");
        }

        // Controle de mentira: um caminho por dispositivo; os relatorios entram por Report.
        static HidDevice RemoteDeviceFixture(string path, bool vigem) { return new HidDevice { Path = path, Kind = "DS4", FromViGEmBus = vigem }; }
        void VerifyRemotePadLife(Action<bool, string> check)
        {
            bool open = false; int finds = 0; var present = new List<HidDevice> { RemoteDeviceFixture("a", true), RemoteDeviceFixture("b", false) };
            var events = new List<string>(); DateTime at = new DateTime(2026, 12, 28, 21, 0, 0);
            var monitor = new RemotePadMonitor(delegate { return open; }) { ReadDevices = false, Find = delegate { finds++; return present; } };
            monitor.ButtonChanged += e => events.Add(e.Button + (e.Down ? "+" : "-")); monitor.DeviceLost += d => events.Add("saiu " + d);
            Action<string, string[]> send = delegate(string path, string[] pressed) { at = at.AddMilliseconds(100); monitor.Report(path,
                RemoteReport(pressed), 0, 64, at); };
            var none = new string[0]; var ps = new[] { "PS" }; var cross = new[] { "X" };
            monitor.Poll(); check(finds == 0 && monitor.Count == 0 && !monitor.SessionOpen, "sem sessao nenhum controle e procurado ou aberto");
            send("a", none); send("a", ps); check(events.Count == 0, "controle que sobrou sem sessao nao abre nada");
            open = true; monitor.Poll(); check(monitor.Count == 1 && monitor.SessionOpen, "com a sessao, so o DualShock 4 do ViGEmBus entra");
            monitor.Poll(); check(monitor.Count == 1, "o mesmo controle nao entra duas vezes");
            send("a", none); send("a", ps); send("a", none); send("b", none); send("b", ps); check(string.Join(" ", events) == "PS+ PS-",
                "PS publicado so do controle aceito");
            // A sessao acaba com o botao apertado: saida sem soltura.
            events.Clear(); send("a", cross); open = false; monitor.Poll(); send("a", none);
            check(string.Join(" ", events) == "X+ saiu Remoto#0-DS4" && monitor.Count == 0, "sessao encerrada solta o controle sem inventar soltura");
            // O Sunshine reaproveita o controle na reconexao.
            events.Clear(); open = true; monitor.Poll(); send("a", cross); check(events.Count == 0, "reconexao espera o controle em repouso");
            send("a", none); send("a", ps); check(string.Join(" ", events) == "PS+", "controle reaproveitado volta a valer");
            // Entre duas varreduras: o PS confere a sessao na hora.
            events.Clear(); send("a", none); open = false; events.Clear(); send("a", ps); send("a", none); send("a", ps);
            check(string.Join(" ", events) == "saiu Remoto#1-DS4" && !monitor.SessionOpen, "PS depois do fim da sessao e recusado antes da varredura");
            var failing = new RemotePadMonitor(delegate { throw new InvalidOperationException(); }) { ReadDevices = false, Find = delegate { finds = -1;
                return present; } };
            failing.Poll(); check(finds != -1 && !failing.SessionOpen, "falha ao conferir conta como sem sessao");
            open = true; monitor.Poll(); events.Clear(); monitor.Stop(); send("a", none); send("a", ps); monitor.Poll();
            check(string.Join(" ", events) == "saiu Remoto#2-DS4" && monitor.Count == 0, "encerrado nao le nem reabre");
        }

        void VerifyRemotePadBar(Action<bool, string> check)
        {
            var oldRead = activationRead; var oldFocus = controllerFocus; var oldClock = controllerNow; bool oldDesktop = launchPreferences.DesktopWinG;
            var system = new RemoteFixtureSession(); RemotePadMonitor monitor = null; bool? mode = true; DateTime clock = DateTime.Now.AddMinutes(1);
            var present = new List<HidDevice> { RemoteDeviceFixture("a", true) };
            try
            {
                ExampleRemotePlay(); Hide(); ClearGuide(); activationRead = delegate { return mode; }; ActivationAllowed();
                controllerFocus = delegate { return true; }; controllerNow = delegate { return clock; };
                remoteSessionCreate = delegate { return new RemoteSession(system); };
                remotePadCreate = delegate(RemoteSession s) { monitor = new RemotePadMonitor(s.Proven) { ReadDevices = false, Find = delegate {
                    return present; } }; return monitor; };
                Action<int> wait = delegate(int ms) { clock = clock.AddMilliseconds(ms); };
                Action<string[]> remote = delegate(string[] pressed) { wait(100); monitor.Report("a", RemoteReport(pressed), 0, 64, clock); PumpMotion(1); };
                Action<string> tap = delegate(string button) {
                    remote(new[] { button }); if (button == "PS") { wait(50); TickGuide(); } remote(new string[0]);
                };
                Action<string, bool> local = delegate(string button, bool down) {
                    wait(100); OnController(new ButtonEvent { Device = "DualSense#0-BT", Button = button, Down = down, Time = clock });
                };
                Action<string> localTap = delegate(string button) { local(button, true); local(button, false); };

                // Opcao: desligada de fabrica, no painel, gravada e com o estado explicado.
                UpdateRemotePads(); check(monitor == null && !remoteSettings.OpenBar, "opcao desligada de fabrica: nada e lido");
                Show(); SetPanel(RemotePlayPanel); check(RemoteHas("a barra ignora o controle ligado ao aparelho"), "desligada explica o que acontece");
                FocusHome("rp-openbar"); Activate(); window.UpdateLayout();
                check(monitor != null && remoteFixtureStore.Saved.OpenBar && FocusedTag() == "rp-openbar" && RemoteHas("Aguardando uma sessão"),
                    "ligar grava e aguarda uma sessao");
                system.Port = null; system.Service = 101; monitor.Poll(); PumpMotion(1); RenderRemotePlay(); check(RemoteHas("versão conferida do Sunshine"),
                    "versao nao conferida explica a indisponibilidade");
                system.Port = 47989; system.Service = 100; system.Stream(200); monitor.Poll(); PumpMotion(1); window.UpdateLayout();
                check(RemoteHas("Controle do aparelho pronto") && RemoteHas("comanda até ela fechar"), "sessao com controle aparece pronta");
                    SaveRender("remote-play-controle");
                launchPreferences.DesktopWinG = false; RenderRemotePlay(); check(RemoteHas("Usar a barra no desktop"), "sem a opcao do desktop o painel avisa");
                Hide(); SetPanel(0);

                // Abrir, navegar e fechar de longe; o controle local nao interfere, mas o PS dele fecha.
                remote(new string[0]); remote(new[] { "PS" }); check(!window.IsVisible, "PS remoto espera a decisao de 40 ms"); wait(50); TickGuide();
                check(window.IsVisible && steamGuideOpening && RemoteOwnsBar, "PS remoto abre a barra pelo caminho da Steam"); remote(new string[0]);
                FocusHome("steam-home"); var start = Keyboard.FocusedElement; localTap("BAIXO"); check(Keyboard.FocusedElement == start,
                    "controle local nao navega na barra aberta de longe");
                tap("BAIXO"); check(Keyboard.FocusedElement != start, "controle remoto navega"); localTap("CIRCULO"); check(window.IsVisible,
                    "circulo local nao fecha a barra do outro");
                local("PS", true); local("PS", false); check(!window.IsVisible && padOwner == null, "PS local fecha a barra aberta de longe");
                local("PS", true); local("PS", false); check(window.IsVisible && padOwner == LocalPads, "PS local abre e assume");
                FocusHome("steam-home"); start = Keyboard.FocusedElement; tap("BAIXO"); check(Keyboard.FocusedElement == start,
                    "controle remoto nao navega na barra local");
                tap("PS"); check(!window.IsVisible, "PS remoto fecha a barra local");
                RequestActivation("Win+G"); check(window.IsVisible && padOwner == null, "Win+G abre sem dono"); FocusHome("steam-home"); tap("BAIXO");
                check(RemoteOwnsBar, "primeiro controle usado assume a barra sem dono"); Hide();

                // As regras de abertura continuam as mesmas.
                mode = null; ActivationAllowed(); tap("PS"); check(!window.IsVisible, "modo desconhecido bloqueia o PS remoto");
                mode = false; ActivationAllowed(); tap("PS"); check(!window.IsVisible, "desktop sem a opcao bloqueia o PS remoto");
                launchPreferences.DesktopWinG = true; ActivationAllowed(); tap("PS"); check(window.IsVisible, "desktop com a opcao aceita o PS remoto");
                    tap("PS");
                launchPreferences.DesktopWinG = false; mode = true; ActivationAllowed(); check(!window.IsVisible, "PS remoto tambem fecha");
                verifyResumeInput = true; resumeGesture.Suspend(); resumeGesture.Resume(); tap("PS");
                check(window.IsVisible && !resumeGesture.Snapshot.PsConsumed, "PS remoto nao conta como quem acordou o PC"); resumeGesture.CancelSuspend();
                    verifyResumeInput = false;

                // Energia: aviso so para quem esta longe. Bateria: o controle do aparelho nunca aparece como o DualSense.
                SetPanel(4); RequestSystemPower(XGBP.Desktop.SystemPowerAction.Suspend);
                    check(ProductText(body).Contains("pode não ligar de novo à distância"), "energia avisa quem esta longe");
                window.UpdateLayout(); SaveRender("remote-play-energia"); padOwner = LocalPads; RebuildPowerConfirmation();
                check(!ProductText(body).Contains("à distância"), "energia no controle local continua igual"); SystemPowerBack(); SetPanel(0);
                    padOwner = RemotePads;
                check(!new List<string>(batteries.Keys).Exists(RemotePadMonitor.IsRemote), "controle remoto nao entra na bateria");

                // Segurar para fechar: igual de longe, e uma sessao que acaba no meio nao abre nem fecha o app.
                var switched = new List<string>(); var closed = new List<string>(); var oldSwitch = switchApp; var oldClose = appClose;
                switchApp = delegate(XGBP.Desktop.DesktopWindow w) { switched.Add(w.Key); }; appClose = delegate(XGBP.Desktop.DesktopWindow w) {
                    closed.Add(w.Key); };
                try
                {
                    openApps = ExampleOpenApps(); RebuildOpenApps(); openAppsRow[0].Focus(); string app = FocusedTag(); remote(new[] { "X" });
                    check(holdTimer.IsEnabled && holdSource == "pad", "segurar comeca tambem de longe"); HoldElapsed(); remote(new string[0]);
                    check(FocusedTag() == "close-" + app && closed.Count == 0 && switched.Count == 0, "segurar so mostra o X; soltar nao fecha"); tap("X");
                    check(closed.Count == 1, "outro aperto no X fecha o app"); closingApp = null; ClearFeedback();
                    openApps = ExampleOpenApps(); RebuildOpenApps(); openAppsRow[0].Focus(); remote(new[] { "X" }); system.Stream(); monitor.Poll();
                        PumpMotion(1);
                    check(!holdTimer.IsEnabled && appCloseTag == null && switched.Count == 0 && closed.Count == 1,
                        "sessao encerrada no meio cancela o segurar");
                    check(window.IsVisible && padOwner == null && buttonsHeldAt.Count == 0 && remoteHeld.Count == 0,
                        "barra continua aberta, sem dono e sem botao preso");
                }
                finally { switchApp = oldSwitch; appClose = oldClose; }
                FocusHome("steam-home"); localTap("BAIXO"); check(padOwner == LocalPads, "controle local assume depois da queda"); Hide();
                tap("PS"); check(!window.IsVisible, "controle que sobrou depois da sessao nao abre a barra");
                system.Stream(200); monitor.Poll(); PumpMotion(1); remote(new string[0]); remote(new[] { "PS" }); system.Stream(); monitor.Poll();
                    PumpMotion(1); wait(50); TickGuide();
                check(!window.IsVisible && guideDownDevices.Count == 0, "sessao que acaba com o PS apertado nao abre a barra");

                // Desligar vale na hora, inclusive para o que ja estava na fila.
                system.Stream(200); monitor.Poll(); PumpMotion(1); remote(new string[0]); wait(100); monitor.Report("a", RemoteReport("PS"), 0, 64, clock);
                remoteSettings.OpenBar = false; UpdateRemotePads(); PumpMotion(1); wait(50); TickGuide(); check(!window.IsVisible && remotePads == null,
                    "opcao desligada descarta o PS na fila");
                remoteSettings.OpenBar = true; remoteSettings.Enabled = false; UpdateRemotePads(); check(remotePads == null,
                    "integracao desligada nao le o controle");
            }
            finally
            {
                remoteSettings.OpenBar = false; UpdateRemotePads(); remotePadCreate = null; remoteSessionCreate = delegate {
                    return new RemoteSession(new WindowsRemoteSession()); };
                launchPreferences.DesktopWinG = oldDesktop; activationRead = oldRead; controllerFocus = oldFocus; controllerNow = oldClock; padOwner = null;
                    verifyResumeInput = false;
                resumeGesture.CancelSuspend(); ClearGuide(); Hide(); ActivationAllowed(); Show();
            }
        }
    }
}
