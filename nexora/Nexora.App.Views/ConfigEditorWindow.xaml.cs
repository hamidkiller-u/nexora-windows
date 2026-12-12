using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;

namespace Nexora.App.Views;

public partial class ConfigEditorWindow : Window, IComponentConnector
{
	private readonly VpnServer _original;

	private readonly Dictionary<string, string> _extraTransport = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private static readonly string[] ManagedKeys = new string[12]
	{
		"type", "headerType", "security", "host", "path", "sni", "fp", "alpn", "pbk", "sid",
		"flow", "encryption"
	};

	private bool _finishing;
    private string _loadedAddress = "";
    private int _loadedPort;

	public string ResultLink { get; private set; } = string.Empty;

	public string ServerId => _original.Id;

	public bool ResetRequested { get; private set; }

	public ConfigEditorWindow(VpnServer server, string? currentLink = null)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		InitializeComponent();
		MaxHeight = Math.Min(MaxHeight, Math.Max(360, SystemParameters.WorkArea.Height - 40));
		MaxWidth = Math.Min(Width, Math.Max(480, SystemParameters.WorkArea.Width - 40));
		_original = server;
		Root.FlowDirection = ((Strings.Current.Language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		InputBindings.Add(new KeyBinding(ApplicationCommands.Paste, Key.V, ModifierKeys.Control));
		NetworkBox.ItemsSource = new ObservableCollection<string> { "tcp", "ws", "grpc", "http", "quic", "kcp" };
		HeaderBox.ItemsSource = new ObservableCollection<string> { "none", "http" };
		SecurityBox.ItemsSource = new ObservableCollection<string> { "none", "tls", "reality" };
		ProtocolBadge.Text = server.Protocol.ToString().ToUpperInvariant();
		CoreBadge.Text = ((CoreSelector.SelectFor(server) == VpnCoreKind.Xray) ? "Xray" : "sing-box");
		string text = (string.IsNullOrWhiteSpace(currentLink) ? ShareLinkBuilder.Build(server) : currentLink);
		if (!string.IsNullOrWhiteSpace(text) && ShareLinkParser.TryParse(text, out VpnServer server2, out string _))
		{
			Fill(server2);
		}
		else
		{
			Fill(server);
		}
		if (!ShareLinkBuilder.CanBuild(server) && !UsesProtocolFields)
		{
			Show(Strings.Get("Edit.NoLink"));
			AliasBox.IsEnabled = false;
		}
		ResetButton.Visibility = (string.IsNullOrWhiteSpace(currentLink) ? Visibility.Collapsed : Visibility.Visible);
		Loaded += (object _, RoutedEventArgs _) =>
		{
			AliasBox.Focus();
		};
	}

	private void Fill(VpnServer server)
	{
        _loadedAddress = server.Host; _loadedPort = server.Port;
		AliasBox.Text = server.Name;
		AddressBox.Text = server.Host;
		PortBox.Text = server.Port.ToString(CultureInfo.InvariantCulture);
		CredentialBox.Text = server.Credential;
		Select(NetworkBox, Option(server, "type", "tcp"));
		Select(HeaderBox, Option(server, "headerType", "none"));
		Select(SecurityBox, Option(server, "security", "none"));
		HostBox.Text = Option(server, "host", string.Empty);
		PathBox.Text = Option(server, "path", string.Empty);
		SniBox.Text = Option(server, "sni", string.Empty);
		FingerprintBox.Text = Option(server, "fp", string.Empty);
		AlpnBox.Text = Option(server, "alpn", string.Empty);
		PublicKeyBox.Text = Option(server, "pbk", string.Empty);
		ShortIdBox.Text = Option(server, "sid", string.Empty);
		FlowBox.Text = Option(server, "flow", string.Empty);
		EncryptionBox.Text = Option(server, "encryption", string.Empty);
		_extraTransport.Clear();
		foreach (KeyValuePair<string, string> item in server.Transport)
		{
			if (!ManagedKeys.Contains(item.Key, StringComparer.OrdinalIgnoreCase))
			{
				_extraTransport[item.Key] = item.Value;
			}
		}
		FillProtocolFields(server);
		LinkBox.Text = ShareLinkBuilder.Build(server);
	}

	private VpnServer? Collect(out string error)
	{
		string text = AddressBox.Text.Trim();
        if ((text.Length == 0 && _original.Protocol != VpnProtocol.OpenVPN) ||
            (text.Length > 0 && Uri.CheckHostName(text.Trim('[', ']')) == UriHostNameType.Unknown))
		{
			error = Strings.Get("Edit.NoAddress");
			return null;
		}
		bool flag = !int.TryParse(PortBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result);
		if (!flag)
		{
			bool flag2 = ((result < 1 || result > 65535) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			error = Strings.Get("Edit.NoPort");
			return null;
		}
		Dictionary<string, string> transport = new Dictionary<string, string>(_extraTransport, StringComparer.OrdinalIgnoreCase);
		Set(transport, "type", Chosen(NetworkBox));
		Set(transport, "headerType", Chosen(HeaderBox));
		Set(transport, "security", Chosen(SecurityBox));
		Set(transport, "host", HostBox.Text);
		Set(transport, "path", PathBox.Text);
		Set(transport, "sni", SniBox.Text);
		Set(transport, "fp", FingerprintBox.Text);
		Set(transport, "alpn", AlpnBox.Text);
		Set(transport, "pbk", PublicKeyBox.Text);
		Set(transport, "sid", ShortIdBox.Text);
		Set(transport, "flow", FlowBox.Text);
		Set(transport, "encryption", EncryptionBox.Text);
        string credential = CredentialBox.Text.Trim();
        if (UsesProtocolFields)
        {
            transport = CollectProtocolFields();
            credential = ProtocolCredential(transport);
            if (_original.Protocol == VpnProtocol.Dnstt && !DnsttTunnelOptions.TryRead(_original with { Host = text, Transport = transport }, out _, out error)) return null;
            if (_original.Protocol == VpnProtocol.SSH && (transport.GetValueOrDefault("user", "").Length == 0 ||
                (transport.GetValueOrDefault("password", "").Length == 0 && transport.GetValueOrDefault("private_key", "").Length == 0)))
            { error = Strings.Get("Edit.SshCredentials"); return null; }
            if (_original.Protocol == VpnProtocol.Tuic && (!Guid.TryParse(transport.GetValueOrDefault("uuid", ""), out _) || transport.GetValueOrDefault("password", "").Length == 0))
            { error = Strings.Get("Edit.TuicCredentials"); return null; }
            if (_original.Protocol == VpnProtocol.Hysteria2 && credential.Length == 0)
            { error = Strings.Get("Edit.HysCredentials"); return null; }
            if (_original.Protocol == VpnProtocol.OpenVPN)
            {
                string rawProfile = transport.GetValueOrDefault("profile", "");
                if (text != _loadedAddress || result != _loadedPort)
                {
                    if (!OpenVpnProfileParser.TrySetRemote(rawProfile, text, result, out rawProfile, out error)) return null;
                    transport["profile"] = rawProfile;
                }
                if (!OpenVpnProfileParser.TryParse(rawProfile, out var profile, out error)) return null;
                text = profile.Host; result = profile.Port;
                transport["proto"] = profile.Transport.GetValueOrDefault("proto", "udp");
            }
        }
		error = string.Empty;
		return _original with
		{
			Name = ((AliasBox.Text.Trim().Length == 0) ? _original.Name : AliasBox.Text.Trim()),
			Host = text,
			Port = result,
			Credential = credential,
			Transport = transport
		};
	}

	private void OnSaveClicked(object sender, RoutedEventArgs e)
	{
		VpnServer vpnServer = Collect(out string error);
		if ((object)vpnServer == null)
		{
			Show(error);
			return;
		}
		string text = ShareLinkBuilder.Build(vpnServer);
		if (text.Length == 0 || !ShareLinkParser.TryParse(text, out _, out _))
		{
			Show(Strings.Get("Edit.Invalid"));
			return;
		}
		ResultLink = text;
		Finish(accepted: true);
	}

	private void OnReadLinkClicked(object sender, RoutedEventArgs e)
	{
		if (!ShareLinkParser.TryParse(LinkBox.Text.Trim(), out VpnServer server, out string _))
		{
			Show(Strings.Get("Edit.Invalid"));
			return;
		}
        if (server.Protocol != _original.Protocol)
        {
            Show(Strings.Get("Edit.ProtocolMismatch"));
            return;
        }
		Fill(server);
		Show(Strings.Get("Edit.Saved"));
	}

	private void OnCopyLinkClicked(object sender, RoutedEventArgs e)
	{
		VpnServer vpnServer = Collect(out string _);
		string text = (((object)vpnServer == null) ? LinkBox.Text.Trim() : ShareLinkBuilder.Build(vpnServer));
		if (text.Length == 0)
		{
			return;
		}
		try
		{
			Clipboard.SetText(text);
			LinkBox.Text = text;
			Show(Strings.Get("Edit.Copied"));
		}
		catch (Exception)
		{
		}
	}

	private void OnResetClicked(object sender, RoutedEventArgs e)
	{
		ResetRequested = true;
		Finish(accepted: true);
	}

	private void OnCancelClicked(object sender, RoutedEventArgs e)
	{
		Finish(accepted: false);
	}

	private void Show(string message)
	{
		Message.Text = message;
		Message.Visibility = Visibility.Visible;
	}

	private static void Select(ComboBox box, string value)
	{
		string text = (value ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			box.SelectedIndex = 0;
			return;
		}
		if (box.ItemsSource is ObservableCollection<string> observableCollection && !observableCollection.Contains(text, StringComparer.OrdinalIgnoreCase))
		{
			observableCollection.Add(text);
		}
		box.SelectedItem = text;
	}

	private static string Chosen(ComboBox box)
	{
		return (box.SelectedItem as string) ?? string.Empty;
	}

	private static string Option(VpnServer server, string key, string fallback)
	{
		if (!server.Transport.TryGetValue(key, out string value) || string.IsNullOrWhiteSpace(value))
		{
			return fallback;
		}
		return value;
	}

	private static void Set(Dictionary<string, string> transport, string key, string? value)
	{
		string text = (value ?? string.Empty).Trim();
		bool flag = text.Length == 0;
		if (!flag)
		{
			bool flag2 = string.Equals(text, "none", StringComparison.OrdinalIgnoreCase);
			if (flag2)
			{
				bool flag3 = ((key == "headerType" || key == "security") ? true : false);
				flag2 = flag3;
			}
			flag = flag2;
		}
		if (flag)
		{
			transport.Remove(key);
		}
		else
		{
			transport[key] = text;
		}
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
