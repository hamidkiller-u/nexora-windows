using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;
using Nexora.Infrastructure.Update;

internal static class UpdateDownloadFallbackChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        string installed = Path.Combine(AppContext.BaseDirectory, "nexora.dll");
        string before = Hash(await File.ReadAllBytesAsync(installed));
        byte[] setup = Encoding.ASCII.GetBytes("MZ synthetic verified installer; never execute");
        var running = UpdateService.RunningVersion;
        string next = new Version(running.Major, running.Minor, running.Build + 1).ToString(3);
        byte[] Patch(string previous)
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                byte[] replacement = Encoding.UTF8.GetBytes("synthetic patch payload");
                var meta = new PatchMetadata { FromVersion = running.ToString(3), Version = next, Architecture = "any",
                    Files = new[] { new PatchFile { Path = "nexora.dll", PreviousHashes = new[] { previous },
                        Size = replacement.Length, Sha256 = Hash(replacement) } } };
                using (var writer = new StreamWriter(zip.CreateEntry(UpdatePatch.MetadataName).Open(), Encoding.UTF8))
                    writer.Write(JsonSerializer.Serialize(meta, UpdatePatch.JsonOptions));
                using var file = zip.CreateEntry("nexora.dll").Open(); file.Write(replacement);
            }
            return buffer.ToArray();
        }
        var handler = new Handler { Patch = Patch(new string('0', 64)), Setup = setup };
        using var client = new HttpClient(handler);
        var service = new UpdateService(client, new Logger());
        UpdateManifest Feed() => new() { Version = next, Url = "https://example.invalid/wrong-default.exe", Sha256 = new string('a', 64), Size = 1,
            UrlX64 = "https://example.invalid/setup-x64.exe", Sha256X64 = Hash(setup), SizeX64 = setup.Length,
            UrlX86 = "https://example.invalid/setup-x86.exe", Sha256X86 = Hash(setup), SizeX86 = setup.Length,
            Deltas = new[] { new UpdateDelta { FromVersion = running.ToString(3), Architecture = "any", Url = "https://example.invalid/patch.zip",
                Size = handler.Patch.Length, Sha256 = Hash(handler.Patch) } } };
        var sizes = new Sizes();
        string? result = await service.DownloadAsync(Feed(), null, default, sizes);
        check(result is not null && result.EndsWith(".exe") && Hash(await File.ReadAllBytesAsync(result)) == Hash(setup)
            && handler.Paths.SequenceEqual(new[] { "/patch.zip", Environment.Is64BitProcess ? "/setup-x64.exe" : "/setup-x86.exe" }),
            "An installed-base mismatch downloads and verifies the correct full installer without an unhandled exception");
        check(sizes.Values.SequenceEqual(new[] { (long)handler.Patch.Length, (long)setup.Length }),
            "Fallback reports the new package size so the update progress uses the full installer size");
        check(Hash(await File.ReadAllBytesAsync(installed)) == before,
            "Downloading a fallback never modifies installed program files");

        handler.Paths.Clear();
        result = await service.DownloadAsync(Feed() with { DeltaOnly = true, Mandatory = true }, null, default);
        check(result is null && handler.Paths.SequenceEqual(new[] { "/patch.zip" }),
            "An incompatible mandatory changed-file package never triggers an installer download");
        handler.Paths.Clear();
        result = await service.DownloadAsync(Feed() with { DeltaOnly = true, Deltas = new[] { Feed().Deltas[0] with { FromVersion = "0.0.1" } } }, null, default);
        check(result is null && handler.Paths.Count == 0,
            "A changed-file release without a matching base downloads nothing");

        handler.Paths.Clear(); handler.Patch = Patch(before);
        result = await service.DownloadAsync(Feed() with { DeltaOnly = true, Mandatory = true }, null, default);
        check(result is not null && result.EndsWith(".zip") && handler.Paths.SequenceEqual(new[] { "/patch.zip" }),
            "A matching installed base retains the small verified update");

        handler.Paths.Clear(); handler.Patch = Patch(new string('0', 64));
        var corruptPatch = Feed() with { Deltas = new[] { Feed().Deltas[0] with { Sha256 = new string('f', 64) } } };
        result = await service.DownloadAsync(corruptPatch, null, default);
        check(result is null && handler.Paths.SequenceEqual(new[] { "/patch.zip" }),
            "A downloaded patch with the wrong digest is rejected before any install or fallback");

        handler.Paths.Clear();
        var corruptSetup = Feed() with { Sha256X64 = new string('f', 64), Sha256X86 = new string('f', 64) };
        result = await service.DownloadAsync(corruptSetup, null, default);
        check(result is null && handler.Paths.Count == 2,
            "Fallback also requires the independently published full-installer digest");

        handler.Paths.Clear();
        using var stop = new CancellationTokenSource(); handler.StopOnSetup = stop;
        result = await service.DownloadAsync(Feed(), null, stop.Token);
        check(result is null && stop.IsCancellationRequested,
            "Canceling the fallback returns cleanly without scheduling an installation");
    }
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private sealed class Sizes : IProgress<long> { public readonly List<long> Values = new(); public void Report(long value) => Values.Add(value); }
    private sealed class Logger : IAppLogger { public void Log(LogLevel level, string text, Exception? exception = null) { } }
    private sealed class Handler : HttpMessageHandler
    {
        public byte[] Patch = [], Setup = [];
        public CancellationTokenSource? StopOnSetup;
        public readonly List<string> Paths = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string path = request.RequestUri!.AbsolutePath; Paths.Add(path);
            if (path.EndsWith(".exe")) StopOnSetup?.Cancel();
            token.ThrowIfCancellationRequested();
            if (path != "/patch.zip" && path != "/setup-x64.exe" && path != "/setup-x86.exe") throw new Exception("Wrong architecture URL");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request,
                Content = new ByteArrayContent(path == "/patch.zip" ? Patch : Setup) });
        }
    }
}
