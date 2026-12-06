using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class LanguageWindow : Window, IComponentConnector
{
	public AppLanguage SelectedLanguage { get; private set; }

	public LanguageWindow()
	{
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
	}

	private void OnEnglishClicked(object sender, RoutedEventArgs e)
	{
		Choose(AppLanguage.English);
	}

	private void OnPersianClicked(object sender, RoutedEventArgs e)
	{
		Choose(AppLanguage.Persian);
	}

	private void OnClose(object sender, RoutedEventArgs e)
	{
		Close();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Close();
		}
	}

	private void OnDrag(object sender, MouseButtonEventArgs e)
	{
		if (e.ChangedButton == MouseButton.Left)
		{
			DragMove();
		}
	}

	private void Choose(AppLanguage language)
	{
		SelectedLanguage = language;
		Close();
	}
}
