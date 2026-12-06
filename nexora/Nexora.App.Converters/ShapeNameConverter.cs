using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class ShapeNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is ConnectButtonShape value2))
		{
			return string.Empty;
		}
		return Strings.Get($"Shape.{value2}");
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
