using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutColumnsConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		int num = ((!(value is ServerListLayout)) ? 2 : ((ServerListLayout)value switch
		{
			ServerListLayout.SingleColumn => 1, 
			ServerListLayout.Compact => 1, 
			ServerListLayout.Roomy => 1, 
			ServerListLayout.ThreeColumns => 3, 
			ServerListLayout.FourColumns => 4, 
			_ => 2, 
		}));
		return num;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
