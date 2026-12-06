using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using YamlDotNet.RepresentationModel;

namespace Nexora.Core.Parsing;

/// <summary>Maps client schemas explicitly so TLS and transport objects survive import.</summary>
internal static class StructuredConfigReader
{
    internal static JsonDocument ReadYaml(string text)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        if (stream.Documents.Count != 1) throw new FormatException("Expected one YAML document.");
        return JsonDocument.Parse(JsonSerializer.Serialize(ConvertYaml(stream.Documents[0].RootNode, 0)));
    }

    private static object? ConvertYaml(YamlNode node, int depth)
    {
        if (depth > 32) throw new FormatException("The configuration is nested too deeply.");
        if (node is YamlScalarNode scalar) return scalar.Value;
        if (node is YamlSequenceNode sequence) return sequence.Children.Select(n => ConvertYaml(n, depth + 1)).ToArray();
        if (node is YamlMappingNode map)
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var pair in map.Children)
            {
                string key = (pair.Key as YamlScalarNode)?.Value ?? throw new FormatException("Invalid YAML key.");
                if (!result.TryAdd(key, ConvertYaml(pair.Value, depth + 1))) throw new FormatException("Duplicate YAML key.");
            }
            return result;
        }
        throw new FormatException("Unsupported YAML node.");
    }

    internal static Dictionary<string, string> Fields(JsonElement root)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in root.EnumerateObject())
        {
            string value = Text(p.Value);
            if (value.Length > 0) fields[p.Name] = value;
        }
        void Put(string key, params string[] paths)
        {
            foreach (string path in paths)
            {
                string value = Text(At(root, path));
                if (value.Length > 0) { fields[key] = value; return; }
            }
        }
        Put("type", "type", "protocol");
        Put("server", "server", "address", "add", "settings.vnext.0.address", "settings.servers.0.address");
        Put("port", "server_port", "port", "settings.vnext.0.port", "settings.servers.0.port");
        Put("uuid", "uuid", "id", "settings.vnext.0.users.0.id", "settings.servers.0.users.0.id");
        Put("password", "password", "settings.servers.0.password");
        Put("flow", "flow", "settings.vnext.0.users.0.flow");
        Put("encryption", "encryption", "settings.vnext.0.users.0.encryption");
        Put("alterId", "alterId", "alter_id", "settings.vnext.0.users.0.alterId");
        Put("network", "network", "net", "transport.type", "streamSettings.network");
        Put("sni", "sni", "servername", "server-name", "tls.server_name", "streamSettings.tlsSettings.serverName", "streamSettings.realitySettings.serverName");
        Put("fp", "client-fingerprint", "fp", "tls.utls.fingerprint", "streamSettings.tlsSettings.fingerprint", "streamSettings.realitySettings.fingerprint");
        Put("alpn", "alpn", "tls.alpn", "streamSettings.tlsSettings.alpn");
        Put("pbk", "pbk", "reality-opts.public-key", "tls.reality.public_key", "streamSettings.realitySettings.publicKey");
        Put("sid", "sid", "reality-opts.short-id", "tls.reality.short_id", "streamSettings.realitySettings.shortId");
        Put("spx", "spx", "streamSettings.realitySettings.spiderX");
        Put("path", "path", "ws-opts.path", "transport.path", "streamSettings.wsSettings.path", "streamSettings.xhttpSettings.path", "streamSettings.splithttpSettings.path");
        Put("ws-host", "ws-host", "ws-opts.headers.Host", "transport.headers.Host", "streamSettings.wsSettings.headers.Host", "streamSettings.xhttpSettings.host", "streamSettings.splithttpSettings.host");
        Put("serviceName", "serviceName", "grpc-opts.grpc-service-name", "transport.service_name", "streamSettings.grpcSettings.serviceName");
        Put("mode", "mode", "streamSettings.xhttpSettings.mode", "streamSettings.splithttpSettings.mode");
        Put("insecure", "insecure", "skip-cert-verify", "tls.insecure", "streamSettings.tlsSettings.allowInsecure");
        Put("pcs", "pcs", "pinnedPeerCertSha256", "streamSettings.tlsSettings.pinnedPeerCertSha256");
        Put("vcn", "vcn", "verifyPeerCertByName", "streamSettings.tlsSettings.verifyPeerCertByName");
        var extra = At(root, "streamSettings.xhttpSettings.extra");
        if (extra.ValueKind == JsonValueKind.Undefined) extra = At(root, "streamSettings.splithttpSettings.extra");
        if (extra.ValueKind == JsonValueKind.Object) fields["extra"] = extra.GetRawText();

        string security = Text(At(root, "streamSettings.security"));
        if (fields.ContainsKey("pbk")) security = "reality";
        else if (IsTrue(At(root, "tls.enabled")) || IsTrue(At(root, "tls"))) security = "tls";
        else if (fields.TryGetValue("tls", out string? tls) && tls is "tls" or "reality") security = tls;
        if (security.Length > 0) fields["tls"] = security;
        return fields;
    }

    private static bool IsTrue(JsonElement e) => e.ValueKind == JsonValueKind.True || Text(e).Equals("true", StringComparison.OrdinalIgnoreCase);
    private static string Text(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString() ?? "",
        JsonValueKind.Number => e.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Array => string.Join(",", e.EnumerateArray().Select(Text).Where(s => s.Length > 0)),
        _ => ""
    };
    private static JsonElement At(JsonElement e, string path)
    {
        foreach (string key in path.Split('.'))
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                var match = e.EnumerateObject().FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
                e = match.Value;
            }
            else if (e.ValueKind == JsonValueKind.Array && int.TryParse(key, out int i) && i >= 0 && i < e.GetArrayLength()) e = e[i];
            else return default;
        }
        return e;
    }
}
