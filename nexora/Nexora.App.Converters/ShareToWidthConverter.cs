using System;
using System.Globalization;
using System.Windows.Data;

namespace Nexora.App.Converters;

public sealed class ShareToWidthConverter : IMultiValueConverter
{
	public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		if (values == null || values.Length != 2 || !(values[0] is double value) || !(values[1] is double num) || double.IsNaN(num) || num <= 0.0)
		{
			return 0.0;
		}
		return Math.Clamp(value, 0.0, 1.0) * num;
	}

	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
