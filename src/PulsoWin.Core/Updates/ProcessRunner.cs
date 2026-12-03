// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using System.Diagnostics;
using System.Text;

namespace PulsoWin.Core.Updates;

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut = false);

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Igual que la otra sobrecarga, pero entrega cada línea de la salida estándar apenas llega (también los trozos
    /// que se redibujan con un retorno de carro, como las barras de progreso de consola).
    /// Por defecto no transmite nada en vivo: una implementación que no lo necesita no tiene que hacer nada.
    /// Tiene otro nombre para que <c>RunAsync(archivo, argumentos, plazo, default)</c> siga sin ambigüedad.
    /// </summary>
    Task<ProcessResult> RunStreamingAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        Action<string>? onOutput,
        CancellationToken cancellationToken = default) =>
        RunAsync(fileName, arguments, timeout, cancellationToken);
}

/// <summary>Ejecuta procesos externos sin shell ni concatenación de argumentos.</summary>
public sealed class ProcessRunner : IProcessRunner
{
    public Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken = default) =>
        RunStreamingAsync(fileName, arguments, timeout, null, cancellationToken);

    public async Task<ProcessResult> RunStreamingAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        Action<string>? onOutput,
        CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in arguments) psi.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = psi };
        process.Start();

        var stdoutTask = ReadAllAsync(process.StandardOutput, onOutput, cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            return new ProcessResult(-1, await SafeRead(stdoutTask).ConfigureAwait(false),
                Localization.L.T("Common_Timeout"), TimedOut: true);
        }
        catch (OperationCanceledException)
        {
            // Cancelado por la persona: se corta el proceso (y sus hijos) y se avisa hacia arriba.
            TryKill(process);
            _ = SafeRead(stdoutTask);
            _ = SafeRead(stderrTask);
            throw;
        }

        return new ProcessResult(
            process.ExitCode,
            await stdoutTask.ConfigureAwait(false),
            await stderrTask.ConfigureAwait(false));
    }

    /// <summary>Lee toda la salida; si hay <paramref name="onOutput"/>, la entrega también línea a línea.</summary>
    private static async Task<string> ReadAllAsync(StreamReader reader, Action<string>? onOutput, CancellationToken cancellationToken)
    {
        if (onOutput is null) return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        var all = new StringBuilder();
        var line = new StringBuilder();
        var buffer = new char[1024];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
        {
            all.Append(buffer, 0, read);
            LineSplitter.Feed(buffer.AsSpan(0, read), line, onOutput);
        }
        LineSplitter.Flush(line, onOutput);
        return all.ToString();
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch
        {
            // El proceso pudo haber terminado justo antes de Kill.
        }
    }

    private static async Task<string> SafeRead(Task<string> task)
    {
        try { return await task.ConfigureAwait(false); }
        catch { return ""; }
    }
}

/// <summary>
/// Corta texto en líneas. Separa tanto con salto de línea como con retorno de carro solo, porque las barras de
/// progreso de consola se redibujan en la misma línea con un retorno de carro.
/// </summary>
public static class LineSplitter
{
    public static void Feed(ReadOnlySpan<char> chunk, StringBuilder pending, Action<string> onLine)
    {
        foreach (var c in chunk)
        {
            if (c is '\r' or '\n') Flush(pending, onLine);
            else pending.Append(c);
        }
    }

    public static void Flush(StringBuilder pending, Action<string> onLine)
    {
        if (pending.Length == 0) return;
        var text = pending.ToString();
        pending.Clear();
        onLine(text);
    }
}
