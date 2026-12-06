namespace Nexora.Core.Models;

public readonly record struct UsageDay(string Date, long Downloaded, long Uploaded)
{
	public long Total => Downloaded + Uploaded;
}
