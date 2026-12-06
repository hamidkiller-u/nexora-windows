using System;
using System.Globalization;
using Nexora.App.Localization;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class SessionRowViewModel
{
	public string ServerName { get; }

	public string DayText { get; }

	public string StartedText { get; }

	public string EndedText { get; }

	public string DurationText { get; }

	public string TrafficText { get; }

	public string OutcomeText { get; }

	public string Glyph { get; }

	public bool Failed { get; }

	public SessionRowViewModel(ConnectionRecord record)
	{
		ServerName = ((record.ServerName.Length > 0) ? record.ServerName : Strings.Get("History.UnknownServer"));
		Failed = record.Failed;
		DateTimeOffset when = record.StartedUtc.ToLocalTime();
		StartedText = when.ToString("HH:mm", CultureInfo.CurrentCulture);
		DayText = DescribeDay(when);
		DateTimeOffset? endedUtc = record.EndedUtc;
		EndedText = ((!endedUtc.HasValue) ? Strings.Get("History.StillRunning") : endedUtc.GetValueOrDefault().ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture));
		TimeSpan? duration = record.Duration;
		string text;
		if (duration.HasValue)
		{
			TimeSpan valueOrDefault = duration.GetValueOrDefault();
			text = DescribeDuration(valueOrDefault);
		}
		else
		{
			text = Strings.Get("History.UnknownDuration");
		}
		DurationText = text;
		TrafficText = ((record.Total > 0) ? (ByteSize.Number(record.Total) + " " + ByteSize.Unit(record.Total)) : "—");
		OutcomeText = record.Ending switch
		{
			ConnectionEnding.ByRequest => Strings.Get("History.EndedByYou"), 
			ConnectionEnding.Shutdown => Strings.Get("History.EndedByClosing"), 
			ConnectionEnding.Running => Strings.Get("History.StillRunning"), 
			ConnectionEnding.Failure => DescribeFailure(record.Reason), 
			_ => Strings.Get("History.EndedUnknown"), 
		};
		Glyph = record.Ending switch
		{
			ConnectionEnding.Failure => "⚠", 
			ConnectionEnding.Running => "●", 
			ConnectionEnding.Unknown => "?", 
			_ => "✓", 
		};
	}

	private static string DescribeFailure(string reason)
	{
		string key;
		switch (reason)
		{
		case "HandshakeFailed":
			key = "History.WhyHandshake";
			break;
		case "ConnectionTimeout":
			key = "History.WhyTimeout";
			break;
		case "CoreStartFailed":
		case "CoreBinaryMissing":
			key = "History.WhyCore";
			break;
		case "ElevationRequired":
			key = "History.WhyElevation";
			break;
		case "DnsFailure":
			key = "History.WhyDns";
			break;
		default:
			key = "History.WhyOther";
			break;
		}
		return Strings.Get(key);
	}

	private static string DescribeDay(DateTimeOffset when)
	{
		DateTime date = DateTimeOffset.Now.Date;
		DateTime date2 = when.Date;
		if (date2 == date)
		{
			return Strings.Get("History.Today");
		}
		if (date2 == date.AddDays(-1.0))
		{
			return Strings.Get("History.Yesterday");
		}
		return when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	private static string DescribeDuration(TimeSpan duration)
	{
		if (duration.TotalMinutes < 1.0)
		{
			return Strings.Format("History.Seconds", ((int)duration.TotalSeconds).ToString(CultureInfo.CurrentCulture));
		}
		if (duration.TotalHours < 1.0)
		{
			return Strings.Format("History.Minutes", ((int)duration.TotalMinutes).ToString(CultureInfo.CurrentCulture));
		}
		return Strings.Format("History.HoursMinutes", ((int)duration.TotalHours).ToString(CultureInfo.CurrentCulture), duration.Minutes.ToString(CultureInfo.CurrentCulture));
	}
}
