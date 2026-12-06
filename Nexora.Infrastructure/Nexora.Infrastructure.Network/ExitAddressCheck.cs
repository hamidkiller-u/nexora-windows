using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

public sealed class ExitAddressCheck(IAppLogger logger)
{
	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private static readonly (string Url, string AddressField, string CountryField)[] Services = new (string, string, string)[2]
	{
		("https://ipinfo.io/json", "ip", "country"),
		("http://ip-api.com/json/?fields=query,countryCode", "query", "countryCode")
	};

	public async Task<ExitAddress> QueryAsync(int httpProxyPort, CancellationToken cancellationToken)
	{
		using HttpClientHandler handler = ((httpProxyPort > 0) ? new HttpClientHandler
		{
			Proxy = new WebProxy("127.0.0.1", httpProxyPort),
			UseProxy = true
		} : new HttpClientHandler
		{
			UseProxy = false
		});
		using HttpClient client = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromSeconds(12L)
		};
		(string Url, string AddressField, string CountryField)[] services = Services;
		for (int i = 0; i < services.Length; i++)
		{
			var (url, addressField, countryField) = services[i];
			cancellationToken.ThrowIfCancellationRequested();
			try
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(await client.GetStringAsync(url, cancellationToken).ConfigureAwait(continueOnCapturedContext: false));
				JsonElement rootElement = jsonDocument.RootElement;
				string text = (rootElement.TryGetProperty(addressField, out var value) ? value.GetString() : null);
				string text2 = (rootElement.TryGetProperty(countryField, out var value2) ? value2.GetString() : null);
				if (!string.IsNullOrWhiteSpace(text))
				{
					return new ExitAddress(text.Trim(), (text2 ?? string.Empty).Trim());
				}
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Debug, "The address check at " + url + " did not answer.", exception);
			}
		}
		return new ExitAddress(string.Empty, string.Empty);
	}
}
