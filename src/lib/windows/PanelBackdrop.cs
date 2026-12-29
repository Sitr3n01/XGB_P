// Desfoque do Windows atras dos paineis (ADR 0129): uma janela do compositor, logo abaixo da barra, com o escurecimento da tela e
// o fundo de cada painel. APIs publicas: Windows.UI.Composition e DWMWA_USE_HOSTBACKDROPBRUSH. Nao recebe clique nem foco.
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.UI.Composition;

namespace XGBP.Desktop
{
    // Em pixels, a partir do canto da janela. Largura zero: painel ausente.
    public struct BackdropPanel { public double X, Y, Width, Height, Radius, Line; }

    public interface IPanelBackdrop : IDisposable
    {
        void Paint(uint tint, uint edge, uint dim); // ARGB
        void Show(IntPtr above);
        void Place(IntPtr above);
        void Update(BackdropPanel rail, BackdropPanel panel, double panels, double dim);
        void Hide();
        string Problem(); // nulo: visivel de verdade
    }

    public sealed class PanelBackdrop : IPanelBackdrop
    {
        sealed class Surface : NativeWindow
        {
            public Surface()
            {
                // POPUP; TOPMOST | TRANSPARENT | TOOLWINDOW | NOREDIRECTIONBITMAP | NOACTIVATE
                CreateHandle(new CreateParams { Caption = "XGB_P fundo", Style = unchecked((int)0x80000000),
                    ExStyle = 0x08 | 0x20 | 0x80 | 0x00200000 | 0x08000000 });
            }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } // WM_NCHITTEST: HTTRANSPARENT
                if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // WM_MOUSEACTIVATE: MA_NOACTIVATE
                base.WndProc(ref m);
            }
        }
        sealed class Slot
        {
            public ContainerVisual Box; public SpriteVisual Blur, Tint; public CompositionRoundedRectangleGeometry Shape, Line;
            public ShapeVisual Edge; public CompositionSpriteShape Stroke;
        }
        static IntPtr queue; // o compositor exige uma fila na thread; uma so, enquanto o processo viver
        readonly Surface window = new Surface();
        readonly Compositor compositor;
        readonly CompositionTarget target;
        readonly ContainerVisual root;
        readonly SpriteVisual shade;
        readonly Slot rail, panel;

        public PanelBackdrop()
        {
            if (queue == IntPtr.Zero)
            {
                var options = new QueueOptions { Size = Marshal.SizeOf(typeof(QueueOptions)), Thread = 2 }; // DQTYPE_THREAD_CURRENT
                Check(CreateDispatcherQueueController(options, out queue), "fila do compositor");
            }
            int on = 1; Check(DwmSetWindowAttribute(window.Handle, 17, ref on, 4), "desfoque da janela"); // DWMWA_USE_HOSTBACKDROPBRUSH
            compositor = new Compositor(); IntPtr raw;
            Check(((IDesktopInterop)(object)compositor).CreateDesktopWindowTarget(window.Handle, true, out raw), "alvo do compositor");
            try { target = (CompositionTarget)Marshal.GetObjectForIUnknown(raw); } finally { Marshal.Release(raw); }
            root = compositor.CreateContainerVisual(); root.RelativeSizeAdjustment = Vector2.One; target.Root = root;
            shade = compositor.CreateSpriteVisual(); shade.RelativeSizeAdjustment = Vector2.One; root.Children.InsertAtTop(shade);
            rail = NewSlot(); panel = NewSlot(); shade.Opacity = 0;
        }
        Slot NewSlot()
        {
            var slot = new Slot { Box = compositor.CreateContainerVisual(), Blur = compositor.CreateSpriteVisual(), Tint = compositor.CreateSpriteVisual(),
                Shape = compositor.CreateRoundedRectangleGeometry(), Line = compositor.CreateRoundedRectangleGeometry(),
                    Edge = compositor.CreateShapeVisual() };
            slot.Stroke = compositor.CreateSpriteShape(slot.Line); slot.Edge.Shapes.Add(slot.Stroke);
            slot.Box.Clip = compositor.CreateGeometricClip(slot.Shape); slot.Box.IsVisible = false; slot.Blur.Brush = compositor.CreateHostBackdropBrush();
            slot.Box.Children.InsertAtTop(slot.Blur); slot.Box.Children.InsertAtTop(slot.Tint); slot.Box.Children.InsertAtTop(slot.Edge);
            root.Children.InsertAtTop(slot.Box);
            return slot;
        }
        static Windows.UI.Color Argb(uint c) { return Windows.UI.Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        public void Paint(uint tint, uint edge, uint dim)
        {
            rail.Stroke.StrokeBrush = panel.Stroke.StrokeBrush = compositor.CreateColorBrush(Argb(edge));
            rail.Tint.Brush = panel.Tint.Brush = compositor.CreateColorBrush(Argb(tint)); shade.Brush = compositor.CreateColorBrush(Argb(dim));
        }
        // Cobre a mesma area da barra e fica logo abaixo dela, sem ativar.
        public void Show(IntPtr above)
        {
            Rect area; if (!GetWindowRect(above, out area)) return;
            SetWindowPos(window.Handle, above, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top, 0x0050); // NOACTIVATE | SHOWWINDOW
        }
        public void Place(IntPtr above) { if (IsWindowVisible(window.Handle)) Show(above); }
        public void Hide() { ShowWindow(window.Handle, 0); }
        public void Update(BackdropPanel railBox, BackdropPanel panelBox, double panels, double dim)
        { shade.Opacity = (float)dim; Move(rail, railBox, panels); Move(panel, panelBox, panels); }
        static void Move(Slot slot, BackdropPanel box, double opacity)
        {
            bool visible = box.Width >= 1 && box.Height >= 1 && opacity > 0;
            if (slot.Box.IsVisible != visible) slot.Box.IsVisible = visible;
            if (!visible) return;
            var size = new Vector2((float)box.Width, (float)box.Height);
            slot.Box.Offset = new Vector3((float)box.X, (float)box.Y, 0); slot.Box.Size = slot.Blur.Size = slot.Tint.Size = slot.Shape.Size = size;
            slot.Shape.CornerRadius = new Vector2((float)box.Radius); slot.Box.Opacity = (float)opacity;
            // Borda por dentro, da espessura de um DIP.
            float line = (float)Math.Max(1, box.Line); slot.Edge.Size = size; slot.Stroke.StrokeThickness = line; slot.Line.Offset = new Vector2(line / 2);
            slot.Line.Size = new Vector2(Math.Max(0, size.X - line), Math.Max(0, size.Y - line));
            slot.Line.CornerRadius = new Vector2(Math.Max(0, (float)box.Radius - line / 2));
        }
        // Se o shell esconder esta janela, os paineis ficariam sem fundo: quem chama volta ao solido.
        public string Problem()
        {
            uint cloak; if (!IsWindowVisible(window.Handle)) return "janela oculta";
            return DwmGetWindowAttribute(window.Handle, 14, out cloak, 4) == 0 && cloak != 0 ? "camuflada pelo shell (" + cloak + ")" : null;
        }
        public void Dispose() { target.Root = null; compositor.Dispose(); window.DestroyHandle(); }
        static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " (0x" + hr.ToString("X8") + ")"); }

        [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDesktopInterop { [PreserveSig] int CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost,
            out IntPtr target); }
        [StructLayout(LayoutKind.Sequential)] struct QueueOptions { public int Size, Thread, Apartment; }
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out uint value, int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
