// PS, Win+G e bandeja no FSE; no desktop confirmado, os mesmos com a opcao "Usar a barra no desktop" (ADR 0119).
// O teclado virtual automatico segue so no modo Xbox (KbXboxModeConfirmed). API incerta falha fechada.
using System;
using System.IO;
using System.Text;
using XGBP.Desktop;
using XGBP.Gaming;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        Func<bool?> activationRead = delegate { return null; };
        Func<Action, IDisposable> activationObserver;
        IDisposable activationSubscription;
        ModeWatcher activationWatcher;
        bool? activationMode;
        bool activationStarted;
        // DesktopWinG: nome historico do campo de launch.json; desde a ADR 0119 vale para PS, Win+G e bandeja.
        bool activationDesktopPreference, desktopShowAuthorized;
        int activationEpoch;
        DateTime activationModeSince = DateTime.MinValue; // ultima mudanca de modo vista (relogio do controle)

        void StartActivation()
        {
            if (verify) { activationRead = delegate { return true; }; return; } // Fixture; sem teclado/modo reais.
            activationRead = GamingExperience.Active;
            gamingModeCanExit = GamingExperience.CanSet;
            gamingModeExit = GamingExperience.Exit;
            activationObserver = delegate(Action action) {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "GameBarProbe", "logs", "probe.log");
                return new ProbeActivationBridge(path, action, WriteLog);
            };
            activationWatcher = new ModeWatcher();
            activationWatcher.Log += delegate(string text) { WriteLog("modo Xbox: " + text); };
            activationWatcher.StateChanged += delegate(bool? active, string origin) { Dispatch(delegate { ActivationAllowed(); }); };
            activationWatcher.Start();
            ActivationAllowed();
        }
        bool ActivationAllowed()
        {
            if (systemPowerBusy) return false;
            bool? current;
            try { current = activationRead(); } catch (Exception) { current = null; }
            bool changedMode = activationStarted && current != activationMode;
            bool allowed = current == true || current == false && launchPreferences.DesktopWinG;
            if (!activationStarted || changedMode || activationDesktopPreference != launchPreferences.DesktopWinG)
            {
                bool modeEvent = !activationStarted || changedMode;
                if (modeEvent) activationModeSince = controllerNow();
                activationStarted = true; activationMode = current; activationDesktopPreference = launchPreferences.DesktopWinG;
                activationEpoch++; ClearHeld(); ClearGuide(); StopActivationObserver();
                if (changedMode || !allowed) { if (window.IsVisible) Hide(); }
                if (changedMode) KeyboardModeChanged();
                if (modeEvent) TaskbarModeChanged(current); // ADR 0091
                if (changedMode) RetryBackdrop();
                if (allowed)
                {
                    if (activationObserver != null && activationSubscription == null)
                    {
                        int epoch = activationEpoch;
                        try
                        {
                            activationSubscription = activationObserver(delegate {
                                DateTime queued = DateTime.UtcNow;
                                Dispatch(delegate { if (epoch == activationEpoch && (DateTime.UtcNow - queued).TotalSeconds <= 5) RequestActivation("Win+G"); });
                            });
                        }
                        catch (Exception ex) { WriteLog("ativacao: ponte Win+G indisponivel | " + ex.Message); }
                    }
                    WriteLog(current == true ? "ativacao: FSE ativo; PS e Win+G autorizados" :
                        "ativacao: desktop confirmado; PS e Win+G autorizados pela opcao do desktop");
                }
                else
                {
                    WriteLog("ativacao: " + (current == false ? "desktop" : "API indisponivel") + "; barra inativa; ponte liberada");
                }
            }
            return allowed;
        }
        // Pedido explicito (PS, Win+G ou bandeja) ja autorizado pelo modo: so ele abre no desktop; Show() direto nao.
        void RequestActivation(string origin)
        {
            if (!ActivationAllowed()) return;
            desktopShowAuthorized = true;
            try { Toggle(); } finally { desktopShowAuthorized = false; }
            WriteLog("ativacao: " + origin + " | " + (window.IsVisible && !motionClosing ? "abriu" : "ocultou"));
        }
        void StopActivationObserver()
        {
            var keyboard = activationSubscription;
            if (keyboard == null) return;
            try { keyboard.Dispose(); activationSubscription = null; }
            catch (Exception ex) { WriteLog("ativacao: falha ao liberar observador | " + ex.Message); }
        }
        void StopActivation()
        {
            activationEpoch++;
            if (activationWatcher != null) { activationWatcher.Dispose(); activationWatcher = null; }
            StopActivationObserver();
        }
#if XGB_VERIFY
        public void VerifyActivationLive()
        {
            bool? current = GamingExperience.Active();
            var preference = LaunchSettings.Load();
            bool allowed = current == true || current == false && preference.DesktopWinG;
            string report = "API FSE: suportado=" + GamingExperience.Supported() + "; ativo=" + current +
                "; podeAlternar=" + GamingExperience.CanSet() + ".\r\nPolitica permite PS=" + allowed +
                "; Win+G=" + allowed + "; bandeja=" + allowed + "; teclado automatico=" + (current == true) + "; preferencia desktop=" +
                    preference.DesktopWinG +
                ". Diagnostico somente leitura; sem observador de teclado, sem alternar modo, sem abrir a barra.\r\n";
            var watch = System.Diagnostics.Stopwatch.StartNew(); SteamFastNavigation.Prepare();
            report += "Canal da Steam (ADR 0124): " + SteamFastNavigation.Channel.Describe() + " | conferido em " + watch.ElapsedMilliseconds +
                " ms; nenhum comando enviado.\r\n";
            File.WriteAllText(Path.Combine(Output, "ativacao-real.txt"), report, Encoding.UTF8);
        }
#endif
    }
}
