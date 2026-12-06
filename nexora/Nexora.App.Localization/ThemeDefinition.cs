using System.Windows.Media;
using Nexora.Core.Configuration;

namespace Nexora.App.Localization;

public sealed record ThemeDefinition(string Key, string Background, string Panel, string Raised, string Accent, string AccentDeep, string OnAccent, string Text, string TextMuted, string Border)
{
	public ConnectButtonShape Shape { get; init; }

	public double ButtonScale { get; init; } = 1.0;

	public bool BestOnTop { get; init; }

	public double CornerScale { get; init; } = 1.0;

	public double Density { get; init; } = 1.0;

	public double BorderWeight { get; init; } = 1.0;

	public bool IsLight => AppTheme.Luminance(AppTheme.ParseOrNull(Background) ?? Colors.Black) > 0.5;
}
