namespace Nexora.Core.Models;

public enum ConnectionState
{
	Disconnected,
	Preparing,
	Connecting,
	Connected,
	Reconnecting,
	Disconnecting,
	Faulted
}
