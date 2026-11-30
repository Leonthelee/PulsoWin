// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PulsoWin.Core.Localization;
using PulsoWin.Presentation.Services;
using PulsoWin.Presentation.ViewModels;

namespace PulsoWin.App;

/// <summary>
/// Vista principal. Solo conecta la ventana con su ViewModel y gestiona su ciclo de vida:
/// la lógica vive en PulsoWin.Presentation.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly CancellationTokenSource _lifetime = new();

    public MainWindow()
    {
        InitializeComponent();
        UpdateThemeButton();
        ApplyAdaptiveBounds();
        _vm = MainViewModel.Create(new WpfDialogService(this), ElevatedUpdates.InstallAsync);
        _vm.UseSignatureFrom(typeof(App).Assembly);
        DataContext = _vm;

        // Huevo de pascua: solo existe desde el uso 21 (y ese día aparece solo). El contador es un número local.
        _vm.RegisterLaunch(new UsageCounter(System.IO.Path.Combine(AppPaths.DataDir, "usos.txt")).RegisterLaunch());

        // Huevo de pascua: PreviewKeyDown ve las flechas aunque una tabla tenga el foco (y no las consume).
        PreviewKeyDown += (_, e) =>
        {
            if (_vm.IsEasterEggOpen && e.Key == System.Windows.Input.Key.Escape)
            {
                _vm.CloseEasterEggCommand.Execute(null);
                e.Handled = true;
                return;
            }
            _vm.OnKey(e.Key.ToString());
        };

        SourceInitialized += (_, _) => UseDarkTitleBar();

        // Motor único de métricas (CPU, RAM, red): arranca con la ventana, en segundo plano, sin bloquear la interfaz.
        // Ocultar esta ventana para el Modo Gadget NO lo detiene (Loaded no se repite al mostrarla de nuevo).
        // Al cerrar, _lifetime se cancela y el servicio libera la fuente de red (y detiene la sesión ETW).
        _gadget = new GadgetMode(this, _vm.Metrics);
        Loaded += async (_, _) =>
        {
            try
            {
                await _vm.Metrics.RunAsync(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                // Cierre normal de la ventana.
            }
        };

        Loaded += async (_, _) =>
        {
            try
            {
                await _vm.Hardware.RunAsync(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                // Cierre normal de la ventana.
            }
        };
        Closed += (_, _) =>
        {
            _lifetime.Cancel();
            _gadget.Dispose();   // cierra el gadget y quita el ícono de la bandeja
            _vm.Dispose();
        };
    }

    private readonly GadgetMode _gadget;

    private void GadgetMode_Click(object sender, RoutedEventArgs e) => _gadget.Enter();

    private void ApplyAdaptiveBounds()
    {
        Rect area = SystemParameters.WorkArea;
        WindowBounds bounds = WindowSizing.FitToWorkArea(area.Left, area.Top, area.Width, area.Height);
        MinWidth = bounds.MinWidth;
        MinHeight = bounds.MinHeight;
        Width = bounds.Width;
        Height = bounds.Height;
        Left = bounds.Left;
        Top = bounds.Top;
    }

    /// <summary>
    /// Cambia al otro idioma: lo guarda y ofrece reiniciar (la pregunta va en el idioma nuevo).
    /// La nueva instancia hereda los permisos de esta (sin pedir nada).
    /// </summary>
    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var light = !Themes.ThemeManager.IsLight;
        var snapshot = SystemParameters.ClientAreaAnimation ? CaptureRoot() : null;   // sin animaciones: cambio directo
        Themes.ThemeManager.Apply(light);
        ThemePreference.Save(light);   // si no se puede guardar, el cambio vale solo para esta sesión
        UpdateThemeButton();
        if (snapshot is not null) PlayThemeReveal(snapshot);
    }

    /// <summary>Foto de la ventana con el tema que se va, a la resolución real del monitor.</summary>
    private System.Windows.Media.Imaging.BitmapSource? CaptureRoot()
    {
        if (RootGrid.ActualWidth < 1 || RootGrid.ActualHeight < 1) return null;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(RootGrid);
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(RootGrid.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(RootGrid.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(RootGrid);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>
    /// Como el firmador: la foto del tema anterior queda encima y un círculo de borde suave, con centro en el botón,
    /// crece hasta cubrir la ventana y deja ver el tema nuevo (≈0,5 s).
    /// </summary>
    private void PlayThemeReveal(System.Windows.Media.Imaging.BitmapSource snapshot)
    {
        var center = ThemeButton.TranslatePoint(new Point(ThemeButton.ActualWidth / 2, ThemeButton.ActualHeight / 2), RootGrid);
        double w = RootGrid.ActualWidth, h = RootGrid.ActualHeight;
        var radius = new[] { center, new Point(w - center.X, center.Y), new Point(center.X, h - center.Y), new Point(w - center.X, h - center.Y) }
            .Max(p => Math.Sqrt(p.X * p.X + p.Y * p.Y)) + 40;

        // Dentro del círculo transparente (se ve el tema nuevo); fuera, opaco (sigue la foto). Borde difuminado.
        var mask = new System.Windows.Media.RadialGradientBrush
        {
            MappingMode = System.Windows.Media.BrushMappingMode.Absolute,
            Center = center, GradientOrigin = center, RadiusX = 0, RadiusY = 0,
        };
        mask.GradientStops.Add(new System.Windows.Media.GradientStop(System.Windows.Media.Colors.Transparent, 0));
        mask.GradientStops.Add(new System.Windows.Media.GradientStop(System.Windows.Media.Colors.Transparent, 0.86));
        mask.GradientStops.Add(new System.Windows.Media.GradientStop(System.Windows.Media.Colors.Black, 1));

        ThemeReveal.Source = snapshot;
        ThemeReveal.Width = w;
        ThemeReveal.Height = h;
        ThemeReveal.OpacityMask = mask;
        ThemeReveal.Visibility = Visibility.Visible;

        var grow = new System.Windows.Media.Animation.DoubleAnimation(0, radius, TimeSpan.FromMilliseconds(520))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut },
        };
        grow.Completed += (_, _) =>
        {
            ThemeReveal.Visibility = Visibility.Collapsed;
            ThemeReveal.OpacityMask = null;
            ThemeReveal.Source = null;
        };
        mask.BeginAnimation(System.Windows.Media.RadialGradientBrush.RadiusYProperty, grow.Clone());
        mask.BeginAnimation(System.Windows.Media.RadialGradientBrush.RadiusXProperty, grow);
    }

    /// <summary>Como en el firmador: el ícono muestra el tema al que se cambia (sol = claro, luna = oscuro).</summary>
    private void UpdateThemeButton()
    {
        var light = Themes.ThemeManager.IsLight;
        ThemeIcon.Text = light ? "" : "";   // Segoe Fluent/MDL2: QuietHours (luna) · Brightness (sol)
        var tip = L.T(light ? "Theme_ToDark" : "Theme_ToLight");
        ThemeButton.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(ThemeButton, tip);
    }

    private void Language_Click(object sender, RoutedEventArgs e)
    {
        var next = LanguagePreference.Next(L.Culture);
        if (!LanguagePreference.Save(next)) return;
        var culture = L.Pick(next);
        if (MessageBox.Show(this, L.T("Lang_Restart", culture), "PulsoWin", MessageBoxButton.YesNo, MessageBoxImage.Question)
            != MessageBoxResult.Yes) return;

        try
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false,
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return; // no se pudo abrir la nueva: esta sigue abierta y el idioma cambia la próxima vez
        }
        Close();
    }

    private void ProfileLink_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Signature.HasSafeProfileLink) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_vm.Signature.Profile) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Sin navegador predeterminado: no pasa nada, el enlace queda visible para copiarlo.
        }
    }

    /// <summary>Barra de título oscura (Windows 10 20H1+ y 11), a juego con el tema.</summary>
    private void UseDarkTitleBar()
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        var enabled = 1;
        var hwnd = new WindowInteropHelper(this).Handle;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
