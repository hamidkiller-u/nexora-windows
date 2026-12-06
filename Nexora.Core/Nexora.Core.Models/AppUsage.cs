namespace Nexora.Core.Models;

public readonly record struct AppUsage(string Process, long Downloaded, long Uploaded, int Seconds = 0)
{
	public long Total => Downloaded + Uploaded;
}
