using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.Views;
using Nexora.Core.Configuration;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;

internal static class TransferVisualChecks
{
    internal static void Render(string directory)
    {
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        foreach (var language in new[] { AppLanguage.Persian, AppLanguage.English })
        {
            Strings.Use(language);
            AppTheme.Apply(language == AppLanguage.Persian ? "ocean" : "daylight", null);
            var choices = new[] {
                new PortableSyncChoice { Name="اشتراک شخصی · Subscription", Detail=Strings.Get("Transfer.Subscription"), IsSource=true, IsSelected=true, Entry=new("https://subscription.example.invalid/Token", "اشتراک", true) },
                new PortableSyncChoice { Name="US 1.3 · Trojan", Detail=Strings.Get("Transfer.Config"), Entry=new("trojan://Synthetic@example.invalid:443#US", "Personal", false) } };
            var window = new PortableSyncWindow(choices, new(null,null,null,null,null));
            ((System.Windows.Controls.TextBox)window.FindName("DirectLinkBox")).Text = "https://subscription.example.invalid/OriginalLink";
            var root = (FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(740,740)); root.Arrange(new Rect(0,0,740,740)); root.UpdateLayout();
            foreach (var name in new[] { "send", "receive" })
            {
                if (name == "send")
                {
                    foreach (var button in FindButtons(root).Where(b => (string?)b.Content == Strings.Get("Transfer.Generate")))
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                else window.LoadInput(PortableSyncTransfer.Serialize(new(new[] {choices[0].Entry})));
                root.UpdateLayout(); Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);
                var bitmap = new RenderTargetBitmap(740,740,96,96,PixelFormats.Pbgra32); bitmap.Render(root);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output = File.Create(Path.Combine(directory, language + "-" + name + ".png")); encoder.Save(output);
            }
            window.Content = null;
            Console.WriteLine("PASS offscreen portable transfer UI: " + language);
        }
        app.Shutdown();
    }
    private static IEnumerable<Button> FindButtons(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root,i);
            if (child is Button button) yield return button;
            foreach (var buttonChild in FindButtons(child)) yield return buttonChild;
        }
    }
}
