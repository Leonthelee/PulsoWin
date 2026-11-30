// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
namespace PulsoWin.Presentation.Services;

/// <summary>
/// Tema de la ventana principal: oscuro (neón retro, el de siempre) o claro.
/// Se guarda en %LOCALAPPDATA%\PulsoWin\tema.txt; si no hay nada guardado, arranca oscuro.
/// </summary>
public static class ThemePreference
{
    public const string Dark = "oscuro";
    public const string Light = "claro";

    public static string DefaultPath => Path.Combine(AppPaths.DataDir, "tema.txt");

    /// <summary>true si el tema guardado es claro. Cualquier otro valor (o ninguno) es oscuro.</summary>
    public static bool LoadIsLight(string? path = null)
    {
        try
        {
            var file = path ?? DefaultPath;
            return File.Exists(file) && string.Equals(File.ReadAllText(file).Trim(), Light, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Guarda la elección. Devuelve false si no se pudo escribir (el cambio vale solo para esta sesión).</summary>
    public static bool Save(bool isLight, string? path = null)
    {
        try
        {
            var file = path ?? DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, isLight ? Light : Dark);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
