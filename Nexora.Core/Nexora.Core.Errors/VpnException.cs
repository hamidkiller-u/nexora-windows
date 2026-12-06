using System;

namespace Nexora.Core.Errors;

public sealed class VpnException : Exception
{
	public VpnError Error { get; }

	public VpnException(VpnError error, Exception? innerException = null)
		: base(error.Diagnostic ?? error.Code.ToString(), innerException)
	{
		Error = error;
	}

	public VpnException(VpnErrorCode code, string? diagnostic = null, Exception? innerException = null)
		: this(VpnError.From(code, diagnostic), innerException)
	{
	}
}
