using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class RestartQuestionWindow : Window, IComponentConnector
{
	private bool _finished;

	public bool RestartNow { get; private set; }

	public RestartQuestionWindow()
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
	}

	private void OnNowClicked(object sender, RoutedEventArgs e)
	{
		RestartNow = true;
		Finish();
	}

	private void OnLaterClicked(object sender, RoutedEventArgs e)
	{
		Finish();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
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
