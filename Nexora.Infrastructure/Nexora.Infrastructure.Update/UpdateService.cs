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

public sealed class UpdateService(HttpClient client, IAppLogger logger)
{
	private readonly HttpClient _client = client ?? throw new ArgumentNullException("client");

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private const long LargestAcceptable = 262144000L;

	internal const string SetupSwitches = "/VERYSILENT /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /NORESTART";

    public static Version RunningVersion => typeof(UpdateService).Assembly.GetName().Version!;

    public static long DownloadSize(UpdateManifest manifest)
    {
        var delta = manifest.SelectDelta(RunningVersion, Environment.Is64BitProcess);
        if (delta != null) return delta.Size;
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
			UpdateManifest updateManifest = (await _client.GetFromJsonAsync<UpdateManifest>(manifestUrl, cancellationToken).ConfigureAwait(continueOnCapturedContext: false))?.ForArchitecture(Environment.Is64BitProcess);
			if ((object)updateManifest == null || !updateManifest.IsUsable())
			{
				_logger.Log(LogLevel.Debug, "The update manifest was missing or not usable.");
				return null;
			}
			return updateManifest;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is UriFormatException) ? true : false)
		{
			_logger.Log(LogLevel.Debug, "The update check did not complete.", ex);
			return null;
		}
	}

	public async Task<string?> DownloadAsync(UpdateManifest manifest, IProgress<double>? progress, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(manifest, "manifest");
		if (!manifest.IsUsable())
		{
			return null;
		}
		string text = Path.Combine(AppPaths.DataDirectory, "update");
		try
		{
			if (Directory.Exists(text))
			{
				Directory.Delete(text, recursive: true);
			}
			Directory.CreateDirectory(text);
			var delta = manifest.SelectDelta(RunningVersion, Environment.Is64BitProcess);
			bool light = delta != null || UseLegacyLightPackage(manifest);
			string requestUri = delta?.Url ?? (light ? manifest.AppUrl : manifest.Url);
			string expected = delta?.Sha256 ?? (light ? manifest.AppSha256 : manifest.Sha256);
            long expectedSize = delta?.Size ?? (light ? manifest.AppSize : manifest.Size);
			string path = Path.Combine(text, light ? ("nexora-" + manifest.Version + "-app.zip") : ("nexora-" + manifest.Version + "-setup.exe"));
			using (HttpResponseMessage response = await _client.GetAsync(requestUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(continueOnCapturedContext: false))
			{
				response.EnsureSuccessStatusCode();
                if (!IsSafeUrl(response.RequestMessage?.RequestUri?.ToString() ?? requestUri)) throw new IOException("Insecure update redirect.");
				long declared = response.Content.Headers.ContentLength ?? expectedSize;
				if (declared > 262144000)
				{
					_logger.Log(LogLevel.Warning, "The offered update is implausibly large; refused.");
					return null;
				}
				await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				await using FileStream destination = File.Create(path);
				await CopyWithProgressAsync(source, destination, declared, progress, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
            if (expectedSize > 0 && new FileInfo(path).Length != expectedSize)
                throw new IOException("The update length does not match the published package.");
			if (!(await MatchesAsync(path, expected, cancellationToken).ConfigureAwait(continueOnCapturedContext: false)))
			{
				_logger.Log(LogLevel.Error, "The downloaded update did not match the hash it was published with, so it has been discarded. Either the download was corrupted or the file is not the one that was offered.");
				TryDelete(path);
				return null;
			}
            if (light) UpdatePatch.Validate(path, AppContext.BaseDirectory, RunningVersion, manifest.Version);
			_logger.Log(LogLevel.Information, "Update " + manifest.Version + " downloaded and verified.");
			return path;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is IOException || ex is UnauthorizedAccessException || ex is TaskCanceledException || ex is JsonException || ex is FormatException) ? true : false)
		{
			_logger.Log(LogLevel.Warning, "The update could not be downloaded.", ex);
			return null;
		}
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
		InlineArray3<string> buffer = default;
		buffer[0] = $"Wait-Process -Id {processId} -Timeout 120 -ErrorAction SilentlyContinue";
		buffer[1] = $"Start-Process -FilePath {Quote(installer)} -ArgumentList '{"/VERYSILENT /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /NORESTART"}',{Quote("/LOG=" + log)} -Wait";
		buffer[2] = "Start-Process -FilePath " + Quote(relaunch);
		return string.Join("; ", (ReadOnlySpan<string?>)buffer);
		static string Quote(string value)
		{
			return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
		}
	}

	private static async Task CopyWithProgressAsync(Stream source, Stream destination, long declared, IProgress<double>? progress, CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[81920];
		long written = 0L;
		int num;
		while ((num = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(continueOnCapturedContext: false)) > 0)
		{
			written += num;
			if (written > 262144000)
			{
				throw new IOException("The update stream exceeded the largest acceptable size.");
			}
			await destination.WriteAsync(buffer.AsMemory(0, num), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			if (declared > 0)
			{
				progress?.Report(Math.Min(1.0, (double)written / (double)declared));
			}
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
