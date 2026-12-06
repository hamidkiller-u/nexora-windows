using System;
using Nexora.Core.Errors;
using Nexora.Core.Models;

namespace Nexora.Core.Connection;

public sealed class ConnectionStateChangedEventArgs(ConnectionState previous, ConnectionState current, VpnError? error) : EventArgs
{
	public ConnectionState Previous { get; } = previous;

	public ConnectionState Current { get; } = current;

	public VpnError? Error { get; } = error;
}
