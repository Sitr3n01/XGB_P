// Subpaginas do Remote Play (ADR 0120): perfil do aparelho, novo perfil, pareamento assistido, rede e tela do PC.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        void BuildRemoteDevice(RemotePlayDevice device)
        {
            var p = device.Profile; var kind = RemotePlayCatalog.Kind(device.Kind);
            ConnectionNote(kind.Output + ". Cadastro local: pareamento e conexão não confirmados.");
            Caption("PERFIL DE TRANSMISSÃO");
            var suggestions = kind.Suggestions;
            RemoteChoice("suggestion", "Sugestão", Array.ConvertAll(suggestions, s => s.Label),
                Array.FindIndex(suggestions, s => RemoteMatches(s.Profile, p)), "Personalizado", delegate(int i) {
                    var next = suggestions[i].Profile.Copy(); next.Hdr = p.Hdr; next.FollowClient = p.FollowClient; ChangeRemoteProfile(device, next);
                });
            RemoteChoice("resolution", "Resolução", Array.ConvertAll(RemotePlayCatalog.Resolutions, r => r[0] + "×" + r[1] + " · " +
                RemotePlayText.Aspect(r[0], r[1])),
                Array.FindIndex(RemotePlayCatalog.Resolutions, r => r[0] == p.Width && r[1] == p.Height), "—", delegate(int i) {
                    var next = p.Copy(); next.Width = RemotePlayCatalog.Resolutions[i][0]; next.Height = RemotePlayCatalog.Resolutions[i][1];
                        ChangeRemoteProfile(device, next);
                });
            RemoteChoice("fps", "Quadros por segundo", Array.ConvertAll(RemotePlayCatalog.FrameRates, f => f + " FPS"),
                Array.IndexOf(RemotePlayCatalog.FrameRates, p.Fps), "—",
                delegate(int i) { var next = p.Copy(); next.Fps = RemotePlayCatalog.FrameRates[i]; ChangeRemoteProfile(device, next); });
            var codecs = new[] { RemotePlayCodec.Auto, RemotePlayCodec.Hevc, RemotePlayCodec.Av1, RemotePlayCodec.H264 };
            RemoteChoice("codec", "Codec preferido", Array.ConvertAll(codecs, c => RemotePlayText.Codec(c)), Array.IndexOf(codecs, p.CodecChoice), "—",
                delegate(int i) { var next = p.Copy(); next.Codec = (int)codecs[i]; ChangeRemoteProfile(device, next); });
            RemoteBitrateRow(device);
            ToggleSetting(body, "HDR", p.Hdr, "rp-hdr", delegate { var next = p.Copy(); next.Hdr = !p.Hdr; ChangeRemoteProfile(device, next);
                RebuildRemotePlay("rp-hdr"); });
            ToggleSetting(body, "Tela do PC acompanha", p.FollowClient, "rp-follow",
                delegate { var next = p.Copy(); next.FollowClient = !p.FollowClient; ChangeRemoteProfile(device, next); RebuildRemotePlay("rp-follow"); });
            foreach (var warning in RemotePlayCatalog.Warnings(device, remotePlay.Current, remoteFacts == null ? null :
                remoteFacts.Primary)) RemoteWarning(warning);
            ConnectionNote("Preferências: escolha os mesmos valores no Moonlight deste aparelho. O que vale na sessão é o que ele negociar com o Sunshine.");

            Caption("SEU TESTE");
            var results = new[] { "Não testado", "Aprovado", "Falhou" }; string tested = RemoteDay(device.ResultOn);
            RemoteChoice("result", "Resultado", results, tested == null ? device.Result : -1, results[device.Result] + (tested == null ? "" : " · " + tested),
                delegate(int i) { device.Judge((RemotePlayResult)i, DateTime.Now); SaveRemotePlay(); }, device.Result);
            ConnectionNote("Jogue de 20 a 30 minutos com as estatísticas do Moonlight abertas. " +
                "Comece em SDR e som estéreo. Mudar o perfil volta para “Não testado”.");

            Caption("CADASTRO");
            var names = RemotePlayCatalog.NameChoices(device);
            RemoteChoice("name", "Nome", names.ToArray(), names.IndexOf(device.Name), device.Name, delegate(int i) {
                device.Name = RemotePlayCatalog.UniqueName(names[i], remoteSettings.Devices, device); device.Edited = true; SaveRemotePlay();
            });
            if (remoteConfirm == "remove")
            {
                ConnectionQuestion(body, "Remover " + device.Name + " da barra? O pareamento no Sunshine continua; para desfazê-lo, use Clientes na " +
                    "administração.");
                ConnectionButton(body, "Cancelar", "", "rp-remove-cancel", delegate { remoteConfirm = null; RebuildRemotePlay("rp-remove"); });
                ConnectionButton(body, "Remover perfil", "", "rp-remove-confirm", delegate { RemoveRemoteDevice(device); });
            }
            else ConnectionButton(body, "Remover perfil", "", "rp-remove", delegate { remoteOpen = null; remoteConfirm = "remove";
                RebuildRemotePlay("rp-remove-cancel"); ActionSound("lista"); });
        }
        static string RemoteDay(string date)
        {
            DateTime day; var culture = System.Globalization.CultureInfo.InvariantCulture;
            return DateTime.TryParseExact(date ?? "", "yyyy-MM-dd", culture, System.Globalization.DateTimeStyles.None, out day) ? day.ToString("dd/MM/yyyy",
                culture) : null;
        }
        static bool RemoteMatches(RemotePlayProfile suggestion, RemotePlayProfile p)
        {
            return suggestion.Width == p.Width && suggestion.Height == p.Height && suggestion.Fps == p.Fps && suggestion.Codec == p.Codec &&
                suggestion.BitrateMbps == p.BitrateMbps;
        }
        // Mesmas medidas das linhas de ajuste da AMD.
        void RemoteBitrateRow(RemotePlayDevice device)
        {
            var block = new StackPanel { Margin = new Thickness(0, 0, 0, 5) }; body.Children.Add(block);
            var label = new Grid { Margin = new Thickness(12, 0, 12, 0) }; block.Children.Add(label);
            label.ColumnDefinitions.Add(new ColumnDefinition()); label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var number = Text(device.Profile.BitrateMbps + " Mbps", 14, "Muted"); number.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(number,
                1);
            label.Children.Add(Text("Bitrate", 16, "TextPrimary")); label.Children.Add(number);
            var slider = new Slider { Minimum = RemotePlayCatalog.MinBitrate, Maximum = RemotePlayCatalog.MaxBitrate,
                TickFrequency = RemotePlayCatalog.BitrateStep,
                IsSnapToTickEnabled = true, SmallChange = RemotePlayCatalog.BitrateStep, LargeChange = RemotePlayCatalog.BitrateStep * 4,
                    Value = device.Profile.BitrateMbps,
                Height = 28, Margin = new Thickness(6, 0, 6, 0), Style = (Style)window.FindResource("VolumeSlider"), Tag = "rp-bitrate",
                    ToolTip = "Bitrate em Mbps" };
            AutomationProperties.SetName(slider, "Bitrate em Mbps");
            slider.GotKeyboardFocus += delegate { block.BringIntoView(); };
            slider.ValueChanged += delegate {
                device.Profile.BitrateMbps = (int)Math.Round(slider.Value); device.Changed();
                number.Text = device.Profile.BitrateMbps + " Mbps";
                remoteSlider = true; remoteSaveTimer.Stop(); remoteSaveTimer.Start();
            };
            block.Children.Add(slider); actions.Add(slider);
        }
        void BuildRemoteAdd()
        {
            ConnectionNote("Escolha o tipo de aparelho. O perfil começa com valores sugeridos e pode ser editado.");
            foreach (var entry in RemotePlayCatalog.Kinds)
            {
                var kind = entry;
                ConnectionButton(body, kind.Name, kind.Suggestions[0].Profile.Summary() + "  ›", "rp-add-" + kind.Key, delegate { AddRemoteDevice(kind.Key);
                    }).ToolTip = kind.Name + " · " + kind.Output;
            }
        }
        void BuildRemotePairing()
        {
            var host = remotePlay.Current; var best = remoteFacts == null ? null : remoteFacts.Best; string address = best == null ? null : best.Address;
            Caption("NO OUTRO APARELHO");
            ConnectionNote("1.  Abra o Moonlight e escolha este PC. Se ele não aparecer, adicione pelo endereço" + (address != null ? " " + address :
                " mostrado em Rede e endereços") +
                (host.Port > 0 && host.Port != SunshineConfiguration.DefaultPort ? ":" + host.Port : "") + ".");
            ConnectionNote("2.  O Moonlight mostra um PIN. Deixe essa tela aberta.");
            Caption("NESTE PC");
            ConnectionNote("3.  Abra a página do PIN, entre com o usuário e a senha do Sunshine e digite o número.");
            var pin = ConnectionButton(body, "Abrir a página do PIN", host.AdminListening ? "↗" : "Sem resposta", "rp-pin", delegate {
                OpenRemoteAdministration(RemotePlayPage.Pairing); });
            pin.IsEnabled = host.AdminListening; pin.Opacity = host.AdminListening ? 1 : .45;
            var clients = ConnectionButton(body, "Clientes pareados no Sunshine", host.AdminListening ? "↗" : "Sem resposta", "rp-clients", delegate {
                OpenRemoteAdministration(RemotePlayPage.Clients); });
            clients.IsEnabled = host.AdminListening; clients.Opacity = host.AdminListening ? 1 : .45;
            Caption("PARA JOGAR");
            ConnectionNote("No Moonlight, abra “Desktop”: ele mostra a tela como está, com a barra e o modo Xbox. " +
                "Já “Steam Big Picture”, ao encerrar, pede à Steam que feche o Big Picture.");
            Caption("SEGURANÇA");
            ConnectionNote("O navegador avisa que o certificado não é reconhecido: o Sunshine cria o próprio. Prossiga só neste endereço do seu PC (" +
                host.AdminHost + ").");
            ConnectionNote("O PIN e a senha não passam pela barra, e ela não confirma o pareamento. A lista de clientes do Sunshine é a referência.");
        }
        void BuildRemoteNetwork()
        {
            var host = remotePlay.Current;
            Caption("SUNSHINE");
            string moonlight = host.State == RemotePlayHostState.Ready ? "respondendo" : host.State == RemotePlayHostState.Stopped ? "Sunshine parado" :
                host.Reason == RemotePlayReason.NotListening ? "ninguém atende" : "não confirmado";
            RemoteFact("Porta do Moonlight", host.Port > 0 ? host.Port + " · " + moonlight : "Não disponível");
            RemoteFact("Administração", host.AdminPort > 0 ? host.AdminPort + " · " + (host.AdminListening ? "em escuta" : "ninguém atende") :
                "Não disponível");
            if (host.UpnpEnabled) RemoteWarning("O UPnP está ligado no Sunshine: ele pode pedir ao roteador que abra portas para a internet. Para uso só " +
                "em casa, desligue-o na administração.");
            ConnectionButton(body, "Ler de novo", RemoteStateText(host), "rp-network-read", delegate { ReadRemoteFacts(); ReadRemoteNow(); });

            Caption("ENDEREÇOS DESTE PC");
            var addresses = remoteFacts == null ? null : remoteFacts.Addresses;
            if (remoteFacts == null) ConnectionNote("Lendo…");
            else if (addresses == null) ConnectionNote("Não disponível.");
            else if (addresses.Count == 0) ConnectionNote("Nenhum endereço de rede local encontrado.");
            else foreach (var a in addresses) RemoteFact(a.Address, a.Kind + " · " + a.LinkText());
            if (addresses != null && addresses.Exists(a => a.PublicNetwork == true))
                RemoteWarning((addresses.Count > 1 ? addresses.Find(a => a.PublicNetwork == true).Address + " está" : "Este endereço está") +
                    " numa rede que o Windows marca como pública. Uma liberação de firewall só para redes privadas não vale nela.");
            ConnectionNote("Se o Moonlight não achar o PC, digite o primeiro endereço. A busca automática não passa de uma sub-rede para outra, " +
                "como a de um mesh em modo roteador, mas a conexão pelo endereço costuma passar. " +
                "A velocidade é a do enlace deste PC, não a do caminho até a sala.");

            Caption("TESTE DE REDE");
            ConnectionNote("A barra não gera tráfego de teste. Com o iPerf3 instalado por você nos dois lados, rode neste PC:");
            RemoteCommand("iperf3 -s");
            ConnectionNote("E no outro aparelho, no sentido do PC para ele:");
            string target = remoteFacts != null && remoteFacts.Best != null ? remoteFacts.Best.Address : "ENDERECO_DO_PC";
            RemoteCommand("iperf3 -c " + target + " -R -t 60");
            RemoteCommand("iperf3 -c " + target + " -u -R -b 60M -t 120");
            Caption("DURANTE O JOGO");
            RemoteFact("Latência, perda e quadros", "Não disponível aqui");
            ConnectionNote("O Sunshine não publica esses números. Veja-os no Moonlight: Ctrl+Alt+Shift+S no computador ou “Mostrar status de performance” " +
                "no Android. Ping e iPerf3 sozinhos não aprovam 4K60.");
        }
        void RemoteCommand(string text)
        {
            var line = Text(text, 13, "TextPrimary"); line.FontFamily = new FontFamily("Cascadia Mono, Consolas");
            body.Children.Add(new Border { Background = Brush("SurfaceCard"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 8), Child = line });
        }
        void BuildRemoteDisplay()
        {
            var host = remotePlay.Current; var d = host.Display;
            Caption("AGORA");
            var displays = remoteFacts == null ? null : remoteFacts.Displays;
            if (remoteFacts == null) ConnectionNote("Lendo…");
            else if (displays == null || displays.Count == 0) ConnectionNote("Não disponível.");
            else for (int i = 0; i < displays.Count; i++) RemoteFact(displays[i].Primary ? "Tela principal" : "Tela " + (i + 1), displays[i].Text());
            Caption("QUANDO UM APARELHO CONECTA");
            if (!host.Installed || !d.Known)
                ConnectionNote(host.State == RemotePlayHostState.NotInstalled ? "O Sunshine não foi encontrado neste PC." :
                    "Não disponível: a configuração do Sunshine não pôde ser lida.");
            else
            {
                RemoteFact("Tela transmitida", d.ChoosesScreen ? "escolhida no Sunshine" : "padrão do Sunshine");
                RemoteFact("O Sunshine", RemoteDisplayText(d));
                if (d.ChangesDisplay)
                {
                    RemoteFact("Resolução", RemoteDisplayOption(d.Resolution)); RemoteFact("Taxa de atualização", RemoteDisplayOption(d.RefreshRate));
                    RemoteFact("HDR", RemoteDisplayOption(d.Hdr)); RemoteFact("Volta ao normal", d.RevertOnDisconnect ? "ao desconectar" :
                        "ao fechar o aplicativo");
                }
                else ConnectionNote("A tela fica como está. Um aparelho com outra proporção recebe a imagem com faixas.");
            }
            ConnectionNote("Só o Sunshine muda e restaura a tela; a barra apenas lê. Para a resolução acompanhar o aparelho, ligue a opção no Sunshine e " +
                "também “Otimizar configurações de jogo” no Moonlight.");
            var open = ConnectionButton(body, "Configuração do Sunshine", host.AdminListening ? "↗" : "Sem resposta", "rp-config", delegate {
                OpenRemoteAdministration(RemotePlayPage.Settings); });
            open.IsEnabled = host.AdminListening; open.Opacity = host.AdminListening ? 1 : .45;
            ConnectionButton(body, "Ler de novo", "", "rp-display-read", delegate { ReadRemoteFacts(); ReadRemoteNow(); });
        }
        static string RemoteDisplayOption(string value)
        { return value == "auto" ? "segue o Moonlight" : value == "manual" ? "valor fixo no Sunshine" : value == "disabled" ? "não muda" : "não reconhecido"; }
    }
}
