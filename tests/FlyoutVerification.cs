// A lista flutuante aparece inteira no painel, com e sem o trilho lateral.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using XGBP.Display;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // Com uma lista aberta: mede quanto dela fica fora da area visivel do painel em cada layout. Nulo = aparece inteira.
        string FlyoutClipped()
        {
            if (flyout == null) return "nenhuma lista aberta";
            bool hidden = railHidden; string problem = null; var focused = Keyboard.FocusedElement;
            var size = new Size(window.ActualWidth, window.ActualHeight);
            try
            {
                foreach (bool off in new[] { false, true })
                {
                    // Tela baixa e seletor na ultima linha visivel: o pior caso para a lista, que abre para baixo.
                    railHidden = off; SetSlidingTitleLayout(off); FitScene(new Size(SceneMinWidth, SceneMinHeight)); window.UpdateLayout();
                    if (focused != null)
                    {
                        FocusFirstVisible(); window.UpdateLayout(); var page = (ScrollViewer)MotionPart("BodyScroll");
                        double bottom = flyoutSelector.TranslatePoint(new Point(0, flyoutSelector.ActualHeight), page).Y;
                        page.ScrollToVerticalOffset(Math.Max(0, page.VerticalOffset + bottom - page.ActualHeight + 4)); window.UpdateLayout();
                        focused.Focus();
                    }
                    PumpMotion(260); window.UpdateLayout();
                    var scroll = (ScrollViewer)MotionPart("BodyScroll");
                    var box = flyout.TransformToAncestor(scroll).TransformBounds(new Rect(0, 0, flyout.ActualWidth, flyout.ActualHeight));
                    double below = box.Bottom - scroll.ActualHeight + scroll.Padding.Bottom, above = scroll.Padding.Top - box.Top; // folga do XAML, negativa
                    if (below > 1 || above > 1) problem = (problem == null ? "" : problem + "; ") + (off ? "sem trilho" : "com trilho") + ": " +
                        Math.Round(Math.Max(below, above)) + " de " + Math.Round(box.Height) + " DIP cortados";
                }
            }
            finally { railHidden = hidden; SetSlidingTitleLayout(hidden); FitScene(size); window.UpdateLayout(); if (focused != null) focused.Focus(); }
            return problem;
        }
        // Todas as paginas com lista flutuante, menos a AMD, conferida na suite dela (precisa do driver de teste).
        public void VerifyFlyouts()
        {
            var clipped = new List<string>(); int lists = 0;
            Action<string, Action> open = delegate(string name, Action press) {
                press(); window.UpdateLayout(); lists++; string problem = FlyoutClipped();
                if (problem != null) clipped.Add(name + " (" + problem + ")");
                Back(); window.UpdateLayout();
                if (flyout != null) clipped.Add(name + " (nao fechou)");
            };
            Action<string> tag = delegate(string name) { open(name, delegate { FocusHome(name); Activate(); }); };
            ExampleScreens(); var screen = screens.Screens[0];
            for (int width = 1000; width < 2500; width += 100) screen.Modes.Add(new ScreenMode(width, 700, 60));
            SetPanel(5); if (!window.IsVisible) Show(); OpenSettingsPage("screen");
            tag("screen-layout"); tag("screen-size-0"); tag("screen-rate-0");
            // Como o usuario ve: sem trilho, painel curto, monitor largo.
            bool hidden = railHidden; double width0 = window.Width, height0 = window.Height;
            railHidden = true; SetSlidingTitleLayout(true); FitScene(new Size(2752, 1152)); window.UpdateLayout();
            SaveSceneRender("tela-sem-trilho", 2752, 1152); double closed = MotionPart("Sidebar").ActualHeight;
            FocusHome("screen-size-0"); Activate(); PumpMotion(300); SaveSceneRender("tela-sem-trilho-lista", 2752, 1152);
            if (MotionPart("Sidebar").ActualHeight <= closed) clipped.Add("painel curto nao cresceu com a lista");
            Back(); PumpMotion(300);
            if (Math.Abs(MotionPart("Sidebar").ActualHeight - closed) > .5) clipped.Add("painel nao voltou ao tamanho ao fechar a lista");
            FocusHome("screen-rate-0"); Activate(); PumpMotion(300); SaveSceneRender("tela-sem-trilho-taxa", 2752, 1152); Back(); PumpMotion(300);
            railHidden = hidden; SetSlidingTitleLayout(hidden); FitScene(new Size(width0, height0)); window.UpdateLayout();
            ExampleRemotePlay(); SetPanel(RemotePlayPanel); FocusHome("rp-device:" + remoteSettings.Devices[0].Id); Activate(); window.UpdateLayout();
            foreach (string id in new[] { "suggestion", "resolution", "fps", "codec", "result", "name" }) tag("rp-" + id);
            perfSnapshot = ExamplePerf(); SetPanel(3); tag("power-mode");
            SetPanel(6); open("som: saida", delegate { ToggleAudioDevices(0); }); open("som: microfone", delegate { ToggleAudioDevices(1); });
            ExampleScreens(); ClearFeedback(); SetPanel(5);
            if (clipped.Count > 0) throw new Exception("Lista cortada: " + string.Join(" | ", clipped.ToArray()));
            File.WriteAllText(Path.Combine(Output, "listas-verificacao.txt"), "OK: " + lists +
                " listas inteiras no painel, com e sem o trilho lateral.\r\n", Encoding.UTF8);
        }
        // Tira o foco da opcao para o retorno valer como um foco novo.
        void FocusFirstVisible() { var other = flyoutSelector; if (other != null) other.Focus(); }
    }
}
