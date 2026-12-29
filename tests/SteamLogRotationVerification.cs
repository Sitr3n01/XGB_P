// Regressao da troca do log da Steam no meio da confirmacao (ADR 0124). Arquivos proprios; nada e lido da Steam.
using System;
using System.IO;
using System.Text;
using XGBP.Games;

namespace XGBP.Design
{
    sealed class SteamLogFixture
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        public const string Header = "\r\n\r\n";
        public readonly string Path, Previous;
        public SteamLogFixture(string folder, string name)
        {
            Directory.CreateDirectory(folder);
            Path = System.IO.Path.Combine(folder, name + ".txt"); Previous = System.IO.Path.Combine(folder, name + ".previous.txt");
            // Inclui restos de uma execucao interrompida.
            foreach (string file in new[] { Path, Previous, Path + ".fora", Previous + ".fora" }) File.Delete(file);
            Write("historico\n");
        }
        public void Write(string text) { File.WriteAllText(Path, text, Utf8); }
        public void Append(string text) { File.AppendAllText(Path, text, Utf8); }
        public void Rename() { File.Delete(Previous); File.Move(Path, Previous); }
        public void Rotate(string first) { Rename(); Write(Header + first); }
        public SteamInputLogCursor Cursor() { return new SteamInputLogCursor(Path); }
        public string Text() { return File.ReadAllText(Path, Utf8); }
    }
    sealed partial class Preview
    {
        const string SteamClientUi = "OnFocusWindowChanged to window type: k_nGameIDControllerConfigs_ClientUI, AppID 769\n";
        static bool SteamLogRefused(SteamInputLogCursor cursor)
        {
            try { cursor.ReadNew(); return false; }
            catch (IOException) { }
            try { cursor.ReadNew(); return false; } // recusa definitiva neste ciclo
            catch (IOException) { return true; }
        }
        void VerifySteamLogRotation(Action<bool, string> check)
        {
            string folder = System.IO.Path.Combine(Output, "steam-log-rotation-fixture"), desktop = SteamTransferFixture.Desktop;
            check(SteamInputLogCursor.PreviousPath(@"C:\Steam\logs\controller_ui.txt") == @"C:\Steam\logs\controller_ui.previous.txt",
                "nome do log cheio segue o da Steam");
            // A troca acontece antes da linha que confirma o desktop.
            var log = new SteamLogFixture(folder, "novo"); var cursor = log.Cursor();
            log.Rotate(desktop);
            check(SteamInputObservation.LastContext(cursor.ReadNew()) == SteamInput.DesktopAppId, "desktop no log novo e lido depois da troca");
            log.Append(SteamClientUi);
            check(SteamInputObservation.LastContext(cursor.ReadNew()) == SteamInput.ClientUiAppId, "log novo continua acompanhado");
            log.Append("OnFocusWindowChanged to window type: client, AppID 41");
            check(cursor.ReadNew() == "", "linha parcial no log novo nao confirma");

            log = new SteamLogFixture(folder, "antigo"); cursor = log.Cursor();
            log.Append(desktop); log.Rotate("");
            check(SteamInputObservation.LastContext(cursor.ReadNew()) == SteamInput.DesktopAppId, "desktop no fim do log cheio nao se perde");
            check(cursor.ReadNew() == desktop + SteamLogFixture.Header, "historico anterior ao ciclo continua fora");

            log = new SteamLogFixture(folder, "ordem"); cursor = log.Cursor();
            log.Append(desktop); log.Rotate(SteamClientUi);
            check(SteamInputObservation.LastContext(cursor.ReadNew()) == SteamInput.ClientUiAppId, "mudanca no log novo vence o desktop do log cheio");

            log = new SteamLogFixture(folder, "lido"); cursor = log.Cursor();
            log.Append(desktop); check(cursor.ReadNew() == desktop, "leitura antes da troca");
            log.Rotate(SteamClientUi);
            check(cursor.ReadNew() == desktop + SteamLogFixture.Header + SteamClientUi, "troca entre leituras preserva a ordem");

            log = new SteamLogFixture(folder, "segunda"); cursor = log.Cursor();
            log.Rotate(desktop); cursor.ReadNew(); log.Rotate(desktop);
            check(SteamLogRefused(cursor), "segunda troca no mesmo ciclo e recusada");

            log = new SteamLogFixture(folder, "estranho"); cursor = log.Cursor();
            string same = log.Text(); log.Rename(); File.Delete(log.Previous); File.WriteAllText(log.Previous, same); log.Write(desktop);
            check(SteamLogRefused(cursor), "log cheio com mesmo texto e outra identidade e recusado");

            log = new SteamLogFixture(folder, "sem-antigo"); cursor = log.Cursor();
            log.Rename(); File.Move(log.Previous, log.Previous + ".fora"); log.Write(desktop);
            check(SteamLogRefused(cursor), "troca sem o log cheio e recusada");
            File.Delete(log.Previous + ".fora");

            log = new SteamLogFixture(folder, "encolheu"); cursor = log.Cursor();
            log.Rotate(desktop + desktop); cursor.ReadNew(); log.Write(desktop);
            check(SteamLogRefused(cursor), "log novo que encolhe e recusado");

            log = new SteamLogFixture(folder, "trocado"); cursor = log.Cursor();
            log.Rotate(desktop); cursor.ReadNew();
            File.Move(log.Path, log.Path + ".fora"); log.Write(SteamLogFixture.Header + desktop + desktop);
            check(SteamLogRefused(cursor), "outro arquivo no lugar do log novo e recusado");
            File.Delete(log.Path + ".fora");

            log = new SteamLogFixture(folder, "cortado"); cursor = log.Cursor();
            log.Append("OnFocusWindowChanged to window"); log.Rotate(desktop);
            check(SteamLogRefused(cursor), "linha cortada no fim do log cheio e recusada");
            log = new SteamLogFixture(folder, "cortado-antes"); log.Append("parcial"); cursor = log.Cursor();
            log.Rotate(desktop); check(SteamLogRefused(cursor), "linha ja cortada no inicio do ciclo e recusada");

            log = new SteamLogFixture(folder, "reescrito"); cursor = log.Cursor();
            log.Write("outro txt\n" + desktop); log.Rotate(desktop);
            check(SteamLogRefused(cursor), "log cheio reescrito antes da troca e recusado");

            log = new SteamLogFixture(folder, "limite"); cursor = log.Cursor();
            log.Append(new string('a', 200 * 1024) + "\n"); log.Rotate(new string('b', 100 * 1024) + "\n");
            check(SteamLogRefused(cursor), "soma dos dois logs respeita o limite");

            // Instante entre renomear e recriar.
            log = new SteamLogFixture(folder, "instante"); cursor = log.Cursor(); log.Rename(); int pauses = 0;
            cursor.Pause = delegate { if (++pauses == 2) log.Write(desktop); };
            check(SteamInputObservation.LastContext(cursor.ReadNew()) == SteamInput.DesktopAppId && pauses == 2, "nome ausente por um instante e aguardado");
            log = new SteamLogFixture(folder, "ausente"); cursor = log.Cursor(); log.Rename(); pauses = 0;
            cursor.Pause = delegate { pauses++; };
            check(SteamLogRefused(cursor) && pauses == 4, "log que nao volta e recusado em prazo curto");
            VerifySteamRotationCycle(check, folder);
        }
        // Ciclo inteiro com arquivos de verdade: a troca cai em cada ponto da confirmacao.
        void VerifySteamRotationCycle(Action<bool, string> check, string folder)
        {
            foreach (string moment in new[] { "antes do desktop", "depois do desktop", "na liberacao" })
                foreach (bool consoleToo in new[] { false, true })
                {
                    var context = new SteamLogFixture(folder, "ciclo-controle"); var console = new SteamLogFixture(folder, "ciclo-console");
                    var f = new SteamTransferFixture();
                    f.ContextFactory = delegate { return context.Cursor().ReadNew; };
                    f.ConsoleFactory = delegate { return console.Cursor().ReadNew; };
                    f.OnSend = delegate(string uri)
                    {
                        bool force = uri == SteamInput.ForceDesktop;
                        if (force ? moment == "antes do desktop" : moment == "na liberacao") { context.Rotate(""); if (consoleToo) console.Rotate(""); }
                        console.Append(SteamInput.Executed(uri) + "\r\n"); if (force) context.Append(SteamTransferFixture.Desktop);
                        if (force && moment == "depois do desktop") { context.Rotate(""); if (consoleToo) console.Rotate(""); }
                    };
                    var result = f.Run();
                    check(result.Ready && result.CanForget && result.Error == null && f.Sent.Count == 2,
                        "ciclo termina com a troca " + moment + (consoleToo ? ", nos dois logs" : "") + ": " + result.Error);
                }
            var guide = new SteamLogFixture(folder, "ciclo-controle"); var divergent = new SteamTransferFixture();
            divergent.ContextFactory = delegate { return guide.Cursor().ReadNew; };
            divergent.OnSend = delegate(string uri)
            {
                divergent.Console.AppendLine(SteamInput.Executed(uri));
                if (uri == SteamInput.ForceDesktop) guide.Append(SteamTransferFixture.Desktop); else guide.Rotate(SteamClientUi);
            };
            check(!divergent.Run().Ready, "Big Picture no log novo ainda bloqueia a navegacao");
        }
    }
}
