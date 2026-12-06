using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class ShapeToCornerRadiusConverter : IMultiValueConverter
{
	public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(values, "values");
		ConnectButtonShape connectButtonShape = ((values.Length != 0 && values[0] is ConnectButtonShape connectButtonShape2) ? connectButtonShape2 : ConnectButtonShape.Circle);
		double num = ((values.Length > 1 && values[1] is double num2 && num2 > 0.0) ? num2 : 168.0);
		if (parameter is string s && double.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
		{
			num += result;
		}
		CornerRadius cornerRadius;
		switch (connectButtonShape)
		{
		case ConnectButtonShape.Circle:
		case ConnectButtonShape.Ring:
		case ConnectButtonShape.Power:
		case ConnectButtonShape.Orbit:
		case ConnectButtonShape.PowerRing:
			cornerRadius = new CornerRadius(num / 2.0);
			break;
		case ConnectButtonShape.Leaf:
			cornerRadius = new CornerRadius(num * 0.42, num * 0.42, num * 0.42, 6.0);
			break;
		case ConnectButtonShape.Octagon:
		case ConnectButtonShape.Shield:
		case ConnectButtonShape.Diamond:
		case ConnectButtonShape.HexagonFlat:
		case ConnectButtonShape.Play:
			cornerRadius = new CornerRadius(0.0);
			break;
		case ConnectButtonShape.Target:
			cornerRadius = new CornerRadius(num / 2.0);
			break;
		case ConnectButtonShape.Squircle:
			cornerRadius = new CornerRadius(num * 0.3);
			break;
		case ConnectButtonShape.Tile:
			cornerRadius = new CornerRadius(num * 0.1);
			break;
		case ConnectButtonShape.Pill:
			cornerRadius = new CornerRadius(num / 2.0);
			break;
		case ConnectButtonShape.Rounded:
			cornerRadius = new CornerRadius(num * 0.18);
			break;
		case ConnectButtonShape.Hexagon:
			cornerRadius = new CornerRadius(0.0);
			break;
		default:
			cornerRadius = new CornerRadius(4.0);
			break;
		}
		return cornerRadius;
	}

	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
