using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class RoundnessNameConverter : IValueConverter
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
			else if (num < 0.25)
			{
				key = "Shell.Square";
			}
			else if (num < 0.75)
			{
				key = "Shell.Slight";
			}
			else if (num < 1.3)
			{
				key = "Shell.Normal";
			}
			else
			{
				key = ((!(num < 1.9)) ? "Shell.VeryRound" : "Shell.Round");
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
