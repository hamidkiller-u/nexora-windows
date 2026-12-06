using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.Versioning;
using ZXing;
using ZXing.Common;

namespace Nexora.App.Services;

[SupportedOSPlatform("windows")]
public static class QrImageScanner
{
	public static string? ScanFile(string path)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
			{
				return null;
			}
			using Bitmap bitmap = new Bitmap(path);
			return Decode(bitmap);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static string? ScanBytes(byte[] data)
	{
		try
		{
			using MemoryStream stream = new MemoryStream(data);
			using Bitmap bitmap = new Bitmap(stream);
			return Decode(bitmap);
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static string? Decode(Bitmap bitmap)
	{
		using Bitmap copy = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(copy))
		{
			graphics.DrawImage(bitmap, 0, 0, bitmap.Width, bitmap.Height);
		}
		BitmapData locked = copy.LockBits(new Rectangle(0, 0, copy.Width, copy.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		try
		{
			int count = Math.Abs(locked.Stride) * copy.Height;
			byte[] buffer = new byte[count];
			System.Runtime.InteropServices.Marshal.Copy(locked.Scan0, buffer, 0, count);
			BarcodeReaderGeneric reader = new BarcodeReaderGeneric
			{
				AutoRotate = true,
				Options = new DecodingOptions
				{
					PossibleFormats = new BarcodeFormat[1] { BarcodeFormat.QR_CODE },
					TryHarder = true,
					TryInverted = true
				}
			};
			RGBLuminanceSource source = new RGBLuminanceSource(buffer, copy.Width, copy.Height, RGBLuminanceSource.BitmapFormat.BGRA32);
			return reader.Decode(source)?.Text;
		}
		catch (Exception)
		{
			return null;
		}
		finally
		{
			copy.UnlockBits(locked);
		}
	}
}
