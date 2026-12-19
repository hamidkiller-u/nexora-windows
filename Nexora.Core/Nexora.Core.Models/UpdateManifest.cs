using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Nexora.Core.Models;

public sealed record UpdateManifest
{
    [JsonPropertyName("deltas")]
    public IReadOnlyList<UpdateDelta> Deltas { get; init; } = Array.Empty<UpdateDelta>();

    [JsonPropertyName("deltaOnly")]
    public bool DeltaOnly { get; init; }

    public UpdateDelta? SelectDelta(Version running, bool is64Bit) => Deltas?.FirstOrDefault(p =>
        p != null && p.IsUsable() && System.Version.TryParse(p.FromVersion, out var from) && Normalise(from) == Normalise(running) &&
        (p.Architecture == (is64Bit ? "x64" : "x86") || p.Architecture == "any"));

	[JsonPropertyName("version")]
	public string Version { get; init; } = string.Empty;

	[JsonPropertyName("url")]
	public string Url { get; init; } = string.Empty;

	[JsonPropertyName("sha256")]
	public string Sha256 { get; init; } = string.Empty;

	[JsonPropertyName("notes")]
	public string Notes { get; init; } = string.Empty;

	[JsonPropertyName("size")]
	public long Size { get; init; }

	[JsonPropertyName("urlX64")]
	public string UrlX64 { get; init; } = string.Empty;

	[JsonPropertyName("sha256X64")]
	public string Sha256X64 { get; init; } = string.Empty;

	[JsonPropertyName("sizeX64")]
	public long SizeX64 { get; init; }

	[JsonPropertyName("urlX86")]
	public string UrlX86 { get; init; } = string.Empty;

	[JsonPropertyName("sha256X86")]
	public string Sha256X86 { get; init; } = string.Empty;

	[JsonPropertyName("sizeX86")]
	public long SizeX86 { get; init; }

	[JsonPropertyName("mandatory")]
	public bool Mandatory { get; init; }

    [JsonPropertyName("minimumVersion")]
    public string MinimumVersion { get; init; } = string.Empty;

    public UpdateManifest ForRunningVersion(Version running) => this with
    {
        Mandatory = Mandatory || (System.Version.TryParse(MinimumVersion, out var minimum) && Normalise(running) < Normalise(minimum))
    };

	[JsonPropertyName("appUrl")]
	public string AppUrl { get; init; } = string.Empty;

	[JsonPropertyName("appSha256")]
	public string AppSha256 { get; init; } = string.Empty;

	[JsonPropertyName("appSize")]
	public long AppSize { get; init; }

	public bool HasLightPackage
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(AppUrl) && AppSha256 is { Length: 64 } && AppSha256.All(Uri.IsHexDigit) && AppSize > 0)
			{
				return AppUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
	}

	[JsonIgnore]
	public Version? ParsedVersion
	{
		get
		{
			if (!System.Version.TryParse(Version, out Version result))
			{
				return null;
			}
			return result;
		}
	}

	public string SizeText
	{
		get
		{
			if (Size > 0)
			{
				return ((double)Size / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture) + " MB";
			}
			return string.Empty;
		}
	}

	public bool IsUsable()
	{
        if (DeltaOnly) return ParsedVersion != null && Deltas?.Any(p => p != null && p.IsUsable()) == true;
		if ((object)ParsedVersion != null && Sha256 is { Length: 64 } && Sha256.All(Uri.IsHexDigit) && Uri.TryCreate(Url, UriKind.Absolute, out Uri result))
		{
			return result.Scheme == Uri.UriSchemeHttps;
		}
		return false;
	}

	public bool IsNewerThan(Version running)
	{
		ArgumentNullException.ThrowIfNull(running, "running");
		Version parsedVersion = ParsedVersion;
		if ((object)parsedVersion != null)
		{
			return Normalise(parsedVersion) > Normalise(running);
		}
		return false;
	}

	public UpdateManifest ForArchitecture(bool is64Bit)
	{
		string url = is64Bit ? UrlX64 : UrlX86;
		string sha256 = is64Bit ? Sha256X64 : Sha256X86;
		long size = is64Bit ? SizeX64 : SizeX86;
		if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(sha256) && size == 0)
		{
			return this;
		}
		return this with { Url = url, Sha256 = sha256, Size = size };
	}

	private static Version Normalise(Version version)
	{
		return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
	}
}

public sealed record UpdateDelta
{
    [JsonPropertyName("fromVersion")] public string FromVersion { get; init; } = string.Empty;
    [JsonPropertyName("architecture")] public string Architecture { get; init; } = string.Empty;
    [JsonPropertyName("url")] public string Url { get; init; } = string.Empty;
    [JsonPropertyName("sha256")] public string Sha256 { get; init; } = string.Empty;
    [JsonPropertyName("size")] public long Size { get; init; }
    public bool IsUsable() => Size > 0 && Size <= 262144000 && Sha256 is { Length: 64 } && Sha256.All(Uri.IsHexDigit) &&
        Uri.TryCreate(Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
