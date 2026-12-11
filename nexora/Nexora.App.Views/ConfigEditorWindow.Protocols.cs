using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Nexora.Core.Models;
using Nexora.App.Localization;

namespace Nexora.App.Views;

public partial class ConfigEditorWindow
{
    private readonly Dictionary<string, TextBox> _protocolInputs = new(StringComparer.OrdinalIgnoreCase);
    private bool UsesProtocolFields => _original.Protocol is VpnProtocol.SSH or VpnProtocol.OpenVPN or VpnProtocol.Dnstt or VpnProtocol.Tuic or VpnProtocol.Hysteria2;
    private static string Label(string en, string fa) => Strings.Current.Language == Nexora.Core.Configuration.AppLanguage.Persian ? fa : en;

    private void FillProtocolFields(VpnServer server)
    {
        if (!UsesProtocolFields) return;
        // Hide V2Ray transport controls for protocols with a different schema.
        ((FrameworkElement)EncryptionBox.Parent).Parent.SetCollapsed();
        ((FrameworkElement)NetworkBox.Parent).Parent.SetCollapsed();
        ((FrameworkElement)HostBox.Parent).Parent.SetCollapsed();
        var advanced = (FrameworkElement)SniBox;
        while (advanced.Parent is FrameworkElement parent && advanced is not Expander) advanced = parent;
        if (advanced is Expander) advanced.Visibility = Visibility.Collapsed;
        CredentialBox.Visibility = CredentialLabel.Visibility = Visibility.Collapsed;
        ProtocolFields.Children.Clear(); _protocolInputs.Clear();
        var values = server.Transport;
        string Read(params string[] keys) => keys.Select(k => values.GetValueOrDefault(k, "")).FirstOrDefault(v => v.Length > 0) ?? "";
        void Field(string key, string en, string fa, string value, bool multiline = false)
        {
            ProtocolFields.Children.Add(new TextBlock { Text = Label(en, fa), Style = (Style)FindResource("Text.Label"), Margin = new Thickness(0, 12, 0, 4), TextWrapping = TextWrapping.Wrap });
            var input = new TextBox { Text = value, Style = (Style)FindResource("TextBox.Technical"),
                AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 120 : 32, MaxHeight = multiline ? 240 : 48,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _protocolInputs[key] = input; ProtocolFields.Children.Add(input);
        }
        var credential = (server.Credential ?? "").Split(':', 2);
        if (server.Protocol is VpnProtocol.SSH or VpnProtocol.OpenVPN or VpnProtocol.Tuic)
        {
            Field(server.Protocol == VpnProtocol.Tuic ? "uuid" : "user", server.Protocol == VpnProtocol.Tuic ? "UUID" : "Username", server.Protocol == VpnProtocol.Tuic ? "UUID" : "نام کاربری", Read("user", "username", "uuid", "id") is { Length: > 0 } u ? u : credential[0]);
            Field("password", "Password", "رمز عبور", Read("password", "passwd") is { Length: > 0 } p ? p : credential.Length > 1 ? credential[1] : "");
        }
        if (server.Protocol == VpnProtocol.SSH)
        {
            Field("private_key", "Private key (optional)", "کلید خصوصی (اختیاری)", Read("private_key", "privatekey"), true);
            Field("private_key_passphrase", "Key passphrase", "رمز کلید خصوصی", Read("private_key_passphrase", "passphrase"));
            Field("host_key", "Server host key (optional)", "کلید میزبان سرور (اختیاری)", Read("host_key", "hostkey"));
            Field("client_version", "SSH client version", "نسخه کلاینت SSH", Read("client_version"));
        }
        if (server.Protocol == VpnProtocol.OpenVPN)
        {
            AddressBox.IsEnabled = PortBox.IsEnabled = false;
            Field("profile", "OpenVPN client profile (.ovpn)", "متن کامل پروفایل OpenVPN (.ovpn)", Read("profile"), true);
            CoreBadge.Text = "OpenVPN Community";
            ProtocolFields.Children.Add(new TextBlock { Style = (Style)FindResource("Text.Caption"), Text = Label("Requires OpenVPN Community and whole-system TUN mode.", "نیازمند OpenVPN Community و حالت تونل کل سیستم است."), TextWrapping = TextWrapping.Wrap });
        }
        if (server.Protocol == VpnProtocol.Dnstt)
        {
            PortBox.IsEnabled = false;
            Field("pubkey", "Server public key (64 hex characters)", "کلید عمومی سرور (۶۴ رقم هگز)", Read("pubkey", "public_key"));
            Field("resolver", "DNS over HTTPS resolver", "آدرس DNS روی HTTPS", Read("resolver") is {Length: > 0} r ? r : "https://cloudflare-dns.com/dns-query");
            Field("service", "Tunnel service: ssh / socks5", "سرویس پشت تونل: ssh / socks5", Read("service") is {Length: > 0} t ? t : "ssh");
            foreach (var item in new[] { ("ssh_user", "SSH username", "نام کاربری SSH"), ("ssh_password", "SSH password", "رمز SSH"), ("ssh_key_file", "SSH private-key file", "مسیر فایل کلید خصوصی SSH"), ("socks_user", "SOCKS username", "نام کاربری SOCKS"), ("socks_password", "SOCKS password", "رمز SOCKS") })
                Field(item.Item1, item.Item2, item.Item3, Read(item.Item1));
        }
        if (server.Protocol is VpnProtocol.Tuic or VpnProtocol.Hysteria2)
        {
            if (server.Protocol == VpnProtocol.Hysteria2) Field("password", "Authentication password", "رمز احراز هویت", server.Credential);
            Field("sni", "TLS server name (SNI)", "نام سرور TLS (SNI)", Read("sni", "peer"));
            Field("alpn", "ALPN (comma separated)", "ALPN (جداشده با کاما)", Read("alpn"));
            Field("insecure", "Skip certificate verification: true / false", "رد شدن از بررسی گواهی: true / false", Read("insecure", "allowInsecure"));
            if (server.Protocol == VpnProtocol.Tuic)
            {
                Field("congestion_control", "Congestion control: bbr / cubic / new_reno", "کنترل ازدحام: bbr / cubic / new_reno", Read("congestion_control"));
                Field("udp_relay_mode", "UDP relay: native / quic", "انتقال UDP: native / quic", Read("udp_relay_mode"));
            }
            else
            {
                Field("obfs", "Obfuscation: salamander (optional)", "مبهم‌سازی: salamander (اختیاری)", Read("obfs"));
                Field("obfs-password", "Obfuscation password", "رمز مبهم‌سازی", Read("obfs-password"));
                Field("upmbps", "Upload Mbps (optional)", "آپلود مگابیت (اختیاری)", Read("upmbps"));
                Field("downmbps", "Download Mbps (optional)", "دانلود مگابیت (اختیاری)", Read("downmbps"));
            }
        }
    }

    private Dictionary<string, string> CollectProtocolFields()
    {
        var result = new Dictionary<string, string>(_extraTransport, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in _protocolInputs) { result.Remove(entry.Key); if (entry.Value.Text.Length > 0) result[entry.Key] = entry.Value.Text; }
        // Remove aliases so clearing/editing a field cannot resurrect its old value.
        foreach (string alias in new[] { "username", "passwd", "privatekey", "passphrase", "hostkey", "id", "peer", "allowInsecure" }) result.Remove(alias);
        return result;
    }
    private string ProtocolCredential(Dictionary<string, string> values)
    {
        if (_original.Protocol is VpnProtocol.OpenVPN or VpnProtocol.SSH or VpnProtocol.Tuic)
            return values.GetValueOrDefault(_original.Protocol == VpnProtocol.Tuic ? "uuid" : "user", "") + ":" + values.GetValueOrDefault("password", "");
        return _original.Protocol == VpnProtocol.Hysteria2 ? values.GetValueOrDefault("password", "") : "";
    }
}

internal static class ProtocolEditorVisibility
{
    internal static void SetCollapsed(this object parent) { if (parent is UIElement element) element.Visibility = Visibility.Collapsed; }
}
