// Canal rapido da Steam na barra (ADR 0124): prepara fora da interface e conta, no log e na Atividade, quando a abertura foi pelo caminho
// lento. Sem isso, uma atualizacao da Steam deixou a barra 2 s mais lenta por semanas sem nenhum aviso.
using System;
using System.Collections.Generic;
using System.Threading;
using XGBP.Games;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        SteamChannel steamChannel; Action steamChannelPrepare; // nulos na verificacao
        readonly HashSet<string> steamChannelTold = new HashSet<string>(StringComparer.Ordinal);

        void StartSteamChannel()
        {
            steamChannel = SteamFastNavigation.Channel; steamChannelPrepare = SteamFastNavigation.Prepare;
            // Inicio e Biblioteca tambem usam o canal, e podem ser pedidos antes do primeiro PS.
            ThreadPool.QueueUserWorkItem(delegate {
                try { SteamFastNavigation.Prepare(); WriteLog("steam canal: " + SteamFastNavigation.Channel.Describe()); }
                catch (Exception ex) { WriteLog("steam canal: nao conferido | " + ex.GetType().Name); }
            });
        }
        void ReportSteamChannel(SteamInputCycle result)
        {
            if (result.ChannelProven)
            {
                WriteLog("steam canal: provado nesta Steam");
                TellSteamChannel("A Steam foi reconhecida pelo caminho rápido. As próximas aberturas da barra sobre ela ficam mais rápidas.");
                return;
            }
            if (result.SlowReason == null) return;
            WriteLog("steam input: caminho lento | " + result.SlowReason);
            // Provado ou nao no proprio ciclo, o ensaio ainda nao aconteceu quando a abertura foi cancelada antes da limpeza.
            if (result.SlowReason == SteamChannel.NotProven && !result.ReleaseSent || result.SlowReason == SteamChannel.NotInspected) return;
            TellSteamChannel(result.SlowReason == SteamFastNavigation.NoPermission ?
                "Sem administrador, a barra leva cerca de 2 segundos para navegar quando abre sobre a Steam." :
                "A Steam mudou, e a barra está usando o caminho mais lento: cerca de 2 segundos para navegar quando abre sobre ela.");
        }
        // So na Atividade, e uma vez por texto enquanto a barra estiver aberta: nao e um erro da pessoa.
        void TellSteamChannel(string text) { if (steamChannelTold.Add(text)) RecordHistory("5", text, FeedbackKind.Info); }
    }
}
