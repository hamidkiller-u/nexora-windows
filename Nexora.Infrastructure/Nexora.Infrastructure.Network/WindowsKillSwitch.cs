using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Network;

public sealed class WindowsKillSwitch(IAppLogger logger, Func<string?>? activeTunnelAdapter = null) : IKillSwitch, IDisposable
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
    private WindowsTrafficGuard? _guard;

	private bool _disposed;

	public bool HasOrphanedBackup => File.Exists(AppPaths.FirewallBackupFile);

    public async Task EngageAsync(IReadOnlyList<string> allowedPrograms, TunnelMode mode, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(allowedPrograms);
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (HasOrphanedBackup) throw new IOException("Windows firewall settings from a previous session must be restored first.");
            Guid? adapterId = null;
            if (mode == TunnelMode.Tun)
            {
                if (!Guid.TryParse(activeTunnelAdapter?.Invoke(), out var id))
                    throw new IOException("The active Nexora tunnel interface could not be identified.");
                adapterId = id;
            }

            var guard = _guard;
            try
            {
                guard ??= new WindowsTrafficGuard(allowedPrograms);
                guard.AllowInterface(adapterId);
                _guard = guard;
            }
            catch
            {
                if (_guard == null) guard?.Dispose();
                throw;
            }
            _logger.Log(LogLevel.Information, $"Kill switch enabled for {mode}.");
        }
        finally { _gate.Release(); }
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
            _guard?.Dispose();
            _guard = null;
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

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
            _guard?.Dispose();
			_gate.Dispose();
		}
	}
}
