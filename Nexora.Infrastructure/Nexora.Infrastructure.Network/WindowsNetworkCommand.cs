using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Threading;

namespace Nexora.Infrastructure.Network;

internal static class WindowsNetworkCommand
{
    // NetSecurity is available in native PowerShell, including when Nexora runs under WOW64.
    internal static string NativePowerShell => Path.Combine(
        Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative")
            : Environment.SystemDirectory,
        "WindowsPowerShell", "v1.0", "powershell.exe");

    internal static async Task<string> RunAsync(string arguments, bool allowFailure, CancellationToken token,
        string? executable = null)
    {
        executable ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "netsh.exe");
        using var process = Process.Start(new ProcessStartInfo(executable, arguments) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        }) ?? throw new IOException("The Windows network command could not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); await process.WaitForExitAsync().ConfigureAwait(false); }
            catch (InvalidOperationException) { }
            await Task.WhenAll(output,error).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            throw new IOException("The Windows network command timed out.");
        }
        await Task.WhenAll(output,error).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (process.ExitCode != 0 && !allowFailure)
            throw new IOException($"The Windows network command failed with exit code {process.ExitCode}.");
        return await output.ConfigureAwait(false);
    }

    internal static string Run(string arguments, bool allowFailure = false)
    {
        string executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "netsh.exe");
        using var process = Process.Start(new ProcessStartInfo(executable, arguments) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        }) ?? throw new IOException("The Windows network command could not start.");
        // Drain both pipes while waiting: a full stderr pipe must not deadlock shutdown.
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(10000)) {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new IOException("The Windows network command timed out.");
        }
        Task.WhenAll(output,error).GetAwaiter().GetResult();
        if (process.ExitCode != 0 && !allowFailure)
            throw new IOException($"The Windows network command failed with exit code {process.ExitCode}.");
        return output.GetAwaiter().GetResult();
    }
}
