// Leitura das duas fontes do Sunshine, conferidas no codigo oficial v2026.914.233613 (ADR 0120):
// - GET /serverinfo (src/nvhttp.cpp): XML do protocolo GameStream, o mesmo que todo cliente Moonlight le antes de parear.
//   Nao e API publica documentada. Por HTTP, PairStatus e sempre 0 e state so diz se ha um aplicativo aberto.
// - sunshine.conf (src/config.cpp, docs/configuration.md): so as chaves abaixo; o resto do arquivo e ignorado.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace XGBP.RemotePlay
{
    public sealed class SunshineServerInfo
    {
        const int MaxCharacters = 65536;
        public RemotePlaySession Session = RemotePlaySession.Unknown;
        public RemotePlayCodecs? Codecs;
        public RemotePlayReason Problem = RemotePlayReason.None;

        public static SunshineServerInfo Parse(string xml)
        {
            var fields = Fields(xml);
            if (fields == null) return Bad(RemotePlayReason.Unrecognized);
            string state = Value(fields, "state"), status = Value(fields, "@status_code");
            if (status != "200" || state == null) return Bad(RemotePlayReason.Unrecognized);
            // Outros hosts GameStream respondem no mesmo endereco com outros nomes de estado.
            if (!state.StartsWith("SUNSHINE_SERVER_", StringComparison.Ordinal)) return Bad(RemotePlayReason.OtherServer);
            int app;
            if (!Number(Value(fields, "currentgame"), out app)) return Bad(RemotePlayReason.Unrecognized);
            var info = new SunshineServerInfo();
            // Os dois campos precisam concordar; um estado novo ou contraditorio fica como desconhecido.
            if (state == "SUNSHINE_SERVER_FREE" && app == 0) info.Session = RemotePlaySession.NoApp;
            else if (state == "SUNSHINE_SERVER_BUSY" && app > 0) info.Session = RemotePlaySession.AppOpen;
            int flags;
            if (Number(Value(fields, "ServerCodecModeSupport"), out flags) && flags > 0) info.Codecs = Flags(flags);
            return info;
        }
        static SunshineServerInfo Bad(RemotePlayReason reason) { return new SunshineServerInfo { Problem = reason }; }

        // Constantes SCM_* do Moonlight (moonlight-common-c, Limelight.h).
        static RemotePlayCodecs? Flags(int flags)
        {
            var result = RemotePlayCodecs.None;
            if ((flags & 0x1) != 0) result |= RemotePlayCodecs.H264;
            if ((flags & 0x100) != 0) result |= RemotePlayCodecs.Hevc;
            if ((flags & 0x200) != 0) result |= RemotePlayCodecs.Hevc10;
            if ((flags & 0x10000) != 0) result |= RemotePlayCodecs.Av1;
            if ((flags & 0x20000) != 0) result |= RemotePlayCodecs.Av110;
            return result == RemotePlayCodecs.None ? (RemotePlayCodecs?)null : result;
        }
        static bool Number(string text, out int value) { return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value); }
        static string Value(Dictionary<string, string> fields, string key) { string value; return fields.TryGetValue(key, out value) ? value : null; }

        // Filhos diretos de <root>. Sem DTD, entidades ou recursos externos; documento limitado.
        static Dictionary<string, string> Fields(string xml)
        {
            if (string.IsNullOrEmpty(xml) || xml.Length > MaxCharacters) return null;
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxCharacters,
                IgnoreComments = true, IgnoreWhitespace = true };
            try
            {
                using (var reader = XmlReader.Create(new StringReader(xml), settings))
                {
                    if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "root") return null;
                    var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                    fields["@status_code"] = reader.GetAttribute("status_code");
                    string name = null;
                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element && reader.Depth == 1) name = reader.IsEmptyElement ? null : reader.Name;
                        else if (reader.NodeType == XmlNodeType.Text && reader.Depth == 2 && name != null &&
                            !fields.ContainsKey(name)) fields[name] = reader.Value.Trim();
                    }
                    return fields;
                }
            }
            catch (XmlException) { return null; }
        }
    }

    public sealed class SunshineConfiguration
    {
        public const int DefaultPort = 47989, MinPort = 1029, MaxPort = 65514; // docs/configuration.md, "port"
        public bool Known;
        public int Port = DefaultPort;
        public string BindAddress = "";
        public bool Upnp;
        public int MaxBitrateKbps;
        public RemotePlayDisplayPolicy Display = new RemotePlayDisplayPolicy();

        // text nulo: arquivo ilegivel (padroes so para a porta, Known=false). Vazio: arquivo ausente, valem os padroes.
        public static SunshineConfiguration Parse(string text)
        {
            var result = new SunshineConfiguration();
            if (text == null) return result;
            result.Known = result.Display.Known = true;
            var values = Read(text); string value; int number;
            if (values.TryGetValue("port", out value) && Number(value, out number) && number >= MinPort && number <= MaxPort) result.Port = number;
            if (values.TryGetValue("bind_address", out value)) result.BindAddress = value;
            if (values.TryGetValue("upnp", out value)) result.Upnp = On(value);
            if (values.TryGetValue("max_bitrate", out value) && Number(value, out number) && number > 0) result.MaxBitrateKbps = number;
            var d = result.Display;
            d.Configuration = Choice(values, "dd_configuration_option", d.Configuration, "disabled", "verify_only", "ensure_active", "ensure_primary",
                "ensure_only_display");
            d.Resolution = Choice(values, "dd_resolution_option", d.Resolution, "disabled", "auto", "manual");
            d.RefreshRate = Choice(values, "dd_refresh_rate_option", d.RefreshRate, "disabled", "auto", "manual");
            d.Hdr = Choice(values, "dd_hdr_option", d.Hdr, "disabled", "auto");
            if (values.TryGetValue("dd_config_revert_on_disconnect", out value)) d.RevertOnDisconnect = On(value);
            d.ChoosesScreen = values.ContainsKey("output_name");
            return result;
        }
        // Mesmas regras do Sunshine: '#' inicia comentario, espacos em volta sao ignorados e vale a primeira ocorrencia da chave.
        static Dictionary<string, string> Read(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string raw in text.Split('\n'))
            {
                int comment = raw.IndexOf('#');
                string line = (comment >= 0 ? raw.Substring(0, comment) : raw).Trim();
                int equal = line.IndexOf('=');
                if (equal <= 0) continue;
                string key = line.Substring(0, equal).Trim(), value = line.Substring(equal + 1).Trim();
                if (value.Length > 0 && !values.ContainsKey(key)) values[key] = value;
            }
            return values;
        }
        static bool Number(string value, out int number)
        { return int.TryParse(value.Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out number); }
        // Mesma regra de to_bool (src/config.cpp): estas palavras, em minusculas, ou qualquer valor com o digito 1.
        static bool On(string value)
        { return Array.IndexOf(new[] { "true", "yes", "enable", "enabled", "on" }, value) >= 0 || value.IndexOf('1') >= 0; }
        static string Choice(Dictionary<string, string> values, string key, string fallback, params string[] known)
        {
            string value;
            if (!values.TryGetValue(key, out value)) return fallback;
            return Array.IndexOf(known, value) >= 0 ? value : "unknown";
        }
    }
}
