using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;

namespace Nexora.App.Localization;

// Exact IPv4 ranges, queried offline. A /16 can span several countries.
public static class IpCountryLookup
{
    private static readonly Lazy<byte[]> Ranges = new(Load);
    private const int RecordSize = 10;

    public static string? Resolve(string? host)
    {
        if (string.IsNullOrWhiteSpace(host) || !IPAddress.TryParse(host.Trim().Trim('[', ']'), out var address)) return null;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetwork) return null;
        var bytes = address.GetAddressBytes();
        if (bytes[0] is 0 or 10 or 127 or >= 224 ||
            (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254)) return null;
        uint ip = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        var data = Ranges.Value;
        int lo = 0, hi = data.Length / RecordSize - 1;
        while (lo <= hi)
        {
            int mid = lo + (hi - lo) / 2, offset = mid * RecordSize;
            uint start = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset, 4));
            uint end = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset + 4, 4));
            if (ip < start) hi = mid - 1;
            else if (ip > end) lo = mid + 1;
            else return new string(new[] { char.ToLowerInvariant((char)data[offset + 8]), char.ToLowerInvariant((char)data[offset + 9]) });
        }
        return null;
    }

    private static byte[] Load()
    {
        try
        {
            using var stream = typeof(IpCountryLookup).Assembly.GetManifestResourceStream("Nexora.App.GeoIp.ipv4-country.bin.gz");
            if (stream == null) return Array.Empty<byte>();
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var memory = new MemoryStream();
            gzip.CopyTo(memory);
            var data = memory.ToArray();
            if (data.Length < 8 || !data.AsSpan(0, 4).SequenceEqual("NXG2"u8) ||
                BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4, 4)) != (data.Length - 8) / RecordSize ||
                (data.Length - 8) % RecordSize != 0) return Array.Empty<byte>();
            return data[8..];
        }
        catch (IOException) { return Array.Empty<byte>(); }
    }
}
