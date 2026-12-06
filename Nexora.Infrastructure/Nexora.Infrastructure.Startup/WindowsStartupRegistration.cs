using System;
using Microsoft.Win32;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Startup;

public sealed class WindowsStartupRegistration(IAppLogger logger)
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "nexora";

	private const string FormerValueName = "vpnsell2023";

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	public bool IsRegistered
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: false);
				if (registryKey?.GetValue("nexora") is string { Length: >0 })
				{
					return true;
				}
				return registryKey?.GetValue("vpnsell2023") is string text2 && text2.Length > 0;
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Debug, "Could not read the startup registration.", exception);
				return false;
			}
		}
	}

	public void RepairAfterRename()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (!(registryKey?.GetValue("vpnsell2023") is string { Length: not 0 }))
			{
				return;
			}
			registryKey.DeleteValue("vpnsell2023", throwOnMissingValue: false);
			if (registryKey.GetValue("nexora") is string { Length: >0 })
			{
				_logger.Log(LogLevel.Information, "Removed a leftover start-up registration from the former product name.");
				return;
			}
			string processPath = Environment.ProcessPath;
			if (!string.IsNullOrWhiteSpace(processPath))
			{
				registryKey.SetValue("nexora", "\"" + processPath + "\"");
				_logger.Log(LogLevel.Information, "Moved the start-up registration onto this build after the rename.");
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "Could not tidy the former startup registration.", exception);
		}
	}

	public bool Set(bool enabled)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (registryKey == null)
			{
				return IsRegistered;
			}
			registryKey.DeleteValue("vpnsell2023", throwOnMissingValue: false);
			if (!enabled)
			{
				registryKey.DeleteValue("nexora", throwOnMissingValue: false);
				_logger.Log(LogLevel.Information, "Removed the start-with-Windows registration.");
				return false;
			}
			string processPath = Environment.ProcessPath;
			if (string.IsNullOrWhiteSpace(processPath))
			{
				return false;
			}
			registryKey.SetValue("nexora", "\"" + processPath + "\"");
			_logger.Log(LogLevel.Information, "Registered to start with Windows.");
			return true;
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "Could not change the startup registration.", exception);
			return IsRegistered;
		}
	}
}
