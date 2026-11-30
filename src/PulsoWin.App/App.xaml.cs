// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using PulsoWin.Presentation.Services;
using PulsoWin.Core.Localization;

namespace PulsoWin.App;

/// <summary>
/// La app solo se cierra cuando la persona cierra la ventana. Un error inesperado se registra en
/// %LOCALAPPDATA%\PulsoWin\logs\errores.log y se muestra, pero no tumba la aplicación.
/// </summary>
public partial class App : Application
{
    private static readonly string ErrorLog = Path.Combine(AppPaths.DataDir, "logs", "errores.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        // Idioma antes de cualquier texto (también en el instalador elevado, cuyos mensajes llegan a la app).
        L.Culture = LanguagePreference.Resolve(LanguagePreference.Load(), CultureInfo.CurrentUICulture);
        CultureInfo.DefaultThreadCurrentUICulture = L.Culture;
        Thread.CurrentThread.CurrentUICulture = L.Culture;

        // Paquete de la Store (sin allowElevation): los modos auxiliares elevados no existen; si alguien los invoca, sale.
        if (!Core.Common.AppPackage.CanElevate && e.Args.Length > 0
            && (e.Args[0] == ElevatedUpdates.Switch || e.Args[0] == Core.Network.ElevatedTrafficSource.Switch))
        {
            Shutdown(1);
            return;
        }

        // Modo auxiliar elevado (instalar Windows Update): sin ventana, en un hilo MTA para COM, y termina.
        if (e.Args.Length > 0 && e.Args[0] == ElevatedUpdates.Switch)
        {
            int code;
            try
            {
                code = Task.Run(() => ElevatedUpdates.RunHelper(e.Args)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log("instalador de Windows Update", ex);
                code = 1;
            }
            Shutdown(code);
            return;
        }

        // Modo auxiliar elevado (red por proceso): sin ventana; mide con ETW y envía cifras a la app hasta que se cierre.
        if (e.Args.Length > 0 && e.Args[0] == Core.Network.ElevatedTrafficSource.Switch)
        {
            int code;
            try
            {
                code = Core.Network.NetworkHelper.Run(e.Args);
            }
            catch (Exception ex)
            {
                Log("auxiliar de red", ex);
                code = 1;
            }
            Shutdown(code);
            return;
        }

        // La app abre SIEMPRE sin pedir administrador (requisito 9.2 de Windows): lo que necesita permiso va en
        // procesos auxiliares acotados, y se pide solo cuando la persona usa esa función.

        // Errores en el hilo de la interfaz (incluye comandos async): se registran y la app sigue viva.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        // Tareas en segundo plano cuyo error nadie esperó: se registran y se marcan como observadas.
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log("tarea en segundo plano", args.Exception);
            args.SetObserved();
        };
        // Último recurso (hilos ajenos a WPF): .NET no permite seguir, pero al menos queda registro.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) Log("error fatal", ex);
        };
        base.OnStartup(e);
        Themes.ThemeManager.Apply(ThemePreference.LoadIsLight());   // tema guardado (oscuro si no hay)
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log("interfaz", e.Exception);
        MessageBox.Show(
            L.F("Err_Unexpected", e.Exception.Message, ErrorLog),
            "PulsoWin", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static void Log(string origin, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ErrorLog)!);
            File.AppendAllText(ErrorLog, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ({origin}) {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException)
        {
            // Si ni siquiera se puede escribir el registro, no hay nada más que hacer sin cerrar la app.
        }
    }
}
