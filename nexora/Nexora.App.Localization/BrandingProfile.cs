namespace Nexora.App.Localization;

public sealed record BrandingProfile
{
	public string ProductName { get; init; } = "Nexora";

	public string? SupportUrl { get; init; }

	public string? SupportEmail { get; init; }

	public string? TelegramUrl { get; init; }

	public string? WebsiteUrl { get; init; }

	public string DefaultTheme { get; init; } = "default";

	public string DefaultAccent { get; init; } = string.Empty;

	public bool AllowManualSources { get; init; } = true;

	public bool RequiresLicence { get; init; }

	public string ApiBaseUrl { get; init; } = string.Empty;

	public string UpdateManifestUrl { get; init; } = string.Empty;
}
