// Resolucao e telas (ADR 0127) com um Windows de mentira: nenhuma tela real e mudada.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Controls;
using XGBP.Display;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        static ScreenInfo ExampleScreen(string device, string name, bool primary, int width, int height, int hz)
        {
            var screen = new ScreenInfo { Device = device, Name = name, Primary = primary, Current = new ScreenMode(width, height, hz),
                Native = new ScreenMode(width, height, 0) };
            foreach (var size in new[] { new[] { 1280, 720 }, new[] { width, height }, new[] { 1920, 1080 }, new[] { 2560, 1440 } })
                foreach (int rate in size[0] == 1280 ? new[] { 60, 59, 50 } : size[0] == 1920 ? new[] { 60, 120, hz } : new[] { 60, 120, hz, 48 })
                    if (!screen.Modes.Exists(m => m.Same(new ScreenMode(size[0], size[1], rate)))) screen.Modes.Add(new ScreenMode(size[0], size[1], rate));
            return screen;
        }
        void ExampleScreens()
        {
            screens = new ScreenState { Layout = ScreenLayout.PcOnly, Connected = 2, Screens = { ExampleScreen("A", "Monitor", true, 3440, 1440, 240) } };
        }
        public void VerifyScreens()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Tela: " + why); };
            Func<Action, bool> throws = delegate(Action action) { try { action(); return false; } catch (InvalidOperationException) { return true; } };
            check(throws(delegate { screenTry("A", new ScreenMode()); }) && throws(delegate { screenSave("A", new ScreenMode()); }) &&
                throws(delegate { screenSetLayout(ScreenLayout.Clone); }) && throws(delegate { screenRestore(null); }) &&
                throws(delegate { screenRecover(ScreenLayout.PcOnly); }), "a verificacao nunca alcanca a tela real");

            // Escolha entre os modos do Windows.
            var sample = ExampleScreen("A", "Monitor", true, 3440, 1440, 240); var sizes = sample.Sizes();
            check(string.Join("|", sizes.ConvertAll(s => s.Size).ToArray()) == "3440 × 1440|2560 × 1440|1920 × 1080|1280 × 720",
                "resolucoes unicas, da maior para a menor");
            check(string.Join(",", sample.Rates(sizes[0]).ConvertAll(r => r.ToString()).ToArray()) == "240,120,60,48", "taxas da maior para a menor");
            check(sample.Pick(sizes[1]).Hz == 240 && sample.Pick(sizes[3]).Hz == 60, "mantem a taxa ou usa a maior abaixo dela");
            sample.Current = new ScreenMode(3440, 1440, 48); check(sample.Pick(sizes[3]).Hz == 50, "sem taxa menor, usa a mais baixa que existir");
            check(sample.Pick(new ScreenMode(1, 1, 60)) == null, "resolucao inexistente nao vira modo");
            sample.Current = new ScreenMode(1920, 1080, 59); var probe = new ScreenState { Screens = { sample } };
            Func<int, bool> reached = delegate(int hz) { return new ScreenTrial { Device = "A", Mode = new ScreenMode(1920, 1080, hz) }.Reached(probe); };
            check(reached(60) && reached(59) && !reached(120), "59,94 Hz lido como 59 vale por 60; outra taxa nao");
            check(!new ScreenTrial { Device = "B", Mode = new ScreenMode(1920, 1080, 59) }.Reached(probe), "outra tela nao confirma a mudanca");

            var calls = new List<string>(); var real = new ScreenState(); ScreenState kept = null; bool streaming = false;
            string applyFails = null, restoreFails = null, recoverFails = null, saveFails = null, readFails = null; bool ignored = false, marked = false;
            Func<ScreenState, ScreenState> copy = delegate(ScreenState from) {
                var to = new ScreenState { Layout = from.Layout, Connected = from.Connected };
                foreach (var s in from.Screens) to.Screens.Add(new ScreenInfo {
                    Device = s.Device, Name = s.Name, Primary = s.Primary, Current = s.Current, Native = s.Native, Modes = s.Modes });
                return to;
            };
            var oldRead = screenRead; var oldCapture = screenCapture; var oldTry = screenTry; var oldSave = screenSave; var oldLayout = screenSetLayout;
            var oldRestore = screenRestore; var oldRecover = screenRecover; var oldStreaming = screenStreaming; var oldNow = screenNow;
            var oldLaunch = settingsLaunch;
            var oldForeground = foregroundRead; var oldTake = takeForeground; var oldGuard = screenGuard;
            Action guard = null, slow = null; int guardMs = 0; bool guardStopped = false;
            DateTime now = new DateTime(2026, 12, 29, 2, 0, 0, DateTimeKind.Utc); IntPtr front = handle; int takes = 0; string opened = null;
            Action reset = delegate {
                screenTrial = null; screenBusy = false; screenOpen = null; calls.Clear();
                applyFails = restoreFails = recoverFails = saveFails = readFails = null;
                ignored = streaming = false; front = handle; takes = 0; ClearScreenMarker(); ExampleScreens(); real = copy(screens); ClearFeedback();
                SetPanel(5); OpenSettingsPage("screen"); window.UpdateLayout();
            };
            Action<string> choose = delegate(string tag) { FocusHome(tag); check(FocusedTag() == tag, "foco em " + tag); Activate(); };
            Action<int> wait = delegate(int seconds) { now = now.AddSeconds(seconds); ScreenTrialTick(); };
            try
            {
                screenGuard = delegate(int ms, Action action) { guardMs = ms; guard = action; guardStopped = false; return new ScreenGuardFixture(delegate {
                    guardStopped = true; }); };
                screenNow = delegate { return now; }; screenStreaming = delegate { return streaming; };
                settingsLaunch = delegate(string uri) { opened = uri; };
                foregroundRead = delegate { return front; }; takeForeground = delegate { takes++; front = handle; return "concedido"; };
                screenRead = delegate { if (readFails != null) throw new InvalidOperationException(readFails); var seen = copy(real);
                    if (slow != null) slow(); return seen; };
                screenCapture = delegate { calls.Add("captura"); kept = copy(real); return new ScreenSnapshot { Layout = real.Layout }; };
                screenTry = delegate(string device, ScreenMode mode) {
                    marked = File.Exists(screenMarker) && File.ReadAllText(screenMarker).Trim() == real.Layout.ToString();
                    calls.Add("tentar:" + device + ":" + mode); if (applyFails != null) throw new InvalidOperationException(applyFails);
                    if (!ignored) real.Find(device).Current = mode;
                };
                screenSave = delegate(string device, ScreenMode mode) { calls.Add("gravar:" + device + ":" + mode);
                    if (saveFails != null) throw new InvalidOperationException(saveFails); };
                screenSetLayout = delegate(ScreenLayout layout) {
                    marked = File.Exists(screenMarker); calls.Add("modo:" + layout); if (applyFails != null) throw new InvalidOperationException(applyFails);
                    if (ignored) return; real.Layout = layout;
                    if (layout == ScreenLayout.Extend) real.Screens.Add(ExampleScreen("B", "TV", false, 3840, 2160, 60));
                };
                screenRestore = delegate { calls.Add("voltar"); if (restoreFails != null) throw new InvalidOperationException(restoreFails); real = kept; };
                screenRecover = delegate(ScreenLayout layout) { calls.Add("recuperar:" + layout);
                    if (recoverFails != null) throw new InvalidOperationException(recoverFails); real = kept ?? real; };

                ExampleScreens(); SetPanel(5); Show();
                check(ActionLabel("page-screen") == "Resolução e telas · 3440 × 1440 · 240 Hz", "resumo na pagina principal: " + ActionLabel("page-screen"));
                choose("page-screen"); check(settingsPage == "screen" && ((TextBlock)window.FindName("PanelTitle")).Text == "Tela", "abre a pagina Tela");
                Back(); check(settingsPage == "main" && FocusedTag() == "page-screen", "voltar retorna a linha");
                reset(); window.UpdateLayout(); SaveRender("configuracoes-tela");
                check(string.Join("|", actions.ConvertAll(a => (string)a.Tag).ToArray()) == "screen-layout|screen-size-0|screen-rate-0|screen-windows",
                    "linhas da pagina");
                check(ActionLabel("screen-layout") == "Modo de exibição · Só a tela do PC" && ActionLabel("screen-size-0") == "Resolução · 3440 × 1440" &&
                    ActionLabel("screen-rate-0") == "Taxa de atualização · 240 Hz", "estado atual nas linhas");

                choose("screen-size-0"); check(FocusedTag() == "screen-size-0-opt-0" && flyout != null, "lista abre na resolucao atual");
                window.UpdateLayout(); SaveRender("configuracoes-tela-lista");
                Back(); check(FocusedTag() == "screen-size-0" && screenOpen == null && settingsPage == "screen", "circulo fecha so a lista");
                choose("screen-size-0"); Activate(); check(calls.Count == 0 && screenTrial == null && FocusedTag() == "screen-size-0",
                    "escolher a atual nao muda nada");
                choose("screen-size-0"); choose("screen-size-0-opt-2");
                check(string.Join(" ", calls.ToArray()) == "captura tentar:A:1920 × 1080 · 240 Hz",
                    "guarda a tela antes de mudar, na mesma taxa: " + string.Join(" ", calls.ToArray()));
                check(marked && File.Exists(screenMarker), "marcador gravado antes da mudanca");
                check(screenTrial != null && FocusedTag() == "screen-revert" && actions.Count == 2, "so a pergunta na pagina, com foco em voltar");
                check(screenQuestion.Text == "1920 × 1080 · 240 Hz. Manter assim? Sem resposta, a tela volta em 20 segundos.",
                    "pergunta: " + screenQuestion.Text);
                window.UpdateLayout(); SaveRender("configuracoes-tela-confirmar");
                wait(15); check(screenQuestion.Text.EndsWith("em 5 segundos.", StringComparison.Ordinal), "contagem"); wait(4);
                check(screenQuestion.Text.EndsWith("em 1 segundo.", StringComparison.Ordinal), "singular no fim");
                ChangeScreen(new ScreenTrial { Tag = "screen-layout", Layout = ScreenLayout.Clone, Text = "x" }, delegate { calls.Add("concorrente"); });
                check(!calls.Contains("concorrente"), "outra mudanca espera a resposta");
                wait(1); check(calls[2] == "voltar" && screenTrial == null && !File.Exists(screenMarker), "sem resposta, volta sozinha");
                check(FeedbackText() == "Sem resposta, a tela voltou ao que era." && FocusedTag() == "screen-size-0" &&
                    ActionLabel("screen-size-0") == "Resolução · 3440 × 1440", "pagina mostra a tela anterior");
                wait(60); check(calls.Count == 3, "volta uma vez so");

                reset(); choose("screen-rate-0"); choose("screen-rate-0-opt-1"); choose("screen-keep");
                check(string.Join(" ", calls.ToArray()) == "captura tentar:A:3440 × 1440 · 120 Hz gravar:A:3440 × 1440 · 120 Hz",
                    "manter grava o mesmo modo");
                check(!File.Exists(screenMarker) && FeedbackText() == "Tela mantida: 3440 × 1440 · 120 Hz." && FocusedTag() == "screen-rate-0", "mantida");
                wait(60); check(!calls.Contains("voltar"), "mantida nao volta depois");
                reset(); choose("screen-rate-0"); choose("screen-rate-0-opt-1"); Back();
                check(calls[2] == "voltar" && FeedbackText() == "Tela anterior restaurada." && settingsPage == "screen",
                    "circulo volta a tela, sem sair da pagina");
                reset(); choose("screen-rate-0"); choose("screen-rate-0-opt-1"); Activate(); check(calls[2] == "voltar", "confirmar no foco inicial volta");
                reset(); saveFails = "nao gravou."; choose("screen-rate-0"); choose("screen-rate-0-opt-1"); choose("screen-keep");
                check(FeedbackText() == "nao gravou. Ela vale até reiniciar o PC." && !File.Exists(screenMarker) && !calls.Contains("voltar"),
                    "falha ao gravar e dita");

                reset(); choose("screen-layout"); choose("screen-layout-opt-3");
                check(calls[1] == "modo:SecondOnly" && marked && screenTrial != null, "so a segunda tela pede confirmacao");
                check(screenQuestion.Text.StartsWith("Só a segunda tela. Manter assim?", StringComparison.Ordinal), "pergunta do modo");
                choose("screen-keep");
                check(calls.Count == 2 && screens.Layout == ScreenLayout.SecondOnly &&
                    ActionLabel("screen-layout") == "Modo de exibição · Só a segunda tela", "modo mantido pelo proprio Windows");
                reset(); choose("screen-layout"); choose("screen-layout-opt-2"); choose("screen-keep"); window.UpdateLayout();
                SaveRender("configuracoes-tela-estendida");
                check(actions.Count == 6 && BodyHas("MONITOR · PRINCIPAL") && BodyHas("TV"), "estendida mostra as duas telas"); calls.Clear();
                choose("screen-size-1"); choose("screen-size-1-opt-2");
                check(calls[1] == "tentar:B:1920 × 1080 · 60 Hz" && screenQuestion.Text.StartsWith("TV, 1920 × 1080", StringComparison.Ordinal),
                    "a segunda tela muda sozinha: " + calls[1]);
                Back(); settingsPage = "main"; RebuildSettings(null);
                check(ActionLabel("page-screen").EndsWith(" · estendida", StringComparison.Ordinal), "resumo estendido");

                reset(); applyFails = "A tela não aceita."; choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(screenTrial == null && !calls.Contains("voltar") && !File.Exists(screenMarker) && FeedbackText() == "A tela não aceita." &&
                    FocusedTag() == "screen-size-0", "modo recusado nao muda nada");
                reset(); ignored = true; choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(screenTrial == null && calls.Contains("voltar") && !File.Exists(screenMarker) && FeedbackText() == "O Windows não aplicou essa tela.",
                    "mudanca ignorada pelo Windows e desfeita");
                reset(); readFails = "sem leitura"; choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(calls.Contains("voltar") && screenTrial == null, "sem conferir o resultado, volta");
                reset(); choose("screen-size-0"); choose("screen-size-0-opt-1"); restoreFails = "recusado"; Back();
                check(calls[2] == "voltar" && calls[3] == "recuperar:PcOnly" && !File.Exists(screenMarker),
                    "volta exata recusada usa a tela gravada no Windows");
                reset(); choose("screen-size-0"); choose("screen-size-0-opt-1"); restoreFails = recoverFails = "recusado"; Back();
                check(File.Exists(screenMarker) && FeedbackText().StartsWith("recusado", StringComparison.Ordinal),
                    "sem conseguir voltar, avisa e guarda o marcador");

                reset(); streaming = true; choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(calls.Count == 0 && screenTrial == null && !File.Exists(screenMarker) && FeedbackText().StartsWith("Há uma transmissão aberta",
                    StringComparison.Ordinal), "transmissao aberta: a tela e do Sunshine");
                reset(); screens.Connected = 1; RebuildSettings(null); FocusFirstAction();
                check(!actions.Find(a => (string)a.Tag == "screen-layout").IsEnabled && FocusedTag() == "screen-size-0",
                    "uma tela so: modo de exibicao indisponivel");

                // Barra fechada no meio do teste: a contagem continua; reaberta, a pergunta vem primeiro.
                reset(); choose("screen-size-0"); choose("screen-size-0-opt-1"); Hide(); SetPanel(6); Show();
                check(panel == 5 && settingsPage == "screen" && FocusedTag() == "screen-revert", "reabrir mostra a pergunta");
                ChangePanel(1); check(panel != 5 && screenTrial != null, "trocar de painel nao confirma"); Hide(); wait(20);
                check(calls[2] == "voltar" && screenTrial == null, "volta com a barra fechada"); Show();
                reset(); front = new IntPtr(77); choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(takes == 1 && front == handle, "a pergunta recupera a frente perdida na troca");

                reset(); choose("screen-size-0"); choose("screen-size-0-opt-1"); StopScreens();
                check(calls[2] == "voltar" && !File.Exists(screenMarker), "encerrar a barra devolve a tela"); StopScreens();
                check(calls.Count == 3, "encerrar sem teste nao mexe na tela");
                // Interface parada: a guarda devolve a tela sozinha, uma vez, e perde para qualquer resposta.
                reset(); choose("screen-size-0"); choose("screen-size-0-opt-1");
                check(guardMs == ScreenGuardSeconds * 1000 && ScreenGuardSeconds >= ScreenTrialSeconds + 10, "guarda armada depois do prazo da pergunta");
                guard(); PumpMotion(50);
                check(calls.Count == 3 && calls[2] == "voltar" && screenTrial == null && !File.Exists(screenMarker) && FocusedTag() == "screen-size-0",
                    "guarda devolve a tela");
                guard(); wait(60); StopScreens(); check(calls.Count == 3, "guarda e contagem nao voltam duas vezes");
                foreach (string answer in new[] { "screen-keep", "screen-revert" })
                {
                    reset(); choose("screen-size-0"); choose("screen-size-0-opt-1"); choose(answer); int before = calls.Count; guard();
                    check(calls.Count == before && guardStopped, "depois da resposta a guarda nao age: " + answer);
                }
                reset(); ignored = true; choose("screen-size-0"); choose("screen-size-0-opt-1"); int failed = calls.Count; guard();
                check(calls.Count == failed && guardStopped, "mudanca desfeita na hora dispensa a guarda");
                reset(); slow = delegate { guard(); }; choose("screen-size-0"); choose("screen-size-0-opt-1"); slow = null;
                check(calls[2] == "voltar" && calls.Count == 3 && screenTrial == null && !screenBusy && !File.Exists(screenMarker) &&
                    FeedbackText().StartsWith("O Windows demorou demais", StringComparison.Ordinal), "troca lenta demais e desfeita sem perguntar");
                reset(); RecoverScreens(); check(calls.Count == 0, "sem marcador nao ha o que recuperar");
                MarkScreenTrial(ScreenLayout.Extend); RecoverScreens();
                check(calls[0] == "recuperar:Extend" && !File.Exists(screenMarker) && !screenBusy, "teste interrompido e desfeito na abertura seguinte");
                foreach (string broken in new[] { "lixo", "99", "" })
                { calls.Clear(); File.WriteAllText(screenMarker, broken); RecoverScreens();
                    check(calls[0] == "recuperar:Unknown", "marcador ilegivel recupera so a resolucao gravada"); }
                recoverFails = "recusado"; MarkScreenTrial(ScreenLayout.PcOnly); RecoverScreens();
                check(File.Exists(screenMarker) && !screenBusy, "recuperacao recusada fica para a proxima");
                reset(); choose("screen-windows"); check(opened == "ms-settings:display", "abre Tela no Windows"); Show();
            }
            finally
            {
                screenTrial = null; screenBusy = false; screenOpen = null; ClearScreenMarker(); foregroundRead = oldForeground; takeForeground = oldTake;
                screenRead = oldRead; screenCapture = oldCapture; screenTry = oldTry; screenSave = oldSave; screenSetLayout = oldLayout;
                screenRestore = oldRestore; screenRecover = oldRecover; screenGuard = oldGuard; screenStreaming = oldStreaming; screenNow = oldNow;
                settingsLaunch = oldLaunch;
                ExampleScreens(); ClearFeedback(); SetPanel(5); if (!window.IsVisible) Show(); // as suites seguintes contam com a barra aberta
            }
            File.WriteAllText(Path.Combine(Output, "tela-verificacao.txt"), "OK: " + checks +
                " verificacoes. Resolucao, taxa e modo de varias telas so por escolha; " +
                "tela anterior guardada e marcador gravado antes de mudar; volta sozinha em " + ScreenTrialSeconds +
                    " s, pelo circulo, ao encerrar e depois de uma queda; " +
                "modo recusado, ignorado ou sem conferencia; transmissao aberta; uma tela, duas telas e barra fechada no meio.\r\n" +
                "Todas as chamadas ao Windows substituidas.\r\n", Encoding.UTF8);
        }
        sealed class ScreenGuardFixture : IDisposable
        {
            readonly Action stopped; public ScreenGuardFixture(Action stopped) { this.stopped = stopped; }
            public void Dispose() { stopped(); }
        }
        // So leitura: o teste do proprio Windows (CDS_TEST e SDC_VALIDATE) nao muda a tela.
        static string ScreenLiveReport()
        {
            var state = ScreenControl.Read(); var text = new StringBuilder("Telas: " + state.Describe());
            foreach (var screen in state.Screens)
            {
                if (!ScreenControl.Supports(screen.Device, screen.Current)) throw new Exception("Tela: o Windows recusou o modo atual no teste.");
                if (ScreenControl.Supports(screen.Device, new ScreenMode(1234, 777,
                    61))) throw new Exception("Tela: um modo inexistente foi aceito no teste.");
            }
            foreach (var layout in ScreenLayouts) text.Append("; " + layout + "=" + (ScreenControl.Supports(layout) ? "aceito" : "recusado"));
            if (ScreenControl.Capture().Layout != state.Layout ||
                ScreenControl.Read().Describe() != state.Describe()) throw new Exception("Tela: a leitura mudou o estado.");
            return text + ". Somente leitura.";
        }
    }
}
