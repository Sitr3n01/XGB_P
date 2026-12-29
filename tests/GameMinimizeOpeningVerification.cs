// ADR 0126 pela abertura e pelo fechamento reais da barra, com foco e janelas substituidos.
using System;
using System.IO;
using System.Text;
using XGBP.Desktop;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        void VerifyGameMinimize()
        {
            int rules = VerifyGameGuardRules(), native = VerifyGameGuardNative(), checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Jogo minimizado, abertura: " + why); };
            var game = new WindowObservation { Window = new DesktopWindow { Handle = new IntPtr(100), ProcessId = 10, ProcessCreated = 1,
                ClassName = "jogo", Title = "Jogo" } };
            var gone = new WindowObservation { Window = new DesktopWindow { Handle = new IntPtr(100), ProcessId = 10, ProcessCreated = 1,
                ClassName = "jogo", Title = "Jogo", Minimized = true } };
            IntPtr heir = new IntPtr(200), front = game.Window.Handle; bool minimized = false, mode = false, selfMinimizes = true;
            int denied = 0, returns = 0, focused = 0, restored = 0;
            var oldRead = activationRead; var oldPreferences = launchPreferences; var oldObserver = activationObserver;
            var oldSubscription = activationSubscription;
            try
            {
                Hide(); ConfigureWindowFocusVerification(); activationStarted = false; activationSubscription = null; activationObserver = null;
                activationRead = delegate { return mode; }; launchPreferences = new LaunchPreferenceState { DesktopWinG = true };
                foregroundRead = delegate { return front; }; previousIsApp = delegate { return true; };
                observeWindow = delegate(IntPtr hwnd) { return hwnd != game.Window.Handle ? null : minimized ? gone : game; };
                behindProblem = delegate { return minimized ? "minimizada" : null; };
                showBehind = delegate { returns++; minimized = false; return true; };
                // Jogo que perde o foco, minimiza-se no mesmo instante e o Windows ativa o programa de tras.
                takeForeground = delegate {
                    if (front == game.Window.Handle && selfMinimizes) { minimized = true; front = heir; return "perdido em seguida"; }
                    if (denied > 0) { denied--; return "negado"; }
                    front = handle; return "concedido";
                };
                returnWindowFocus = delegate(DesktopWindow item) { check(item == game.Window && front == handle,
                    "devolve ao jogo com a barra na frente"); focused++; front = item.Handle; return true; };
                restoreWindowFocus = delegate(DesktopWindow item) { check(item == game.Window && front == handle,
                    "restaura com a barra na frente"); restored++; minimized = false; front = item.Handle; return true; };

                RequestActivation("Win+G");
                check(window.IsVisible && front == handle && !minimized && returns == 1, "Win+G: a barra abre com o foco e o jogo continua atras");
                check(previousWindow == game, "o destino do retorno continua o jogo");
                Hide(true); check(focused == 1 && restored == 0 && front == game.Window.Handle && !minimized, "fechar devolve o foco ao jogo, sem restaurar");
                check(gameGuard == null, "fechar encerra a conferencia");

                returns = 0; selfMinimizes = false; RequestActivation("Win+G"); Hide(true);
                check(returns == 0 && focused == 2, "jogo que nao se minimiza abre e fecha como antes"); selfMinimizes = true;

                // A barra nao conseguiu a frente; o jogo ficava minimizado depois de fechar.
                returns = 0; denied = GameGuardTakes; showBehind = delegate { returns++; return true; }; RequestActivation("PS");
                for (int i = 0; i < 8; i++) GuardGame();
                check(front == heir && minimized && gameGuardHeir == heir, "frente ainda com quem a herdou"); denied = 0;
                Hide(true); check(restored == 1 && !minimized && front == game.Window.Handle, "fechar restaura o jogo mesmo assim");

                mode = true; ActivationAllowed(); returns = 0; front = game.Window.Handle; RequestActivation("PS");
                check(window.IsVisible && returns == 0 && minimized && front == heir, "modo Xbox segue como antes"); Hide();
            }
            finally
            {
                Hide(); StopGameGuard("teste"); gameGuardHeir = IntPtr.Zero; activationRead = oldRead; launchPreferences = oldPreferences;
                activationObserver = oldObserver; activationSubscription = oldSubscription; activationStarted = false; ActivationAllowed();
                ConfigureSteamVerification();
            }
            File.WriteAllText(Path.Combine(Output, "jogo-minimizado-verificacao.txt"), "OK: " + (rules + native + checks) + " verificacoes (" +
                rules + " da regra, " + native +
                " nativas em janelas proprias, " + checks + " pela abertura e fechamento). Jogo que se minimiza ao perder o foco " +
                "volta para tras da barra sem ser ativado; " +
                "a barra retoma a frente herdada por outro programa; limites, escolha do usuario, pausa, troca de app e modo Xbox preservados.\r\n" +
                "Foco, jogo e outros programas substituidos; o comportamento de um jogo real nao e reproduzido aqui.\r\n", Encoding.UTF8);
        }
    }
}
