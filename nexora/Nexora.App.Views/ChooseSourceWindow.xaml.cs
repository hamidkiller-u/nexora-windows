using System.Collections.Generic;
using System.Windows;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class ChooseSourceWindow : Window, IComponentConnector, IStyleConnector
{
	public sealed record Choice(string? Id, string Name, string Detail);

	public string? ChosenId { get; private set; }

	public bool Confirmed { get; private set; }

	public ChooseSourceWindow(IReadOnlyList<Choice> choices, string titleKey = "Best.Title", string bodyKey = "Best.Body")
	{
		InitializeComponent();
        FlowDirection = Strings.Current.Language == AppLanguage.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Heading.Text = Strings.Get(titleKey); Description.Text = Strings.Get(bodyKey);
		Choices.ItemsSource = choices;
	}

	private void OnChosen(object sender, RoutedEventArgs e)
	{
		ChosenId = (sender as FrameworkElement)?.Tag as string;
		Confirmed = true;
		Close();
	}

	private void OnCancel(object sender, RoutedEventArgs e)
	{
		Confirmed = false;
		Close();
	}
}
