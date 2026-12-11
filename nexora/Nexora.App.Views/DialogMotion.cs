using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nexora.App.Views;

public static class DialogMotion
{
	private static readonly Duration Length = new Duration(TimeSpan.FromMilliseconds(140L));

	public static void Flip(FrameworkElement element)
	{
		ArgumentNullException.ThrowIfNull(element, "element");
		TranslateTransform translateTransform = (TranslateTransform)(element.RenderTransform = new TranslateTransform());
		element.RenderTransformOrigin = new Point(0.5, 0.5);
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromPercent(0.0)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(-9.0, KeyTime.FromPercent(0.45))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseIn
			}
		});
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(9.0, KeyTime.FromPercent(0.55)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromPercent(1.0))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
		doubleAnimationUsingKeyFrames.Duration = new Duration(TimeSpan.FromMilliseconds(320L));
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames2 = new DoubleAnimationUsingKeyFrames();
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromPercent(0.0)));
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromPercent(0.45)));
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromPercent(0.55)));
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0)));
		doubleAnimationUsingKeyFrames2.Duration = new Duration(TimeSpan.FromMilliseconds(320L));
		translateTransform.BeginAnimation(TranslateTransform.YProperty, doubleAnimationUsingKeyFrames);
		element.BeginAnimation(UIElement.OpacityProperty, doubleAnimationUsingKeyFrames2);
	}

	public static void Close(FrameworkElement root, Action finish)
	{
		ArgumentNullException.ThrowIfNull(root, "root");
		ArgumentNullException.ThrowIfNull(finish, "finish");
		// Style transforms can be shared and frozen, especially before the first render.
		if (root.RenderTransform.IsFrozen)
			root.RenderTransform = root.RenderTransform.Clone();
		if (!(root.RenderTransform is TransformGroup transformGroup) || transformGroup.Children.Count == 0 || !(transformGroup.Children[0] is ScaleTransform value))
		{
			finish();
			return;
		}
		Storyboard storyboard = new Storyboard();
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, Length);
		Storyboard.SetTarget(doubleAnimation, root);
		Storyboard.SetTargetProperty(doubleAnimation, new PropertyPath(UIElement.OpacityProperty));
		storyboard.Children.Add(doubleAnimation);
		DependencyProperty[] array = new DependencyProperty[2]
		{
			ScaleTransform.ScaleXProperty,
			ScaleTransform.ScaleYProperty
		};
		foreach (DependencyProperty parameter in array)
		{
			DoubleAnimation doubleAnimation2 = new DoubleAnimation(1.0, 0.97, Length)
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseIn
				}
			};
			Storyboard.SetTarget(doubleAnimation2, value);
			Storyboard.SetTargetProperty(doubleAnimation2, new PropertyPath(parameter));
			storyboard.Children.Add(doubleAnimation2);
		}
		bool done = false;
		storyboard.Completed += (object? _, EventArgs _) =>
		{
			if (!done)
			{
				done = true;
				finish();
			}
		};
		root.IsHitTestVisible = false;
		storyboard.Begin();
	}
}
