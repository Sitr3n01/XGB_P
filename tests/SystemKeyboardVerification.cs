// Regressao da ADR 0125: quando fechar o teclado do Windows. Teclado, janelas, jogos e relogio substituidos; nada real e alternado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XGBP.Desktop;
using XGBP.Games;

namespace XGBP.Design
{
    sealed class SystemKeyboardFixture : ISystemKeyboardWatcher
    {
        public readonly List<Action<SystemKeyboardClose>> Requests = new List<Action<SystemKeyboardClose>>();
        public bool Disposed;
        public void Close(Action<SystemKeyboardClose> done) { Requests.Add(done); }
        public void Dispose() { Disposed = true; }
    }
    sealed partial class Preview
    {
        static SystemKeyboardClose SystemKeyboardRun(bool?[] screen, string error, List<string> calls)
        {
            int read = 0;
            return SystemKeyboard.Close(delegate { return screen[Math.Min(read++, screen.Length - 1)]; },
                delegate { calls.Add("alternar"); return error; }, delegate { });
        }
        void VerifySystemKeyboard()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Teclado do Windows: " + why); };
            // Pedido: alternar so com o teclado visto na hora, porque com ele fechado o Windows o abriria.
            var calls = new List<string>(); var result = SystemKeyboardRun(new bool?[] { false }, null, calls);
            check(result.Closed && result.Toggles == 0 && calls.Count == 0, "teclado que ja saiu nao e alternado");
            result = SystemKeyboardRun(new bool?[] { null }, null, calls);
            check(!result.Closed && result.Error != null && calls.Count == 0, "leitura indisponivel nao alterna");
            result = SystemKeyboardRun(new bool?[] { true, true, false }, null, calls);
            check(result.Closed && result.Toggles == 1 && result.Milliseconds == 2 * SystemKeyboard.PollMs, "um pedido fecha e o tempo e medido");
            calls.Clear(); result = SystemKeyboardRun(new bool?[] { true }, null, calls);
            check(!result.Closed && result.Error != null && calls.Count == 2, "teclado que nao sai: no maximo dois pedidos");
            calls.Clear(); result = SystemKeyboardRun(new bool?[] { true }, "0x80040154", calls);
            check(!result.Closed && result.Error == "0x80040154" && calls.Count == 1, "auxiliar ausente: um pedido e o motivo");
            calls.Clear(); result = SystemKeyboardRun(new bool?[] { true, null, null, false }, null, calls);
            check(result.Closed && calls.Count == 1 && result.Milliseconds == 3 * SystemKeyboard.PollMs,
                "falha de leitura no meio nao conta como fechado nem repete");

            var oldForeground = kbForeground; var oldDescribe = kbDescribe; var oldClock = controllerNow; var oldPrefs = kbPrefs; var oldView = gamesView;
            var oldIdle = systemInputIdle; var oldFactory = systemKeyboardFactory; var oldEvent = controllerEventAt;
            IntPtr gameWindow = new IntPtr(0x7201), child = new IntPtr(0x7202), desktop = new IntPtr(0x7203), other = new IntPtr(0x7204),
                reused = new IntPtr(0x7205);
            var targets = new Dictionary<IntPtr, KeyboardTarget> {
                { gameWindow, new KeyboardTarget { Pid = 700, Created = 7000, Path = @"C:\XboxGames\Jogo\jogo.exe" } },
                { child, new KeyboardTarget { Pid = 701, Created = 7001, Path = @"C:\XboxGames\Jogo\filho.exe" } },
                { desktop, new KeyboardTarget { Pid = 710, Created = 7100, Path = @"C:\Apps\navegador.exe" } },
                { other, new KeyboardTarget { Pid = 720, Created = 7200, Path = @"C:\Jogos\outro.exe" } },
                { reused, new KeyboardTarget { Pid = 700, Created = 9999, Path = @"C:\Apps\reaproveitado.exe" } } };
            IntPtr front = gameWindow; DateTime now = DateTime.Now.AddMinutes(10); SystemKeyboardFixture fake = null; int made = 0;
            Func<GamesView> games = delegate
            {
                var view = new GamesView();
                view.Activities.Add(new GameActivity { Key = "xbox:jogo", Pid = 700, Window = new DesktopWindow { Handle = gameWindow, ProcessId = 700,
                    ProcessCreated = 7000 },
                    Processes = new List<ProcessIdentity> { new ProcessIdentity(700, 7000), new ProcessIdentity(701, 7001) } });
                view.Activities.Add(new GameActivity { Key = "steam:outro", Pid = 720,
                    Window = new DesktopWindow { Handle = other, ProcessId = 720, ProcessCreated = 7200 } });
                return view;
            };
            try
            {
                if (window.IsVisible) Hide();
                kbForeground = delegate { return front; }; controllerNow = delegate { return now; }; systemInputIdle = delegate { return 40; };
                kbDescribe = delegate(IntPtr hwnd) { KeyboardTarget t; return targets.TryGetValue(hwnd, out t) ? t : null; };
                systemKeyboardPost = delegate(Action action) { action(); };
                systemKeyboardFactory = delegate { made++; return fake = new SystemKeyboardFixture(); };
                Action finish = delegate { var done = fake.Requests[fake.Requests.Count - 1];
                    done(new SystemKeyboardClose { Closed = true, Toggles = 1, Milliseconds = 60 }); };
                Action reset = delegate { systemKeyboardGame = null; systemKeyboardClosed.Clear(); systemKeyboardPausedUntil = DateTime.MinValue;
                    systemKeyboardLogged = null; };

                // Vida do vigia: opcao ligada e jogo aberto.
                kbPrefs = new KeyboardPreferenceState(); check(kbPrefs.CloseWindowsInGames && kbPrefs.Copy().CloseWindowsInGames, "opcao ligada de fabrica");
                gamesView = new GamesView(); EnsureSystemKeyboard(); check(systemKeyboard == null && made == 0, "sem jogo aberto nao ha vigia");
                gamesView = games(); EnsureSystemKeyboard(); EnsureSystemKeyboard(); check(systemKeyboard != null && made == 1, "um vigia com jogo aberto");
                reset();

                OnSystemKeyboard(true, "0,0 10x10"); check(fake.Requests.Count == 1 && systemKeyboardClosing, "teclado sobre o jogo: fechar");
                OnSystemKeyboard(true, "0,0 10x10"); check(fake.Requests.Count == 1, "um pedido por vez");
                finish(); check(!systemKeyboardClosing && systemKeyboardPausedUntil == DateTime.MinValue, "fechado sem pausa");
                front = child; OnSystemKeyboard(true, ""); check(fake.Requests.Count == 2, "janela de outro processo do mesmo jogo"); finish();
                foreach (IntPtr hwnd in new[] { desktop, reused, IntPtr.Zero, new IntPtr(0x7999) })
                { front = hwnd; OnSystemKeyboard(true, "");
                    check(fake.Requests.Count == 2 && !systemKeyboardClosing, "fora de jogo nada e fechado: " + hwnd); }
                front = gameWindow; Show(); OnSystemKeyboard(true, ""); check(fake.Requests.Count == 2, "com a barra aberta, esperar");
                Hide(); OnSystemKeyboard(true, ""); check(fake.Requests.Count == 3, "barra fechada: fechar o teclado que ficou"); finish();
                OnSystemKeyboard(false, ""); check(fake.Requests.Count == 3, "teclado fora da tela nao gera pedido");

                // Jogo insistente: limite na janela de tempo, pausa e retomada.
                reset(); int before = fake.Requests.Count;
                for (int i = 0; i < SystemKeyboardCloses; i++) { now = now.AddMilliseconds(500); OnSystemKeyboard(true, ""); finish(); }
                check(fake.Requests.Count == before + SystemKeyboardCloses, "ate o limite, fecha");
                now = now.AddMilliseconds(500); OnSystemKeyboard(true, "");
                    check(fake.Requests.Count == before + SystemKeyboardCloses && systemKeyboardPausedUntil > now, "depois do limite, pausa");
                now = now.AddMilliseconds(SystemKeyboardPauseMs - 1000); OnSystemKeyboard(true, "");
                    check(fake.Requests.Count == before + SystemKeyboardCloses, "pausa respeitada");
                front = other; OnSystemKeyboard(true, "");
                    check(fake.Requests.Count == before + SystemKeyboardCloses + 1, "a pausa vale so para aquele jogo"); finish();
                reset(); front = gameWindow; before = fake.Requests.Count;
                for (int i = 0; i < SystemKeyboardCloses + 3; i++) { now = now.AddMilliseconds(SystemKeyboardWindowMs / 2); OnSystemKeyboard(true, "");
                    finish(); }
                check(fake.Requests.Count == before + SystemKeyboardCloses + 3, "uso espacado nao cai no limite");

                // Falha: avisa, pausa e volta a tentar depois.
                reset(); OnSystemKeyboard(true, ""); before = fake.Requests.Count;
                fake.Requests[before - 1](new SystemKeyboardClose { Toggles = 1, Error = "0x80040154" });
                check(!systemKeyboardClosing && systemKeyboardPausedUntil > now && FeedbackText().Contains("teclado do Windows"), "falha avisa e pausa");
                OnSystemKeyboard(true, ""); check(fake.Requests.Count == before, "sem insistir depois da falha");
                now = now.AddMilliseconds(SystemKeyboardPauseMs + 1); OnSystemKeyboard(true, "");
                    check(fake.Requests.Count == before + 1, "tenta de novo depois da pausa");

                // Desligar solta o vigia; resposta atrasada do antigo nao mexe no novo.
                var late = fake.Requests[fake.Requests.Count - 1]; var old = fake; kbPrefs.CloseWindowsInGames = false; EnsureSystemKeyboard();
                check(systemKeyboard == null && old.Disposed && !systemKeyboardClosing, "opcao desligada solta o vigia");
                OnSystemKeyboard(true, ""); check(old.Requests.Count == before + 1, "leitura atrasada com a opcao desligada e ignorada");
                kbPrefs.CloseWindowsInGames = true; EnsureSystemKeyboard(); reset(); OnSystemKeyboard(true, "");
                late(new SystemKeyboardClose { Error = "atrasada" });
                    check(systemKeyboardClosing && systemKeyboardPausedUntil == DateTime.MinValue, "resposta do vigia antigo e ignorada");
                gamesView = new GamesView(); EnsureSystemKeyboard(); check(systemKeyboard == null && fake.Disposed, "ultimo jogo fechado solta o vigia");
                systemKeyboardFactory = delegate { throw new InvalidOperationException("fixture"); }; gamesView = games(); EnsureSystemKeyboard();
                check(systemKeyboard == null && systemKeyboardFactory == null, "vigia indisponivel nao derruba a barra nem repete");

                // Arquivos antigos nao tem o campo.
                string path = Path.Combine(Output, "keyboard-fixture-windows.json");
                File.WriteAllText(path, "{\"Version\":1,\"AutoOpen\":false,\"KeySounds\":true,\"Position\":\"top\"}");
                var read = KeyboardSettings.Read(path); check(read.CloseWindowsInGames && !read.AutoOpen
                    && read.Position == "top", "preferencia antiga: ligada, sem mudar o resto");
                read.CloseWindowsInGames = false; GameFiles.Write(path, read); check(!KeyboardSettings.Read(path).CloseWindowsInGames, "desligada persiste");
                File.WriteAllText(Path.Combine(Output, "teclado-windows-verificacao.txt"),
                    "OK: " + checks + " verificacoes (ADR 0125). Pedido so com o teclado na tela, " +
                    "tentativas limitadas, so sobre jogo com a barra fechada, limite para jogo insistente, falha com aviso, " +
                    "vida do vigia e preferencia antiga.\r\n" +
                    "Teclado, janelas, jogos e relogio substituidos; nao confirma o teclado real nem a reacao de cada jogo.\r\n", Encoding.UTF8);
                WriteLog("verificacao do teclado do Windows OK | " + checks + " verificacoes");
            }
            finally
            {
                if (systemKeyboard != null) systemKeyboard.Dispose();
                systemKeyboard = null; systemKeyboardClosing = false; systemKeyboardLogged = null; systemKeyboardGame = null; systemKeyboardClosed.Clear();
                systemKeyboardPausedUntil = DateTime.MinValue; systemKeyboardFactory = oldFactory;
                systemKeyboardPost = null; systemInputIdle = oldIdle; controllerEventAt = oldEvent;
                kbForeground = oldForeground; kbDescribe = oldDescribe; controllerNow = oldClock; kbPrefs = oldPrefs; gamesView = oldView;
                if (window.IsVisible) Hide(); ClearFeedback();
            }
        }
    }
}
