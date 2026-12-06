using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class HoursLabelConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is int num))
		{
			return string.Empty;
		}
		return Strings.Format("Update.Every", num);
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
