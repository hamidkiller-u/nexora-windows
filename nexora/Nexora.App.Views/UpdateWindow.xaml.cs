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
		Answers.Visibility = Visibility.Collapsed;
		FailureText.Visibility = Visibility.Collapsed;
		ProgressArea.Visibility = Visibility.Visible;
		ProgressText.Text = Strings.Get("AppUpdate.Downloading");
		_cancellation = new CancellationTokenSource();
		long total = UpdateService.DownloadSize(_manifest);
		Progress<double> progress = new Progress<double>((double fraction) =>
		{
            if (_finished) return;
			Progress.Value = fraction * 100.0;
			long bytes = ((total > 0) ? ((long)((double)total * fraction)) : 0);
			ProgressText.Text = ((total > 0) ? Strings.Format("AppUpdate.Progress", Megabytes(bytes), Megabytes(total), (int)Math.Round(fraction * 100.0)) : Strings.Get("AppUpdate.Downloading"));
		});
		var packageSize = new Progress<long>(bytes =>
        {
            if (_finished) return;
            bool changed = bytes != total;
            total = bytes;
            SizeText.Text = Megabytes(bytes) + " MB";
            Progress.Value = 0;
            if (changed) ProgressText.Text = Strings.Get("AppUpdate.FullSetupFallback");
        });
        string text = await _updates.DownloadAsync(_manifest, progress, _cancellation.Token, packageSize);
        if (_finished || _cancellation.IsCancellationRequested) return;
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
