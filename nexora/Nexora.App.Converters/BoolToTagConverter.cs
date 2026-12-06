using System;
using System.Globalization;
using System.Windows.Data;

namespace Nexora.App.Converters;

public sealed class BoolToTagConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is bool) || !(bool)value)
		{
			return "False";
		}
		return "True";
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return value is string a && string.Equals(a, "True", StringComparison.OrdinalIgnoreCase);
	}
}
