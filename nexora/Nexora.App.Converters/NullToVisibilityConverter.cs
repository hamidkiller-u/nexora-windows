using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Nexora.App.Converters;

public sealed class NullToVisibilityConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		bool flag = value != null && (!(value is string value2) || !string.IsNullOrWhiteSpace(value2));
		bool flag2 = flag;
		if (parameter is string text && text.Equals("invert", StringComparison.OrdinalIgnoreCase))
		{
			flag2 = !flag2;
		}
		return (!flag2) ? Visibility.Collapsed : Visibility.Visible;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
