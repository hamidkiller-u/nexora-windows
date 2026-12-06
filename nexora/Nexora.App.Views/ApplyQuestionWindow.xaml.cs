using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class ApplyQuestionWindow : Window, IComponentConnector
{
	private bool _finished;

	public bool ReconnectNow { get; private set; }

	public ApplyQuestionWindow(string titleKey, string bodyKey)
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		TitleText.Text = Strings.Get(titleKey);
		BodyText.Text = Strings.Get(bodyKey);
		NowButton.Content = Strings.Get("Apply.Yes");
		LaterButton.Content = Strings.Get("Apply.No");
		if (bodyKey == "Theme.Finish")
		{
			NowButton.Content = Strings.Get("Theme.FinishGo");
			LaterButton.Visibility = Visibility.Collapsed;
		}
	}

	private void OnNowClicked(object sender, RoutedEventArgs e)
	{
		ReconnectNow = true;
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
