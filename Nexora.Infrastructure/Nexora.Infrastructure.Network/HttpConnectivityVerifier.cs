using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

public sealed class HttpConnectivityVerifier(IAppLogger logger) : IConnectivityVerifier, IDisposable
{
	private static readonly Uri ProbeUri = new Uri("https://www.gstatic.com/generate_204");

	private static readonly Uri LiteralProbeUri = new Uri("http://104.16.132.229/generate_204");

	private const string LiteralProbeHost = "cp.cloudflare.com";

	private const int ProbeAttempts = 3;

	private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5L);

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly Lock _gate = new Lock();

	private HttpClient? _client;

	private int _clientPort = -1;

	private bool _disposed;

    public async Task<TimeSpan?> VerifyAsync(int httpPort, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        DropClient();
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var requests = new System.Collections.Generic.List<Task<TimeSpan?>> {
                TryProbeAsync(httpPort, stop.Token, httpPort > 0 ? ProbeUri : LiteralProbeUri),
                TryProbeAsync(httpPort, stop.Token, new Uri("https://cp.cloudflare.com/generate_204"))
            };
            var remaining = new System.Collections.Generic.List<Task<TimeSpan?>>(requests);
            while (remaining.Count > 0)
            {
                var finished = await Task.WhenAny(remaining).ConfigureAwait(false);
                remaining.Remove(finished);
                TimeSpan? latency = await finished.ConfigureAwait(false);
                if (latency.HasValue)
                {
                    stop.Cancel();
                    try { await Task.WhenAll(requests).ConfigureAwait(false); }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
                    cancellationToken.ThrowIfCancellationRequested();
                    return latency;
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            DropClient();
            if (attempt == 0) await Task.Delay(150, cancellationToken).ConfigureAwait(false);
        }
        return null;
    }

	private async Task<TimeSpan?> TryProbeAsync(int httpPort, CancellationToken cancellationToken, Uri requestUri)
	{
		HttpClient orCreateClient = GetOrCreateClient(httpPort);
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, requestUri);
			if (requestUri == LiteralProbeUri)
			{
				request.Headers.Host = "cp.cloudflare.com";
			}
			using HttpResponseMessage httpResponseMessage = await orCreateClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			stopwatch.Stop();
			HttpStatusCode statusCode = httpResponseMessage.StatusCode;
			if ((statusCode == HttpStatusCode.OK || statusCode == HttpStatusCode.NoContent) ? true : false)
			{
				return stopwatch.Elapsed;
			}
			if (httpPort == 0 && httpResponseMessage.StatusCode < HttpStatusCode.InternalServerError)
			{
				return stopwatch.Elapsed;
			}
			_logger.Log(LogLevel.Warning, $"Connectivity probe returned unexpected status {(int)httpResponseMessage.StatusCode}.");
			return null;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex2)
		{
			_logger.Log(LogLevel.Debug, "Connectivity probe failed: " + ex2.GetType().Name + ".");
			return null;
		}
	}

	private HttpClient GetOrCreateClient(int httpPort)
	{
		using (_gate.EnterScope())
		{
			if (_client != null && _clientPort == httpPort)
			{
				return _client;
			}
			_client?.Dispose();
			HttpClientHandler httpClientHandler = new HttpClientHandler
			{
				UseDefaultCredentials = false
			};
			if (httpPort > 0)
			{
				httpClientHandler.Proxy = new WebProxy($"http://127.0.0.1:{httpPort}", BypassOnLocal: false);
				httpClientHandler.UseProxy = true;
			}
			else
			{
				httpClientHandler.UseProxy = false;
				httpClientHandler.Proxy = null;
			}
			_client = new HttpClient(httpClientHandler, disposeHandler: true)
			{
				Timeout = ProbeTimeout
			};
			_clientPort = httpPort;
			return _client;
		}
	}

	private void DropClient()
	{
		using (_gate.EnterScope())
		{
			_client?.Dispose();
			_client = null;
			_clientPort = -1;
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		using (_gate.EnterScope())
		{
			_client?.Dispose();
			_client = null;
		}
	}
}
