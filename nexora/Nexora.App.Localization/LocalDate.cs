using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Nexora.Core.Configuration;

namespace Nexora.App.Localization;

public static class LocalDate
{
	private static readonly PersianCalendar Persian = new PersianCalendar();

	public static string Short(DateTimeOffset? moment)
	{
		if (!moment.HasValue)
		{
			return "—";
		}
		DateTimeOffset dateTimeOffset = moment.GetValueOrDefault().ToLocalTime();
		if (Strings.Current.Language != AppLanguage.Persian)
		{
			return dateTimeOffset.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		}
		DateTime dateTime = dateTimeOffset.DateTime;
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(3, 4, invariantCulture);
		handler.AppendFormatted(Persian.GetYear(dateTime), "0000");
		handler.AppendLiteral("/");
		handler.AppendFormatted(Persian.GetMonth(dateTime), "00");
		handler.AppendLiteral("/");
		handler.AppendFormatted(Persian.GetDayOfMonth(dateTime), "00");
		handler.AppendLiteral(" ");
		handler.AppendFormatted(dateTime, "HH:mm");
		return string.Create(invariantCulture, ref handler);
	}

	public static string Day(DateTimeOffset? moment)
	{
		if (!moment.HasValue)
		{
			return "—";
		}
		DateTimeOffset dateTimeOffset = moment.GetValueOrDefault().ToLocalTime();
		if (Strings.Current.Language != AppLanguage.Persian)
		{
			return dateTimeOffset.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}
		DateTime dateTime = dateTimeOffset.DateTime;
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(2, 3, invariantCulture);
		handler.AppendFormatted(Persian.GetYear(dateTime), "0000");
		handler.AppendLiteral("/");
		handler.AppendFormatted(Persian.GetMonth(dateTime), "00");
		handler.AppendLiteral("/");
		handler.AppendFormatted(Persian.GetDayOfMonth(dateTime), "00");
		return string.Create(invariantCulture, ref handler);
	}
}
