using System;
using System.Collections.Generic;
using System.Globalization;

namespace Nexora.Core.Models;

public sealed record UsageHistory
{
	public IReadOnlyList<UsageDay> Days { get; init; } = Array.Empty<UsageDay>();

	public long LastDownloaded { get; init; }

	public long LastUploaded { get; init; }

	public IReadOnlyList<UsageDay> HoursToday { get; init; } = Array.Empty<UsageDay>();

	public const int DaysKept = 62;

	public static readonly UsageHistory Empty = new UsageHistory();

	public static string Key(DateTimeOffset when)
	{
		return when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	public UsageHistory Add(long downloaded, long uploaded, DateTimeOffset now)
	{
		long num = ((downloaded >= LastDownloaded) ? (downloaded - LastDownloaded) : downloaded);
		long num2 = ((uploaded >= LastUploaded) ? (uploaded - LastUploaded) : uploaded);
		if (num == 0L && num2 == 0L)
		{
			return this with
			{
				LastDownloaded = downloaded,
				LastUploaded = uploaded
			};
		}
		string key = Key(now);
		List<UsageDay> list = new List<UsageDay>(Days);
		int num3 = list.FindIndex((UsageDay d) => string.Equals(d.Date, key, StringComparison.Ordinal));
		if (num3 >= 0)
		{
			UsageDay usageDay = list[num3];
			list[num3] = usageDay with
			{
				Downloaded = usageDay.Downloaded + num,
				Uploaded = usageDay.Uploaded + num2
			};
		}
		else
		{
			list.Add(new UsageDay(key, num, num2));
		}
		list.Sort((UsageDay a, UsageDay b) => string.CompareOrdinal(a.Date, b.Date));
		if (list.Count > 62)
		{
			list.RemoveRange(0, list.Count - 62);
		}
		return this with
		{
			Days = list,
			LastDownloaded = downloaded,
			LastUploaded = uploaded
		};
	}

	public UsageHistory AddHour(long downloaded, long uploaded, DateTimeOffset now)
	{
		if (downloaded <= 0 && uploaded <= 0)
		{
			return this;
		}
		List<UsageDay> list = new List<UsageDay>(HoursToday);
		string key = HourKey(now);
		int num = list.FindIndex((UsageDay h) => string.Equals(h.Date, key, StringComparison.Ordinal));
		if (num >= 0)
		{
			UsageDay usageDay = list[num];
			list[num] = usageDay with
			{
				Downloaded = usageDay.Downloaded + downloaded,
				Uploaded = usageDay.Uploaded + uploaded
			};
		}
		else
		{
			list.Add(new UsageDay(key, downloaded, uploaded));
		}
		list.Sort((UsageDay a, UsageDay b) => string.CompareOrdinal(a.Date, b.Date));
		string today = Key(now);
		list.RemoveAll((UsageDay h) => !h.Date.StartsWith(today, StringComparison.Ordinal));
		return this with
		{
			HoursToday = list
		};
	}

	public static string HourKey(DateTimeOffset when)
	{
		return when.ToString("yyyy-MM-dd HH", CultureInfo.InvariantCulture);
	}

	public UsageDay ForHour(DateTimeOffset when)
	{
		string text = HourKey(when);
		foreach (UsageDay item in HoursToday)
		{
			if (string.Equals(item.Date, text, StringComparison.Ordinal))
			{
				return item;
			}
		}
		return new UsageDay(text, 0L, 0L);
	}

	public UsageDay ForDay(DateTimeOffset when)
	{
		string text = Key(when);
		foreach (UsageDay day in Days)
		{
			if (string.Equals(day.Date, text, StringComparison.Ordinal))
			{
				return day;
			}
		}
		return new UsageDay(text, 0L, 0L);
	}

	public UsageDay OverLast(int days, DateTimeOffset now)
	{
		string strB = Key(now.AddDays(-(days - 1)));
		string text = Key(now);
		long num = 0L;
		long num2 = 0L;
		foreach (UsageDay day in Days)
		{
			if (string.CompareOrdinal(day.Date, strB) >= 0 && string.CompareOrdinal(day.Date, text) <= 0)
			{
				num += day.Downloaded;
				num2 += day.Uploaded;
			}
		}
		return new UsageDay(text, num, num2);
	}
}
