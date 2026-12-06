using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class ThemeConfirmWindow : Window, IComponentConnector
{
	private bool _finished;

	public ThemeAnswer Answer { get; private set; }

	public bool ApplyShapes => ShapesToo.IsChecked == true;

	public event EventHandler<bool>? ScopeChanged;

	public ThemeConfirmWindow(string themeName, bool shapesToo)
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		ThemeName.Text = themeName;
		ShapesToo.IsChecked = shapesToo;
	}

	private void OnScopeChanged(object sender, RoutedEventArgs e)
	{
		if (IsLoaded)
		{
			ScopeChanged?.Invoke(this, ApplyShapes);
		}
	}

	private void OnApplyClicked(object sender, RoutedEventArgs e)
	{
		Answer = ThemeAnswer.Apply;
		Finish();
	}

	private void OnRevertClicked(object sender, RoutedEventArgs e)
	{
		Answer = ThemeAnswer.Revert;
		Finish();
	}

	private void OnLaterClicked(object sender, RoutedEventArgs e)
	{
		Answer = ThemeAnswer.KeepLooking;
		Finish();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Answer = ThemeAnswer.Revert;
			Finish();
		}
	}

	private void Finish()
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		DialogMotion.Close(Root, () =>
		{
			try
			{
				DialogResult = true;
			}
			catch (InvalidOperationException)
			{
			}
			Close();
		});
	}
}
