// Configuracoes -> TELA -> Resolucao e telas (ADR 0127): modo de varias telas, resolucao e taxa de atualizacao.
using System;
using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Controls;
using XGBP.Display;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        static readonly ScreenLayout[] ScreenLayouts = { ScreenLayout.PcOnly, ScreenLayout.Clone, ScreenLayout.Extend, ScreenLayout.SecondOnly };
        static readonly string[] ScreenLayoutNames = { "Só a tela do PC", "Duplicar", "Estender", "Só a segunda tela" };
        string screenOpen; // lista aberta
        TextBlock screenQuestion;

        void AddScreenSetting()
        { ConnectionButton(body, "Resolução e telas", ScreenRowText() + "  ›", "page-screen",
            delegate { screenNextRead = DateTime.MinValue; OpenSettingsPage("screen"); }); }
        string ScreenRowText()
        {
            var main = screens == null ? null : screens.Main;
            if (main == null) return screenError == null ? "Lendo…" : "Leitura indisponível";
            return main.Current + (screens.Layout == ScreenLayout.Clone ? " · duplicada" : screens.Screens.Count > 1 ? " · estendida" : "");
        }
        string ScreenSignature()
        {
            var text = new System.Text.StringBuilder("|s" + screenError + screenBusy + (screenTrial != null));
            if (screens != null)
            {
                text.Append(screens.Layout).Append(screens.Connected);
                foreach (var s in screens.Screens) text.Append("|" + s.Device + s.Name + s.Primary + s.Current + s.Modes.Count);
            }
            return text.ToString();
        }
        void BuildScreenPage()
        {
            ((TextBlock)window.FindName("PanelTitle")).Text = "Tela"; screenQuestion = null;
            if (screenTrial != null) { BuildScreenTrial(); return; }
            if (screens == null) ConnectionNote(screenError == null ? "Lendo as telas…" : screenError);
            else
            {
                Caption("VÁRIAS TELAS");
                int layout = Array.IndexOf(ScreenLayouts, screens.Layout); bool several = screens.Connected > 1;
                ScreenChoice("layout", "Modo de exibição", new List<string>(ScreenLayoutNames), layout, "Não informado", delegate(int i) {
                    var wanted = ScreenLayouts[i];
                    ChangeScreen(new ScreenTrial { Layout = wanted, Text = ScreenLayoutNames[i], Tag = "screen-layout" },
                        delegate { screenSetLayout(wanted); });
                }).IsEnabled = several;
                ConnectionNote(several ? "Se a outra tela estiver desligada, a barra volta sozinha em " + ScreenTrialSeconds + " segundos." :
                    "Só uma tela conectada. Ligue a TV ou outro monitor para usar os outros modos.");
                for (int i = 0; i < screens.Screens.Count; i++) AddScreen(screens.Screens[i], i);
            }
            ConnectionButton(body, "Abrir Tela no Windows", "↗", "screen-windows", delegate { OpenWindowsPage("ms-settings:display", "Tela"); });
        }
        void AddScreen(ScreenInfo screen, int index)
        {
            bool many = screens.Screens.Count > 1; string name = screen.Name.Length > 0 ? screen.Name : "Tela " + (index + 1);
            Caption(name.ToUpperInvariant() + (many && screen.Primary ? " · PRINCIPAL" : ""));
            var sizes = screen.Sizes(); var labels = new List<string>();
            foreach (var size in sizes) labels.Add(size.Size + (size.SameSize(screen.Native) ? "  (recomendada)" : ""));
            string where = many ? name + ", " : "";
            ScreenChoice("size-" + index, "Resolução", labels, sizes.FindIndex(s => s.SameSize(screen.Current)), screen.Current.Size, delegate(int i) {
                ChangeScreenMode(screen, screen.Pick(sizes[i]), where, "screen-size-" + index);
            });
            var rates = screen.Rates(screen.Current); var hertz = new List<string>(); foreach (int hz in rates) hertz.Add(hz + " Hz");
            ScreenChoice("rate-" + index, "Taxa de atualização", hertz, rates.IndexOf(screen.Current.Hz), screen.Current.Hz + " Hz", delegate(int i) {
                ChangeScreenMode(screen, new ScreenMode(screen.Current.Width, screen.Current.Height, rates[i]), where, "screen-rate-" + index);
            });
        }
        void ChangeScreenMode(ScreenInfo screen, ScreenMode mode, string where, string tag)
        {
            string device = screen.Device;
            ChangeScreen(new ScreenTrial { Device = device, Mode = mode, Text = where + mode, Tag = tag }, delegate { screenTry(device, mode); });
        }
        // So a pergunta fica na pagina. O foco comeca em voltar: um aperto repetido no escuro desfaz, nunca confirma.
        void BuildScreenTrial()
        {
            Caption("MANTER ESTA TELA?");
            screenQuestion = Text(ScreenQuestion(), 16, "TextPrimary"); screenQuestion.Margin = new System.Windows.Thickness(2, 0, 0, 10);
            body.Children.Add(screenQuestion);
            ConnectionButton(body, "Manter", "", "screen-keep", delegate { EndScreenTrial(true, "confirmada"); });
            ConnectionButton(body, "Voltar agora", "", "screen-revert", delegate { EndScreenTrial(false, "pedido do usuario"); });
        }
        Button ScreenChoice(string id, string title, List<string> labels, int current, string custom, Action<int> choose)
        {
            string tag = "screen-" + id, value = current >= 0 ? labels[current].Replace("  (recomendada)", "") : custom; bool open = screenOpen == id;
            var row = ConnectionButton(body, title, value + (open ? "   ▴" : "   ▾"), tag, delegate { ToggleScreenChoice(id, Math.Max(0, current)); });
            row.ToolTip = title + " · " + value; AutomationProperties.SetName(row, title + " · " + value);
            if (!open) return row;
            var choices = new StackPanel(); Flyout(body, choices, row);
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                FlyoutChoice(PanelButton(choices, (i == current ? "✓  " : "    ") + labels[i], tag + "-opt-" + i, delegate {
                    MotionCloseFlyout(); screenOpen = null;
                    if (index != current) choose(index); else ResizeWithFlyout(delegate { RebuildSettings(tag); });
                }));
            }
            return row;
        }
        void ToggleScreenChoice(string id, int focus)
        {
            if (screenBusy) return;
            if (screenOpen != null) MotionCloseFlyout();
            bool open = screenOpen != id; screenOpen = open ? id : null;
            ResizeWithFlyout(delegate { RebuildSettings("screen-" + id + (open ? "-opt-" + focus : "")); }); ActionSound(open ? "lista" : "voltar");
        }
        bool ScreenBack()
        {
            if (panel != 5 || settingsPage != "screen") return false;
            if (screenTrial != null) { EndScreenTrial(false, "voltar"); return true; }
            if (screenOpen == null) return false;
            string tag = "screen-" + screenOpen; MotionCloseFlyout(); screenOpen = null;
            ResizeWithFlyout(delegate { RebuildSettings(tag); }); return true;
        }
    }
}
