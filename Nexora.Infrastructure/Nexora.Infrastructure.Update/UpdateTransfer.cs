using System;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Infrastructure.Update;

internal static class UpdateTransfer
{
    private const long Limit = 262144000;

    internal static async Task DownloadAsync(HttpClient client, string url, string path, long expectedSize,
        IProgress<double>? progress, IProgress<UpdateDownloadStatus>? status, TimeSpan idleTimeout,
        TimeSpan headerTimeout, TimeSpan totalTimeout, CancellationToken token,
        TimeSpan? slowWindow = null, long minimumBytesPerSecond = 16384, bool failFastRoute = false)
    {
        using var total = CancellationTokenSource.CreateLinkedTokenSource(token);
        total.CancelAfter(totalTimeout);
        await using var destination = File.Create(path);
        for (int attempt = 0; ; attempt++)
        {
            total.Token.ThrowIfCancellationRequested();
            status?.Report(attempt == 0 ? UpdateDownloadStatus.Downloading : UpdateDownloadStatus.Retrying);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                long offset = destination.Position;
                // A bounded range also avoids stalled whole-file responses on some routes.
                if (expectedSize > 0) request.Headers.Range = new RangeHeaderValue(offset, expectedSize - 1);
                else if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
                using var headers = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                headers.CancelAfter(headerTimeout);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, headers.Token)
                    .WaitAsync(headers.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage?.RequestUri is { Scheme: not "https" })
                    throw new InvalidDataException("Insecure update redirect.");
                if (response.StatusCode == HttpStatusCode.PartialContent)
                {
                    var range = response.Content.Headers.ContentRange;
                    if (range?.Unit != "bytes" || range.From != offset || range.To == null || range.To < range.From ||
                        (expectedSize > 0 && (range.Length != expectedSize || range.To != expectedSize - 1)) ||
                        (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength != range.To - range.From + 1))
                        throw new InvalidDataException("The update range does not match the requested file.");
                }
                else if (response.StatusCode == HttpStatusCode.OK)
                {
                    // Range is optional on servers. A full response must replace partial bytes.
                    if (offset > 0) { destination.SetLength(0); destination.Position = 0; progress?.Report(0); }
                }
                else throw new InvalidDataException("Unexpected update download response.");
                long declared = response.Content.Headers.ContentLength ?? 0;
                if (declared > Limit || (expectedSize > 0 && declared > expectedSize - destination.Position))
                    throw new InvalidDataException("The update exceeds its published size.");
                using var open = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                open.CancelAfter(idleTimeout);
                await using var source = await response.Content.ReadAsStreamAsync(open.Token).WaitAsync(open.Token).ConfigureAwait(false);
                byte[] buffer = new byte[81920];
                var speed = Stopwatch.StartNew();
                long windowBytes = 0;
                while (true)
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                    idle.CancelAfter(idleTimeout);
                    int read = await source.ReadAsync(buffer.AsMemory(), idle.Token).AsTask().WaitAsync(idle.Token).ConfigureAwait(false);
                    if (read == 0) break;
                    if (destination.Position + read > Limit || (expectedSize > 0 && destination.Position + read > expectedSize))
                        throw new InvalidDataException("The update stream exceeds its published size.");
                    await destination.WriteAsync(buffer.AsMemory(0, read), total.Token).ConfigureAwait(false);
                    windowBytes += read;
                    if (expectedSize > 0) progress?.Report((double)destination.Position / expectedSize);
                    if (expectedSize > 0 && destination.Position == expectedSize) break;
                    if (speed.Elapsed >= (slowWindow ?? TimeSpan.FromSeconds(10)))
                    {
                        if (windowBytes / speed.Elapsed.TotalSeconds < minimumBytesPerSecond)
                            throw new SlowUpdateException();
                        speed.Restart(); windowBytes = 0;
                    }
                }
                if (expectedSize > 0 && destination.Position != expectedSize)
                    throw new IOException("The update stream ended before its published size.");
                await destination.FlushAsync(total.Token).ConfigureAwait(false);
                return;
            }
            catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException &&
                e is not InvalidDataException && e is not SlowUpdateException && !failFastRoute && !total.IsCancellationRequested && attempt < 2)
            {
                // Resume only inside this transfer. The caller still verifies the complete hash.
            }
        }
    }
}

internal sealed class SlowUpdateException : IOException
{
    public SlowUpdateException() : base("The update route is delivering data too slowly.") { }
}
