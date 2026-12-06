namespace Nexora.Core.Errors;

public sealed record VpnError
{
	public required VpnErrorCode Code { get; init; }

	public required string MessageKey { get; init; }

	public string? SuggestedActionKey { get; init; }

	public string? Diagnostic { get; init; }

	public bool IsTransient
	{
		get
		{
			VpnErrorCode code = Code;
			if (code == VpnErrorCode.CoreStartFailed || (uint)(code - 300) <= 4u || code == VpnErrorCode.BackendUnavailable)
			{
				return true;
			}
			return false;
		}
	}

	public bool RequiresAccountAction
	{
		get
		{
			VpnErrorCode code = Code;
			if ((uint)(code - 401) <= 5u)
			{
				return true;
			}
			return false;
		}
	}

	public static VpnError From(VpnErrorCode code, string? diagnostic = null)
	{
		return new VpnError
		{
			Code = code,
			MessageKey = $"Error.{code}.Message",
			SuggestedActionKey = $"Error.{code}.Action",
			Diagnostic = diagnostic
		};
	}
}
