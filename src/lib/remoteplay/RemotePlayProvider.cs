// Contratos do Remote Play (ADR 0120). A interface conhece so IRemotePlayProvider; rede, registro, servico e processo ficam
// atras de IRemotePlayMachine e IRemotePlayTransport, trocados por substitutos nos testes.
using System;
using System.Net;
using System.Threading;

namespace XGBP.RemotePlay
{
    public interface IRemotePlayProvider
    {
        string Name { get; }
        RemotePlayCapabilities Capabilities { get; }
        // Bloqueante: roda em worker. Nunca lanca por ausencia do host; cancelamento lanca OperationCanceledException.
        RemotePlayHostSnapshot Read(string folder, CancellationToken ct);
        // Endereco de uma pagina oficial de administracao, so com destino conhecido. Nulo: pagina nao suportada.
        string AdministrationUrl(RemotePlayHostSnapshot host, RemotePlayPage page);
        // Pede a inicializacao pelo caminho oficial. O retorno nao confirma que o host subiu: so uma leitura nova confirma.
        void Start(RemotePlayHostSnapshot host);
        // Pasta do host que esta aberto agora (versao portatil), ou nulo.
        string FindRunningFolder();
    }
    public enum RemotePlayPage { Home, Pairing, Clients, Settings, Applications }

    public enum RemotePlayReplyKind { Ok, TimedOut, Refused, Http, TooLarge, Failed }
    public sealed class RemotePlayReply
    {
        public RemotePlayReplyKind Kind = RemotePlayReplyKind.Failed;
        public int Status;
        public string Body, Detail;
    }
    public interface IRemotePlayTransport
    {
        // Um GET sem redirecionamento, proxy ou credencial, para um endereco deste PC.
        RemotePlayReply Get(IPAddress address, int port, string path, int timeoutMs, CancellationToken ct);
    }

    public sealed class RemotePlayInstall
    {
        public string Folder, Source, Version = "";
        public bool FromService; // caminho lido em HKLM: unico aceito para iniciar o host
    }
    // Leituras do Windows. Nenhum metodo escreve; Launch e a unica acao e so recebe o executavel vindo do servico.
    public interface IRemotePlayMachine
    {
        RemotePlayInstall FindInstall(string preferredFolder);
        RemotePlayService Service();
        bool ProcessRunning();
        string ProcessFolder();
        bool Listening(IPAddress address, int port);
        // Porta UDP aberta pelo proprio host. Falso: ninguem a abriu. Nulo: outro programa, ou o Windows nao informou.
        bool? HostOwnsUdp(int port);
        bool IsLocalAddress(IPAddress address);
        // Nulo: sem permissao ou ilegivel. Vazio: arquivo ausente, valem os padroes documentados.
        string ReadHostConfiguration(string folder);
        void Launch(string executable, string arguments);
    }
}
