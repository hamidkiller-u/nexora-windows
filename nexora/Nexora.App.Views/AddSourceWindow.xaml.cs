using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using Microsoft.Win32;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.Core.Configuration;

namespace Nexora.App.Views;

public partial class AddSourceWindow : Window, IComponentConnector
{
	private bool _finishing;

	public string SourceText { get; private set; } = string.Empty;

	public string SourceName { get; private set; } = string.Empty;

	public AddSourceWindow()
	{
		InitializeComponent();
        _ = new ShellFileDrop(this, paths => { if (paths.Count > 0) LoadConfigFile(paths[0]); });
        AllowDrop = true;
        PreviewDragOver += OnConfigDragOver;
        PreviewDrop += OnConfigDrop;
		MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height - 40);
		MaxWidth = Math.Max(420, SystemParameters.WorkArea.Width - 40);
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		InputBindings.Add(new KeyBinding(ApplicationCommands.Paste, Key.V, ModifierKeys.Control));
		CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste, OnPasteCommand));
		Loaded += (object _, RoutedEventArgs _) =>
		{
			SourceBox.Focus();
			Keyboard.Focus(SourceBox);
		};
	}

	private void OnPasteCommand(object sender, ExecutedRoutedEventArgs e)
	{
        if (Clipboard.ContainsFileDropList())
        {
            var files = Clipboard.GetFileDropList();
            if (files.Count > 0 && files[0] is string path) LoadConfigFile(path);
            e.Handled = true;
            return;
        }
		if (Keyboard.FocusedElement is TextBox box)
		{
			PasteInto(box);
		}
		else
		{
			PasteInto(SourceBox);
		}
	}

	private void PasteInto(TextBox box)
	{
		try
		{
            if (Clipboard.ContainsFileDropList())
            {
                var files = Clipboard.GetFileDropList();
                if (files.Count > 0 && files[0] is string path) LoadConfigFile(path);
                return;
            }
			if (ScanClipboardImage())
			{
				return;
			}
			if (!Clipboard.ContainsText())
			{
				Show(Strings.Get("Subs.ClipboardEmpty"));
				return;
			}
			string text = Clipboard.GetText();
			if (box.SelectionLength > 0)
			{
				box.SelectedText = text;
				return;
			}
			box.Text = text.Trim();
			box.CaretIndex = box.Text.Length;
		}
		catch (Exception)
		{
			Show(Strings.Get("Subs.ClipboardEmpty"));
		}
	}

	public void LoadForEdit(string value, string name)
	{
		SourceBox.Text = value;
		NameBox.Text = name;
		Title = Strings.Get("Subs.EditTitle");
		AddButton.Content = Strings.Get("Subs.Save");
	}

	private void OnAddClicked(object sender, RoutedEventArgs e)
	{
		string text = SourceBox.Text.Trim();
		if (text.Length == 0)
		{
			Show(Strings.Get("Subs.Empty"));
			return;
		}
		SourceText = text;
		SourceName = NameBox.Text.Trim();
		Finish(accepted: true);
	}

    private void OnManualProtocolClicked(object sender, RoutedEventArgs e)
    {
        var protocol = ManualProtocolBox.SelectedIndex switch {
            1 => Nexora.Core.Models.VpnProtocol.OpenVPN, 2 => Nexora.Core.Models.VpnProtocol.Dnstt,
            _ => Nexora.Core.Models.VpnProtocol.SSH };
        var server = new Nexora.Core.Models.VpnServer { Id = Guid.NewGuid().ToString("N"), Name = "", Host = "",
            Protocol = protocol, Port = protocol == Nexora.Core.Models.VpnProtocol.SSH ? 22 : protocol == Nexora.Core.Models.VpnProtocol.OpenVPN ? 1194 : protocol == Nexora.Core.Models.VpnProtocol.Dnstt ? 53 : 443 };
        var editor = new ConfigEditorWindow(server) { Owner = this };
        if (editor.ShowDialog() == true) { SourceBox.Text = editor.ResultLink; NameBox.Text = ""; }
    }

	private void OnCancelClicked(object sender, RoutedEventArgs e)
	{
		Finish(accepted: false);
	}

	private void OnImageClicked(object sender, RoutedEventArgs e)
	{
		Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
		{
			Title = Strings.Get("Subs.ImageTitle"),
			CheckFileExists = true,
			Multiselect = false,
			Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif|*.*|*.*"
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}
		string? payload = QrImageScanner.ScanFile(dialog.FileName);
		if (string.IsNullOrWhiteSpace(payload))
		{
			Show(Strings.Get("Subs.ScanNotFound"));
			return;
		}
		ApplyScanned(payload);
	}

	private void ApplyScanned(string text)
	{
		SourceBox.Text = text.Trim();
		Show(Strings.Get("Subs.ScanFound"));
		_ = ApplyScannedAsync(text.Trim());
	}

	private async System.Threading.Tasks.Task ApplyScannedAsync(string text)
	{
		try
		{
			if (PortableSyncTransfer.IsTransfer(text) || QrImportService.IsSubscriptionUrl(text))
			{
				Show(Strings.Get("Transfer.ScanReady"));
				return;
			}
			QrImportResult result = await QrImportService.ResolveAsync(text).ConfigureAwait(continueOnCapturedContext: true);
			if (result.Kind == QrPayloadKind.Empty)
			{
				return;
			}
			if (result.Kind == QrPayloadKind.Subscription)
			{
				if (result.SubscriptionFetched)
				{
					Show(Strings.Format("Subs.ImportSubscription", result.Links.Count));
					return;
				}
				if (result.HasLinks)
				{
					SourceBox.Text = string.Join(Environment.NewLine, result.Links);
					Show(Strings.Format("Subs.ImportFailedPartial", result.FailureReason, result.Links.Count));
					return;
				}
				Show(Strings.Format("Subs.ImportFailed", result.FailureReason));
				return;
			}
			if (!result.HasLinks)
			{
				Show(Strings.Get("Subs.ImportUnknown"));
				return;
			}
			SourceBox.Text = string.Join(Environment.NewLine, result.Links);
			Show(Strings.Format("Subs.ImportConfigs", result.Links.Count));
		}
		catch (Exception)
		{
			Show(Strings.Get("Subs.ImportUnknown"));
		}
	}

	private void OnClipboardClicked(object sender, RoutedEventArgs e)
	{
		PasteInto(SourceBox);
	}

	private void OnShowQrClicked(object sender, RoutedEventArgs e)
	{
		string text = SourceBox.Text.Trim();
		if (text.Length == 0)
		{
			Show(Strings.Get("Qr.NeedText"));
			return;
		}
		ImageSource image = QrCode.Render(text);
		if (image == null)
		{
			Show(Strings.Get("Qr.Failed"));
			return;
		}
		QrImage.Source = image;
		QrPanel.Visibility = Visibility.Visible;
	}

	private bool ScanClipboardImage()
	{
		try
		{
			if (!Clipboard.ContainsImage())
			{
				return false;
			}
			BitmapSource image = Clipboard.GetImage();
			if (image == null)
			{
				return false;
			}
			PngBitmapEncoder encoder = new PngBitmapEncoder();
			encoder.Frames.Add(BitmapFrame.Create(image));
			using MemoryStream stream = new MemoryStream();
			encoder.Save(stream);
			string payload = QrImageScanner.ScanBytes(stream.ToArray());
			if (string.IsNullOrWhiteSpace(payload))
			{
				Show(Strings.Get("Subs.ScanNotFound"));
				return true;
			}
			ApplyScanned(payload);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private void OnFileClicked(object sender, RoutedEventArgs e)
	{
		OpenFileDialog dialog = new OpenFileDialog
		{
			Title = Strings.Get("Subs.FromFile"),
			Filter = "Config files|*.conf;*.ovpn;*.txt;*.json;*.yaml;*.yml;*.ini;*.cfg|All files|*.*",
			CheckFileExists = true,
			Multiselect = false
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}
        LoadConfigFile(dialog.FileName);
    }

    private void OnConfigDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnConfigDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths) LoadConfigFile(paths[0]);
    }

    internal void LoadConfigFile(string path)
    {
		try
		{
			FileInfo info = new FileInfo(path);
			if (!info.Exists)
			{
				Show(Strings.Get("Subs.FileReadFailed"));
				return;
			}
			if (info.Length > 1048576)
			{
				Show(Strings.Get("Subs.FileTooLarge"));
				return;
			}
			string text = File.ReadAllText(path).Trim();
			if (text.Length == 0)
			{
				Show(Strings.Get("Subs.FileEmpty"));
				return;
			}
			SourceBox.Text = text;
			SourceBox.CaretIndex = text.Length;
			Show(Strings.Format("Subs.FileLoaded", info.Name));
			SourceText = text;
			SourceName = string.IsNullOrWhiteSpace(NameBox.Text) ? Path.GetFileNameWithoutExtension(path) : NameBox.Text.Trim();
			Finish(accepted: true);
		}
		catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException)
		{
			Show(Strings.Get("Subs.FileReadFailed"));
		}
	}

	private void OnScanClicked(object sender, RoutedEventArgs e)
	{
		Visibility = Visibility.Hidden;
		try
		{
			RegionSelectWindow regionSelectWindow = new RegionSelectWindow();
			if (regionSelectWindow.ShowDialog() != true)
			{
				return;
			}
			Rect? selectedRegion = regionSelectWindow.SelectedRegion;
			if (selectedRegion.HasValue)
			{
				Rect valueOrDefault = selectedRegion.GetValueOrDefault();
				string text = ScreenQrScanner.ScanRegion(valueOrDefault);
				if (string.IsNullOrWhiteSpace(text))
				{
					Show(Strings.Get("Subs.ScanNotFound"));
					return;
				}
				ApplyScanned(text);
				Show(Strings.Get("Subs.ScanFound"));
			}
		}
		finally
		{
			Visibility = Visibility.Visible;
			Activate();
		}
	}

	private void Show(string message)
	{
		Message.Text = message;
		Message.Visibility = Visibility.Visible;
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
