using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutGapConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		Thickness thickness = ((!(value is ServerListLayout serverListLayout)) ? new Thickness(4.0, 0.0, 4.0, 6.0) : (serverListLayout switch
		{
			ServerListLayout.Compact => new Thickness(0.0, 0.0, 0.0, 3.0), 
			ServerListLayout.Roomy => new Thickness(0.0, 0.0, 0.0, 8.0), 
			_ => new Thickness(4.0, 0.0, 4.0, 6.0), 
		}));
		return thickness;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
