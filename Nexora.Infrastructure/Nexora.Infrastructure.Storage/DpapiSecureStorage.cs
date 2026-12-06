using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Storage;

public sealed class DpapiSecureStorage(IAppLogger logger) : ISecureStorage, IDisposable
{
	private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("vpnsell2023.secure-store.v1");

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	public async Task SaveAsync(string key, string value, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(key, "key");
		ArgumentNullException.ThrowIfNull(value, "value");
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			Dictionary<string, string> dictionary = await ReadStoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			dictionary[key] = value;
			await WriteStoreAsync(dictionary, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task<string?> LoadAsync(string key, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(key, "key");
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			return (await ReadStoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false)).GetValueOrDefault(key);
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task DeleteAsync(string key, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(key, "key");
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			Dictionary<string, string> dictionary = await ReadStoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			if (dictionary.Remove(key))
			{
				await WriteStoreAsync(dictionary, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task<Dictionary<string, string>> ReadStoreAsync(CancellationToken cancellationToken)
	{
		if (!File.Exists(AppPaths.SecureStorageFile))
		{
			return new Dictionary<string, string>(StringComparer.Ordinal);
		}
		try
		{
			byte[] bytes = ProtectedData.Unprotect(await File.ReadAllBytesAsync(AppPaths.SecureStorageFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false), Entropy, DataProtectionScope.CurrentUser);
			return JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(bytes)) ?? new Dictionary<string, string>(StringComparer.Ordinal);
		}
		catch (CryptographicException)
		{
			_logger.Log(LogLevel.Warning, "The secure store could not be decrypted for this user and was reset.");
			return new Dictionary<string, string>(StringComparer.Ordinal);
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Error, "The secure store could not be read.", exception);
			return new Dictionary<string, string>(StringComparer.Ordinal);
		}
	}

	private static async Task WriteStoreAsync(Dictionary<string, string> store, CancellationToken cancellationToken)
	{
		string s = JsonSerializer.Serialize(store);
		byte[] bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(s), Entropy, DataProtectionScope.CurrentUser);
		await File.WriteAllBytesAsync(AppPaths.SecureStorageFile, bytes, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
	}

	public void Dispose()
	{
		_gate.Dispose();
	}
}
