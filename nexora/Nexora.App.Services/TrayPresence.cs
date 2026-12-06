using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Nexora.App.Localization;
using Nexora.Core.Abstractions;

namespace Nexora.App.Services;

public sealed class TrayPresence : IDisposable
{
	private readonly IAppLogger _logger;

	private readonly NotifyIcon _icon;

	private bool _disposed;

	private ToolStripMenuItem? _toggleItem;

	private ToolStripMenuItem? _serversItem;

	private ToolStripLabel? _stateItem;

	public Func<(bool Connected, string ServerName, IReadOnlyList<(string Id, string Name)> Servers)>? StateProvider { get; set; }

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
			var (flag, text, readOnlyList) = StateProvider();
			_stateItem.Text = (flag ? Strings.Format("Tray.Connected", text) : Strings.Get("Tray.Disconnected"));
			_toggleItem.Text = Strings.Get(flag ? "Tray.Disconnect" : "Tray.Connect");
			_serversItem.DropDownItems.Clear();
			if (readOnlyList.Count == 0)
			{
				_serversItem.DropDownItems.Add(new ToolStripMenuItem(Strings.Get("Tray.NoServers"))
				{
					Enabled = false
				});
				return;
			}
			foreach (var item3 in readOnlyList)
			{
				string item = item3.Item1;
				string item2 = item3.Item2;
				ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(item2);
				string captured = item;
				toolStripMenuItem.Click += (object? _, EventArgs _) =>
				{
					ServerRequested?.Invoke(this, captured);
				};
				_serversItem.DropDownItems.Add(toolStripMenuItem);
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The tray menu could not be filled.", exception);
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
