using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Nexora.Core.Configuration;

namespace Nexora.App.Localization;

public static class AppTheme
{
	private static readonly Dictionary<string, string> Retired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["default"] = "ocean",
		["midnight"] = "ocean",
		["slate"] = "daylight",
		["graphite"] = "daylight",
		["azure"] = "daylight",
		["meadow"] = "daylight",
		["emerald"] = "cedar",
		["dandelion"] = "gold",
		["parvin"] = "gold",
		["saffron"] = "android",
		["rose"] = "android",
		["orchid"] = "violet",
		["neon"] = "violet", ["magenta"] = "violet", ["lime"] = "cedar", ["chalk"] = "daylight", ["ember"] = "android"
	};

	public static IReadOnlyList<ThemeDefinition> All { get; } = new _003C_003Ez__ReadOnlyArray<ThemeDefinition>(new ThemeDefinition[7]
	{
		new ThemeDefinition("ocean", "#0B1220", "#111A2B", "#182236", "#22D3EE", "#0E7490", "#062026", "#E6EDF7", "#8B9BB4", "#22304A")
		{
			Shape = ConnectButtonShape.Circle,
			CornerScale = 1.0,
			Density = 1.0
		},
		new ThemeDefinition("gold", "#08090B", "#131619", "#1C2126", "#F0B90B", "#A17908", "#131619", "#EAECEF", "#8A939C", "#333A42")
		{
			Shape = ConnectButtonShape.Square,
			ButtonScale = 0.9,
			CornerScale = 0.0,
			Density = 0.8,
			BorderWeight = 1.4
		},
		new ThemeDefinition("violet", "#100D1C", "#1A162E", "#251F42", "#A78BFA", "#6D28D9", "#160F2B", "#EDE9FE", "#9C93B8", "#352C57")
		{
			Shape = ConnectButtonShape.Squircle,
			ButtonScale = 1.1,
			BestOnTop = true,
			CornerScale = 2.1,
			Density = 1.25,
			BorderWeight = 0.0
		},
		new ThemeDefinition("cedar", "#0A120D", "#111B15", "#18261D", "#5FCB86", "#2F7A45", "#04150B", "#E4F1E8", "#87A18F", "#22352A")
		{
			Shape = ConnectButtonShape.Hexagon,
			CornerScale = 0.8,
			Density = 1.05
		},
        new ThemeDefinition("android", "#160F05", "#211A11", "#2C2418", "#FFB52E", "#8F6118", "#211504", "#F4EBDD", "#B6A78D", "#443722")
        { Shape = ConnectButtonShape.Ring, ButtonScale = 1.22, CornerScale = 1.8, Density = 1.13, BorderWeight = 1.1 },
		new ThemeDefinition("daylight", "#F5F7FB", "#FFFFFF", "#EDF1F7", "#0E7490", "#0B5A72", "#FFFFFF", "#111827", "#5A6678", "#D7DEE9")
		{
			Shape = ConnectButtonShape.Circle,
			CornerScale = 1.2,
			Density = 1.1
		},
		new ThemeDefinition("linen", "#FAF6EF", "#FFFDF8", "#F2EBDE", "#B45309", "#8A3F07", "#FFFFFF", "#2A2318", "#6E6353", "#E4DAC7")
		{
			Shape = ConnectButtonShape.Pill,
			BestOnTop = true,
			CornerScale = 2.0,
			Density = 1.2,
			BorderWeight = 0.0
		},
	});

	public static ThemeDefinition Resolve(string? key)
	{
		ThemeDefinition themeDefinition = All.FirstOrDefault((ThemeDefinition t) => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
		if ((object)themeDefinition != null)
		{
			return themeDefinition;
		}
		if (key != null && Retired.TryGetValue(key, out string replacement))
		{
			return All.First((ThemeDefinition t) => string.Equals(t.Key, replacement, StringComparison.Ordinal));
		}
		return All[0];
	}

	public static void Apply(string? themeKey, string? customAccent, double? roundness = null, double? density = null, double? borderWeight = null)
	{
		ThemeDefinition themeDefinition = Resolve(themeKey);
		ResourceDictionary resourceDictionary = Application.Current?.Resources;
		if (resourceDictionary != null)
		{
			ApplyGeometry(resourceDictionary, themeDefinition, roundness, density, borderWeight);
			customAccent = (string.IsNullOrWhiteSpace(customAccent) ? null : customAccent);
			Set(resourceDictionary, "Surface.Background", themeDefinition.Background);
			Set(resourceDictionary, "Surface.Panel", themeDefinition.Panel);
			Set(resourceDictionary, "Surface.Raised", themeDefinition.Raised);
			Set(resourceDictionary, "Brush.Text", themeDefinition.Text);
			Set(resourceDictionary, "Brush.TextMuted", themeDefinition.TextMuted);
			Set(resourceDictionary, "Brush.Border", themeDefinition.Border);
			Color color = ParseOrNull(customAccent) ?? ParseOrNull(themeDefinition.Accent).Value;
			SetColour(resourceDictionary, "Brush.Accent", color);
			SetColour(resourceDictionary, "Brush.AccentDeep", (customAccent == null) ? ParseOrNull(themeDefinition.AccentDeep).Value : Darken(color, 0.42));
			SetColour(resourceDictionary, "Brush.OnAccent", (Luminance(color) > 0.55) ? Color.FromRgb(11, 18, 32) : Colors.White);
			resourceDictionary["Colour.Accent"] = color;
			Color value = ParseOrNull(themeDefinition.Background).Value;
            bool light = themeDefinition.IsLight;
            Set(resourceDictionary, "Surface.Selected", light ? "#DBEAFE" : "#172D50");
            Set(resourceDictionary, "Brush.Selected", light ? "#1D4ED8" : "#93C5FD");
            Set(resourceDictionary, "Surface.Connected", light ? "#DCFCE7" : "#103B2A");
            Set(resourceDictionary, "Brush.Connected", light ? "#166534" : "#86EFAC");
            Set(resourceDictionary, "Surface.Connecting", light ? "#FEF3C7" : "#49330C");
            Set(resourceDictionary, "Brush.Connecting", light ? "#92400E" : "#FDE68A");
			if (themeDefinition.IsLight)
			{
				SetColour(resourceDictionary, "Surface.Danger", Blend(value, Color.FromRgb(254, 202, 202), 0.55));
				SetColour(resourceDictionary, "Brush.DangerText", Color.FromRgb(159, 18, 57));
			}
			else
			{
				SetColour(resourceDictionary, "Surface.Danger", Blend(value, Color.FromRgb(127, 29, 29), 0.45));
				SetColour(resourceDictionary, "Brush.DangerText", Color.FromRgb(252, 165, 165));
			}
		}
	}

	private static void ApplyGeometry(ResourceDictionary resources, ThemeDefinition theme, double? roundness, double? density, double? borderWeight)
	{
		double num = Math.Clamp(roundness ?? theme.CornerScale, 0.0, 2.5);
		double num2 = Math.Clamp(density ?? theme.Density, 0.6, 1.6);
		double num3 = Math.Clamp(borderWeight ?? theme.BorderWeight, 0.0, 2.0);
		resources["Radius.Card"] = new CornerRadius(Math.Round(10.0 * num, 1));
		resources["Radius.Row"] = new CornerRadius(Math.Round(11.0 * num, 1));
		resources["Radius.Control"] = new CornerRadius(Math.Round(7.0 * num, 1));
		resources["Radius.Input"] = new CornerRadius(Math.Round(6.0 * num, 1));
		resources["Radius.Chip"] = new CornerRadius(Math.Round(6.0 * num, 1));
		resources["Radius.Pill"] = new CornerRadius(Math.Round(Math.Max(15.0 * num, 2.0), 1));
		resources["Radius.Tick"] = new CornerRadius(Math.Round(Math.Max(4.0 * num, 1.0), 1));
		resources["Thickness.CardPad"] = new Thickness(Math.Round(16.0 * num2), Math.Round(14.0 * num2), Math.Round(16.0 * num2), Math.Round(14.0 * num2));
		resources["Thickness.RowPad"] = new Thickness(Math.Round(14.0 * num2), Math.Round(12.0 * num2), Math.Round(14.0 * num2), Math.Round(12.0 * num2));
		resources["Thickness.ControlPad"] = new Thickness(Math.Round(16.0 * num2), 0.0, Math.Round(16.0 * num2), 0.0);
		resources["Thickness.Border"] = new Thickness(num3);
		resources["Thickness.BorderBottom"] = new Thickness(0.0, 0.0, 0.0, num3);
	}

	private static void Set(ResourceDictionary resources, string key, string hex)
	{
		Color? color = ParseOrNull(hex);
		if (color.HasValue)
		{
			Color valueOrDefault = color.GetValueOrDefault();
			SetColour(resources, key, valueOrDefault);
		}
	}

	private static void SetColour(ResourceDictionary resources, string key, Color colour)
	{
		if (resources[key] is SolidColorBrush { IsFrozen: false } solidColorBrush)
		{
			solidColorBrush.Color = colour;
		}
		else
		{
			resources[key] = new SolidColorBrush(colour);
		}
	}

	public static Color? ParseOrNull(string? hex)
	{
		if (string.IsNullOrWhiteSpace(hex))
		{
			return null;
		}
		try
		{
			return (Color)ColorConverter.ConvertFromString(hex.Trim());
		}
		catch (FormatException)
		{
			return null;
		}
		catch (NotSupportedException)
		{
			return null;
		}
	}

	public static double Luminance(Color c)
	{
		return (0.299 * (double)(int)c.R + 0.587 * (double)(int)c.G + 0.114 * (double)(int)c.B) / 255.0;
	}

	private static Color Darken(Color c, double amount)
	{
		return Color.FromRgb((byte)((double)(int)c.R * (1.0 - amount)), (byte)((double)(int)c.G * (1.0 - amount)), (byte)((double)(int)c.B * (1.0 - amount)));
	}

	private static Color Blend(Color a, Color b, double weight)
	{
		return Color.FromRgb((byte)((double)(int)a.R * (1.0 - weight) + (double)(int)b.R * weight), (byte)((double)(int)a.G * (1.0 - weight) + (double)(int)b.G * weight), (byte)((double)(int)a.B * (1.0 - weight) + (double)(int)b.B * weight));
	}
}
