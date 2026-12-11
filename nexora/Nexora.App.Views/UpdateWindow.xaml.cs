using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Infrastructure.Update;

namespace Nexora.App.Views;

public partial class UpdateWindow : Window, IComponentConnector
{
	private readonly UpdateService _updates;

	private readonly UpdateManifest _manifest;

	private CancellationTokenSource? _cancellation;

	private bool _finished;

    private bool _downloading;

	public string? DownloadedPath { get; private set; }

	public bool InstallNow { get; private set; }

	public UpdateWindow(UpdateService updates, UpdateManifest manifest)
	{
		ArgumentNullException.ThrowIfNull(manifest, "manifest");
		InitializeComponent();
		_updates = updates ?? throw new ArgumentNullException("updates");
		_manifest = manifest;
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		VersionText.Text = manifest.Version;
		SizeText.Text = Megabytes(UpdateService.DownloadSize(manifest)) + " MB";
		NotesText.Text = manifest.Notes;
        if (manifest.Mandatory) LaterButton.Content = Strings.Get("AppUpdate.RequiredClose");
	}

	private static string Megabytes(long bytes)
	{
		return ((double)bytes / 1024.0 / 1024.0).ToString("N2", CultureInfo.CurrentCulture);
	}

	public void StartImmediately()
	{
		Loaded += (object _, RoutedEventArgs _) =>
		{
			OnInstallClicked(this, new RoutedEventArgs());
		};
	}

	private async void OnInstallClicked(object sender, RoutedEventArgs e)
	{
        if (_downloading || _finished) return;
        _downloading = true;
		Answers.Visibility = Visibility.Collapsed;
		FailureText.Visibility = Visibility.Collapsed;
		ProgressArea.Visibility = Visibility.Visible;
		ProgressText.Text = Strings.Get("AppUpdate.Downloading");
        _cancellation?.Dispose();
		_cancellation = new CancellationTokenSource();
        var cancellation = _cancellation;
		long total = UpdateService.DownloadSize(_manifest);
		Progress<double> progress = new Progress<double>((double fraction) =>
		{
            if (_finished || cancellation.IsCancellationRequested) return;
			Progress.Value = fraction * 100.0;
			long bytes = ((total > 0) ? ((long)((double)total * fraction)) : 0);
			ProgressText.Text = ((total > 0) ? Strings.Format("AppUpdate.Progress", Megabytes(bytes), Megabytes(total), (int)Math.Round(fraction * 100.0)) : Strings.Get("AppUpdate.Downloading"));
		});
		var packageSize = new Progress<long>(bytes =>
        {
            if (_finished || cancellation.IsCancellationRequested) return;
            bool changed = bytes != total;
            total = bytes;
            SizeText.Text = Megabytes(bytes) + " MB";
            Progress.Value = 0;
            if (changed) ProgressText.Text = Strings.Get("AppUpdate.FullSetupFallback");
        });
        var status = new Progress<UpdateDownloadStatus>(value =>
        {
            if (_finished || cancellation.IsCancellationRequested) return;
            if (value == UpdateDownloadStatus.Retrying) ProgressText.Text = Strings.Get("AppUpdate.Retrying");
            else if (value == UpdateDownloadStatus.Verifying) ProgressText.Text = Strings.Get("AppUpdate.Verifying");
        });
        string? text = await _updates.DownloadAsync(_manifest, progress, cancellation.Token, packageSize, status);
        _downloading = false;
        if (_finished) return;
        if (cancellation.IsCancellationRequested)
        {
            ProgressArea.Visibility = Visibility.Collapsed;
            Answers.Visibility = Visibility.Visible;
            return;
        }
		if (text == null)
		{
			ProgressArea.Visibility = Visibility.Collapsed;
			Answers.Visibility = Visibility.Visible;
			FailureText.Text = Strings.Get("AppUpdate.Failed");
			FailureText.Visibility = Visibility.Visible;
		}
		else
		{
			DownloadedPath = text;
			InstallNow = true;
			ProgressText.Text = Strings.Get("AppUpdate.Installing");
			Finish();
		}
	}

    private void OnCancelDownloadClicked(object sender, RoutedEventArgs e) => _cancellation?.Cancel();

	private void OnLaterClicked(object sender, RoutedEventArgs e)
	{
		Finish();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Finish();
		}
	}

	protected override void OnClosed(EventArgs e)
	{
		base.OnClosed(e);
		_cancellation?.Cancel();
		_cancellation?.Dispose();
	}

	private void Finish()
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		DialogMotion.Close(Root, () =>
		{
			try
			{
				DialogResult = true;
			}
			catch (InvalidOperationException)
			{
			}
			Close();
		});
	}
}
