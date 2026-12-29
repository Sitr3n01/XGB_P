// Remote Play (ADR 0120): estados observados do host. Cada campo diz de onde veio; o que nao foi lido fica nulo ou Unknown,
// nunca zero nem "conectado". Desejado (perfil), anunciado (host) e efetivo (cliente) sao coisas diferentes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace XGBP.RemotePlay
{
    public enum RemotePlayHostState { Disabled, NotInstalled, Stopped, Starting, Unavailable, Ready, Error, Unknown }
    // AppOpen: ha um aplicativo aberto pelo host. O protocolo local nao informa se alguem esta assistindo.
    public enum RemotePlaySession { Unknown, NoApp, AppOpen }
    public enum RemotePlayService { Unreadable, Missing, Stopped, Starting, Running, Stopping }
    public enum RemotePlayReason { None, NoReply, NotListening, Refused, Unrecognized, OtherServer, HttpError, ReadFailed, Stuck }
    public enum RemotePlayCodec { Auto, Hevc, Av1, H264 }

    [Flags]
    public enum RemotePlayCodecs { None = 0, H264 = 1, Hevc = 2, Hevc10 = 4, Av1 = 8, Av110 = 16 }

    // O que o provider sabe fazer nesta versao; a interface so mostra acoes com a capacidade correspondente.
    public sealed class RemotePlayCapabilities
    {
        public bool OpensAdministration, StartsHost, ReportsAppOpen, ReportsStreaming, ReportsPairedDevices, ReportsConnectedDevices, ReportsStatistics;
    }

    // Opcoes de tela do host lidas do arquivo de configuracao. Known=false: arquivo ilegivel; nada e presumido.
    public sealed class RemotePlayDisplayPolicy
    {
        public bool Known;
        public string Configuration = "disabled", Resolution = "auto", RefreshRate = "auto", Hdr = "auto";
        public bool RevertOnDisconnect;
        public bool ChoosesScreen; // output_name preenchido: o identificador fica so no Sunshine
        // So "disabled" desliga tudo. verify_only nao liga nem desliga telas, mas resolucao, taxa e HDR continuam valendo (src/display_device.cpp).
        bool Active { get { return Known && Configuration != "disabled" && Configuration != "unknown"; } }
        public bool ChangesDisplay
        { get { return Active && (Configuration != "verify_only" || Resolution != "disabled" || RefreshRate != "disabled" || Hdr != "disabled"); } }
        public bool FollowsClientResolution { get { return Active && Resolution == "auto"; } }
    }

    public sealed class RemotePlayHostSnapshot
    {
        public RemotePlayHostState State = RemotePlayHostState.Unknown;
        public RemotePlaySession Session = RemotePlaySession.Unknown;
        public RemotePlayReason Reason = RemotePlayReason.None;
        public RemotePlayService Service = RemotePlayService.Unreadable;
        public RemotePlayDisplayPolicy Display = new RemotePlayDisplayPolicy();
        // Sessao de transmissao aberta agora (ADR 0121). Nulo: nao confirmado. Nao diz qual aparelho, nem se a imagem chega.
        public bool? Streaming;
        public RemotePlayCodecs? Codecs;       // nulo: nao anunciado
        public string Folder;                  // so para a interface local; nunca vai para o log
        public string Source = "";             // servico, pasta padrao, pasta escolhida ou programa aberto
        public string Version = "";            // versao do arquivo instalado
        public bool VersionChecked;            // igual a versao cujo codigo foi conferido
        public bool Portable;                  // sem servico do Windows
        public int Port, AdminPort;
        public string AdminHost = "localhost";
        public bool AdminListening, CanStart, UpnpEnabled;
        public int? MaxBitrateKbps;            // nulo: configuracao ilegivel; 0: sem limite
        public DateTime ObservedAt = DateTime.MinValue, LastReadyAt = DateTime.MinValue;
        public long ElapsedMs;

        public bool Installed { get { return State != RemotePlayHostState.Disabled && State != RemotePlayHostState.NotInstalled; } }

        // Para o log: sem pasta, endereco, nome do PC ou identificador do host.
        public string Describe()
        {
            var text = new StringBuilder("estado=" + State + "; sessao=" + Session + "; transmissao=" +
                (Streaming.HasValue ? Streaming.Value ? "aberta" : "nenhuma" : "nao confirmada") + "; servico=" + Service);
            if (Reason != RemotePlayReason.None) text.Append("; motivo=" + Reason);
            if (Source.Length > 0) text.Append("; origem=" + Source);
            if (Version.Length > 0) text.Append("; versao=" + Version + (VersionChecked ? "" : " (nao conferida)"));
            if (Port > 0) text.Append("; porta=" + Port.ToString(CultureInfo.InvariantCulture));
            text.Append("; admin em escuta=" + (AdminListening ? "sim" : "nao"));
            text.Append("; codecs=" + (Codecs.HasValue ? Codecs.Value.ToString() : "nao anunciados"));
            text.Append("; tela=" + (Display.Known ? Display.Configuration : "ilegivel"));
            return text.ToString();
        }
        public RemotePlayHostSnapshot Copy() { return (RemotePlayHostSnapshot)MemberwiseClone(); }
    }

    public static class RemotePlayText
    {
        public static string Codecs(RemotePlayCodecs value)
        {
            var names = new List<string>();
            if ((value & RemotePlayCodecs.H264) != 0) names.Add("H.264");
            if ((value & RemotePlayCodecs.Hevc) != 0) names.Add((value & RemotePlayCodecs.Hevc10) != 0 ? "HEVC (com 10 bits)" : "HEVC");
            if ((value & RemotePlayCodecs.Av1) != 0) names.Add((value & RemotePlayCodecs.Av110) != 0 ? "AV1 (com 10 bits)" : "AV1");
            return names.Count == 0 ? "nenhum" : string.Join(", ", names.ToArray());
        }
        public static string Codec(RemotePlayCodec codec)
        {
            return codec == RemotePlayCodec.Hevc ? "HEVC" : codec == RemotePlayCodec.Av1 ? "AV1, reserva HEVC" : codec == RemotePlayCodec.H264 ? "H.264" :
                "Automático";
        }
        public static string CodecShort(RemotePlayCodec codec)
        {
            return codec == RemotePlayCodec.Hevc ? "HEVC" : codec == RemotePlayCodec.Av1 ? "AV1/HEVC" : codec == RemotePlayCodec.H264 ? "H.264" : "auto";
        }
        // 16:9, 19,5:9 e as demais pela razao com uma casa.
        public static string Aspect(int width, int height)
        {
            if (width <= 0 || height <= 0) return "";
            double ratio = 9.0 * width / height;
            double rounded = Math.Round(ratio * 2) / 2;
            string text = (Math.Abs(ratio - rounded) < .1 ? rounded : Math.Round(ratio, 1)).ToString("0.#", CultureInfo.InvariantCulture);
            return text.Replace('.', ',') + ":9";
        }
        // Parte da imagem sem conteudo quando uma proporcao e encaixada na outra, sem cortar nem esticar.
        public static int BarsPercent(int w1, int h1, int w2, int h2)
        {
            if (w1 <= 0 || h1 <= 0 || w2 <= 0 || h2 <= 0) return 0;
            double a = (double)w1 / h1, b = (double)w2 / h2;
            return (int)Math.Round(100 * (1 - Math.Min(a, b) / Math.Max(a, b)));
        }
        public static bool SameAspect(int w1, int h1, int w2, int h2)
        {
            if (w1 <= 0 || h1 <= 0 || w2 <= 0 || h2 <= 0) return true; // sem medida, nada a afirmar
            return Math.Abs((double)w1 / h1 - (double)w2 / h2) < .03;
        }
    }
}
