using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nexora.App.Localization;
using Nexora.Core.Abstractions;

namespace Nexora.App.Services;

public sealed record TrayServer(string Id, string Name, bool Connected);
public sealed record TrayGroup(string Name, IReadOnlyList<TrayServer> Servers);
public sealed record TrayMenuState(bool Connected, string ServerName, bool Busy, bool Tun,
    IReadOnlyList<TrayGroup> Groups);

public sealed class TrayPresence : IDisposable
{
	private readonly IAppLogger _logger;

	private readonly NotifyIcon _icon;

	private bool _disposed;

	private ToolStripMenuItem? _toggleItem;

	private ToolStripMenuItem? _serversItem;

	private ToolStripLabel? _stateItem;

	private readonly ToolStripMenuItem _modeItem;
	public Func<TrayMenuState>? StateProvider { get; set; }

	public event EventHandler<string>? ModeRequested;

	public event EventHandler? ShowRequested;

	public event EventHandler? QuitRequested;

	public event EventHandler? ToggleRequested;

	public event EventHandler<string>? ServerRequested;

	public TrayPresence(IAppLogger logger)
	{
		_logger = logger ?? throw new ArgumentNullException("logger");
		_icon = new NotifyIcon
		{
			Text = BrandingSource.Instance.ProductName,
			Visible = false,
			Icon = LoadIcon()
		};
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		_stateItem = new ToolStripLabel(Strings.Get("Tray.Disconnected"))
		{
			Enabled = false
		};
		contextMenuStrip.Items.Add(_stateItem);
		contextMenuStrip.Items.Add(new ToolStripSeparator());
		_toggleItem = new ToolStripMenuItem(Strings.Get("Tray.Connect"), null, (object? _, EventArgs _) =>
		{
			ToggleRequested?.Invoke(this, EventArgs.Empty);
		});
		contextMenuStrip.Items.Add(_toggleItem);
		_serversItem = new ToolStripMenuItem(Strings.Get("Tray.Servers"));
		contextMenuStrip.Items.Add(_serversItem);
		_modeItem = new ToolStripMenuItem(Strings.Get("Settings.Mode"));
		contextMenuStrip.Items.Add(_modeItem);
		contextMenuStrip.Items.Add(new ToolStripSeparator());
		contextMenuStrip.Items.Add(Strings.Get("Tray.Show"), null, (object? _, EventArgs _) =>
		{
			ShowRequested?.Invoke(this, EventArgs.Empty);
		});
		contextMenuStrip.Items.Add(Strings.Get("Tray.Quit"), null, (object? _, EventArgs _) =>
		{
			QuitRequested?.Invoke(this, EventArgs.Empty);
		});
		contextMenuStrip.Opening += (object? _, CancelEventArgs _) =>
		{
			Populate();
		};
		_icon.ContextMenuStrip = contextMenuStrip;
		_icon.DoubleClick += (object? _, EventArgs _) =>
		{
			ShowRequested?.Invoke(this, EventArgs.Empty);
		};
	}

	private void Populate()
	{
		if (StateProvider == null || _toggleItem == null || _serversItem == null || _stateItem == null)
		{
			return;
		}
		try
		{
			var state = StateProvider();
			_icon.ContextMenuStrip!.RightToLeft = Strings.Current.Language == Nexora.Core.Configuration.AppLanguage.Persian ? RightToLeft.Yes : RightToLeft.No;
			_stateItem.Text = state.Connected ? Strings.Format("Tray.Connected", state.ServerName) : Strings.Get("Tray.Disconnected");
			_toggleItem.Text = Strings.Get(state.Connected ? "Tray.Disconnect" : "Tray.Connect");
			_serversItem.Text = Strings.Get("Tray.Servers");
			_serversItem.Enabled = !state.Busy;
			ClearItems(_serversItem);
			foreach (var group in state.Groups)
			{
				var menu = new ToolStripMenuItem(MenuText(group.Name)) { Checked = group.Servers.Any(s => s.Connected) };
				FillGroup(menu, group.Servers);
				_serversItem.DropDownItems.Add(menu);
			}
			if (state.Groups.Count == 0) _serversItem.DropDownItems.Add(new ToolStripMenuItem(Strings.Get("Tray.NoServers")) { Enabled = false });
			_modeItem.Text = Strings.Get("Settings.Mode");
			_modeItem.Enabled = !state.Busy;
			ClearItems(_modeItem);
			foreach (var mode in new[] { "proxy", "tun" })
			{
				var item = new ToolStripMenuItem(Strings.Get(mode == "tun" ? "Mode.Tun" : "Mode.Proxy")) { Checked = state.Tun == (mode == "tun") };
				item.Click += (_, _) => ModeRequested?.Invoke(this, mode);
				_modeItem.DropDownItems.Add(item);
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The tray menu could not be filled.", exception);
		}
	}

	private static void ClearItems(ToolStripMenuItem menu)
	{
		foreach (var item in menu.DropDownItems.Cast<ToolStripItem>().ToArray()) item.Dispose();
		menu.DropDownItems.Clear();
	}

	private static string MenuText(string text) => text.Replace("&", "&&", StringComparison.Ordinal);

	private void FillGroup(ToolStripMenuItem menu, IReadOnlyList<TrayServer> servers)
	{
		if (servers.Count == 0) { menu.DropDownItems.Add(new ToolStripMenuItem(Strings.Get("Tray.NoServers")) { Enabled = false }); return; }
		if (servers.Count > 30)
		{
			for (int offset = 0; offset < servers.Count; offset += 30)
			{
				var page = servers.Skip(offset).Take(30).ToArray();
				var item = new ToolStripMenuItem($"{offset + 1} – {offset + page.Length}") { Checked = page.Any(s => s.Connected) };
				FillGroup(item, page);
				menu.DropDownItems.Add(item);
			}
			return;
		}
		foreach (var server in servers)
		{
			var item = new ToolStripMenuItem(MenuText(server.Name)) { Checked = server.Connected };
			item.Click += (_, _) => ServerRequested?.Invoke(this, server.Id);
			menu.DropDownItems.Add(item);
		}
	}

	public void Show(bool announce)
	{
		if (_disposed)
		{
			return;
		}
		_icon.Visible = true;
		if (!announce)
		{
			return;
		}
		try
		{
			_icon.ShowBalloonTip(4000, BrandingSource.Instance.ProductName, Strings.Get("Tray.Running"), ToolTipIcon.Info);
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "The tray notification could not be shown.", exception);
		}
	}

	public void Hide()
	{
		if (!_disposed)
		{
			_icon.Visible = false;
		}
	}

    public void Notify(string title, string message)
    {
        if (_disposed) return;
        try
        {
            _icon.Visible = true;
            _icon.ShowBalloonTip(8000, title, message, ToolTipIcon.Info);
        }
        catch (Exception exception) { _logger.Log(LogLevel.Debug, "The update notification could not be shown.", exception); }
    }

	private Icon LoadIcon()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			if (!string.IsNullOrWhiteSpace(processPath))
			{
				Icon icon = Icon.ExtractAssociatedIcon(processPath);
				if (icon != null)
				{
					return icon;
				}
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "Could not read the application icon for the tray.", exception);
		}
		return SystemIcons.Application;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			_icon.Visible = false;
			_icon.ContextMenuStrip?.Dispose();
			_icon.Dispose();
		}
	}
}
