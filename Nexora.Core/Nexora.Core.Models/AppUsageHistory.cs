using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Nexora.Core.Models;

public sealed record AppUsageHistory
{
	public IReadOnlyList<AppUsageDay> Days { get; init; } = Array.Empty<AppUsageDay>();

	public const int DaysKept = 31;

	public const int AppsPerDay = 40;

	public static readonly AppUsageHistory Empty = new AppUsageHistory();

	public static string Key(DateTimeOffset when)
	{
		return when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	public AppUsageHistory Add(IReadOnlyList<AppUsage> increases, DateTimeOffset now)
	{
		ArgumentNullException.ThrowIfNull(increases, "increases");
		if (increases.Count == 0)
		{
			return this;
		}
		string key = Key(now);
		List<AppUsageDay> list = new List<AppUsageDay>(Days);
		int num = list.FindIndex((AppUsageDay d) => string.Equals(d.Date, key, StringComparison.Ordinal));
		Dictionary<string, AppUsage> dictionary = new Dictionary<string, AppUsage>(StringComparer.OrdinalIgnoreCase);
		if (num >= 0)
		{
			foreach (AppUsage app in list[num].Apps)
			{
				dictionary[app.Process] = app;
			}
		}
		bool flag = false;
		foreach (AppUsage increase in increases)
		{
			if (increase.Total > 0 && !string.IsNullOrWhiteSpace(increase.Process))
			{
				flag = true;
				dictionary[increase.Process] = (dictionary.TryGetValue(increase.Process, out var value) ? value with
				{
					Downloaded = value.Downloaded + increase.Downloaded,
					Uploaded = value.Uploaded + increase.Uploaded,
					Seconds = value.Seconds + increase.Seconds
				} : increase);
			}
		}
		if (!flag)
		{
			return this;
		}
		List<AppUsage> apps = dictionary.Values.OrderByDescending((AppUsage a) => a.Total).Take(40).ToList();
		AppUsageDay appUsageDay = new AppUsageDay
		{
			Date = key,
			Apps = apps
		};
		if (num >= 0)
		{
			list[num] = appUsageDay;
		}
		else
		{
			list.Add(appUsageDay);
		}
		list.Sort((AppUsageDay a, AppUsageDay b) => string.CompareOrdinal(a.Date, b.Date));
		if (list.Count > 31)
		{
			list.RemoveRange(0, list.Count - 31);
		}
		return this with
		{
			Days = list
		};
	}

	public IReadOnlyList<AppUsage> OverLast(int days, DateTimeOffset now)
	{
		string strB = Key(now.AddDays(-(days - 1)));
		string strB2 = Key(now);
		Dictionary<string, AppUsage> dictionary = new Dictionary<string, AppUsage>(StringComparer.OrdinalIgnoreCase);
		foreach (AppUsageDay day in Days)
		{
			if (string.CompareOrdinal(day.Date, strB) < 0 || string.CompareOrdinal(day.Date, strB2) > 0)
			{
				continue;
			}
			foreach (AppUsage app in day.Apps)
			{
				dictionary[app.Process] = (dictionary.TryGetValue(app.Process, out var value) ? value with
				{
					Downloaded = value.Downloaded + app.Downloaded,
					Uploaded = value.Uploaded + app.Uploaded,
					Seconds = value.Seconds + app.Seconds
				} : app);
			}
		}
		return dictionary.Values.OrderByDescending((AppUsage a) => a.Total).ToList();
	}
}
