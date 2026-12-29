// Verificacao do painel Remote Play (ADR 0120): textos por estado, foco, listas, confirmacoes, som, gravacao e telas.
// O mesmo provider do produto, sobre o computador de mentira de RemotePlayVerification.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        bool RemoteHas(string text) { return ProductText(body).Contains(text); }
        void VerifyRemotePanel(Action<bool, string> check)
        {
            ExampleRemotePlay(); var opened = new List<string>(); remoteBrowse = delegate(string url) { opened.Add(url); return "teste"; };
            window.Width = 1920; window.Height = 1080; window.Left = window.Top = -30000; returnToHome = false;
            Show(); SetPanel(RemotePlayPanel); window.UpdateLayout();
            Func<string> title = delegate { return ((TextBlock)window.FindName("PanelTitle")).Text; };
            check(title() == "Remote Play" && ActionLabel("rp-host") == "Sunshine · Pronto" && RemoteHas("Nenhuma transmissão agora."),
                "painel pronto com o estado lido");
            check(RemoteHas("Codecs anunciados: H.264, HEVC (com 10 bits), AV1 (com 10 bits)."), "codecs mostrados como anunciados");
            foreach (string wrong in new[] { "Conectado", "Pareado", "Transmitindo", "0 ms", "100%" }) check(!RemoteHas(wrong), "nada afirma: " + wrong);
            check(actions.FindAll(a => ((string)a.Tag).StartsWith("rp-device:", StringComparison.Ordinal)).Count == 3 && RemoteHas("· sugestão"),
                "tres perfis marcados como sugestao");
            FocusNavigation(RemotePlayPanel); window.UpdateLayout(); SaveRender("remote-play");
            Navigate("DIREITA"); check(FocusedTag() == "rp-host", "entrada pelo trilho comeca no host");
            Navigate("ESQUERDA"); check(Keyboard.FocusedElement == rail[RemotePlayPanel], "esquerda volta ao trilho");
            check(rail[RemotePlayPanel].IsVisible && (string)rail[RemotePlayPanel].ToolTip == "Remote Play", "icone proprio no trilho");

            // Leitura nova sem mudanca nao reconstroi; com mudanca, o foco fica na mesma linha.
            FocusHome("rp-admin"); var same = Keyboard.FocusedElement; remotePlay.Refresh(); check(Keyboard.FocusedElement == same,
                "leitura igual nao reconstroi o painel");
            remoteTransport.Reply = RemoteFixtureTransport.Info("SUNSHINE_SERVER_BUSY", 3, 0x101); remotePlay.Refresh();
            check(RemoteHas("Nenhuma transmissão agora, mas um aplicativo continua aberto no Sunshine.") && FocusedTag() == "rp-admin",
                "aplicativo aberto nao vira sessao confirmada; foco preservado");
            remoteMachine.Stream(true); remotePlay.Refresh(); window.UpdateLayout();
            check(ActionLabel("rp-host") == "Sunshine · Em sessão" && RemoteHas("não informa aqui para qual aparelho") && FocusedTag() == "rp-admin",
                "sessao aberta aparece sem dizer quem e"); SaveRender("remote-play-sessao");
            remoteMachine.Udp[47998] = null; remotePlay.Refresh();
            check(ActionLabel("rp-host") == "Sunshine · Pronto" && RemoteHas("Isso não confirma que alguém esteja assistindo."),
                "sem as portas, so o aplicativo e afirmado");
            remoteMachine.Stream(false); remotePlay.Refresh();
            Activate(); check(opened.Count == 1 && opened[0] == "https://localhost:47990/" && !window.IsVisible,
                "administracao abre no navegador e a barra sai");
            Show(); remoteBrowse = delegate { throw new InvalidOperationException("negado"); }; FocusHome("rp-admin"); Activate();
            check(window.IsVisible && FeedbackText().Contains("https://localhost:47990/"), "navegador que nao abre mantem a barra e mostra o endereco");
            remoteBrowse = delegate(string url) { opened.Add(url); return "teste"; };

            VerifyRemoteDevicePage(check, title);
            VerifyRemoteStates(check, opened);

            // Pareamento, rede e tela: so orientacao e leitura.
            ExampleRemotePlay(); remoteBrowse = delegate(string url) { opened.Add(url); return "teste"; }; opened.Clear(); SetPanel(RemotePlayPanel);
                FocusHome("rp-page-pair"); Activate(); window.UpdateLayout();
            check(title() == "Parear aparelho" && RemoteHas("192.168.0.10") && RemoteHas("não confirma o pareamento") && FocusedTag() == "rp-pin",
                "pareamento assistido com o endereco deste PC");
            SaveRender("remote-play-parear"); Activate(); check(opened.Count == 1 && opened[0] == "https://localhost:47990/pin",
                "PIN na pagina oficial do Sunshine");
            Show(); Back(); check(title() == "Remote Play" && FocusedTag() == "rp-page-pair", "circulo volta para a linha de origem");
            FocusHome("rp-page-network"); Activate(); window.UpdateLayout();
            check(RemoteHas("Não disponível aqui") && RemoteHas("iperf3 -c 192.168.0.10 -R -t 60") && RemoteHas("1 Gbps") && !RemoteHas("UPnP"),
                "rede: enderecos, comandos e metricas ausentes");
            SaveRender("remote-play-rede"); remoteMachine.Configuration = "upnp = on"; Activate(); check(RemoteHas("UPnP está ligado"),
                "UPnP ligado no Sunshine gera aviso");
            check(!RemoteHas("marca como pública"), "rede privada nao gera aviso");
            remoteFacts.Addresses.Add(new HostAddress { Kind = "Wi-Fi", Address = "192.168.68.9", LinkMbps = 2400, PublicNetwork = true });
            RebuildRemotePlay(null); window.UpdateLayout();
            check(RemoteHas("192.168.68.9 está numa rede que o Windows marca como pública") && RemoteHas("iperf3 -c 192.168.0.10 -R"),
                "endereco em rede publica avisa e nao vira o sugerido");
            SaveRender("remote-play-rede-publica"); remoteFacts.Addresses.RemoveAt(1);
            check(!LogMentions("192.168.0.10"), "endereco local fora do historico"); Back();
            remoteMachine.Configuration = "dd_configuration_option = ensure_only_display"; remotePlay.Refresh(); FocusHome("rp-page-display"); Activate();
                window.UpdateLayout();
            check(RemoteHas("3440×1440 a 240 Hz") && RemoteHas("desliga as outras telas") && RemoteHas("padrão do Sunshine") && RemoteHas("segue o Moonlight"),
                "tela do PC e opcoes do Sunshine lidas"); SaveRender("remote-play-tela");
            remoteMachine.Configuration = "dd_configuration_option = verify_only\ndd_refresh_rate_option = disabled\ndd_hdr_option = disabled\n" +
                "dd_config_revert_on_disconnect = enabled"; remotePlay.Refresh();
            check(RemoteHas("muda só o modo") && RemoteHas("ao desconectar"), "configuracao do celular e da TV descrita como e");
            remoteMachine.Configuration = null; remotePlay.Refresh(); check(RemoteHas("não pôde ser lida"), "configuracao ilegivel nao vira padrao"); Back();

            // Telas: 1080p, 720p, 4K, ultrawide e celular 19,5:9, com o painel dentro da area segura.
            try
            {
                foreach (var size in new[] { new Size(1920, 1080), new Size(1280, 720), new Size(3840, 2160), new Size(3440, 1440), new Size(3120, 1440) })
                    foreach (string page in new[] { "main", "network", "device:" + remoteSettings.Devices[0].Id })
                    {
                        FitScene(size); remotePage = page; RebuildRemotePlay(null); window.UpdateLayout();
                        var bar = SceneBox(MotionPart("Sidebar")); var scene = MotionPart("Scene");
                        check(bar.Top >= sceneEdge - .5 && bar.Bottom <= scene.Height - sceneEdge + .5 && PanelFitsContent(), "painel na area segura: " +
                            size.Width + "x" + size.Height + " " + page.Split(':')[0]);
                        foreach (var control in actions) check(control.ActualWidth <= 424.5 && control.ActualHeight >= 28,
                            "controle com largura e altura utilizaveis: " + control.Tag);
                    }
            }
            finally { FitScene(new Size(window.Width, window.Height)); window.UpdateLayout(); }
        }
        bool LogMentions(string text)
        {
            foreach (var entry in actionHistory) if (entry.Text != null && entry.Text.Contains(text)) return true;
            return false;
        }

        void VerifyRemoteDevicePage(Action<bool, string> check, Func<string> title)
        {
            ExampleRemotePlay(); SetPanel(RemotePlayPanel); var device = remoteSettings.Devices[0]; string tag = "rp-device:" + device.Id;
            int at = soundLog.Count; FocusHome(tag); Activate(); window.UpdateLayout();
            check(title() == "Notebook na TV" && FocusedTag() == "rp-suggestion" && SoundsSince(at) == "mover", "perfil abre com navegacao curta");
            check(RemoteHas("pareamento e conexão não confirmados") && RemoteHas("as faixas devem ocupar cerca de 26%") &&
                RemoteHas("escolha os mesmos valores no Moonlight"),
                "perfil separa preferencia de negociado");
            SaveRender("remote-play-perfil");
            Activate(); check(remoteOpen == "suggestion" && FocusedTag() == "rp-suggestion-opt-0" && flyout != null, "lista abre na opcao atual");
                window.UpdateLayout(); SaveRender("remote-play-lista");
            Navigate("CIMA"); check(FocusedTag() == "rp-suggestion", "foco circula entre o seletor e as opcoes"); Navigate("ESQUERDA");
                check(FocusedTag() == "rp-suggestion", "lateral nao sai da lista aberta");
            Back(); check(remoteOpen == null && FocusedTag() == "rp-suggestion", "circulo fecha a lista e mantem a pagina");
            int writes = remoteFixtureStore.Writes; Activate(); Navigate("BAIXO"); Activate();
            check(device.Profile.BitrateMbps == 30 && device.Edited && remoteFixtureStore.Writes == writes + 1 &&
                ActionLabel("rp-suggestion").EndsWith("4K30 · 30 Mbps", StringComparison.Ordinal), "sugestao aplicada e gravada uma vez");
            FocusHome("rp-codec"); Activate(); Navigate("BAIXO"); Activate(); check(device.Profile.CodecChoice == RemotePlayCodec.Av1 &&
                RemoteHas("Placas mais antigas") && ActionLabel("rp-suggestion").EndsWith("Personalizado"), "codec muda e avisa");
            writes = remoteFixtureStore.Writes; Activate(); Activate(); check(remoteFixtureStore.Writes == writes && remoteOpen == null,
                "escolher o mesmo valor nao grava");
            FocusHome("rp-bitrate"); Navigate("DIREITA"); Navigate("DIREITA"); check(device.Profile.BitrateMbps == 40 &&
                remoteFixtureStore.Writes == writes && FocusedTag() == "rp-bitrate", "bitrate anda de 5 em 5 e espera para gravar");
            FlushRemoteSlider(); check(remoteFixtureStore.Writes == writes + 1 && remoteFixtureStore.Saved.Devices[0].Profile.BitrateMbps == 40 &&
                FocusedTag() == "rp-bitrate", "bitrate gravado uma vez, com o foco no lugar");
            FocusHome("rp-hdr"); Activate(); check(device.Profile.Hdr && FocusedTag() == "rp-hdr" && ((SettingToggle)Keyboard.FocusedElement).State == true,
                "HDR e uma preferencia do perfil");
            FocusHome("rp-follow"); Activate(); check(RemoteHas("A mudança de tela está desligada no Sunshine"), "tela que nao acompanha avisa");
            remoteFixtureStore.Fail = true; FocusHome("rp-hdr"); Activate(); check(!device.Profile.Hdr && FeedbackText().Contains("não foi salva"),
                "falha ao gravar avisa e mantem a escolha"); remoteFixtureStore.Fail = false;
            FocusHome("rp-follow"); Activate(); check(FeedbackText() == "As mudanças foram salvas.", "gravacao seguinte desfaz o aviso de nao salvo");
            FocusHome("rp-result"); Activate(); check(FocusedTag() == "rp-result-opt-0", "avaliacao comeca em nao testado");
            Navigate("BAIXO"); Activate(); window.UpdateLayout();
            check(device.ResultChoice == RemotePlayResult.Approved && ActionLabel("rp-result").Contains("Aprovado · ") &&
                remoteFixtureStore.Saved.Devices[0].Result == 1, "aprovacao da pessoa gravada com a data"); SaveRender("remote-play-teste");
            FocusHome("rp-hdr"); Activate();
            check(ActionLabel("rp-result").EndsWith("Não testado", StringComparison.Ordinal), "mudar o perfil volta para nao testado");
            FocusHome("rp-result"); Activate(); Navigate("BAIXO"); Navigate("BAIXO"); Activate(); Back();
            check(RemoteHas("· falhou") && !RemoteHas("· aprovado"), "falha aparece na lista de perfis");
            FocusHome(tag); Activate();
            FocusHome("rp-name"); Activate(); Navigate("BAIXO"); Activate(); check(device.Name == "Notebook na TV · sala" && title() == device.Name,
                "nome escolhido pelo controle");
            FocusHome("rp-remove"); Activate(); check(remoteConfirm == "remove" && FocusedTag() == "rp-remove-cancel" &&
                RemoteHas("O pareamento no Sunshine continua"), "remover confirma, com foco em Cancelar");
            Activate(); check(remoteConfirm == null && FocusedTag() == "rp-remove" && remoteSettings.Devices.Count == 3, "cancelar nao remove");
            Activate(); Back(); check(remoteConfirm == null && FocusedTag() == "rp-remove", "circulo cancela a confirmacao");
            Activate(); FocusHome("rp-remove-confirm"); Activate(); check(remoteSettings.Devices.Count == 2 && title() == "Remote Play" &&
                remoteFixtureStore.Saved.Devices.Count == 2, "remover apaga so o cadastro local");
            FocusHome("rp-page-add"); Activate(); check(title() == "Novo perfil" && actions.Count == RemotePlayCatalog.Kinds.Length,
                "tipos de aparelho para escolher");
            FocusHome("rp-add-phone"); Activate(); check(remoteSettings.Devices.Count == 3 && title() == "Celular 2", "novo perfil abre para editar");
                Back();
            while (remoteSettings.Devices.Count < RemotePlayCatalog.MaxDevices) remoteSettings.Devices.Add(RemotePlayCatalog.Create("mobile",
                remoteSettings.Devices));
            RebuildRemotePlay(null); check(!actions.Find(a => (string)a.Tag == "rp-page-add").IsEnabled, "limite de perfis desabilita com o motivo");
            remotePage = "device:sumiu"; RebuildRemotePlay(null); check(title() == "Remote Play", "perfil inexistente volta ao painel");
            FocusHome(tag = "rp-device:" + remoteSettings.Devices[0].Id); Activate(); FocusHome("rp-fps"); Activate(); ControllerRail();
            check(remoteOpen == null && remotePage == "main" && NavigationHasFocus(), "atalho do trilho fecha lista e pagina");
        }

        void VerifyRemoteStates(Action<bool, string> check, List<string> opened)
        {
            // Desligar: nada mais e lido, o host continua como esta e religar volta ao estado real.
            ExampleRemotePlay(); SetPanel(RemotePlayPanel); FocusHome("rp-enabled"); Activate(); int asked = remoteTransport.Asked.Count; window.UpdateLayout();
            check(!remotePlay.Enabled && !remoteFixtureStore.Saved.Enabled && FocusedTag() == "rp-enabled" && actions.Count == 1 &&
                RemoteHas("não lê nada do Sunshine"), "desligada: so o interruptor e a explicacao"); SaveRender("remote-play-desligado");
            RemoteTick(); check(remoteTransport.Asked.Count == asked && remoteMachine.Launched.Count == 0, "desligada nao le nem encerra o Sunshine");
            Activate(); check(remotePlay.Enabled && FocusedTag() == "rp-host" && ActionLabel("rp-host") == "Sunshine · Pronto", "religar le o estado de novo");

            // Entre ligar e a primeira resposta: "Lendo", sem botoes que dependam do host. Reabrir a barra le na hora.
            var queue = new List<Action>(); ConfigureRemotePlay(new SunshineProvider(remoteMachine, remoteTransport), remoteFixtureStore, queue.Add,
                work => work());
            SetPanel(RemotePlayPanel);
            check(ActionLabel("rp-host") == "Sunshine · Lendo…" && !actions.Exists(a => (string)a.Tag == "rp-admin" || (string)a.Tag == "rp-page-pair"),
                "primeira leitura nao antecipa estado nem acoes");
            Hide(); queue.Clear(); Show(); check(queue.Count == 1, "reabrir a barra neste painel le o estado na hora");
            queue[0](); check(ActionLabel("rp-host") == "Sunshine · Pronto", "leitura da reabertura aparece"); ExampleRemotePlay(); SetPanel(RemotePlayPanel);
            remoteTransport.Reply = new RemotePlayReply { Kind = RemotePlayReplyKind.TimedOut }; remotePlay.Refresh(); remotePlay.Refresh();
            check(ActionLabel("rp-host") == "Sunshine · Sem resposta" && RemoteHas("Última resposta às"), "sem resposta informa a ultima confirmacao");
            ExampleRemotePlay(); SetPanel(RemotePlayPanel);

            // Sem Sunshine: perfis continuam disponiveis e nenhum botao promete o que nao ha.
            remoteMachine.Install = null; remoteMachine.State = RemotePlayService.Missing; remoteMachine.Process = false; remotePlay.Refresh();
                window.UpdateLayout();
            check(ActionLabel("rp-host") == "Sunshine · Não encontrado" && RemoteHas("não baixa nem instala") &&
                !actions.Exists(a => (string)a.Tag == "rp-admin" || (string)a.Tag == "rp-start" || (string)a.Tag == "rp-page-pair"),
                "sem Sunshine nao ha acao de host"); SaveRender("remote-play-sem-sunshine");
            check(actions.Exists(a => ((string)a.Tag).StartsWith("rp-device:", StringComparison.Ordinal)), "sem Sunshine os perfis seguem editaveis");
            opened.Clear(); remoteBrowse = delegate(string url) { opened.Add(url); return "teste"; }; FocusHome("rp-guide"); Activate();
                check(opened.Count == 1 && opened[0] == RemoteGuideUrl, "guia oficial no navegador"); Show();
            FocusHome("rp-folder"); Activate(); check(remoteSettings.HostFolder == null && FeedbackText().StartsWith("Nenhum Sunshine aberto"),
                "sem programa aberto nada e guardado");
            remoteMachine.Running = @"D:\Sunshine"; FocusHome("rp-folder"); Activate(); check(remoteSettings.HostFolder == @"D:\Sunshine" &&
                remoteMachine.AskedFolder == @"D:\Sunshine", "pasta portatil guardada para leitura");
            FocusHome("rp-folder-forget"); Activate(); check(remoteSettings.HostFolder == null && remoteFixtureStore.Saved.HostFolder == null,
                "pasta portatil esquecida");

            // Iniciar: confirmacao com foco em Cancelar, um pedido so e sucesso apenas com leitura nova.
            ExampleRemotePlay(); remoteMachine.State = RemotePlayService.Stopped; remoteMachine.Process = false; SetPanel(RemotePlayPanel);
                remotePlay.Refresh();
            check(ActionLabel("rp-host") == "Sunshine · Parado" && !actions.Exists(a => (string)a.Tag == "rp-admin"), "parado sem administracao");
            FocusHome("rp-start"); Activate(); window.UpdateLayout(); check(FocusedTag() == "rp-start-cancel" && remoteMachine.Launched.Count == 0,
                "iniciar pede confirmacao com foco em Cancelar"); SaveRender("remote-play-iniciar");
            Activate(); check(remoteMachine.Launched.Count == 0 && FocusedTag() == "rp-start", "cancelar nao inicia");
            DateTime now = DateTime.UtcNow; var clock = feedbackNow; feedbackNow = delegate { return now; };
            try
            {
                Activate(); FocusHome("rp-start-confirm"); Activate();
                check(remoteMachine.Launched.Count == 1 && FeedbackText() == "Iniciando o Sunshine…" && remoteStartNotice != null,
                    "pedido enviado continua pendente");
                check(!actions.Find(a => (string)a.Tag == "rp-start").IsEnabled, "botao espera a confirmacao");
                remoteMachine.State = RemotePlayService.Running; remoteMachine.Process = true; remotePlay.Refresh();
                check(FeedbackText() == "Sunshine pronto." && remoteStartNotice == null && ActionLabel("rp-host") == "Sunshine · Pronto",
                    "so a leitura confirma o inicio");
                remoteMachine.State = RemotePlayService.Stopped; remoteMachine.Process = false; remotePlay.Refresh(); FocusHome("rp-start"); Activate();
                    FocusHome("rp-start-confirm"); Activate();
                now = now.AddSeconds(RemoteStartSeconds + 1); RenderFeedback(); remotePlay.Refresh();
                check(FeedbackText().StartsWith("A operação continua sem confirmação") && remoteStartNotice == null,
                    "inicio sem resposta termina sem anunciar sucesso");
                remoteMachine.Install.FromService = true; RebuildRemotePlay(null); FocusHome("rp-start"); Activate();
                    remoteMachine.State = RemotePlayService.Running; FocusHome("rp-start-confirm"); Activate();
                check(remoteMachine.Launched.Count == 2 && FeedbackText().StartsWith("Não foi possível iniciar"), "host que ja subiu nao e iniciado de novo");
            }
            finally { feedbackNow = clock; ClearFeedback(); }

            // Resposta que demora: quem ja foi para outra pagina do painel nao perde o foco, e o botao volta sozinho depois.
            ExampleRemotePlay(); remoteMachine.State = RemotePlayService.Stopped; remoteMachine.Process = false; var late = new List<Action>();
            ConfigureRemotePlay(new SunshineProvider(remoteMachine, remoteTransport), remoteFixtureStore, late.Add, work => work());
            SetPanel(RemotePlayPanel); remotePlay.Refresh(); late[0](); late.Clear();
            FocusHome("rp-start"); Activate(); FocusHome("rp-start-confirm"); Activate(); check(late.Count == 1 && remotePlay.Acting,
                "pedido de inicio corre fora da interface");
            FocusHome("rp-page-add"); Activate(); FocusHome("rp-add-phone"); remoteMachine.State = RemotePlayService.Running; late[0]();
            check(remotePage == "add" && FocusedTag() == "rp-add-phone", "resposta atrasada nao puxa o foco");
            check(!remotePlay.Acting && remoteStartNotice == null && FeedbackText().StartsWith("Não foi possível iniciar", StringComparison.Ordinal),
                "recusa atrasada termina o aviso");
            ClearFeedback();

            foreach (var item in new[] {
                new KeyValuePair<RemotePlayReply, string>(RemoteFixtureTransport.Info("OUTRO", 0, 1), "respondeu no lugar do Sunshine"),
                new KeyValuePair<RemotePlayReply, string>(RemoteFixtureTransport.Ok("<x/>"), "formato conferido"),
                new KeyValuePair<RemotePlayReply, string>(new RemotePlayReply { Kind = RemotePlayReplyKind.Http, Status = 403 }, "recusou a leitura"),
                new KeyValuePair<RemotePlayReply, string>(new RemotePlayReply { Kind = RemotePlayReplyKind.TimedOut }, "não respondeu desta vez") })
            { ExampleRemotePlay(); SetPanel(RemotePlayPanel); remoteTransport.Reply = item.Key; remotePlay.Refresh(); check(RemoteHas(item.Value) &&
                ActionLabel("rp-host") != "Sunshine · Pronto", "estado explicado: " + item.Value); }
            ExampleRemotePlay(); remoteMachine.Install.Version = "2030.1.1"; remotePlay.Refresh(); SetPanel(RemotePlayPanel);
            check(RemoteHas("2030.1.1") && RemoteHas("não conferida") && !RemoteHas("Nenhuma transmissão"), "versao diferente da conferida e identificada");
            remoteMachine.Ports = new List<int> { 47989 }; remotePlay.Refresh(); check(!actions.Find(a => (string)a.Tag == "rp-admin").IsEnabled,
                "administracao sem porta fica desabilitada com o motivo");
        }

        // Diagnostico somente leitura do PC real: sem iniciar, abrir ou gravar nada. Sem enderecos, pasta ou nome no relatorio.
        public void VerifyRemotePlayLive()
        {
            var host = new SunshineProvider().Read(null, System.Threading.CancellationToken.None);
            var facts = System.Threading.Tasks.Task.Run(() => HostFacts.Read()).Result; // worker, como no painel
            var text = new StringBuilder();
            text.Append("Remote Play (ADR 0120), leitura real: " + host.Describe() + ".\r\n");
            text.Append("Linha do painel: Sunshine · " + RemoteStateText(host) + ".\r\n");
            foreach (var note in RemoteHostNotes(host)) text.Append("Nota: " + note + "\r\n");
            text.Append("Enderecos de rede local: " + (facts.Addresses == null ? "nao disponivel" : facts.Addresses.Count.ToString()) + ".\r\n");
            if (facts.Addresses != null) foreach (var a in facts.Addresses) text.Append("  " + a.Kind + ", " + a.LinkText() +
                (a.PublicNetwork.HasValue ? a.PublicNetwork.Value ? ", rede publica" : ", rede privada" : ", rede nao informada") + "\r\n");
            if (facts.CategoryProblem != null) text.Append("Categoria das redes nao lida: " + facts.CategoryProblem + ".\r\n");
            if (facts.Displays != null) foreach (var d in facts.Displays) text.Append("Tela: " + d.Text() + (d.Primary ? " (principal)" : "") + "\r\n");
            // Prova da sessao e controles do aparelho (ADR 0123): so contagem, sem abrir nenhum controle.
            var proof = new RemoteSession(new WindowsRemoteSession()); var proofState = proof.Read(); var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) proof.Read();
            text.Append("Controle do aparelho: sessao=" + proofState + "; motivo=" + proof.Problem + "; DualShock 4 do ViGEmBus=" +
                XGBP.Input.Hid.FindRemotePads().Count + "; conferencia em " + (watch.Elapsed.TotalMilliseconds / 20).ToString("F2") + " ms.\r\n");
            text.Append("Leitura em " + host.ElapsedMs + " ms. Registro, servico, processo, portas em escuta e, com o Sunshine aberto, um GET /serverinfo " +
                "no loopback; nada escrito.\r\n");
            File.WriteAllText(Path.Combine(Output, "remote-play-real.txt"), text.ToString(), Encoding.UTF8);
        }
    }
}
