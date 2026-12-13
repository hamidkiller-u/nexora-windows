using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class ConfirmWindow : Window, IComponentConnector
{
	private bool _finished;

	public bool Confirmed { get; private set; }

	public bool DoNotAskAgain => DoNotAsk.IsChecked == true;

	public ConfirmWindow(string titleKey, string bodyKey, string yesKey, string noKey, bool allowDoNotAskAgain = true)
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		TitleText.Text = Strings.Get(titleKey);
		BodyText.Text = Strings.Get(bodyKey);
		YesButton.Content = Strings.Get(yesKey);
		NoButton.Content = Strings.Get(noKey);
        DoNotAsk.Visibility = allowDoNotAskAgain ? Visibility.Visible : Visibility.Collapsed;
	}

	private void OnYesClicked(object sender, RoutedEventArgs e)
	{
		Confirmed = true;
		Finish();
	}

	private void OnNoClicked(object sender, RoutedEventArgs e)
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
