using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class DensityNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is double num)
		{
			string key;
			if (num < 0.0)
			{
				key = "Shell.FromTheme";
			}
			else if (num < 0.9)
			{
				key = "Shell.Tight";
			}
			else
			{
				key = ((!(num < 1.15)) ? "Shell.Airy" : "Shell.Normal");
			}
			return Strings.Get(key);
		}
		return string.Empty;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
