using System;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;

namespace Nexora.App.Services;

public sealed class SettingsCoordinator(ISettingsStore store) : IDisposable
{
	private readonly ISettingsStore _store = store;

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private AppSettings _current = AppSettings.Default;

	private bool _loaded;

	private bool _disposed;

	public AppSettings Current => _current;

	public event EventHandler<AppSettings>? Changed;

	public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_loaded)
			{
				return _current;
			}
			AppSettings appSettings = await _store.LoadAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			AppSettings appSettings2 = (_current = appSettings.Migrated().WithSampleSources(appSettings.Language, DateTimeOffset.UtcNow).WithConsolidatedManualGroups());
			_loaded = true;
			if (appSettings != appSettings2)
			{
				await _store.SaveAsync(appSettings2, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			return _current;
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task<AppSettings> UpdateAsync(Func<AppSettings, AppSettings> mutate, CancellationToken cancellationToken = default(CancellationToken))
	{
		ArgumentNullException.ThrowIfNull(mutate, "mutate");
		ObjectDisposedException.ThrowIf(_disposed, this);
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		AppSettings updated;
		try
		{
			updated = (_current = mutate(_current));
			await _store.SaveAsync(updated, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_gate.Release();
		}
		Changed?.Invoke(this, updated);
		return updated;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			_gate.Dispose();
		}
	}
}
