// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PulsoWin.Core.Cleaning;
using PulsoWin.Core.Updates;
using PulsoWin.Presentation.Services;
using PulsoWin.Core.Localization;

namespace PulsoWin.Presentation.ViewModels;

/// <summary>
/// Pestaña Actualizar, todo dentro de PulsoWin:
/// 1) «Buscar» consulta winget y Windows Update en segundo plano, sin abrir otras pantallas.
/// 2) Al terminar muestra en una sola lista todo lo pendiente. Se marca una, varias o todas (casilla de la cabecera).
/// 3) «Proceder» instala lo marcado: programas con winget y Windows Update con un único permiso de administrador.
///    Cada fila muestra su avance, la barra de arriba el avance total, y «Cancelar» detiene lo que queda.
/// </summary>
public sealed partial class UpdatesViewModel(
    WingetClient winget,
    Func<WindowsUpdateScanResult> queryWindowsUpdate,
    Func<IReadOnlyList<string>, Task<WindowsUpdateInstallResult>> installWindowsUpdates,
    IDialogService dialogs,
    StatusBar status,
    string dataDir) : ObservableObject
{
    public ObservableCollection<UpdateRow> Items { get; } = [];

    private SelectAllState<UpdateRow>? _selectAll;
    private SelectAllState<UpdateRow> SelectAllTracker =>
        _selectAll ??= new SelectAllState<UpdateRow>(Items, OnSelectionChanged);

    /// <summary>Casilla «seleccionar todo» de la cabecera: true, false o null (algunas marcadas).</summary>
    public bool? AllSelected
    {
        get => SelectAllTracker.Value;
        set => SelectAllTracker.Value = value;
    }

    /// <summary>Cuántas hay marcadas, para que se vea qué va a instalar «Proceder».</summary>
    public string SelectionText => Items.Count == 0
        ? ""
        : L.F("Upd_SelectionCount", Items.Count(i => i.IsSelected), Items.Count);

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(AllSelected));
        OnPropertyChanged(nameof(SelectionText));
    }

    [ObservableProperty]
    private string _summary = L.T("Upd_Intro");

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand), nameof(ProceedCommand), nameof(SelectAllCommand))]
    private bool _isBusy;

    [ObservableProperty] private string _busyLabel = "";

    /// <summary>Buscando: la barra de arriba se mueve sin porcentaje (no se sabe cuánto falta).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverallIndeterminate))]
    private bool _isSearching;

    /// <summary>Instalando algo que no informa cifra (Windows Update, o winget ya instalando): la barra se mueve sin porcentaje.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverallIndeterminate))]
    private bool _isWorkingWithoutPercent;

    /// <summary>La barra de arriba no muestra porcentaje mientras no se sabe cuánto falta.</summary>
    public bool IsOverallIndeterminate => IsSearching || IsWorkingWithoutPercent;

    /// <summary>Avance total de 0 a 100 mientras se instala: las terminadas más lo que lleva la actual.</summary>
    [ObservableProperty] private double _overallProgress;

    [ObservableProperty] private string _progressText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isInstalling;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _cancelRequested;

    private CancellationTokenSource? _cancel;
    private bool _installingWindows;

    // ------------------------------------------------------------------ buscar

    private bool CanSearch() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private async Task SearchAsync()
    {
        IsBusy = true;
        IsSearching = true;
        ProgressText = "";
        BusyLabel = L.T("Busy_Searching");
        status.Message = L.T("Upd_Searching");
        try
        {
            var wingetTask = winget.ListUpgradesAsync();
            var wuTask = Task.Run(queryWindowsUpdate);
            await Task.WhenAll(wingetTask, wuTask);
            var programs = wingetTask.Result;
            var windows = wuTask.Result;

            _ = SelectAllTracker; // se suscribe a la lista antes de llenarla
            Items.Clear();
            foreach (var u in windows.Updates.Where(u => WindowsUpdateInstaller.IsValidUpdateId(u.UpdateId)))
                Items.Add(UpdateRow.FromWindows(u));
            foreach (var p in programs.Packages) Items.Add(UpdateRow.FromWinget(p));

            var programCount = Items.Count(i => i.Kind == UpdateKind.Program);
            var windowsCount = Items.Count(i => i.Kind == UpdateKind.Windows);
            Summary = Items.Count == 0
                ? L.T("Upd_AllUpToDate")
                : L.F("Upd_Found", windowsCount, programCount);
            var notes = new List<string>();
            if (!programs.IsAvailable) notes.Add("winget: " + programs.Error);
            if (!windows.IsAvailable) notes.Add("Windows Update: " + windows.Error);
            if (notes.Count > 0) Summary += "  (" + string.Join(" · ", notes) + ")";
            status.Message = L.T("Upd_SearchDone");
        }
        catch (Exception ex)
        {
            status.Message = L.F("Upd_SearchFailed", ex.Message);
        }
        finally
        {
            IsSearching = false;
            IsBusy = false;
            BusyLabel = "";
            OnSelectionChanged();
            ProceedCommand.NotifyCanExecuteChanged();
            SelectAllCommand.NotifyCanExecuteChanged();
        }
    }

    private bool HasItems() => !IsBusy && Items.Count > 0;

    /// <summary>Botón «Marcar todo»: si falta alguna, las marca todas; si ya están todas, las desmarca.</summary>
    [RelayCommand(CanExecute = nameof(HasItems))]
    private void SelectAll()
    {
        var mark = Items.Any(i => !i.IsSelected);
        foreach (var item in Items) item.IsSelected = mark;
    }

    // ------------------------------------------------------------------ cancelar

    private bool CanCancel() => IsInstalling && !CancelRequested;

    /// <summary>
    /// Detiene la actualización en curso (cierra winget) y salta las que faltan. Las de Windows no se cortan a medias:
    /// si se están instalando, la cancelación se aplica al terminar ese paso.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        CancelRequested = true;
        status.Message = _installingWindows ? L.T("Upd_CancelAfterWindows") : L.T("Upd_Cancelling");
        _cancel?.Cancel();
    }

    // ------------------------------------------------------------------ proceder

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task ProceedAsync()
    {
        var selected = Items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            status.Message = L.T("Upd_SelectOne");
            return;
        }

        var windows = selected.Where(i => i.Kind == UpdateKind.Windows).ToList();
        var programs = selected.Where(i => i.Kind == UpdateKind.Program).ToList();
        var preview = string.Join(Environment.NewLine, selected.Take(10).Select(i =>
            i.Kind == UpdateKind.Windows ? $"• Windows: {i.Name}" : $"• {i.Name}: {i.CurrentVersion} → {i.NewVersion}"));
        if (selected.Count > 10) preview += Environment.NewLine + L.F("Upd_AndMore", selected.Count - 10);
        var message = L.F("Upd_Confirm_Head", selected.Count, preview)
                      + (windows.Count > 0 ? L.T("Upd_Confirm_Windows") : "")
                      + (programs.Count > 0 ? L.T("Upd_Confirm_Programs") : "")
                      + L.T("Upd_Confirm_End");
        if (!dialogs.Confirm(L.T("Upd_ConfirmTitle"), message))
        {
            status.Message = L.T("Upd_Cancelled");
            return;
        }

        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        var token = cancel.Token;
        IsBusy = true;
        IsInstalling = true;
        BusyLabel = L.T("Busy_Updating");
        var log = new List<string> { L.F("Log_UpdatesHeader", DateTime.Now.ToString("F", CultureInfo.CurrentCulture)), "" };
        var total = selected.Count;
        var finished = 0;
        var ok = 0;
        var failed = 0;
        var stopped = 0;
        var reboot = false;

        void ShowOverall(double currentFraction = 0, bool withoutPercent = false)
        {
            IsWorkingWithoutPercent = withoutPercent;
            OverallProgress = Math.Clamp((finished + currentFraction) / total * 100, 0, 100);
            var current = Math.Min(finished + 1, total);
            // Sin cifra no se muestra porcentaje: solo cuál va de cuántas.
            ProgressText = withoutPercent
                ? L.F("Upd_ProgressNoPercent", current, total)
                : L.F("Upd_Progress", current, total, OverallProgress);
        }

        ShowOverall();
        try
        {
            if (windows.Count > 0)
            {
                _installingWindows = true;
                foreach (var row in windows)
                {
                    row.Status = L.T("Upd_RowInstalling");
                    row.IsProgressIndeterminate = true;
                    row.ShowProgress = true;
                }
                status.Message = L.F("Upd_InstallingWindows", windows.Count);
                ShowOverall(withoutPercent: true);   // Windows Update no informa cuánto lleva
                WindowsUpdateInstallResult result;
                try
                {
                    result = await installWindowsUpdates(windows.Select(w => w.Id).ToList());
                }
                finally
                {
                    _installingWindows = false;
                    foreach (var row in windows) row.ShowProgress = false;
                }
                if (result.Error is not null)
                {
                    foreach (var row in windows) row.Status = result.Cancelled ? L.T("Upd_RowCancelled") : L.F("Common_Error", result.Error);
                    failed += windows.Count;
                    log.Add($"[windows] {(result.Cancelled ? "cancelado" : "error")}: {result.Error}");
                }
                else
                {
                    reboot = result.RebootRequired;
                    foreach (var row in windows)
                    {
                        var item = result.Items.FirstOrDefault(r => string.Equals(r.UpdateId, row.Id, StringComparison.OrdinalIgnoreCase));
                        var success = item?.Succeeded == true;
                        row.Status = success
                            ? (reboot ? L.T("Upd_RowInstalledReboot") : L.T("Upd_RowInstalled"))
                            : L.F("Upd_RowNotInstalled", item?.ResultCode ?? -1);
                        if (success) { ok++; row.IsSelected = false; } else failed++;
                        log.Add($"[windows {row.NewVersion}] {(success ? "OK" : "FAIL")} · {row.Name}");
                    }
                }
                finished += windows.Count;
                ShowOverall();
            }

            foreach (var row in programs)
            {
                if (token.IsCancellationRequested)
                {
                    row.Status = L.T("Upd_RowSkipped");
                    stopped++;
                    log.Add($"[{row.Id}] SKIP · cancelado antes de empezar");
                    continue;
                }

                row.Status = L.T("Upd_RowUpdating");
                row.Progress = 0;
                row.IsProgressIndeterminate = true;
                row.ShowProgress = true;
                status.Message = L.F("Upd_Updating", row.Name);
                ShowOverall(withoutPercent: true);   // hasta que winget dibuje su primera cifra

                // En la app los avisos llegan en diferido al hilo de la interfaz: al terminar la fila se ignoran los tardíos.
                var live = true;
                var progress = new UiProgress<double>(percent =>
                {
                    if (!live) return;
                    row.IsProgressIndeterminate = percent >= 100;   // descarga lista: ahora instala (sin cifra)
                    row.Progress = percent;
                    row.Status = percent >= 100
                        ? L.T("Upd_RowInstallingPackage")
                        : L.F("Upd_RowDownloading", percent);
                    // La instalación, sin cifra, se lleva el último 10 %: mientras dura, la barra se mueve sin porcentaje.
                    ShowOverall(percent / 100 * 0.9, withoutPercent: percent >= 100);
                });

                try
                {
                    var res = await winget.UpgradeWithProgressAsync(row.Id, progress, token);
                    live = false;
                    if (res.Succeeded) { ok++; row.Status = L.T("Upd_RowUpdated"); row.IsSelected = false; }
                    else { failed++; row.Status = L.F("Common_Error", res.Summary); }
                    log.Add($"[{row.Id}] {(res.Succeeded ? "OK" : "FAIL")} (exit {res.ExitCode}) · {res.Summary}");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    live = false;
                    stopped++;
                    row.Status = L.T("Upd_RowStopped");
                    log.Add($"[{row.Id}] CANCEL · detenido a mitad de camino");
                }
                finally
                {
                    live = false;
                    row.ShowProgress = false;
                    finished++;
                    ShowOverall();
                }
            }

            string logPath;
            try { logPath = CleanLog.Write(dataDir, log); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logPath = L.F("Log_WriteFailed", ex.Message);
            }
            Summary = L.F("Upd_Done", ok, failed)
                      + (stopped > 0 ? L.F("Upd_DoneStopped", stopped) : "")
                      + (reboot ? L.T("Upd_DoneReboot") : "");
            status.Message = L.F("Upd_Finished", logPath);
        }
        catch (Exception ex)
        {
            foreach (var row in selected.Where(r => r.Status.Contains('…'))) row.Status = L.T("Upd_RowInterrupted");
            status.Message = L.F("Upd_Interrupted", ok, failed, ex.Message);
        }
        finally
        {
            foreach (var row in selected) row.ShowProgress = false;
            _cancel = null;
            _installingWindows = false;
            IsInstalling = false;
            CancelRequested = false;
            IsBusy = false;
            BusyLabel = "";
            ProgressText = "";
            OverallProgress = 0;
            IsWorkingWithoutPercent = false;
        }
    }
}

/// <summary>
/// Como <see cref="Progress{T}"/>: entrega cada aviso en el hilo de la interfaz si lo hay. Sin contexto (pruebas,
/// consola) avisa en el acto, en el mismo hilo, para que el orden de los avisos sea siempre el mismo.
/// </summary>
internal sealed class UiProgress<T>(Action<T> handler) : IProgress<T>
{
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    public void Report(T value)
    {
        if (_context is null) handler(value);
        else _context.Post(_ => handler(value), null);
    }
}
