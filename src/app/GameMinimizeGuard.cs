// Desktop: alguns jogos se minimizam ao perder o foco para a barra, e o Windows entrega a frente ao programa de tras.
// A barra retoma a frente e traz o jogo de volta para tras dela, sem ativa-lo (ADR 0126).
using System;
using System.IO;
using System.Windows.Threading;
using XGBP.Desktop;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // So logo depois de abrir: passado esse tempo, o que mudar foi escolha do usuario.
        const int GameGuardMs = 1000, GameGuardRetryMs = 150, GameGuardReturns = 3, GameGuardTakes = 4;
        readonly DispatcherTimer gameGuardTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(15) };
        Func<DesktopWindow, IntPtr, string> behindProblem = DesktopWindows.BehindProblem;
        Func<DesktopWindow, IntPtr, bool> showBehind = DesktopWindows.ShowBehind;
        DesktopWindow gameGuard;
        DateTime gameGuardSince, gameGuardReturnAt, gameGuardSettled;
        int gameGuardReturnCount, gameGuardTakeCount;
        bool gameGuardMinimized;
        string gameGuardAsked; // ultimo problema pedido: so a repeticao do mesmo espera o jogo atender
        IntPtr gameGuardHeir; // recebeu a frente porque o jogo se minimizou, sem o usuario escolher

        void StartGameGuard()
        {
            StopGameGuard("reabertura"); gameGuardHeir = IntPtr.Zero;
            // No modo Xbox nenhum jogo se minimizou nas aberturas registradas; nada muda la.
            if (activationMode != false || !window.IsVisible || previousWindow == null || previousWindow.Window.Minimized) return;
            gameGuard = previousWindow.Window; gameGuardSince = controllerNow();
            gameGuardReturnAt = gameGuardSettled = DateTime.MinValue;
            gameGuardReturnCount = gameGuardTakeCount = 0; gameGuardMinimized = false; gameGuardAsked = null;
            GuardGame(); // o jogo costuma se minimizar durante o proprio pedido de foco
            if (gameGuard != null && !verify) gameGuardTimer.Start();
        }
        void GuardGame()
        {
            var game = gameGuard;
            if (game == null) { gameGuardTimer.Stop(); return; }
            try
            {
                // Fechar, trocar de app, pausar ou mudar de modo encerram: nesses casos a janela muda de proposito.
                if (disposed || !window.IsVisible || motionClosing || switchingApp != null || gameBusy != null || activationMode != false ||
                    previousWindow == null || previousWindow.Window != game) { StopGameGuard("interrompida"); return; }
                DateTime now = controllerNow();
                string problem = behindProblem(game, handle); IntPtr front = foregroundRead();
                if (problem == "ausente") { StopGameGuard("janela encerrada"); return; }
                if (problem == "minimizada" && !gameGuardMinimized)
                {
                    gameGuardMinimized = true;
                    WriteLog("foco: o jogo se minimizou ao abrir a barra | hwnd=" + game.Handle.ToInt64() + "; a frente foi para " + GuardFrontName(front));
                }
                if (gameGuardMinimized && problem != null && gameGuardReturnCount < GameGuardReturns &&
                    (problem != gameGuardAsked || (now - gameGuardReturnAt).TotalMilliseconds >= GameGuardRetryMs))
                {
                    gameGuardReturnCount++; gameGuardReturnAt = now; gameGuardAsked = problem; showBehind(game, handle);
                }
                // Sem o jogo ter se minimizado, outra janela na frente e escolha do usuario. Frente vazia nao e de ninguem.
                if (front != handle && (gameGuardMinimized || front == IntPtr.Zero))
                {
                    if (front != IntPtr.Zero && front != game.Handle) gameGuardHeir = front;
                    if (gameGuardTakeCount < GameGuardTakes)
                    {
                        gameGuardTakeCount++; foregroundSinceOpen = false;
                        TakeBarForeground(gameGuardMinimized ? "jogo minimizado" : "frente vazia"); front = foregroundRead();
                    }
                }
                if (front == handle) gameGuardHeir = IntPtr.Zero;
                if (behindProblem(game, handle) != null || front != handle) gameGuardSettled = DateTime.MinValue;
                else if (gameGuardSettled == DateTime.MinValue) gameGuardSettled = now;
                if ((now - gameGuardSince).TotalMilliseconds >= GameGuardMs) StopGameGuard("fim da conferencia");
            }
            catch (Exception ex) { WriteLog("foco: conferencia do jogo falhou | " + ex.Message); StopGameGuard("erro"); }
        }
        void StopGameGuard(string reason)
        {
            gameGuardTimer.Stop();
            if (gameGuard == null) return;
            gameGuard = null;
            if (!gameGuardMinimized && gameGuardTakeCount == 0) return;
            WriteLog("foco: jogo atras da barra | " + (gameGuardSettled == DateTime.MinValue ? "nao ficou em ordem" :
                "em ordem em " + (int)(gameGuardSettled - gameGuardSince).TotalMilliseconds + " ms") + " | " + reason +
                "; minimizou=" + gameGuardMinimized + "; voltas=" + gameGuardReturnCount + "; focos=" + gameGuardTakeCount);
        }
        // Fechar com a frente ainda no programa que a herdou: a barra a retoma antes, senao o jogo ficava minimizado.
        void ReclaimFromHeir(bool restore)
        {
            StopGameGuard("fechamento");
            IntPtr heir = gameGuardHeir; gameGuardHeir = IntPtr.Zero;
            if (restore && previousWindow != null && heir != IntPtr.Zero && foregroundRead() == heir) TakeBarForeground("fechamento; frente herdada");
        }
        // Nome do executavel, sem titulo de janela.
        string GuardFrontName(IntPtr front)
        {
            if (front == IntPtr.Zero) return "ninguem";
            if (front == handle) return "a barra";
            var seen = observeWindow(front);
            return seen == null || string.IsNullOrEmpty(seen.Window.ExecutablePath) ? "hwnd " + front.ToInt64() : Path.GetFileName(seen.Window.ExecutablePath);
        }
    }
}
