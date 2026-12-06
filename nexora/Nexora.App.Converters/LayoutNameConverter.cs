using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is ServerListLayout value2))
		{
			return string.Empty;
		}
		return Strings.Get($"Layout.{value2}");
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
