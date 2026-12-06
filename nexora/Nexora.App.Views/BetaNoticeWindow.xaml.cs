using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class BetaNoticeWindow : Window, IComponentConnector
{
	public const string ContactUrl = "https://t.me/hamiddrz";

	public BetaNoticeWindow()
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
	}

	private void OnContactClicked(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://t.me/hamiddrz")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex) when ((ex is Win32Exception || ex is InvalidOperationException) ? true : false)
		{
		}
	}

	private void OnCloseClicked(object sender, RoutedEventArgs e)
	{
		Close();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		Key key = e.Key;
		if ((key == Key.Return || key == Key.Escape) ? true : false)
		{
			e.Handled = true;
			Close();
		}
	}
}
