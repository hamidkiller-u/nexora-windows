using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Nexora.App.Localization;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class UsageDetailViewModel
{
	public string Key { get; }

	public string Title { get; }

	public string Downloaded { get; }

	public string Uploaded { get; }

	public string Total { get; }

	public string Share { get; }

	public string SessionCount { get; }

	public string Servers { get; }

	public bool HasServers => Servers.Length > 0;

	public string Explanation { get; }

	public UsageDetailViewModel(UsageBarViewModel bar, long periodTotal, long busiest, IReadOnlyList<ConnectionRecord> sessions, TunnelMode mode)
	{
		ArgumentNullException.ThrowIfNull(bar, "bar");
		ArgumentNullException.ThrowIfNull(sessions, "sessions");
		Key = bar.Date;
		Title = bar.FullDate;
		Downloaded = Describe(bar.Downloaded);
		Uploaded = Describe(bar.Uploaded);
		long num = bar.Downloaded + bar.Uploaded;
		Total = Describe(num);
		Share = ((periodTotal > 0) ? Percent(num, periodTotal) : "—");
		SessionCount = ((sessions.Count == 0) ? "—" : sessions.Count.ToString(CultureInfo.CurrentCulture));
		Servers = ((sessions.Count == 0) ? string.Empty : string.Join("، ", (from s in sessions
			select s.ServerName into n
			where !string.IsNullOrWhiteSpace(n)
			select n).Distinct(StringComparer.CurrentCulture).Take(4)));
		Explanation = Explain(bar, num, busiest, mode);
	}

	private static string Explain(UsageBarViewModel bar, long total, long busiest, TunnelMode mode)
	{
		if (total == 0L)
		{
			return Strings.Get("Usage.NoDetail");
		}
		List<string> list = new List<string>(3) { Strings.Get((mode == TunnelMode.Tun) ? "Usage.HowTun" : "Usage.HowProxy") };
		double num = (double)bar.Uploaded / (double)total;
		string key;
		if (num < 0.1)
		{
			key = "Usage.HowDown";
		}
		else
		{
			key = ((!(num < 0.35)) ? "Usage.HowUp" : "Usage.HowBalanced");
		}
		list.Add(Strings.Get(key));
		if (busiest > 0 && total >= busiest)
		{
			list.Add(Strings.Get("Usage.HowBusy"));
		}
		else if (total < 2097152)
		{
			list.Add(Strings.Get("Usage.HowQuiet"));
		}
		return string.Join(" ", list);
	}

	private static string Describe(long bytes)
	{
		if (bytes > 0)
		{
			return ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes);
		}
		return "—";
	}

	private static string Percent(long part, long whole)
	{
		double num = 100.0 * (double)part / (double)whole;
		if (!(num < 1.0))
		{
			return Strings.Format("Usage.Percent", Math.Round(num).ToString(CultureInfo.CurrentCulture));
		}
		return Strings.Get("Usage.PercentTiny");
	}
}
