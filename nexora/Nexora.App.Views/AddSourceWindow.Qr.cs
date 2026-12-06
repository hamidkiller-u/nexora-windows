using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Nexora.App.Views;

public partial class AddSourceWindow
{
	private void OnRootDrag(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState == MouseButtonState.Pressed && (e.OriginalSource is System.Windows.Controls.TextBlock || e.OriginalSource is System.Windows.Controls.Border))
		{
			DragMove();
		}
	}

	private void OnQrGripDrag(object sender, DragDeltaEventArgs e)
	{
		double size = Math.Clamp(QrImage.Width + e.HorizontalChange, 120.0, 480.0);
		QrImage.Width = size;
		QrImage.Height = size;
	}
}
