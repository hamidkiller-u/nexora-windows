using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;

namespace Nexora.Infrastructure.Storage;

public sealed class JsonSettingsStore(IAppLogger logger) : ISettingsStore, IDisposable
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (!File.Exists(AppPaths.SettingsFile))
			{
				return AppSettings.Default;
			}
			return JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(AppPaths.SettingsFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false)) ?? AppSettings.Default;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "Settings could not be read; defaults will be used.", exception);
			return AppSettings.Default;
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings, "settings");
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			string contents = JsonSerializer.Serialize(settings, Options);
			string temporary = AppPaths.SettingsFile + ".tmp";
			await File.WriteAllTextAsync(temporary, contents, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			File.Move(temporary, AppPaths.SettingsFile, overwrite: true);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Error, "Settings could not be saved.", exception);
			throw new SettingsPersistenceException("Settings could not be saved.", exception);
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_gate.Dispose();
	}
}
