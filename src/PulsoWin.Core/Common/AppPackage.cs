// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Runtime.InteropServices;

namespace PulsoWin.Core.Common;

/// <summary>
/// Sabe si la app corre dentro del paquete MSIX de la Microsoft Store.
/// Ese paquete no declara <c>allowElevation</c>: ahí ninguna función puede pedir administrador, así que
/// «Ver por proceso» (RED) y la instalación de actualizaciones de Windows quedan fuera. El MSI y el zip no cambian.
/// </summary>
public static class AppPackage
{
    private const int ErrorInsufficientBuffer = 122;

    private static readonly Lazy<bool> Packaged = new(Detect);

    /// <summary>true si el proceso tiene identidad de paquete (MSIX); false en el MSI, el zip o al compilar.</summary>
    public static bool IsPackaged => Packaged.Value;

    /// <summary>Las funciones que piden administrador solo existen fuera del paquete de la Store.</summary>
    public static bool CanElevate => !IsPackaged;

    private static bool Detect()
    {
        try
        {
            // Con búfer vacío: 122 (búfer insuficiente) si hay paquete; 15700 si no lo hay.
            uint length = 0;
            return GetCurrentPackageFullName(ref length, null) == ErrorInsufficientBuffer;
        }
        catch (EntryPointNotFoundException)
        {
            return false;   // Windows sin el modelo de apps empaquetadas: nunca es la versión de la Store
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetCurrentPackageFullName(ref uint packageFullNameLength, char[]? packageFullName);
}
