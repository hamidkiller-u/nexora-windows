using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Input;
using Nexora.App.ViewModels;

namespace Nexora.App;

public partial class MainWindow
{
    private System.Windows.Interop.HwndSource? _fileDropSource;
    protected override void OnSourceInitialized(System.EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        _fileDropSource = System.Windows.Interop.HwndSource.FromHwnd(handle);
        _fileDropSource?.AddHook(FileDropMessage);
        foreach (uint message in new uint[] { 0x0233, 0x0049, 0x004A })
            ChangeWindowMessageFilterEx(handle, message, 1, System.IntPtr.Zero);
        DragAcceptFiles(handle, true);
        Closed += (_, _) => { DragAcceptFiles(handle, false); _fileDropSource?.RemoveHook(FileDropMessage); };
    }
    private System.IntPtr FileDropMessage(System.IntPtr hwnd, int message, System.IntPtr data, System.IntPtr extra, ref bool handled)
    {
        if (message != 0x0233) return System.IntPtr.Zero;
        handled = true;
        var paths = new System.Collections.Generic.List<string>();
        try
        {
            uint count = DragQueryFile(data, uint.MaxValue, null, 0);
            for (uint i = 0; i < count && i < 256; i++)
            {
                uint length = DragQueryFile(data, i, null, 0);
                if (length == 0 || length > 32767) continue;
                var path = new System.Text.StringBuilder((int)length + 1);
                if (DragQueryFile(data, i, path, length + 1) > 0) paths.Add(path.ToString());
            }
        }
        finally { DragFinish(data); }
        _ = ImportFilePathsAsync(paths);
        return System.IntPtr.Zero;
    }
    private readonly System.Threading.SemaphoreSlim _fileImportGate = new(1, 1);
    private async System.Threading.Tasks.Task ImportFilePathsAsync(System.Collections.Generic.IEnumerable<string> paths)
    {
        if (DataContext is not DashboardViewModel vm) return;
        await _fileImportGate.WaitAsync();
        try { foreach (var path in paths) await vm.ImportDroppedFileAsync(path); }
        finally { _fileImportGate.Release(); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilterEx(System.IntPtr window, uint message, uint action, System.IntPtr filter);
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void DragAcceptFiles(System.IntPtr window, bool accept);
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern uint DragQueryFile(System.IntPtr drop, uint index, System.Text.StringBuilder? file, uint size);
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void DragFinish(System.IntPtr drop);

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
