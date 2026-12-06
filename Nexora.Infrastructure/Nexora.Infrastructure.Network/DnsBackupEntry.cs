using System.Collections.Generic;

namespace Nexora.Infrastructure.Network;

public sealed record DnsBackupEntry(string Name, IReadOnlyList<string> Servers);
