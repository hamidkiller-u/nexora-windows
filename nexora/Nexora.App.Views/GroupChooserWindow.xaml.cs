using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class GroupChooserWindow : Window, IComponentConnector
{
	private readonly List<SubscriptionSource> _groups;

	private bool _finishing;

	public string? SelectedGroupId { get; private set; }

	public string NewGroupName { get; private set; } = string.Empty;

	public GroupChooserWindow(string configuration, IReadOnlyList<SubscriptionSource> sources)
	{
		ArgumentNullException.ThrowIfNull(sources, "sources");
		InitializeComponent();
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		_groups = sources.Where((SubscriptionSource s) => s.Kind == SubscriptionKind.Manual).ToList();
		GroupBox.ItemsSource = _groups;
		Preview.Text = Summarise(configuration);
		if (_groups.Count > 0)
		{
			GroupBox.SelectedIndex = 0;
			ExistingChoice.IsChecked = true;
		}
		else
		{
			ExistingChoice.IsEnabled = false;
			ExistingChoice.Opacity = 0.45;
			GroupBox.Visibility = Visibility.Collapsed;
			NoGroups.Visibility = Visibility.Visible;
			NewChoice.IsChecked = true;
			if (sources.Any((SubscriptionSource x) => x.Kind == SubscriptionKind.Url))
			{
				SubscriptionNote.Visibility = Visibility.Visible;
			}
		}
		NewNameBox.Text = NextGroupName(sources);
		Loaded += (object _, RoutedEventArgs _) =>
		{
			if (NewChoice.IsChecked == true)
			{
				NewNameBox.Focus();
				NewNameBox.SelectAll();
			}
		};
	}

	private void OnAddClicked(object sender, RoutedEventArgs e)
	{
		if (ExistingChoice.IsChecked == true)
		{
			if (!(GroupBox.SelectedItem is SubscriptionSource subscriptionSource))
			{
				Show(Strings.Get("Group.NoGroups"));
				return;
			}
			SelectedGroupId = subscriptionSource.Id;
			NewGroupName = subscriptionSource.Name;
		}
		else
		{
			string text = NewNameBox.Text.Trim();
			if (text.Length == 0)
			{
				Show(Strings.Get("Custom.PresetNeedsName"));
				return;
			}
			SelectedGroupId = null;
			NewGroupName = text;
		}
		Finish(accepted: true);
	}

	private void OnCancelClicked(object sender, RoutedEventArgs e)
	{
		Finish(accepted: false);
	}

	private void Show(string message)
	{
		Message.Text = message;
		Message.Visibility = Visibility.Visible;
	}

	private static string Summarise(string configuration)
	{
		string text = (configuration ?? string.Empty).Trim();
		int num = text.IndexOf('#', StringComparison.Ordinal);
		if (num >= 0 && num < text.Length - 1)
		{
			return Uri.UnescapeDataString(text.Substring(num + 1));
		}
		int num2 = text.IndexOf("://", StringComparison.Ordinal);
		if (num2 <= 0)
		{
			return "…";
		}
		return text.Substring(0, num2).ToUpperInvariant();
	}

	private static string NextGroupName(IReadOnlyList<SubscriptionSource> sources)
	{
		string prefix = Strings.Get("Group.DefaultName");
		int num = 0;
		foreach (SubscriptionSource source in sources)
		{
			if (source.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(source.Name.Substring(prefix.Length).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				num = Math.Max(num, result);
			}
		}
		if (num != 0 || sources.Any((SubscriptionSource s) => string.Equals(s.Name, prefix, StringComparison.OrdinalIgnoreCase)))
		{
			return $"{prefix} {num + 1}";
		}
		return prefix;
	}

	private void Finish(bool accepted)
	{
		if (_finishing)
		{
			return;
		}
		_finishing = true;
		DialogMotion.Close(Root, () =>
		{
			try
			{
				DialogResult = accepted;
			}
			catch (InvalidOperationException)
			{
			}
			Close();
		});
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Finish(accepted: false);
		}
	}
}
