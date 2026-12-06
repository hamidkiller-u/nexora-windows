using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.Core.Configuration;
using Nexora.Core.Parsing;

namespace Nexora.App.Views;

public sealed class PortableSyncChoice : INotifyPropertyChanged
{
    public required string Name { get; init; }
    public required string Detail { get; init; }
    public required MobileSyncEntry Entry { get; init; }
    public bool IsSource { get; init; }
    private bool _selected;
    public bool IsSelected { get => _selected; set { _selected = value; PropertyChanged?.Invoke(this, new(nameof(IsSelected))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class PortableSyncWindow : Window
{
    private readonly IReadOnlyList<PortableSyncChoice> _choices;
    private readonly MobileSyncFeatures _features;
    private MobileSyncImport? _preview;
    public MobileSyncImport? Received { get; private set; }

    public PortableSyncWindow(IReadOnlyList<PortableSyncChoice> choices, MobileSyncFeatures features)
    {
        _choices = choices;
        _features = features;
        InitializeComponent();
        MaxHeight = Math.Max(480, SystemParameters.WorkArea.Height - 40);
        Root.FlowDirection = Strings.Current.Language == AppLanguage.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ChoicesList.ItemsSource = choices;
        CollectionViewSource.GetDefaultView(choices).Filter = value => value is PortableSyncChoice choice &&
            (choice.Name.Contains(SearchBox.Text, StringComparison.CurrentCultureIgnoreCase) || choice.Detail.Contains(SearchBox.Text, StringComparison.CurrentCultureIgnoreCase));
    }

    private MobileSyncImport Selection()
    {
        var entries = _choices.Where(c => c.IsSelected).Select(c => c.Entry).ToList();
        if (!string.IsNullOrWhiteSpace(DirectLinkBox.Text)) entries.AddRange(ReadInput(DirectLinkBox.Text).Entries);
        if (entries.Count == 0) throw new FormatException();
        return new MobileSyncImport(entries, ExportFeatures.IsChecked == true ? _features : null);
    }

    public void LoadInput(string text) { TransferTabs.SelectedIndex = 1; InputBox.Text = text; }

    private void OnAllSources(object sender, RoutedEventArgs e) { foreach (var choice in _choices) choice.IsSelected = choice.IsSource; InvalidateOutput(); }
    private void OnClear(object sender, RoutedEventArgs e) { foreach (var choice in _choices) choice.IsSelected = false; InvalidateOutput(); }
    private void OnSearchChanged(object sender, TextChangedEventArgs e) { if (ChoicesList?.ItemsSource != null) CollectionViewSource.GetDefaultView(_choices).Refresh(); }
    private void OnSelectionChanged(object sender, RoutedEventArgs e) => InvalidateOutput();
    private void OnDirectLinkChanged(object sender, TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(DirectLinkBox.Text)) foreach (var choice in _choices) choice.IsSelected = false;
        InvalidateOutput();
    }
    private void InvalidateOutput()
    {
        if (OutputBox == null) return;
        OutputBox.Clear(); CopyButton.IsEnabled = false; QrBorder.Visibility = Visibility.Collapsed;
    }

    private void OnGenerate(object sender, RoutedEventArgs e)
    {
        InvalidateOutput();
        try
        {
            string text = PortableSyncTransfer.BuildShareText(Selection());
            OutputBox.Text = text;
            CopyButton.IsEnabled = true;
            var qr = PortableSyncTransfer.FitsQr(text) ? QrCode.Render(text) : null;
            QrImage.Source = qr;
            QrBorder.Visibility = qr == null ? Visibility.Collapsed : Visibility.Visible;
            StatusText.Text = Strings.Get(qr == null ? "Transfer.UseFile" : "Transfer.Ready");
        }
        catch (FormatException) { StatusText.Text = Strings.Get(_choices.Any(c => c.IsSelected) || !string.IsNullOrWhiteSpace(DirectLinkBox.Text) ? "Transfer.Invalid" : "Transfer.Select"); }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(OutputBox.Text); StatusText.Text = Strings.Get("Transfer.Copied"); }
        catch (System.Runtime.InteropServices.ExternalException) { StatusText.Text = Strings.Get("Transfer.Failed"); }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            string json = PortableSyncTransfer.Serialize(Selection());
            var dialog = new SaveFileDialog { FileName = "nexora-transfer.nexora", DefaultExt = ".nexora", Filter = "Nexora|*.nexora|JSON|*.json" };
            if (dialog.ShowDialog(this) != true) return;
            File.WriteAllText(dialog.FileName, json, new System.Text.UTF8Encoding(false));
            StatusText.Text = Strings.Get("Transfer.Saved");
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException) { StatusText.Text = Strings.Get("Transfer.Failed"); }
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        _preview = null;
        if (ImportButton != null) ImportButton.IsEnabled = false;
        if (PreviewText != null) PreviewText.Text = "";
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Nexora / JSON / Text|*.nexora;*.json;*.txt;*.conf|All|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > PortableSyncTransfer.MaxBodyBytes) throw new FormatException();
            InputBox.Text = File.ReadAllText(dialog.FileName);
            OnPreview(sender, e);
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException) { StatusText.Text = Strings.Get("Transfer.Failed"); }
    }

    private void OnImage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "QR image|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (dialog.ShowDialog(this) != true) return;
        string? text = QrImageScanner.ScanFile(dialog.FileName);
        if (string.IsNullOrWhiteSpace(text)) { StatusText.Text = Strings.Get("Subs.ScanNotFound"); return; }
        InputBox.Text = text;
        OnPreview(sender, e);
    }

    public static MobileSyncImport ReadInput(string text)
    {
        if (PortableSyncTransfer.IsTransfer(text)) return PortableSyncTransfer.Parse(text);
        if (QrImportService.IsSubscriptionUrl(text))
            return new MobileSyncImport(new[] { new MobileSyncEntry(text.Trim(), null, true) });
        var extracted = ConfigTextExtractor.Extract(text);
        if (extracted.Links.Count == 0 || extracted.Rejected.Count > 0) throw new FormatException();
        return new MobileSyncImport(new[] { new MobileSyncEntry(string.Join("\n", extracted.Links), null, false) });
    }

    private void OnPreview(object sender, RoutedEventArgs e)
    {
        try
        {
            _preview = ReadInput(InputBox.Text);
            PreviewText.Text = Strings.Format("Transfer.Summary", _preview.Entries.Count(x => x.IsSubscription), _preview.Entries.Count(x => !x.IsSubscription)) + "\n" +
                string.Join("\n", _preview.Entries.Take(100).Select(x => "• " + (x.Name ?? Strings.Get(x.IsSubscription ? "Subs.DefaultName" : "Group.DefaultName"))));
            ImportButton.IsEnabled = true;
            StatusText.Text = Strings.Get("Transfer.Confirm");
        }
        catch (FormatException) { _preview = null; ImportButton.IsEnabled = false; PreviewText.Text = ""; StatusText.Text = Strings.Get("Transfer.Invalid"); }
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        if (_preview == null) return;
        Received = new MobileSyncImport(_preview.Entries, ImportFeatures.IsChecked == true ? _preview.Features : null);
        DialogResult = true;
    }
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
