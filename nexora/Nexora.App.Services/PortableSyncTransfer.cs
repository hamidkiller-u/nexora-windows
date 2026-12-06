using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Nexora.Core.Parsing;

namespace Nexora.App.Services;

/// <summary>Self-contained transfers: never opens a listener, downloads a URL or connects a VPN.</summary>
public static class PortableSyncTransfer
{
    public const int MaxBodyBytes = 16 * 1024 * 1024;
    public const int MaxLinkChars = 256 * 1024;
    public const int MaxQrBytes = 1800;
    private const string Prefix = "nexora://import?v=1&data=";
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static bool IsTransfer(string? text)
    {
        string value = (text ?? "").TrimStart();
        if (value.StartsWith("nexora://", StringComparison.OrdinalIgnoreCase)) return true;
        if (!value.StartsWith('{')) return false;
        // Even an incomplete Nexora envelope must not fall through to a generic config extractor.
        return value.Contains("\"nexora-sync\"", StringComparison.Ordinal);
    }

    public static string Serialize(MobileSyncImport bundle)
    {
        if (bundle.EntryCount == 0) throw new FormatException("No sources selected.");
        string json = JsonSerializer.Serialize(new {
            kind = "nexora-sync", version = 1,
            sources = bundle.Entries.Select(e => new { kind = e.IsSubscription ? "subscription" : "configs", name = e.Name, value = e.Value }),
            features = bundle.Features
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        CheckSize(json);
        return json;
    }

    public static string BuildShareText(MobileSyncImport bundle)
    {
        string json = Serialize(bundle);
        if (bundle.Features == null && bundle.EntryCount == 1)
        {
            var entry = bundle.Entries[0];
            string raw = entry.Value.Trim();
            if ((entry.IsSubscription && QrImportService.IsSubscriptionUrl(raw)) ||
                (!entry.IsSubscription && ShareLinkParser.TryParse(raw, out _, out _) && !raw.Contains('\n') && !raw.Contains('\r')))
                return raw;
        }
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(Utf8.GetBytes(json));
        string data = Convert.ToBase64String(output.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        string link = Prefix + data;
        if (link.Length > MaxLinkChars) throw new FormatException("Transfer requires a file.");
        return link;
    }

    public static bool FitsQr(string text) => Utf8.GetByteCount(text) <= MaxQrBytes;

    public static MobileSyncImport Parse(string text)
    {
        string value = text.Trim();
        CheckSize(value);
        if (value.StartsWith("nexora://", StringComparison.OrdinalIgnoreCase))
            value = DecodeLink(value);
        try
        {
            using var doc = JsonDocument.Parse(value);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String || kind.GetString() != "nexora-sync" ||
                !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number) || number != 1 ||
                !root.TryGetProperty("sources", out var sources) || sources.ValueKind != JsonValueKind.Array)
                throw new FormatException("Invalid or unsupported Nexora transfer.");
            var entries = new List<MobileSyncEntry>();
            var seen = new HashSet<(bool, string?, string)>();
            foreach (var source in sources.EnumerateArray())
            {
                if (source.ValueKind != JsonValueKind.Object ||
                    !source.TryGetProperty("kind", out var sourceKind) || sourceKind.ValueKind != JsonValueKind.String ||
                    !source.TryGetProperty("value", out var sourceValue) || sourceValue.ValueKind != JsonValueKind.String)
                    throw new FormatException("Invalid source.");
                string raw = sourceValue.GetString()!.Trim();
                string? name = null;
                if (source.TryGetProperty("name", out var sourceName) && sourceName.ValueKind != JsonValueKind.Null)
                {
                    if (sourceName.ValueKind != JsonValueKind.String) throw new FormatException("Invalid group name.");
                    name = sourceName.GetString();
                }
                bool subscription = sourceKind.GetString() == "subscription";
                if (subscription)
                {
                    if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
                        (uri.Scheme != "https" && uri.Scheme != "http") || string.IsNullOrEmpty(uri.Host) || raw.Contains('\n') || raw.Contains('\r'))
                        throw new FormatException("Invalid subscription URL.");
                }
                else
                {
                    if (sourceKind.GetString() != "configs") throw new FormatException("Unsupported source kind.");
                    var configs = ConfigTextExtractor.Extract(raw);
                    if (configs.Links.Count == 0 || configs.Rejected.Count > 0) throw new FormatException("Invalid configuration group.");
                    raw = string.Join("\n", configs.Links);
                }
                if (seen.Add((subscription, name, raw))) entries.Add(new MobileSyncEntry(raw, name, subscription));
            }
            if (entries.Count == 0) throw new FormatException("The transfer is empty.");
            MobileSyncFeatures? features = null;
            if (root.TryGetProperty("features", out var prefs) && prefs.ValueKind != JsonValueKind.Null)
            {
                if (prefs.ValueKind != JsonValueKind.Object) throw new FormatException("Invalid features.");
                bool? Flag(string key)
                {
                    if (!prefs.TryGetProperty(key, out var flag) || flag.ValueKind == JsonValueKind.Null) return null;
                    if (flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new FormatException("Invalid feature value.");
                    return flag.GetBoolean();
                }
                features = new MobileSyncFeatures(Flag("blockAds"), Flag("blockMalware"), Flag("blockAdultContent"), Flag("fragmentTls"), Flag("routeIranDirect"));
            }
            return new MobileSyncImport(entries, features);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new FormatException("Invalid Nexora transfer.", ex);
        }
    }

    private static string DecodeLink(string link)
    {
        if (link.Length > MaxLinkChars || !link.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            throw new FormatException("Invalid or unsupported Nexora link.");
        string data = link.Substring(Prefix.Length);
        if (data.Length == 0 || data.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw new FormatException("Invalid Nexora payload.");
        try
        {
            string base64 = data.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight((base64.Length + 3) / 4 * 4, '=');
            using var input = new MemoryStream(Convert.FromBase64String(base64));
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            byte[] buffer = new byte[8192];
            int read;
            while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > MaxBodyBytes) throw new FormatException("Transfer is too large.");
                output.Write(buffer, 0, read);
            }
            return Utf8.GetString(output.ToArray());
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            throw new FormatException("Invalid compressed Nexora payload.", ex);
        }
    }

    private static void CheckSize(string value)
    {
        if (Utf8.GetByteCount(value) > MaxBodyBytes) throw new FormatException("Transfer is too large.");
    }
}
