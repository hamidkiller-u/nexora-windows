using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Nexora.App.Localization;
using Nexora.App.Views;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;
using Application = System.Windows.Application;
using TextBox = System.Windows.Controls.TextBox;

internal static partial class ProductVisualChecks
{
    internal static void CheckProtocolEditors(string directory)
    {
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        foreach (var language in new[] { AppLanguage.Persian, AppLanguage.English })
        {
            Strings.Use(language);
            foreach (var protocol in new[] { VpnProtocol.SSH, VpnProtocol.OpenVPN, VpnProtocol.Dnstt, VpnProtocol.Tuic, VpnProtocol.Hysteria2 })
            {
                var original = new VpnServer { Id = "editor", Name = "Synthetic", Host = "", Port = protocol == VpnProtocol.SSH ? 22 : protocol == VpnProtocol.OpenVPN ? 1194 : protocol == VpnProtocol.Dnstt ? 53 : 443, Protocol = protocol };
                var editor = new ConfigEditorWindow(original);
                var inputs = (Dictionary<string, TextBox>)typeof(ConfigEditorWindow).GetField("_protocolInputs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)!;
                ((TextBox)editor.FindName("AddressBox")).Text = "tunnel.example.invalid";
                void Set(string key, string value) { if (inputs.TryGetValue(key, out var box)) box.Text = value; }
                Set("user", "alice"); Set("uuid", "22222222-2222-4222-8222-222222222222"); Set("password", "secret:+ @/value");
                Set("pubkey", new string('a', 64)); Set("ssh_user", "alice"); Set("ssh_password", "ssh:secret");
                Set("sni", "tls.example.invalid"); Set("obfs", "salamander"); Set("obfs-password", "obfs:secret"); Set("upmbps", "10");
                const string profile = "client\ndev tun\nproto udp\nremote vpn.example.invalid 1194\nauth-user-pass\n";
                Set("profile", profile);
                var method = typeof(ConfigEditorWindow).GetMethod("Collect", BindingFlags.Instance | BindingFlags.NonPublic)!;
                object?[] arguments = { "" };
                var result = (VpnServer?)method.Invoke(editor, arguments);
                if (result == null) throw new Exception(protocol + " editor failed: " + arguments[0]);
                string link = ShareLinkBuilder.Build(result);
                if (!ShareLinkParser.TryParse(link, out var parsed, out string error) || parsed.Protocol != protocol) throw new Exception(protocol + " round trip: " + error);
                if (protocol == VpnProtocol.OpenVPN && (!((TextBox)editor.FindName("AddressBox")).IsEnabled || !parsed.Transport["profile"].Contains("remote tunnel.example.invalid 1194") || parsed.Credential != "alice:secret:+ @/value" || parsed.Host != "tunnel.example.invalid")) throw new Exception("OpenVPN manual endpoint edit/profile credentials lost");
                if (protocol == VpnProtocol.Dnstt && !DnsttTunnelOptions.TryRead(parsed, out _, out error)) throw new Exception(error);
                if (protocol == VpnProtocol.SSH && parsed.Transport["password"] != "secret:+ @/value") throw new Exception("SSH password damaged");
                if (protocol == VpnProtocol.Tuic && parsed.Transport["uuid"] != "22222222-2222-4222-8222-222222222222") throw new Exception("TUIC UUID lost");
                if (protocol == VpnProtocol.Hysteria2 && parsed.Transport["obfs-password"] != "obfs:secret") throw new Exception("Hysteria2 obfuscation lost");
                Draw((FrameworkElement)editor.Content, 672, 720, Path.Combine(directory, protocol + "-" + language + ".png"));
                Console.WriteLine("PASS manual editor and parameter round trip: " + protocol + " / " + language);
                editor.Close();
            }
        }
        var add = new AddSourceWindow();
        var manual = (System.Windows.Controls.ComboBox)add.FindName("ManualProtocolBox");
        if (manual.Items.Count != 3 || manual.Items.Cast<System.Windows.Controls.ComboBoxItem>().Any(x => x.Content?.ToString() is "TUIC" or "Hysteria2")) throw new Exception("QUIC protocols still appear in manual add");
        string droppedProfile = Path.Combine(directory, "dropped.ovpn");
        File.WriteAllText(droppedProfile, "client\ndev tun\nremote vpn.example.invalid 1194\n");
        if (!add.AllowDrop) throw new Exception("Add dialog does not accept files");
        typeof(AddSourceWindow).GetMethod("LoadConfigFile", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(add, new object[] { droppedProfile });
        if (!OpenVpnProfileParser.TryParse(add.SourceText, out _, out _)) throw new Exception("OpenVPN file was not detected by the add window");
        add.Close();
        Console.WriteLine("PASS manual protocol choices and OpenVPN file import in drop-enabled dialog");
        app.Shutdown();
    }
}
