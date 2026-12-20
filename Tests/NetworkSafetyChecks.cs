using System.IO;
using System.Text.Json;
using Nexora.Core.Abstractions;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Network;

internal static class NetworkSafetyChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var logger = new Logger();
        var commands = new List<string>();
        bool fail = true;
        string Execute(string command, bool quiet) {
            commands.Add(command);
            if (command.Contains(" show ")) return "BlockInboundAlways,AllowOutbound";
            if (fail && command.Contains("firewallpolicy")) throw new IOException("Synthetic access denied");
            return "Ok";
        }
        using (var firewall = new WindowsKillSwitch(logger) { ExecuteCommand=Execute, TunnelInterfaces=()=>new[]{"Synthetic Nexora"}, ExecutePowerShell=(c,t)=> {commands.Add(c);return Task.CompletedTask;} }) {
            bool failed=false;
            try { await firewall.EngageAsync(new[] {Environment.ProcessPath!},default); } catch(IOException) {failed=true;}
            check(failed && firewall.HasOrphanedBackup,"Kill switch propagates a failed apply and retains the original policy backup");
            commands.Clear(); failed=false;
            try { await firewall.ReleaseAsync(default); } catch(IOException) {failed=true;}
            check(failed && firewall.HasOrphanedBackup,"Failed firewall restoration retains its backup for a later retry");
            fail=false;
            await firewall.ReleaseAsync(default);
            check(!firewall.HasOrphanedBackup && commands.Any(c=>c.Contains("blockinboundalways,allowoutbound")),"Firewall retry preserves the original block-all inbound policy instead of weakening it");
            commands.Clear();
            await firewall.EngageAsync(new[] {Environment.ProcessPath!},default);
            check(commands.Any(c=>c.Contains("New-NetFirewallRule") && c.Contains("-InterfaceAlias 'Synthetic Nexora'") && !c.Contains("-Program")),
                "Kill switch allows application packets only on the named VPN interface before blocking physical egress");
            await firewall.ReleaseAsync(default);
            check(commands.Any(c=>c.Contains("delete rule name=\"nexora-killswitch-interface\"")),
                "Disconnect removes the VPN-interface exception as well as core exceptions");
            check(commands.Any(c=>c.Contains("add rule name=\"nexora-killswitch-tunnel\"")) && commands.Any(c=>c.Contains("delete rule name=\"nexora-killswitch-tunnel\"")),"Every tunnel executable uses a rule name that cleanup actually removes");
            await File.WriteAllTextAsync(AppPaths.FirewallBackupFile,"not json"); commands.Clear(); failed=false;
            try { await firewall.ReleaseAsync(default); } catch(IOException) {failed=true;}
            check(failed && firewall.HasOrphanedBackup && commands.Count==0,"Corrupt firewall backups cannot silently replace the user's policy with defaults");
            File.Delete(AppPaths.FirewallBackupFile);
        }
        fail=true;commands.Clear();
        using (var dns = new WindowsDnsManager(logger) { ExecuteCommand=(c,q)=> {commands.Add(c);if(fail)throw new IOException("Synthetic DNS failure");return "Ok";}, FlushResolverCache=()=>commands.Add("DNS cache flush") }) {
            await File.WriteAllTextAsync(AppPaths.DnsBackupFile,JsonSerializer.Serialize(new[]{new DnsBackupEntry("Synthetic adapter",new[]{"9.9.9.9","1.1.1.1"})}));
            bool failed=false;try {await dns.RestoreAsync(default);}catch(IOException){failed=true;}
            check(failed && dns.HasOrphanedBackup,"Failed DNS restoration keeps the original adapter DNS backup");
            fail=false;commands.Clear();await dns.RestoreAsync(default);
            check(!dns.HasOrphanedBackup && commands.Count==3 && commands[0].Contains("9.9.9.9") && commands[1].Contains("1.1.1.1") && commands[2]=="DNS cache flush","DNS retry restores the ordered DNS list and flushes DNS instead of deleting ARP state");
            foreach(string bad in new[]{"not json","null","[{\"Name\":\"test\",\"Servers\":null}]","[{\"Name\":\"test\",\"Servers\":[\"1.1.1.1 injected\"]}]"}) {
                await File.WriteAllTextAsync(AppPaths.DnsBackupFile,bad);commands.Clear();failed=false;
                try {await dns.RestoreAsync(default);}catch(IOException){failed=true;}
                check(failed && dns.HasOrphanedBackup && commands.Count==0,"Malformed DNS backups cannot trigger automatic reconfiguration: "+bad);
                File.Delete(AppPaths.DnsBackupFile);
            }
        }
        using (var probe = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
        {
            string architecture = await WindowsNetworkCommand.RunAsync(
                "-NoProfile -NonInteractive -Command [Environment]::Is64BitProcess",
                false, probe.Token, WindowsNetworkCommand.NativePowerShell);
            check(bool.TryParse(architecture.Trim(), out var is64Bit) && is64Bit == Environment.Is64BitOperatingSystem,
                "Firewall commands use the native Windows PowerShell, including from the x86 build");
        }
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool cancelled = false;
        try { await WindowsNetworkCommand.RunAsync("-NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 30\"", false, cancellation.Token,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe")); }
        catch(OperationCanceledException) { cancelled = true; }
        check(cancelled && clock.Elapsed < TimeSpan.FromSeconds(4), "Cancel interrupts a pending network command and kills its child process promptly");

    }
    private sealed class Logger:IAppLogger {public void Log(LogLevel level,string message,Exception? exception=null){}}
}
