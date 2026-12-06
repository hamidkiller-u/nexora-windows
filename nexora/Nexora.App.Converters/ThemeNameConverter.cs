using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class ThemeNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is string { Length: >0 } text))
		{
			return string.Empty;
		}
		return Strings.Get("Theme." + text);
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
