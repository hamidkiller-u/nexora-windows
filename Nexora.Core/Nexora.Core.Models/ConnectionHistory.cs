using System;
using System.Collections.Generic;
using System.Globalization;

namespace Nexora.Core.Models;

public sealed record ConnectionHistory
{
	public IReadOnlyList<ConnectionRecord> Sessions { get; init; } = Array.Empty<ConnectionRecord>();

	public ConnectionRecord? Open
	{
		get
		{
			int num = LastOpen(Sessions);
			if (num < 0)
			{
				return null;
			}
			return Sessions[num];
		}
	}

	public const int SessionsKept = 200;

	public static readonly ConnectionHistory Empty = new ConnectionHistory();

	public ConnectionHistory Begin(string serverName, DateTimeOffset startedUtc, bool fromSubscription = false)
	{
		List<ConnectionRecord> list = new List<ConnectionRecord>(CloseAnyOpen(Sessions, null))
		{
			new ConnectionRecord(startedUtc, null, serverName ?? string.Empty, ConnectionEnding.Running, string.Empty, 0L, 0L, fromSubscription)
		};
		if (list.Count > 200)
		{
			list.RemoveRange(0, list.Count - 200);
		}
		return this with
		{
			Sessions = list
		};
	}

	public ConnectionHistory End(ConnectionEnding ending, string reason, DateTimeOffset endedUtc, long downloaded, long uploaded)
	{
		int num = LastOpen(Sessions);
		if (num < 0)
		{
			return this;
		}
		List<ConnectionRecord> list = new List<ConnectionRecord>(Sessions);
		ConnectionRecord connectionRecord = list[num];
		list[num] = connectionRecord with
		{
			EndedUtc = endedUtc,
			Ending = ((ending == ConnectionEnding.Running) ? ConnectionEnding.Unknown : ending),
			Reason = (reason ?? string.Empty),
			Downloaded = downloaded,
			Uploaded = uploaded
		};
		return this with
		{
			Sessions = list
		};
	}

	public ConnectionHistory CloseOrphans()
	{
		IReadOnlyList<ConnectionRecord> readOnlyList = CloseAnyOpen(Sessions, null);
		if (readOnlyList != Sessions)
		{
			return this with
			{
				Sessions = readOnlyList
			};
		}
		return this;
	}

	public IReadOnlyList<ConnectionRecord> Newest()
	{
		List<ConnectionRecord> list = new List<ConnectionRecord>(Sessions);
		list.Reverse();
		return list;
	}

	public int FailuresAmongLast(int count)
	{
		int num = 0;
		int num2 = 0;
		int num3 = Sessions.Count - 1;
		while (num3 >= 0 && num2 < count)
		{
			if (Sessions[num3].Failed)
			{
				num++;
			}
			num3--;
			num2++;
		}
		return num;
	}

	private static int LastOpen(IReadOnlyList<ConnectionRecord> sessions)
	{
		for (int num = sessions.Count - 1; num >= 0; num--)
		{
			if (sessions[num].Ending == ConnectionEnding.Running)
			{
				return num;
			}
		}
		return -1;
	}

	private static IReadOnlyList<ConnectionRecord> CloseAnyOpen(IReadOnlyList<ConnectionRecord> sessions, DateTimeOffset? endedUtc)
	{
		int num = LastOpen(sessions);
		if (num < 0)
		{
			return sessions;
		}
		List<ConnectionRecord> list = new List<ConnectionRecord>(sessions);
		list[num] = list[num] with
		{
			EndedUtc = endedUtc,
			Ending = ConnectionEnding.Unknown
		};
		return list;
	}

	public static string Stamp(DateTimeOffset when)
	{
		return when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
	}
}
