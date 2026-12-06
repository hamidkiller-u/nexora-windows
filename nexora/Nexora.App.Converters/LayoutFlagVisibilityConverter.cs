using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutFlagVisibilityConverter : IMultiValueConverter
{
	public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(values, "values");
		int num;
		if (values.Length != 0)
		{
			object obj = values[0];
			num = ((obj is bool && (bool)obj) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		ServerListLayout serverListLayout = ((values.Length <= 1 || !(values[1] is ServerListLayout serverListLayout2)) ? ServerListLayout.TwoColumns : serverListLayout2);
		return (num == 0 || serverListLayout == ServerListLayout.Compact) ? Visibility.Collapsed : Visibility.Visible;
	}

	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
