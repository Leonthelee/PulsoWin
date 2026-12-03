// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using PulsoWin.Presentation.Services;

namespace PulsoWin.App;

/// <summary>Diálogo de confirmación con el estilo de la app. true solo si se pulsa «Sí, continuar».</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        foreach (var block in MessageBlocks.Split(message))
            Body.Children.Add(block.IsList ? BuildList(block.Lines) : BuildParagraph(block.Lines));
        Loaded += (_, _) => NoButton.Focus();   // por seguridad, Enter no confirma sin querer
    }

    /// <summary>Pregunta y espera la respuesta. Sin ventana dueña visible, se centra en la pantalla.</summary>
    public static bool Ask(Window? owner, string title, string message)
    {
        var dialog = new ConfirmDialog(title, message);
        if (owner is { IsVisible: true }) dialog.Owner = owner;
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog() == true;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void No_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not Button) DragMove();
    }

    private TextBlock BuildParagraph(IReadOnlyList<string> lines)
    {
        var text = new TextBlock
        {
            Text = string.Join(Environment.NewLine, lines),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 20,
            Margin = new Thickness(0, 0, 0, 10),
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        return text;
    }

    private Border BuildList(IReadOnlyList<string> items)
    {
        var list = new StackPanel();
        foreach (var item in items)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var dot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 6, 10, 0), VerticalAlignment = VerticalAlignment.Top };
            dot.SetResourceReference(Shape.FillProperty, "Cyan");
            DockPanel.SetDock(dot, Dock.Left);
            var text = new TextBlock { Text = item, TextWrapping = TextWrapping.Wrap };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            text.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            row.Children.Add(dot);
            row.Children.Add(text);
            list.Children.Add(row);
        }

        var box = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new ScrollViewer { Content = list, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };
        box.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        return box;
    }
}
