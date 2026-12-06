using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;

namespace Nexora.App.Converters;

public sealed class IntervalLabelConverter : IMultiValueConverter
{
	private static readonly int[] Offered = new int[3] { 6, 12, 24 };

	public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(values, "values");
		int num = ((values.Length != 0 && values[0] is int num2) ? num2 : (-1));
		int num3 = ((values.Length > 1 && values[1] is int num4) ? num4 : 0);
		if (num == 1)
		{
			return Strings.Get("Update.OneHour");
		}
		if (num > 0)
		{
			return Strings.Format("Update.Hours", num);
		}
		if (num3 > 0 && !Offered.Contains(num3))
		{
			if (num3 != 1)
			{
				return Strings.Format("Update.Hours", num3);
			}
			return Strings.Get("Update.OneHour");
		}
		return Strings.Get("Update.CustomLabel");
	}

	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
