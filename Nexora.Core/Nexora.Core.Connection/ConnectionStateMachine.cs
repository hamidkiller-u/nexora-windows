using System;
using System.Collections.Generic;
using System.Threading;
using Nexora.Core.Errors;
using Nexora.Core.Models;

namespace Nexora.Core.Connection;

public sealed class ConnectionStateMachine
{
	private static readonly Dictionary<ConnectionState, ConnectionState[]> AllowedTransitions = new Dictionary<ConnectionState, ConnectionState[]>
	{
		[ConnectionState.Disconnected] = new ConnectionState[1] { ConnectionState.Preparing },
		[ConnectionState.Preparing] = new ConnectionState[3]
		{
			ConnectionState.Connecting,
			ConnectionState.Disconnecting,
			ConnectionState.Faulted
		},
		[ConnectionState.Connecting] = new ConnectionState[4]
		{
			ConnectionState.Connected,
			ConnectionState.Reconnecting,
			ConnectionState.Disconnecting,
			ConnectionState.Faulted
		},
		[ConnectionState.Connected] = new ConnectionState[3]
		{
			ConnectionState.Reconnecting,
			ConnectionState.Disconnecting,
			ConnectionState.Faulted
		},
		[ConnectionState.Reconnecting] = new ConnectionState[4]
		{
			ConnectionState.Connecting,
			ConnectionState.Connected,
			ConnectionState.Disconnecting,
			ConnectionState.Faulted
		},
		[ConnectionState.Disconnecting] = new ConnectionState[1],
		[ConnectionState.Faulted] = new ConnectionState[4]
		{
			ConnectionState.Preparing,
            ConnectionState.Reconnecting,
			ConnectionState.Disconnecting,
			ConnectionState.Disconnected
		}
	};

	private readonly Lock _gate = new Lock();

	private ConnectionState _state;

	private VpnError? _error;

	public ConnectionState State
	{
		get
		{
			using (_gate.EnterScope())
			{
				return _state;
			}
		}
	}

	public VpnError? CurrentError
	{
		get
		{
			using (_gate.EnterScope())
			{
				return _error;
			}
		}
	}

	public bool IsBusy
	{
		get
		{
			ConnectionState state = State;
			if ((uint)(state - 1) <= 1u || (uint)(state - 4) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

	public static bool CanTransition(ConnectionState from, ConnectionState to)
	{
		if (AllowedTransitions.TryGetValue(from, out ConnectionState[] value))
		{
			return Array.IndexOf(value, to) >= 0;
		}
		return false;
	}

	public bool TryTransition(ConnectionState target, VpnError? error = null)
	{
		ConnectionState state;
		using (_gate.EnterScope())
		{
			if (!CanTransition(_state, target))
			{
				return false;
			}
			state = _state;
			_state = target;
			_error = ((target == ConnectionState.Faulted) ? error : null);
		}
		StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(state, target, error));
		return true;
	}

	public bool TryBeginConnect()
	{
		return TryTransition(ConnectionState.Preparing);
	}

	public bool TryBeginDisconnect()
	{
		return TryTransition(ConnectionState.Disconnecting);
	}

	public void ForceReset()
	{
		ConnectionState state;
		using (_gate.EnterScope())
		{
			state = _state;
			_state = ConnectionState.Disconnected;
			_error = null;
		}
		if (state != ConnectionState.Disconnected)
		{
			StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(state, ConnectionState.Disconnected, null));
		}
	}
}
