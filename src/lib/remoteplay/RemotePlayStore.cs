// Preferencias do Remote Play (ADR 0120), em settings\remoteplay.json. Sem senha, PIN, endereco ou identificador do host.
// Arquivo invalido ou de versao mais nova nunca e sobrescrito na abertura; o original e guardado antes da proxima gravacao.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace XGBP.RemotePlay
{
    [DataContract]
    public sealed class RemotePlaySettings
    {
        [DataMember(IsRequired = true)] public int Version = RemotePlayStore.CurrentVersion;
        [DataMember] public bool Enabled;               // opt-in: ausente e desligado
        [DataMember] public bool OpenBar;               // ADR 0123: o controle do aparelho abre a barra; ausente e desligado
        [DataMember] public string HostFolder;          // so leitura de versao e configuracao; nunca executada
        [DataMember] public List<RemotePlayDevice> Devices;
        public RemotePlaySettings Copy()
        {
            using (var memory = new MemoryStream())
            {
                var json = new DataContractJsonSerializer(typeof(RemotePlaySettings));
                json.WriteObject(memory, this); memory.Position = 0;
                return (RemotePlaySettings)json.ReadObject(memory);
            }
        }
    }

    public interface IRemotePlayStore
    {
        RemotePlaySettings Load();
        void Save(RemotePlaySettings settings);
        string Problem { get; }
    }

    public sealed class RemotePlayStore : IRemotePlayStore
    {
        public const int CurrentVersion = 1;
        const int MaxBytes = 256 * 1024;
        readonly string path;
        bool keepOriginal, newer;
        public string Problem { get; private set; }
        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XGB_P", "settings", "remoteplay.json"); }
        }
        public RemotePlayStore(string path) { this.path = Path.GetFullPath(path); }

        public RemotePlaySettings Load()
        {
            Problem = null; keepOriginal = newer = false;
            try { return Sanitize(Read(path) ?? Fresh()); }
            catch (NotSupportedException) { newer = true; Problem = "gravado por uma versao mais nova; preferencias nao serao salvas"; return Fresh(); }
            catch (Exception ex)
            {
                keepOriginal = true; Problem = "arquivo invalido (" + ex.GetType().Name + ")";
                try { var backup = Read(path + ".bak"); if (backup != null) { Problem += "; backup usado"; return Sanitize(backup); } }
                catch (Exception) { }
                Problem += "; padrao usado, integracao desligada";
                return Fresh();
            }
        }
        static RemotePlaySettings Fresh() { return new RemotePlaySettings { Devices = RemotePlayCatalog.Defaults() }; }
        static RemotePlaySettings Read(string file)
        {
            if (!File.Exists(file)) return null;
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length > MaxBytes) throw new InvalidDataException("Preferencias grandes demais.");
                var value = new DataContractJsonSerializer(typeof(RemotePlaySettings)).ReadObject(stream) as RemotePlaySettings;
                if (value == null || value.Version < 1) throw new InvalidDataException("Preferencias sem versao.");
                if (value.Version > CurrentVersion) throw new NotSupportedException("Versao mais nova.");
                return value;
            }
        }
        // Dados do disco nao sao confiaveis: IDs repetidos, valores fora das opcoes e pastas remotas saem aqui.
        static RemotePlaySettings Sanitize(RemotePlaySettings value)
        {
            if (value.Devices == null) value.Devices = RemotePlayCatalog.Defaults();
            var kept = new List<RemotePlayDevice>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var device in value.Devices)
            {
                if (device == null || kept.Count >= RemotePlayCatalog.MaxDevices) continue;
                Guid id;
                if (!Guid.TryParseExact(device.Id ?? "", "N", out id) || !seen.Add(device.Id)) { device.Id = Guid.NewGuid().ToString("N");
                    seen.Add(device.Id); }
                RemotePlayCatalog.Normalize(device);
                device.Name = RemotePlayCatalog.UniqueName(device.Name, kept, device);
                kept.Add(device);
            }
            value.Devices = kept;
            if (!LocalFolder(value.HostFolder)) value.HostFolder = null;
            return value;
        }
        // So pasta local absoluta (X:\...): caminho de rede faria a leitura depender de outro computador.
        public static bool LocalFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || folder.Length < 3 || folder.Length > 240) return false;
            if (!char.IsLetter(folder[0]) || folder[1] != ':' || folder[2] != '\\' || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
            try { return string.Equals(Path.GetFullPath(folder).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
        public void Save(RemotePlaySettings settings)
        {
            if (newer) throw new IOException("As preferências foram gravadas por uma versão mais nova do XGB_P e não serão alteradas.");
            settings.Version = CurrentVersion;
            if (keepOriginal && File.Exists(path))
            {
                string saved = path + ".invalido";
                if (File.Exists(saved)) File.Delete(saved);
                File.Move(path, saved);
            }
            XGBP.Games.GameFiles.Write(path, settings);
            keepOriginal = false;
        }
    }
}
