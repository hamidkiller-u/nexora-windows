using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class CloseQuestionWindow : Window, IComponentConnector
{
	private bool _finished;

	public CloseBehaviour Choice { get; private set; } = CloseBehaviour.MinimiseToTray;

	public bool Remember => RememberBox.IsChecked == true;

	public CloseQuestionWindow()
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
	}

	private void OnTrayClicked(object sender, RoutedEventArgs e)
	{
		Finish(CloseBehaviour.MinimiseToTray);
	}

	private void OnQuitClicked(object sender, RoutedEventArgs e)
	{
		Finish(CloseBehaviour.Quit);
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Cancel();
		}
	}

	private void Cancel()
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

	private void Finish(CloseBehaviour choice)
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		Choice = choice;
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
