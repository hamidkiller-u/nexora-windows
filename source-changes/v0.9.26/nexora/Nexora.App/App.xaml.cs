using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.App.Views;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Selection;
using Nexora.Core.Vpn;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Logging;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Storage;
using Nexora.Infrastructure.Update;
using Nexora.Infrastructure.Vpn;

namespace Nexora.App;

public partial class App : Application
{
	private static class NativeMethods
	{
		public const int ShowRestore = 9;

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool SetForegroundWindow(nint window);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool ShowWindow(nint window, int command);
	}

	private ServiceProvider? _services;

	private ConnectionManager? _connection;

	private TrayPresence? _tray;

	private Mutex? _instanceLock;

	private const string InstanceName = "Global\\nexora-client-single-instance";

	private const string WakeName = "Global\\nexora-client-show-window";

	private EventWaitHandle? _wake;

	private RegisteredWaitHandle? _wakeRegistration;

	private bool _quitting;

	private bool _openOnPlans;

	private string? _installerToRun;

	private bool _restarting;

	private volatile bool _exiting;
    private readonly DispatcherTimer _releaseCheckTimer = new() { Interval = TimeSpan.FromMinutes(2) };
    private bool _checkingRelease;
    private bool _offeringRelease;
    private string? _lastAutomaticOffer;

	private void ShowMainWindow()
	{
		Window mainWindow = MainWindow;
		if (mainWindow != null)
		{
			Breadcrumb("showing window");
			mainWindow.Show();
			Breadcrumb("window shown");
			if (mainWindow.WindowState == WindowState.Minimized)
			{
				mainWindow.WindowState = WindowState.Normal;
			}
			mainWindow.Activate();
			mainWindow.Topmost = true;
			mainWindow.Topmost = false;
			mainWindow.Focus();
		}
	}

	private static void BringExistingWindowForward()
	{
		try
		{
			Process currentProcess = Process.GetCurrentProcess();
			Process[] processesByName = Process.GetProcessesByName(currentProcess.ProcessName);
			foreach (Process process in processesByName)
			{
				if (process.Id != currentProcess.Id && process.MainWindowHandle != IntPtr.Zero)
				{
					NativeMethods.ShowWindow(process.MainWindowHandle, 9);
					NativeMethods.SetForegroundWindow(process.MainWindowHandle);
					break;
				}
			}
		}
		catch (Exception)
		{
		}
	}

	protected override async void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		ShutdownMode = ShutdownMode.OnExplicitShutdown;
		Breadcrumb("before mutex");
		_instanceLock = new Mutex(initiallyOwned: true, "Global\\nexora-client-single-instance", out var createdNew);
		if (!createdNew)
		{
			try
			{
				if (EventWaitHandle.TryOpenExisting("Global\\nexora-client-show-window", out EventWaitHandle result))
				{
					using (result)
					{
						result.Set();
					}
				}
			}
			catch (Exception)
			{
			}
			BringExistingWindowForward();
			Shutdown();
			return;
		}
		try
		{
			_wake = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Global\\nexora-client-show-window");
			_wakeRegistration = ThreadPool.RegisterWaitForSingleObject(_wake, (object? _, bool _) =>
			{
				Dispatcher.BeginInvoke(new Action(ShowMainWindow));
			}, null, -1, executeOnlyOnce: false);
		}
		catch (Exception)
		{
		}
		AppPaths.CarryOverFormerData();
		DispatcherUnhandledException += OnDispatcherUnhandledException;
		AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
		_services = BuildServices();
		_connection = _services.GetRequiredService<ConnectionManager>();
		_connection.UseTunnelPrograms(new _003C_003Ez__ReadOnlyArray<string>(new string[3]
		{
			AppPaths.CoreExecutable,
			AppPaths.XrayExecutable,
			AppPaths.OpenVpnExecutable
		}));
		await _connection.RecoverFromUncleanShutdownAsync(CancellationToken.None);
		SystemEvents.SessionEnding += OnSessionEnding;
		AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
		Breadcrumb("before language");
		await EnsureLanguageChosenAsync();
		Breadcrumb("before edition");
		await EnsureEditionChosenAsync();
		if (_quitting)
		{
			return;
		}
		Breadcrumb("before startup-repair");
		_services.GetRequiredService<WindowsStartupRegistration>().RepairAfterRename();
		AppSettings appSettings = await _services.GetRequiredService<SettingsCoordinator>().UpdateAsync((AppSettings current) => current);
		Breadcrumb("before theme");
		AppTheme.Apply(appSettings.ThemeKey, appSettings.AccentColour, appSettings.CornerRoundness, appSettings.Density, appSettings.BorderWeight);
		Breadcrumb("before build-window");
		MainWindow window = _services.GetRequiredService<MainWindow>();
		Breadcrumb("window built");
		DashboardViewModel viewModel = _services.GetRequiredService<DashboardViewModel>();
		Breadcrumb("dashboard built");
		viewModel.ShowAccountEntry(false);
		Breadcrumb("entry shown");
		window.DataContext = viewModel;
		Breadcrumb("datacontext set");
		ApplyFlowDirection(window, Strings.Current.Language);
		Breadcrumb("flow applied");
		MainWindow = window;
		Breadcrumb("mainwindow set");
		_tray = new TrayPresence(_services.GetRequiredService<IAppLogger>());
		Breadcrumb("tray built");
		_tray.ShowRequested += (object? _, EventArgs _) =>
		{
			RestoreWindow(window);
		};
		_tray.QuitRequested += (object? _, EventArgs _) =>
		{
			window.QuitNow();
		};
		_tray.StateProvider = viewModel.TrayState;
		_tray.ModeRequested += (_, mode) => viewModel.Settings.SetModeCommand.Execute(mode);
		_tray.ToggleRequested += async (object? _, EventArgs _) =>
		{
			await viewModel.ToggleFromTrayAsync();
		};
		_tray.ServerRequested += async (object? _, string id) =>
		{
			await viewModel.ConnectFromTrayAsync(id);
		};
		viewModel.Settings.RestartRequested += (object? _, EventArgs _) =>
		{
			_restarting = true;
			window.QuitNow();
		};
		window.Tray = _tray;
        _tray.Show(announce: false);
		viewModel.Settings.UpdateAvailable += (object? _, UpdateManifest manifest) =>
		{
			OfferUpdate(manifest);
		};
        _releaseCheckTimer.Tick += async (_, _) => await CheckForUpdateAsync();
        _releaseCheckTimer.Start();

		window.Closed += (object? _, EventArgs _) =>
		{
			Shutdown();
		};
        window.Show();
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        await viewModel.InitialiseAsync();
        _ = CheckForUpdateAsync();
	}

	

	private void RestoreWindow(Window window)
	{
		window.Show();
		if (window.WindowState == WindowState.Minimized)
		{
			window.WindowState = WindowState.Normal;
		}
		window.Activate();
		_tray?.Show(announce: false);
	}

	internal static void Breadcrumb(string step)
	{
		try
		{
			string path = Path.Combine(AppPaths.DataDirectory, "startup.log");
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff}  {step}{Environment.NewLine}");
		}
		catch (Exception)
		{
		}
	}

	private static void ShowBetaNotice(Window owner)
	{
		// Start-up must never be blocked by a modal dialog: saved configurations load first
		// and the window is shown immediately. The beta notice stays available, not modal.
		if (true)
		{
			return;
		}
		if (!IsPreRelease())
		{
			return;
		}
		try
		{
			BetaNoticeWindow betaNoticeWindow = new BetaNoticeWindow();
			betaNoticeWindow.Owner = owner;
			betaNoticeWindow.ShowDialog();
		}
		catch (Exception)
		{
		}
	}

	private static bool IsPreRelease()
	{
		Version version = Assembly.GetExecutingAssembly().GetName().Version;
		if ((object)version != null)
		{
			return version.Major < 1;
		}
		return false;
	}

	private async Task EnsureEditionChosenAsync()
	{
		// This distribution is a standalone client; no licence or vendor account.
		await _services!.GetRequiredService<SettingsCoordinator>().UpdateAsync(current => current with
		{
			Edition = AppEdition.Free
		});
	}

	private async Task EnsureLanguageChosenAsync()
	{
		SettingsCoordinator coordinator = _services.GetRequiredService<SettingsCoordinator>();
		AppSettings appSettings = await coordinator.LoadAsync(CancellationToken.None);
		if (appSettings.Language != AppLanguage.NotSet)
		{
			ApplyLanguage(appSettings.Language);
			return;
		}
		LanguageWindow languageWindow = new LanguageWindow();
		languageWindow.ShowDialog();
		AppLanguage chosen = languageWindow.SelectedLanguage;
		if (chosen == AppLanguage.NotSet)
		{
			chosen = ((appSettings.Language == AppLanguage.NotSet) ? AppLanguage.Persian : appSettings.Language);
		}
		if (chosen != appSettings.Language)
		{
			await coordinator.UpdateAsync((AppSettings current) => current with
			{
				Language = chosen
			});
		}
		ApplyLanguage(chosen);
	}

	private static void ApplyLanguage(AppLanguage language)
	{
		CultureInfo cultureInfo = (CultureInfo.DefaultThreadCurrentCulture = (CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo((language == AppLanguage.Persian) ? "fa-IR" : "en-US")));
		Thread.CurrentThread.CurrentUICulture = cultureInfo;
		Thread.CurrentThread.CurrentCulture = cultureInfo;
		Strings.Use(language);
	}

	public static void ApplyFlowDirection(Window window, AppLanguage language)
	{
		FlowDirection flowDirection = ((language == AppLanguage.Persian) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
		window.FlowDirection = FlowDirection.LeftToRight;
		if (window.Content is FrameworkElement frameworkElement)
		{
			frameworkElement.FlowDirection = flowDirection;
		}
	}

	private static ServiceProvider BuildServices()
	{
		ServiceCollection services = new ServiceCollection();
		bool flag = string.Equals(Environment.GetEnvironmentVariable("NEXORA_LOG"), "debug", StringComparison.OrdinalIgnoreCase);
		FileAppLogger implementationInstance = new FileAppLogger(enabled: true, flag ? LogLevel.Debug : LogLevel.Information);
		((IServiceCollection)services).AddSingleton((IAppLogger)implementationInstance);
		services.AddSingleton(implementationInstance);
		services.AddHttpClient<UpdateService>((HttpClient client) =>
		{
			client.Timeout = TimeSpan.FromMinutes(5L);
			client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "nexora");
		});
		services.AddHttpClient<SubscriptionServerProvider>((HttpClient client) =>
		{
			client.Timeout = TimeSpan.FromSeconds(30L);
		}).ConfigurePrimaryHttpMessageHandler(sp => new SubscriptionHttpHandler(() => sp.GetRequiredService<SettingsCoordinator>().Current.HttpPort));
		services.AddSingleton<ISettingsStore, JsonSettingsStore>();
		services.AddSingleton<SettingsCoordinator>();
		services.AddSingleton<ISecureStorage, DpapiSecureStorage>();
		services.AddSingleton<ISystemProxyManager, WindowsSystemProxyManager>();
		services.AddSingleton<IHealthChecker>(sp => new HttpPingHealthChecker(sp.GetRequiredService<IAppLogger>(), () => sp.GetRequiredService<SettingsCoordinator>().Current.ToVpnOptions()));
		services.AddSingleton<IConnectivityVerifier, HttpConnectivityVerifier>();
		services.AddSingleton<IVpnEngine, SingBoxEngine>();
		services.AddSingleton<ServerScorer>();
		services.AddSingleton<ITrafficMeter, CoreTrafficMeter>();
		services.AddSingleton<IAppTrafficMeter, ClashAppTrafficMeter>();
		services.AddSingleton<IDnsManager, WindowsDnsManager>();
		services.AddSingleton<IKillSwitch, WindowsKillSwitch>();
		services.AddSingleton<WindowsStartupRegistration>();
		AdRules.OverridePath = Path.Combine(AppPaths.DataDirectory, "filter.rules");
		services.AddSingleton<ConnectionManager>();
		services.AddSingleton<DashboardViewModel>();
		services.AddSingleton<SettingsViewModel>();
		services.AddSingleton<SubscriptionsViewModel>();
		services.AddSingleton<MainWindow>();
		return services.BuildServiceProvider();
	}

	private void OnSessionEnding(object sender, SessionEndingEventArgs e)
	{
		TearDownQuietly();
	}

	private void OnProcessExit(object? sender, EventArgs e)
	{
		TearDownQuietly();
	}

	private void TearDownQuietly()
	{
		ConnectionManager connection = _connection;
		if (connection == null)
		{
			return;
		}
		try
		{
			connection.DisconnectAsync(CancellationToken.None).Wait(TimeSpan.FromSeconds(4L));
		}
		catch (Exception)
		{
		}
	}

	protected override void OnExit(ExitEventArgs e)
	{
		Breadcrumb("exit begins");
		_exiting = true;
        _releaseCheckTimer.Stop();
		SystemEvents.SessionEnding -= OnSessionEnding;
		AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
		_tray?.Dispose();
		try
		{
			ServiceProvider? services = _services;
			if (services != null)
			{
				services.GetService<DashboardViewModel>()?.CloseHistory();
			}
		}
		catch (Exception)
		{
		}
		if (_connection != null)
		{
			try
			{
				if (!Task.Factory.StartNew(() => _connection.DisposeAsync().AsTask(), CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default).Unwrap().Wait(TimeSpan.FromSeconds(15L)))
				{
					Breadcrumb("teardown timed out");
				}
			}
			catch (Exception exception)
			{
				ServiceProvider? services2 = _services;
				if (services2 != null)
				{
					services2.GetService<IAppLogger>()?.Log(LogLevel.Warning, "The connection could not be closed cleanly.", exception);
				}
			}
		}
		ServiceProvider? container = _services;
		if (container != null)
		{
			try
			{
				if (!DisposeServices(container, TimeSpan.FromSeconds(15L)))
				{
					Breadcrumb("service dispose timed out");
				}
			}
			catch (Exception exception2)
			{
				Breadcrumb("service dispose failed: " + exception2.GetType().Name);
			}
		}
		RelaunchIfAsked();
		RunInstallerIfAsked();
		base.OnExit(e);
	}

	// ConnectionManager implements only IAsyncDisposable, so disposing the container
	// synchronously throws "type only implements IAsyncDisposable" and used to put an
	// error dialog on screen every time the window was closed.
	public static bool DisposeServices(ServiceProvider? container, TimeSpan timeout)
	{
		if (container == null)
		{
			return true;
		}
		return container.DisposeAsync().AsTask().Wait(timeout);
	}

	private async Task CheckForUpdateAsync()
	{
		string updateManifestUrl = BrandingSource.Instance.UpdateManifestUrl;
		if (_checkingRelease || _offeringRelease || _exiting || string.IsNullOrWhiteSpace(updateManifestUrl) || _services == null)
		{
			return;
		}
        _checkingRelease = true;
		try
		{
			UpdateManifest updateManifest = await _services.GetRequiredService<UpdateService>().CheckAsync(updateManifestUrl, CancellationToken.None);
			Version version = Assembly.GetExecutingAssembly().GetName().Version;
			if (!_exiting && (object)updateManifest != null && (object)version != null && updateManifest.IsNewerThan(version) &&
                (_lastAutomaticOffer != updateManifest.Version || updateManifest.Mandatory))
			{
				_lastAutomaticOffer = updateManifest.Version;
                _tray?.Notify(Strings.Get("AppUpdate.Title"), Strings.Format("AppUpdate.AvailableVersion", updateManifest.Version));
				OfferUpdate(updateManifest);
			}
		}
		catch (Exception exception)
		{
			_services.GetService<IAppLogger>()?.Log(LogLevel.Debug, "The update check did not complete.", exception);
		}
        finally { _checkingRelease = false; }
	}

	private void OfferUpdate(UpdateManifest manifest)
	{
		if (_services == null || _offeringRelease || _exiting || !manifest.IsNewerThan(UpdateService.RunningVersion))
		{
			return;
		}
        _offeringRelease = true;
        try
        {
        if (manifest.Mandatory) ShowMainWindow();
		UpdateWindow updateWindow = new UpdateWindow(_services.GetRequiredService<UpdateService>(), manifest);
		Window mainWindow = MainWindow;
		updateWindow.Owner = ((mainWindow != null && mainWindow.IsVisible) ? mainWindow : null);
		UpdateWindow updateWindow2 = updateWindow;
		if (manifest.Mandatory)
		{
			updateWindow2.StartImmediately();
		}
		updateWindow2.ShowDialog();
		if (updateWindow2 != null && updateWindow2.InstallNow)
		{
			string downloadedPath = updateWindow2.DownloadedPath;
			if (downloadedPath != null)
			{
				_installerToRun = downloadedPath;
				if (RunInstallerIfAsked()) (MainWindow as MainWindow)?.QuitNow();
                else MessageBox.Show(Strings.Get("AppUpdate.Failed"), Strings.Get("AppUpdate.Title"));
				return;
			}
		}
		if (manifest.Mandatory)
		{
			// The update dialog already labels this action as closing the old app.
            _releaseCheckTimer.Stop();
            _exiting = true;
			(MainWindow as MainWindow)?.QuitNow();
		}
        }
        finally { _offeringRelease = false; }
	}

	private bool RunInstallerIfAsked()
	{
		if (_installerToRun == null || !File.Exists(_installerToRun))
		{
			return false;
		}
		string installerToRun = _installerToRun;
		_installerToRun = null;
		try
		{
			string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "nexora", "install.log");
			string relaunch = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "nexora.exe");
			string text = (installerToRun.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? UpdateService.ReplaceFilesAfterExitCommand(installerToRun, AppContext.BaseDirectory, log, Environment.ProcessId, relaunch) : UpdateService.InstallAfterExitCommand(installerToRun, log, Environment.ProcessId, relaunch));
			Breadcrumb("scheduling installer " + installerToRun);
			using var process = Process.Start(new ProcessStartInfo("powershell.exe")
			{
				Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " +
                    Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(text)),
                // The helper must not keep the app directory locked during a folder swap.
                WorkingDirectory = AppPaths.DataDirectory,
				UseShellExecute = false,
				CreateNoWindow = true
			});
                return process != null;
		}
		catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException)
		{
			ServiceProvider? services = _services;
			if (services != null)
			{
				services.GetService<IAppLogger>()?.Log(LogLevel.Warning, "The update installer could not be scheduled.", ex);
			}
		}
		return false;
	}

	private void RelaunchIfAsked()
	{
		if (!_restarting)
		{
			return;
		}
		try
		{
			_wakeRegistration?.Unregister(null);
			_wake?.Dispose();
			_instanceLock?.ReleaseMutex();
		}
		catch (ApplicationException)
		{
		}
		_instanceLock?.Dispose();
		_instanceLock = null;
		try
		{
			string processPath = Environment.ProcessPath;
			if (!string.IsNullOrEmpty(processPath))
			{
				Process.Start(new ProcessStartInfo(processPath)
				{
					UseShellExecute = true,
					WorkingDirectory = (Path.GetDirectoryName(processPath) ?? string.Empty)
				});
			}
		}
		catch (Exception ex2) when ((ex2 is Win32Exception || ex2 is InvalidOperationException || ex2 is IOException) ? true : false)
		{
			ServiceProvider? services = _services;
			if (services != null)
			{
				services.GetService<IAppLogger>()?.Log(LogLevel.Warning, "The application could not restart itself.", ex2);
			}
		}
	}

	private IAppLogger? TryGetLogger()
	{
		ServiceProvider? services = _services;
		if (services == null)
		{
			return null;
		}
		try
		{
			return services.GetService<IAppLogger>();
		}
		catch (ObjectDisposedException)
		{
			return null;
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		if (e.Exception is SettingsPersistenceException && MainWindow?.DataContext is DashboardViewModel dashboard)
		{
			dashboard.AddMessage = Strings.Get("Error.SettingsSave");
			dashboard.Settings.StatusMessage = Strings.Get("Error.SettingsSave");
			e.Handled = true;
			return;
		}
		ServiceProvider? services = _services;
		TryGetLogger()?.Log(LogLevel.Critical, "An unhandled UI exception occurred.", e.Exception);
		try
		{
			TearDownQuietly();
		}
		catch (Exception)
		{
		}
		if (!_exiting)
		{
			MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message + "\n\nThe tunnel has been stopped and your proxy settings restored.", "nexora", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
		e.Handled = true;
		Shutdown();
	}

	private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
	{
		ServiceProvider? services = _services;
		IAppLogger? appLogger = TryGetLogger();
		appLogger?.Log(LogLevel.Critical, "An unhandled background exception occurred.", e.ExceptionObject as Exception);
		try
		{
			_connection?.DisposeAsync().AsTask().GetAwaiter()
				.GetResult();
		}
		catch (Exception exception)
		{
			appLogger?.Log(LogLevel.Critical, "Emergency cleanup failed.", exception);
		}
	}
}
