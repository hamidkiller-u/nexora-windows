using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using ZXing;
using ZXing.Common;

namespace Nexora.App.Services;

[SupportedOSPlatform("windows")]
public static class ScreenQrScanner
{
	private struct Rect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private delegate bool MonitorEnumProc(nint monitor, nint dc, ref Rect rect, nint data);

	public static string? ScanScreens()
	{
		BarcodeReaderGeneric barcodeReaderGeneric = new BarcodeReaderGeneric
		{
			AutoRotate = true
		};
		DecodingOptions decodingOptions = new DecodingOptions();
		int num = 1;
		List<BarcodeFormat> list = new List<BarcodeFormat>(num);
		CollectionsMarshal.SetCount(list, num);
		CollectionsMarshal.AsSpan(list)[0] = BarcodeFormat.QR_CODE;
		decodingOptions.PossibleFormats = list;
		decodingOptions.TryHarder = true;
		decodingOptions.TryInverted = true;
		barcodeReaderGeneric.Options = decodingOptions;
		BarcodeReaderGeneric reader = barcodeReaderGeneric;
		foreach (Rectangle screenBound in GetScreenBounds())
		{
			using Bitmap bitmap = Capture(screenBound);
			if (bitmap != null)
			{
				string text = Decode(reader, bitmap);
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text.Trim();
				}
			}
		}
		return null;
	}

	public static string? ScanRegion(System.Windows.Rect region)
	{
		using Bitmap bitmap = Capture(new Rectangle((int)Math.Round(region.X), (int)Math.Round(region.Y), (int)Math.Round(region.Width), (int)Math.Round(region.Height)));
		if (bitmap == null)
		{
			return null;
		}
		BarcodeReaderGeneric barcodeReaderGeneric = new BarcodeReaderGeneric
		{
			AutoRotate = true
		};
		DecodingOptions decodingOptions = new DecodingOptions();
		int num = 1;
		List<BarcodeFormat> list = new List<BarcodeFormat>(num);
		CollectionsMarshal.SetCount(list, num);
		CollectionsMarshal.AsSpan(list)[0] = BarcodeFormat.QR_CODE;
		decodingOptions.PossibleFormats = list;
		decodingOptions.TryHarder = true;
		decodingOptions.TryInverted = true;
		barcodeReaderGeneric.Options = decodingOptions;
		return Decode(barcodeReaderGeneric, bitmap)?.Trim();
	}

	private static string? Decode(BarcodeReaderGeneric reader, Bitmap bitmap)
	{
		BitmapData bitmapData = bitmap.LockBits(new Rectangle(System.Drawing.Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		try
		{
			int num = bitmapData.Stride * bitmapData.Height;
			byte[] array = new byte[num];
			Marshal.Copy(bitmapData.Scan0, array, 0, num);
			RGBLuminanceSource luminanceSource = new RGBLuminanceSource(array, bitmap.Width, bitmap.Height, RGBLuminanceSource.BitmapFormat.BGRA32);
			return reader.Decode(luminanceSource)?.Text;
		}
		catch (Exception)
		{
			return null;
		}
		finally
		{
			bitmap.UnlockBits(bitmapData);
		}
	}

	private static Bitmap? Capture(Rectangle bounds)
	{
		if (bounds.Width <= 0 || bounds.Height <= 0)
		{
			return null;
		}
		try
		{
			Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(bounds.Location, System.Drawing.Point.Empty, bounds.Size);
			}
			return bitmap;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static List<Rectangle> GetScreenBounds()
	{
		List<Rectangle> screens = new List<Rectangle>();
		EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(nint _, nint _, ref Rect rect, nint _)
		{
			screens.Add(Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom));
			return true;
		}, IntPtr.Zero);
		if (screens.Count == 0)
		{
			screens.Add(new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79)));
		}
		return screens;
	}

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorEnumProc callback, nint data);

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);
}
