using System;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace Nexora.App.Localization;

public static class Branding
{
	private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	private static readonly Lock Gate = new Lock();

	private static BrandingProfile? _current;

	public static BrandingProfile Current
	{
		get
		{
			using (Gate.EnterScope())
			{
				return _current ?? (_current = Load());
			}
		}
	}

	private static BrandingProfile Load()
	{
		try
		{
			string path = Path.Combine(AppContext.BaseDirectory, "config", "branding.json");
			if (!File.Exists(path))
			{
				path = Path.Combine(AppContext.BaseDirectory, "branding.json");
			}
			if (!File.Exists(path))
			{
				return new BrandingProfile();
			}
			BrandingProfile brandingProfile = JsonSerializer.Deserialize<BrandingProfile>(File.ReadAllText(path), ReadOptions);
			return ((object)brandingProfile == null || string.IsNullOrWhiteSpace(brandingProfile.ProductName)) ? new BrandingProfile() : brandingProfile;
		}
		catch (Exception ex) when ((ex is JsonException || ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return new BrandingProfile();
		}
	}
}
