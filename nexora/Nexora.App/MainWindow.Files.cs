using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Input;
using Nexora.App.ViewModels;

namespace Nexora.App;

public partial class MainWindow
{
    private bool _settingPingSelection;
    private void OnPingSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settingPingSelection || DataContext is not DashboardViewModel vm) return;
        var rows = ServerList.SelectedItems.Cast<ServerRowViewModel>().ToArray();
        vm.SetPingSelection(rows.Length > 1 || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0
            ? rows : System.Array.Empty<ServerRowViewModel>());
    }
    private void OnSelectTopForPing(object sender, RoutedEventArgs e)
    {
        string digits = string.Concat(PingCountInput.Text.Select(c => char.IsDigit(c) ? ((int)char.GetNumericValue(c)).ToString(System.Globalization.CultureInfo.InvariantCulture) : c.ToString()));
        if (DataContext is not DashboardViewModel vm || !int.TryParse(digits, out int count) || count < 1) return;
        _settingPingSelection = true;
        try {
            ServerList.SelectedItems.Clear();
            foreach (var row in vm.ServerView.Cast<ServerRowViewModel>().Where(r => r.IsLocation).Take(count)) ServerList.SelectedItems.Add(row);
            vm.SetPingSelection(ServerList.SelectedItems.Cast<ServerRowViewModel>());
        } finally { _settingPingSelection = false; }
    }
    private void OnClearPingSelection(object sender, RoutedEventArgs e)
    {
        ServerList.UnselectAll();
        if (DataContext is DashboardViewModel vm) vm.SetPingSelection(System.Array.Empty<ServerRowViewModel>());
    }

	private void OnFileDragOver(object sender, DragEventArgs e)
	{
		if (!e.Data.GetDataPresent(DataFormats.FileDrop))
		{
			return;
		}
		e.Effects = DragDropEffects.Copy;
		e.Handled = true;
	}

	private async void OnFileDrop(object sender, DragEventArgs e)
	{
		if (!e.Data.GetDataPresent(DataFormats.FileDrop) || !(e.Data.GetData(DataFormats.FileDrop) is string[] paths))
		{
			return;
		}
		e.Handled = true;
		if (!(DataContext is DashboardViewModel viewModel))
		{
			return;
		}
		foreach (string path in paths)
		{
			await viewModel.ImportDroppedFileAsync(path);
		}
	}

	private void OnServerRowClicked(object sender, MouseButtonEventArgs e)
	{
		if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0 || ServerList.SelectedItems.Count > 1 || _carrying != null || _dragging != null)
		{
			return;
		}
		ServerRowViewModel? row = RowUnder(e.OriginalSource as DependencyObject);
		if (row == null || !(DataContext is DashboardViewModel viewModel))
		{
			return;
		}
		viewModel.SelectedServer = row;
	}
}
