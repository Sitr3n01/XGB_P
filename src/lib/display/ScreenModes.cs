// Modos de tela oferecidos pelo Windows e a escolha entre eles (ADR 0127). Sem chamadas nativas.
using System;
using System.Collections.Generic;

namespace XGBP.Display
{
    // Os quatro modos do Win+P. Unknown quando o Windows nao diz qual vale.
    public enum ScreenLayout { Unknown, PcOnly, Clone, Extend, SecondOnly }

    public sealed class ScreenMode
    {
        public int Width, Height, Hz;
        public ScreenMode() { }
        public ScreenMode(int width, int height, int hz) { Width = width; Height = height; Hz = hz; }
        public bool SameSize(ScreenMode other) { return other != null && Width == other.Width && Height == other.Height; }
        public bool Same(ScreenMode other) { return SameSize(other) && Hz == other.Hz; }
        public string Size { get { return Width + " × " + Height; } }
        public override string ToString() { return Size + " · " + Hz + " Hz"; }
    }

    // Uma area de trabalho: ao duplicar, a mesma aparece em mais de um monitor.
    public sealed class ScreenInfo
    {
        public string Device = "", Name = "";
        public bool Primary;
        public ScreenMode Current, Native;
        public List<ScreenMode> Modes = new List<ScreenMode>();

        public List<ScreenMode> Sizes()
        {
            var sizes = new List<ScreenMode>();
            foreach (var mode in Modes) if (!sizes.Exists(s => s.SameSize(mode))) sizes.Add(mode);
            sizes.Sort((a, b) => a.Width * a.Height != b.Width * b.Height ? b.Width * b.Height - a.Width * a.Height : b.Width - a.Width);
            return sizes;
        }
        public List<int> Rates(ScreenMode size)
        {
            var rates = new List<int>();
            foreach (var mode in Modes) if (mode.SameSize(size) && !rates.Contains(mode.Hz)) rates.Add(mode.Hz);
            rates.Sort((a, b) => b - a); return rates;
        }
        // Resolucao nova: mantem a taxa atual; sem ela, a maior abaixo; sem nenhuma abaixo, a menor que existir.
        public ScreenMode Pick(ScreenMode size)
        {
            var rates = Rates(size); if (rates.Count == 0) return null;
            int wanted = Current == null ? int.MaxValue : Current.Hz;
            foreach (int hz in rates) if (hz <= wanted) return new ScreenMode(size.Width, size.Height, hz);
            return new ScreenMode(size.Width, size.Height, rates[rates.Count - 1]);
        }
    }

    public sealed class ScreenState
    {
        public List<ScreenInfo> Screens = new List<ScreenInfo>();
        public ScreenLayout Layout;
        public int Connected; // monitores ligados ao PC, ativos ou nao
        public ScreenInfo Main { get { return Screens.Find(s => s.Primary) ?? (Screens.Count > 0 ? Screens[0] : null); } }
        public ScreenInfo Find(string device) { return Screens.Find(s => s.Device == device); }
        public string Describe()
        {
            var parts = new List<string>();
            foreach (var s in Screens) parts.Add(s.Current + (s.Primary ? " principal" : "") + ", " + s.Modes.Count + " modos");
            return "modo=" + Layout + "; conectadas=" + Connected + "; " + string.Join(" | ", parts.ToArray());
        }
    }
}
