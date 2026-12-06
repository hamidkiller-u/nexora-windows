using System.Collections.Generic;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public sealed record SubscriptionParseResult
{
	public required IReadOnlyList<VpnServer> Servers { get; init; }

	public required IReadOnlyList<(int LineNumber, string Reason)> Failures { get; init; }

	public bool WasEncoded { get; init; }

	public int TotalLines => Servers.Count + Failures.Count;
}
