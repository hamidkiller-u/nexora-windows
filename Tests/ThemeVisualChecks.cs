using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Nexora.App.Localization;
using Nexora.App.ViewModels;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Application = System.Windows.Application;
using ListBox = System.Windows.Controls.ListBox;
using TextBlock = System.Windows.Controls.TextBlock;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Size = System.Windows.Size;

internal static class ThemeVisualChecks
{
    internal static void Render(string directory)
    {
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        Strings.Use(AppLanguage.English);
        foreach (var theme in AppTheme.All)
        {
            AppTheme.Apply(theme.Key, null);
            var selected = Row("selected", "United States · Selected");
            var pending = Row("pending", "Germany · Connecting");
            var connected = Row("connected", "Japan · Connected");
            pending.ApplyConnection(new ConnectionSnapshot { State = ConnectionState.Connecting, Server = pending.Server });
            connected.ApplyConnection(new ConnectionSnapshot { State = ConnectionState.Connected, Server = connected.Server });
            var list = new ListBox {
                Style = (Style)app.Resources["ListBox.Servers"],
                ItemsSource = new[] { selected, pending, connected }, SelectedIndex = 0,
                ItemTemplate = (DataTemplate)XamlReader.Parse("""
                <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><StackPanel MinWidth="300"><TextBlock Text="{Binding Name}" Foreground="{DynamicResource Brush.Text}" FontSize="15" FontWeight="SemiBold"/><TextBlock Text="{Binding ConnectionLabel}" Foreground="{DynamicResource Brush.TextMuted}" FontSize="12"/></StackPanel></DataTemplate>
                """)
            };
            var title = new TextBlock { Text = theme.Key + "  /  selected · connecting · connected", FontSize = 18, Margin = new Thickness(12), Foreground = (Brush)app.Resources["Brush.Text"] };
            var panel = new StackPanel(); panel.Children.Add(title); panel.Children.Add(list);
            var frame = new Border { Background = (Brush)app.Resources["Surface.Background"], Child = panel, Padding = new Thickness(18), Width = 600, Height = 330 };
            var window = new Window { Content = frame, DataContext = new { Settings = new { ServerLayout = ServerListLayout.SingleColumn } } };
            frame.Measure(new Size(600,330)); frame.Arrange(new Rect(0,0,600,330)); frame.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);
            var bitmap = new RenderTargetBitmap(600,330,96,96,PixelFormats.Pbgra32); bitmap.Render(frame);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(Path.Combine(directory,theme.Key+".png"))) encoder.Save(file);
            // Contrast assertions use the exact brushes applied by AppTheme, not its accent colour.
            foreach (var state in new[] { "Selected", "Connecting", "Connected" })
            {
                var foreground = ((SolidColorBrush)app.Resources["Brush." + state]).Color;
                var background = ((SolidColorBrush)app.Resources["Surface." + state]).Color;
                double a=Luminance(foreground), b=Luminance(background), ratio=(Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
                if(ratio<4.5) throw new Exception(theme.Key+" "+state+" contrast below 4.5:1: "+ratio);
            }
            window.Content=null;
            Console.WriteLine("PASS offscreen theme layout and status contrast: "+theme.Key);
        }
        app.Shutdown();
    }
    static ServerRowViewModel Row(string id,string name) => new(new VpnServer {Id=id,Name=name,Host="192.0.2.1",Port=443,Protocol=VpnProtocol.VLess});
    static double Luminance(Color color)
    {
        double C(byte x){double c=x/255.0;return c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);}
        return .2126*C(color.R)+.7152*C(color.G)+.0722*C(color.B);
    }
}
