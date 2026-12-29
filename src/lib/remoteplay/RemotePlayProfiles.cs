// Perfis de cliente (ADR 0120): cadastro local com os valores que a pessoa escolhe no Moonlight. A barra nao os aplica no
// cliente e nao os trata como negociados. As sugestoes sao pontos de partida para teste, nao promessa de desempenho.
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace XGBP.RemotePlay
{
    [DataContract]
    public sealed class RemotePlayProfile
    {
        [DataMember] public int Width = 1920;
        [DataMember] public int Height = 1080;
        [DataMember] public int Fps = 60;
        [DataMember] public int Codec = (int)RemotePlayCodec.Hevc;
        [DataMember] public int BitrateMbps = 20;
        [DataMember] public bool Hdr;
        [DataMember] public bool FollowClient; // preferencia: o host acompanhar a resolucao do cliente
        public RemotePlayCodec CodecChoice { get { return (RemotePlayCodec)Codec; } }
        public RemotePlayProfile Copy() { return (RemotePlayProfile)MemberwiseClone(); }
        public bool Same(RemotePlayProfile o)
        {
            return o != null && Width == o.Width && Height == o.Height && Fps == o.Fps && Codec == o.Codec && BitrateMbps == o.BitrateMbps &&
                Hdr == o.Hdr && FollowClient == o.FollowClient;
        }
        public string Summary() { return Height + "p" + Fps + " · " + RemotePlayText.CodecShort(CodecChoice); }
    }

    public enum RemotePlayResult { Untested, Approved, Failed }

    // Cadastro local. Id e aleatorio e so vale neste PC: nao e a identidade do cliente no host.
    [DataContract]
    public sealed class RemotePlayDevice
    {
        [DataMember] public string Id;
        [DataMember] public string Kind;
        [DataMember] public string Name;
        [DataMember] public bool Edited;
        [DataMember] public RemotePlayProfile Profile;
        // Resultado do teste feito pela pessoa, para os valores atuais do perfil. A barra nunca preenche sozinha.
        [DataMember] public int Result;
        [DataMember] public string ResultOn; // aaaa-MM-dd
        public RemotePlayResult ResultChoice { get { return (RemotePlayResult)Result; } }
        public void Judge(RemotePlayResult result, DateTime today)
        { Result = (int)result; ResultOn = result == RemotePlayResult.Untested ? null : today.ToString("yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture); }
        // Valores novos ainda nao foram testados: a avaliacao antiga nao vale para eles.
        public void Changed() { Edited = true; Judge(RemotePlayResult.Untested, DateTime.MinValue); }
        public string Status()
        {
            if (ResultChoice == RemotePlayResult.Approved) return "aprovado";
            if (ResultChoice == RemotePlayResult.Failed) return "falhou";
            return Edited ? "" : "sugestão";
        }
    }

    public sealed class RemotePlaySuggestion
    {
        public string Label;
        public RemotePlayProfile Profile;
    }

    // Limites conhecidos do tipo de aparelho. Zero ou nulo: desconhecido, sem aviso.
    public sealed class RemotePlayKind
    {
        public string Key, Name, Output;
        public int MaxFps, Max4kFps;
        public string MaxFpsNote, Max4kNote, Av1Note;
        public RemotePlaySuggestion[] Suggestions;
    }

    public static class RemotePlayCatalog
    {
        public const int MinBitrate = 5, MaxBitrate = 150, BitrateStep = 5, MaxDevices = 12, MaxName = 40;
        public static readonly int[][] Resolutions = {
            new[] { 1280, 720 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 }, new[] { 2340, 1080 }, new[] { 3120, 1440 } };
        public static readonly int[] FrameRates = { 30, 60, 90, 120 };

        const string TvLimit = "A TV deste perfil é tratada como 4K a 60 Hz. Confirme a saída HDMI real antes de contar com mais.";
        // Celular primeiro. Os valores sao pontos de partida; cada aparelho vira um perfil editavel.
        public static readonly RemotePlayKind[] Kinds = {
            new RemotePlayKind { Key = "phone", Name = "Celular", Output = "Tela do celular", MaxFps = 120,
                Suggestions = new[] {
                    Suggest("Equilibrado · 1080p60", 2340, 1080, 60, RemotePlayCodec.Av1, 25),
                    Suggest("Resposta rápida · 1080p120", 2340, 1080, 120, RemotePlayCodec.Av1, 40),
                    Suggest("Qualidade · 1440p120", 3120, 1440, 120, RemotePlayCodec.Av1, 55) } },
            new RemotePlayKind { Key = "phone-tv", Name = "Celular na TV", Output = "TV por modo desktop ou HDMI", MaxFps = 60, MaxFpsNote = TvLimit,
                Suggestions = new[] {
                    Suggest("1440p60 · 35 Mbps", 2560, 1440, 60, RemotePlayCodec.Av1, 35),
                    Suggest("4K60 · 50 Mbps", 3840, 2160, 60, RemotePlayCodec.Av1, 50) } },
            new RemotePlayKind { Key = "mobile", Name = "Outro celular ou tablet", Output = "Moonlight para Android ou iOS",
                Suggestions = new[] { Suggest("1080p60 · 20 Mbps", 1920, 1080, 60, RemotePlayCodec.Auto, 20) } },
            new RemotePlayKind { Key = "computer", Name = "Computador", Output = "Moonlight para PC",
                Suggestions = new[] { Suggest("1080p60 · 20 Mbps", 1920, 1080, 60, RemotePlayCodec.Auto, 20) } },
            new RemotePlayKind { Key = "notebook-tv", Name = "Notebook na TV", Output = "TV pela HDMI do notebook", MaxFps = 60, MaxFpsNote = TvLimit,
                Max4kFps = 30, Max4kNote = "Muitos notebooks só enviam 4K a 30 Hz pela HDMI. Para 60 FPS, use 1080p.",
                Av1Note = "Placas mais antigas não decodificam AV1 por hardware. Prefira HEVC.",
                Suggestions = new[] {
                    Suggest("1080p60 · 20 Mbps", 1920, 1080, 60, RemotePlayCodec.Hevc, 20),
                    Suggest("4K30 · 30 Mbps", 3840, 2160, 30, RemotePlayCodec.Hevc, 30) } },
            new RemotePlayKind { Key = "notebook", Name = "Notebook", Output = "Tela do notebook",
                Av1Note = "Placas mais antigas não decodificam AV1 por hardware. Prefira HEVC.",
                Suggestions = new[] { Suggest("1080p60 · 20 Mbps", 1920, 1080, 60, RemotePlayCodec.Hevc, 20) } } };

        static RemotePlaySuggestion Suggest(string label, int width, int height, int fps, RemotePlayCodec codec, int mbps)
        {
            return new RemotePlaySuggestion { Label = label, Profile = new RemotePlayProfile {
                Width = width, Height = height, Fps = fps, Codec = (int)codec, BitrateMbps = mbps } };
        }
        public static RemotePlayKind Kind(string key) { return Array.Find(Kinds, k => k.Key == key) ?? Array.Find(Kinds, k => k.Key == "computer"); }

        public static RemotePlayDevice Create(string kind, IList<RemotePlayDevice> existing)
        {
            var type = Kind(kind);
            return new RemotePlayDevice { Id = Guid.NewGuid().ToString("N"), Kind = type.Key, Name = UniqueName(type.Name, existing, null),
                Profile = type.Suggestions[0].Profile.Copy() };
        }
        // Cadastros iniciais: sugestoes editaveis, nunca aparelhos descobertos.
        public static List<RemotePlayDevice> Defaults()
        {
            var list = new List<RemotePlayDevice>();
            foreach (var kind in new[] { "phone", "phone-tv" }) list.Add(Create(kind, list));
            return list;
        }
        public static string UniqueName(string wanted, IList<RemotePlayDevice> existing, RemotePlayDevice self)
        {
            string name = wanted;
            for (int n = 2; Taken(name, existing, self); n++) name = wanted + " " + n;
            return name;
        }
        static bool Taken(string name, IList<RemotePlayDevice> existing, RemotePlayDevice self)
        {
            if (existing != null) foreach (var d in existing) if (d != self && string.Equals(d.Name, name,
                StringComparison.CurrentCultureIgnoreCase)) return true;
            return false;
        }
        // Nomes prontos para escolher pelo controle, sem digitar.
        public static List<string> NameChoices(RemotePlayDevice device)
        {
            string kind = Kind(device.Kind).Name;
            var names = new List<string> { kind, kind + " · sala", kind + " · quarto" };
            if (!names.Contains(device.Name)) names.Insert(0, device.Name);
            return names;
        }

        // Valores fora das opcoes voltam a sugestao do tipo. Devolve true se algo foi corrigido.
        public static bool Normalize(RemotePlayDevice device)
        {
            var type = Kind(device.Kind); var safe = type.Suggestions[0].Profile; bool changed = device.Kind != type.Key;
            device.Kind = type.Key;
            if (device.Profile == null) { device.Profile = safe.Copy(); changed = true; }
            var p = device.Profile;
            if (!Array.Exists(Resolutions, r => r[0] == p.Width && r[1] == p.Height)) { p.Width = safe.Width; p.Height = safe.Height; changed = true; }
            if (Array.IndexOf(FrameRates, p.Fps) < 0) { p.Fps = safe.Fps; changed = true; }
            if (!Enum.IsDefined(typeof(RemotePlayCodec), p.Codec)) { p.Codec = safe.Codec; changed = true; }
            int mbps = Math.Max(MinBitrate, Math.Min(MaxBitrate, p.BitrateMbps));
            if (mbps != p.BitrateMbps) { p.BitrateMbps = mbps; changed = true; }
            DateTime day;
            bool dated = DateTime.TryParseExact(device.ResultOn ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out day);
            // Avaliacao de valores que acabaram de ser corrigidos, sem data ou desconhecida: volta a "nao testado".
            if (device.Result != 0 && (changed || !dated || !Enum.IsDefined(typeof(RemotePlayResult), device.Result)))
            { device.Judge(RemotePlayResult.Untested, DateTime.MinValue); changed = true; }
            string name = CleanName(device.Name);
            if (name.Length == 0) name = type.Name;
            if (name != device.Name) { device.Name = name; changed = true; }
            return changed;
        }
        static string CleanName(string value)
        {
            var text = new System.Text.StringBuilder();
            foreach (char c in value ?? "") if (!char.IsControl(c)) text.Append(c);
            string name = text.ToString().Trim();
            return name.Length > MaxName ? name.Substring(0, MaxName).Trim() : name;
        }

        // Avisos do perfil, comparando o desejado com o que foi mesmo lido. Sem leitura, nao ha aviso sobre o host.
        public static List<string> Warnings(RemotePlayDevice device, RemotePlayHostSnapshot host, HostDisplay display)
        {
            var notes = new List<string>(); var p = device.Profile; var type = Kind(device.Kind); var codec = p.CodecChoice;
            if (codec == RemotePlayCodec.Av1 && type.Av1Note != null) notes.Add(type.Av1Note);
            if (type.Max4kFps > 0 && p.Height >= 2160 && p.Fps > type.Max4kFps) notes.Add(type.Max4kNote);
            else if (type.MaxFps > 0 && p.Fps > type.MaxFps && type.MaxFpsNote != null) notes.Add(type.MaxFpsNote);
            if (p.Hdr && codec == RemotePlayCodec.H264) notes.Add("HDR pede HEVC ou AV1 de 10 bits; com H.264 a imagem fica em SDR.");
            if (host != null && host.State == RemotePlayHostState.Ready && host.Codecs.HasValue)
            {
                var have = host.Codecs.Value;
                if (codec == RemotePlayCodec.Av1 && (have & RemotePlayCodecs.Av1) == 0) notes.Add("O Sunshine não anuncia AV1 agora; o Moonlight deve usar " +
                    "HEVC.");
                if (codec == RemotePlayCodec.Hevc && (have & RemotePlayCodecs.Hevc) == 0) notes.Add("O Sunshine não anuncia HEVC agora.");
                if (p.Hdr && codec != RemotePlayCodec.H264 && (have & (RemotePlayCodecs.Hevc10 | RemotePlayCodecs.Av110)) == 0)
                    notes.Add("O Sunshine não anuncia 10 bits agora, então o HDR não deve ser oferecido.");
            }
            if (host != null && host.MaxBitrateKbps > 0 && host.MaxBitrateKbps < p.BitrateMbps * 1000)
                notes.Add("O Sunshine limita o bitrate a " + Math.Round(host.MaxBitrateKbps.Value / 1000.0, 1) + " Mbps.");
            bool follows = host != null && host.Display.FollowsClientResolution;
            if (p.FollowClient && host != null && host.Installed && !follows)
                notes.Add(host.Display.Known ? "A mudança de tela está desligada no Sunshine, então a tela do PC não acompanha este perfil." :
                    "Não foi possível ler se o Sunshine muda a tela do PC.");
            if (display != null && !(p.FollowClient && follows))
            {
                if (!RemotePlayText.SameAspect(p.Width, p.Height, display.Width, display.Height))
                    notes.Add("A tela do PC está em " + RemotePlayText.Aspect(display.Width, display.Height) + " e o perfil é " +
                        RemotePlayText.Aspect(p.Width, p.Height) + ": as faixas devem ocupar cerca de " +
                        RemotePlayText.BarsPercent(p.Width, p.Height, display.Width, display.Height) + "% da imagem.");
                else if (p.Height > display.Height)
                    notes.Add("A tela do PC está em " + display.Width + "×" + display.Height + ": o stream seria ampliado, sem mais detalhe no jogo.");
            }
            return notes;
        }
    }
}
