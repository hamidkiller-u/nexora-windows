namespace Nexora.App.Localization;

public sealed class BrandingSource
{
	public static BrandingSource Instance { get; } = new BrandingSource();

	public string ProductName => Branding.Current.ProductName;

	public bool AllowManualSources => Branding.Current.AllowManualSources;

	public bool RequiresLicence => Branding.Current.RequiresLicence;

	public string UpdateManifestUrl => Branding.Current.UpdateManifestUrl;

	public bool CanCheckForUpdates => !string.IsNullOrWhiteSpace(Branding.Current.UpdateManifestUrl);

	private BrandingSource()
	{
	}
}
