// Fechar o teclado virtual do Windows quando ele abre sobre um jogo (ADR 0125). Fora de jogos, ele nao e tocado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using XGBP.Desktop;
using XGBP.Games;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // Um jogo que reabre o teclado sem parar nao pode virar um pisca-pisca: depois do limite, a barra desiste por um tempo.
        const int SystemKeyboardCloses = 4, SystemKeyboardWindowMs = 15000, SystemKeyboardPauseMs = 60000;
        ISystemKeyboardWatcher systemKeyboard;
        Func<ISystemKeyboardWatcher> systemKeyboardFactory;
        Action<Action> systemKeyboardPost = null; // null = fila da interface; a resposta do vigia vem de outra thread
        Func<int> systemInputIdle = SystemInputIdleMs; // teclado ou mouse; o Windows nao conta o controle aqui
        readonly List<DateTime> systemKeyboardClosed = new List<DateTime>();
        DateTime systemKeyboardPausedUntil = DateTime.MinValue, controllerEventAt = DateTime.MinValue;
        string systemKeyboardGame, systemKeyboardLogged;
        bool systemKeyboardClosing;

        ISystemKeyboardWatcher NewSystemKeyboardWatcher()
        {
            return new SystemKeyboardWatcher(delegate(bool visible, string where) { Dispatch(delegate { OnSystemKeyboard(visible, where); }); },
                delegate(string text) { WriteLog("teclado do Windows: " + text); });
        }
        // So existe com a opcao ligada e um jogo aberto. Chamado depois de cada leitura dos jogos e ao mudar a opcao.
        void EnsureSystemKeyboard()
        {
            bool want = !disposed && systemKeyboardFactory != null && kbPrefs.CloseWindowsInGames && gamesView != null && gamesView.Activities.Count > 0;
            if (want == (systemKeyboard != null)) return;
            if (want)
            {
                try { systemKeyboard = systemKeyboardFactory(); }
                catch (Exception ex) { systemKeyboardFactory = null; WriteLog("teclado do Windows: vigia indisponivel | " + ex.Message); }
                return;
            }
            systemKeyboard.Dispose(); systemKeyboard = null; systemKeyboardClosing = false; systemKeyboardLogged = null;
            WriteLog("teclado do Windows: vigia desligado");
        }
        GameActivity SystemKeyboardGame(IntPtr front, KeyboardTarget target)
        {
            if (front == IntPtr.Zero || target == null || target.Pid == 0 || gamesView == null) return null;
            var shown = new DesktopWindow { Handle = front, ProcessId = target.Pid, ProcessCreated = target.Created, ExecutablePath = target.Path };
            return gamesView.Activities.Find(a => GameOwnsWindow(a, shown));
        }
        void OnSystemKeyboard(bool visible, string where)
        {
            if (disposed || systemKeyboard == null) return;
            if (!visible)
            {
                if (systemKeyboardLogged != null && !systemKeyboardClosing) WriteLog("teclado do Windows: saiu da tela");
                systemKeyboardLogged = null; return;
            }
            if (systemKeyboardClosing) return;
            DateTime now = controllerNow(); IntPtr front = kbForeground();
            var target = front == IntPtr.Zero ? null : kbDescribe(front); var game = SystemKeyboardGame(front, target);
            string app = target == null ? "nenhum" : target.Path == null ? "pid " + target.Pid : Path.GetFileName(target.Path);
            string decision = game == null ? "nao e jogo" : window.IsVisible ? "barra aberta" :
                now < systemKeyboardPausedUntil && systemKeyboardGame == game.Key ? "em pausa" : "fechar";
            // Uma linha por situacao, para identificar quem abre o teclado; sem titulo de janela e sem texto digitado.
            string line = app + " | " + (game == null ? "sem jogo" : game.Key) + " | " + decision;
            if (line != systemKeyboardLogged)
            {
                systemKeyboardLogged = line; int idle = systemInputIdle();
                WriteLog("teclado do Windows: na tela | " + where + " | na frente: " + line + " | ultima entrada: controle " +
                    (controllerEventAt == DateTime.MinValue ? "nenhuma" : (int)Math.Max(0, (now - controllerEventAt).TotalMilliseconds) + " ms") +
                    "; teclado ou mouse " + idle + " ms");
            }
            if (decision != "fechar") return;
            if (systemKeyboardGame != game.Key) { systemKeyboardGame = game.Key; systemKeyboardClosed.Clear(); systemKeyboardPausedUntil = DateTime.MinValue; }
            systemKeyboardClosed.RemoveAll(t => (now - t).TotalMilliseconds > SystemKeyboardWindowMs);
            if (systemKeyboardClosed.Count >= SystemKeyboardCloses)
            {
                PauseSystemKeyboard(now, "o jogo reabriu " + SystemKeyboardCloses + " vezes",
                    "O jogo insiste em abrir o teclado do Windows. A barra parou de fechá-lo por um minuto.");
                return;
            }
            systemKeyboardClosed.Add(now); systemKeyboardClosing = true;
            var owner = systemKeyboard; string key = game.Key; Action<Action> post = systemKeyboardPost ?? Dispatch;
            owner.Close(delegate(SystemKeyboardClose result) { post(delegate { SystemKeyboardFinished(owner, key, result); }); });
        }
        void SystemKeyboardFinished(ISystemKeyboardWatcher owner, string key, SystemKeyboardClose result)
        {
            if (disposed || systemKeyboard != owner) return;
            systemKeyboardClosing = false; systemKeyboardLogged = null;
            if (result.Closed)
            {
                WriteLog("teclado do Windows: " + (result.Toggles == 0 ? "ja tinha saido" : "fechado pela barra em " + result.Milliseconds + " ms") +
                    " | " + key + " | pedidos=" + result.Toggles);
                return;
            }
            PauseSystemKeyboard(controllerNow(), result.Error, "Não foi possível fechar o teclado do Windows. A barra tenta de novo em um minuto.");
        }
        void PauseSystemKeyboard(DateTime now, string reason, string notice)
        {
            systemKeyboardPausedUntil = now.AddMilliseconds(SystemKeyboardPauseMs); systemKeyboardClosed.Clear();
            WriteLog("teclado do Windows: pausa de " + SystemKeyboardPauseMs / 1000 + " s | " + systemKeyboardGame + " | " + reason);
            Feedback(notice, FeedbackKind.Attention);
        }
        void AddSystemKeyboardSetting()
        {
            var close = ToggleSetting(body, "Fechar teclado do Windows no jogo", kbPrefs.CloseWindowsInGames, "keyboard-windows", ToggleSystemKeyboard);
            close.ToolTip = "Alguns jogos abrem o teclado do Windows ao escolher um campo de texto. A barra o fecha em seguida. Fora dos jogos, nada muda.";
        }
        void ToggleSystemKeyboard()
        {
            var next = kbPrefs.Copy(); next.CloseWindowsInGames = !next.CloseWindowsInGames;
            SaveKeyboardPreferences(next, "keyboard-windows", next.CloseWindowsInGames ? "Salvo. A barra fecha o teclado do Windows quando ele abre num jogo." :
                "Salvo. O teclado do Windows volta a abrir nos jogos.");
            EnsureSystemKeyboard();
        }
        static string SystemKeyboardReport()
        {
            using (var pane = new SystemKeyboardPane())
            {
                bool? visible = pane.Visible();
                return "Teclado do Windows: na tela=" + (visible == null ? "sem leitura" : visible.ToString()) + "; auxiliar=" + (pane.Ready() ?? "responde");
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct LastInputInfo { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInputInfo info);
        static int SystemInputIdleMs()
        {
            var info = new LastInputInfo { Size = 8 };
            return GetLastInputInfo(ref info) ? (int)Math.Min(int.MaxValue, unchecked((uint)Environment.TickCount - info.Tick)) : -1;
        }
    }
}
