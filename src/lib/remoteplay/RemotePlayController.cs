// Coordenacao do Remote Play (ADR 0120): uma leitura por vez, uma acao por vez, prazo, cancelamento e descarte de resposta atrasada.
// Metodos publicos so na thread da interface; o trabalho roda no worker recebido e volta pelo post recebido.
using System;
using System.Collections.Generic;
using System.Threading;

namespace XGBP.RemotePlay
{
    public sealed class RemotePlayController : IDisposable
    {
        public const int ReadDeadlineSeconds = 5, FailuresToUnavailable = 2, MaxAbandoned = 2;
        readonly IRemotePlayProvider provider;
        readonly Action<Action> worker, post;
        readonly Func<DateTime> clock;
        CancellationTokenSource reading;
        long generation;
        readonly HashSet<long> abandoned = new HashSet<long>(); // leituras presas, ate o worker delas voltar
        int failures;
        DateTime readingSince, lastReady = DateTime.MinValue;
        bool enabled, acting, disposed;
        string folder;

        public RemotePlayHostSnapshot Current { get; private set; }
        public bool Reading { get { return reading != null; } }
        public bool Acting { get { return acting; } }
        public bool Enabled { get { return enabled; } }
        public IRemotePlayProvider Provider { get { return provider; } }
        public Action Changed;

        public RemotePlayController(IRemotePlayProvider provider, Action<Action> worker, Action<Action> post, Func<DateTime> clock)
        {
            this.provider = provider; this.worker = worker; this.post = post; this.clock = clock;
            Current = Off();
        }
        static RemotePlayHostSnapshot Off() { return new RemotePlayHostSnapshot { State = RemotePlayHostState.Disabled }; }

        // Desligar cancela a leitura em andamento e esquece o que foi observado; nada e feito no host.
        public void Configure(bool on, string hostFolder)
        {
            if (disposed || on == enabled && hostFolder == folder) return;
            enabled = on; folder = hostFolder;
            Discard();
            failures = 0; lastReady = DateTime.MinValue;
            Current = on ? new RemotePlayHostSnapshot() : Off();
            Notify();
        }
        // Devolve true se uma leitura comecou. Chamadas durante uma leitura nao se acumulam.
        public bool Refresh()
        {
            if (disposed || !enabled) return false;
            if (reading != null)
            {
                if ((clock() - readingSince).TotalSeconds < ReadDeadlineSeconds + 2) return false;
                // O worker ignorou o cancelamento: abandona a leitura e conta, para nunca acumular threads presas.
                abandoned.Add(generation); Discard();
                Accept(new RemotePlayHostSnapshot { State = RemotePlayHostState.Error, Reason = RemotePlayReason.Stuck });
            }
            if (abandoned.Count >= MaxAbandoned) return false;
            var source = new CancellationTokenSource(); reading = source; readingSince = clock();
            source.CancelAfter(TimeSpan.FromSeconds(ReadDeadlineSeconds));
            long mine = ++generation; string from = folder; var token = source.Token;
            worker(delegate {
                RemotePlayHostSnapshot result;
                try { result = provider.Read(from, token); }
                catch (OperationCanceledException) { result = new RemotePlayHostSnapshot { Reason = RemotePlayReason.NoReply }; }
                catch (Exception) { result = new RemotePlayHostSnapshot { State = RemotePlayHostState.Error, Reason = RemotePlayReason.ReadFailed }; }
                post(delegate { Arrived(mine, source, result); });
            });
            return true;
        }
        void Arrived(long mine, CancellationTokenSource source, RemotePlayHostSnapshot result)
        {
            source.Dispose();
            abandoned.Remove(mine);
            if (mine != generation) return; // resposta de uma leitura cancelada ou abandonada
            reading = null;
            if (!disposed && enabled) Accept(result);
        }
        void Accept(RemotePlayHostSnapshot result)
        {
            result.ObservedAt = clock();
            // Sem resposta uma vez pode ser um instante ruim; so a segunda seguida vira indisponivel.
            if (result.State == RemotePlayHostState.Unknown && result.Reason == RemotePlayReason.NoReply)
            { if (++failures >= FailuresToUnavailable) result.State = RemotePlayHostState.Unavailable; }
            else failures = 0;
            if (result.State == RemotePlayHostState.Ready) lastReady = result.ObservedAt;
            result.LastReadyAt = lastReady;
            Current = result;
            Notify();
        }
        void Discard()
        {
            generation++;
            var old = reading; reading = null;
            if (old != null) try { old.Cancel(); } catch (ObjectDisposedException) { }
        }
        void Notify() { var changed = Changed; if (changed != null) changed(); }

        // Acao escolhida pela pessoa. false: outra acao em andamento, nada foi feito.
        public bool Run(Action<IRemotePlayProvider> action, Action<Exception> done)
        {
            if (disposed || !enabled || acting) return false;
            acting = true;
            worker(delegate {
                Exception error = null;
                try { action(provider); } catch (Exception ex) { error = ex; }
                post(delegate { acting = false; if (!disposed) done(error); });
            });
            return true;
        }
        // So encerra o acompanhamento: o host e os jogos continuam como estao.
        public void Dispose() { if (disposed) return; disposed = true; Discard(); Changed = null; }
    }
}
