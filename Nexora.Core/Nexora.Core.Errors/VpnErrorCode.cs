namespace Nexora.Core.Errors;

public enum VpnErrorCode
{
	None = 0,
	InvalidConfiguration = 100,
	UnsupportedProtocol = 101,
	NoServerSelected = 102,
	ServerListEmpty = 103,
	CoreBinaryMissing = 200,
	CoreStartFailed = 201,
	LocalPortUnavailable = 202,
	ProxyApplyFailed = 203,
	ElevationDenied = 204,
	TunAdapterUnavailable = 205,
	NoInternet = 300,
	ServerUnreachable = 301,
	ConnectionTimeout = 302,
	HandshakeFailed = 303,
	ConnectionLost = 304,
	TlsHandshakeFailed = 305,
	DnsResolutionFailed = 306,
	CertificatePinRequired = 307,
	AuthenticationFailed = 400,
	SessionExpired = 401,
	SubscriptionExpired = 402,
	TrafficQuotaExceeded = 403,
	DeviceLimitReached = 404,
	LicenceInvalid = 405,
	LicenceRevoked = 406,
	BackendUnavailable = 500,
	BackendRejectedRequest = 501,
	Unexpected = 999
}
