namespace Nexora.Core.Abstractions;

public readonly record struct TrafficTotals(long Downloaded, long Uploaded)
{
	public static readonly TrafficTotals Zero = new TrafficTotals(0L, 0L);
}
