using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Nexora.App.Localization;

namespace Nexora.App.Views;

public partial class RegionSelectWindow : Window, IComponentConnector
{
	private Point _origin;

	private bool _dragging;

	private bool _finished;

	public Rect? SelectedRegion { get; private set; }

	public RegionSelectWindow()
	{
		InitializeComponent();
		Left = SystemParameters.VirtualScreenLeft;
		Top = SystemParameters.VirtualScreenTop;
		Width = SystemParameters.VirtualScreenWidth;
		Height = SystemParameters.VirtualScreenHeight;
		HintTitle.Text = Strings.Get("Scan.Title");
		HintBody.Text = Strings.Get("Scan.Body");
		Loaded += (object _, RoutedEventArgs _) =>
		{
			LayoutShades(new Rect(0.0, 0.0, 0.0, 0.0));
			PlaceHint();
			Focus();
		};
	}

	protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
	{
		base.OnMouseLeftButtonDown(e);
		_origin = e.GetPosition(Surface);
		_dragging = true;
		Selection.Visibility = Visibility.Visible;
		Hint.Visibility = Visibility.Collapsed;
		Canvas.SetLeft(Selection, _origin.X);
		Canvas.SetTop(Selection, _origin.Y);
		Selection.Width = 0.0;
		Selection.Height = 0.0;
		CaptureMouse();
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_dragging)
		{
			Point position = e.GetPosition(Surface);
			Rect rect = new Rect(_origin, position);
			Canvas.SetLeft(Selection, rect.X);
			Canvas.SetTop(Selection, rect.Y);
			Selection.Width = rect.Width;
			Selection.Height = rect.Height;
			LayoutShades(rect);
		}
	}

	protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
	{
		base.OnMouseLeftButtonUp(e);
		if (_dragging)
		{
			_dragging = false;
			ReleaseMouseCapture();
			Point position = e.GetPosition(Surface);
			Rect rect = new Rect(_origin, position);
			if (rect.Width < 24.0 || rect.Height < 24.0)
			{
				Finish(accepted: false);
				return;
			}
			DpiScale dpi = VisualTreeHelper.GetDpi(this);
			SelectedRegion = new Rect((Left + rect.X) * dpi.DpiScaleX, (Top + rect.Y) * dpi.DpiScaleY, rect.Width * dpi.DpiScaleX, rect.Height * dpi.DpiScaleY);
			Finish(accepted: true);
		}
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Finish(accepted: false);
		}
	}

	private void Finish(bool accepted)
	{
		if (!_finished)
		{
			_finished = true;
			try
			{
				DialogResult = accepted;
			}
			catch (InvalidOperationException)
			{
			}
			Close();
		}
	}

	private void LayoutShades(Rect rect)
	{
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		Place(ShadeTop, 0.0, 0.0, actualWidth, rect.Y);
		Place(ShadeBottom, 0.0, rect.Bottom, actualWidth, Math.Max(actualHeight - rect.Bottom, 0.0));
		Place(ShadeLeft, 0.0, rect.Y, rect.X, rect.Height);
		Place(ShadeRight, rect.Right, rect.Y, Math.Max(actualWidth - rect.Right, 0.0), rect.Height);
	}

	private static void Place(Rectangle target, double x, double y, double w, double h)
	{
		Canvas.SetLeft(target, x);
		Canvas.SetTop(target, y);
		target.Width = Math.Max(w, 0.0);
		target.Height = Math.Max(h, 0.0);
	}

	private void PlaceHint()
	{
		Hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Canvas.SetLeft(Hint, (ActualWidth - Hint.DesiredSize.Width) / 2.0);
		Canvas.SetTop(Hint, (ActualHeight - Hint.DesiredSize.Height) / 2.0);
	}
}
