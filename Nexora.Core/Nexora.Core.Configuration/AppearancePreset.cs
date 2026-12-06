using System;

namespace Nexora.Core.Configuration;

public sealed record AppearancePreset
{
	public string Id { get; init; } = Guid.CreateVersion7().ToString("n");

	public string Name { get; init; } = string.Empty;

	public string ThemeKey { get; init; } = "ocean";

	public string AccentColour { get; init; } = string.Empty;

	public ConnectButtonShape ConnectButtonShape { get; init; }

	public double ConnectButtonSize { get; init; } = 168.0;

	public bool BestServerOnTop { get; init; }

	public bool ColoursOnly { get; init; }
    public double? CornerRoundness { get; init; }
    public double? Density { get; init; }
    public double? BorderWeight { get; init; }
    public ServerListLayout ServerListLayout { get; init; } = ServerListLayout.TwoColumns;

	public int FormatVersion { get; init; } = 1;

	public DateTimeOffset SavedUtc { get; init; } = DateTimeOffset.UtcNow;
}
