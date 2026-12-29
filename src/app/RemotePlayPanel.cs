// Painel Remote Play (ADR 0120): host Sunshine, perfis dos aparelhos e diagnostico. A barra gerencia; quem transmite e o
// Sunshine, e quem escolhe resolucao, codec e bitrate e o Moonlight. Leitura so com o painel aberto e a integracao ligada.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        const int RemotePlayPanel = 11;
        const string RemotePlayScope = "11";
        readonly DispatcherTimer remoteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        // Bitrate: grava 600 ms depois do ultimo movimento do slider.
        readonly DispatcherTimer remoteSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        RemotePlayController remotePlay;
        IRemotePlayStore remoteStore;
        RemotePlaySettings remoteSettings;
        HostFacts remoteFacts;
        Func<HostFacts> remoteFactsRead = HostFacts.Read;
        string remotePage = "main", remoteOpen, remoteConfirm, remoteSignature, remoteLogged;
        bool remoteFactsBusy, remoteOpenRendered;

        void StartRemotePlay()
        {
            remoteSaveTimer.Tick += delegate { FlushRemoteSlider(); };
#if XGB_VERIFY
            if (verify) { ExampleRemotePlay(); return; }
#endif
            ConfigureRemotePlay(new SunshineProvider(), new RemotePlayStore(RemotePlayStore.DefaultPath),
                work => Task.Factory.StartNew(work), Dispatch);
            remoteTimer.Tick += delegate { RemoteTick(); };
        }
        void ConfigureRemotePlay(IRemotePlayProvider provider, IRemotePlayStore store, Action<Action> worker, Action<Action> post)
        {
            if (remotePlay != null) remotePlay.Dispose();
            remoteStore = store; remoteSettings = store.Load();
            if (store.Problem != null) WriteLog("remote play: preferencias | " + store.Problem);
            remotePlay = new RemotePlayController(provider, worker, post, delegate { return DateTime.UtcNow; });
            remotePlay.Configure(remoteSettings.Enabled, remoteSettings.HostFolder);
            remotePlay.Changed = RemoteChanged;
            UpdateRemotePads();
        }
        bool RemotePolling { get { return window.IsVisible && panel == RemotePlayPanel && remotePlay != null && remotePlay.Enabled; } }
        void RemoteTick()
        {
            if (disposed || !RemotePolling) return;
            remotePlay.Refresh();
            if (remotePage == "network" || remotePage == "display") ReadRemoteFacts();
        }
        // A barra reabre no mesmo painel: le ja, em vez de mostrar por ate 5 s o estado de quando ela fechou.
        void ReopenRemotePlay() { if (!RemotePolling) return; remotePlay.Refresh(); ReadRemoteFacts(); }
        void RemoteChanged()
        {
            string text = remotePlay.Current.Describe();
            if (text != remoteLogged) { remoteLogged = text; WriteLog("remote play: " + text + " | " + remotePlay.Current.ElapsedMs + " ms"); }
            CheckRemoteStart();
            RenderRemotePlay();
        }
        void ReadRemoteFacts()
        {
            if (remoteFactsBusy || disposed) return;
            var read = remoteFactsRead;
            if (verify) { remoteFacts = read(); return; }
            remoteFactsBusy = true;
            Task.Factory.StartNew(delegate {
                HostFacts found = null;
                try { found = read(); } catch (Exception ex) { WriteLog("remote play: enderecos e telas nao lidos | " + ex.GetType().Name); }
                Dispatch(delegate { remoteFactsBusy = false; remoteFacts = found ?? new HostFacts(); RenderRemotePlay(); });
            });
        }
        void EnterRemotePlay()
        {
            remotePage = "main"; remoteOpen = null; remoteConfirm = null;
            BuildRemotePlayPanel();
            if (!verify) QueueUi(delegate { if (!RemotePolling) return; remotePlay.Refresh(); ReadRemoteFacts(); }, DispatcherPriority.Background);
        }

        RemotePlayDevice RemoteDevice()
        {
            return remotePage.StartsWith("device:", StringComparison.Ordinal) ? remoteSettings.Devices.Find(d => "device:" + d.Id == remotePage) : null;
        }
        // Tudo o que aparece na tela. Leitura nova sem mudanca visivel nao reconstroi o painel.
        string RemoteSignature()
        {
            var h = remotePlay.Current; var c = CultureInfo.InvariantCulture;
            var text = new StringBuilder(remotePage + "|" + remoteOpen + "|" + remoteConfirm + "|" + remotePlay.Enabled + "|" + remoteSettings.HostFolder +
                "|" + remotePlay.Acting + (remoteStartNotice != null));
            text.AppendFormat(c, "|{0}/{1}/{2}/{3}/{4}/{5}/{6}/{7}/{8}/{9}/{10}/{11}/{12}", h.State, h.Session, h.Reason, h.Service, h.Source, h.Version,
                h.Port, h.AdminPort, h.AdminListening, h.CanStart, h.UpnpEnabled, h.MaxBitrateKbps, h.Codecs);
            text.Append("|" + h.Streaming + h.Display.ChoosesScreen + RemotePadSignature());
            text.AppendFormat(c, "|{0}/{1}/{2}/{3}/{4}/{5}/{6}", h.ObservedAt == DateTime.MinValue, h.Display.Known, h.Display.Configuration,
                h.Display.Resolution,
                h.Display.RefreshRate, h.Display.Hdr, h.Display.RevertOnDisconnect);
            foreach (var d in remoteSettings.Devices)
                text.AppendFormat(c, "|{0}/{1}/{2}/{3}/{4}/{5}/{6}/{7}/{8}/{9}", d.Id, d.Name, d.Edited, d.Profile.Width, d.Profile.Height, d.Profile.Fps,
                    d.Profile.Codec,
                    d.Profile.BitrateMbps, d.Profile.Hdr, d.Profile.FollowClient).Append("/" + d.Result + d.ResultOn);
            if (remoteFacts != null)
            {
                if (remoteFacts.Addresses != null) foreach (var a in remoteFacts.Addresses) text.Append("|" + a.Kind + a.Address + a.LinkMbps +
                    a.PublicNetwork);
                if (remoteFacts.Displays != null) foreach (var d in remoteFacts.Displays) text.Append("|" + d.Text() + d.Primary);
            }
            return text.ToString();
        }
        void RenderRemotePlay()
        {
            // Durante o arraste do bitrate, reconstruir tiraria o controle de baixo do ponteiro.
            if (panel != RemotePlayPanel || !window.IsVisible || SliderDragging || RemoteSignature() == remoteSignature) return;
            ArriveWithMotion(delegate { RebuildRemotePlay(null); });
        }
        void RebuildRemotePlay(string focusTag, int direction = 0)
        {
            if (panel != RemotePlayPanel) return;
            var focused = Keyboard.FocusedElement as Control; bool inside = focused != null && actions.Contains(focused);
            string tag = focusTag ?? (inside ? focused.Tag as string : null);
            double height = direction != 0 ? ReleaseSidebarHeight() : 0;
            var scroll = (ScrollViewer)window.FindName("BodyScroll"); double offset = direction != 0 ? 0 : scroll.VerticalOffset;
            CancelElementMotion(body); body.Children.Clear(); actions.Clear(); flyout = null; flyoutSelector = null; panelFill = null;
            if (direction != 0) ClearFeedback(true);
            BuildRemotePlayPanel();
            window.UpdateLayout(); scroll.ScrollToVerticalOffset(offset);
            if (inside || focusTag != null || direction != 0)
            {
                var target = tag == null ? null : actions.Find(c => (string)c.Tag == tag && c.IsEnabled);
                if (target == null) target = actions.Find(c => c.IsEnabled);
                if (target != null) target.Focus();
            }
            if (direction != 0) { MotionHeight(height); MotionReveal(MotionPart("PanelContent"), MotionNormal, direction * 24, 0); }
        }
        void OpenRemotePage(string page)
        {
            FlushRemoteSlider();
            remotePage = page; remoteOpen = null; remoteConfirm = null;
            if (page == "network" || page == "display" || page == "pair") ReadRemoteFacts();
            RebuildRemotePlay(null, 1);
            ActionSound("mover");
        }
        // Circulo/Esc: fecha a lista, depois a confirmacao, depois volta para a pagina principal do painel.
        bool RemoteBack()
        {
            if (panel != RemotePlayPanel) return false;
            if (remoteOpen != null) { string id = remoteOpen; MotionCloseFlyout(); remoteOpen = null;
                ResizeWithFlyout(delegate { RebuildRemotePlay("rp-" + id); }); return true; }
            if (remoteConfirm != null) { string from = remoteConfirm; remoteConfirm = null; RebuildRemotePlay("rp-" + from); return true; }
            if (remotePage == "main") return false;
            string entry = RemoteDevice() != null ? "rp-" + remotePage : "rp-page-" + remotePage;
            FlushRemoteSlider();
            remotePage = "main"; RebuildRemotePlay(entry, -1); return true;
        }
        // Lista aberta: o foco circula entre o seletor e as opcoes.
        bool NavigateRemotePlay(Control focused, string key)
        {
            if (panel != RemotePlayPanel || remoteOpen == null) return false;
            if (key == "ESQUERDA" || key == "DIREITA") return true;
            string selector = "rp-" + remoteOpen;
            var ring = actions.FindAll(c => { var t = c.Tag as string; return t == selector || t != null && t.StartsWith(selector + "-opt-",
                StringComparison.Ordinal); });
            int at = ring.IndexOf(focused);
            if (at < 0) return false;
            ring[(at + (key == "CIMA" ? -1 : 1) + ring.Count) % ring.Count].Focus();
            return true;
        }

        void BuildRemotePlayPanel()
        {
            remoteOpenRendered = false;
            if (remotePage.StartsWith("device:", StringComparison.Ordinal) && RemoteDevice() == null) remotePage = "main";
            // Paginas do host so existem com a integracao ligada.
            if (!remotePlay.Enabled) { remotePage = "main"; if (remoteConfirm == "start") remoteConfirm = null; }
            var device = RemoteDevice();
            ((TextBlock)window.FindName("PanelTitle")).Text = device != null ? device.Name : remotePage == "pair" ? "Parear aparelho" : remotePage == "add" ?
                "Novo perfil" :
                remotePage == "network" ? "Rede" : remotePage == "display" ? "Tela do PC" : "Remote Play";
            if (device != null) BuildRemoteDevice(device);
            else if (remotePage == "pair") BuildRemotePairing();
            else if (remotePage == "add") BuildRemoteAdd();
            else if (remotePage == "network") BuildRemoteNetwork();
            else if (remotePage == "display") BuildRemoteDisplay();
            else BuildRemoteMain();
            if (!remoteOpenRendered) remoteOpen = null;
            remoteSignature = RemoteSignature();
        }
        void BuildRemoteMain()
        {
            var host = remotePlay.Current;
            if (!remotePlay.Enabled)
            {
                Caption("INTEGRAÇÃO");
                RemoteEnableRow();
                ConnectionNote("Jogue neste PC a partir de outro cômodo: o Sunshine transmite daqui e o Moonlight recebe no outro aparelho.");
                ConnectionNote("Com a integração desligada, a barra não lê nada do Sunshine. Ligá-la não instala, não abre e não altera nenhum programa.");
                return;
            }
            Caption("HOST");
            var row = ConnectionButton(body, remotePlay.Provider.Name, RemoteStateText(host), "rp-host", delegate { ReadRemoteNow(); });
            row.ToolTip = remotePlay.Provider.Name + " · " + RemoteStateText(host) + ". Aperte para ler de novo.";
            if (host.State == RemotePlayHostState.Ready) ((TextBlock)((Grid)row.Content).Children[1]).Foreground = Brush("AccentText");
            foreach (var note in RemoteHostNotes(host)) ConnectionNote(note);
            BuildRemoteHostActions(host);

            Caption("PERFIS · " + remoteSettings.Devices.Count);
            foreach (var entry in remoteSettings.Devices)
            {
                var d = entry;
                ConnectionButton(body, d.Name, d.Profile.Summary() + (d.Status().Length > 0 ? " · " + d.Status() : "") + "  ›", "rp-device:" + d.Id, delegate {
                    OpenRemotePage("device:" + d.Id); });
            }
            bool full = remoteSettings.Devices.Count >= RemotePlayCatalog.MaxDevices;
            var add = ConnectionButton(body, "Novo perfil", full ? "limite de " + RemotePlayCatalog.MaxDevices : "›", "rp-page-add", delegate {
                OpenRemotePage("add"); });
            add.IsEnabled = !full; add.Opacity = full ? .45 : 1;
            ConnectionNote("Referência do que escolher no Moonlight de cada aparelho. A barra não altera o Moonlight nem sabe quem está pareado ou conectado.");

            BuildRemotePadSection();
            Caption("DIAGNÓSTICO");
            ConnectionButton(body, "Rede e endereços", "›", "rp-page-network", delegate { OpenRemotePage("network"); });
            ConnectionButton(body, "Tela do PC", (host.Display.Known && host.Installed ? RemoteDisplayText(host.Display) + "  " : "") + "›",
                "rp-page-display", delegate { OpenRemotePage("display"); });
            Caption("INTEGRAÇÃO");
            RemoteEnableRow();
            BuildRemoteFolder(host);
        }
        void RemoteEnableRow()
        {
            var row = ToggleSetting(body, "Integração com o Sunshine", remotePlay.Enabled, "rp-enabled", ToggleRemotePlay);
            row.ToolTip = "Liga a leitura do Sunshine neste painel. Desligar não encerra o Sunshine nem os jogos.";
        }
        void BuildRemoteHostActions(RemotePlayHostSnapshot host)
        {
            if (host.State == RemotePlayHostState.NotInstalled)
            {
                ConnectionButton(body, "Guia oficial do Sunshine", "↗", "rp-guide", OpenRemoteGuide);
                return;
            }
            if (remoteConfirm == "start" && host.CanStart)
            {
                ConnectionQuestion(body, "Iniciar o Sunshine? O Windows pode pedir administrador. Depois disso, aparelhos já pareados podem se conectar " +
                    "pela rede local.");
                ConnectionButton(body, "Cancelar", "", "rp-start-cancel", delegate { remoteConfirm = null; RebuildRemotePlay("rp-start"); });
                ConnectionButton(body, "Iniciar o Sunshine", "", "rp-start-confirm", StartRemoteHost);
            }
            else if (host.CanStart && remotePlay.Provider.Capabilities.StartsHost)
            {
                var start = ConnectionButton(body, "Iniciar o Sunshine", remotePlay.Acting || remoteStartNotice != null ? "Aguardando…" : "", "rp-start",
                    AskRemoteStart);
                start.IsEnabled = !remotePlay.Acting && remoteStartNotice == null; start.Opacity = start.IsEnabled ? 1 : .45;
            }
            // Antes da primeira leitura nada foi observado: nenhum botao afirma "sem resposta".
            if (!host.Installed || host.State == RemotePlayHostState.Stopped || host.ObservedAt == DateTime.MinValue) return;
            var admin = ConnectionButton(body, "Administração do Sunshine", host.AdminListening ? "↗" : "Sem resposta", "rp-admin", delegate {
                OpenRemoteAdministration(RemotePlayPage.Home); });
            admin.IsEnabled = host.AdminListening; admin.Opacity = host.AdminListening ? 1 : .45;
            ConnectionButton(body, "Parear um aparelho", "›", "rp-page-pair", delegate { OpenRemotePage("pair"); });
        }
        // So para a versao portatil: com o servico instalado, o Windows ja diz onde o Sunshine esta.
        void BuildRemoteFolder(RemotePlayHostSnapshot host)
        {
            if (remoteSettings.HostFolder != null)
                ConnectionButton(body, "Esquecer a pasta portátil", "", "rp-folder-forget",
                    ForgetRemoteFolder).ToolTip = "Volta a procurar o Sunshine pelo Windows. Nenhum arquivo é apagado.";
            else if (host.State == RemotePlayHostState.NotInstalled || host.Source == "programa aberto")
                ConnectionButton(body, "Localizar versão portátil aberta", "", "rp-folder",
                    FindRemoteFolder).ToolTip = "Para a versão portátil: abra o Sunshine e guarde a pasta dele, só para leitura.";
        }

        static string RemoteStateText(RemotePlayHostSnapshot h)
        {
            switch (h.State)
            {
                case RemotePlayHostState.Disabled: return "Desligado";
                case RemotePlayHostState.NotInstalled: return "Não encontrado";
                case RemotePlayHostState.Stopped: return "Parado";
                case RemotePlayHostState.Starting: return "Iniciando…";
                case RemotePlayHostState.Unavailable: return "Sem resposta";
                case RemotePlayHostState.Ready: return h.Streaming == true ? "Em sessão" : "Pronto";
                case RemotePlayHostState.Error: return "Não reconhecido";
            }
            return h.ObservedAt == DateTime.MinValue ? "Lendo…" : "Não confirmado";
        }
        static List<string> RemoteHostNotes(RemotePlayHostSnapshot h)
        {
            var notes = new List<string>();
            switch (h.State)
            {
                case RemotePlayHostState.NotInstalled:
                    notes.Add("O Sunshine não foi encontrado neste PC. A barra não baixa nem instala programas; os perfis abaixo continuam disponíveis.");
                        break;
                case RemotePlayHostState.Stopped:
                    // Com o botao Iniciar logo abaixo, "Parado" ja diz tudo.
                    if (!h.CanStart) notes.Add(h.Portable ? "O Sunshine está fechado. Abra-o como você costuma fazer." :
                        h.Service == RemotePlayService.Stopping ? "O serviço do Sunshine está parando." : "Abra o Sunshine pelo menu Iniciar do Windows.");
                            break;
                case RemotePlayHostState.Starting: notes.Add("O serviço está subindo e ainda não responde."); break;
                case RemotePlayHostState.Unavailable:
                    notes.Add(h.Reason == RemotePlayReason.NotListening ? "O Sunshine está aberto, mas nada atende na porta " + h.Port +
                        ". Confira a administração ou o registro dele." :
                        "O Sunshine não respondeu em tentativas seguidas." + RemoteLastReady(h)); break;
                case RemotePlayHostState.Unknown:
                    if (h.ObservedAt != DateTime.MinValue) notes.Add("O Sunshine não respondeu desta vez. A barra tenta de novo em instantes." +
                        RemoteLastReady(h)); break;
                case RemotePlayHostState.Error: notes.Add(RemoteErrorNote(h)); break;
                case RemotePlayHostState.Ready:
                    notes.Add(RemoteSessionNote(h));
                    notes.Add("Codecs anunciados: " + (h.Codecs.HasValue ? RemotePlayText.Codecs(h.Codecs.Value) : "não disponível") + ".");
                    break;
            }
            if (h.Installed && !h.VersionChecked && h.ObservedAt != DateTime.MinValue && h.State != RemotePlayHostState.Error)
                notes.Add(h.Version.Length > 0 ? "Versão " + h.Version + ": ainda não conferida com esta barra (conferida: " +
                    SunshineProvider.CheckedVersion + ")." :
                    "Versão do Sunshine não disponível.");
            return notes;
        }
        static string RemoteLastReady(RemotePlayHostSnapshot h)
        { return h.LastReadyAt == DateTime.MinValue ? "" : " Última resposta às " + h.LastReadyAt.ToLocalTime().ToString("HH:mm",
            CultureInfo.InvariantCulture) + "."; }
        // Transmissao pelas portas abertas do Sunshine; aplicativo pelo protocolo. Sem as portas, so o aplicativo e afirmado.
        static string RemoteSessionNote(RemotePlayHostSnapshot h)
        {
            if (h.Streaming == true) return "Há uma transmissão aberta agora. O Sunshine não informa aqui para qual aparelho.";
            if (h.Session == RemotePlaySession.AppOpen)
                return h.Streaming == false ? "Nenhuma transmissão agora, mas um aplicativo continua aberto no Sunshine." :
                    "Há um aplicativo aberto pelo Sunshine. Isso não confirma que alguém esteja assistindo.";
            if (h.Streaming == false) return "Nenhuma transmissão agora.";
            return h.Session == RemotePlaySession.NoApp ? "Nenhum aplicativo aberto pelo Sunshine." :
                "O Sunshine respondeu, mas o estado da sessão não foi confirmado.";
        }
        static string RemoteErrorNote(RemotePlayHostSnapshot h)
        {
            switch (h.Reason)
            {
                case RemotePlayReason.OtherServer: return "Outro programa compatível com o Moonlight respondeu no lugar do Sunshine.";
                case RemotePlayReason.Refused: return "O Sunshine recusou a leitura local. Nada foi presumido.";
                case RemotePlayReason.HttpError: return "O Sunshine respondeu com erro. Nada foi presumido.";
                case RemotePlayReason.Unrecognized: return "A resposta não segue o formato conferido" + (h.Version.Length > 0 ? " (versão instalada: " +
                    h.Version + ")" : "") + ". Nada foi presumido.";
                case RemotePlayReason.Stuck: return "A leitura do Sunshine não terminou no prazo.";
            }
            return "Não foi possível ler o estado do Sunshine neste PC.";
        }
        static string RemoteDisplayText(RemotePlayDisplayPolicy d)
        {
            switch (d.Configuration)
            {
                case "disabled": return "não muda";
                case "verify_only": return d.ChangesDisplay ? "muda só o modo" : "não muda";
                case "ensure_active": return "liga a tela";
                case "ensure_primary": return "vira a principal";
                case "ensure_only_display": return "desliga as outras telas";
            }
            return "não reconhecido";
        }

        // Tela transmitindo. Mesma grade de 24 e mesmo traco dos icones de captura.
        FrameworkElement RemotePlayIcon(double size)
        {
            var canvas = new Canvas { Width = 24, Height = 24, IsHitTestVisible = false };
            RecordingStroke(canvas, "M1.9,8 L1.9,5.8 Q1.9,3.9 3.8,3.9 L20.2,3.9 Q22.1,3.9 22.1,5.8 L22.1,18.2 Q22.1,20.1 20.2,20.1 L14.4,20.1 " +
                "M1.9,12 A8.1,8.1 0 0 1 10,20.1 M1.9,16 A4.1,4.1 0 0 1 6,20.1", Brush("TextPrimary"));
            RecordingFill(canvas, "M13.4,7.7 L18.6,10.8 13.4,13.9 Z", Brush("TextPrimary"));
            return new Viewbox { Width = size, Height = size, Child = canvas, IsHitTestVisible = false };
        }
        // Linha de leitura: nome a esquerda, valor a direita, sem foco.
        void RemoteFact(string name, string value)
        {
            var line = new Grid { Margin = new Thickness(2, 0, 2, 7) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition());
            var left = Text(name, 15, "TextPrimary"); var right = Text(value, 14, "Muted");
            right.Margin = new Thickness(16, 0, 0, 0); right.TextAlignment = TextAlignment.Right; right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 1); line.Children.Add(left); line.Children.Add(right);
            AutomationProperties.SetName(line, name + " · " + value);
            body.Children.Add(line);
        }
        void RemoteWarning(string text)
        {
            var line = new Grid { Margin = new Thickness(2, 0, 0, 8) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = Symbol("\uE7BA", 14); icon.Foreground = Brush("FeedbackWarning"); icon.Margin = new Thickness(0, 3, 9, 0);
                icon.VerticalAlignment = VerticalAlignment.Top;
            var note = Text(text, 14, "TextPrimary"); Grid.SetColumn(note, 1);
            line.Children.Add(icon); line.Children.Add(note); body.Children.Add(line);
        }
        void RemoteChoice(string id, string title, string[] labels, int current, string custom, Action<int> choose, int focus = 0)
        {
            string tag = "rp-" + id, value = current >= 0 ? labels[current] : custom; bool open = remoteOpen == id;
            var row = ConnectionButton(body, title, value + (open ? "   ▴" : "   ▾"), tag, delegate { ToggleRemoteChoice(id, Math.Max(focus, current)); });
            row.ToolTip = title + " · " + value; AutomationProperties.SetName(row, title + " · " + value);
            if (!open) return;
            remoteOpenRendered = true;
            var choices = new StackPanel(); Flyout(body, choices, row);
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                FlyoutChoice(PanelButton(choices, (i == current ? "✓  " : "    ") + labels[i], tag + "-opt-" + i, delegate {
                    MotionCloseFlyout(); remoteOpen = null;
                    if (index != current) choose(index);
                    RebuildRemotePlay(tag);
                }));
            }
        }
        void ToggleRemoteChoice(string id, int focus)
        {
            if (remoteOpen != null) MotionCloseFlyout();
            bool open = remoteOpen != id; remoteOpen = open ? id : null; remoteConfirm = null;
            ResizeWithFlyout(delegate { RebuildRemotePlay(open ? "rp-" + id + "-opt-" + focus : "rp-" + id); });
            ActionSound(open ? "lista" : "voltar");
        }
    }
}
