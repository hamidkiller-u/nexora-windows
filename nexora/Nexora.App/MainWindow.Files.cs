using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Input;
using Nexora.App.ViewModels;

namespace Nexora.App;

public partial class MainWindow
{
    private readonly System.Threading.SemaphoreSlim _fileImportGate = new(1, 1);
    private async System.Threading.Tasks.Task ImportFilePathsAsync(System.Collections.Generic.IEnumerable<string> paths)
    {
        if (DataContext is not DashboardViewModel vm) return;
        await _fileImportGate.WaitAsync();
        try { foreach (var path in paths) await vm.ImportDroppedFileAsync(path); }
        finally { _fileImportGate.Release(); }
    }
    private void OnPingSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not DashboardViewModel vm) return;
        var rows = ServerList.SelectedItems.Cast<ServerRowViewModel>().ToArray();
        vm.SetPingSelection(rows.Length > 1 || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0
            ? rows : System.Array.Empty<ServerRowViewModel>());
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
		await ImportFilePathsAsync(paths);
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
