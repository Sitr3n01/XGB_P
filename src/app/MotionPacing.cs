// Animacao no ritmo dos quadros vistos (ADR 0132). O relogio do WPF corre tambem enquanto o painel e montado; na primeira visita,
// 50 a 100 ms. Com ele, o primeiro quadro ja aparecia com boa parte do movimento consumida, ou a animacao terminava sem ser vista.
using System;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // O primeiro quadro fica no ponto de partida: ele e o que demora, e o fundo desfocado, que e outra janela, se adiantaria a
        // ele. Depois, ate 24 ms por quadro; os quadros comuns andam pelo tempo real.
        const double MotionMaxStep = 24;
        bool motionPacing;
        TimeSpan motionPaced = TimeSpan.MinValue;
        void StartMotionPacing()
        { if (motionPacing) return; motionPacing = true; motionPaced = TimeSpan.MinValue; CompositionTarget.Rendering += MotionPacingFrame; }
        void MotionPacingFrame(object sender, EventArgs args)
        {
            PaceMotion(args);
            if (motionClocks.Count > 0) return;
            motionPacing = false; CompositionTarget.Rendering -= MotionPacingFrame;
        }
        // Chamado tambem pelo fundo dos paineis antes de ler as posicoes: os dois precisam ver o mesmo instante. O tempo de cada
        // animacao e contado aqui; o relogio do WPF so aplica o valor, e o aviso de termino dele nao e usado.
        void PaceMotion(EventArgs args)
        {
            var frame = args as RenderingEventArgs;
            if (!motionPacing || frame == null || frame.RenderingTime == motionPaced) return;
            double step = motionPaced == TimeSpan.MinValue ? 0 : Math.Min(MotionMaxStep, (frame.RenderingTime - motionPaced).TotalMilliseconds);
            motionPaced = frame.RenderingTime;
            foreach (var item in motionClocks.ToArray())
            {
                if (!motionClocks.Contains(item)) continue; // encerrada pelo termino de outra
                if (item.Drawn) item.Shown += step; item.Drawn = true;
                if (item.Shown >= item.Total) FinishMotion(item);
                else item.Clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(item.Shown), TimeSeekOrigin.BeginTime);
            }
        }
        void FinishMotion(MotionClock item)
        {
            if (!motionClocks.Remove(item)) return;
            ApplyClock(item.Target, item.Property, null); item.Clock.Controller.Remove(); item.Target.SetCurrentValue(item.Property, item.End);
            if (item.Finished != null) item.Finished();
        }
    }
}
