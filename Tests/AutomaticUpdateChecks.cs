using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Nexora.App;
using Nexora.App.Localization;
using Nexora.App.Views;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Infrastructure.Update;

internal static partial class ProductVisualChecks
{
    public static void CheckAutomaticUpdates(string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new UpdateTestApp { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        Strings.Use(AppLanguage.English);
        var handler = new AutomaticFeed();
        using var client = new HttpClient(handler);
        var services = new ServiceCollection().AddSingleton(new UpdateService(client, new Logger()) { CheckTimeout = TimeSpan.FromMilliseconds(200) }).BuildServiceProvider();
        typeof(App).GetField("_services", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(app, services);
        int offers = 0, extraConfirmations = 0;
        var close = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        close.Tick += (_, _) => {
            foreach (var window in app.Windows.OfType<UpdateWindow>().ToArray()) { offers++; window.Close(); }
            foreach (var window in app.Windows.OfType<ConfirmWindow>().ToArray()) { extraConfirmations++; window.Close(); }
        };
        close.Start();
        var check = typeof(App).GetMethod("CheckForUpdateAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
        void Poll() { var task = (Task)check.Invoke(app, null)!; PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult(); }
        handler.Version = UpdateService.RunningVersion.ToString(3); Poll();
        if (offers != 0) throw new Exception("Current release was offered");
        handler.Version = "99.0.0"; Poll(); Poll();
        if (offers != 1 || handler.Calls != 3) throw new Exception($"Automatic update was missing or repeated: offers={offers}, calls={handler.Calls}");
        handler.Version = "99.0.1"; Poll();
        if (offers != 2) throw new Exception("A later release was not discovered while app stayed open");
        handler.Stall = true;
        var stalled = (Task)check.Invoke(app, null)!;
        var overlapping = (Task)check.Invoke(app, null)!;
        PumpUntil(() => stalled.IsCompleted && overlapping.IsCompleted);
        stalled.GetAwaiter().GetResult(); overlapping.GetAwaiter().GetResult();
        if (handler.Calls != 5) throw new Exception("Overlapping checks were not suppressed");
        handler.Stall = false; handler.Version = "99.0.2"; Poll();
        if (offers != 3) throw new Exception("A timed out check prevented later discovery");
        Console.WriteLine("PASS stalled manifest checks time out, overlapping checks are suppressed and later polling recovers");
        var timer = (DispatcherTimer)typeof(App).GetField("_releaseCheckTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(app)!;
        if (timer.Interval != TimeSpan.FromMinutes(2)) throw new Exception("Unexpected polling interval");
        close.Stop();
        var mandatory = new UpdateWindow(new UpdateService(client, new Logger()), new UpdateManifest { Version="99.0.2", Mandatory=true });
        if (((System.Windows.Controls.Button)mandatory.FindName("LaterButton")).Content?.ToString() != Strings.Get("AppUpdate.RequiredClose")) throw new Exception("Mandatory update allows deferral");
        mandatory.Close();
        app.MainWindow = null;
        close.Start();
        typeof(App).GetMethod("OfferUpdate", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(app,
            new object[] { new UpdateManifest { Version="99.0.3", Mandatory=true } });
        close.Stop();
        int beforeExitPoll = offers; Poll();
        if (extraConfirmations != 0 || offers != beforeExitPoll ||
            !(bool)typeof(App).GetField("_exiting",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(app)!)
            throw new Exception("Closing a required update opened another prompt or allowed a new offer during exit");
        Console.WriteLine("PASS closing a mandatory update enters exit once without a second confirmation or polling offer");
        typeof(App).GetField("_services", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(app, null);
        services.Dispose(); app.Shutdown();
        Console.WriteLine("PASS automatic discovery while open, optional deduplication, later release discovery, two-minute interval and mandatory exit label");
    }
    private sealed class AutomaticFeed : HttpMessageHandler
    {
        public string Version = ""; public int Calls; public bool Stall;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (Stall) await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new UpdateManifest { Version=Version, Url="https://example.invalid/setup.exe", Sha256=new string('a',64), Size=1024 }) };
        }
    }
    private sealed class UpdateTestApp : App
    {
        protected override void OnStartup(StartupEventArgs e) { }
        protected override void OnExit(ExitEventArgs e) { }
    }
}
