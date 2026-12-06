using System;
using System.Globalization;
using System.Windows.Data;

namespace Nexora.App.Converters;

public sealed class SignalBarConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is int num) || !(parameter is string s) || !int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return 0.18;
		}
		return (num >= result) ? 1.0 : 0.18;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
