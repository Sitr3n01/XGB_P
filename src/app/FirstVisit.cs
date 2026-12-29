// Primeira visita sem salto (ADR 0132): a altura acompanha a leitura que chega, a midia e pedida ao abrir e os outros paineis sao lidos antes.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;
using XGBP.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        sealed class MediaArrival { public List<MediaSessionState> Found; public string Error; public long Revision; }
        MediaArrival mediaArrival;
        bool panelsWarmed, amdWarming;

        // Leitura que chega com o painel aberto: a altura anda ate o tamanho novo, de onde a animacao estiver. Sem mudanca de
        // tamanho, a animacao em curso segue intacta.
        void ArriveWithMotion(Action rebuild)
        {
            if (motionBuilding || !window.IsVisible || !MotionEnabled) { rebuild(); return; }
            var sidebar = MotionPart("Sidebar"); double natural = sidebar.ActualHeight, shown = PresentedSidebarHeight;
            rebuild(); window.UpdateLayout();
            if (Math.Abs(sidebar.ActualHeight - natural) < 1) return;
            ReleaseSidebarHeight(); MotionHeight(shown);
        }

        // Pedida no comeco da abertura, em paralelo com ela; se chegar a tempo, ja entra no primeiro desenho.
        void RequestOpeningMedia() { if (!verify && !mediaBusy && !disposed && (mediaCommands == null || !mediaCommands.Pending)) ReadMedia(); }
        void TakeOpeningMedia()
        {
            window.UpdateLayout(); // a altura da tela pode ter mudado com a barra fechada
            bool building = motionBuilding; motionBuilding = true;
            try
            {
                TakeMediaArrival();
                if (mediaHost != null && MediaPanel() && mediaLayout != MediaLayoutKey(MediaSelected())) RenderMedia();
            }
            finally { motionBuilding = building; }
        }
        void TakeMediaArrival()
        {
            var arrival = Interlocked.Exchange(ref mediaArrival, null);
            if (arrival != null) CompleteMediaRead(arrival.Found, arrival.Error, arrival.Revision);
        }

        // Uma vez, depois da primeira entrada: so leituras, as mesmas que cada painel faria ao ser aberto.
        void WarmPanels()
        {
            if (panelsWarmed || verify || disposed) return;
            panelsWarmed = true;
            QueueUi(ReadUnvisitedPanels, DispatcherPriority.ApplicationIdle);
        }
        void ReadUnvisitedPanels()
        {
            if (disposed) return;
            if (amdRelive == null) { amdWarming = true; try { amdNextRead = DateTime.MinValue; AmdTick(); } finally { amdWarming = false; } }
            if (amdTuning == null) ReadAmdTuning();
            if (stores == null) ReadStores();
        }
    }
}
