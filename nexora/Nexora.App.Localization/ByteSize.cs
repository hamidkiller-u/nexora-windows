using System;
using System.Globalization;

namespace Nexora.App.Localization;

public static class ByteSize
{
	private static readonly string[] UnitKeys = new string[5] { "Unit.Bytes", "Unit.Kilobytes", "Unit.Megabytes", "Unit.Gigabytes", "Unit.Terabytes" };

	public static string Number(long bytes)
	{
		(double Value, int Index) tuple = Scale(bytes);
		var (a, _) = tuple;
		if (tuple.Index > 1)
		{
			return a.ToString("0.0", CultureInfo.InvariantCulture);
		}
		return Math.Round(a).ToString("0", CultureInfo.InvariantCulture);
	}

	public static string Unit(long bytes)
	{
		int item = Scale(bytes).Index;
		return Strings.Get(UnitKeys[item]);
	}

	private static (double Value, int Index) Scale(long bytes)
	{
		if (bytes <= 0)
		{
			return (Value: 0.0, Index: 0);
		}
		double num = bytes;
		int num2 = 0;
		while (num >= 1024.0 && num2 < UnitKeys.Length - 1)
		{
			num /= 1024.0;
			num2++;
		}
		return (Value: num, Index: num2);
	}
}
