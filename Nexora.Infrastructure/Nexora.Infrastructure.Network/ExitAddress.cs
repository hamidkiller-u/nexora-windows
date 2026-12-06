namespace Nexora.Infrastructure.Network;

public readonly record struct ExitAddress(string Address, string CountryCode)
{
	public bool IsKnown => Address.Length > 0;
}
