using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class SizeNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is double num)
		{
			string key;
			if (num <= 112.0)
			{
				key = "Size.Tiny";
			}
			else if (num <= 142.0)
			{
				key = "Size.Small";
			}
			else if (num <= 172.0)
			{
				key = "Size.Normal";
			}
			else
			{
				key = ((!(num <= 210.0)) ? "Size.Huge" : "Size.Large");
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
