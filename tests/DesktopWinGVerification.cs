// Opcao do desktop (ADRs 0048 e 0119): PS, Win+G e bandeja; teclado automatico fora. Nenhum teclado, FSE ou preferencia real e alterado.
using System;
using System.IO;
using System.Text;
using XGBP.Input;
using XGBP.Games;
using Forms = System.Windows.Forms;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        void VerifyDesktopWinG()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Barra no desktop: " + why); };
            var oldRead = activationRead; var oldObserver = activationObserver; var oldSubscription = activationSubscription;
            var oldPreferences = launchPreferences; var oldWrite = launchWrite; var oldTray = desktopWinGTray;
            var oldClock = controllerNow; var oldFocus = controllerFocus;
            string folder = Path.Combine(Output, "desktop-wing-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); string path = Path.Combine(folder, "launch.json");
            bool? mode = false; bool failRead = false; int installs = 0, writes = 0; Action trigger = null;
            ActivationObserverFixture observer = null;
            try
            {
                Hide(); activationStarted = false; activationSubscription = null;
                activationRead = delegate { if (failRead) throw new IOException("fixture"); return mode; };
                activationObserver = delegate(Action action) { installs++; trigger = action; observer = new ActivationObserverFixture(); return observer; };
                launchPreferences = new LaunchPreferenceState { AlwaysAdmin = true };
                launchWrite = delegate(LaunchPreferenceState value) { writes++; GameFiles.Write(path, value); };
                desktopWinGTray = new Forms.ToolStripMenuItem();
                DateTime now = DateTime.Now.AddMinutes(1); controllerNow = delegate { return now; }; controllerFocus = delegate { return true; };
                Action<string, bool> input = delegate(string button, bool down) {
                    now = now.AddMilliseconds(100); OnController(new ButtonEvent { Device = "DualSense#0-BT", Button = button, Down = down, Time = now });
                };
                Action<string, bool> pad = delegate(string device, bool down) {
                    now = now.AddMilliseconds(100); OnController(new ButtonEvent { Device = device, Button = "PS", Down = down, Time = now });
                };
                check(!ActivationAllowed() && installs == 0, "desktop padrao continua inativo sem ponte");
                RequestActivation("Win+G"); RequestActivation("PS"); RequestActivation("bandeja"); Show();
                input("PS", true); input("PS", false);
                check(!window.IsVisible && writes == 0, "opcao desligada: nada abre no desktop nem grava ao iniciar");
                ToggleDesktopWinG();
                check(writes == 1 && launchPreferences.DesktopWinG && launchPreferences.AlwaysAdmin && desktopWinGTray.Checked, "bandeja habilita preservando administrador");
                check(installs == 1 && !window.IsVisible && ActivationAllowed(), "habilitar instala ponte sem abrir sozinho");
                check(LaunchSettings.Read(path).DesktopWinG && LaunchSettings.Read(path).AlwaysAdmin, "preferencias persistem juntas");
                check(!KbXboxModeConfirmed(), "teclado virtual automatico continua so no modo Xbox");
                Show(); check(!window.IsVisible, "Show direto nao abre desktop");
                input("MUTE", true); input("MUTE", false); input("CREATE", true); input("CREATE", false);
                check(!window.IsVisible, "microfone e Create nao abrem desktop");
                input("PS", true); now = now.AddMilliseconds(100); TickGuide(); input("PS", false);
                check(window.IsVisible && !steamGuideOpening, "PS fisico abre no desktop ao soltar, sem ciclo da Steam");
                input("PS", true); input("PS", false); check(!window.IsVisible, "PS fecha no desktop");
                pad("DualSense#1-USB", true); now = now.AddMilliseconds(50); TickGuide();
                check(window.IsVisible && steamGuideOpening, "PS do virtual do DSX abre no desktop 40 ms depois do aperto");
                pad("DualSense#1-USB", false); check(window.IsVisible, "soltar o PS do virtual nao fecha");
                Hide(); ClearGuide();
                input("PS", true); input("QUADRADO", true); input("PS", false); input("QUADRADO", false);
                check(!window.IsVisible, "PS em atalho do DSX nao abre desktop");
                input("PS", true); now = now.AddMilliseconds(700); input("PS", false);
                check(!window.IsVisible, "PS longo nao abre desktop");
                RequestActivation("bandeja"); check(window.IsVisible, "bandeja abre desktop habilitado");
                RequestActivation("bandeja"); check(!window.IsVisible, "bandeja fecha desktop");
                RequestActivation("Win+G"); check(window.IsVisible, "Win+G abre desktop habilitado");
                RequestActivation("Win+G"); check(!window.IsVisible, "Win+G fecha desktop");
                RequestActivation("Win+G"); input("PS", true); input("PS", false);
                check(!window.IsVisible, "PS fecha a barra aberta pelo Win+G");
                trigger(); PumpMotion(35); check(window.IsVisible, "ponte nova entrega Win+G no desktop");
                RequestActivation("Win+G"); Action stale = trigger; var removed = observer;
                ToggleDesktopWinG();
                check(!ActivationAllowed() && removed.Disposed && !desktopWinGTray.Checked && !LaunchSettings.Read(path).DesktopWinG, "desligar persiste e libera ponte");
                input("PS", true); input("PS", false); RequestActivation("bandeja");
                check(!window.IsVisible, "desligada: PS e bandeja voltam a nao abrir no desktop");
                ToggleDesktopWinG(); stale(); PumpMotion(35);
                check(!window.IsVisible, "callback anterior a desligar/religar nao abre");
                trigger(); PumpMotion(35); check(window.IsVisible, "callback da geracao atual abre");
                removed = observer; ToggleDesktopWinG();
                check(!window.IsVisible && removed.Disposed, "desligar enquanto aberta oculta a barra");
                ToggleDesktopWinG(); mode = null; ActivationAllowed();
                RequestActivation("Win+G"); input("PS", true); input("PS", false);
                check(!window.IsVisible && observer.Disposed, "API incerta bloqueia PS e Win+G mesmo com opcao ligada");
                mode = false; failRead = true; RequestActivation("Win+G"); RequestActivation("PS");
                check(!window.IsVisible, "excecao da API bloqueia desktop"); failRead = false;
                mode = true; ActivationAllowed(); RequestActivation("PS"); check(window.IsVisible, "PS continua abrindo no FSE");
                mode = false; ActivationAllowed();
                check(!window.IsVisible && launchPreferences.DesktopWinG, "sair do FSE oculta mesmo com a opcao do desktop");
                input("PS", true); input("PS", false); check(window.IsVisible, "novo PS depois da transicao abre no desktop");
                RequestActivation("Win+G"); check(!window.IsVisible, "Win+G fecha depois da transicao");

                mode = true; ActivationAllowed(); SetPanel(5); Show();
                check(ActionLabel("launch-desktop-wing") == "Usar a barra no desktop · Ativado", "opcao aparece nas Configuracoes");
                FocusHome("launch-desktop-wing");
                actions.Find(c => (string)c.Tag == "launch-desktop-wing").BringIntoView(); window.UpdateLayout(); PumpMotion(100);
                ClearFeedback(); SaveRender("configuracoes-barra-desktop");
                bool preferred = launchPreferences.DesktopWinG;
                ToggleAlwaysAdmin(); check(launchPreferences.DesktopWinG == preferred && !launchPreferences.AlwaysAdmin,
                    "opcao administrador preserva a barra no desktop");
                launchWrite = delegate { throw new IOException("fixture"); }; int before = installs;
                ToggleDesktopWinG();
                check(launchPreferences.DesktopWinG == preferred && installs == before, "falha ao salvar nao muda politica nem ponte");
                File.WriteAllText(path, "{\"Version\":1,\"AlwaysAdmin\":true}");
                check(!LaunchSettings.Read(path).DesktopWinG && LaunchSettings.Read(path).AlwaysAdmin, "arquivo antigo migra com desktop desligado");
            }
            finally
            {
                StopActivationObserver(); Hide();
                launchPreferences = oldPreferences; launchWrite = oldWrite;
                if (desktopWinGTray != oldTray) desktopWinGTray.Dispose(); desktopWinGTray = oldTray;
                activationRead = oldRead; activationObserver = oldObserver; activationSubscription = oldSubscription;
                activationStarted = false; controllerNow = oldClock; controllerFocus = oldFocus; ClearGuide(); ActivationAllowed(); SetPanel(0);
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file); Directory.Delete(folder);
            }
            File.WriteAllText(Path.Combine(Output, "desktop-wing-verificacao.txt"), "OK: " + checks +
                " verificacoes. Opcao desligada por padrao, persistencia/compatibilidade e preservacao de administrador; com ela ligada, PS " +
                "fisico (ao soltar) e virtual (40 ms), Win+G e bandeja abrem/fecham o desktop; Show direto, microfone, Create, PS em atalho " +
                "e PS longo ignorados; teclado automatico so no modo Xbox; sem abrir ao habilitar/iniciar/transicionar, geracoes/callback " +
                "antigo, fechamento ao desligar/sair do FSE, API incerta/excecao, FSE com PS preservado, opcoes de Settings/bandeja e falha " +
                "ao salvar. Modo/ponte/HID e escrita real de preferencia substituidos; somente JSON temporario da verificacao. Sem hook, " +
                "pacote, Win+G fisico ou entrada no FSE reais.\r\n", Encoding.UTF8);
        }
    }
}
