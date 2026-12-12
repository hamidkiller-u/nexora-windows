using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Storage;

public static class PingCache
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string FilePath => Path.Combine(AppPaths.DataDirectory, "ping.cache.json");
    public static string ConfigurationHash(VpnServer server) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(new { server.Protocol, server.Host, server.Port, server.Credential,
            Transport = server.Transport.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray() }))));
    public static bool Matches(ServerHealth health, VpnServer server) => health.ConfigurationHash == ConfigurationHash(server);
    public static async Task<IReadOnlyList<ServerHealth>> LoadAsync(IAppLogger logger)
    {
        try
        {
            if (!File.Exists(FilePath)) return Array.Empty<ServerHealth>();
            return JsonSerializer.Deserialize<ServerHealth[]>(await File.ReadAllTextAsync(FilePath).ConfigureAwait(false)) ?? Array.Empty<ServerHealth>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { logger.Log(LogLevel.Debug, "The saved ping results could not be read.", ex); return Array.Empty<ServerHealth>(); }
    }
    public static async Task SaveAsync(IEnumerable<ServerHealth> health, IAppLogger logger)
    {
        var snapshot = health.Where(h => h.LastCheckedUtc.HasValue && h.ConfigurationHash != null)
            .OrderByDescending(h => h.LastCheckedUtc).Take(10000).ToArray();
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            string temporary = FilePath + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(snapshot)).ConfigureAwait(false);
            File.Move(temporary, FilePath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { logger.Log(LogLevel.Warning, "Ping results could not be saved.", ex); }
        finally { Gate.Release(); }
    }
}
