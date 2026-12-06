using System;
using System.Collections.Generic;

namespace Nexora.Core.Models;

public sealed record VpnServer
{
	/// <summary>The original imported share link, before display localisation or URI rebuilding.</summary>
	public string OriginalLink { get; init; } = string.Empty;

	public required string Id { get; init; }

	public required string Name { get; init; }

	public string CountryCode { get; init; } = string.Empty;

	public string Country { get; init; } = string.Empty;

	public string City { get; init; } = string.Empty;

	public VpnProtocol Protocol { get; init; }

	public required string Host { get; init; }

	public required int Port { get; init; }

	public string Credential { get; init; } = string.Empty;

	public IReadOnlyDictionary<string, string> Transport { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

	public int? LoadPercent { get; init; }

	public bool IsRecommended { get; init; }

	public ServerSource Source { get; init; }

	public override string ToString()
	{
		return $"{Id} ({Protocol}, {CountryCode})";
	}
}
