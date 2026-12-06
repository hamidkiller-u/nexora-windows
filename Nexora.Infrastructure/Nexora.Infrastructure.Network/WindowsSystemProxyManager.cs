using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Nexora.Core.Abstractions;
using Nexora.Core.Errors;

namespace Nexora.Infrastructure.Network;

public sealed class WindowsSystemProxyManager(IAppLogger logger) : ISystemProxyManager, IDisposable
{
	private sealed record ProxyState
	{
		public int ProxyEnable { get; init; }

		public string? ProxyServer { get; init; }

		public string? ProxyOverride { get; init; }

		public DateTimeOffset CapturedAtUtc { get; init; }

        public string? OwnedProxy { get; init; }
	}

	private const string InternetSettingsKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings";

	private const int InternetOptionSettingsChanged = 39;

	private const int InternetOptionRefresh = 37;

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	public bool HasOrphanedBackup => File.Exists(AppPaths.ProxyBackupFile);

	public async Task ApplyAsync(int httpPort, IReadOnlyList<string> bypass, CancellationToken cancellationToken)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(httpPort, 1, "httpPort");
		ArgumentNullException.ThrowIfNull(bypass, "bypass");
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (!File.Exists(AppPaths.ProxyBackupFile))
			{
				string contents = JsonSerializer.Serialize(CaptureCurrentState() with { OwnedProxy = $"127.0.0.1:{httpPort}" });
				await File.WriteAllTextAsync(AppPaths.ProxyBackupFile, contents, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				_logger.Log(LogLevel.Debug, "Captured the previous system proxy settings.");
			}
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings", writable: true) ?? throw new VpnException(VpnErrorCode.ProxyApplyFailed, "The Internet Settings registry key could not be opened for writing.");
			registryKey.SetValue("ProxyServer", $"127.0.0.1:{httpPort}", RegistryValueKind.String);
			registryKey.SetValue("ProxyOverride", string.Join(';', bypass), RegistryValueKind.String);
			registryKey.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
			NotifyWinInet();
			_logger.Log(LogLevel.Information, $"System proxy pointed at 127.0.0.1:{httpPort} with {bypass.Count} bypass entries.");
		}
		catch (VpnException)
		{
			throw;
		}
		catch (Exception ex2)
		{
			throw new VpnException(VpnErrorCode.ProxyApplyFailed, ex2.Message, ex2);
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task RestoreAsync(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (!File.Exists(AppPaths.ProxyBackupFile))
			{
				return;
			}
			ProxyState state = null;
			try
			{
				state = JsonSerializer.Deserialize<ProxyState>(await File.ReadAllTextAsync(AppPaths.ProxyBackupFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Error, "The proxy backup file could not be read; falling back to disabling the proxy.", exception);
			}
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings", writable: true);
			if (registryKey == null)
			{
				_logger.Log(LogLevel.Critical, "The Internet Settings key could not be opened, so the proxy could not be restored.");
				return;
			}
            if (state != null)
            {
                string? currentProxy = registryKey.GetValue("ProxyServer") as string;
                bool enabled = (registryKey.GetValue("ProxyEnable") as int?).GetValueOrDefault() != 0;
                int legacyPort = 10809;
                if (state.OwnedProxy == null && File.Exists(AppPaths.SettingsFile))
                {
                    try { using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(AppPaths.SettingsFile, cancellationToken).ConfigureAwait(false));
                        if (settings.RootElement.TryGetProperty("HttpPort", out var port) && port.TryGetInt32(out int value) && value is > 0 and <= 65535) legacyPort = value;
                    } catch (JsonException) { }
                }
                bool stillOwned = enabled && (state.OwnedProxy != null
                    ? string.Equals(currentProxy, state.OwnedProxy, StringComparison.OrdinalIgnoreCase)
                    : ProxyOwnership.IsOurs(currentProxy, legacyPort));
                if (!stillOwned)
                {
                    File.Delete(AppPaths.ProxyBackupFile);
                    _logger.Log(LogLevel.Information, "System proxy was changed by another application or the user; preserving that newer setting.");
                    return;
                }
            }
			if ((object)state == null)
			{
				registryKey.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
			}
			else
			{
				RestoreValue(registryKey, "ProxyServer", state.ProxyServer);
				RestoreValue(registryKey, "ProxyOverride", state.ProxyOverride);
				registryKey.SetValue("ProxyEnable", state.ProxyEnable, RegistryValueKind.DWord);
			}
			NotifyWinInet();
			File.Delete(AppPaths.ProxyBackupFile);
			_logger.Log(LogLevel.Information, "System proxy settings restored.");
		}
		catch (Exception exception2)
		{
			_logger.Log(LogLevel.Critical, "Restoring the system proxy failed.", exception2);
		}
		finally
		{
			_gate.Release();
		}
	}

	private static void RestoreValue(RegistryKey key, string name, string? value)
	{
		if (string.IsNullOrEmpty(value))
		{
			key.DeleteValue(name, throwOnMissingValue: false);
		}
		else
		{
			key.SetValue(name, value, RegistryValueKind.String);
		}
	}

	private static ProxyState CaptureCurrentState()
	{
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings", writable: false);
		return new ProxyState
		{
			ProxyEnable = ((registryKey?.GetValue("ProxyEnable") is int num) ? num : 0),
			ProxyServer = (registryKey?.GetValue("ProxyServer") as string),
			ProxyOverride = (registryKey?.GetValue("ProxyOverride") as string),
			CapturedAtUtc = DateTimeOffset.UtcNow
		};
	}

	private void NotifyWinInet()
	{
		try
		{
			if (!InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0) || !InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0))
			{
				_logger.Log(LogLevel.Warning, $"WinINET refused the settings-changed notification (error {Marshal.GetLastWin32Error()}).");
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "WinINET could not be notified, so the new proxy settings may take effect only after applications restart.", exception);
		}
	}

	[GeneratedCode("Microsoft.Interop.LibraryImportGenerator", "10.0.14.37416")]
	[SkipLocalsInit]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static bool InternetSetOption(nint hInternet, int dwOption, nint lpBuffer, int dwBufferLength)
	{
		Marshal.SetLastSystemError(0);
		int num = __PInvoke(hInternet, dwOption, lpBuffer, dwBufferLength);
		int lastSystemError = Marshal.GetLastSystemError();
		bool result = num != 0;
		Marshal.SetLastPInvokeError(lastSystemError);
		return result;
		[DllImport("wininet.dll", EntryPoint = "InternetSetOptionW", ExactSpelling = true)]
		static extern int __PInvoke(nint __hInternet_native, int __dwOption_native, nint __lpBuffer_native, int __dwBufferLength_native);
	}

	public void Dispose()
	{
		_gate.Dispose();
	}
}
