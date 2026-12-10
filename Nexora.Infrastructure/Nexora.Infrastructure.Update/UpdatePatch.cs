using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Nexora.Infrastructure.Update;

public sealed record PatchFile
{
    public string Path { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public long Size { get; init; }
    public string[] PreviousHashes { get; init; } = Array.Empty<string>();
    public bool Delete { get; init; }
}

public sealed record PatchMetadata
{
    public int Format { get; init; } = 1;
    public string FromVersion { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Architecture { get; init; } = string.Empty;
    public PatchFile[] Files { get; init; } = Array.Empty<PatchFile>();
}

public static class UpdatePatch
{
    public const string MetadataName = "_nexora-patch.json";
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public static string SafePath(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative)) throw new InvalidDataException("Missing update path.");
        var parts = relative.Replace('\\', '/').Split('/');
        if (parts.Length == 0 || parts.Any(p => string.IsNullOrWhiteSpace(p) || p is "." or ".." ||
            p.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || p.EndsWith('.') || p.EndsWith(' ')) ||
            System.IO.Path.IsPathRooted(relative)) throw new InvalidDataException("Unsafe update path.");
        string name = parts[^1];
        if (name.Equals("settings.json", StringComparison.OrdinalIgnoreCase) || name.Equals("credentials.dat", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("servers.cache.json", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("User state is not an update file.");
        string fullRoot = System.IO.Path.GetFullPath(root).TrimEnd('\\', '/') + System.IO.Path.DirectorySeparatorChar;
        string target = System.IO.Path.GetFullPath(System.IO.Path.Combine(fullRoot, System.IO.Path.Combine(parts)));
        if (!target.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Update escaped its directory.");
        for (string? p = target; p != null; p = System.IO.Path.GetDirectoryName(p))
        {
            if ((File.Exists(p) || Directory.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Update paths cannot contain links or junctions.");
            if (p.Equals(fullRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) break;
        }
        return target;
    }

    public static PatchMetadata Validate(string archive, string installedFolder, Version running, string? expectedVersion = null, bool? is64Bit = null)
    {
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count > 4097 || zip.Entries.Sum(e => e.Length) > 600L * 1024 * 1024)
            throw new InvalidDataException("Update expands beyond its limits.");
        var metadata = zip.GetEntry(MetadataName) ?? throw new InvalidDataException("Missing update metadata.");
        if (metadata.Length > 2 * 1024 * 1024) throw new InvalidDataException("Oversized update metadata.");
        using var input = metadata.Open();
        var patch = JsonSerializer.Deserialize<PatchMetadata>(input, JsonOptions) ?? throw new InvalidDataException("Invalid update metadata.");
        if (patch.Format != 1 || patch.Files == null || patch.Files.Length == 0 || patch.Files.Length > 4096 ||
            !Version.TryParse(patch.FromVersion, out var from) || !Version.TryParse(patch.Version, out var to) ||
            !SameVersion(from, running) || to <= from || (expectedVersion != null && !SameVersion(to, Version.Parse(expectedVersion))) ||
            (patch.Architecture != "any" && patch.Architecture != ((is64Bit ?? Environment.Is64BitProcess) ? "x64" : "x86")))
            throw new InvalidDataException("Update does not match this version or architecture.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            SafePath(installedFolder, entry.FullName);
            if (!entries.TryAdd(entry.FullName.Replace('\\', '/'), entry)) throw new InvalidDataException("Duplicate update entry.");
        }
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MetadataName };
        foreach (var file in patch.Files)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.Path) || file.PreviousHashes == null ||
                file.PreviousHashes.Any(h => h == null || h.Length != 64 || !h.All(Uri.IsHexDigit)))
                throw new InvalidDataException("Invalid patch file metadata.");
            string relative = file.Path.Replace('\\', '/');
            string target = SafePath(installedFolder, relative);
            if (relative.Equals(MetadataName, StringComparison.OrdinalIgnoreCase) || !listed.Add(relative))
                throw new InvalidDataException("Duplicate patch file.");
            if (Directory.Exists(target)) throw new InvalidDataException("A file update targets a directory.");
            if (File.Exists(target))
            {
                string before = Hash(target);
                if (!file.PreviousHashes.Any(h => h.Equals(before, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("The installed base has changed; use the full verified setup.");
            }
            else if (file.PreviousHashes.Length != 0) throw new InvalidDataException("A required base file is missing.");
            if (file.Delete)
            {
                if (entries.ContainsKey(relative)) throw new InvalidDataException("A deletion contains unexpected payload.");
                continue;
            }
            if (file.Size < 0 || file.Sha256 is not { Length: 64 } || !file.Sha256.All(Uri.IsHexDigit) ||
                !entries.TryGetValue(relative, out var data) || data.Length != file.Size)
                throw new InvalidDataException("Incomplete patch payload.");
            using var stream = data.Open();
            if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Patch file checksum failed.");
        }
        if (entries.Keys.Any(k => !listed.Contains(k))) throw new InvalidDataException("Unlisted patch payload.");
        return patch;
    }

    public static string PrepareInstall(string archive, string installedFolder, string log, int processId, string relaunch)
    {
        var patch = Validate(archive, installedFolder, typeof(UpdatePatch).Assembly.GetName().Version!);
        string stage = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(archive)!, "apply-" + Guid.NewGuid().ToString("N"));
        string payload = System.IO.Path.Combine(stage, "payload");
        Directory.CreateDirectory(payload);
        using (var zip = ZipFile.OpenRead(archive))
            foreach (var file in patch.Files.Where(f => !f.Delete))
            {
                string path = SafePath(payload, file.Path);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                zip.GetEntry(file.Path.Replace('\\', '/'))!.ExtractToFile(path);
            }
        string script = System.IO.Path.Combine(stage, "apply.ps1");
        using (var resource = typeof(UpdatePatch).Assembly.GetManifestResourceStream("Nexora.Update.ApplyPatch.ps1")!)
        using (var output = File.Create(script)) resource.CopyTo(output);
        string plan = System.IO.Path.Combine(stage, "plan.json");
        File.WriteAllText(plan, JsonSerializer.Serialize(new { installedFolder = System.IO.Path.GetFullPath(installedFolder),
            stage, archive = System.IO.Path.GetFullPath(archive), log = System.IO.Path.GetFullPath(log), processId, relaunch,
            version = patch.Version, files = patch.Files }, JsonOptions));
        return "& " + Quote(script) + " -Plan " + Quote(plan);
    }

    public static bool SameVersion(Version a, Version b) => a.Major == b.Major && a.Minor == b.Minor && Math.Max(0, a.Build) == Math.Max(0, b.Build);
    private static string Hash(string path) { using var f = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)); }
    private static string Quote(string s) => "'" + s.Replace("'", "''", StringComparison.Ordinal) + "'";
}
