using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutPaddingConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		Thickness thickness = ((!(value is ServerListLayout)) ? new Thickness(10.0, 7.0, 10.0, 7.0) : ((ServerListLayout)value switch
		{
			ServerListLayout.Compact => new Thickness(10.0, 4.0, 10.0, 4.0), 
			ServerListLayout.Roomy => new Thickness(10.0, 8.0, 10.0, 8.0), 
			ServerListLayout.FourColumns => new Thickness(9.0, 7.0, 9.0, 7.0), 
			ServerListLayout.ThreeColumns => new Thickness(10.0, 8.0, 10.0, 8.0), 
			_ => new Thickness(10.0, 7.0, 10.0, 7.0), 
		}));
		return thickness;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
