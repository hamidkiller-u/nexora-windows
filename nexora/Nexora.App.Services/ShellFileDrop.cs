using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Nexora.App.Services;

// WPF OLE drag/drop cannot cross the standard-user/admin boundary. The shell's
// WM_DROPFILES fallback can, once WPF has finished registering its drop targets.
public sealed class ShellFileDrop
{
    private readonly Window _window;
    private readonly Action<IReadOnlyList<string>> _receive;
    private HwndSource? _source;
    private IntPtr _handle;
    public ShellFileDrop(Window window, Action<IReadOnlyList<string>> receive)
    {
        _window = window; _receive = receive;
        window.SourceInitialized += (_, _) => Attach();
        window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Enable));
        window.Activated += (_, _) => Enable();
        window.Closed += (_, _) => { if (_handle != IntPtr.Zero) DragAcceptFiles(_handle, false); _source?.RemoveHook(Message); };
        if (new WindowInteropHelper(window).Handle != IntPtr.Zero) Attach();
    }
    private void Attach()
    {
        if (_source != null) return;
        _handle = new WindowInteropHelper(_window).Handle;
        _source = HwndSource.FromHwnd(_handle); _source?.AddHook(Message);
        Enable();
    }
    private void Enable()
    {
        if (_handle == IntPtr.Zero) return;
        foreach (uint message in new uint[] { 0x0233, 0x0049, 0x004A })
            ChangeWindowMessageFilterEx(_handle, message, 1, IntPtr.Zero);
        DragAcceptFiles(_handle, true);
    }
    private IntPtr Message(IntPtr hwnd, int message, IntPtr data, IntPtr extra, ref bool handled)
    {
        if (message != 0x0233) return IntPtr.Zero;
        handled = true;
        var paths = new List<string>();
        try
        {
            uint count = DragQueryFile(data, uint.MaxValue, null, 0);
            for (uint i = 0; i < Math.Min(count, 256); i++)
            {
                uint length = DragQueryFile(data, i, null, 0);
                if (length is 0 or > 32767) continue;
                var path = new StringBuilder((int)length + 1);
                if (DragQueryFile(data, i, path, length + 1) > 0) paths.Add(path.ToString());
            }
        }
        finally { DragFinish(data); }
        // Return from the shell message before changing the WPF visual tree.
        _window.Dispatcher.BeginInvoke(new Action(() => _receive(paths)));
        return IntPtr.Zero;
    }
    [DllImport("user32.dll")] private static extern bool ChangeWindowMessageFilterEx(IntPtr window, uint message, uint action, IntPtr filter);
    [DllImport("shell32.dll")] private static extern void DragAcceptFiles(IntPtr window, bool accept);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint DragQueryFile(IntPtr drop, uint index, StringBuilder? file, uint size);
    [DllImport("shell32.dll")] private static extern void DragFinish(IntPtr drop);
}
