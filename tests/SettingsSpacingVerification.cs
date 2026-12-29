// Espacos das Configuracoes: toda linha no mesmo molde e nenhum nome cortado, em cada pagina, com e sem trilho.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        static Rect PlaceIn(FrameworkElement part, Visual parent)
        { return part.TransformToAncestor(parent).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight)); }
        public void VerifySettings() { MotionFixtures(); window.Width = 1920; window.Height = 1080; Show(); window.UpdateLayout();
            VerifyConnections(); VerifySettingsSpacing(); VerifyPanelRows(); VerifyAudioPanel(); VerifyPerf(); VerifyAmd(); VerifyAmdTuning();
            VerifySystemPower(); VerifyWake(); }
        void VerifySettingsSpacing()
        {
            int checks = 0, rows = 0; bool hidden = railHidden; double width = window.Width, height = window.Height;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Espacos das Configuracoes: " + why); };
            Func<double, double, bool> near = delegate(double a, double b) { return Math.Abs(a - b) < .6; };
            Action<string> page = delegate(string where) {
                window.UpdateLayout(); double wide = body.ActualWidth, last = double.NaN; FrameworkElement previous = null;
                foreach (var control in actions)
                {
                    string at = where + ": " + control.Tag; var box = PlaceIn(control, body); rows++;
                    var slider = control as Slider;
                    if (slider != null)
                    {
                        var track = PlaceIn((FrameworkElement)slider.Template.FindName("PART_Track", slider), body); check(near(track.Left, 12)
                            && near(track.Right, wide - 12), "barra nas bordas do texto, " + at);
                        var label = (DockPanel)((StackPanel)slider.Parent).Children[0]; var name = PlaceIn((FrameworkElement)label.Children[1],
                            body); var value = PlaceIn((FrameworkElement)label.Children[0], body);
                        check(near(name.Left, 12) && near(value.Right, wide - 12) && ((TextBlock)label.Children[1]).FontSize == 16,
                            "nome e valor do slider, " + at);
                        check(previous != null && name.Top - last >= 5 && name.Top - last <= 9, "espaco antes do slider, " + at + ": " +
                            (name.Top - last)); last = box.Bottom; previous = control; continue;
                    }
                    var grid = ((ContentControl)control).Content as Grid; bool nested = control.Parent != body; double left = nested ? 16 : 0;
                    check(near(box.Left, left) && near(box.Right, wide), "largura da linha, " + at + ": " + box.Left + " a " + box.Right);
                    check(control.Padding == new Thickness(10, 7, 10, 7) && control.Margin == new Thickness(0, 0, 0, 5), "espaco interno e margem, " + at);
                    if (((string)control.Tag).StartsWith("hist-", StringComparison.Ordinal)) continue; // registro do historico: texto em varias linhas
                    check(grid != null && grid.Children.Count >= 2, "molde da linha, " + at);
                    var text = (TextBlock)grid.Children[0]; var end = (FrameworkElement)grid.Children[grid.Children.Count - 1];
                    check(near(box.Height, 40) && text.FontSize == 16, "altura e letra, " + at + ": " + box.Height + " / " + text.FontSize);
                        check(near(PlaceIn(text, body).Left, left + 12), "inicio do texto, " + at);
                    if (!(end is TextBlock) || ((TextBlock)end).Text.Length > 0) check(near(PlaceIn(end, body).Right, wide - 12), "fim da linha, " + at);
                    if (previous != null && !(previous is Slider) && previous.Parent == control.Parent && box.Top - last < 8) check(near(box.Top
                        - last, 5), "espaco entre linhas, " + at + ": " + (box.Top - last));
                    if (previous is Slider) check(near(box.Top - last, 5), "espaco depois do slider, " + at); last = box.Bottom; previous = control;
                }
            };
            try
            {
                foreach (bool off in new[] { false, true })
                {
                    string side = off ? "sem trilho" : "com trilho"; railHidden = off; SetSlidingTitleLayout(off); window.Width = 2048;
                        window.Height = 1152; window.UpdateLayout();
                    settingsPage = "main"; connectionMenu = connectionConfirm = null; SetPanel(5); page("principal, " + side);
                    // O estado mais comprido nao pode cortar o nome da linha.
                    foreach (bool on in new[] { true, false })
                    {
                        foreach (var control in actions) if (control is SettingToggle) UpdateToggleSetting((Button)control,
                            ((TextBlock)((Grid)((Button)control).Content).Children[0]).Text, on);
                        window.UpdateLayout(); foreach (var control in actions)
                        {
                            var grid = control is Slider ? null : ((ContentControl)control).Content as Grid; if (grid == null) continue;
                            var text = (TextBlock)grid.Children[0]; check(TextFits(text), "nome cortado, " + side + ", " + (on ? "ligado" :
                                "desligado") + ": " + text.Text);
                        }
                    }
                    var version = FindVisualText(body, "XGB_P · V." + ProductVersionText); var close = actions.Find(c => (string)c.Tag == "shutdown");
                    check(version != null && near(PlaceIn(version, body).Left, 12) && near(PlaceIn(close, body).Top - PlaceIn(version,
                        body).Bottom, 8), "versao alinhada e separada do Encerrar, " + side);
                    foreach (string tag in new[] { "panel-material", "radio-bluetooth" })
                    { RebuildSettings(null); FocusHome(tag); Activate(); page(tag + " aberto, " + side); connectionMenu = connectionConfirm =
                        null; RebuildSettings(null); }
                    foreach (string name in new[] { "bluetooth", "wifi", "screen", "tv", "history" })
                    { settingsPage = "main"; connectionMenu = connectionConfirm = null; SetPanel(5); OpenSettingsPage(name); page(name + ", " + side); }
                }
                foreach (string tag in new[] { "dsx", "windows-settings", "steam-settings" })
                {
                    settingsPage = "main"; SetPanel(5); var row = (Button)actions.Find(c => (string)c.Tag == tag);
                    check(((TextBlock)((Grid)row.Content).Children[1]).Text == "↗" && ((string)row.ToolTip).IndexOf("abre",
                        StringComparison.OrdinalIgnoreCase) >= 0, "seta de saida: " + tag);
                }
            }
            finally
            {
                settingsPage = "main"; connectionMenu = connectionConfirm = null; railHidden = hidden; SetSlidingTitleLayout(hidden);
                    window.Width = width; window.Height = height; window.UpdateLayout(); SetPanel(0);
            }
            File.WriteAllText(Path.Combine(Output, "configuracoes-espacos-verificacao.txt"), "OK: " + checks + " verificacoes em " + rows +
                " linhas. Mesma largura, altura, espaco interno, letra e distancia; " +
                "slider nas bordas do texto; nenhum nome cortado; paginas internas e menus, com e sem trilho.\r\n", Encoding.UTF8);
        }
    }
}
