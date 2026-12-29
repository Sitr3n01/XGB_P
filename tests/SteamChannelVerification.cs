// Verificacao do canal rapido da Steam (ADR 0124): quem e reconhecido, como o canal e provado e o que acontece quando ele falha.
// Arquivo, assinatura, prova, protocolo e logs sao substitutos. So a assinatura e conferida em arquivos reais, por leitura.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XGBP.Games;

namespace XGBP.Design
{
    // steam.exe de mentira: o carimbo, o resultado da conferencia e a prova guardada sao ajustaveis.
    sealed class SteamClientFixture : ISteamClientFiles
    {
        public long Length = 100, Ticks = 1; public string Sha = "AAAA", Problem, Proof; public int Inspections; public bool SaveFails, Missing;
        public bool Stamp(string path, out long length, out long ticks) { length = Length; ticks = Ticks; return !Missing; }
        public string Inspect(string path, out string sha256) { Inspections++; sha256 = Sha; return Problem; }
        public string LoadProof() { return Proof; }
        public void SaveProof(string sha256) { if (SaveFails) throw new IOException("bloqueio de teste"); Proof = sha256; }
    }
    // A mesma escolha de caminho do produto: canal quando permitido, senao protocolo.
    sealed class SteamChannelFixture
    {
        public const string Exe = @"C:\Teste\steam.exe";
        public readonly SteamClientFixture Files = new SteamClientFixture();
        public readonly SteamTransferFixture Transfer = new SteamTransferFixture();
        public readonly List<string> Routes = new List<string>();
        public SteamChannel Channel; public bool Dead, Uncertain;
        public SteamChannelFixture() { Channel = new SteamChannel(Files); Transfer.OnSend = Send; }
        void Send(string uri)
        {
            string name = uri == SteamInput.ForceDesktop ? "forca" : "limpa", refusal = Channel.Refusal(Exe, true);
            Channel.Dispatched(refusal); Routes.Add(name + (refusal == null ? ":canal" : ":protocolo"));
            if (refusal == null && Uncertain) throw new SteamDeliveryUncertainException(new IOException("teste"));
            if (refusal != null || !Dead) Transfer.Acknowledge(uri);
        }
        public SteamInputCycle Run()
        {
            Routes.Clear(); Transfer.Waited = 0;
            return SteamInputTransfer.Run(new SteamInputAttempt(), new object(), Transfer.OnSend, Transfer.ConsoleFactory, Transfer.ContextFactory,
                delegate(int ms) { Transfer.Waited += ms; }, delegate { return true; }, Channel, delegate { Channel.Prepare(Exe); });
        }
        public string Path { get { return string.Join(" ", Routes.ToArray()); } }
    }

    sealed partial class Preview
    {
        void VerifySteamChannel(Action<bool, string> check)
        {
            var f = new SteamChannelFixture(); var channel = f.Channel;
            check(channel.Refusal(SteamChannelFixture.Exe, true) == SteamChannel.NotInspected, "canal nunca e usado antes de conferir a Steam");
            // Primeira abertura numa Steam nova: a forcada vai pelo protocolo e so a limpeza estreia o canal.
            var result = f.Run();
            check(result.Ready && f.Path == "forca:protocolo limpa:canal" && result.ChannelProven && f.Files.Proof == "AAAA",
                "limpeza confirmada prova o canal e guarda a prova");
            check(result.SlowReason == SteamChannel.NotProven, "ciclo lento informa o motivo");
            result = f.Run();
            check(result.Ready && f.Path == "forca:canal limpa:canal" && result.SlowReason == null && !result.ChannelProven && f.Files.Inspections == 1,
                "abertura seguinte usa so o canal, sem conferir de novo");
            check(channel.Refusal(SteamChannelFixture.Exe, false) == null, "Inicio e Biblioteca usam o canal provado");
            // Barra reiniciada com a mesma Steam: a prova guardada evita o ensaio.
            var again = new SteamChannelFixture(); again.Files.Proof = "aaaa"; check(again.Run().Ready && again.Path == "forca:canal limpa:canal",
                "prova guardada vale na proxima execucao");
            // A Steam atualiza com a barra aberta: volta a provar, sem abertura perdida.
            f.Files.Ticks = 2; f.Files.Sha = "BBBB"; result = f.Run();
            check(result.Ready && f.Path == "forca:protocolo limpa:canal" && result.ChannelProven && f.Files.Proof == "BBBB",
                "Steam atualizada e provada de novo, sem falhar a abertura");

            // Canal que nao responde numa Steam nova: a mesma limpeza segue pelo protocolo e a abertura funciona.
            f = new SteamChannelFixture { Dead = true }; result = f.Run();
            check(result.Ready && result.CanForget && f.Path == "forca:protocolo limpa:canal limpa:protocolo" &&
                f.Transfer.Waited >= SteamInputTransfer.TrialMs && f.Transfer.Waited <= SteamInputTransfer.TrialMs + 50,
                    "ensaio sem resposta termina pelo protocolo e libera a barra");
            check(!result.ChannelProven && f.Files.Proof == null && f.Channel.Refusal(SteamChannelFixture.Exe, false) == SteamChannel.NoAnswer,
                "canal sem resposta nao e guardado");
            result = f.Run(); check(result.Ready && f.Path == "forca:protocolo limpa:protocolo" && result.SlowReason == SteamChannel.NoAnswer,
                "depois da falha, so o protocolo");
            f = new SteamChannelFixture { Uncertain = true }; result = f.Run();
            check(result.Ready && f.Path == "forca:protocolo limpa:canal limpa:protocolo", "entrega incerta no ensaio repete so a limpeza");
            // Canal ja provado que para de responder: a forcada nunca e repetida; a abertura falha fechada e a proxima usa o protocolo.
            f = new SteamChannelFixture(); f.Files.Proof = "AAAA"; f.Dead = true; result = f.Run();
            check(!result.Ready && f.Path == "forca:canal limpa:protocolo" && f.Files.Proof == null, "forcada sem resposta nao e repetida e esquece a prova");
            result = f.Run(); check(result.Ready && f.Path == "forca:protocolo limpa:protocolo", "abertura seguinte volta a funcionar pelo protocolo");
            f = new SteamChannelFixture(); f.Files.Proof = "AAAA"; f.Uncertain = true; result = f.Run();
            check(!result.Ready && f.Path == "forca:canal limpa:protocolo", "forcada incerta nao e repetida por outro caminho");

            // Steam nao reconhecida, arquivo ausente e falha ao gravar.
            f = new SteamChannelFixture(); f.Files.Problem = "assinatura da Valve nao confirmada"; f.Files.Proof = "AAAA"; result = f.Run();
            check(result.Ready && f.Path == "forca:protocolo limpa:protocolo" && result.SlowReason == f.Files.Problem,
                "sem assinatura o canal nunca e usado, mesmo com prova guardada");
            f = new SteamChannelFixture(); f.Files.Missing = true; check(f.Run().Ready && f.Path == "forca:protocolo limpa:protocolo",
                "arquivo ilegivel usa o protocolo");
            f = new SteamChannelFixture(); f.Files.SaveFails = true; f.Run(); check(f.Run().Ready && f.Path == "forca:canal limpa:canal",
                "falha ao guardar a prova nao desliga o canal agora");
            f = new SteamChannelFixture(); f.Run(); check(f.Channel.Refusal(@"C:\Outra\steam.exe", true) == SteamChannel.NotInspected,
                "prova nao vale para outro arquivo");
            f = new SteamChannelFixture(); f.Channel.Prepare(SteamChannelFixture.Exe);
            check(f.Channel.Refusal(SteamChannelFixture.Exe, true) == SteamChannel.NotProven && f.Channel.Refusal(SteamChannelFixture.Exe,
                false) == SteamChannel.NotProven, "fora do ensaio, canal nao provado recusa tudo");
            f.Channel.BeginTrial(); check(f.Channel.Refusal(SteamChannelFixture.Exe, true) == null && f.Channel.Refusal(SteamChannelFixture.Exe,
                false) == SteamChannel.NotProven, "o ensaio nao libera Inicio e Biblioteca"); f.Channel.EndTrial();
            f.Channel.Dispatched(SteamChannel.NotProven); f.Channel.Confirmed(); f.Channel.Unconfirmed();
            check(f.Channel.Refusal(SteamChannelFixture.Exe, false) == SteamChannel.NotProven && f.Files.Proof == null,
                "resposta do protocolo nao prova nem reprova o canal");

            VerifySteamClientFiles(check); VerifySteamChannelNotice(check);
        }
        void VerifySteamClientFiles(Action<bool, string> check)
        {
            var latin = Encoding.GetEncoding(28591);
            check(SteamClientFiles.HasChannel(latin.GetBytes("xx\0Global\\Valve_SteamIPC_Class\0\0TempAppCmdLine\0..SteamPID\0")),
                "as tres marcas do canal sao reconhecidas");
            foreach (string part in new[] { "TempAppCmdLine\0SteamPID\0", "Global\\Valve_SteamIPC_Class\0SteamPID\0",
                "Global\\Valve_SteamIPC_Class\0TempAppCmdLine2\0SteamPID\0", "" })
                check(!SteamClientFiles.HasChannel(latin.GetBytes(part)), "marca ausente ou diferente recusa o canal");
            string folder = Path.Combine(Output, "steam-canal-" + Guid.NewGuid().ToString("N")), exe = Path.Combine(folder, "steam.exe"), sha;
            try
            {
                Directory.CreateDirectory(folder); var files = new SteamClientFiles(Path.Combine(folder, "prova", "steam-canal.txt"));
                File.WriteAllBytes(exe, latin.GetBytes("MZ\0Global\\Valve_SteamIPC_Class\0TempAppCmdLine\0SteamPID\0"));
                check(files.Inspect(exe, out sha) == "assinatura da Valve nao confirmada" && sha.Length == 64,
                    "programa sem assinatura e recusado, mesmo com as marcas");
                string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                check(!SteamClientFiles.Signed(system) && files.Inspect(system, out sha) == "programa nao e a Steam",
                    "assinatura de outra empresa e outro nome sao recusados");
                check(files.LoadProof() == null, "sem prova guardada"); files.SaveProof("CCCC"); check(files.LoadProof() == "CCCC", "prova gravada e lida");
                files.SaveProof(null); files.SaveProof(null); check(files.LoadProof() == null, "prova esquecida");
            }
            finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
        }
        void VerifySteamChannelNotice(Action<bool, string> check)
        {
            Func<int> notes = delegate { return actionHistory.FindAll(e => e.Text.Contains("Steam")).Count; };
            steamChannelTold.Clear(); int before = notes();
            ReportSteamChannel(new SteamInputCycle()); check(notes() == before, "caminho rapido nao gera aviso");
            ReportSteamChannel(new SteamInputCycle { SlowReason = SteamChannel.NotProven }); check(notes() == before,
                "abertura cancelada antes do ensaio nao gera aviso");
            ReportSteamChannel(new SteamInputCycle { SlowReason = SteamChannel.NoAnswer, ReleaseSent = true });
                ReportSteamChannel(new SteamInputCycle { SlowReason = SteamChannel.NoAnswer, ReleaseSent = true });
            check(notes() == before + 1 && actionHistory[actionHistory.Count - 1].Kind == (int)FeedbackKind.Info,
                "caminho lento avisa uma vez, so na Atividade");
            ReportSteamChannel(new SteamInputCycle { SlowReason = SteamFastNavigation.NoPermission, ReleaseSent = true });
            check(actionHistory[actionHistory.Count - 1].Text.StartsWith("Sem administrador", StringComparison.Ordinal),
                "falta de administrador tem motivo proprio");
            ReportSteamChannel(new SteamInputCycle { SlowReason = SteamChannel.NotProven, ReleaseSent = true, ChannelProven = true });
            check(actionHistory[actionHistory.Count - 1].Text.Contains("reconhecida"), "canal provado informa a melhora"); steamChannelTold.Clear();
        }
    }
}
