using System.Windows;
using System.Windows.Input;
using Nexora.App.ViewModels;

namespace Nexora.App;

public partial class MainWindow
{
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
		if (_carrying != null || _dragging != null)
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
