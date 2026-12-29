// Controle do aparelho remoto (ADR 0123): o DualShock 4 virtual que o Sunshine cria no ViGEmBus. SOMENTE LEITURA (ADR 0004).
// Nenhum dispositivo e aberto sem uma sessao provada, e cada PS confere a sessao de novo. Na duvida, nada e publicado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace XGBP.Input
{
    public static class RemotePadReport
    {
        // DualShock 4 por USB: id 1; eixos em 1-4; botoes em 5, 6 e 7; gatilhos em 8 e 9 (DS4_REPORT, ViGEm/Common.h).
        public const int StateStart = 1, StateBytes = 9;
        public static bool Decode(byte[] r, int start, int n, out Buttons b)
        {
            b = new Buttons();
            if (r == null || start < 0 || n != 64 || start > r.Length - n || r[start] != 0x01) return false;
            byte b0 = r[start + 5], b1 = r[start + 6], b2 = r[start + 7];
            b.HasAnalog = true;
            b.LeftX = r[start + 1]; b.LeftY = r[start + 2]; b.RightX = r[start + 3]; b.RightY = r[start + 4];
            b.TriggerLeft = r[start + 8]; b.TriggerRight = r[start + 9];
            b.Hat = b0 & 0x0F;
            b.Square = (b0 & 0x10) != 0; b.Cross = (b0 & 0x20) != 0; b.Circle = (b0 & 0x40) != 0; b.Triangle = (b0 & 0x80) != 0;
            b.L1 = (b1 & 0x01) != 0; b.R1 = (b1 & 0x02) != 0; b.L2 = (b1 & 0x04) != 0; b.R2 = (b1 & 0x08) != 0;
            b.Create = (b1 & 0x10) != 0; b.Options = (b1 & 0x20) != 0; b.L3 = (b1 & 0x40) != 0; b.R3 = (b1 & 0x80) != 0;
            b.PS = (b2 & 0x01) != 0; b.Touchpad = (b2 & 0x02) != 0;
            return true;
        }
    }

    // Estado de um controle remoto. Se a rede cai, o Sunshine repete o ultimo relatorio por ate 10 s: um estado identico
    // por 3 s conta como solto, para nada ficar apertado sozinho. Uma mudanca real volta a valer na hora.
    public sealed class RemotePadFeed
    {
        public const int FreezeMs = 3000;
        readonly ButtonTracker tracker;
        readonly byte[] last = new byte[RemotePadReport.StateBytes];
        DateTime changedAt;
        bool armed, frozen;
        public RemotePadFeed(string label, Action<ButtonEvent> publish) { tracker = new ButtonTracker(label); tracker.Event += publish; }
        public void Update(byte[] r, int start, int n, DateTime now)
        {
            Buttons b;
            if (!RemotePadReport.Decode(r, start, n, out b)) return;
            // Um botao que ja estava apertado quando a leitura comecou nao e um aperto da pessoa nesta sessao.
            if (!armed) { if (b.Pressed().Length > 0) return; armed = true; changedAt = now; }
            bool changed = false;
            for (int i = 0; i < last.Length; i++)
            {
                byte value = r[start + RemotePadReport.StateStart + i];
                if (last[i] != value) { last[i] = value; changed = true; }
            }
            if (changed) { changedAt = now; frozen = false; }
            else if ((now - changedAt).TotalMilliseconds >= FreezeMs) frozen = true;
            tracker.Update(frozen ? new Buttons { Hat = 8 } : b, now);
        }
    }

    public sealed class RemotePadMonitor
    {
        const string Prefix = "Remoto#";
        public static bool IsRemote(string device) { return device != null && device.StartsWith(Prefix, StringComparison.Ordinal); }
        public event Action<ButtonEvent> ButtonChanged;
        public event Action<string> DeviceLost, Log;
        public event Action Changed; // sessao ou quantidade de controles
        public int IdlePollMs = 1000, OpenPollMs = 250;
        // Substituiveis na verificacao: quais dispositivos existem e se eles sao abertos de verdade.
        public Func<List<HidDevice>> Find = Hid.FindRemotePads;
        public bool ReadDevices = true;

        sealed class Pad { public HidDevice Device; public RemotePadFeed Feed; public volatile bool Closed; }
        readonly Func<bool> proven; // sessao provada agora; qualquer duvida e falso
        readonly object gate = new object();
        readonly Dictionary<string, Pad> pads = new Dictionary<string, Pad>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> refused = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        Thread scanner;
        int counter = -1;
        volatile bool session;

        public RemotePadMonitor(Func<bool> proven) { this.proven = proven; }
        public bool SessionOpen { get { return session; } }
        public int Count { get { lock (gate) return pads.Count; } }

        public void Start()
        {
            scanner = new Thread(delegate() {
                do
                {
                    try { Poll(); } catch (Exception ex) { Emit("controle remoto: varredura falhou | " + ex.GetType().Name); }
                } while (!stop.WaitOne(session ? OpenPollMs : IdlePollMs));
            }) { IsBackground = true, Name = "XGBP controle remoto" };
            scanner.Start();
        }
        // Sem esperar as threads: elas saem em ate 200 ms e fecham o proprio dispositivo.
        public void Stop() { stop.Set(); session = false; Drop(null); }

        bool Proven() { try { return !stop.WaitOne(0) && proven(); } catch (Exception) { return false; } }
        public void Poll()
        {
            bool open = Proven();
            if (open != session)
            {
                session = open; Emit("controle remoto: sessao " + (open ? "provada" : "encerrada ou nao confirmada"));
                if (open) lock (gate) refused.Clear(); else Drop("sessao encerrada ou nao confirmada");
                RaiseChanged();
            }
            if (!open) return;
            foreach (var device in Find())
            {
                Pad pad;
                lock (gate)
                {
                    if (!device.FromViGEmBus || pads.ContainsKey(device.Path)) continue;
                    if (ReadDevices)
                    {
                        string access = device.TryOpen();
                        if (device.Handle == null) { if (refused.Add(device.Path)) Emit("controle remoto: " + access); continue; }
                    }
                    device.Label = Prefix + Interlocked.Increment(ref counter) + "-DS4";
                    pad = new Pad { Device = device }; var owner = pad;
                    pad.Feed = new RemotePadFeed(device.Label, delegate(ButtonEvent e) { Publish(owner, e); });
                    pads.Add(device.Path, pad);
                }
                Emit("controle remoto: " + device.Label + " aberto, so leitura");
                if (ReadDevices) new Thread(delegate() { ReadLoop(pad); }) { IsBackground = true, Name = "XGBP " + device.Label }.Start();
                RaiseChanged();
            }
        }
        // Um relatorio de um dispositivo aberto. Publico para a verificacao, que nao tem HID.
        public void Report(string path, byte[] r, int start, int n, DateTime now)
        {
            Pad pad; lock (gate) if (!pads.TryGetValue(path, out pad)) return;
            pad.Feed.Update(r, start, n, now);
        }
        void Publish(Pad pad, ButtonEvent e)
        {
            if (pad.Closed || !session) return;
            // O PS abre e fecha a barra: nao basta a sessao ter existido na ultima varredura.
            if (e.Button == "PS" && e.Down && e.Gesture != "SEGURADO" && !Proven())
            {
                Emit("controle remoto: PS recusado; sessao nao confirmada agora"); session = false; Drop("sessao nao confirmada no PS"); RaiseChanged(); return;
            }
            var handler = ButtonChanged; if (handler != null) handler(e);
        }
        void Drop(string reason)
        {
            List<Pad> gone; lock (gate) { gone = new List<Pad>(pads.Values); pads.Clear(); }
            foreach (var pad in gone) Lost(pad, reason);
        }
        void Lost(Pad pad, string reason)
        {
            if (pad.Closed) return;
            pad.Closed = true;
            if (reason != null) Emit("controle remoto: " + pad.Device.Label + " liberado | " + reason);
            var handler = DeviceLost; if (handler != null) handler(pad.Device.Label);
        }
        void ReadLoop(Pad pad)
        {
            string why = "dispositivo saiu";
            try
            {
                int length = pad.Device.InputReportLength; var buffer = new byte[Math.Max(length, 128)];
                using (var stream = new FileStream(pad.Device.Handle, FileAccess.Read, buffer.Length, true))
                    while (!pad.Closed && !stop.WaitOne(0))
                    {
                        var read = stream.BeginRead(buffer, 0, buffer.Length, null, null);
                        while (!read.AsyncWaitHandle.WaitOne(200)) if (pad.Closed || stop.WaitOne(0)) return;
                        int n = stream.EndRead(read); if (n <= 0) continue;
                        int size = length > 0 && n % length == 0 ? length : n; DateTime now = DateTime.Now;
                        for (int at = 0; at + size <= n && !pad.Closed; at += size) pad.Feed.Update(buffer, at, size, now);
                    }
            }
            catch (Exception ex) { why = "leitura parou: " + ex.GetType().Name; }
            finally
            {
                pad.Device.Close();
                bool removed; lock (gate) { Pad current; removed = pads.TryGetValue(pad.Device.Path, out current) && current == pad &&
                    pads.Remove(pad.Device.Path); }
                if (removed) { Lost(pad, why); RaiseChanged(); }
            }
        }
        void Emit(string text) { var log = Log; if (log != null) log(text); }
        void RaiseChanged() { var changed = Changed; if (changed != null) changed(); }
    }
}
