// Troca de tela com volta automatica (ADR 0127): toda mudanca vale so ate confirmar, para nunca deixar o usuario no escuro.
// O marcador local desfaz uma mudanca que ficou no meio quando a barra caiu.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using XGBP.Display;

namespace XGBP.Design
{
    sealed class ScreenTrial
    {
        public string Device, Text, Tag;
        public ScreenMode Mode; // nulo: mudanca do modo de varias telas
        public ScreenLayout Layout;
        public ScreenSnapshot Before;
        public DateTime Deadline;
        public IDisposable Guard;
        int settled;
        public bool Settled { get { return settled != 0; } }
        // Quem chega primeiro decide: a resposta, o fim do prazo, o encerramento ou a guarda.
        public bool Settle()
        {
            if (Interlocked.Exchange(ref settled, 1) != 0) return false;
            if (Guard != null) Guard.Dispose();
            return true;
        }
        // 59,94 Hz aparece como 59 ou 60, conforme a leitura.
        public bool Reached(ScreenState now)
        {
            if (Mode == null) return now.Layout == Layout;
            var screen = now.Find(Device);
            return screen != null && screen.Current != null && screen.Current.SameSize(Mode) && Math.Abs(screen.Current.Hz - Mode.Hz) <= 1;
        }
    }

    sealed partial class Preview
    {
        const int ScreenTrialSeconds = 20, ScreenGuardSeconds = 40;
        static readonly string ScreenMarkerFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XGB_P", "settings",
            "tela-em-teste.txt");
        readonly DispatcherTimer screenTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
        // Defaults seguros: a verificacao nunca muda a tela real; StartScreens liga o backend no fluxo normal.
        Func<ScreenState> screenRead = delegate { throw NoRealScreen(); };
        Func<ScreenSnapshot> screenCapture = delegate { throw NoRealScreen(); };
        Action<string, ScreenMode> screenTry = delegate { throw NoRealScreen(); }, screenSave = delegate { throw NoRealScreen(); };
        Action<ScreenLayout> screenSetLayout = delegate { throw NoRealScreen(); }, screenRecover = delegate { throw NoRealScreen(); };
        Action<ScreenSnapshot> screenRestore = delegate { throw NoRealScreen(); };
        // Fora da interface de proposito: se ela travar na troca, a contagem para, e so a guarda devolve a tela.
        Func<int, Action, IDisposable> screenGuard = delegate(int milliseconds, Action action) {
            return new Timer(delegate { action(); }, null, milliseconds, Timeout.Infinite);
        };
        Func<bool> screenStreaming = delegate { return false; };
        Func<DateTime> screenNow = delegate { return DateTime.UtcNow; };
        ScreenState screens;
        string screenError, screenMarker;
        bool screenBusy, screenReading;
        DateTime screenNextRead = DateTime.MinValue;
        ScreenTrial screenTrial;

        static Exception NoRealScreen() { return new InvalidOperationException("Tela real bloqueada fora do fluxo normal."); }
        void StartScreens()
        {
#if XGB_VERIFY
            if (verify) { screenMarker = Path.Combine(Output, "screen-tests", "tela-em-teste.txt"); ExampleScreens(); return; }
#endif
            screenMarker = ScreenMarkerFile;
            screenRead = ScreenControl.Read; screenCapture = ScreenControl.Capture; screenTry = ScreenControl.TryMode; screenSave = ScreenControl.SaveMode;
            screenSetLayout = ScreenControl.SetLayout; screenRestore = ScreenControl.Restore; screenRecover = ScreenControl.Recover;
            screenStreaming = delegate {
                return remotePlay != null && remotePlay.Enabled &&
                    remotePlay.Provider.Read(remoteSettings.HostFolder, CancellationToken.None).Streaming == true;
            };
            screenTimer.Tick += delegate { ScreenTrialTick(); };
            RecoverScreens();
        }
        // Encerrar no meio do teste devolve a tela antes de sair.
        void StopScreens()
        {
            screenTimer.Stop(); var trial = screenTrial; screenTrial = null;
            if (trial == null || !trial.Settle()) return;
            RestoreScreen(trial.Before); ClearScreenMarker(); WriteLog("tela: devolvida ao encerrar a barra");
        }
        void RecoverScreens()
        {
            if (string.IsNullOrEmpty(screenMarker) || !File.Exists(screenMarker)) return;
            var recover = screenRecover; screenBusy = true;
            ConnectionWork(delegate {
                ScreenLayout layout; string saved = File.ReadAllText(screenMarker).Trim();
                if (!Enum.TryParse(saved, out layout) || !Enum.IsDefined(typeof(ScreenLayout), layout)) layout = ScreenLayout.Unknown;
                recover(layout); ClearScreenMarker();
            }, delegate(Exception error) {
                screenBusy = false; screenNextRead = DateTime.MinValue;
                WriteLog("tela: teste interrompido | " + (error == null ? "tela gravada no Windows devolvida" : "falha | " + error.Message));
                if (error == null) Feedback("A barra fechou no meio de um teste de tela. A tela anterior foi restaurada.", FeedbackKind.Attention);
                else Feedback("Não foi possível desfazer um teste de tela interrompido. Confira em Configurações.", FeedbackKind.Error);
            });
        }
        void MarkScreenTrial(ScreenLayout before)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(screenMarker));
            File.WriteAllText(screenMarker, before.ToString(), Encoding.UTF8);
        }
        void ClearScreenMarker() { if (File.Exists(screenMarker)) File.Delete(screenMarker); }

        void ReadScreens()
        {
            screenReading = true; var read = screenRead; ScreenState now = null;
            ConnectionWork(delegate { now = read(); }, delegate(Exception error) {
                screenReading = false;
                if (screenBusy) return; // uma mudanca comecou depois desta leitura
                screenNextRead = screenNow().AddSeconds(settingsPage == "screen" ? 5 : 60);
                if (error == null) screens = now; else if (screenError != error.Message) WriteLog("tela: leitura falhou | " + error.Message);
                screenError = error == null ? null : error.Message;
                RenderSettings();
            });
        }
        // Le ao abrir Configuracoes e a cada 5 s so na propria pagina.
        void ScreenTick()
        {
            if (verify || disposed || screenReading || screenBusy || screenTrial != null || panel != 5 || !window.IsVisible ||
                screenNow() < screenNextRead) return;
            ReadScreens();
        }

        void ChangeScreen(ScreenTrial next, Action apply)
        {
            if (screenBusy || screenTrial != null) return;
            screenBusy = true; var notice = BeginFeedback("Mudando a tela…"); RebuildSettings(next.Tag);
            WriteLog("tela: pedido | " + next.Text);
            var streaming = screenStreaming; var capture = screenCapture; var read = screenRead; ScreenState after = null; bool blocked = false;
            ConnectionWork(delegate {
                if (streaming()) { blocked = true; return; }
                next.Before = capture(); MarkScreenTrial(next.Before.Layout);
                bool applied = false; next.Guard = screenGuard(ScreenGuardSeconds * 1000, delegate { ScreenGuardFired(next); });
                try
                {
                    apply(); applied = true; after = read();
                    if (!next.Reached(after)) throw new InvalidOperationException("O Windows não aplicou essa tela.");
                }
                catch (Exception)
                {
                    if (next.Settle() && applied) RestoreScreen(next.Before);
                    ClearScreenMarker(); throw;
                }
            }, delegate(Exception error) {
                screenBusy = false; screenNextRead = DateTime.MinValue;
                if (blocked)
                {
                    FinishFeedback(notice, "Há uma transmissão aberta. Encerre-a antes, porque o Sunshine devolve a tela no fim.", FeedbackKind.Attention);
                    WriteLog("tela: recusada | transmissao aberta"); RebuildSettings(next.Tag); return;
                }
                if (error != null)
                {
                    FinishFeedback(notice, error.Message, FeedbackKind.Error); WriteLog("tela: falhou | " + error.Message);
                    RebuildSettings(next.Tag); ScreenTick(); return;
                }
                if (next.Settled) // o Windows demorou tanto que a guarda ja devolveu a tela
                {
                    FinishFeedback(notice, "O Windows demorou demais, e a tela voltou ao que era.", FeedbackKind.Attention);
                    RebuildSettings(next.Tag); ScreenTick(); return;
                }
                screens = after; screenTrial = next; next.Deadline = screenNow().AddSeconds(ScreenTrialSeconds);
                FinishFeedback(notice, "Tela mudada. Falta confirmar.", FeedbackKind.Info);
                WriteLog("tela: em teste por " + ScreenTrialSeconds + " s | " + after.Describe());
                if (!verify) screenTimer.Start();
                ShowScreenTrial();
            });
        }
        void ScreenGuardFired(ScreenTrial trial)
        {
            if (!trial.Settle()) return;
            try { RestoreScreen(trial.Before); ClearScreenMarker(); WriteLog("tela: devolvida pela guarda | sem resposta da interface"); }
            catch (Exception ex) { WriteLog("tela: a guarda nao conseguiu devolver | " + ex.Message); }
            Dispatch(delegate {
                if (screenTrial != trial) return;
                screenTrial = null; screenTimer.Stop(); screenNextRead = DateTime.MinValue;
                Feedback("Sem resposta, a tela voltou ao que era.", FeedbackKind.Attention); RebuildSettings(trial.Tag); ScreenTick();
            });
        }
        void ScreenTrialTick()
        {
            if (screenTrial == null) { screenTimer.Stop(); return; }
            if (screenNow() >= screenTrial.Deadline) { EndScreenTrial(false, "sem resposta"); return; }
            if (screenQuestion != null) screenQuestion.Text = ScreenQuestion();
        }
        void EndScreenTrial(bool keep, string reason)
        {
            var trial = screenTrial; if (trial == null || screenBusy || !trial.Settle()) return;
            screenTrial = null; screenTimer.Stop(); screenBusy = true;
            var notice = BeginFeedback(keep ? "Salvando a tela…" : "Voltando à tela anterior…"); RebuildSettings(trial.Tag);
            var save = screenSave; var read = screenRead; ScreenState after = null; string unsaved = null;
            ConnectionWork(delegate {
                if (!keep) RestoreScreen(trial.Before);
                else if (trial.Mode != null) try { save(trial.Device, trial.Mode); } catch (Exception ex) { unsaved = ex.Message; }
                ClearScreenMarker();
                try { after = read(); } catch (Exception) { } // so informativo: a proxima leitura corrige
            }, delegate(Exception error) {
                screenBusy = false; screenNextRead = DateTime.MinValue; if (after != null) screens = after;
                WriteLog("tela: " + (keep ? "mantida" : "devolvida") + " | " + reason +
                    " | " + trial.Text + (error == null ? "" : " | falha: " + error.Message) +
                    (unsaved == null ? "" : " | nao gravada: " + unsaved));
                if (error != null) FinishFeedback(notice, error.Message + " Confira em Tela, no Windows.", FeedbackKind.Error);
                else if (unsaved != null) FinishFeedback(notice, unsaved + " Ela vale até reiniciar o PC.", FeedbackKind.Attention);
                else FinishFeedback(notice, keep ? "Tela mantida: " + trial.Text + "." : reason == "sem resposta" ?
                    "Sem resposta, a tela voltou ao que era." : "Tela anterior restaurada.", FeedbackKind.Success);
                RebuildSettings(trial.Tag); KeepScreenForeground(); ScreenTick();
            });
        }
        // Primeiro o estado exato. Se o Windows o recusar (monitor desligado no meio), o que esta gravado.
        void RestoreScreen(ScreenSnapshot before)
        {
            try { screenRestore(before); }
            catch (Exception ex) { WriteLog("tela: volta exata recusada | " + ex.Message); screenRecover(before.Layout); }
        }
        // Trocar a tela pode levar a frente para outra janela; a pergunta precisa do controle.
        void KeepScreenForeground() { if (window.IsVisible && !motionClosing && foregroundRead() != handle) TakeBarForeground("troca de tela"); }
        void ShowScreenTrial()
        {
            if (screenTrial == null || !window.IsVisible) return;
            if (panel != 5) SetPanel(5);
            settingsPage = "screen"; RebuildSettings("screen-revert"); KeepScreenForeground();
        }
        string ScreenQuestion()
        {
            int left = Math.Max(1, (int)Math.Ceiling((screenTrial.Deadline - screenNow()).TotalSeconds));
            return screenTrial.Text +
                ". Manter assim? Sem resposta, a tela volta em " + left.ToString(CultureInfo.InvariantCulture) + (left == 1 ? " segundo." : " segundos.");
        }
    }
}
