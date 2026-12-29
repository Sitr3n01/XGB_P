// Primeira visita sem salto (ADR 0132): leituras que chegam com o painel aberto e animacoes que nao pulam quando um quadro demora.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using XGBP.Audio;
using XGBP.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        public void VerifyFirstVisit()
        {
            int checks = 0;
            Action<bool, string> check = delegate(bool ok, string why) { checks++; if (!ok) throw new Exception("Primeira visita: " + why); };
            MotionFixtures(); bool oldTesting = motionTesting, oldReduced = motionReduced, hidden = railHidden; bool? oldSystem =
                motionSystemOverride; double width = window.Width, height = window.Height;
            var oldRelive = amdRelive; var oldReliveRead = amdRead; var oldMic = micRead; var oldRecent = amdRecent; var oldTuning = amdTuning;
                var oldTuningRead = tuningRead; var oldStores = stores; var oldStoresRead = storesRead;
            motionTesting = true; motionSystemOverride = false; motionReduced = false;
            // Altura apresentada em cada quadro; o maior passo entre dois quadros vistos mostra um salto.
            var heights = new List<double>(); EventHandler watch = delegate { if (window.IsVisible) heights.Add(PresentedSidebarHeight); };
            Func<double, double, bool> stepped = delegate(double from, double to) {
                double total = Math.Abs(to - from); for (int i = 1; i < heights.Count; i++) if (Math.Abs(heights[i] - heights[i - 1]) > total *
                    .85) return false;
                return heights.Count > 3 && Math.Abs(heights[heights.Count - 1] - to) < 1; };
            try
            {
                window.Width = 1920; window.Height = 1080; Show(); window.UpdateLayout(); PumpMotion(400);
                // Com trilho, o painel tem no minimo a altura dele e quase nao muda; o salto aparecia sem trilho.
                railHidden = true; SetSlidingTitleLayout(true); window.UpdateLayout(); const string side = ", sem trilho";
                {
                    // Som ainda sem leitura: chega depois, e chega no meio da troca de painel.
                    SetPanel(4); PumpMotion(300); audioSnapshot = null; SetPanel(6); PumpMotion(400); double small = MotionPart("Sidebar").ActualHeight;
                    audioSnapshot = ExampleAudio(); heights.Clear(); CompositionTarget.Rendering += watch; RefreshAudioView(); double tall =
                        MotionPart("Sidebar").ActualHeight;
                    check(tall > small + 50 && heightPresenting && Math.Abs(PresentedSidebarHeight - small) < 1,
                        "a leitura chega sem mudar a altura de uma vez" + side);
                    PumpMotion(450); CompositionTarget.Rendering -= watch; check(!heightPresenting && stepped(small, tall),
                        "a altura caminha ate o novo tamanho" + side + ": " + heights.Count);
                    SetPanel(5); PumpMotion(350); audioSnapshot = null; SetPanel(6); PumpMotion(40); double middle = PresentedSidebarHeight;
                        check(heightPresenting, "ainda em movimento" + side);
                    audioSnapshot = ExampleAudio(); RefreshAudioView(); check(heightPresenting && Math.Abs(PresentedSidebarHeight - middle) < 1,
                        "continua de onde a animacao estava" + side); PumpMotion(450);
                    check(!heightPresenting && Math.Abs(PresentedSidebarHeight - tall) < 1, "e termina no tamanho certo" + side);
                }
                // Leitura que nao muda o tamanho nao reinicia o movimento em curso.
                SetPanel(5); PumpMotion(350); SetPanel(4); PumpMotion(40); long started = motionStarted; var clock = motionClocks.Find(c =>
                    c.Target == HeightSurface); check(clock != null, "altura em movimento");
                ArriveWithMotion(delegate { }); check(motionStarted == started && motionClocks.Contains(clock),
                    "chegada sem mudanca nao mexe na animacao"); PumpMotion(350);

                // Inicio: a midia pedida ao abrir entra no primeiro desenho; se atrasar, espera a entrada e cresce animada.
                SetPanel(0); Hide(); mediaSessions = null; SetPanel(0); mediaArrival = new MediaArrival { Found = ExampleMedia(), Revision =
                    mediaRevision }; Show();
                check(mediaArrival == null && mediaLayout.StartsWith("multi", StringComparison.Ordinal) && !heightPresenting,
                    "midia pronta entra no primeiro desenho"); PumpMotion(450);
                Hide(); mediaSessions = null; SetPanel(0); Show(); check(mediaLayout.StartsWith("empty", StringComparison.Ordinal),
                    "sem midia ainda"); double before = MotionPart("Sidebar").ActualHeight; PumpMotion(60);
                CompleteMediaRead(ExampleMedia(), null, mediaRevision); check(openingActive && (openingWork & 4) != 0 &&
                    mediaLayout.StartsWith("empty", StringComparison.Ordinal), "durante a entrada, espera");
                heights.Clear(); CompositionTarget.Rendering += watch; PumpMotion(700); CompositionTarget.Rendering -= watch; double after =
                    MotionPart("Sidebar").ActualHeight;
                check(mediaLayout.StartsWith("multi", StringComparison.Ordinal) && after > before + 20 && stepped(before, after),
                    "depois da entrada, cresce sem salto");
                Hide(); mediaSessions = null; SetPanel(0); Show(); PumpMotion(30); CompleteMediaRead(ExampleMedia(), null, mediaRevision);
                    Hide(); PumpMotion(30); Show(); PumpMotion(500);
                check(mediaLayout.StartsWith("multi", StringComparison.Ordinal) && openingWork == 0, "fechar no meio nao perde a midia");

                foreach (double scene in new[] { 1440.0, 1080 })
                {
                    Hide(); window.Height = scene; Show(); check(mediaLayout == (scene > 1100 ? "multi|header" : "multi") && !heightPresenting &&
                        openingWork == 0, "tela mudou com a barra fechada: certo no primeiro desenho, " + scene);
                    double opened = MotionPart("Sidebar").ActualHeight; PumpMotion(500); check(Math.Abs(MotionPart("Sidebar").ActualHeight -
                        opened) < 1, "e nada muda depois da entrada, " + scene);
                }

                // Ritmo: a montagem demorada nao consome a animacao, e uma parada longa nao a pula.
                foreach (int stall in new[] { 90, 400 })
                {
                    var moved = new TranslateTransform(); moved.SetValue(MotionScroll.OwnerProperty, MotionPart("StatusArea")); int ended = 0;
                        var seen = new List<double>();
                    PumpMotion(60); Thread.Sleep(stall); MotionTo(moved, TranslateTransform.XProperty, 100, MotionNormal, 0, 0, delegate {
                        ended++; }); var item = motionClocks.Find(c => c.Target == moved); check(item != null, "relogio criado");
                    EventHandler look = delegate { if (seen.Count == 0 || seen[seen.Count - 1] != item.Shown) seen.Add(item.Shown); };
                        CompositionTarget.Rendering += look; Thread.Sleep(stall); PumpMotion(60);
                    check(seen.Count > 0 && seen[0] == 0, "primeiro quadro no comeco, parada de " + stall + ": " + (seen.Count == 0 ? -1 : seen[0]));
                    Thread.Sleep(stall); PumpMotion(700); CompositionTarget.Rendering -= look; double step = 0; for (int i = 1; i < seen.Count;
                        i++) step = Math.Max(step, seen[i] - seen[i - 1]);
                    check(seen.Count >= MotionNormal / MotionMaxStep, "todos os passos vistos, parada de " + stall + ": " + seen.Count);
                        // a espera do teste pode durar mais que o pedido
                    check(step <= MotionMaxStep + .6, "nenhum passo maior que o limite, parada de " + stall + ": " + step); check(ended == 1 &&
                        moved.X == 100 && !motionClocks.Contains(item), "termina uma vez, no lugar, parada de " + stall + ": " + ended);
                }
                PumpMotion(300); check(motionClocks.Count == 0 && !motionPacing, "parado, nao pede quadros");
                var cut = new TranslateTransform(); cut.SetValue(MotionScroll.OwnerProperty, MotionPart("StatusArea")); int late = 0;
                    MotionTo(cut, TranslateTransform.XProperty, 50, MotionNormal, 0, 0, delegate { late++; });
                Hide(); PumpMotion(300); check(late == 0 && cut.X == 50 && motionClocks.Count == 0, "fechar encerra sem retomar"); Show(); PumpMotion(400);

                // Leitura antecipada: uma vez, sem tocar no painel aberto.
                int relive = 0, tuning = 0, shops = 0; amdRead = delegate { relive++; return new XGBP.Amd.ReliveState(); }; micRead = delegate {
                    return null; }; amdRecent = delegate { return new List<XGBP.Amd.ReliveCapture>(); };
                tuningRead = delegate { tuning++; return new XGBP.Amd.GraphicsState(); }; storesRead = delegate { shops++; return
                    ExampleStores(); }; amdRelive = null; amdTuning = null; stores = null; SetPanel(0); PumpMotion(200);
                var first = body.Children[0]; ReadUnvisitedPanels(); check(relive == 1 && tuning == 1 && shops == 1 && amdRelive != null &&
                    amdTuning != null && stores != null, "le AMD, Gravacao e Lojas");
                check(panel == 0 && ReferenceEquals(first, body.Children[0]) && !amdWarming && !AmdWatching,
                    "sem mexer no Inicio nem ficar lendo"); ReadUnvisitedPanels(); check(relive == 1 && tuning == 1 && shops == 1,
                    "nao repete o que ja foi lido");
            }
            finally
            {
                CompositionTarget.Rendering -= watch; amdRelive = oldRelive; amdRead = oldReliveRead; micRead = oldMic; amdRecent = oldRecent;
                    amdTuning = oldTuning; tuningRead = oldTuningRead; stores = oldStores; storesRead = oldStoresRead;
                StopMotion(); MotionFixtures(); motionTesting = oldTesting; motionSystemOverride = oldSystem; motionReduced = oldReduced;
                    railHidden = hidden; SetSlidingTitleLayout(hidden); window.Width = width; window.Height = height; window.UpdateLayout(); if
                    (!window.IsVisible) Show(); SetPanel(0);
            }
            File.WriteAllText(Path.Combine(Output, "primeira-visita-verificacao.txt"), "OK: " + checks +
                " verificacoes. Leituras que chegam animam a altura, de onde o movimento estiver; midia no primeiro desenho; " +
                "paradas de 90 e 400 ms nao pulam a animacao; leitura antecipada uma vez so.\r\n", Encoding.UTF8);
        }
    }
}
