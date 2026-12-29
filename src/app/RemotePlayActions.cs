// Acoes do Remote Play (ADR 0120): so por escolha da pessoa. Paginas do Sunshine abrem no navegador, sem herdar o administrador.
using System;
using System.Threading;
using System.Threading.Tasks;
using XGBP.Desktop;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        const string RemoteGuideUrl = "https://docs.lizardbyte.dev/projects/sunshine/latest/md_docs_2getting__started.html";
        const int RemoteStartSeconds = 45;
        // Substituivel: abre o endereco e devolve a rota usada. Lanca se nada foi aberto.
        Func<string, string> remoteBrowse = BrowseRemote;
        FeedbackNotice remoteStartNotice, remoteUnsaved;
        Task remoteSaves = Task.FromResult(true);
        bool remoteSlider;

        // Elevada, a barra so abre pelo Explorer: um navegador como administrador seria pior do que nao abrir.
        static string BrowseRemote(string url)
        {
            if (!LaunchSettings.Elevated) { ProgramLauncher.OpenDirect(url, false); return "direto"; }
            if (ProgramLauncher.OpenThroughShell(url, false)) return "explorer";
            throw new InvalidOperationException("O Explorer não respondeu, e a barra não abre o navegador como administrador.");
        }
        void ReadRemoteNow() { if (!remotePlay.Refresh()) RenderRemotePlay(); }

        void ToggleRemotePlay()
        {
            bool on = !remoteSettings.Enabled;
            remoteSettings.Enabled = on; remoteConfirm = null; remoteOpen = null;
            WriteLog("remote play: integracao " + (on ? "ligada" : "desligada"));
            remotePlay.Configure(on, remoteSettings.HostFolder); UpdateRemotePads();
            SaveRemotePlay();
            RebuildRemotePlay(on ? "rp-host" : "rp-enabled");
            RefreshPresentationTimers();
            if (on) { ReadRemoteFacts(); remotePlay.Refresh(); }
        }
        void ChangeRemoteProfile(RemotePlayDevice device, RemotePlayProfile next)
        {
            if (device.Profile.Same(next)) return;
            device.Profile = next; device.Changed(); SaveRemotePlay();
        }
        void AddRemoteDevice(string kind)
        {
            if (remoteSettings.Devices.Count >= RemotePlayCatalog.MaxDevices) return;
            var device = RemotePlayCatalog.Create(kind, remoteSettings.Devices);
            device.Edited = true; remoteSettings.Devices.Add(device); SaveRemotePlay();
            OpenRemotePage("device:" + device.Id);
        }
        void RemoveRemoteDevice(RemotePlayDevice device)
        {
            remoteSettings.Devices.Remove(device); remoteConfirm = null; SaveRemotePlay();
            remotePage = "main"; RebuildRemotePlay("rp-page-add", -1);
            Feedback(device.Name + " removido da barra.", FeedbackKind.Success);
        }
        void FlushRemoteSlider()
        {
            if (!remoteSlider) { remoteSaveTimer.Stop(); return; }
            if (SliderDragging) return; // o relogio continua e tenta de novo
            remoteSaveTimer.Stop(); remoteSlider = false;
            SaveRemotePlay(); RenderRemotePlay(); // os avisos podem depender do bitrate
        }
        // Gravacoes em ordem, fora da interface; cada uma leva sua copia.
        void SaveRemotePlay()
        {
            var copy = remoteSettings.Copy(); var store = remoteStore;
            Func<Exception> save = delegate { try { store.Save(copy); return null; } catch (Exception ex) { return ex; } };
            if (verify) { RemoteSaved(save()); return; }
            remoteSaves = remoteSaves.ContinueWith(delegate { var error = save(); Dispatch(delegate { RemoteSaved(error); }); });
        }
        void RemoteSaved(Exception error)
        {
            if (error == null)
            {
                // Cada gravacao leva tudo: a que da certo tambem salva o que tinha falhado antes.
                if (remoteUnsaved != null) FinishFeedback(remoteUnsaved, "As mudanças foram salvas.", FeedbackKind.Success);
                remoteUnsaved = null; return;
            }
            WriteLog("remote play: preferencias nao gravadas | " + error.GetType().Name);
            remoteUnsaved = NewFeedback("A mudança vale agora, mas não foi salva neste PC.", FeedbackKind.Warning, RemotePlayScope);
        }

        void OpenRemoteAdministration(RemotePlayPage page)
        {
            string url = remotePlay.Provider.AdministrationUrl(remotePlay.Current, page);
            if (url == null) { Feedback("O endereço da administração do Sunshine não está disponível.", FeedbackKind.Error); return; }
            OpenRemoteUrl(url, "a administração do Sunshine", page.ToString());
        }
        void OpenRemoteGuide() { OpenRemoteUrl(RemoteGuideUrl, "o guia do Sunshine", "guia"); }
        void OpenRemoteUrl(string url, string label, string logged)
        {
            var browse = remoteBrowse; string route = null; Exception error = null;
            ThreadStart work = delegate { try { route = browse(url); } catch (Exception ex) { error = ex; } };
            Action done = delegate {
                if (error != null)
                {
                    WriteLog("remote play: navegador nao abriu | " + logged + " | " + error.GetType().Name);
                    // O texto vai para o historico e o log: um endereco de rede configurado no Sunshine fica fora dele.
                    bool plain = Uri.CheckHostName(new Uri(url).Host) == UriHostNameType.Dns;
                    NewFeedback("Não foi possível abrir " + label + "." + (plain ? " No navegador deste PC, use " + url : ""), FeedbackKind.Error,
                        RemotePlayScope); return;
                }
                WriteLog("remote play: navegador | " + logged + " | " + route);
                if (window.IsVisible) Hide();
            };
            if (verify) { work(); done(); return; }
            // O objeto do shell exige uma thread STA.
            var thread = new Thread(delegate() { work(); Dispatch(done); }) { IsBackground = true, Name = "XGBP remote play navegador" };
            thread.SetApartmentState(ApartmentState.STA); thread.Start();
        }

        void AskRemoteStart() { remoteConfirm = "start"; RebuildRemotePlay("rp-start-cancel"); ActionSound("lista"); }
        // Aceitar o pedido nao prova nada: o aviso so termina com uma leitura "Pronto" ou no prazo do proprio aviso.
        void StartRemoteHost()
        {
            remoteConfirm = null;
            if (remoteStartNotice != null) return;
            var host = remotePlay.Current;
            var notice = BeginFeedback("Iniciando o Sunshine…", RemotePlayScope, RemoteStartSeconds);
            remoteStartNotice = notice;
            WriteLog("remote play: inicio do host pedido");
            bool sent = remotePlay.Run(p => p.Start(host), delegate(Exception error) {
                if (error != null)
                {
                    remoteStartNotice = null; WriteLog("remote play: inicio recusado | " + error.GetType().Name);
                    FinishFeedback(notice, "Não foi possível iniciar o Sunshine. Abra-o pelo menu Iniciar do Windows.", FeedbackKind.Error);
                }
                // Sem puxar o foco: a pessoa pode ter ido para outra pagina enquanto o pedido corria.
                remotePlay.Refresh(); RenderRemotePlay();
            });
            if (!sent) { remoteStartNotice = null; FinishFeedback(notice, "Aguarde a ação anterior terminar.", FeedbackKind.Info); }
            RebuildRemotePlay("rp-host");
        }
        void CheckRemoteStart()
        {
            if (remoteStartNotice == null) return;
            // Prazo vencido: RenderFeedback ja trocou o aviso por "sem confirmacao". Aqui so libera o botao.
            if (remoteStartNotice.Kind != FeedbackKind.Pending || feedbackNow() >= remoteStartNotice.Deadline) { remoteStartNotice = null; return; }
            if (remotePlay.Current.State != RemotePlayHostState.Ready) return;
            FinishFeedback(remoteStartNotice, "Sunshine pronto.", FeedbackKind.Success); remoteStartNotice = null;
        }
        void FindRemoteFolder()
        {
            string found = null;
            bool sent = remotePlay.Run(p => found = p.FindRunningFolder(), delegate(Exception error) {
                if (error != null || !RemotePlayStore.LocalFolder(found))
                {
                    WriteLog("remote play: pasta do programa aberto nao encontrada" + (error == null ? "" : " | " + error.GetType().Name));
                    NewFeedback("Nenhum Sunshine aberto foi encontrado, ou o Windows não informou a pasta dele.", FeedbackKind.Attention, RemotePlayScope);
                        return;
                }
                remoteSettings.HostFolder = found; SaveRemotePlay();
                remotePlay.Configure(true, found); remotePlay.Refresh(); RenderRemotePlay();
                NewFeedback("Pasta do Sunshine guardada, só para leitura.", FeedbackKind.Success, RemotePlayScope);
            });
            if (!sent) Feedback("Aguarde a ação anterior terminar.");
        }
        void ForgetRemoteFolder()
        {
            remoteSettings.HostFolder = null; SaveRemotePlay();
            remotePlay.Configure(true, null); remotePlay.Refresh(); RebuildRemotePlay("rp-enabled");
        }
        // Encerrar a barra nao encerra o Sunshine: so termina a leitura e conclui as gravacoes pendentes.
        void StopRemotePlay()
        {
            remoteTimer.Stop(); StopRemotePads();
            if (remotePlay == null) return;
            if (remoteSlider) { remoteSlider = false; SaveRemotePlay(); }
            remoteSaveTimer.Stop(); remotePlay.Dispose();
            if (!remoteSaves.Wait(2000)) WriteLog("remote play: gravacao pendente ao encerrar");
        }
    }
}
