using System;
using System.Globalization;
using Nexora.App.Localization;

namespace Nexora.App.ViewModels;

public sealed class ServerUsageRowViewModel
{
	public string Name { get; }

	public int Rank { get; }

	public int Sessions { get; }

	public string? FlagUri { get; }

	public bool HasCountry { get; }
    public bool IsTunnel { get; }
    public string? EntryFlagUri { get; }
    public string Protocol { get; }
    public bool HasProtocol => Protocol.Length > 0;
    public string Country { get; }

	public string Glyph { get; }

	public double Share { get; }

	public string TotalText { get; }

	public string TimeText { get; }

	public string PercentText { get; }

	public string SessionsText { get; }

	public ServerUsageRowViewModel(string name, long bytes, TimeSpan duration, int sessions, long busiest, long everything, int rank, ServerRowViewModel? known)
	{
		Name = name;
		Rank = rank;
		Sessions = sessions;
		FlagUri = known?.FlagUri;
		HasCountry = known?.HasCountry ?? false;
        IsTunnel = known?.IsTunnel ?? false;
        EntryFlagUri = known?.EntryFlagUri;
        Protocol = known?.Protocol ?? string.Empty;
        Country = Countries.DisplayName(known?.CountryCode) ?? string.Empty;
		Glyph = (HasCountry ? string.Empty : (known?.Glyph ?? "\ud83c\udf10"));
		Share = busiest > 0 && bytes > 0 ? Math.Clamp((double)bytes / busiest, 0, 1) : 0;
		TotalText = ((bytes > 0) ? (ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes)) : "—");
		TimeText = Describe(duration);
		double num = ((everything > 0) ? ((double)bytes * 100.0 / (double)everything) : 0.0);
		PercentText = num <= 0 ? Strings.Format("Usage.Percent", "0") : num >= 1 ? Strings.Format("Usage.Percent", Math.Round(num).ToString("F0", CultureInfo.CurrentCulture)) : Strings.Get("Usage.PercentTiny");
		SessionsText = Strings.Format("Usage.SessionCount", sessions.ToString(CultureInfo.CurrentCulture));
	}

	internal static string Describe(TimeSpan duration)
	{
		if (duration <= TimeSpan.Zero)
		{
			return "—";
		}
		if (duration.TotalMinutes < 1.0)
		{
			return Strings.Format("History.Seconds", ((int)duration.TotalSeconds).ToString(CultureInfo.CurrentCulture));
		}
		if (duration.TotalHours < 1.0)
		{
			return Strings.Format("Usage.Minutes", ((int)duration.TotalMinutes).ToString(CultureInfo.CurrentCulture));
		}
		return Strings.Format("Usage.Hours", ((int)duration.TotalHours).ToString(CultureInfo.CurrentCulture), duration.Minutes.ToString(CultureInfo.CurrentCulture));
	}
}
