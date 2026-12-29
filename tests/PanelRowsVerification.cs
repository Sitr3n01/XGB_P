// Alinhamento dos outros paineis (ADR 0131): Energia, Som, Desempenho e Gravacao com as mesmas bordas das Configuracoes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using XGBP.Desktop;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // Uma linha comum: 40 de altura, letra 16, texto a 12 da borda e seta ou estado a 12 da outra. Vazio quando esta certa.
        string RowProblem(string tag)
        {
            var row = actions.Find(c => (string)c.Tag == tag) as Button; if (row == null) return "ausente"; window.UpdateLayout();
            var box = PlaceIn(row, body); var grid = row.Content as Grid; var name = (grid == null ? row.Content : grid.Children[0]) as
                TextBlock; if (name == null) return "sem texto";
            if (row.Padding != new Thickness(10, 7, 10, 7) || row.Margin != new Thickness(0, 0, 0, 5)) return "espaco interno ou margem";
            if (Math.Abs(box.Height - 40) > .6 || name.FontSize != 16) return "altura " + box.Height + " letra " + name.FontSize;
            if (Math.Abs(box.Left) > .6 || Math.Abs(box.Right - body.ActualWidth) > .6 || Math.Abs(PlaceIn(name, body).Left - 12) > .6) return
                "borda esquerda ou largura";
            var end = grid == null ? null : (FrameworkElement)grid.Children[grid.Children.Count - 1];
            return end == null || end is TextBlock && ((TextBlock)end).Text.Length == 0 || Math.Abs(PlaceIn(end, body).Right - (body.ActualWidth
                - 12)) < .6 ? "" : "borda direita";
        }
        string RowMark(string tag)
        {
            var grid = ((Button)actions.Find(c => (string)c.Tag == tag)).Content as Grid; string mark = grid == null ? null :
                ((TextBlock)grid.Children[1]).Text;
            return Array.IndexOf(RowMarks, mark) >= 0 ? mark : null;
        }
        // Volume com botao de mudo: nome e botao na borda esquerda do texto, valor e barra na direita.
        string VolumeProblem(Slider slider)
        {
            window.UpdateLayout(); var row = (Grid)slider.Parent; var label = (DockPanel)((StackPanel)row.Parent).Children[0]; double edge =
                body.ActualWidth - 12;
            var first = (FrameworkElement)label.Children[1]; var track = (FrameworkElement)slider.Template.FindName("PART_Track", slider); var
                mute = (FrameworkElement)row.Children[0];
            var name = (TextBlock)label.Children[label.Children.Count - 1];
            return Math.Abs(PlaceIn(first, body).Left - 12) > .6 ? "nome em " + PlaceIn(first, body).Left : Math.Abs(PlaceIn(mute, body).Left -
                12) > .6 ? "mudo em " + PlaceIn(mute, body).Left :
                Math.Abs(PlaceIn((FrameworkElement)label.Children[0], body).Right - edge) > .6 ? "valor em " +
                    PlaceIn((FrameworkElement)label.Children[0], body).Right :
                Math.Abs(PlaceIn(track, body).Right - edge) > .6 ? "barra ate " + PlaceIn(track, body).Right : name.FontSize != 16 ? "letra " +
                    name.FontSize : "";
        }
        void VerifyPanelRows()
        {
            int checks = 0; bool hidden = railHidden; double width = window.Width, height = window.Height; var oldAudio = audioSnapshot;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Alinhamento dos paineis: " + why); };
            Action<string, string> row = delegate(string tag, string where) { string problem = RowProblem(tag); check(problem == "", where + ", "
                + tag + ": " + problem); };
            try
            {
                foreach (bool off in new[] { false, true })
                {
                    string side = off ? "sem trilho" : "com trilho"; railHidden = off; SetSlidingTitleLayout(off); window.Width = 2048;
                        window.Height = 1152; window.UpdateLayout();
                    SetPanel(4); foreach (string tag in new[] { "system-power-suspend", "system-power-restart", "system-power-shutdown",
                        "exit-xbox-mode" }) row(tag, "Energia " + side);
                    foreach (SystemPowerAction action in new[] { SystemPowerAction.Suspend, SystemPowerAction.Restart, SystemPowerAction.Shutdown })
                    {
                        SetPanel(4); RequestSystemPower(action); row("system-power-cancel", action + " " + side); row("system-power-confirm",
                            action + " " + side);
                        var cancel = PlaceIn((FrameworkElement)actions.Find(c => (string)c.Tag == "system-power-cancel"), body); double last = 0;
                        foreach (FrameworkElement child in body.Children) if (child is TextBlock) last = Math.Max(last, PlaceIn(child, body).Bottom);
                        check(cancel.Top - last >= 8, "aviso separado do Cancelar, " + action + " " + side + ": " + (cancel.Top - last));
                            powerConfirmation = null;
                    }
                    audioSnapshot = ExampleAudio(); SetPanel(6); foreach (string tag in new[] { "output", "input", "windows" }) { row(tag, "Som "
                        + side); check(RowMark(tag) != null, "seta no fim da linha, " + tag + " " + side); }
                    check(audioBindings.FindAll(b => b.Slider.IsVisible && b.Key != "media-app").Count >= 4, "volumes do Som, " + side);
                    foreach (var binding in audioBindings) if (!MediaControl(binding.Slider)) check(VolumeProblem(binding.Slider) == "", "Som " +
                        side + ", " + binding.Key + ": " + VolumeProblem(binding.Slider));
                    check(FindVisualText(body, "APLICATIVOS") != null, "titulo do mixer, " + side); FocusAudioTag("output"); Activate(); window.UpdateLayout();
                    check(PanelLabel((Button)actions.Find(c => (string)c.Tag == "output")).EndsWith("▴", StringComparison.Ordinal),
                        "seta da lista aberta, " + side); row("output", "Som aberto " + side); Back();
                    // Com muitos aplicativos o mixer rola, e as bordas continuam iguais.
                    for (int i = 0; i < 12; i++) audioSnapshot.Sessions.Add(new XGBP.Audio.AudioSessionState { Id = "many" + i, DeviceId = "out",
                        AppIdentity = "Extra" + i + ".exe", AppName = "Extra " + i, Level = .5f });
                    BuildAudioPanel(true); window.UpdateLayout(); check(audioAppsScroll.ScrollableHeight > 0, "mixer rolando, " + side); int rolling = 0;
                    foreach (var binding in audioBindings) if (!MediaControl(binding.Slider)) { rolling++; check(VolumeProblem(binding.Slider) ==
                        "", "Som rolando " + side + ", " + binding.Key + ": " + VolumeProblem(binding.Slider)); }
                    check(rolling >= 14, "todos os aplicativos medidos, " + side);
                    SetPanel(3); UpdatePerf(); row("power-mode", "Desempenho " + side); check(RowMark("power-mode") == "▾",
                        "seta no fim da linha, power-mode " + side); var before = ((Button)actions[0]).Content; UpdatePerf();
                        check(ReferenceEquals(before, ((Button)actions[0]).Content), "a leitura repetida nao recria a linha, " + side);
                }
            }
            finally
            {
                audioSnapshot = oldAudio; powerConfirmation = null; railHidden = hidden; SetSlidingTitleLayout(hidden); window.Width = width;
                    window.Height = height; window.UpdateLayout(); SetPanel(0);
            }
            File.WriteAllText(Path.Combine(Output, "paineis-alinhamento-verificacao.txt"), "OK: " + checks +
                " verificacoes. Energia e confirmacoes, Som com e sem rolagem e Desempenho nas mesmas bordas, com e sem trilho.\r\n",
                Encoding.UTF8);
        }
    }
}
