using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace Nexora.App.Views;

public static class QrCode
{
	public static ImageSource? Render(string text, int pixelsPerModule = 8)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		try
		{
			using QRCodeGenerator qRCodeGenerator = new QRCodeGenerator();
			using QRCodeData data = qRCodeGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
			using PngByteQRCode pngByteQRCode = new PngByteQRCode(data);
			byte[] graphic = pngByteQRCode.GetGraphic(pixelsPerModule);
			BitmapImage bitmapImage = new BitmapImage();
			using MemoryStream streamSource = new MemoryStream(graphic);
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.StreamSource = streamSource;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch (Exception)
		{
			return null;
		}
	}
}
