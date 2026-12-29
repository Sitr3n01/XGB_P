// Jogo que se minimiza ao perder o foco: volta para tras da barra sem ser ativado (ADR 0126).
// Muda so a ordem e o estado minimizado que a propria abertura da barra causou; nunca tamanho, posicao ou estilo.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XGBP.Desktop
{
    public static partial class DesktopWindows
    {
        const uint BehindFlags = 0x4013; // ASYNCWINDOWPOS | NOACTIVATE | NOMOVE | NOSIZE: um jogo travado nao prende a barra

        // null = o jogo esta visivel, logo atras das janelas fixas no topo, com a barra acima dele.
        public static string BehindProblem(DesktopWindow item, IntPtr own)
        {
            if (item == null || item.ProcessCreated == 0 || !Belongs(item) || !IsWindowVisible(item.Handle)) return "ausente";
            if (IsIconic(item.Handle)) return "minimizada";
            bool barAbove = false;
            foreach (IntPtr above in WindowOrder())
            {
                if (above == item.Handle) return barAbove ? null : "acima da barra";
                if (above == own) barAbove = true;
                else if (!Topmost(above) && CoversOther(above, item.ProcessId)) return "coberta";
            }
            return "ausente";
        }
        // Um pedido por chamada; o jogo atende na thread dele. A ordem vai primeiro, com ele ainda minimizado: assim ja
        // reaparece na frente do programa que o Windows tinha ativado. HWND_TOP nao serve: sem ativar, o Windows o ignora.
        public static bool ShowBehind(DesktopWindow item, IntPtr own)
        {
            string problem = BehindProblem(item, own);
            if (problem == null) return true;
            if (problem == "ausente") return false;
            if (problem == "acima da barra") return BringWindowToTop(own);
            bool placed = PlaceUnder(item.Handle, own);
            return problem == "minimizada" ? ShowWindowAsync(item.Handle, 4) : placed; // SW_SHOWNOACTIVATE
        }
        internal static bool PlaceUnder(IntPtr target, IntPtr own) { return PlaceUnder(target, own, LastTopmost(own)); }
        // O Windows recusa como referencia uma janela de programa elevado (erro 5) ou ja fechada (1400); a barra e sempre aceita.
        internal static bool PlaceUnder(IntPtr target, IntPtr own, IntPtr last) { return PlaceAfter(target, last) || PlaceAfter(target, own); }
        // So a ordem: BehindFlags ignora os zeros de posicao e tamanho. Se outra janela fixa entrar logo abaixo entre a leitura e
        // o pedido, o Windows fixaria o jogo no topo tambem, e ele ficaria assim; HWND_NOTOPMOST desfaz e nao muda uma janela comum.
        internal static bool PlaceAfter(IntPtr target, IntPtr after)
        {
            bool wasTopmost = Topmost(target), placed = PlaceBehind(target, after, 0, 0, 0, 0, BehindFlags);
            if (!wasTopmost) PlaceBehind(target, new IntPtr(-2), 0, 0, 0, 0, BehindFlags);
            return placed;
        }
        // Da barra para baixo, a ultima janela fixa no topo. Entrar depois dela mantem o jogo como janela comum.
        static IntPtr LastTopmost(IntPtr own)
        {
            IntPtr last = IntPtr.Zero; bool below = false;
            foreach (IntPtr window in WindowOrder())
            {
                if (window == own) below = true;
                if (!below) continue;
                if (!Topmost(window)) break;
                last = window;
            }
            return last;
        }
        // De cima para baixo, numa leitura so: percorrer com GetWindow pode nao terminar se a ordem mudar no meio.
        static List<IntPtr> WindowOrder()
        {
            var order = new List<IntPtr>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr unused) { order.Add(hwnd); return true; }, IntPtr.Zero);
            return order;
        }
        static bool Topmost(IntPtr hwnd) { return (GetWindowLongPtr(hwnd, -20).ToInt64() & 0x8) != 0; }
        static bool CoversOther(IntPtr hwnd, uint process)
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
            uint pid, cloak; GetWindowThreadProcessId(hwnd, out pid);
            if (pid == process) return false; // janela auxiliar do proprio jogo
            if (DwmGetWindowAttribute(hwnd, 14, out cloak, 4) == 0 && cloak != 0) return false;
            WindowRect rect;
            return GetWindowRect(hwnd, out rect) && rect.Right > rect.Left && rect.Bottom > rect.Top;
        }
        [DllImport("user32.dll", EntryPoint = "SetWindowPos")]
        static extern bool PlaceBehind(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
