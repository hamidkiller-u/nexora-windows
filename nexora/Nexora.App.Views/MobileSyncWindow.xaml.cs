using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

/// <summary>
/// Shows the one-time sync address as a QR image, keeps the LAN listener open while the dialog
/// is visible and closes it as soon as the phone has delivered the configurations.
/// </summary>
public partial class MobileSyncWindow : Window, IComponentConnector
{
	private MobileSyncServer? _server;

	private int _finishing;

	private bool _closing;

	/// <summary>Entries that arrived from the phone, empty when the dialog was cancelled.</summary>
	public System.Collections.Generic.IReadOnlyList<MobileSyncEntry> Received { get; private set; } =
		Array.Empty<MobileSyncEntry>();

	public string? Failure { get; private set; }
    private readonly MobileSyncImport? _outgoing;
    public MobileSyncFeatures? Features { get; private set; }

	public MobileSyncWindow(MobileSyncImport? outgoing = null)
	{
		InitializeComponent();
        _outgoing = outgoing;
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		Loaded += OnLoaded;
		Closed += OnClosedWindow;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		try
		{
			_server = MobileSyncServer.Start(export: _outgoing);
		}
		catch (InvalidOperationException ex)
		{
			Failure = ex.Message;
			StatusText.Text = ex.Message;
			CloseButton.IsEnabled = true;
			return;
		}
		_server.PayloadReceived += OnPayloadReceived;
		string address = _server.SyncUrl;
		AddressBox.Text = address;
		ImageSource image = QrCode.Render(address);
		if (image == null)
		{
			Failure = Strings.Get("Qr.Failed");
			StatusText.Text = Failure;
			return;
		}
		QrImage.Source = image;
		StatusText.Text = _server.LoopbackOnly ? Strings.Get("Sync.Loopback") : Strings.Get("Sync.Waiting");
	}

	private void OnPayloadReceived(object? sender, MobileSyncReceivedEventArgs e)
	{
		Dispatcher.Invoke(() =>
		{
			if (Received.Count == 0)
			{
				Received = e.Import.Entries;
                if (SyncFeatures.IsChecked == true) Features = e.Import.Features;
			}
			if (Interlocked.Exchange(ref _finishing, 1) != 0)
			{
				return;
			}
			StatusText.Text = Strings.Format("Sync.Received", e.Import.EntryCount);
			DialogResult = true;
			Close();
		});
	}

	private void OnCloseClicked(object sender, RoutedEventArgs e)
	{
		if (Interlocked.Exchange(ref _finishing, 1) == 0)
		{
			DialogResult = false;
		}
		Close();
	}

	private void OnClosedWindow(object? sender, EventArgs e)
	{
		_closing = true;
		if (_server != null)
		{
			_server.PayloadReceived -= OnPayloadReceived;
			_ = StopServerAsync(_server);
			_server = null;
		}
	}

	private static async Task StopServerAsync(MobileSyncServer server)
	{
		try
		{
			await server.DisposeAsync().ConfigureAwait(false);
		}
		catch (ObjectDisposedException)
		{
		}
	}
}

