// Jogo que se minimiza ao perder o foco (ADR 0126): regra com substitutos e operacoes nativas em janelas proprias.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using XGBP.Desktop;
using Forms = System.Windows.Forms;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        int VerifyGameGuardRules()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Jogo minimizado: " + why); };
            var game = new WindowObservation { Window = new DesktopWindow { Handle = new IntPtr(100), ProcessId = 10, ProcessCreated = 1,
                ClassName = "jogo" } };
            IntPtr heir = new IntPtr(200), chosen = new IntPtr(300), front = IntPtr.Zero; string problem = null;
            int returns = 0, takes = 0; bool comesBack = true, granted = true;
            DateTime now = new DateTime(2026, 12, 29, 1, 0, 0);
            var oldMode = activationMode; var oldClock = controllerNow; var oldForeground = foregroundRead; var oldTake = takeForeground;
            var oldProblem = behindProblem; var oldBehind = showBehind; var oldObserve = observeWindow; var oldPrevious = previousWindow;
            var oldBusy = gameBusy;
            var oldSwitching = switchingApp;
            Action<string, IntPtr> open = delegate(string state, IntPtr ahead) {
                StopGameGuard("teste"); returns = takes = 0; problem = state; front = ahead; comesBack = granted = true;
                activationMode = false; previousWindow = game; game.Window.Minimized = false; gameBusy = null; switchingApp = null; motionClosing = false;
                foregroundSinceOpen = true; StartGameGuard();
            };
            Action<int> wait = delegate(int ms) { now = now.AddMilliseconds(ms); GuardGame(); };
            try
            {
                Show();
                controllerNow = delegate { return now; }; foregroundRead = delegate { return front; }; observeWindow = delegate { return null; };
                behindProblem = delegate(DesktopWindow item, IntPtr own) { check(item == game.Window && own == handle,
                    "confere a janela capturada"); return problem; };
                showBehind = delegate { returns++; if (comesBack) problem = null; return true; };
                takeForeground = delegate { takes++; if (granted) front = handle; return granted ? "concedido" : "perdido em seguida"; };

                open(null, handle); wait(15); check(gameGuard != null && returns == 0 && takes == 0, "jogo que continua na tela nao e tocado");
                wait(1000); check(gameGuard == null && returns == 0 && takes == 0, "a conferencia termina sozinha");
                open("minimizada", heir);
                check(returns == 1 && takes == 1 && front == handle && problem == null, "ja na abertura o jogo volta e a barra retoma a frente");
                wait(15); wait(15); check(returns == 1 && takes == 1 && gameGuardHeir == IntPtr.Zero, "tudo em ordem nao repete pedidos");
                open("minimizada", handle); check(returns == 1 && takes == 0, "minimizou com a barra ja na frente: so o jogo volta");
                open(null, handle); wait(300); problem = "minimizada"; front = heir; wait(15);
                check(returns == 1 && takes == 1 && front == handle, "minimizacao atrasada tambem e desfeita");
                open(null, handle); wait(1000); problem = "minimizada"; front = heir; wait(15);
                check(returns == 0 && takes == 0, "depois do prazo a minimizacao e do usuario");

                open("minimizada", handle); problem = "minimizada"; wait(15); check(returns == 1, "o mesmo pedido espera o jogo atender");
                wait(150); check(returns == 2 && problem == null, "sem resposta, pede de novo");
                foreach (string next in new[] { "coberta", "acima da barra" })
                {
                    open("minimizada", handle); problem = next; wait(15);
                    check(returns == 2 && problem == null, "voltou fora de ordem: corrige na hora, " + next);
                }
                open("minimizada", handle); comesBack = false; problem = "minimizada";
                for (int i = 0; i < 6; i++) wait(151);
                check(returns == GameGuardReturns, "jogo que insiste em se minimizar tem limite de pedidos");
                open("coberta", handle); wait(200); check(returns == 0, "jogo coberto sem ter se minimizado nao e movido");
                granted = false; open("minimizada", heir); granted = false; front = heir; takes = 0; gameGuardTakeCount = 0;
                for (int i = 0; i < 20; i++) wait(15);
                check(takes == GameGuardTakes && !foregroundSinceOpen, "frente recusada tem limite e o controle ainda pode pedir de novo");

                open(null, chosen); wait(15); wait(15);
                check(takes == 0 && returns == 0 && gameGuardHeir == IntPtr.Zero, "outra janela sem minimizacao e escolha do usuario");
                open(null, IntPtr.Zero); check(takes == 1 && returns == 0 && front == handle, "frente vazia: a barra pede o foco e nao mexe no jogo");

                foreach (bool? mode in new bool?[] { true, null })
                {
                    StopGameGuard("teste"); returns = takes = 0; activationMode = mode; previousWindow = game; problem = "minimizada"; front = heir;
                    StartGameGuard();
                    check(gameGuard == null && returns == 0 && takes == 0, "fora do desktop confirmado nada muda");
                }
                open(null, handle); activationMode = true; problem = "minimizada"; wait(15);
                check(gameGuard == null && returns == 0, "mudar para o modo Xbox encerra");
                activationMode = false; game.Window.Minimized = true; problem = "minimizada"; StartGameGuard();
                check(gameGuard == null && returns == 0, "janela ja minimizada antes da barra continua assim"); game.Window.Minimized = false;
                previousWindow = null; StartGameGuard(); check(gameGuard == null, "sem app de tras nao ha o que conferir");
                open(null, handle); gameBusy = "steam:1"; problem = "minimizada"; wait(15);
                check(gameGuard == null && returns == 0, "pausar pela barra minimiza de proposito");
                open(null, handle); switchingApp = game.Window; problem = "minimizada"; wait(15);
                check(gameGuard == null && returns == 0, "trocar de app encerra");
                open(null, handle); motionClosing = true; problem = "minimizada"; wait(15); check(gameGuard == null && returns == 0, "fechar encerra");
                motionClosing = false;
                open(null, handle); previousWindow = new WindowObservation { Window = new DesktopWindow { Handle = new IntPtr(101) } };
                problem = "minimizada";
                wait(15); check(gameGuard == null && returns == 0, "origem trocada encerra");
                open("ausente", heir); check(gameGuard == null && returns == 0 && takes == 0, "jogo encerrado nao recebe pedido");
                open(null, handle); behindProblem = delegate { throw new IOException("negado"); }; wait(15);
                check(gameGuard == null, "falha de leitura encerra sem derrubar a barra");
                behindProblem = delegate { return problem; };

                // Fechar sem a barra ter conseguido a frente: so o programa que a herdou da lugar.
                Action stuck = delegate { open("minimizada", heir); StopGameGuard("teste"); front = heir; gameGuardHeir = heir; takes = 0; };
                stuck(); ReclaimFromHeir(true); check(takes == 1 && front == handle && gameGuardHeir == IntPtr.Zero, "fechar retoma a frente herdada");
                stuck(); ReclaimFromHeir(false); check(takes == 0, "fechar para abrir outro app nao retoma");
                stuck(); front = chosen; ReclaimFromHeir(true); check(takes == 0, "janela escolhida depois e respeitada");
                stuck(); previousWindow = null; ReclaimFromHeir(true); check(takes == 0, "sem app de tras nao retoma");
                granted = false; open("minimizada", heir); granted = false; front = heir; wait(15);
                check(gameGuardHeir == heir, "quem herdou a frente fica registrado");
                granted = true; wait(15); check(gameGuardHeir == IntPtr.Zero, "a barra de volta na frente esquece quem a herdou");
            }
            finally
            {
                gameGuard = null; gameGuardTimer.Stop(); gameGuardHeir = IntPtr.Zero; motionClosing = false;
                activationMode = oldMode; controllerNow = oldClock; foregroundRead = oldForeground; takeForeground = oldTake; behindProblem = oldProblem;
                showBehind = oldBehind; observeWindow = oldObserve; previousWindow = oldPrevious; gameBusy = oldBusy; switchingApp = oldSwitching; Hide();
            }
            return checks;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        static void PlaceWindowAfter(IntPtr hwnd, IntPtr after) { SetWindowPosFixture(hwnd, after, 0, 0, 0, 0, 0x13); }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowPos")]
        static extern bool SetWindowPosFixture(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        // Janelas proprias, fora da tela e sem pedir foco: a volta nao ativa, nao fixa no topo e nao muda tamanho ou posicao.
        static int VerifyGameGuardNative()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Jogo minimizado, nativo: " + why); };
            Func<string, bool, Forms.Form> make = delegate(string title, bool top) {
                return new Forms.Form { Text = title, TopMost = top, ShowInTaskbar = false, StartPosition = Forms.FormStartPosition.Manual,
                    Location = new Point(-30000, -30000), Size = new Size(320, 240) };
            };
            using (var bar = make("XGBP barra fixture", true)) using (var play = make("XGBP jogo fixture", false))
            {
                IntPtr own = bar.Handle, target = play.Handle; ShowWindow(target, 4); ShowWindow(own, 4);
                Func<string> state = delegate { return DesktopWindows.BehindProblem(DesktopWindows.Observe(target).Window, own); };
                Func<string, bool> until = delegate(string wanted) {
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < 1000)
                    {
                        string now = state(); if (now == wanted) return true;
                        // Outro programa pode abrir uma janela no meio do teste; so a ordem e refeita.
                        if (wanted == null && now == "coberta") DesktopWindows.PlaceUnder(target, own);
                        Forms.Application.DoEvents(); Thread.Sleep(5);
                    }
                    return false;
                };
                check(until(null), "jogo visivel atras da barra esta em ordem");
                var before = DesktopWindows.Observe(target);
                check(DesktopWindows.ShowBehind(before.Window, own), "em ordem nao ha o que pedir");
                // Com o jogo visivel e coberto, o pedido muda so a ordem.
                check(DesktopWindows.PlaceUnder(target, own), "ordem aceita"); Forms.Application.DoEvents();
                var placed = DesktopWindows.Observe(target);
                check(placed.Left == before.Left && placed.Top == before.Top && placed.Width == before.Width && placed.Height == before.Height,
                    "subir o jogo nao muda tamanho nem posicao");
                IntPtr closed; using (var gone = make("XGBP fechada fixture", true)) closed = gone.Handle;
                check(!DesktopWindows.PlaceAfter(target, closed), "referencia que o Windows recusa");
                check(DesktopWindows.PlaceUnder(target, own, closed) && until(null), "referencia recusada: entra logo abaixo da barra");
                check((GetWindowLongPtr(target, -20).ToInt64() & 8) == 0, "e continua janela comum");
                // Outra janela fixa logo abaixo da barra: sem o segundo pedido, o jogo herdaria o "sempre no topo".
                using (var pinned = make("XGBP fixa fixture", true))
                {
                    ShowWindow(pinned.Handle, 4); ShowWindow(own, 4); PlaceWindowAfter(pinned.Handle, own);
                    check(DesktopWindows.PlaceAfter(target, own), "ordem aceita entre duas fixas"); Forms.Application.DoEvents();
                    check((GetWindowLongPtr(target, -20).ToInt64() & 8) == 0, "jogo entre duas janelas fixas continua comum");
                    PlaceWindowAfter(target, new IntPtr(-1)); check(DesktopWindows.PlaceAfter(target, own), "ordem aceita para jogo fixo");
                    check((GetWindowLongPtr(target, -20).ToInt64() & 8) != 0, "jogo que ja era fixo no topo continua fixo");
                    PlaceWindowAfter(target, new IntPtr(-2));
                }
                ShowWindow(target, 7); check(state() == "minimizada", "minimizacao reconhecida"); // SW_SHOWMINNOACTIVE
                IntPtr active = GetActiveWindow(), front = GetForegroundWindow();
                check(DesktopWindows.ShowBehind(before.Window, own) && until(null), "jogo volta para tras da barra");
                var after = DesktopWindows.Observe(target);
                check(!after.Window.Minimized, "jogo deixa de estar minimizado");
                check(after.Left == before.Left && after.Top == before.Top && after.Width == before.Width && after.Height == before.Height,
                    "tamanho e posicao iguais");
                check((GetWindowLongPtr(target, -20).ToInt64() & 8) == 0, "jogo continua janela comum, nao fixa no topo");
                check(GetForegroundWindow() != target || front == target, "a volta nao ativa o jogo");
                check(GetActiveWindow() != target || active == target, "a volta nao ativa a janela na propria thread");
                var forged = new DesktopWindow { Handle = target, ProcessId = before.Window.ProcessId + 1, ProcessCreated = before.Window.ProcessCreated,
                    ClassName = before.Window.ClassName };
                ShowWindow(target, 7);
                check(DesktopWindows.BehindProblem(forged, own) == "ausente" && !DesktopWindows.ShowBehind(forged, own), "outra identidade nao e tocada");
                Forms.Application.DoEvents(); check(state() == "minimizada", "janela alheia continua minimizada");
                play.Hide(); check(state() == "ausente", "janela oculta nao e mostrada");
                check(DesktopWindows.BehindProblem(null, own) == "ausente", "sem janela");
            }
            return checks;
        }
    }
}
