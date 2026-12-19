using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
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

    internal Func<string, bool, string>? ExecuteCommand { get; init; }
    internal Func<string, CancellationToken, Task>? ExecutePowerShell { get; init; }
    internal Func<IReadOnlyList<string>> TunnelInterfaces { get; init; } = () => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up &&
            (n.Name.Equals("Nexora", StringComparison.OrdinalIgnoreCase) ||
             n.Description.Contains("TAP-Windows", StringComparison.OrdinalIgnoreCase) ||
             n.Description.Contains("OpenVPN", StringComparison.OrdinalIgnoreCase)))
        .Select(n => n.Name).ToArray();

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
				var (inbound, outbound) = await ReadPolicyAsync(profile, cancellationToken).ConfigureAwait(false);
				entries.Add(new FirewallBackupEntry(profile, inbound, outbound));
			}
			await File.WriteAllTextAsync(AppPaths.FirewallBackupFile, JsonSerializer.Serialize(entries, Format), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
            // Applications must be allowed onto the VPN interface, while physical
            // interfaces remain blocked. Allowing only the core executable blocks
            // the browser and DNS client before their packets can enter the TUN.
            var aliases = TunnelInterfaces();
            if (aliases.Count == 0) throw new IOException("No active VPN interface was found for the kill switch.");
            string quotedAliases = string.Join(",", aliases.Select(a => "'" + a.Replace("'", "''") + "'"));
            await RunPowerShellAsync("New-NetFirewallRule -DisplayName 'nexora-killswitch-interface' -Direction Outbound -Action Allow -InterfaceAlias " +
                quotedAliases + " -Profile Any -ErrorAction Stop | Out-Null", cancellationToken).ConfigureAwait(false);
			foreach (string item in allowedPrograms.Where(File.Exists))
			{
				await RunNetshAsync($"advfirewall firewall add rule name=\"{"nexora-killswitch"}-tunnel\" dir=out action=allow program=\"{item}\" enable=yes profile=any", false, cancellationToken).ConfigureAwait(false);
			}
			foreach (FirewallBackupEntry item2 in entries)
			{
				await RunNetshAsync($"advfirewall set {item2.Profile} firewallpolicy {item2.Inbound},blockoutbound", false, cancellationToken).ConfigureAwait(false);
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
				await RunNetshAsync($"advfirewall set {profile} firewallpolicy {value},{value2}", false, cancellationToken).ConfigureAwait(false);
			}
			await RemoveOwnRulesAsync(cancellationToken).ConfigureAwait(false);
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

	private async Task<(string Inbound, string Outbound)> ReadPolicyAsync(string profile, CancellationToken cancellationToken)
	{
		string? obj = await RunNetshAsync("advfirewall show " + profile + " firewallpolicy", false, cancellationToken).ConfigureAwait(false) ?? string.Empty;
		if (!obj.Contains("allowoutbound", StringComparison.OrdinalIgnoreCase) && !obj.Contains("blockoutbound", StringComparison.OrdinalIgnoreCase))
            throw new IOException("The existing firewall policy could not be identified safely.");
        string item = obj.Contains("blockinboundalways", StringComparison.OrdinalIgnoreCase) ? "blockinboundalways" : (obj.Contains("allowinbound", StringComparison.OrdinalIgnoreCase) ? "allowinbound" : "blockinbound");
		string item2 = (obj.Contains("blockoutbound", StringComparison.OrdinalIgnoreCase) ? "blockoutbound" : "allowoutbound");
		return (Inbound: item, Outbound: item2);
	}

	private async Task RemoveOwnRulesAsync(CancellationToken cancellationToken)
	{
		string[] array = new string[5] { "sing-box", "xray", "nexora", "tunnel", "interface" };
		foreach (string value in array)
		{
			await RunNetshAsync($"advfirewall firewall delete rule name=\"{"nexora-killswitch"}-{value}\"", true, cancellationToken).ConfigureAwait(false);
		}
	}

    private async Task<string> RunNetshAsync(string arguments, bool quiet, CancellationToken cancellationToken)
    {
        try {
            cancellationToken.ThrowIfCancellationRequested();
            return ExecuteCommand != null ? ExecuteCommand(arguments, quiet) :
                await WindowsNetworkCommand.RunAsync(arguments, quiet, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) {
            _logger.Log(LogLevel.Warning, "A firewall command failed.", exception);
            throw;
        }
    }

    private async Task RunPowerShellAsync(string command, CancellationToken token)
    {
        if (ExecutePowerShell != null) { await ExecutePowerShell(command, token).ConfigureAwait(false); return; }
        string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + command));
        await WindowsNetworkCommand.RunAsync("-NoProfile -NonInteractive -EncodedCommand " + encoded, false, token,
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe")).ConfigureAwait(false);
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
