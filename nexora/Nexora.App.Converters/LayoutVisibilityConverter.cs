using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutVisibilityConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is ServerListLayout serverListLayout) || !(parameter is string text))
		{
			return Visibility.Visible;
		}
		string[] array = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		for (int i = 0; i < array.Length; i++)
		{
			if (string.Equals(array[i], serverListLayout.ToString(), StringComparison.OrdinalIgnoreCase))
			{
				return Visibility.Visible;
			}
		}
		return Visibility.Collapsed;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
