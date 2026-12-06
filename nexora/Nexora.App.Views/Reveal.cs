using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nexora.App.Views;

public static class Reveal
{
	private static readonly Duration Length = new Duration(TimeSpan.FromMilliseconds(190L));

	public static readonly DependencyProperty IsOpenProperty = DependencyProperty.RegisterAttached("IsOpen", typeof(bool), typeof(Reveal), new PropertyMetadata(false, OnIsOpenChanged));

	public static void SetIsOpen(DependencyObject element, bool value)
	{
		ArgumentNullException.ThrowIfNull(element, "element");
		element.SetValue(IsOpenProperty, value);
	}

	public static bool GetIsOpen(DependencyObject element)
	{
		ArgumentNullException.ThrowIfNull(element, "element");
		return (bool)element.GetValue(IsOpenProperty);
	}

	private static void OnIsOpenChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
	{
		if (target is FrameworkElement frameworkElement)
		{
			TranslateTransform translateTransform = frameworkElement.RenderTransform as TranslateTransform;
			if (translateTransform == null)
			{
				translateTransform = (TranslateTransform)(frameworkElement.RenderTransform = new TranslateTransform());
			}
			object newValue = e.NewValue;
			if (newValue is bool && (bool)newValue)
			{
				Open(frameworkElement, translateTransform);
			}
			else
			{
				Close(frameworkElement, translateTransform);
			}
		}
	}

	private static double WantedHeight(FrameworkElement panel)
	{
		double actualWidth = panel.ActualWidth;
		if (actualWidth <= 0.0 && panel.Parent is FrameworkElement frameworkElement)
		{
			actualWidth = frameworkElement.ActualWidth;
		}
		if (actualWidth <= 0.0 || double.IsNaN(actualWidth))
		{
			return 0.0;
		}
		panel.Measure(new Size(actualWidth, double.PositiveInfinity));
		double height = panel.DesiredSize.Height;
		if (!double.IsNaN(height) && !double.IsInfinity(height) && !(height <= 0.0))
		{
			return height;
		}
		return 0.0;
	}

	private static void Open(FrameworkElement panel, TranslateTransform slide)
	{
		panel.Visibility = Visibility.Visible;
		double num = WantedHeight(panel);
		if (num > 0.0)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, num, Length)
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				if (GetIsOpen(panel))
				{
					panel.BeginAnimation(FrameworkElement.HeightProperty, null);
					panel.Height = double.NaN;
				}
			};
			panel.BeginAnimation(FrameworkElement.HeightProperty, doubleAnimation);
		}
		else
		{
			panel.BeginAnimation(FrameworkElement.HeightProperty, null);
			panel.Height = double.NaN;
		}
		panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, Length)
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
		slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-7.0, 0.0, Length)
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
	}

	private static void Close(FrameworkElement panel, TranslateTransform slide)
	{
		double actualHeight = panel.ActualHeight;
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, Length)
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseIn
			}
		};
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			if (!GetIsOpen(panel))
			{
				panel.Visibility = Visibility.Collapsed;
				panel.BeginAnimation(FrameworkElement.HeightProperty, null);
				panel.Height = double.NaN;
			}
		};
		if (actualHeight > 0.0)
		{
			panel.BeginAnimation(FrameworkElement.HeightProperty, new DoubleAnimation(actualHeight, 0.0, Length)
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseIn
				}
			});
		}
		panel.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, -7.0, Length)
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseIn
			}
		});
	}
}
