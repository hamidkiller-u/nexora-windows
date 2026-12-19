using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Update;

public enum UpdateDownloadStatus { Downloading, Retrying, Verifying }

public sealed class UpdateService(HttpClient client, IAppLogger logger)
{
	private readonly HttpClient _client = client ?? throw new ArgumentNullException("client");

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private const long LargestAcceptable = 262144000L;

    internal TimeSpan DownloadIdleTimeout { get; init; } = TimeSpan.FromSeconds(15);
    internal TimeSpan CheckTimeout { get; init; } = TimeSpan.FromSeconds(20);
    internal TimeSpan DownloadHeaderTimeout { get; init; } = TimeSpan.FromSeconds(30);
    internal TimeSpan DownloadTotalTimeout { get; init; } = TimeSpan.FromMinutes(15);
    internal TimeSpan DownloadSlowWindow { get; init; } = TimeSpan.FromSeconds(10);
    internal Func<HttpClient>? DirectClientFactory { get; init; }

	internal const string SetupSwitches = "/silent /nolaunch";

    public static Version RunningVersion => typeof(UpdateService).Assembly.GetName().Version!;

    public static long DownloadSize(UpdateManifest manifest)
    {
        manifest = manifest.ForArchitecture(Environment.Is64BitProcess);
        var delta = manifest.SelectDelta(RunningVersion, Environment.Is64BitProcess);
        if (delta != null) return delta.Size;
        if (manifest.DeltaOnly) return 0;
        return UseLegacyLightPackage(manifest) ? manifest.AppSize : manifest.Size;
    }

    // 0.9.3 already understands this architecture-neutral, managed-files-only package.
    // Later clients require an explicit, base-version-matched delta instead.
    private static bool UseLegacyLightPackage(UpdateManifest manifest) =>
        UpdatePatch.SameVersion(RunningVersion, new Version(0, 9, 3)) && manifest.HasLightPackage && CoresArePresent();

	public async Task<UpdateManifest?> CheckAsync(string manifestUrl, CancellationToken cancellationToken)
	{
		if (!IsSafeUrl(manifestUrl))
		{
			return null;
		}
		try
		{
            using var check = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            check.CancelAfter(CheckTimeout);
			UpdateManifest updateManifest = (await _client.GetFromJsonAsync<UpdateManifest>(manifestUrl, check.Token).ConfigureAwait(continueOnCapturedContext: false))?.ForArchitecture(Environment.Is64BitProcess);
			if ((object)updateManifest == null || !updateManifest.IsUsable())
			{
				_logger.Log(LogLevel.Debug, "The update manifest was missing or not usable.");
				return null;
			}
            if (updateManifest.DeltaOnly && updateManifest.SelectDelta(RunningVersion, Environment.Is64BitProcess) == null)
                return null;
			return updateManifest.ForRunningVersion(RunningVersion);
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is UriFormatException) ? true : false)
		{
			_logger.Log(LogLevel.Debug, "The update check did not complete.", ex);
			return null;
		}
	}

    public async Task<string?> DownloadAsync(UpdateManifest manifest, IProgress<double>? progress,
        CancellationToken cancellationToken, IProgress<long>? packageSize = null, IProgress<UpdateDownloadStatus>? status = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        manifest = manifest.ForArchitecture(Environment.Is64BitProcess);
        if (!manifest.IsUsable()) return null;
        var delta = manifest.SelectDelta(RunningVersion, Environment.Is64BitProcess);
        if (manifest.DeltaOnly && delta == null) return null;
        string directory = Path.Combine(AppPaths.DataDirectory, "update");
        string? path = null;
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            Directory.CreateDirectory(directory);
            bool light = delta != null || UseLegacyLightPackage(manifest);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string url = light ? delta?.Url ?? manifest.AppUrl : manifest.Url;
                string expectedHash = light ? delta?.Sha256 ?? manifest.AppSha256 : manifest.Sha256;
                long expectedSize = light ? delta?.Size ?? manifest.AppSize : manifest.Size;
                path = Path.Combine(directory, "nexora-" + manifest.Version + (light ? "-app.zip" : "-setup.exe"));
                packageSize?.Report(expectedSize);
                progress?.Report(0);
                if (!await DownloadVerifiedFileAsync(url, path, expectedHash, expectedSize, progress, status, cancellationToken).ConfigureAwait(false))
                    return null;
                if (light)
                {
                    try { UpdatePatch.Validate(path, AppContext.BaseDirectory, RunningVersion, manifest.Version); }
                    catch (InvalidDataException exception)
                    {
                        if (manifest.DeltaOnly)
                        {
                            _logger.Log(LogLevel.Warning, "The changed-file update does not match the installed base.", exception);
                            TryDelete(path);
                            return null;
                        }

                        // Never relax the installed-base or archive validation. A full
                        // setup has an independent published digest and repairs older builds.
                        _logger.Log(LogLevel.Information, "The small update is not applicable; downloading the full verified setup.", exception);
                        TryDelete(path);
                        light = false;
                        continue;
                    }
                }
                _logger.Log(LogLevel.Information, "Update " + manifest.Version + " downloaded and verified.");
                return path;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException
            or UnauthorizedAccessException or OperationCanceledException or JsonException or FormatException)
        {
            if (path != null) TryDelete(path);
            _logger.Log(LogLevel.Warning, "The update could not be downloaded.", exception);
            return null;
        }
    }

    private async Task<bool> DownloadVerifiedFileAsync(string url, string path, string expectedHash, long expectedSize,
        IProgress<double>? progress, IProgress<UpdateDownloadStatus>? status, CancellationToken token)
    {
        if (!IsSafeUrl(url) || expectedSize > LargestAcceptable) throw new IOException("Invalid update download.");
        try
        {
            await UpdateTransfer.DownloadAsync(_client, url, path, expectedSize, progress, status,
                DownloadIdleTimeout, DownloadHeaderTimeout, DownloadTotalTimeout, token, DownloadSlowWindow,
                failFastRoute: DirectClientFactory != null || new Uri(url).Host.Equals("hamidgogoli.ir", StringComparison.OrdinalIgnoreCase)).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException &&
            e is not InvalidDataException && !token.IsCancellationRequested &&
            (DirectClientFactory != null || new Uri(url).Host.Equals("hamidgogoli.ir", StringComparison.OrdinalIgnoreCase)))
        {
            _logger.Log(LogLevel.Information, "Retrying the update using a direct connection after the current route stalled.");
            status?.Report(UpdateDownloadStatus.Retrying);
            progress?.Report(0);
            using var direct = DirectClientFactory?.Invoke() ?? new HttpClient(new SocketsHttpHandler { UseProxy = false });
            await UpdateTransfer.DownloadAsync(direct, url, path, expectedSize, progress, status,
                DownloadIdleTimeout, DownloadHeaderTimeout, DownloadTotalTimeout, token, DownloadSlowWindow).ConfigureAwait(false);
        }
        status?.Report(UpdateDownloadStatus.Verifying);
        if (await MatchesAsync(path, expectedHash, token).ConfigureAwait(false)) return true;
        TryDelete(path);
        _logger.Log(LogLevel.Warning, "The downloaded update checksum did not match its published digest.");
        return false;
    }

	private static bool CoresArePresent()
	{
		try
		{
			string baseDirectory = AppContext.BaseDirectory;
			return File.Exists(Path.Combine(baseDirectory, "singbox", "sing-box.exe")) && File.Exists(Path.Combine(baseDirectory, "xray", "xray.exe"));
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static string ReplaceFilesAfterExitCommand(string archive, string installedFolder, string log, int processId, string relaunch)
	{
        return UpdatePatch.PrepareInstall(archive, installedFolder, log, processId, relaunch);
	}

	public static string InstallAfterExitCommand(string installer, string log, int processId, string relaunch)
	{
        string appDirectory = Path.GetDirectoryName(Path.GetFullPath(relaunch))!;
        string installDirectory = Path.GetDirectoryName(appDirectory)!;
        string arguments = SetupSwitches + " /dir:\"" + installDirectory + "\"";
        string wait = processId > 0 ? $"Wait-Process -Id {processId} -Timeout 120 -ErrorAction SilentlyContinue; " : "";
        return "$ErrorActionPreference = 'Stop'; Set-Location -LiteralPath " + Quote(installDirectory) + "; " + wait +
            "$setup = Start-Process -FilePath " + Quote(installer) + " -ArgumentList " + Quote(arguments) + " -WorkingDirectory " + Quote(installDirectory) + " -Wait -PassThru; " +
            "if ($setup.ExitCode -ne 0) { throw ('Setup failed with exit code ' + $setup.ExitCode) }; " +
            "Start-Process -FilePath " + Quote(relaunch) + " -WorkingDirectory " + Quote(appDirectory) + " -WindowStyle Normal";
		static string Quote(string value)
		{
			return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
		}
	}

	private static async Task<bool> MatchesAsync(string path, string expected, CancellationToken cancellationToken)
	{
		bool result;
		await using (FileStream stream = File.OpenRead(path))
		{
			string a = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(continueOnCapturedContext: false));
			result = string.Equals(a, expected, StringComparison.OrdinalIgnoreCase);
		}
		return result;
	}

	private static bool IsSafeUrl(string? url)
	{
		if (Uri.TryCreate(url, UriKind.Absolute, out Uri result))
		{
			return result.Scheme == Uri.UriSchemeHttps;
		}
		return false;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
