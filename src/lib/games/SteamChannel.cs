// Canal rapido da Steam (ADR 0124): quando ele pode ser usado. Antes valia um unico steam.exe, por SHA-256, e a primeira
// atualizacao da Steam desligava o canal em silencio. Agora: assinatura da Valve, o canal presente no arquivo e uma prova real.
// A prova nasce de um /0 confirmado no log da Steam, que so limpa o layout. Sem ela, forcar e navegar seguem pelo protocolo.
using System;

namespace XGBP.Games
{
    public interface ISteamClientFiles
    {
        bool Stamp(string path, out long length, out long ticks);
        string Inspect(string path, out string sha256); // nulo: reconhecido; senao, o motivo
        string LoadProof();
        void SaveProof(string sha256); // nulo: esquecer
    }

    public sealed class SteamChannel
    {
        public const string NotInspected = "Steam ainda nao conferida", NotProven = "canal ainda nao provado nesta Steam",
            NoAnswer = "canal sem resposta nesta Steam";
        readonly ISteamClientFiles files;
        readonly object gate = new object();
        string path, sha, refusal;
        long length, ticks;
        bool inspected, proven, failed, trial, lastLocal;
        public SteamChannel(ISteamClientFiles files) { this.files = files; }

        // Por que o ultimo comando do ciclo nao foi pelo canal; nulo quando foi.
        public string SlowReason { get; private set; }
        // Le e confere o arquivo so quando ele muda. Fora da interface: custa cerca de 0,1 s na primeira vez.
        public void Prepare(string executable)
        {
            if (string.IsNullOrEmpty(executable)) return;
            lock (gate)
            {
                long size, time;
                if (Current(executable) || !files.Stamp(executable, out size, out time)) return;
                string found; refusal = files.Inspect(executable, out found);
                path = executable; length = size; ticks = time; sha = found; inspected = true; failed = false;
                proven = refusal == null && !string.IsNullOrEmpty(sha) && string.Equals(files.LoadProof(), sha, StringComparison.OrdinalIgnoreCase);
            }
        }
        bool Current(string executable)
        {
            long size, time;
            return inspected && string.Equals(path, executable, StringComparison.OrdinalIgnoreCase) && files.Stamp(executable, out size, out time) &&
                size == length && time == ticks;
        }
        // Nulo: pode usar o canal. input: comandos do ciclo da barra, que tem confirmacao; as paginas exigem o canal ja provado.
        public string Refusal(string executable, bool input)
        {
            lock (gate)
            {
                if (!Current(executable)) return NotInspected;
                if (refusal != null) return refusal;
                if (failed) return NoAnswer;
                return proven || input && trial ? null : NotProven;
            }
        }
        // Ensaio: so ao enviar a limpeza (/0), que pode ser repetida sem risco. A forcada nunca estreia o canal.
        public void BeginTrial() { lock (gate) trial = true; }
        public void EndTrial() { lock (gate) trial = false; }
        public void Dispatched(string slowReason) { lock (gate) { lastLocal = slowReason == null; SlowReason = slowReason; } }
        public bool OnTrial { get { lock (gate) return lastLocal && !proven && !failed; } }
        // A Steam executou o ultimo comando. Verdadeiro quando isso provou o canal agora.
        public bool Confirmed()
        {
            lock (gate)
            {
                if (!lastLocal || proven || failed) return false;
                proven = true; Remember(sha); return true;
            }
        }
        // Sem resposta pelo canal: protocolo ate o arquivo da Steam mudar ou a barra reiniciar.
        public void Unconfirmed()
        {
            lock (gate)
            {
                if (!lastLocal) return;
                failed = true; proven = false; Remember(null);
            }
        }
        // A prova guardada so poupa o ensaio na proxima abertura: falhar ao gravar nao muda nada agora.
        void Remember(string value) { try { files.SaveProof(value); } catch (Exception) { } }
        public string Describe()
        {
            lock (gate)
                return !inspected ? NotInspected : (refusal ?? (failed ? NoAnswer : proven ? "canal provado" : NotProven)) +
                    " | sha256=" + (sha == null ? "?" : sha.Substring(0, Math.Min(8, sha.Length)));
        }
    }
}
