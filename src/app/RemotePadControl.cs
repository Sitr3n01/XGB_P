// Barra pelo controle do aparelho remoto (ADR 0123): opcao desligada de fabrica, no painel Remote Play. O modo Xbox, a opcao do
// desktop e o ciclo da Steam continuam iguais; aqui entram so quem comanda a barra e o que acontece quando a sessao acaba.
using System;
using System.Collections.Generic;
using XGBP.Input;
using XGBP.RemotePlay;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        const string LocalPads = "local", RemotePads = "remoto";
        RemotePadMonitor remotePads;
        RemoteSession remoteSession;
        // Substituivel: nulo na verificacao, que nunca toca sessao ou controle reais.
        Func<RemoteSession, RemotePadMonitor> remotePadCreate = null;
        Func<RemoteSession> remoteSessionCreate = delegate { return new RemoteSession(new WindowsRemoteSession()); };
        // Quem comanda a barra aberta. Nulo: ninguem ainda (Win+G, bandeja, mouse), e o primeiro controle usado assume.
        string padOwner, guideCycleDevice;
        readonly HashSet<string> remoteHeld = new HashSet<string>(StringComparer.Ordinal);

        static string PadSide(string device) { return RemotePadMonitor.IsRemote(device) ? RemotePads : LocalPads; }
        bool RemoteOwnsBar { get { return padOwner == RemotePads; } }
        void ClaimBar(string device, string how)
        {
            padOwner = PadSide(device);
            if (padOwner == RemotePads || remotePads != null) WriteLog("controle: a barra e do " + padOwner + " | " + how);
        }
        // So um lado navega de cada vez. O PS nao passa por aqui: qualquer controle pode fechar a barra.
        bool PadOwnsBar(ButtonEvent e)
        {
            if (e.Button == "PS" || !window.IsVisible || motionClosing) return true;
            if (padOwner == null && e.Down) ClaimBar(e.Device, "primeiro uso");
            return padOwner == null || padOwner == PadSide(e.Device);
        }

        bool RemotePadsWanted { get { return !disposed && remoteSettings != null && remoteSettings.Enabled && remoteSettings.OpenBar; } }
        void UpdateRemotePads()
        {
            if (!RemotePadsWanted) { StopRemotePads(); return; }
            if (remotePads != null || verify && remotePadCreate == null) return;
            remoteSession = remoteSessionCreate();
            var monitor = remotePadCreate != null ? remotePadCreate(remoteSession) : new RemotePadMonitor(remoteSession.Proven);
            monitor.Log += delegate(string text) { WriteLog(text); };
            // Um evento que ja estava na fila quando a opcao foi desligada nao vale mais.
            monitor.ButtonChanged += delegate(ButtonEvent e) { Dispatch(delegate { if (monitor == remotePads) RemotePadChanged(e); }); };
            monitor.DeviceLost += delegate(string device) { Dispatch(delegate { RemotePadLost(device); }); };
            monitor.Changed += delegate { Dispatch(delegate { RenderRemotePlay(); }); };
            remotePads = monitor;
            if (!verify) monitor.Start();
            WriteLog("controle remoto: opcao ligada; aguardando sessao");
        }
        void StopRemotePads()
        {
            var monitor = remotePads; if (monitor == null) return;
            monitor.Stop(); remotePads = null; remoteSession = null;
            WriteLog("controle remoto: leitura encerrada");
        }
        void RemotePadChanged(ButtonEvent e)
        {
            if (e.Down) remoteHeld.Add(e.Button); else remoteHeld.Remove(e.Button);
            OnController(e);
        }
        // Sumir nao prova soltura: nada e concluido, nem o segurar para fechar. A barra fica aberta para o controle local.
        void RemotePadLost(string device)
        {
            GuideDeviceLost(device);
            if (remoteHeld.Contains("X")) kbPressKey = null; // no teclado virtual, soltar o X digita a tecla
            foreach (string button in remoteHeld)
            {
                buttonsHeldAt.Remove(button);
                KeyboardController(new ButtonEvent { Device = device, Button = button, Down = false, Time = controllerNow() });
            }
            remoteHeld.Clear();
            if (!RemoteOwnsBar) return;
            padOwner = null; ClearHeld();
            WriteLog("controle: a barra ficou sem dono | " + device + " saiu");
        }

        void ToggleRemotePads()
        {
            remoteSettings.OpenBar = !remoteSettings.OpenBar;
            WriteLog("controle remoto: abrir a barra " + (remoteSettings.OpenBar ? "ligado" : "desligado"));
            SaveRemotePlay(); UpdateRemotePads(); RebuildRemotePlay("rp-openbar");
        }
        void BuildRemotePadSection()
        {
            Caption("CONTROLE DO CELULAR");
            var row = ToggleSetting(body, "Abrir a barra pelo celular", remoteSettings.OpenBar, "rp-openbar", ToggleRemotePads);
            row.ToolTip = "Durante uma sessão, o PS do controle ligado ao aparelho abre e fecha a barra. Fora de uma sessão, nada muda.";
            foreach (string note in RemotePadNotes()) ConnectionNote(note);
        }
        List<string> RemotePadNotes()
        {
            var notes = new List<string>();
            if (!remoteSettings.OpenBar)
            { notes.Add("Desligado: a barra ignora o controle ligado ao aparelho, mesmo durante uma sessão."); return notes; }
            var problem = remoteSession == null ? RemoteSessionProblem.None : remoteSession.Problem; int count = remotePads == null ? 0 : remotePads.Count;
            if (remotePads != null && remotePads.SessionOpen)
                notes.Add(count == 0 ? "Sessão aberta. Nenhum controle chegou do aparelho." :
                    "Controle do aparelho pronto: aperte PS para abrir ou fechar a barra.");
            else if (problem == RemoteSessionProblem.Version)
                notes.Add("Indisponível: só funciona com a versão conferida do Sunshine, instalado como serviço.");
            else if (problem == RemoteSessionProblem.Service) notes.Add("Indisponível: o serviço do Sunshine não está em execução.");
            else if (problem != RemoteSessionProblem.None) notes.Add("Sessão não confirmada: o controle do aparelho continua bloqueado.");
            else notes.Add("Aguardando uma sessão no Moonlight.");
            if (!launchPreferences.DesktopWinG) notes.Add("No desktop, ligue também \"Usar a barra no desktop\" nas Configurações.");
            notes.Add("O controle que abre a barra comanda até ela fechar. O PS de qualquer um fecha.");
            return notes;
        }
        string RemotePadSignature()
        {
            return "|" + remoteSettings.OpenBar + launchPreferences.DesktopWinG + (remotePads == null ? "" : remotePads.SessionOpen + "/" + remotePads.Count) +
                (remoteSession == null ? "" : "/" + remoteSession.Problem);
        }
        // De longe, quem confirma pode nao ter como ligar o PC de novo.
        void AddRemotePowerNote()
        {
            if (!RemoteOwnsBar) return;
            var note = Text("Você está usando o controle do aparelho. A transmissão vai terminar, e este PC pode não ligar de novo à distância.", 15,
                "AccentText");
            note.Margin = new System.Windows.Thickness(2, 0, 0, 10); body.Children.Add(note);
        }
    }
}
