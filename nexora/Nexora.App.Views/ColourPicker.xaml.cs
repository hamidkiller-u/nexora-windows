using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Nexora.App.Localization;

namespace Nexora.App.Views;

public partial class ColourPicker : UserControl, IComponentConnector
{
	private double _hue;

	private double _saturation;

	private double _value = 1.0;

	private bool _updating;

	public Color SelectedColour => FromHsv(_hue, _saturation, _value);

	public event EventHandler<Color>? ColourChanged;

	public event EventHandler? ColourAccepted;

	public event EventHandler? ColourAbandoned;

	public ColourPicker()
	{
		InitializeComponent();
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Redraw();
		};
		SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			Redraw();
		};
	}

	public void ShowPending(bool pending)
	{
		ApplyColourButton.IsEnabled = pending;
		CancelColourButton.IsEnabled = pending;
		PendingNote.Visibility = ((!pending) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void OnApplyClicked(object sender, RoutedEventArgs e)
	{
		ColourAccepted?.Invoke(this, EventArgs.Empty);
	}

	private void OnCancelClicked(object sender, RoutedEventArgs e)
	{
		ColourAbandoned?.Invoke(this, EventArgs.Empty);
	}

	public void SetColour(string? hex)
	{
		Color? color = AppTheme.ParseOrNull(hex);
		if (!color.HasValue)
		{
			return;
		}
		_updating = true;
		try
		{
			(_hue, _saturation, _value) = ToHsv(color.Value);
			Redraw();
		}
		finally
		{
			_updating = false;
		}
	}

	private void OnFieldPressed(object sender, MouseButtonEventArgs e)
	{
		Field.CaptureMouse();
		PickFromField(e.GetPosition(Field));
	}

	private void OnFieldMoved(object sender, MouseEventArgs e)
	{
		if (Field.IsMouseCaptured)
		{
			PickFromField(e.GetPosition(Field));
		}
	}

	private void OnFieldReleased(object sender, MouseButtonEventArgs e)
	{
		Field.ReleaseMouseCapture();
	}

	private void PickFromField(Point point)
	{
		if (!(Field.ActualWidth <= 0.0) && !(Field.ActualHeight <= 0.0))
		{
			_saturation = Math.Clamp(point.X / Field.ActualWidth, 0.0, 1.0);
			_value = 1.0 - Math.Clamp(point.Y / Field.ActualHeight, 0.0, 1.0);
			Redraw();
			Raise();
		}
	}

	private void OnHuePressed(object sender, MouseButtonEventArgs e)
	{
		HueBar.CaptureMouse();
		PickFromHue(e.GetPosition(HueBar));
	}

	private void OnHueMoved(object sender, MouseEventArgs e)
	{
		if (HueBar.IsMouseCaptured)
		{
			PickFromHue(e.GetPosition(HueBar));
		}
	}

	private void OnHueReleased(object sender, MouseButtonEventArgs e)
	{
		HueBar.ReleaseMouseCapture();
	}

	private void PickFromHue(Point point)
	{
		if (!(HueBar.ActualHeight <= 0.0))
		{
			_hue = Math.Clamp(point.Y / HueBar.ActualHeight, 0.0, 1.0) * 360.0;
			Redraw();
			Raise();
		}
	}

	private void OnHexKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			CommitHex();
		}
	}

	private void OnHexCommitted(object sender, RoutedEventArgs e)
	{
		CommitHex();
	}

	private void CommitHex()
	{
		Color? color = AppTheme.ParseOrNull(HexBox.Text);
		if (!color.HasValue)
		{
			Redraw();
			return;
		}
		(_hue, _saturation, _value) = ToHsv(color.Value);
		Redraw();
		Raise();
	}

	private void Raise()
	{
		if (!_updating)
		{
			ColourChanged?.Invoke(this, SelectedColour);
		}
	}

	private void Redraw()
	{
		Color color = FromHsv(_hue, 1.0, 1.0);
		HueLayer.Fill = new SolidColorBrush(color);
		Color selectedColour = SelectedColour;
		Preview.Background = new SolidColorBrush(selectedColour);
		HexBox.Text = $"#{selectedColour.R:X2}{selectedColour.G:X2}{selectedColour.B:X2}";
		if (Field.ActualWidth > 0.0 && Field.ActualHeight > 0.0)
		{
			Canvas.SetLeft(FieldMarker, _saturation * Field.ActualWidth - 7.0);
			Canvas.SetTop(FieldMarker, (1.0 - _value) * Field.ActualHeight - 7.0);
		}
		if (HueBar.ActualHeight > 0.0)
		{
			Canvas.SetTop(HueCursor, _hue / 360.0 * HueBar.ActualHeight - 2.0);
		}
	}

	private static Color FromHsv(double hue, double saturation, double value)
	{
		double num = value * saturation;
		double num2 = num * (1.0 - Math.Abs(hue / 60.0 % 2.0 - 1.0));
		double num3 = value - num;
		var (num4, num5, num6) = ((hue < 60.0) ? (num, num2, 0.0) : ((hue < 120.0) ? (num2, num, 0.0) : ((hue < 180.0) ? (0.0, num, num2) : ((hue < 240.0) ? (0.0, num2, num) : ((!(hue < 300.0)) ? (num, 0.0, num2) : (num2, 0.0, num))))));
		return Color.FromRgb((byte)Math.Round((num4 + num3) * 255.0), (byte)Math.Round((num5 + num3) * 255.0), (byte)Math.Round((num6 + num3) * 255.0));
	}

	private static (double Hue, double Saturation, double Value) ToHsv(Color colour)
	{
		double num = (double)(int)colour.R / 255.0;
		double num2 = (double)(int)colour.G / 255.0;
		double num3 = (double)(int)colour.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		double num7;
		if (num6 < 1E-05)
		{
			num7 = 0.0;
		}
		else if (Math.Abs(num4 - num) < 1E-05)
		{
			num7 = 60.0 * ((num2 - num3) / num6 % 6.0);
		}
		else
		{
			num7 = ((!(Math.Abs(num4 - num2) < 1E-05)) ? (60.0 * ((num - num2) / num6 + 4.0)) : (60.0 * ((num3 - num) / num6 + 2.0)));
		}
		if (num7 < 0.0)
		{
			num7 += 360.0;
		}
		return (Hue: num7, Saturation: (num4 <= 0.0) ? 0.0 : (num6 / num4), Value: num4);
	}

	public static string ToHex(Color colour)
	{
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(1, 3, invariantCulture);
		handler.AppendLiteral("#");
		handler.AppendFormatted(colour.R, "X2");
		handler.AppendFormatted(colour.G, "X2");
		handler.AppendFormatted(colour.B, "X2");
		return string.Create(invariantCulture, ref handler);
	}
}
