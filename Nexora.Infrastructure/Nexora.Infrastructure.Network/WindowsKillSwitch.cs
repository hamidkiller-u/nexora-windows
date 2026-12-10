using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

public sealed class WindowsKillSwitch(IAppLogger logger) : IKillSwitch, IDisposable
{
	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private static readonly JsonSerializerOptions Format = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static readonly string[] Profiles = new string[3] { "domainprofile", "privateprofile", "publicprofile" };

	private const string RulePrefix = "nexora-killswitch";

    internal Func<string, bool, string> ExecuteCommand { get; init; } = WindowsNetworkCommand.Run;

	private bool _disposed;

	public bool HasOrphanedBackup => File.Exists(AppPaths.FirewallBackupFile);

	public async Task EngageAsync(IReadOnlyList<string> allowedPrograms, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(allowedPrograms, "allowedPrograms");
		ObjectDisposedException.ThrowIf(_disposed, this);
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (File.Exists(AppPaths.FirewallBackupFile))
			{
				_logger.Log(LogLevel.Debug, "The kill switch is already engaged.");
				return;
			}
			List<FirewallBackupEntry> entries = new List<FirewallBackupEntry>();
			string[] profiles = Profiles;
			foreach (string profile in profiles)
			{
				var (inbound, outbound) = ReadPolicy(profile);
				entries.Add(new FirewallBackupEntry(profile, inbound, outbound));
			}
			await File.WriteAllTextAsync(AppPaths.FirewallBackupFile, JsonSerializer.Serialize(entries, Format), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			foreach (string item in allowedPrograms.Where(File.Exists))
			{
				RunNetsh($"advfirewall firewall add rule name=\"{"nexora-killswitch"}-tunnel\" dir=out action=allow program=\"{item}\" enable=yes profile=any");
			}
			foreach (FirewallBackupEntry item2 in entries)
			{
				RunNetsh($"advfirewall set {item2.Profile} firewallpolicy {item2.Inbound},blockoutbound");
			}
			_logger.Log(LogLevel.Information, $"Kill switch engaged: outbound traffic is refused except for {allowedPrograms.Count} program(s).");
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task ReleaseAsync(CancellationToken cancellationToken)
	{
		if (_disposed)
		{
			return;
		}
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (!File.Exists(AppPaths.FirewallBackupFile))
			{
				return;
			}
			List<FirewallBackupEntry> entries = null;
			try
			{
				entries = JsonSerializer.Deserialize<List<FirewallBackupEntry>>(await File.ReadAllTextAsync(AppPaths.FirewallBackupFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (Exception exception)
			{
				throw new IOException("The saved firewall policy could not be read; its backup was retained.", exception);
			}
			if (entries == null || entries.Count != 3 || Profiles.Any(profile => entries.Count(e => e != null && e.Profile == profile &&
                (e.Inbound is "allowinbound" or "blockinbound" or "blockinboundalways") && (e.Outbound is "allowoutbound" or "blockoutbound")) != 1))
                throw new IOException("Invalid firewall backup; refusing to replace the original policy with defaults.");
            string[] profiles = Profiles;
            foreach (string profile in profiles)
            {
                FirewallBackupEntry? firewallBackupEntry = entries?.FirstOrDefault((FirewallBackupEntry e) => string.Equals(e.Profile, profile, StringComparison.OrdinalIgnoreCase));
				string value = firewallBackupEntry?.Inbound ?? "blockinbound";
				string value2 = firewallBackupEntry?.Outbound ?? "allowoutbound";
				RunNetsh($"advfirewall set {profile} firewallpolicy {value},{value2}");
			}
			RemoveOwnRules();
			try
			{
				File.Delete(AppPaths.FirewallBackupFile);
			}
			catch (IOException exception2)
			{
				_logger.Log(LogLevel.Warning, "The firewall backup could not be deleted.", exception2);
			}
			_logger.Log(LogLevel.Information, "Kill switch released; the firewall is as it was.");
		}
		finally
		{
			_gate.Release();
		}
	}

	private (string Inbound, string Outbound) ReadPolicy(string profile)
	{
		string? obj = RunNetsh("advfirewall show " + profile + " firewallpolicy") ?? string.Empty;
		if (!obj.Contains("allowoutbound", StringComparison.OrdinalIgnoreCase) && !obj.Contains("blockoutbound", StringComparison.OrdinalIgnoreCase))
            throw new IOException("The existing firewall policy could not be identified safely.");
        string item = obj.Contains("blockinboundalways", StringComparison.OrdinalIgnoreCase) ? "blockinboundalways" : (obj.Contains("allowinbound", StringComparison.OrdinalIgnoreCase) ? "allowinbound" : "blockinbound");
		string item2 = (obj.Contains("blockoutbound", StringComparison.OrdinalIgnoreCase) ? "blockoutbound" : "allowoutbound");
		return (Inbound: item, Outbound: item2);
	}

	private void RemoveOwnRules()
	{
		string[] array = new string[4] { "sing-box", "xray", "nexora", "tunnel" };
		foreach (string value in array)
		{
			RunNetsh($"advfirewall firewall delete rule name=\"{"nexora-killswitch"}-{value}\"", quiet: true);
		}
	}

    private string RunNetsh(string arguments, bool quiet = false)
    {
        try { return ExecuteCommand(arguments, quiet); }
        catch (Exception exception) {
            _logger.Log(LogLevel.Warning, "A firewall command failed.", exception);
            throw;
        }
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
