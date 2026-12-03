// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Text;
using PulsoWin.Core.Metrics;
using PulsoWin.Core.Network;
using PulsoWin.Core.Sensors;
using PulsoWin.Core.Updates;
using PulsoWin.Presentation.Services;
using PulsoWin.Presentation.ViewModels;

namespace PulsoWin.Tests;

/// <summary>
/// Pestaña Actualizar (avance, cancelar, selección), confirmación moderna y vuelta de «por proceso» a «por interfaz».
/// </summary>
public class UpdateProgressTests
{
    private const string TwoPackages = """
        Nombre      Id              Versión  Disponible Origen
        -----------------------------------------------------------
        GitHub CLI  GitHub.cli      2.40.0   2.41.0     winget
        Telegram    Telegram.TDesk  7.4.4    7.4.7      winget
        2 actualizaciones disponibles.
        """;

    /// <summary>winget falso: lista paquetes y, al actualizar, dibuja una barra de descarga como la real.</summary>
    private sealed class StreamingRunner(string listOutput) : IProcessRunner
    {
        public List<string> Upgraded { get; } = [];
        /// <summary>Si se fija, la actualización de ese paquete no termina hasta que se cancele.</summary>
        public string? HangOn { get; init; }
        /// <summary>Si se fija, cada actualización espera aquí (ya descargada) hasta que la prueba la suelte.</summary>
        public TaskCompletionSource? Hold { get; init; }

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, TimeSpan timeout,
            CancellationToken cancellationToken = default) =>
            RunStreamingAsync(fileName, arguments, timeout, null, cancellationToken);

        public async Task<ProcessResult> RunStreamingAsync(string fileName, IReadOnlyList<string> arguments, TimeSpan timeout,
            Action<string>? onOutput, CancellationToken cancellationToken = default)
        {
            if (!arguments.Contains("--id")) return new ProcessResult(0, listOutput, "");
            var id = arguments[arguments.ToList().IndexOf("--id") + 1];
            Upgraded.Add(id);
            onOutput?.Invoke("  ██████▒▒▒▒▒▒▒▒▒▒  10.0 MB / 40.0 MB");
            onOutput?.Invoke("  ████████████████  40.0 MB / 40.0 MB");
            if (id == HangOn) await Task.Delay(Timeout.Infinite, cancellationToken);
            if (Hold is not null) await Hold.Task.WaitAsync(cancellationToken);
            return new ProcessResult(0, "Instalado correctamente", "");
        }
    }

    private static UpdatesViewModel Create(IProcessRunner runner, IDialogService? dialogs = null) =>
        new(new WingetClient(runner, wingetPath: @"C:\fake\winget.exe"),
            () => new WindowsUpdateScanResult([]),
            _ => Task.FromResult(new WindowsUpdateInstallResult([], RebootRequired: false)),
            dialogs ?? new FakeDialogs(true), new StatusBar(),
            Path.Combine(Path.GetTempPath(), "pulsowin-tests"));

    // ------------------------------------------------------------------ avance de winget

    [Theory]
    [InlineData("  ██████▒▒▒▒▒▒▒▒▒▒  10.0 MB / 40.0 MB", 25)]
    [InlineData("  ███████████████  1,5 GB / 3,0 GB", 50)]
    [InlineData("  512 KB / 1.00 MB", 50)]
    [InlineData("   45%", 45)]
    [InlineData("  ██████████  100%", 100)]
    public void Winget_progress_lines_turn_into_a_percentage(string line, double expected)
    {
        Assert.Equal(expected, WingetProgress.Parse(line)!.Value, precision: 1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Se encontró Telegram Desktop [Telegram.TelegramDesktop] Versión 7.4.7")]
    [InlineData("Instalado correctamente")]
    [InlineData("   - ")]
    [InlineData("Versión 2.100%")]   // no es un porcentaje válido (más de 100 y pegado a otro número)
    public void Lines_without_progress_give_nothing(string line)
    {
        Assert.Null(WingetProgress.Parse(line));
    }

    [Fact]
    public void Console_bars_redrawn_with_carriage_return_arrive_as_separate_lines()
    {
        var lines = new List<string>();
        var pending = new StringBuilder();
        LineSplitter.Feed("  10%\r  55%\r  100%\r\nListo\n".AsSpan(), pending, lines.Add);
        LineSplitter.Feed("sin salto".AsSpan(), pending, lines.Add);
        LineSplitter.Flush(pending, lines.Add);

        Assert.Equal(["  10%", "  55%", "  100%", "Listo", "sin salto"], lines);
    }

    [Fact]
    public async Task Upgrade_reports_the_download_progress_that_winget_draws()
    {
        var reported = new List<double>();
        var client = new WingetClient(new StreamingRunner(""), wingetPath: @"C:\fake\winget.exe");

        var result = await client.UpgradeWithProgressAsync("GitHub.cli", new SyncProgress(reported.Add));

        Assert.True(result.Succeeded);
        Assert.Equal([25d, 100d], reported);
    }

    [Fact]
    public async Task Runners_that_do_not_stream_keep_working_unchanged()
    {
        var runner = new FakeRunnerForVm("");   // solo implementa la sobrecarga de siempre
        var client = new WingetClient(runner, wingetPath: @"C:\fake\winget.exe");

        var result = await client.UpgradeWithProgressAsync("GitHub.cli", new SyncProgress(_ => { }));

        Assert.True(result.Succeeded);
        Assert.Contains(runner.Calls, c => c.Contains("GitHub.cli"));
    }

    // ------------------------------------------------------------------ pestaña Actualizar

    [Fact]
    public async Task Proceed_shows_progress_while_running_and_clears_it_at_the_end()
    {
        var runner = new StreamingRunner(TwoPackages) { Hold = new TaskCompletionSource() };
        var vm = Create(runner);
        await vm.SearchCommand.ExecuteAsync(null);
        vm.SelectAllCommand.Execute(null);

        var proceed = vm.ProceedCommand.ExecuteAsync(null);
        // A mitad de camino: la primera ya descargó (40 de 40 MB) y está instalando, sin cifra.
        // Se espera al estado de la fila (los avisos de avance pueden llegar en diferido), no solo al runner.
        await WaitUntil(() => runner.Upgraded.Count == 1
                              && vm.Items.Any(i => i.Id == runner.Upgraded[0] && i.Progress == 100 && i.IsProgressIndeterminate));
        var first = vm.Items.Single(i => i.Id == runner.Upgraded[0]);
        Assert.True(first.ShowProgress);
        Assert.Equal(100, first.Progress);
        Assert.True(first.IsProgressIndeterminate);
        Assert.True(vm.IsInstalling);
        Assert.True(vm.IsOverallIndeterminate);
        Assert.Equal(45, vm.OverallProgress, 3);          // (0 terminadas + 90 % de la actual) de 2
        Assert.Equal("1 de 2", vm.ProgressText);         // sin cifra no se muestra porcentaje

        runner.Hold.SetResult();
        await proceed.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(vm.Items, i => Assert.False(i.ShowProgress));
        Assert.False(vm.IsOverallIndeterminate);
        Assert.All(vm.Items, i => Assert.Equal("Actualizado", i.Status));
        Assert.False(vm.IsInstalling);
        Assert.Equal(0, vm.OverallProgress);
        Assert.Equal("", vm.ProgressText);
        Assert.StartsWith("Listo: 2 instalada(s), 0 con error.", vm.Summary);
    }

    [Fact]
    public async Task Cancel_stops_the_running_update_and_skips_the_rest()
    {
        var runner = new StreamingRunner(TwoPackages) { HangOn = "GitHub.cli" };
        var vm = Create(runner);
        await vm.SearchCommand.ExecuteAsync(null);
        vm.SelectAllCommand.Execute(null);
        Assert.False(vm.CancelCommand.CanExecute(null));   // sin nada en curso no hay qué cancelar

        var proceed = vm.ProceedCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.IsInstalling && runner.Upgraded.Count == 1);
        Assert.True(vm.CancelCommand.CanExecute(null));
        vm.CancelCommand.Execute(null);
        Assert.False(vm.CancelCommand.CanExecute(null));   // un segundo clic no hace nada
        await proceed.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["GitHub.cli"], runner.Upgraded);    // Telegram ni siquiera empezó
        Assert.Equal("Detenido: vuelve a buscar para revisar su estado", vm.Items.Single(i => i.Id == "GitHub.cli").Status);
        Assert.Equal("No se instaló (cancelado)", vm.Items.Single(i => i.Id == "Telegram.TDesk").Status);
        Assert.Contains("2 cancelada(s)", vm.Summary);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsInstalling);
        Assert.True(vm.SearchCommand.CanExecute(null));    // la pestaña queda usable
    }

    [Fact]
    public async Task Selection_count_follows_single_multiple_and_all()
    {
        var vm = Create(new StreamingRunner(TwoPackages));
        Assert.Equal("", vm.SelectionText);
        await vm.SearchCommand.ExecuteAsync(null);
        Assert.Equal("0 de 2 marcadas", vm.SelectionText);

        vm.Items[0].IsSelected = true;                      // una
        Assert.Equal("1 de 2 marcadas", vm.SelectionText);
        Assert.Null(vm.AllSelected);

        vm.AllSelected = true;                              // todas desde la cabecera
        Assert.Equal("2 de 2 marcadas", vm.SelectionText);

        MultiCheck.Set(vm.Items, false);                    // varias a la vez (clic derecho)
        Assert.Equal("0 de 2 marcadas", vm.SelectionText);
        Assert.False(vm.AllSelected);
    }

    // ------------------------------------------------------------------ confirmación moderna

    [Fact]
    public void Confirmation_text_splits_into_paragraphs_and_a_list()
    {
        var message = "Se instalarán 2 actualización(es), aceptando sus términos de licencia:\n"
                      + "• GitHub CLI: 2.40.0 → 2.41.0\n• Telegram: 7.4.4 → 7.4.7\n\n"
                      + "Algunos programas pueden pedir su propio permiso.\nPuede tardar varios minutos. ¿Continuar?";

        var blocks = MessageBlocks.Split(message);

        Assert.Equal(3, blocks.Count);
        Assert.False(blocks[0].IsList);
        Assert.True(blocks[1].IsList);
        Assert.Equal(["GitHub CLI: 2.40.0 → 2.41.0", "Telegram: 7.4.4 → 7.4.7"], blocks[1].Lines);
        Assert.Equal(["Algunos programas pueden pedir su propio permiso.", "Puede tardar varios minutos. ¿Continuar?"],
            blocks[2].Lines);
    }

    // ------------------------------------------------------------------ RED: volver a por interfaz

    [Fact]
    public async Task Per_process_view_can_go_back_to_interfaces_and_be_asked_for_again()
    {
        var interfaceStarts = 0;
        var helpers = new List<FakeTrafficSource>();
        var service = new SystemMetricsService(() => false,
            () => throw new InvalidOperationException("ETW directo no debería usarse"),
            () =>
            {
                Interlocked.Increment(ref interfaceStarts);
                return new FakeTrafficSource(NetworkMonitorMode.PerInterface);
            },
            TimeSpan.FromMilliseconds(40),
            cpu: () => 10,
            memory: () => new MemoryInfo(16UL << 30, 4UL << 30, 75),
            gpu: () => new GpuStatus(null, null, null, "—"),
            perProcessFactory: () =>
            {
                var helper = new FakeTrafficSource(NetworkMonitorMode.PerProcess);
                lock (helpers) helpers.Add(helper);
                return helper;
            });
        var vm = new MetricsViewModel(service);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var run = vm.RunAsync(cts.Token);

        await WaitUntil(() => service.Latest is not null);
        Assert.False(service.RequestInterfaces());           // por interfaz no hay nada que dejar
        Assert.False(vm.ShowInterfaceButton);
        await vm.RequestPerProcessCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.IsPerProcess);
        Assert.True(vm.ShowInterfaceButton);
        Assert.False(vm.ShowPerProcessButton);

        vm.BackToInterfacesCommand.Execute(null);             // el botón nuevo
        await WaitUntil(() => !vm.IsPerProcess);
        Assert.True(helpers[0].Disposed);                      // el auxiliar elevado se cerró
        Assert.Equal(2, interfaceStarts);                      // se volvió a abrir la vista por interfaz
        Assert.StartsWith("De vuelta al tráfico por interfaz.", vm.Notice);
        Assert.True(vm.ShowPerProcessButton);
        Assert.False(vm.ShowInterfaceButton);

        await vm.RequestPerProcessCommand.ExecuteAsync(null);  // y se puede pedir otra vez
        await WaitUntil(() => vm.IsPerProcess);
        Assert.Equal(2, helpers.Count);

        cts.Cancel();
        await run;
    }

    [Fact]
    public async Task Going_back_keeps_metrics_running_when_interfaces_fail_to_open()
    {
        var interfaceStarts = 0;
        FakeTrafficSource? helper = null;
        var service = new SystemMetricsService(() => false,
            () => throw new InvalidOperationException("ETW directo no debería usarse"),
            () => Interlocked.Increment(ref interfaceStarts) == 1
                ? new FakeTrafficSource(NetworkMonitorMode.PerInterface)
                : throw new InvalidOperationException("adaptador ocupado"),
            TimeSpan.FromMilliseconds(40),
            cpu: () => 10,
            memory: () => new MemoryInfo(16UL << 30, 4UL << 30, 75),
            gpu: () => new GpuStatus(null, null, null, "—"),
            perProcessFactory: () => helper = new FakeTrafficSource(NetworkMonitorMode.PerProcess));
        var vm = new MetricsViewModel(service);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var run = vm.RunAsync(cts.Token);

        await WaitUntil(() => service.Latest is not null);
        await vm.RequestPerProcessCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.IsPerProcess);

        vm.BackToInterfacesCommand.Execute(null);
        await WaitUntil(() => vm.Notice?.StartsWith("No se pudo abrir el tráfico por interfaz") == true);
        var published = 0;
        service.SnapshotUpdated += (_, _) => Interlocked.Increment(ref published);
        await WaitUntil(() => published >= 2);              // las métricas siguen publicándose

        Assert.True(vm.IsPerProcess);                         // se quedó con el auxiliar, que sigue sano
        Assert.False(helper!.Disposed);
        Assert.True(vm.ShowInterfaceButton);                  // y se puede volver a intentar
        Assert.False(run.IsCompleted);

        cts.Cancel();
        await run;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > until) throw new TimeoutException("la condición no se cumplió a tiempo");
            await Task.Delay(10);
        }
    }

    /// <summary>IProgress que avisa en el acto (Progress&lt;T&gt; publica en diferido).</summary>
    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
