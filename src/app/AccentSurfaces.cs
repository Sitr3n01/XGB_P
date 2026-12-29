// Cores dos paineis (ADRs 0128 e 0129): solido, ou translucido sobre o desfoque do Windows em tres tons.
using System;
using System.Windows;
using System.Windows.Media;

namespace XGBP.Design
{
    // Gravado em appearance.json: nao renumerar.
    enum PanelMaterial { Neutral = 1, Theme = 2, ThemeDark = 3, Solid = 4 }

    // 1 neutro (Fluent Flyout), 2 tema (calendario do Windows), 3 tema escuro.
    sealed class PanelLook
    {
        public PanelMaterial Material; public Color Tint, Flyout, Muted;
        public bool Solid { get { return Material == PanelMaterial.Solid; } }
        public static readonly PanelLook Own = new PanelLook { Material = PanelMaterial.Solid };
        // Tema: os tons escuros da cor de destaque, calculados pelo proprio Windows.
        public static PanelLook Create(PanelMaterial material, Color dark, Color darker)
        {
            if (material == PanelMaterial.Neutral) return Make(material, 190, Color.FromRgb(0x20, 0x20, 0x20), .06, 0xBF);
            if (material == PanelMaterial.Theme) return Make(material, 165, dark, 0, 0xEB); // fundo mais claro: o texto secundario clareia
            if (material == PanelMaterial.ThemeDark) return Make(material, 175, darker, .08, 0xBF);
            return Own;
        }
        static PanelLook Make(PanelMaterial material, byte alpha, Color tint, double lift, byte muted)
        {
            Func<byte, byte> up = v => (byte)Math.Round(v + (255 - v) * lift);
            // Tema muito claro (amarelo, por exemplo): escurece o tom ate os textos passarem, inclusive num botao em foco.
            var second = Color.FromRgb(muted, muted, muted); Func<Color> glass = () => Color.FromArgb(alpha, tint.R, tint.G, tint.B);
            for (int n = 0; n < 60 && (AccentPalette.Contrast(Colors.White, Focused(glass())) < 4.65 ||
                AccentPalette.Contrast(second, Over(glass(), Bright)) < 4.6 || AccentPalette.Contrast(second, tint) < 4.6); n++)
                tint = Color.FromRgb((byte)(tint.R * .94), (byte)(tint.G * .94), (byte)(tint.B * .94));
            return new PanelLook { Material = material, Tint = glass(), Flyout = Color.FromRgb(up(tint.R), up(tint.G), up(tint.B)), Muted = second };
        }
        // Referencia de contraste do destaque: um fundo claro ja borrado sob o tom, com e sem o botao em foco.
        static readonly Color Bright = Color.FromRgb(0x98, 0x98, 0x98), Veil = Color.FromArgb(0x20, 255, 255, 255);
        static Color Focused(Color tint) { return Over(Veil, Over(tint, Bright)); }
        public Color[] Samples() { return new[] { Over(Tint, Bright), Focused(Tint), Flyout }; }
        // Contorno e preenchimentos: medidos sobre um fundo medio. Exigir o claro deixaria o contorno branco, sem a cor do tema.
        public Color[] Graphics() { return new[] { Over(Tint, Color.FromRgb(0x60, 0x60, 0x60)), Flyout }; }
        public static Color Over(Color top, Color below)
        {
            double a = top.A / 255.0; Func<byte, byte, byte> mix = (t, b) => (byte)Math.Round(t * a + b * (1 - a));
            return Color.FromRgb(mix(top.R, below.R), mix(top.G, below.G), mix(top.B, below.B));
        }
        public bool Same(PanelLook other) { return other != null && Material == other.Material && Tint == other.Tint; }
    }

    // As cores de superficie da barra. O valor padrao e o painel solido; Use troca todas, e os pinceis do XAML acompanham.
    public sealed partial class AccentState
    {
        static Color Argb(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static DependencyProperty Tone(string name, uint argb)
        { return DependencyProperty.Register(name, typeof(Color), typeof(AccentState), new PropertyMetadata(Argb(argb))); }
        public static readonly DependencyProperty RailProperty = Tone("Rail", 0xF2141414), PanelProperty = Tone("Panel", 0xFA1F1F1F),
            CardProperty = Tone("Card", 0xFF2B2B2B), HoverProperty = Tone("Hover", 0xFF383838), SelectedProperty = Tone("Selected", 0xFF333333),
            PressedProperty = Tone("Pressed", 0xFF404040), FlyoutProperty = Tone("Flyout", 0xFF2C2C2C),
            DescriptionProperty = Tone("Description", 0xFF2B2B2B), ShadeProperty = Tone("Shade", 0xD92B2B2B),
            MeterProperty = Tone("Meter", 0xFF505050), DividerProperty = Tone("Divider", 0xFF404040),
            DescriptionEdgeProperty = Tone("DescriptionEdge", 0xFF454545), DimProperty = Tone("Dim", 0x48000000), EdgeProperty = Tone("Edge", 0xFF404040),
            MutedProperty = Tone("Muted", 0xFFBFBFBF);
        static readonly DependencyProperty[] Tones = { RailProperty, PanelProperty, CardProperty, HoverProperty, SelectedProperty,
            PressedProperty, FlyoutProperty,
            DescriptionProperty, ShadeProperty, MeterProperty, DividerProperty, DescriptionEdgeProperty, DimProperty, EdgeProperty, MutedProperty };
        public Color Rail { get { return (Color)GetValue(RailProperty); } }
        public Color Panel { get { return (Color)GetValue(PanelProperty); } }
        public Color Card { get { return (Color)GetValue(CardProperty); } }
        public Color Hover { get { return (Color)GetValue(HoverProperty); } }
        public Color Selected { get { return (Color)GetValue(SelectedProperty); } }
        public Color Pressed { get { return (Color)GetValue(PressedProperty); } }
        public Color Flyout { get { return (Color)GetValue(FlyoutProperty); } }
        public Color Description { get { return (Color)GetValue(DescriptionProperty); } }
        public Color Shade { get { return (Color)GetValue(ShadeProperty); } }
        public Color Meter { get { return (Color)GetValue(MeterProperty); } }
        public Color Divider { get { return (Color)GetValue(DividerProperty); } }
        public Color DescriptionEdge { get { return (Color)GetValue(DescriptionEdgeProperty); } }
        public Color Dim { get { return (Color)GetValue(DimProperty); } }
        public Color Edge { get { return (Color)GetValue(EdgeProperty); } }
        public Color Muted { get { return (Color)GetValue(MutedProperty); } }
        internal const uint OwnDim = 0x48000000, GlassEdge = 0x2EFFFFFF;
        internal bool Own { get { return Array.TrueForAll(Tones, t => (Color)GetValue(t) == (Color)t.GetMetadata(typeof(AccentState)).DefaultValue); } }
        internal void Use(PanelLook look)
        {
            foreach (var tone in Tones) SetValue(tone, tone.GetMetadata(typeof(AccentState)).DefaultValue);
            if (look.Solid) return;
            // Painel, trilho e borda sem pintura propria: vem do compositor. Botoes sao veus brancos, como os do Windows.
            SetValue(RailProperty, Argb(0)); SetValue(PanelProperty, Argb(0)); SetValue(EdgeProperty, Argb(0));
            SetValue(DimProperty, Argb(0x01000000)); // quase nada: a camada ainda recebe os cliques
            SetValue(CardProperty, Argb(0x12FFFFFF)); SetValue(HoverProperty, Argb(0x20FFFFFF)); SetValue(SelectedProperty, Argb(0x20FFFFFF));
            SetValue(PressedProperty, Argb(0x0CFFFFFF)); SetValue(MeterProperty, Argb(0x40FFFFFF)); SetValue(DividerProperty, Argb(GlassEdge));
            SetValue(DescriptionEdgeProperty, Argb(GlassEdge)); SetValue(MutedProperty, look.Muted);
            // Listas e dicas flutuam sobre o conteudo: opacas.
            SetValue(FlyoutProperty, look.Flyout); SetValue(DescriptionProperty, look.Flyout);
            SetValue(ShadeProperty, Color.FromArgb(0xD9, look.Flyout.R, look.Flyout.G, look.Flyout.B));
        }
    }
}
