using System;
using System.Collections.Generic;

namespace Nexora.Core.Models;

public sealed record AppUsageDay
{
	public string Date { get; init; } = string.Empty;

	public IReadOnlyList<AppUsage> Apps { get; init; } = Array.Empty<AppUsage>();

	public long Total
	{
		get
		{
			long num = 0L;
			foreach (AppUsage app in Apps)
			{
				num += app.Total;
			}
			return num;
		}
	}
}
