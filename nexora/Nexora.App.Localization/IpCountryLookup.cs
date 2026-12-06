using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;

namespace Nexora.App.Localization;

public static class IpCountryLookup
{
	private static readonly Lock Gate = new Lock();

	private static string[]? _countries;

	private static byte[]? _blocks;

	private static bool _attempted;

	public static string? Resolve(string? host)
	{
		if (string.IsNullOrWhiteSpace(host))
		{
			return null;
		}
		if (!IPAddress.TryParse(host.Trim().Trim(new char[2] { '[', ']' }), out IPAddress address))
		{
			return null;
		}
		if (address.AddressFamily != AddressFamily.InterNetwork)
		{
			return null;
		}
		EnsureLoaded();
		if (_blocks == null || _countries == null)
		{
			return null;
		}
		byte[] addressBytes = address.GetAddressBytes();
		int num = (addressBytes[0] << 8) | addressBytes[1];
		byte b = _blocks[num];
		if (b != 0 && b <= _countries.Length)
		{
			return _countries[b - 1].ToLowerInvariant();
		}
		return null;
	}

	private static void EnsureLoaded()
	{
		using (Gate.EnterScope())
		{
			if (_attempted)
			{
				return;
			}
			_attempted = true;
			try
			{
				using Stream stream = typeof(IpCountryLookup).GetTypeInfo().Assembly.GetManifestResourceStream("Nexora.App.GeoIp.ipv4-country.bin.gz");
				if (stream == null)
				{
					return;
				}
				using GZipStream gZipStream = new GZipStream(stream, CompressionMode.Decompress);
				using MemoryStream memoryStream = new MemoryStream();
				gZipStream.CopyTo(memoryStream);
				byte[] array = memoryStream.ToArray();
				if (array.Length >= 2)
				{
					int num = (array[0] << 8) | array[1];
					if (array.Length >= 2 + num + 65536)
					{
						_countries = Encoding.ASCII.GetString(array, 2, num).Split(',', StringSplitOptions.RemoveEmptyEntries);
						_blocks = new byte[65536];
						Array.Copy(array, 2 + num, _blocks, 0, 65536);
					}
				}
			}
			catch (Exception ex) when ((ex is IOException || ex is InvalidDataException) ? true : false)
			{
				_countries = null;
				_blocks = null;
			}
		}
	}
}
