// Linhas comuns dos paineis (ADR 0131): rotulo com a seta no fim da linha e texto de confirmacao.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XGBP.Design
{
    sealed partial class Preview
    {
        // Botao compacto de uma linha, usado nos seletores e listas do Som e do Desempenho.
        Button PanelButton(Panel parent, string label, string tag, Action callback)
        {
            var button = new Button { Tag = tag, Style = (Style)window.FindResource("Action"), FontSize = 16,
                Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 5), MinHeight = 40 };
            SetPanelLabel(button, label); button.ToolTip = label;
            WireMotion(button);
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            button.Click += delegate { InvokeSoundAction(button, callback); };
            button.GotKeyboardFocus += delegate { button.BringIntoView(); };
            parent.Children.Add(button); actions.Add(button);
            return button;
        }

        // Lista flutuante, como um menu: ancorada sob o seletor e por cima dos controles seguintes, sem empurrar o layout.
        Border openFlyout;
        // A lista flutua sem empurrar os controles, entao o corpo reserva o espaco que faltar: sem isso, um painel curto a corta.
        Border flyout { get { return openFlyout; } set { openFlyout = value; if (value == null) body.MinHeight = 0; } }
        Button flyoutSelector;
        void Flyout(Panel parent, Panel choices, Button selector)
        {
            var list = new ScrollViewer { Content = choices, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Padding = new Thickness(0, 0, 8, 0) };
            var frame = new Border { Background = Brush("SurfaceFlyout"), BorderBrush = Brush("Divider"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(6), Child = list,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = .55,
                    Color = Colors.Black } };
            frame.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = parent });
            var anchor = new Canvas { Height = 0 };
            anchor.Children.Add(frame); Panel.SetZIndex(anchor, 10); parent.Children.Add(anchor);
            flyout = frame; flyoutSelector = selector;
            // Sempre, mesmo quando ja cabe: a tela ou o layout podem mudar com a lista aberta.
            frame.SizeChanged += delegate { if (flyout == frame) body.MinHeight = frame.TranslatePoint(new Point(0, frame.ActualHeight), body).Y + 4; };
            frame.GotKeyboardFocus += delegate { frame.BringIntoView(); }; // a lista inteira, nao so a opcao em foco
            MotionReveal(frame, MotionNormal, 0, 8);
        }
        static void FlyoutChoice(Button b) { b.FontSize = 14; ((TextBlock)b.Content).FontSize = 14; b.Background = Brushes.Transparent; }

        static readonly string[] RowMarks = { "▾", "▴", "↗" };
        // Lista (▾ ▴) e outro programa (↗) ficam na borda direita, como nas Configuracoes; sem seta, so o texto.
        void SetPanelLabel(Button button, string label)
        {
            if (PanelLabel(button) == label) return; // o Desempenho repete a leitura a cada segundo
            string mark = Array.Find(RowMarks, m => label.EndsWith(m, StringComparison.Ordinal)); button.Uid = label;
            var name = Text(mark == null ? label : label.Substring(0, label.Length - mark.Length).TrimEnd(), 16, "TextPrimary");
            name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
            button.HorizontalContentAlignment = mark == null ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            if (mark == null) { button.Content = name; return; }
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width =
                GridLength.Auto });
            var end = Text(mark, 14, "Muted"); end.Margin = new Thickness(12, 0, 0, 0); end.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(end, 1); line.Children.Add(name); line.Children.Add(end); button.Content = line;
        }
        static string PanelLabel(Button button) { return button.Uid; }
        // Pergunta e explicacao antes de Cancelar e Confirmar, com espaco ate os botoes.
        void ConfirmationText(string question, string detail)
        {
            var ask = Text(question, 19, "TextPrimary"); ask.Margin = new Thickness(2, 0, 0, 4); body.Children.Add(ask);
            var note = Text(detail, 15, "Muted"); note.Margin = new Thickness(2, 0, 0, 10); body.Children.Add(note);
        }
        static TextBlock RowNote(TextBlock text) { text.Margin = new Thickness(12, 2, 12, 8); return text; }
    }
}
