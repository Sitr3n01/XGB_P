// Fundo dos paineis (ADR 0129): liga o desfoque do Windows a barra, acompanha as animacoes e volta ao solido quando ele falta.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.UI.ViewManagement;
using XGBP.Desktop;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        static readonly string[] PanelMaterialNames = { "Acrílico neutro", "Cor do tema", "Cor do tema escura", "Sólido" };
        PanelMaterial panelMaterial = PanelMaterial.ThemeDark;
        PanelLook panelLook = PanelLook.Own;
        // Nulo na verificacao: paineis solidos e nenhuma janela extra. A inspecao manual usa o de verdade.
        Func<IPanelBackdrop> backdropFactory;
        Func<bool> transparencyRead = delegate { return true; };
        Func<Color[]> themeShadesRead = delegate { return null; }; // dois tons escuros da cor de destaque
        IPanelBackdrop backdrop;
        readonly DispatcherTimer backdropCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
        bool backdropTracking, backdropReady, backdropBlocked;
        int backdropFrames;
        string backdropLast;

        void StartPanelMaterial()
        {
            if (verify && !InspectionWindow) return;
            backdropFactory = delegate { return new PanelBackdrop(); };
            transparencyRead = delegate { return (accentSettings ?? new UISettings()).AdvancedEffectsEnabled; };
            themeShadesRead = delegate {
                var settings = accentSettings ?? new UISettings(); var a = settings.GetColorValue(UIColorType.AccentDark2);
                var b = settings.GetColorValue(UIColorType.AccentDark3); return new[] { Color.FromRgb(a.R, a.G, a.B), Color.FromRgb(b.R, b.G, b.B) };
            };
        }
        // Depois da janela pronta: a primeira abertura nao espera o compositor.
        void ConnectPanelMaterial()
        {
            window.IsVisibleChanged += delegate { if (window.IsVisible) ShowBackdrop(); else HideBackdrop(); };
            window.LayoutUpdated += delegate { SyncBackdrop(); };
            backdropCheck.Tick += delegate { CheckBackdrop(); };
            if (backdropFactory != null) QueueUi(delegate { RefreshAccentTheme(); }, DispatcherPriority.Background);
        }
        // Devolve true quando as cores mudaram. Qualquer falta (transparencia desligada, erro, cor ilegivel) cai no solido.
        bool RefreshPanelLook()
        {
            var next = PanelLook.Own;
            if (panelMaterial != PanelMaterial.Solid && backdropFactory != null && !backdropBlocked && handle != IntPtr.Zero)
                try
                {
                    if (transparencyRead())
                    {
                        var shades = panelMaterial == PanelMaterial.Neutral ? null : themeShadesRead();
                        if (panelMaterial == PanelMaterial.Neutral || shades != null)
                        {
                            if (backdrop == null) backdrop = backdropFactory();
                            next = PanelLook.Create(panelMaterial, shades == null ? Colors.Black : shades[0], shades == null ? Colors.Black : shades[1]);
                        }
                    }
                }
                catch (Exception ex) { next = PanelLook.Own; BlockBackdrop(ex.Message); }
            if (next.Same(panelLook)) return false;
            panelLook = next; ((AccentState)window.FindResource("AccentState")).Use(next);
            if (next.Solid) { if (backdrop != null) backdrop.Hide(); }
            else
            {
                var t = next.Tint; backdrop.Paint((uint)(t.A << 24 | t.R << 16 | t.G << 8 | t.B), AccentState.GlassEdge, AccentState.OwnDim);
                if (window.IsVisible) ShowBackdrop();
            }
            FadeOpenAppsEdges(); WriteLog("paineis: fundo " + next.Material + (next.Material == panelMaterial ? "" : " no lugar de " + panelMaterial));
            return true;
        }
        void BlockBackdrop(string reason)
        { backdropBlocked = true; DisposeBackdrop(); WriteLog("paineis: desfoque indisponivel; usando o fundo solido | " + reason); }
        // Uma causa passageira (modo Xbox, driver) merece nova chance quando o modo ou a opcao muda.
        void RetryBackdrop() { if (!backdropBlocked) return; backdropBlocked = false; RefreshAccentTheme(); }
        void DisposeBackdrop()
        {
            var old = backdrop; backdrop = null; if (old == null) return;
            try { old.Dispose(); } catch (Exception ex) { WriteLog("paineis: falha ao soltar o desfoque | " + ex.Message); }
        }
        void StopPanelMaterial() { backdropCheck.Stop(); StopTrackingBackdrop(); DisposeBackdrop(); }

        // Antes de mostrar a janela: sem isto, o primeiro quadro traria os textos ja no lugar e ainda sem fundo.
        void PrepareBackdropOpening() { if (!panelLook.Solid && (!verify || motionTesting)) MotionPart("Sidebar").SetCurrentValue(UIElement.OpacityProperty,
            0.0); }
        // Distancia da entrada e da saida: longa no solido, curta (so o conteudo) sobre o desfoque.
        double OpeningTravel(FrameworkElement sidebar) { return panelLook.Solid ? -(sceneEdge + sidebar.ActualWidth) : -24; }
        double ClosingTravel { get { return panelLook.Solid ? -48 : -24; } }
        void ShowBackdrop()
        {
            if (backdrop == null || panelLook.Solid) return;
            backdropLast = null; backdropReady = false; backdropFrames = 0; backdrop.Update(new BackdropPanel(), new BackdropPanel(), 0, 0);
                backdrop.Show(handle);
            TrackBackdrop(); backdropCheck.Stop(); backdropCheck.Start();
        }
        void HideBackdrop() { StopTrackingBackdrop(); backdropCheck.Stop(); if (backdrop != null) backdrop.Hide(); }
        // A barra troca de posicao na pilha ao receber a frente; o fundo vai logo abaixo dela.
        void PlaceBackdrop() { if (backdrop != null && !panelLook.Solid && window.IsVisible) backdrop.Place(handle); }
        void CheckBackdrop()
        {
            backdropCheck.Stop(); if (backdrop == null || panelLook.Solid || !window.IsVisible) return;
            string problem = backdrop.Problem(); if (problem == null) return;
            BlockBackdrop(problem); RefreshAccentTheme();
        }
        // Quadro a quadro so durante uma animacao; parado, o layout avisa quando algo muda.
        void TrackBackdrop()
        {
            if (backdropTracking || backdrop == null || panelLook.Solid) return;
            backdropTracking = true; CompositionTarget.Rendering += BackdropFrame;
        }
        void StopTrackingBackdrop() { if (!backdropTracking) return; backdropTracking = false; CompositionTarget.Rendering -= BackdropFrame; }
        void BackdropFrame(object sender, EventArgs args)
        {
            PaceMotion(args);
            // O evento vem antes de cada desenho: no segundo, o primeiro quadro da barra ja existe, e o fundo nao aparece sem o conteudo.
            if (++backdropFrames > 1) backdropReady = true;
            SyncBackdrop();
            if (!heightPresenting && motionClocks.Count == 0) StopTrackingBackdrop();
        }
        void SyncBackdrop()
        {
            if (backdrop == null || panelLook.Solid || !backdropReady || !window.IsVisible) return;
            var source = PresentationSource.FromVisual(window); if (source == null || source.CompositionTarget == null) return;
            var sidebar = MotionPart("Sidebar"); var device = source.CompositionTarget.TransformToDevice; var place = sidebar.TransformToAncestor(window);
            // O fundo fica no lugar enquanto o conteudo desliza: sao duas janelas, e um deslize longo mostraria a diferenca de tempo entre elas.
            double slide = MotionTranslation(sidebar).X;
            double height = heightPresenting ? HeightSurface.Value : sidebar.ActualHeight, top = (sidebar.ActualHeight - height) / 2;
            Func<string, BackdropPanel> box = delegate(string name) {
                var part = MotionPart(name); if (part.Visibility != Visibility.Visible) return new BackdropPanel();
                var area = Rect.Transform(place.TransformBounds(new Rect(VisualTreeHelper.GetOffset(part).X - slide, top, part.ActualWidth, Math.Max(0,
                    height))),
                    device);
                return new BackdropPanel { X = area.X, Y = area.Y, Width = area.Width, Height = area.Height,
                    Radius = ((Border)part).CornerRadius.TopLeft * area.Width / Math.Max(1, part.ActualWidth), Line = area.Width / Math.Max(1,
                        part.ActualWidth) };
            };
            var rail = box("RailFrame"); var panelBox = box("PanelFrame"); double shown = window.Opacity * sidebar.Opacity;
            string key = rail.Width + "|" + panelBox.X + "|" + panelBox.Y + "|" + panelBox.Width + "|" + panelBox.Height + "|" + shown + "|" + window.Opacity;
            if (key == backdropLast) return;
            backdropLast = key;
            try { backdrop.Update(rail, panelBox, shown, window.Opacity); }
            catch (Exception ex) { BlockBackdrop(ex.Message); Dispatch(RefreshAccentTheme); }
        }
        // O esfumacado dos Aplicativos abertos cobre com a cor do painel; sobre o desfoque nao ha cor unica, e a mascara da faixa basta.
        void FadeOpenAppsEdges()
        {
            var color = Brush("SurfacePanel").Color; byte[] alpha = { 0, 190, 255 };
            foreach (var edge in new[] { openAppsPreviousEdge, openAppsNextEdge })
            {
                if (edge == null) continue;
                var stops = ((LinearGradientBrush)((Border)edge.Children[0]).Background).GradientStops;
                for (int i = 0; i < alpha.Length; i++) stops[i].Color = Color.FromArgb(panelLook.Solid ? alpha[i] : (byte)0, color.R, color.G, color.B);
            }
        }

        void AddPanelMaterialSetting()
        {
            int current = (int)panelMaterial - 1; bool open = connectionMenu == "panel-material";
            bool missing = panelMaterial != PanelMaterial.Solid && backdropFactory != null && panelLook.Solid;
            ConnectionButton(body, "Fundo dos painéis", PanelMaterialNames[current] + (open ? "   ▴" : "   ▾"), "panel-material", delegate {
                connectionMenu = open ? null : "panel-material"; connectionConfirm = null;
                RebuildSettings(open ? "panel-material" : "panel-material-" + ((int)panelMaterial - 1)); ActionSound(open ? "voltar" : "lista");
            }).ToolTip = "O que aparece atrás dos painéis: o que está na tela, desfocado pelo Windows, ou uma cor sólida.";
            if (!open) return;
            var box = MenuBox();
            for (int i = 0; i < PanelMaterialNames.Length; i++)
            {
                int index = i; // a lista fica aberta para comparar; circulo fecha
                ConnectionButton(box, PanelMaterialNames[i], i == current ? "✓" : "", "panel-material-" + i, delegate {
                    ChoosePanelMaterial((PanelMaterial)(index + 1)); });
            }
            if (missing) ConnectionQuestion(box,
                "O desfoque não está disponível agora, então a barra usa o fundo sólido. Confira os efeitos de transparência do Windows.");
        }
        void ChoosePanelMaterial(PanelMaterial next)
        {
            panelMaterial = next; backdropBlocked = false; RefreshAccentTheme();
            appearanceDirty = true; FlushAppearancePreferences(); RebuildSettings("panel-material-" + ((int)next - 1));
            if (appearanceDirty) return; // o aviso de que nao salvou ja esta na tela
            if (next != PanelMaterial.Solid && backdropFactory != null && panelLook.Solid)
                Feedback("Salvo, mas o desfoque não está disponível agora. A barra usa o fundo sólido.", FeedbackKind.Attention);
            else Feedback("Salvo. Fundo: " + PanelMaterialNames[(int)next - 1] + ".");
        }
        void AddAccentSetting()
        {
            ToggleSetting(body, "Contorno com a cor do Windows", accentFollow, "windows-color", ToggleAccentFollow).ToolTip =
                "O contorno e os destaques usam a cor do tema do Windows. Desligado, a barra usa o verde próprio.";
        }
        void ToggleAccentFollow()
        {
            accentFollow = !accentFollow; RefreshAccentTheme();
            appearanceDirty = true; FlushAppearancePreferences(); RebuildSettings("windows-color");
            WriteLog("aparencia: contorno com a cor do Windows " + (accentFollow ? "ligado" : "desligado"));
            if (appearanceDirty) return;
            if (accentFollow && accentReadFailed) Feedback("Salvo, mas a cor do Windows não pôde ser lida agora.", FeedbackKind.Attention);
            else Feedback(accentFollow ? "Salvo. O contorno segue a cor do Windows." : "Salvo. O contorno usa o verde da barra.");
        }
    }
}
