// Fundo dos paineis (ADR 0129) com um desfoque de mentira: geometria, animacoes, escolha, faltas e contraste.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using XGBP.Desktop;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        sealed class BackdropFixture : IPanelBackdrop
        {
            public sealed class Step { public BackdropPanel Rail, Panel; public double Opacity, Dim; }
            public readonly List<Step> Steps = new List<Step>();
            public uint Tint, Edge, Dim; public int Shows, Places; public bool Visible, Disposed; public IntPtr Above; public string Trouble;
            public Step Last { get { return Steps[Steps.Count - 1]; } }
            public void Paint(uint tint, uint edge, uint dim) { Tint = tint; Edge = edge; Dim = dim; }
            public void Show(IntPtr above) { Above = above; Shows++; Visible = true; }
            public void Place(IntPtr above) { Above = above; Places++; }
            public void Update(BackdropPanel rail, BackdropPanel panel, double panels, double dim)
            { Steps.Add(new Step { Rail = rail, Panel = panel, Opacity = panels, Dim = dim }); }
            public void Hide() { Visible = false; }
            public string Problem() { return Trouble; }
            public void Dispose() { Disposed = true; Visible = false; }
        }
        // O fundo desenhado precisa coincidir com o painel que o usuario ve.
        bool BackdropMatches(BackdropFixture glass)
        {
            var device = PresentationSource.FromVisual(window).CompositionTarget.TransformToDevice;
            Func<string, BackdropPanel, bool> same = delegate(string name, BackdropPanel box) {
                var part = MotionPart(name); if (part.Visibility != Visibility.Visible) return box.Width == 0;
                var area = Rect.Transform(part.TransformToAncestor(window).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight)), device);
                return Math.Abs(area.X - box.X) < 1 && Math.Abs(area.Y - box.Y) < 1 && Math.Abs(area.Width - box.Width) < 1 &&
                    Math.Abs(area.Height - box.Height) < 1 && box.Radius > 0;
            };
            return same("RailFrame", glass.Last.Rail) && same("PanelFrame", glass.Last.Panel);
        }
        public void VerifyPanelMaterial()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Fundo dos paineis: " + why); };
            var state = (AccentState)window.FindResource("AccentState");
            check(state.Own && panelLook.Solid && backdrop == null, "testes comecam no solido, sem janela extra");
            // O desfoque de mentira nao desenha nada: na tela, a janela de teste apareceria com os paineis transparentes.
            Func<bool> offScreen = delegate { return !new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight).IntersectsWith(
                new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight)); };
            check(offScreen(), "a janela de teste fica fora da tela");

            Color dark = Color.FromRgb(0x5E, 0x34, 0x54), darker = Color.FromRgb(0x38, 0x13, 0x2F);
            Func<PanelMaterial, string> tint = m => PanelLook.Create(m, dark, darker).Tint.ToString();
            check(tint(PanelMaterial.Neutral) == "#BE202020" && tint(PanelMaterial.Theme) == "#A55E3454" && tint(PanelMaterial.ThemeDark) == "#AF38132F",
                "tons iguais aos das previas aprovadas");
            byte[] channels = { 0, 1, 32, 80, 128, 200, 254, 255 };
            foreach (byte r in channels) foreach (byte g in channels) foreach (byte b in channels)
            {
                var shade = Color.FromRgb(r, g, b); checks++;
                foreach (var material in new[] { PanelMaterial.Neutral, PanelMaterial.Theme, PanelMaterial.ThemeDark })
                {
                    var look = PanelLook.Create(material, shade, shade); var under = look.Samples(); var graphics = look.Graphics();
                    var palette = AccentPalette.Create(shade, under, graphics[0], graphics);
                    if (AccentPalette.Minimum(Colors.White, under) < 4.5 || AccentPalette.Contrast(look.Muted, under[0]) < 4.5 ||
                        AccentPalette.Contrast(look.Muted, look.Flyout) < 4 || AccentPalette.Minimum(palette.Focus, graphics) < 3 ||
                            AccentPalette.Minimum(palette.Fill, graphics) < 3 ||
                        AccentPalette.Minimum(palette.Text, under) < 4.5) check(false, "legibilidade de " + material + " com " + AccentPalette.Hex(shade));
                }
            }

            var oldRead = accentRead; bool oldFollow = accentFollow, hidden = railHidden, oldDirty = appearanceDirty; var oldWrite = appearanceWrite;
            var oldMaterial = panelMaterial; double width = window.ActualWidth, height = window.ActualHeight;
            string folder = Path.Combine(Output, "material-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "appearance.json"); AppearancePreferenceState saved = null; BackdropFixture glass = null;
            int made = 0, reads = 0; bool transparent = true, readable = true, breaks = false; Color windows = Color.FromRgb(0x99, 0x67, 0x8E);
            Color[] shades = { dark, darker }; bool oldTesting = motionTesting, oldReduced = motionReduced; bool? oldSystem = motionSystemOverride;
            try
            {
                // Preferencia: ausente ou desconhecida usa o padrao; a escolha volta igual.
                File.WriteAllText(path, "{\"RailLayout\":2,\"ReducedMotion\":false,\"Version\":1}"); panelMaterial = PanelMaterial.Solid;
                accentFollow = false;
                RestoreAppearancePreferences(path); check(panelMaterial == PanelMaterial.ThemeDark && accentFollow, "arquivo antigo usa os padroes");
                foreach (var material in new[] { PanelMaterial.Neutral, PanelMaterial.Theme, PanelMaterial.ThemeDark, PanelMaterial.Solid })
                {
                    XGBP.Games.GameFiles.Write(path, new AppearancePreferenceState { PanelMaterial = (int)material, OwnColors = true });
                    RestoreAppearancePreferences(path);
                    check(panelMaterial == material && AppearanceSnapshot().PanelMaterial == (int)material && !accentFollow,
                        "escolha gravada e lida: " + material);
                }
                File.WriteAllText(path, "{\"PanelMaterial\":9,\"ReducedMotion\":false,\"Version\":1}"); RestoreAppearancePreferences(path);
                check(panelMaterial == PanelMaterial.ThemeDark, "valor desconhecido volta ao padrao"); railHidden = hidden;

                accentRead = delegate { reads++; if (!readable) return null; return windows; };
                appearanceWrite = delegate(AppearancePreferenceState s) { saved = s; };
                transparencyRead = delegate { return transparent; }; themeShadesRead = delegate { return shades; };
                backdropFactory = delegate { made++; if (breaks) throw new InvalidOperationException("sem compositor");
                    return glass = new BackdropFixture(); };
                MotionFixtures(); motionTesting = true; motionSystemOverride = false; motionReduced = false; Hide(); RefreshAccentTheme();
                check(made == 1 && !glass.Visible && !panelLook.Solid && state.Panel.A == 0 && state.Dim.A == 1 && state.Flyout.A == 255,
                    "preparado com a barra fechada");
                check(glass.Tint == 0xAF38132F && glass.Dim == 0x48000000 && glass.Edge == 0x2EFFFFFF && state.Edge.A == 0,
                    "tom e escurecimento vao para o fundo");
                var edge = accentPalette.Focus; check(edge.R - edge.G >= 20 && edge.B - edge.G >= 12 && AccentPalette.Luminance(edge) < .3,
                    "contorno guarda a cor do tema: " + AccentPalette.Hex(edge));
                RefreshAccentTheme(); check(made == 1, "nao recria sem mudanca");

                // Abrir: invisivel ate o primeiro quadro, depois acompanha a entrada e termina no lugar.
                Show(); check(offScreen(), "abrir nao traz a janela de teste para a tela");
                check(glass.Visible && glass.Above == handle && glass.Last.Opacity == 0 && glass.Last.Dim == 0,
                    "aparece abaixo da barra, ainda invisivel");
                double beforeContent = -1; EventHandler firstFrame = delegate { if (beforeContent < 0) beforeContent = glass.Last.Opacity; };
                    CompositionTarget.Rendering += firstFrame;
                int opened = glass.Steps.Count; PumpMotion(400); CompositionTarget.Rendering -= firstFrame; check(beforeContent == 0,
                    "o fundo espera o primeiro desenho da barra: " + beforeContent);
                check(glass.Steps.Count > opened + 3 && glass.Last.Opacity == 1 && glass.Last.Dim == 1 && BackdropMatches(glass),
                    "termina a entrada exatamente sob os paineis");
                check(glass.Steps.Exists(s => s.Opacity > .25 && s.Opacity < 1) && glass.Steps.GetRange(opened, glass.Steps.Count - opened).TrueForAll(s =>
                    Math.Abs(s.Panel.X - glass.Last.Panel.X) < 1 && Math.Abs(s.Panel.Y - glass.Last.Panel.Y) < 1), "surge no lugar, sem deslizar");
                check(!backdropTracking, "parado, nao pede quadros");
                int resting = glass.Steps.Count; PumpMotion(150); SyncBackdrop(); SyncBackdrop(); check(glass.Steps.Count == resting,
                    "parado, nao repete a mesma posicao");
                int placed = glass.Places; TakeBarForeground("teste"); check(glass.Places == placed + 1, "a barra que sobe leva o fundo junto");

                // Troca de painel, lista que cresce o painel e troca de layout.
                foreach (int next in new[] { 6, 4, 5, 0 })
                {
                    double before = glass.Last.Panel.Height; int at = glass.Steps.Count; SetPanel(next); PumpMotion(350);
                    check(BackdropMatches(glass), "coincide no painel " + next);
                    if (Math.Abs(glass.Last.Panel.Height - before) > 40) check(glass.Steps.GetRange(at, glass.Steps.Count - at).Exists(s =>
                        s.Panel.Height > Math.Min(before, glass.Last.Panel.Height) + 3 && s.Panel.Height < Math.Max(before, glass.Last.Panel.Height) - 3),
                        "altura intermediaria no painel " + next);
                }
                // Depois de um quadro demorado, fundo e conteudo mostram o mesmo instante (ADR 0132).
                SetPanel(4); PumpMotion(350); int frames = 0; double apart = 0, density =
                    PresentationSource.FromVisual(window).CompositionTarget.TransformToDevice.M22 * sceneScale, start = glass.Last.Panel.Height,
                    first = -1; SetPanel(5);
                EventHandler compare = delegate { if (first < 0) first = glass.Last.Panel.Height; if (!heightPresenting) return; frames++; apart
                    = Math.Max(apart, Math.Abs(glass.Last.Panel.Height - PresentedSidebarHeight * density)); };
                CompositionTarget.Rendering += compare; System.Threading.Thread.Sleep(120); PumpMotion(400); CompositionTarget.Rendering -= compare;
                check(Math.Abs(first - start) < 1, "no primeiro quadro o fundo ainda esta no lugar de antes: " + start + " -> " + first);
                check(frames > 3 && apart < 2, "fundo e conteudo no mesmo instante depois de uma parada: " + frames + " quadros, " + apart);
                railHidden = true; SetSlidingTitleLayout(true); window.UpdateLayout();
                check(glass.Last.Rail.Width == 0 && BackdropMatches(glass), "sem trilho, so o painel tem fundo");
                ExampleScreens(); SetPanel(5); OpenSettingsPage("screen"); PumpMotion(350); double small = glass.Last.Panel.Height;
                FocusHome("screen-size-0"); Activate(); PumpMotion(350);
                check(glass.Last.Panel.Height > small + 20 && BackdropMatches(glass), "cresce com a lista aberta");
                Back(); Back(); PumpMotion(350); check(BackdropMatches(glass), "volta com a lista fechada");
                window.Opacity = 0; window.UpdateLayout(); TrackBackdrop(); PumpMotion(80);
                check(glass.Last.Opacity == 0 && glass.Last.Dim == 0, "barra invisivel nao deixa fundo na tela");
                window.Opacity = 1; TrackBackdrop(); PumpMotion(80); check(glass.Last.Opacity == 1, "e volta com ela");
                railHidden = false; SetSlidingTitleLayout(false); window.UpdateLayout();
                check(glass.Last.Rail.Width > 0 && BackdropMatches(glass), "trilho de volta com fundo proprio");

                // Fechar: some junto e a janela extra nao fica.
                int closing = glass.Steps.Count; Dismiss(); PumpMotion(400);
                check(!window.IsVisible && !glass.Visible && glass.Steps.GetRange(closing, glass.Steps.Count - closing).Exists(s => s.Opacity < .9),
                    "some junto com a barra");
                Show(); PumpMotion(350); check(glass.Shows >= 2 && BackdropMatches(glass), "reabre no lugar");

                // A escolha nas Configuracoes.
                SetPanel(5); window.UpdateLayout(); check(ActionLabel("panel-material").StartsWith("Fundo dos painéis · Cor do tema escura",
                    StringComparison.Ordinal), "linha com a escolha atual: " + ActionLabel("panel-material"));
                FocusHome("panel-material"); Activate(); check(FocusedTag() == "panel-material-2" &&
                    ActionLabel("panel-material-2") == "Cor do tema escura · ✓", "lista abre na atual");
                foreach (bool off in new[] { false, true })
                {
                    railHidden = off; SetSlidingTitleLayout(off); FitScene(new Size(SceneMinWidth, SceneMinHeight));
                        RebuildSettings("panel-material-0"); PumpMotion(300);
                    var view = (ScrollViewer)MotionPart("BodyScroll");
                    for (int i = 0; i < 4; i++)
                    {
                        var option = (FrameworkElement)actions.Find(c => (string)c.Tag == "panel-material-" + i);
                        double low = option.TranslatePoint(new Point(0, option.ActualHeight), view).Y, high = option.TranslatePoint(new Point(), view).Y;
                        check(high >= -3 && low <= view.ActualHeight + 3, "as quatro opcoes aparecem ao abrir, " + (off ? "sem" : "com") + " trilho: " + i);
                    }
                }
                railHidden = false; SetSlidingTitleLayout(false); FitScene(new Size(width, height)); FocusHome("panel-material-2"); PumpMotion(300);
                string[] tints = { "BE202020", "A55E3454", "AF38132F" };
                for (int i = 0; i < 3; i++)
                {
                    FocusHome("panel-material-" + i); Activate(); PumpMotion(60);
                    check(glass.Tint.ToString("X8") == tints[i] && saved.PanelMaterial == i + 1 && FocusedTag() == "panel-material-" + i &&
                        FeedbackText() == "Salvo. Fundo: " + PanelMaterialNames[i] + ".",
                        "aplica e salva na hora: " + PanelMaterialNames[i]);
                    check(glass.Visible && made == 1 && BackdropMatches(glass) && accentPalette.Source == windows, "troca sem recriar a janela");
                }
                check(Brush("Muted").Color == state.Muted && state.Muted.R == 0xBF, "texto secundario do tema escuro"); FocusHome("panel-material-1");
                Activate();
                check(state.Muted.R == 0xEB, "texto secundario clareia sobre a cor do tema");
                FocusHome("panel-material-3"); Activate(); check(state.Own && !glass.Visible && saved.PanelMaterial == 4 &&
                    Brush("SurfacePanel").Color.A == 0xFA, "solido volta aos paineis de antes");
                Back(); check(FocusedTag() == "panel-material" && connectionMenu == null && panel == 5, "circulo fecha a lista");
                foreach (string name in new[] { "Contorno com a cor do Windows", "Fundo dos painéis" })
                { var label = FindVisualText(body, name); check(label != null && TextFits(label), "nome inteiro: " + name); }
                panelMaterial = PanelMaterial.Theme; RefreshAccentTheme(); check(glass.Visible && !state.Own, "desfoque de volta");

                // Esfumacado dos Aplicativos abertos nao pinta uma faixa sobre o desfoque.
                SetPanel(0); window.UpdateLayout(); Func<byte[]> fade = delegate {
                    var stops = ((LinearGradientBrush)((Border)openAppsNextEdge.Children[0]).Background).GradientStops;
                    return new[] { stops[0].Color.A, stops[1].Color.A, stops[2].Color.A }; };
                check(fade()[1] == 0 && fade()[2] == 0, "sem faixa sobre o desfoque"); panelMaterial = PanelMaterial.Solid; RefreshAccentTheme();
                check(fade()[1] == 190 && fade()[2] == 255, "faixa de volta no solido"); panelMaterial = PanelMaterial.ThemeDark; RefreshAccentTheme();

                // Faltas: sempre um painel solido legivel, nunca um painel sem fundo.
                transparent = false; WindowsAccentChanged(null, null); PumpMotion(50);
                check(state.Own && !glass.Visible, "transparencia desligada no Windows usa o solido");
                SetPanel(5); FocusHome("panel-material"); Activate(); FocusHome("panel-material-2"); Activate();
                check(FeedbackText().StartsWith("Salvo, mas o desfoque não está disponível", StringComparison.Ordinal) &&
                    FindVisualText(body,
                        "O desfoque não está disponível agora, então a barra usa o fundo sólido. Confira os efeitos de transparência do Windows.") != null,
                        "a falta e explicada"); Back();
                transparent = true; RefreshAccentTheme(); check(glass.Visible && !state.Own, "transparencia de volta");
                shades = null; RefreshAccentTheme(); check(state.Own, "cor do tema ilegivel usa o solido"); panelMaterial = PanelMaterial.Neutral;
                RefreshAccentTheme();
                check(!state.Own && glass.Tint == 0xBE202020, "neutro nao depende do tema"); shades = new[] { dark, darker };
                glass.Trouble = "camuflada pelo shell (2)"; CheckBackdrop();
                check(state.Own && glass.Disposed && backdrop == null, "fundo escondido pelo shell volta ao solido");
                RefreshAccentTheme(); check(made == 1 && state.Own, "nao insiste sozinho"); RetryBackdrop();
                check(made == 2 && !state.Own && glass.Visible, "nova chance ao mudar de modo");
                RetryBackdrop(); check(made == 2, "sem problema, nada a repetir"); breaks = true; backdrop.Dispose(); backdrop = null;
                panelMaterial = PanelMaterial.Theme; RefreshAccentTheme();
                check(state.Own && made == 3 && accentPalette != null, "erro do compositor usa o solido"); Hide(); Show(); PumpMotion(300);
                check(made == 3, "abrir nao repete o erro"); breaks = false;
                ChoosePanelMaterial(PanelMaterial.ThemeDark); check(made == 4 && !state.Own, "escolher de novo tenta outra vez");
                appearanceWrite = delegate { throw new IOException("negado"); }; SetPanel(5); ChoosePanelMaterial(PanelMaterial.Neutral);
                check(appearanceDirty && FeedbackText().StartsWith("O ajuste foi aplicado", StringComparison.Ordinal), "falha ao salvar e dita");
                appearanceWrite = delegate(AppearancePreferenceState s) { saved = s; };

                // Contorno: independente do fundo.
                FocusHome("windows-color"); Activate(); reads = 0; windows = Colors.Red; RefreshAccentTheme();
                check(!accentFollow && saved.OwnColors && accentPalette.Source == AccentPalette.Fallback && reads == 0 && !state.Own &&
                    FeedbackText() == "Salvo. O contorno usa o verde da barra.", "contorno verde, fundo mantido");
                Activate(); check(accentFollow && accentPalette.Source == windows && FeedbackText() == "Salvo. O contorno segue a cor do Windows.",
                    "contorno volta ao Windows");
                Activate(); readable = false; Activate(); check(FeedbackText() == "Salvo, mas a cor do Windows não pôde ser lida agora.",
                    "cor ilegivel e avisada"); readable = true;
                double testWidth = window.Width, testHeight = window.Height; PlaceWindow();
                check(offScreen(), "reposicionar tambem nao traz"); window.Width = testWidth; window.Height = testHeight;
                StopPanelMaterial(); check(glass.Disposed && !backdropTracking, "encerrar solta o fundo");
            }
            finally
            {
                motionTesting = oldTesting; motionSystemOverride = oldSystem; motionReduced = oldReduced; StopMotion();
                StopPanelMaterial(); backdropFactory = null; backdropBlocked = false; transparencyRead = delegate { return true; };
                themeShadesRead = delegate { return null; };
                window.Opacity = 1; connectionMenu = null; panelMaterial = oldMaterial; accentRead = oldRead; accentFollow = oldFollow;
                appearanceWrite = oldWrite;
                appearanceDirty = oldDirty; accentPalette = null; RefreshAccentTheme(); railHidden = hidden; SetSlidingTitleLayout(hidden);
                FitScene(new Size(width, height)); ClearFeedback(); if (!window.IsVisible) Show(); SetPanel(5); Directory.Delete(folder, true);
            }
            check(state.Own && panelLook.Solid, "testes terminam no solido");
            File.WriteAllText(Path.Combine(Output, "fundo-paineis-verificacao.txt"), "OK: " + checks +
                " verificacoes. Tres fundos com desfoque e o solido; fundo sob o painel em todas as " +
                "animacoes, com e sem trilho; escolha na hora e salva; transparencia desligada, cor ilegivel, erro e janela escondida " +
                "usam o solido; textos legiveis com 512 cores.\r\n" +
                "Desfoque substituido; a imagem real foi conferida a parte.\r\n", Encoding.UTF8);
        }
        static TextBlock FindVisualText(DependencyObject root, string text)
        {
            var block = root as TextBlock; if (block != null && block.Text == text) return block;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            { var found = FindVisualText(VisualTreeHelper.GetChild(root, i), text); if (found != null) return found; }
            return null;
        }
        static bool TextFits(TextBlock block)
        {
            var free = new TextBlock { Text = block.Text, FontSize = block.FontSize, FontFamily = block.FontFamily, FontWeight = block.FontWeight };
            free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return block.ActualWidth >= free.DesiredSize.Width - 1;
        }
    }
}
