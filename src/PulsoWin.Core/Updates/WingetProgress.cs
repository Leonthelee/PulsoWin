// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Globalization;
using System.Text.RegularExpressions;

namespace PulsoWin.Core.Updates;

/// <summary>
/// Lee el avance de una línea de salida de <c>winget upgrade</c>. Winget dibuja la descarga como
/// <c>██████▒▒▒▒  12.0 MB / 50.6 MB</c> y otros pasos como <c>  45%</c>. No depende del idioma de Windows.
/// </summary>
public static partial class WingetProgress
{
    [GeneratedRegex(@"(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)\s*/\s*(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizesRegex();

    [GeneratedRegex(@"(?<![\d.,])(\d{1,3})\s?%", RegexOptions.CultureInvariant)]
    private static partial Regex PercentRegex();

    /// <summary>Porcentaje de 0 a 100 que muestra la línea, o null si la línea no trae avance.</summary>
    public static double? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;

        var sizes = SizesRegex().Match(line);
        if (sizes.Success)
        {
            var done = ToBytes(sizes.Groups[1].Value, sizes.Groups[2].Value);
            var total = ToBytes(sizes.Groups[3].Value, sizes.Groups[4].Value);
            if (done is { } d && total is { } t && t > 0) return Math.Clamp(d / t * 100, 0, 100);
        }

        var percent = PercentRegex().Match(line);
        if (percent.Success && int.TryParse(percent.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var p)
            && p <= 100)
            return p;

        return null;
    }

    private static double? ToBytes(string number, string unit)
    {
        if (!double.TryParse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return null;
        return unit.ToUpperInvariant() switch
        {
            "KB" => value * 1024,
            "MB" => value * 1024 * 1024,
            "GB" => value * 1024 * 1024 * 1024,
            _ => value,
        };
    }
}
