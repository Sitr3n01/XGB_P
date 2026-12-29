// Fonte da midia no player (ADR 0130): qual sessao aparece, a seta que troca e o registro do que o Windows informou.
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using XGBP.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // Cena mais baixa que esta (1080p): o cabecalho faria o Inicio rolar, e a seta vai para a linha de baixo.
        const double MediaHeaderScene = 1110;
        string mediaHeld, mediaSourceShown, mediaSourcesLogged;
        readonly Dictionary<string, long> mediaStarted = new Dictionary<string, long>(); // ordem em que cada uma comecou a tocar
        readonly HashSet<string> mediaSounding = new HashSet<string>();
        long mediaStartOrder;
        bool mediaObserved;
        Border mediaSourceIcon;
        TextBlock mediaSourceName;
        // No worker da leitura: o mesmo icone do Menu Iniciar, em cache.
        Func<MediaSessionState, byte[]> mediaIconRead = delegate(MediaSessionState s) {
            return XGBP.Games.GameStores.ShellIcon(s.AppPath ?? @"shell:AppsFolder\" + s.AppId); };

        byte[] MediaIcon(MediaSessionState s)
        {
            if (string.IsNullOrEmpty(s.AppId)) return null;
            try { return mediaIconRead(s); } catch (Exception) { return null; } // sem icone, a midia continua valendo
        }
        static bool MediaUsable(MediaSessionState s) { return s.Error == null && s.Status != "closed" && (s.Title.Length > 0 || s.Playing); }
        List<MediaSessionState> MediaChoices()
        {
            var list = new List<MediaSessionState>();
            if (mediaSessions != null) foreach (var s in mediaSessions) if (MediaUsable(s)) list.Add(s);
            return list;
        }
        // Escolha do usuario; depois a que esta tocando (com varias, a que comecou por ultimo); depois a atual do Windows.
        MediaSessionState MediaSelected()
        {
            string wanted = mediaHeld ?? mediaPinned; long newest = -1;
            MediaSessionState playing = null, current = null, first = null;
            if (mediaSessions != null) foreach (var item in mediaSessions)
            {
                if (!MediaUsable(item)) continue;
                if (item.Key == wanted) return item;
                if (first == null) first = item;
                if (current == null && item.Current) current = item;
                if (!item.Playing) continue;
                long order; if (!mediaStarted.TryGetValue(item.Key, out order)) order = 0;
                if (order > newest || order == newest && item.Current) { playing = item; newest = order; }
            }
            mediaPinned = mediaHeld = null;
            return playing ?? current ?? first;
        }
        void ApplyMedia(List<MediaSessionState> found) { NoteMediaStarts(found); mediaSessions = found; LogMediaSources(); }
        // Outra midia que comeca a tocar encerra a escolha, menos com o foco no player: o botao apertado mudaria de alvo.
        void NoteMediaStarts(List<MediaSessionState> found)
        {
            var live = new HashSet<string>(); string wanted = mediaHeld ?? mediaPinned; bool other = false; MediaSessionState last = null;
            foreach (var s in found)
            {
                live.Add(s.Key);
                if (s.Error != null || s.Status == "changing" || s.Status == "opened") continue; // entre faixas, vale o que se sabia
                if (!s.Playing) { mediaSounding.Remove(s.Key); continue; }
                if (!mediaSounding.Add(s.Key) || !mediaObserved) continue;
                mediaStarted[s.Key] = ++mediaStartOrder; other |= s.Key != wanted;
                if (s.Current) last = s;
            }
            if (last != null) mediaStarted[last.Key] = ++mediaStartOrder;
            mediaSounding.IntersectWith(live);
            foreach (var key in new List<string>(mediaStarted.Keys)) if (!live.Contains(key)) mediaStarted.Remove(key);
            mediaObserved = true;
            if (!other) return;
            if (MediaControl(Keyboard.FocusedElement as Control) && window.IsVisible) mediaHeld = mediaShown;
            else mediaPinned = mediaHeld = null;
        }
        // So nome do app e estado, e so quando muda: titulos nao vao para o log.
        void LogMediaSources()
        {
            var line = new StringBuilder(); var chosen = MediaSelected();
            foreach (var s in mediaSessions)
                line.Append(line.Length == 0 ? "" : "; ").Append(s.AppName ?? s.AppId).Append(' ').Append(s.Status).Append(s.Current ? " (atual)" : "")
                    .Append(s.Error == null ? "" : " erro=" + s.Error);
            string text = (line.Length == 0 ? "nenhuma" : line.ToString()) + " | na barra=" + (chosen == null ? "nenhuma" : chosen.AppName ?? chosen.AppId);
            if (text == mediaSourcesLogged) return;
            mediaSourcesLogged = text; WriteLog("midia: fontes | " + text);
        }

        MediaSessionState NextMedia()
        {
            var choices = MediaChoices(); var current = MediaSelected();
            return choices.Count < 2 || current == null ? null : choices[(choices.FindIndex(s => s.Key == current.Key) + 1) % choices.Count];
        }
        void SwitchMedia()
        {
            var next = NextMedia(); if (next == null) return;
            CancelMediaSeek(); mediaRevision++; mediaDeferred = null; mediaHeld = null; mediaPinned = next.Key;
            WriteLog("midia: fonte | " + next.Key);
            RenderMedia();
        }
        // □ no Inicio e no Som, de qualquer lugar do painel; com uma midia so, segue para o topo como antes.
        bool SwitchMediaByShortcut()
        {
            if (!MediaPanel() || flyout != null || mediaSwitch == null || NextMedia() == null) return false;
            var editing = mediaEditing; mediaEditing = null; SwitchMedia();
            if (editing != null && editing.IsKeyboardFocused) mediaEditing = editing;
            mediaHost.BringIntoView(); return true;
        }

        bool MediaHeaderFits { get { return MotionPart("Scene").Height >= MediaHeaderScene; } }
        // Altura da tela mudou: a seta troca de lugar ja, sem esperar a proxima leitura.
        void FitMediaSource() { if (mediaHost != null && MediaPanel() && mediaLayout != MediaLayoutKey(MediaSelected())) Dispatch(RenderMedia); }
        Button MediaSwitchButton(FrameworkElement content, double height)
        {
            var button = MediaButton("", "Trocar mídia", "media-switch", height, SwitchMedia);
            button.Style = (Style)window.FindResource("MediaSwitch"); button.Content = content; return button;
        }
        TextBlock MediaArrow() { var arrow = Symbol("\uE76C", 11); arrow.VerticalAlignment = VerticalAlignment.Center; return arrow; }
        void CreateMediaSourceLabel(double icon, double font)
        {
            mediaSourceShown = null;
            mediaSourceIcon = new Border { Width = icon, Height = icon, VerticalAlignment = VerticalAlignment.Center };
            mediaSourceName = Text("", font, "TextPrimary"); mediaSourceName.VerticalAlignment = VerticalAlignment.Center;
            mediaSourceName.TextWrapping = TextWrapping.NoWrap; mediaSourceName.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        // Como no Windows: aplicativo a esquerda, seta discreta a direita.
        FrameworkElement MediaHeader()
        {
            CreateMediaSourceLabel(16, 13.5);
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            mediaSwitch = MediaSwitchButton(MediaArrow(), 24); mediaSwitch.Width = 28;
            DockPanel.SetDock(mediaSwitch, Dock.Right); bar.Children.Add(mediaSwitch); mediaSourceRow.Add(mediaSwitch);
            mediaSourceIcon.Margin = new Thickness(2, 0, 0, 0); mediaSourceName.Margin = new Thickness(9, 0, 8, 0);
            DockPanel.SetDock(mediaSourceIcon, Dock.Left); bar.Children.Add(mediaSourceIcon); bar.Children.Add(mediaSourceName);
            return bar;
        }
        // A seta e uma parada propria, acima dos botoes, como aparece; a direita do ultimo botao tambem chega nela.
        void FocusMediaSwitch(List<Control> from) { if (from == mediaTransportRow && mediaSourceRow.Count > 0) mediaSourceRow[0].Focus(); }
        Button MediaSourceChip()
        {
            CreateMediaSourceLabel(15, 13);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 0, 6, 0) };
            mediaSourceName.Margin = new Thickness(7, 0, 8, 0); mediaSourceName.MaxWidth = 84;
            line.Children.Add(mediaSourceIcon); line.Children.Add(mediaSourceName); line.Children.Add(MediaArrow());
            mediaSwitch = MediaSwitchButton(line, 26); mediaSwitch.Width = double.NaN; return mediaSwitch;
        }
        void UpdateMediaSource(MediaSessionState m)
        {
            var next = NextMedia(); if (mediaSwitch == null || next == null) return;
            string tip = "Trocar mídia · " + next.AppName; mediaSwitch.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(mediaSwitch, tip);
            string shown = m.Key + "|" + (m.Icon == null ? 0 : m.Icon.Length); if (shown == mediaSourceShown) return;
            mediaSourceShown = shown; MotionText(mediaSourceName, m.AppName, MotionNormal);
            mediaSourceIcon.Child = MediaSourceIcon(m, mediaSourceIcon.Width); MotionReveal(mediaSourceIcon, MotionNormal);
        }
        FrameworkElement MediaSourceIcon(MediaSessionState m, double size)
        {
            FrameworkElement image = PngImage(m.Icon, size);
            // Sem icone pelo ID do app, vale o do programa que o mixer conhece.
            if (image == null && audioSnapshot != null) foreach (var s in audioSnapshot.Sessions)
            {
                var source = MediaSessions.Matches(m, s.AppIdentity) ? AudioIcon(s.AppIdentity) : null;
                if (source != null) { image = new Image { Source = source, Width = size, Height = size }; break; }
            }
            if (image == null) return Symbol("\uE8D6", size - 2);
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(image, System.Windows.Media.BitmapScalingMode.HighQuality); return image;
        }
    }
}
