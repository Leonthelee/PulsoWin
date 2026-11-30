// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Windows;
using System.Windows.Media;

namespace PulsoWin.App.Themes;

/// <summary>
/// Cambia en vivo entre el tema oscuro (neón retro, definido en NeonRetro.xaml) y el claro.
/// Reemplaza en los recursos de la app los pinceles de superficie y texto, que las vistas usan con DynamicResource.
/// El héroe animado y el Modo Gadget conservan su paleta oscura propia.
/// </summary>
public static class ThemeManager
{
    // Contraste del claro: texto #1B1530 sobre #F4F2FB ≈ 16:1; tenue #574E7E ≈ 7:1; acentos ≥ 4.5:1 (WCAG AA).
    private static readonly Dictionary<string, string> LightPalette = new()
    {
        ["Bg"] = "#F4F2FB",
        ["Surface"] = "#FFFFFF",
        ["SurfaceAlt"] = "#EEEAF8",
        ["Line"] = "#D6D0EC",
        ["Text"] = "#1B1530",
        ["TextDim"] = "#574E7E",
        ["Magenta"] = "#B8146F",
        ["Cyan"] = "#06737A",
        ["Green"] = "#0B7A3D",
        ["SelectionBg"] = "#E1D8FF",
        ["HoverBg"] = "#DDF3F4",
        ["GridHeaderBg"] = "#E7E2F6",
        ["ThumbBg"] = "#B9B0DC",
        ["OverlayBg"] = "#D9F4F2FB",
    };

    private static readonly (string Top, string Bottom) LightHeader = ("#E9E3FF", "#F4F2FB");

    /// <summary>true si la ventana está ahora con el tema claro.</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Aplica el tema. Con false quita los reemplazos y vuelve a los valores de NeonRetro.xaml.</summary>
    public static void Apply(bool light)
    {
        var resources = Application.Current.Resources;
        foreach (var (key, hex) in LightPalette)
        {
            if (light) resources[key] = Frozen(new SolidColorBrush(Parse(hex)));
            else resources.Remove(key);   // vuelve a resolverse en el diccionario fusionado (oscuro)
        }

        if (light)
        {
            var header = new LinearGradientBrush(Parse(LightHeader.Top), Parse(LightHeader.Bottom), 90);
            resources["HeaderGradient"] = Frozen(header);
        }
        else resources.Remove("HeaderGradient");

        IsLight = light;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
