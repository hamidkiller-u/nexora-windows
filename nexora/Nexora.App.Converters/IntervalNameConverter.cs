using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class IntervalNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is int num))
		{
			return string.Empty;
		}
		return num switch
		{
			0 => (object)Strings.Get("Update.CustomLabel"), 
			1 => Strings.Get("Update.OneHour"), 
			_ => Strings.Format("Update.Hours", num), 
		};
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
