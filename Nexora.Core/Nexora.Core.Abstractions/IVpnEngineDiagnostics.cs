using Nexora.Core.Errors;

namespace Nexora.Core.Abstractions;

public interface IVpnEngineDiagnostics
{
    VpnError? LastFailure { get; }
}
