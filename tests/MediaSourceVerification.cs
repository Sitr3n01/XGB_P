// Fonte da midia (ADR 0130): qual aparece, a seta no cabecalho ou na linha de baixo, o atalho e o registro. Sem midia real.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using XGBP.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        static MediaSessionState MediaFixture(string app, string status, bool current = false)
        {
            return new MediaSessionState { Key = app + "#1", AppId = app + ".exe", AppName = app, Title = "Titulo de " + app, Artist =
                "Autor de " + app, CoverKey = app,
                Status = status, Current = current, CanPlayPause = true, CanNext = true, CanPrevious = true, CanSeek = true, Duration =
                    TimeSpan.FromSeconds(200) };
        }
        void VerifyMediaSource()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Fonte da midia: " + why); };

            // A sessao atual chega em outro objeto: vale o app e, com duas do mesmo app, o momento informado.
            var at = new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);
            var a = MediaFixture("Spotify", "paused"); var b = MediaFixture("Firefox", "playing"); var c = MediaFixture("Firefox", "playing");
                c.Key = "Firefox#2"; b.UpdatedAt = at; c.UpdatedAt = at.AddSeconds(5);
            var all = new List<MediaSessionState> { a, b, c }; Action clear = delegate { foreach (var s in all) { s.Current = false; s.Error = null; } };
            MediaSessions.MarkCurrent(all, MediaFixture("Spotify", "paused")); check(a.Current && !b.Current && !c.Current,
                "app unico e reconhecido como atual"); clear();
            var probe = MediaFixture("Firefox", "playing"); probe.UpdatedAt = at.AddSeconds(5); MediaSessions.MarkCurrent(all, probe);
            check(c.Current && !b.Current && !a.Current, "duas do mesmo app: a do mesmo momento"); clear();
            probe.UpdatedAt = at.AddSeconds(9); MediaSessions.MarkCurrent(all, probe); check(b.Current && !c.Current,
                "momento mudou durante a leitura: ainda e o app certo"); clear();
            MediaSessions.MarkCurrent(all, MediaFixture("Outro", "playing")); MediaSessions.MarkCurrent(all, null); check(!all.Exists(s =>
                s.Current), "app fora da lista nao marca ninguem");
            a.Error = "falha"; MediaSessions.MarkCurrent(all, MediaFixture("Spotify", "paused")); check(!a.Current,
                "sessao com erro nao vira a atual"); clear();

            var oldMedia = mediaSessions; var oldSend = mediaSend; var oldIcon = mediaIconRead; bool hidden = railHidden; long oldRevision = mediaRevision;
            double width = window.Width, height = window.Height; var sent = new List<MediaCommand>();
            Action reset = delegate { mediaPinned = mediaHeld = null; mediaStarted.Clear(); mediaSounding.Clear(); mediaStartOrder = 0;
                mediaObserved = false; mediaEditing = null; CancelMediaSeek(); sent.Clear(); };
            Func<string> shown = delegate { var s = MediaSelected(); return s == null ? null : s.AppName; };
            Action<string, string, string> read = delegate(string spotify, string firefox, string current) {
                ApplyMedia(new List<MediaSessionState> { MediaFixture("Spotify", spotify, current == "Spotify"), MediaFixture("Firefox", firefox,
                    current == "Firefox") }); };
            try
            {
                mediaSend = delegate(MediaCommand m) { sent.Add(m); }; SetPanel(0); Show(); FocusMediaAway();
                reset(); read("paused", "playing", "Spotify"); check(shown() == "Firefox", "quem toca vence a atual pausada");
                reset(); read("paused", "paused", "Firefox"); check(shown() == "Firefox", "tudo pausado: a atual do Windows");
                reset(); read("paused", "paused", null); check(shown() == "Spotify", "sem atual: a primeira");
                reset(); read("playing", "playing", "Firefox"); check(shown() == "Firefox", "duas tocando ao abrir: a atual do Windows");
                reset(); read("paused", "playing", "Firefox"); read("playing", "playing", "Firefox"); check(shown() == "Spotify",
                    "duas tocando: a que comecou por ultimo");
                read("playing", "changing", "Firefox"); read("playing", "playing", "Firefox"); check(shown() == "Spotify",
                    "troca de faixa nao conta como comeco");
                read("paused", "playing", "Firefox"); check(shown() == "Firefox", "pausou: volta a que segue tocando");
                reset(); read("paused", "paused", null); read("playing", "playing", "Spotify"); check(shown() == "Spotify",
                    "comecaram juntas: a atual do Windows");

                // Escolha pela seta.
                reset(); read("paused", "playing", "Firefox"); SwitchMedia(); check(shown() == "Spotify" && mediaPinned == "Spotify#1",
                    "a seta escolhe a outra");
                read("paused", "playing", "Firefox"); read("paused", "paused", "Firefox"); check(shown() == "Spotify", "a escolha fica enquanto nada comeca");
                read("playing", "paused", "Spotify"); check(shown() == "Spotify" && mediaPinned == "Spotify#1",
                    "a propria escolhida comecar nao encerra a escolha");
                read("playing", "playing", "Spotify"); check(shown() == "Firefox" && mediaPinned == null, "outra que comeca encerra a escolha");
                SwitchMedia(); check(shown() == "Spotify", "e a seta troca de novo"); var three = new List<MediaSessionState>(mediaSessions);
                    three.Add(MediaFixture("VLC", "playing"));
                ApplyMedia(three); check(shown() == "VLC", "programa novo tocando aparece"); SwitchMedia(); check(shown() == "Spotify",
                    "tres fontes: a seta da a volta");
                SwitchMedia(); check(shown() == "Firefox", "e segue em ordem"); ApplyMedia(three.FindAll(s => s.AppName != "Firefox"));
                    check(shown() == "VLC" && mediaPinned == null, "a escolhida fechou");

                // Pausar pela barra nao troca o cartao sob o dedo; fechar a barra encerra isso.
                reset(); read("playing", "playing", "Firefox"); RenderMedia(); mediaPlay.Focus(); Activate();
                check(sent.Count == 1 && sent[0].SessionKey == "Firefox#1" && shown() == "Firefox", "pausar mantem a mesma midia no cartao");
                read("playing", "paused", "Spotify"); RenderMedia(); check(shown() == "Firefox" && mediaShown == "Firefox#1", "mesmo com a outra tocando");
                Hide(); check(mediaHeld == null && shown() == "Spotify", "reabrir mostra a que toca"); Show(); reset(); read("playing", "paused",
                    "Spotify"); RenderMedia(); mediaPlay.Focus();
                read("playing", "playing", "Firefox"); check(shown() == "Spotify", "com o foco no player, outra midia nao toma o lugar");
                    reset(); FocusMediaAway();

                // Cabecalho em tela alta, linha de baixo em 1080p; Inicio sem rolar nos dois casos, com e sem trilho.
                foreach (bool off in new[] { false, true }) foreach (double scene in new[] { 1080.0, 1152, 1440 })
                {
                    string where = " (" + scene + (off ? ", sem trilho)" : ", com trilho)"); railHidden = off; SetSlidingTitleLayout(off);
                    window.Width = Math.Round(scene * 16 / 9); window.Height = scene; window.UpdateLayout(); reset(); SetPanel(0); read("paused",
                        "playing", "Firefox"); RenderMedia(); window.UpdateLayout(); FitPanelBody(); window.UpdateLayout();
                    bool header = scene > 1100; check(mediaLayout == (header ? "multi|header" : "multi") && (header ? mediaSourceRow :
                        mediaOptionsRow).Contains(mediaSwitch), "lugar da seta" + where);
                    check(((ScrollViewer)MotionPart("BodyScroll")).ScrollableHeight < .5, "Inicio sem rolar" + where);
                    check(mediaSourceName.Text == "Firefox" && TextFits(mediaSourceName) && mediaSubtitle.Text == "Autor de Firefox" &&
                        mediaSourceIcon.Child != null, "nome, icone e autor" + where);
                    var arrow = mediaSwitch.TransformToAncestor(mediaHost).TransformBounds(new Rect(0, 0, mediaSwitch.ActualWidth, mediaSwitch.ActualHeight));
                    var next = mediaNext.TransformToAncestor(mediaHost).TransformBounds(new Rect(0, 0, mediaNext.ActualWidth, mediaNext.ActualHeight));
                    check(header ? arrow.Bottom <= next.Top + 1 && arrow.Right > next.Right - 1 && arrow.Right <= mediaHost.ActualWidth - 9 :
                        arrow.Top >= next.Bottom - 1, "posicao da seta" + where);
                    var volume = mediaMute.TransformToAncestor(mediaHost).Transform(new Point()); check(header || arrow.Right <= volume.X + 1,
                        "a seta nao encosta no volume" + where);
                    mediaNext.Focus(); if (header) { Navigate("DIREITA"); check(Keyboard.FocusedElement == mediaSwitch, "direita chega a seta" +
                        where); } else mediaSwitch.Focus();
                    Activate(); window.UpdateLayout(); check(mediaShown == "Spotify#1" && mediaSourceName.Text == "Spotify" &&
                        Keyboard.FocusedElement == mediaSwitch, "a seta troca e guarda o foco" + where);
                    check((string)mediaSwitch.ToolTip == "Trocar mídia · Firefox", "a dica diz a proxima" + where);
                    if (scene == 1152) SaveRender("midia-seta" + (off ? "-sem-trilho" : ""));
                    ApplyMedia(new List<MediaSessionState> { MediaFixture("Firefox", "playing") }); RenderMedia(); window.UpdateLayout();
                    check(mediaSwitch == null && mediaSubtitle.Text == "Autor de Firefox · Firefox" && MediaControl(Keyboard.FocusedElement as
                        Control), "uma midia so: sem seta, foco no player" + where);
                }
                foreach (double scene in new[] { 1440.0, 1080 })
                {
                    window.Height = scene; window.UpdateLayout(); var longName = MediaFixture("Navegador com um nome muito comprido", "playing");
                    ApplyMedia(new List<MediaSessionState> { longName, MediaFixture("Spotify", "paused") }); RenderMedia(); window.UpdateLayout();
                    double end = mediaSwitch.TransformToAncestor(mediaHost).Transform(new Point(mediaSwitch.ActualWidth, 0)).X;
                    check(end <= (scene > 1100 ? mediaHost.ActualWidth - 9 : mediaMute.TransformToAncestor(mediaHost).Transform(new Point()).X +
                        1), "nome comprido nao empurra a seta, " + scene);
                    check(mediaVolume.TransformToAncestor(mediaHost).Transform(new Point(mediaVolume.ActualWidth, 0)).X <= mediaHost.ActualWidth
                        - 9, "volume dentro do cartao, " + scene);
                    var line = mediaSwitch.Content as StackPanel; if (line == null) continue; var tip =
                        (FrameworkElement)line.Children[line.Children.Count - 1];
                    check(tip.TransformToAncestor(mediaSwitch).Transform(new Point(tip.ActualWidth, 0)).X <= mediaSwitch.ActualWidth,
                        "seta inteira com nome comprido");
                }
                window.Height = 1440; window.UpdateLayout(); PumpMotion(60); check(mediaLayout == "multi|header",
                    "tela mais alta: a seta sobe sem nova leitura");
                window.Height = 1080; window.UpdateLayout(); PumpMotion(60); check(mediaLayout == "multi", "tela mais baixa: a seta desce sem nova leitura");
                railHidden = hidden; SetSlidingTitleLayout(hidden); window.Width = width; window.Height = height; window.UpdateLayout();

                // Caminho do controle ate a seta, com um navegador: sem anterior, proxima, aleatorio e repetir.
                foreach (bool off in new[] { false, true }) foreach (int id in new[] { 0, 6 }) foreach (double scene in new[] { 1152.0, 1080 })
                {
                    string where = " (painel " + id + ", " + scene + (off ? ", sem trilho)" : ", com trilho)"); railHidden = off; SetSlidingTitleLayout(off);
                    window.Width = 2048; window.Height = scene; window.UpdateLayout(); reset(); SetPanel(id); var web = MediaFixture("Firefox",
                        "playing"); web.CanNext = web.CanPrevious = false;
                    ApplyMedia(new List<MediaSessionState> { web, MediaFixture("Spotify", "paused") }); RenderMedia(); window.UpdateLayout();
                        bool header = scene > 1100;
                    Func<string, object> go = delegate(string key) { Navigate(key); return Keyboard.FocusedElement; };
                    mediaPlay.Focus();
                    if (header)
                    {
                        check(go("CIMA") == mediaSwitch, "cima do reproduzir chega a seta" + where); check(go("BAIXO") == mediaPlay,
                            "baixo volta ao reproduzir" + where);
                        check(go("DIREITA") == mediaSwitch, "direita tambem chega" + where); check(go("BAIXO") == mediaPlay, "e baixo volta" + where);
                        if (id == 0)
                        {
                            mediaSwitch.Focus(); check((string)((Control)go("CIMA")).Tag == "recent-fixture:three", "cima da seta: jogos recentes" + where);
                            check(go("BAIXO") == mediaSwitch, "descer dos recentes passa pela seta" + where);
                        }
                    }
                    else { check(go("BAIXO") == mediaProgress, "linha de baixo: posicao" + where); check(go("BAIXO") == mediaSwitch,
                        "linha de baixo: seta" + where); }
                    mediaSwitch.Focus(); Activate(); window.UpdateLayout(); check(mediaShown == "Spotify#1" && Keyboard.FocusedElement ==
                        mediaSwitch, "a seta troca pelo controle" + where);
                    if (header) check(go("BAIXO") == mediaPlay || Keyboard.FocusedElement == mediaPrevious || Keyboard.FocusedElement ==
                        mediaNext, "depois de trocar, baixo entra no player" + where);
                }
                railHidden = hidden; SetSlidingTitleLayout(hidden); window.Width = width; window.Height = height; window.UpdateLayout();

                // Atalho: troca de qualquer lugar do Inicio e do Som, sem mexer no foco.
                foreach (int id in new[] { 0, 6 })
                {
                    reset(); SetPanel(id); read("paused", "playing", "Firefox"); RenderMedia(); window.UpdateLayout();
                    var from = actions.FindLast(x => x.IsEnabled && !MediaControl(x)); from.Focus(); var focus = Keyboard.FocusedElement;
                    check(SwitchMediaByShortcut() && mediaShown == "Spotify#1" && Keyboard.FocusedElement == focus && sent.Count == 0,
                        "atalho troca no painel " + id);
                    check(SwitchMediaByShortcut() && mediaShown == "Firefox#1", "atalho volta no painel " + id);
                    mediaProgress.Focus(); check(mediaEditing == mediaProgress && SwitchMediaByShortcut() && mediaShown == "Spotify#1" &&
                        mediaEditing == mediaProgress && Keyboard.FocusedElement == mediaProgress,
                        "atalho durante o ajuste, painel " + id);
                    ApplyMedia(new List<MediaSessionState> { MediaFixture("Firefox", "playing") }); mediaEditing = null; RenderMedia();
                        check(!SwitchMediaByShortcut(), "uma midia so: o botao segue para o topo, painel " + id);
                }
                reset(); SetPanel(6); read("paused", "playing", null); RenderMedia(); window.UpdateLayout(); FocusAudioTag("output"); Activate();
                check(flyout != null && !SwitchMediaByShortcut() && shown() == "Firefox", "lista aberta fica com o botao"); Back();
                check(flyout == null && mediaSwitch != null, "lista fechada"); SetPanel(5); check(!SwitchMediaByShortcut() && shown() ==
                    "Firefox", "fora do Inicio e do Som, nada muda");

                // Leitura completa: icone pedido no worker e registro sem titulos.
                SetPanel(0); mediaSourcesLogged = null; mediaIconRead = delegate { throw new InvalidOperationException("icone"); };
                    check(MediaIcon(MediaFixture("Firefox", "playing")) == null, "falha do icone nao derruba a leitura");
                reset(); CompleteMediaRead(new List<MediaSessionState> { MediaFixture("Spotify", "paused"), MediaFixture("Firefox", "playing",
                    true) }, null, mediaRevision);
                check(mediaShown == "Firefox#1" && mediaSourcesLogged == "Spotify paused; Firefox playing (atual) | na barra=Firefox",
                    "registro: " + mediaSourcesLogged);
                var broken = MediaFixture("Firefox", "closed"); broken.Error = "recusado"; ApplyMedia(new List<MediaSessionState> { broken });
                check(mediaSourcesLogged == "Firefox closed erro=recusado | na barra=nenhuma", "erro da leitura no registro"); ApplyMedia(new
                    List<MediaSessionState>());
                check(mediaSourcesLogged == "nenhuma | na barra=nenhuma", "sem midia no registro");
            }
            finally
            {
                reset(); mediaSend = oldSend; mediaIconRead = oldIcon; mediaSessions = oldMedia; mediaRevision = oldRevision; mediaSourcesLogged = null;
                railHidden = hidden; SetSlidingTitleLayout(hidden); window.Width = width; window.Height = height; window.UpdateLayout();
                    ClearFeedback(); if (!window.IsVisible) Show(); SetPanel(0);
            }
            File.WriteAllText(Path.Combine(Output, "midia-fonte-verificacao.txt"), "OK: " + checks +
                " verificacoes. A que toca aparece primeiro; a atual do Windows e reconhecida; a seta e o atalho " +
                "trocam sem perder o foco; Inicio sem rolar em 1080, 1152 e 1440, com e sem trilho; registro sem titulos.\r\nMidia " +
                    "substituida: nenhum comando real.\r\n", Encoding.UTF8);
        }
        void FocusMediaAway() { FocusHome("steam-home"); }
    }
}
