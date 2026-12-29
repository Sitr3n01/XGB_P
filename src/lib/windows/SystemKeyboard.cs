// Teclado virtual do proprio Windows (ADR 0125): saber se esta na tela e alterna-lo. Nada e injetado e nenhum processo e encerrado.
// Regra de quem o abre: docs/referencia/teclado-do-windows-nos-jogos-2026-12-28.md.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace XGBP.Desktop
{
    public sealed class SystemKeyboardClose
    {
        public bool Closed;       // fora da tela na ultima leitura
        public int Toggles;       // 0 = ja tinha saido sozinho
        public int Milliseconds;  // do primeiro pedido ate sair da tela
        public string Error;
    }

    public static class SystemKeyboard
    {
        public const int PollMs = 30, SettleMs = 700, Tries = 2;

        // O Windows so oferece "alternar": com o teclado fora da tela, ele abriria. Por isso cada pedido exige uma leitura
        // positiva feita na hora, e uma leitura indisponivel nunca vira pedido.
        public static SystemKeyboardClose Close(Func<bool?> visible, Func<string> toggle, Action<int> wait)
        {
            var result = new SystemKeyboardClose();
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                bool? now = visible();
                if (now == null) { result.Error = "leitura do teclado indisponivel"; return result; }
                if (now == false) { result.Closed = true; return result; }
                result.Toggles++;
                result.Error = toggle();
                if (result.Error != null) return result;
                for (int elapsed = 0; elapsed < SettleMs; elapsed += PollMs)
                {
                    wait(PollMs); result.Milliseconds += PollMs;
                    if (visible() == false) { result.Closed = true; return result; }
                }
            }
            result.Error = "o teclado continuou na tela";
            return result;
        }
    }

    // Leitura e pedido reais. As interfaces COM ficam presas a thread que criou o objeto.
    public sealed class SystemKeyboardPane : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct PaneRect { public int Left, Top, Right, Bottom; }
        [ComImport, Guid("5752238B-24F0-495A-82F1-2FD593056796"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFrameworkInputPane
        {
            [PreserveSig] int Advise(IntPtr window, IntPtr handler, out int cookie);
            [PreserveSig] int AdviseWithHWND(IntPtr hwnd, IntPtr handler, out int cookie);
            [PreserveSig] int Unadvise(int cookie);
            [PreserveSig] int Location(out PaneRect rect);
        }
        [ComImport, Guid("37C994E7-432B-4834-A2F7-DCE1F13B834B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITipInvocation { [PreserveSig] int Toggle(IntPtr window); }
        static readonly Guid PaneClass = new Guid("D5120AA3-46BA-44C5-822D-CA8092C1FC72"), TipClass = new Guid("4CE576FA-83DC-4F88-951C-9D0782B4E376");
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        IFrameworkInputPane pane;
        public string Where = "";

        // null = o Windows nao respondeu; o objeto e recriado na proxima leitura (por exemplo, depois de o Explorer reiniciar).
        public bool? Visible()
        {
            try
            {
                if (pane == null) pane = (IFrameworkInputPane)Activator.CreateInstance(Type.GetTypeFromCLSID(PaneClass, true));
                PaneRect r;
                if (pane.Location(out r) != 0) { Dispose(); return null; }
                int width = r.Right - r.Left, height = r.Bottom - r.Top;
                if (width <= 0 || height <= 0) return false;
                Where = r.Left + "," + r.Top + " " + width + "x" + height;
                return true;
            }
            catch (COMException) { Dispose(); return null; }
            catch (InvalidCastException) { Dispose(); return null; }
        }
        public string Toggle() { return WithTip(delegate(ITipInvocation tip) { return tip.Toggle(GetDesktopWindow()); }); }
        // So cria e solta o objeto: diz se o auxiliar do Windows atende este processo, sem alternar nada.
        public string Ready() { return WithTip(delegate { return 0; }); }
        static string WithTip(Func<ITipInvocation, int> use)
        {
            object tip = null;
            try
            {
                tip = Activator.CreateInstance(Type.GetTypeFromCLSID(TipClass, true));
                int hr = use((ITipInvocation)tip);
                return hr >= 0 ? null : "0x" + hr.ToString("X8");
            }
            catch (COMException ex) { return "0x" + ex.ErrorCode.ToString("X8"); }
            catch (InvalidCastException) { return "interface recusada"; }
            finally { if (tip != null) Marshal.ReleaseComObject(tip); }
        }
        public void Dispose() { if (pane != null) { Marshal.ReleaseComObject(pane); pane = null; } }
    }

    public interface ISystemKeyboardWatcher : IDisposable
    {
        void Close(Action<SystemKeyboardClose> done);
    }

    // Thread propria: a leitura custa cerca de 50 us, mas atravessa processos e nao pode prender a interface.
    public sealed class SystemKeyboardWatcher : ISystemKeyboardWatcher
    {
        const int WatchMs = 60, RepeatMs = 480;
        readonly Action<bool, string> seen;
        readonly Action<string> log;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object gate = new object();
        Action<SystemKeyboardClose> pending;
        volatile bool stopped;

        public SystemKeyboardWatcher(Action<bool, string> seen, Action<string> log)
        {
            this.seen = seen; this.log = log;
            var thread = new Thread(Run) { IsBackground = true, Name = "XGBP teclado do Windows" };
            thread.SetApartmentState(ApartmentState.STA); thread.Start();
        }
        public void Close(Action<SystemKeyboardClose> done) { lock (gate) pending = done; wake.Set(); }
        void Run()
        {
            using (var pane = new SystemKeyboardPane())
            {
                string ready = pane.Ready();
                log("vigia ligado | auxiliar do Windows: " + (ready ?? "responde"));
                bool? last = false; int since = 0;
                while (!stopped)
                {
                    try
                    {
                        Action<SystemKeyboardClose> done;
                        lock (gate) { done = pending; pending = null; }
                        if (done != null) done(SystemKeyboard.Close(pane.Visible, pane.Toggle, Thread.Sleep));
                        bool? now = pane.Visible();
                        since += WatchMs;
                        // Com o teclado na tela, repetir: o jogo pode vir para a frente depois dele.
                        if (now != last || now == true && since >= RepeatMs)
                        {
                            if (now == null) log("leitura indisponivel"); else seen(now.Value, pane.Where);
                            last = now; since = 0;
                        }
                    }
                    catch (Exception ex) { log("vigia: " + ex.Message); wake.WaitOne(1000); }
                    wake.WaitOne(WatchMs);
                }
            }
        }
        public void Dispose() { stopped = true; wake.Set(); }
    }
}
