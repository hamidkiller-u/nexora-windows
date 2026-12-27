using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.Views;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Network;

namespace Nexora.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject, IDisposable
{
	private readonly ConnectionManager _connection;

	private readonly SubscriptionServerProvider _servers;

	private readonly IHealthChecker _health;

	private readonly SettingsCoordinator _settingsCoordinator;

	private readonly IAppLogger _logger;

	private readonly Dictionary<string, ServerHealth> _healthByServerId = new Dictionary<string, ServerHealth>(StringComparer.Ordinal);

	private readonly DispatcherTimer _sessionTimer;

	private readonly DispatcherTimer _autoUpdateTimer;

	private AppSettings _settings = AppSettings.Default;

	private CancellationTokenSource? _refreshCts;

	private bool _disposed;


	private readonly DispatcherTimer _proxyGuard;

	private int _proxyLost;

	private readonly List<ServerRowViewModel> _allRows = new List<ServerRowViewModel>();

	[ObservableProperty]
	private ServerRowViewModel? _selectedServer;

	[ObservableProperty]
	private long _bytesDownloaded;

	[ObservableProperty]
	private long _bytesUploaded;

	[ObservableProperty]
	private string? _clipboardOffer;

	private string _clipboardText = string.Empty;

	[ObservableProperty]
	private bool _shareCopied;

	[ObservableProperty]
	private string _usageToday = "—";

	[ObservableProperty]
	private string _usageWeek = "—";

	[ObservableProperty]
	private string _usageMonth = "—";

	private DateTimeOffset _usageSavedAt = DateTimeOffset.MinValue;

	[ObservableProperty]
	private string _usageBusiest = "—";

	[ObservableProperty]
	private string _usageAverage = "—";

	[ObservableProperty]
	private bool _hasUsage;

	[ObservableProperty]
	private UsageDetailViewModel? _selectedBar;

	[ObservableProperty]
	private string _chartSpan = string.Empty;

	[ObservableProperty]
	private bool _showDownloadLine = true;

	[ObservableProperty]
	private bool _showUploadLine = true;

	[ObservableProperty]
	private bool _hasSessions;

	[ObservableProperty]
	private string _sessionFailureNotice = string.Empty;
	private string _copyNotice = string.Empty;

	private long _sessionDownloaded;

	private long _sessionUploaded;

	private ConnectionState _historyState;

	[ObservableProperty]
	private bool _hasServerUsage;

	[ObservableProperty]
	private int _appUsageDays = 7;

	[ObservableProperty]
	private bool _hasAppUsage;

	[ObservableProperty]
	private string _appUsageTotal = "—";

	[ObservableProperty]
	private string _appUsageCount = "—";

	[ObservableProperty]
	private string _appUsageLeader = "—";

	[ObservableProperty]
	private string _appUsageLeaderShare = string.Empty;

	[ObservableProperty]
	private string _appUsageLiveCount = string.Empty;

	[ObservableProperty]
	private string _appUsageUnavailable = string.Empty;

	private DateTimeOffset _appUsageSavedAt = DateTimeOffset.MinValue;

	private readonly HashSet<string> _liveProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	[ObservableProperty]
	private string _exitAddress = string.Empty;

	[ObservableProperty]
	private string _exitCountry = string.Empty;

	[ObservableProperty]
	private bool _isCheckingExit;

	[ObservableProperty]
	private bool _isExitVisible;

	private ConnectionState _exitCheckedFor = ConnectionState.Preparing;

	private int _exitGeneration;
    private DateTimeOffset _exitFetchedAt = DateTimeOffset.MinValue;

	private static readonly TimeSpan RetryExitAfter = TimeSpan.FromSeconds(15L);

	private static readonly TimeSpan RecheckExitAfter = TimeSpan.FromSeconds(60L);

	[ObservableProperty]
	private bool _routeIranDirect;

	[ObservableProperty]
	private bool _failoverEnabled;

	private bool _failingOver;

	private readonly HashSet<string> _failoverTried = new HashSet<string>(StringComparer.Ordinal);

	[ObservableProperty]
	private bool _killSwitch = true;

	[ObservableProperty]
	private string _statusText = Strings.Get("Status.Disconnected");

	[ObservableProperty]
	private string _statusDetail = Strings.Get("Detail.ChooseServer");

	[ObservableProperty]
	private bool _isBusy;

	[ObservableProperty]
	private string _busyMessage = string.Empty;

	[ObservableProperty]
	private string? _errorMessage;

	[ObservableProperty]
	private ConnectionState _state;

	[ObservableProperty]
	private string _latencyText = "—";

	[ObservableProperty]
	private string _currentServerText = "—";

	[ObservableProperty]
	private bool _isRefreshing;

	[ObservableProperty]
	private string _lastRefreshText = string.Empty;

	[ObservableProperty]
	private string _lastDiagnostic = string.Empty;

	[ObservableProperty]
	private string _shareAddress = string.Empty;

	[ObservableProperty]
	private bool _isSharingEnabled;

	[ObservableProperty]
	private bool _showAutoUpdateSuggestion;

	[ObservableProperty]
	private bool _isAddOpen;

	[ObservableProperty]
	private string _newSource = string.Empty;

	[ObservableProperty]
	private string? _addMessage;

	[ObservableProperty]
	private bool _autoUpdateEnabled;

	[ObservableProperty]
	private int _autoUpdateHours = 6;

	[ObservableProperty]
	private string _customHours = string.Empty;

	[ObservableProperty]
	private int _selectedInterval = 6;

	[ObservableProperty]
	private bool _intervalConfirmed;

	private bool _movingIntervalEntry;

	[ObservableProperty]
	private bool _isUpdatePanelOpen;

	[ObservableProperty]
	private string? _selectedSourceId;

	[ObservableProperty]
	private ConnectButtonShape _connectShape;

	[ObservableProperty]
	private double _connectSize = 168.0;

	[ObservableProperty]
	private bool _sortByName;

	[ObservableProperty]
	private bool _sortDescending;

	[ObservableProperty]
	private bool _useCustomOrder;

	[ObservableProperty]
	private bool _needsReconnect;

	[ObservableProperty]
	private bool _hasQuickServers;

	[ObservableProperty]
	private string _todayTotal = "—";

	[ObservableProperty]
	[NotifyPropertyChangedFor("AllowOwnSources")]
	[NotifyPropertyChangedFor("EmptyServersText")]
	[NotifyPropertyChangedFor("ShowBuyBanner")]
	private bool _isSubscription;

	private bool _refetching;

	[ObservableProperty]
	private int _navIndex;

	[ObservableProperty]
	private bool _navRailPinned;

	private const int AccountTabIndex = 4;

	private bool _loadingAccount;

	private List<string> _customOrder = new List<string>();

	private bool _revertingSelection;

	[ObservableProperty]
	private bool _isTunSelected;

	[ObservableProperty]
	private bool _bestServerOnTop;

	private int _dragStartedAt = -1;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<UsageBarViewModel?>? openBarCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string>? setAppUsageDaysCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? toggleExitVisibleCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? reconnectCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? toggleKillSwitchCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? quickConnectCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? switchToSubscriptionCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? toggleNavRailCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? showPlansCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? buyCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? licenceCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? buyOrRenewCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? renewNowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<int>? goToCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? refreshServersCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? updateSubscriptionsCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? toggleConnectionCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? connectBestCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<string?>? sortByCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? addSourceCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? editServerCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? acceptClipboardCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? dismissClipboardCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? copyShareAddressCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? moveUpCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? moveDownCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? toggleFavouriteCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<SourceFilterViewModel?>? removeSourceCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? selectSourceCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<ServerRowViewModel?>? pingOneCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<object?>? setAutoUpdateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? confirmIntervalCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<SourceFilterViewModel?>? editSourceCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? acceptAutoUpdateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? dismissAutoUpdateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? connectToLastCommand;



	public SettingsViewModel Settings { get; }

	public SubscriptionsViewModel Subscriptions { get; }

	public ObservableCollection<ServerRowViewModel> Servers { get; } = new ObservableCollection<ServerRowViewModel>();

	public ObservableCollection<SourceFilterViewModel> SourceFilters { get; } = new ObservableCollection<SourceFilterViewModel>();

	public IReadOnlyList<int> UpdateIntervals { get; } = new _003C_003Ez__ReadOnlyArray<int>(new int[4] { 6, 12, 24, 0 });

	public string DownloadNumber
	{
		get
		{
			if (!IsConnected)
			{
				return "—";
			}
			return ByteSize.Number(BytesDownloaded);
		}
	}

	public string DownloadUnit
	{
		get
		{
			if (!IsConnected)
			{
				return string.Empty;
			}
			return ByteSize.Unit(BytesDownloaded);
		}
	}

	public string UploadNumber
	{
		get
		{
			if (!IsConnected)
			{
				return "—";
			}
			return ByteSize.Number(BytesUploaded);
		}
	}

	public string UploadUnit
	{
		get
		{
			if (!IsConnected)
			{
				return string.Empty;
			}
			return ByteSize.Unit(BytesUploaded);
		}
	}

	public ObservableCollection<UsageBarViewModel> UsageBars { get; } = new ObservableCollection<UsageBarViewModel>();

	public SpeedGraph Speed { get; } = new SpeedGraph();

	public ObservableCollection<SessionRowViewModel> Sessions { get; } = new ObservableCollection<SessionRowViewModel>();

	public ObservableCollection<ServerUsageRowViewModel> TopServers { get; } = new ObservableCollection<ServerUsageRowViewModel>();
    public string UsagePeriodTotal => FormatUsageBytes(UsageBars.Sum(b => b.Downloaded + b.Uploaded));
    public string UsagePeriodDownloaded => FormatUsageBytes(UsageBars.Sum(b => b.Downloaded));
    public string UsagePeriodUploaded => FormatUsageBytes(UsageBars.Sum(b => b.Uploaded));
    public string UsagePeakLabel => Strings.Get(AppUsageDays == 1 ? "Usage.BusiestHour" : "Usage.Busiest");
    public string UsageAverageLabel => Strings.Get(AppUsageDays == 1 ? "Usage.HourlyAverage" : "Usage.Average");
    private static string FormatUsageBytes(long bytes) => ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes);
    private void RefreshUsageSummary()
    {
        foreach (var name in new[] { nameof(UsagePeriodTotal), nameof(UsagePeriodDownloaded), nameof(UsagePeriodUploaded), nameof(UsagePeakLabel), nameof(UsageAverageLabel) })
            OnPropertyChanged(name);
        if (SelectedBar is { } selected)
        {
            var bar = UsageBars.FirstOrDefault(b => b.Date == selected.Key);
            SelectedBar = bar == null ? null : DescribeBar(bar);
        }
    }

	public ObservableCollection<AppUsageRowViewModel> TopApps { get; } = new ObservableCollection<AppUsageRowViewModel>();

	public bool AppUsageIsToday => AppUsageDays == 1;

	public bool AppUsageIsWeek => AppUsageDays == 7;

	public bool AppUsageIsMonth => AppUsageDays == 30;

	public bool CanAttributeUsage
	{
		get
		{
			VpnServer vpnServer = SelectedServer?.Server ?? _connection.Snapshot.Server;
			if ((object)vpnServer == null)
			{
				return true;
			}
			if (CoreSelector.SelectFor(vpnServer) == VpnCoreKind.Xray)
			{
				return Settings.IsTunMode;
			}
			return true;
		}
	}

	public string ExitAddressText
	{
		get
		{
			if (ExitAddress.Length != 0)
			{
				if (!IsExitVisible)
				{
					return new string('•', Math.Min(ExitAddress.Length, 15));
				}
				return ExitAddress;
			}
			return Strings.Get(IsCheckingExit ? "Exit.Looking" : "Exit.Unknown");
		}
	}

	public string ExitToggleText => Strings.Get(IsExitVisible ? "Exit.Hide" : "Exit.Show");

	public bool IsCustomInterval => SelectedInterval == 0;

	public bool ShowIntervalConfirm
	{
		get
		{
			if (IsCustomInterval)
			{
				return !IntervalConfirmed;
			}
			return false;
		}
	}

	public string IntervalSummary
	{
		get
		{
			int num = Math.Clamp(AutoUpdateHours, 1, 999);
			if (num != 1)
			{
				return Strings.Format("Update.Hours", num);
			}
			return Strings.Get("Update.OneHour");
		}
	}

	public ICollectionView ServerView { get; }


	public ObservableCollection<ServerRowViewModel> QuickServers { get; } = new ObservableCollection<ServerRowViewModel>();

	public ObservableCollection<NavEntryViewModel> NavEntries { get; } = new ObservableCollection<NavEntryViewModel>
	{
		new NavEntryViewModel(0, "Nav.Servers", "\ud83d\uddfa"),
		new NavEntryViewModel(1, "Nav.Usage", "\ud83d\udcca"),
		new NavEntryViewModel(2, "Nav.Look", "\ud83c\udfa8"),
		new NavEntryViewModel(3, "Nav.Settings", "⚙")
	};

	public bool ShowBuyBanner => false;

	public string EmptyServersText => Strings.Get(IsSubscription ? "Servers.EmptyPaid" : "Servers.Empty");

	public bool HasSeveralSources => EditionSources.Count > 1;

	public bool AllowOwnSources
	{
		get
		{
			if (!IsSubscription)
			{
				return Branding.Current.AllowManualSources;
			}
			return false;
		}
	}

	private AppEdition CurrentEdition
	{
		get
		{
			if (!IsSubscription)
			{
				return AppEdition.Free;
			}
			return AppEdition.Subscription;
		}
	}

	private IReadOnlyList<SubscriptionSource> EditionSources => _settingsCoordinator.Current.SourcesFor(CurrentEdition);



	public int TabIndex
	{
		get
		{
			return NavIndex;
		}
		set
		{
			NavIndex = value;
		}
	}

    private bool _useOriginalServerOrder;
    public int SelectedSortIndex
    {
        get => UseCustomOrder || _useOriginalServerOrder ? 4 : SortByName ? (SortDescending ? 3 : 2) : (SortDescending ? 1 : 0);
        set
        {
            if (value == SelectedSortIndex || value < 0 || value > 4) return;
            SortByCommand.Execute(new[] { "ping-asc", "ping-desc", "name-asc", "name-desc", "original" }[value]);
        }
    }

    private void RaiseSortState()
    {
        OnPropertyChanged(nameof(SelectedSortIndex));
        OnPropertyChanged(nameof(NameSortGlyph));
        OnPropertyChanged(nameof(PingSortGlyph));
    }

	public string NameSortGlyph
	{
		get
		{
			if (!SortByName || UseCustomOrder || _useOriginalServerOrder)
			{
				return string.Empty;
			}
			if (!SortDescending)
			{
				return "▲";
			}
			return "▼";
		}
	}

	public string PingSortGlyph
	{
		get
		{
			if (!SortByName && !UseCustomOrder && !_useOriginalServerOrder)
			{
				if (!SortDescending)
				{
					return "▲";
				}
				return "▼";
			}
			return string.Empty;
		}
	}

	public bool IsConnected => State == ConnectionState.Connected;

	public bool IsBusyConnecting
	{
		get
		{
			ConnectionState state = State;
			if ((uint)(state - 1) <= 1u || (uint)(state - 4) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	public bool CanConnect
	{
		get
		{
			ConnectionState state = State;
			if (state == ConnectionState.Disconnected || state == ConnectionState.Faulted)
			{
				return true;
			}
			return false;
		}
	}

    public bool CanCancelConnecting => State is ConnectionState.Preparing or ConnectionState.Connecting or ConnectionState.Reconnecting;

    public IAsyncRelayCommand CancelConnectionCommand => cancelConnectionCommand ??= new AsyncRelayCommand(async () =>
    {
        await _connection.DisconnectAsync(CancellationToken.None);
    });
    private AsyncRelayCommand? cancelConnectionCommand;

    internal void RefreshReconnectRequirement()
    {
        NeedsReconnect = State is ConnectionState.Connected or ConnectionState.Reconnecting &&
            _connection.ActiveOptions is { } active && !active.EquivalentForConnection(_settingsCoordinator.Current.ToVpnOptions());
    }

	public bool CanChangeServer
	{
		get
		{
			ConnectionState state = State;
			bool flag = (((uint)(state - 1) <= 1u || state == ConnectionState.Disconnecting) ? true : false);
			return !flag;
		}
	}

	public string ServerListLockReason
	{
		get
		{
			if (!CanChangeServer)
			{
				return Strings.Get("Servers.Locked");
			}
			return string.Empty;
		}
	}

	public string ConnectButtonText
	{
		get
		{
			switch (State)
			{
			case ConnectionState.Connected:
                return Strings.Get(SelectedServer != null && SelectedServer.Server.Id != _connection.Snapshot.Server?.Id ? "Transfer.ConnectSelected" : "Disconnect");
			case ConnectionState.Preparing:
			case ConnectionState.Connecting:
				return Strings.Get("Connect.Cancel");
			case ConnectionState.Reconnecting:
				return Strings.Get("Connect.Cancel");
			case ConnectionState.Disconnecting:
				return Strings.Get("Disconnecting");
            case ConnectionState.Faulted when _connection.IsKillSwitchEngaged:
                return Strings.Get("KillSwitch.Release");
			default:
				return Strings.Get("Connect");
			}
		}
	}

	public string SessionDuration
	{
		get
		{
			TimeSpan? timeSpan = _connection.Snapshot.SessionDuration(DateTimeOffset.UtcNow);
			if (timeSpan.HasValue)
			{
				return $"{timeSpan.Value:hh\\:mm\\:ss}";
			}
			return "—";
		}
	}

	public bool IsArranging { get; private set; }

	public bool CanConfirmInterval
	{
		get
		{
			if (int.TryParse(CustomHours, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				if (result >= 1)
				{
					return result <= 168;
				}
				return false;
			}
			return false;
		}
	}

	public string LastServerName
	{
		get
		{
			string lastServerName = _settings.LastServerName;
			if (lastServerName == null || lastServerName.Length <= 0)
			{
				return "—";
			}
			return lastServerName;
		}
	}

	public bool HasLastServer
	{
		get
		{
			string lastServerId = _settings.LastServerId;
			if (lastServerId != null && lastServerId.Length > 0)
			{
				return !IsConnected;
			}
			return false;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ServerRowViewModel? SelectedServer
	{
		get
		{
			return _selectedServer;
		}
		set
		{
			if (!EqualityComparer<ServerRowViewModel>.Default.Equals(_selectedServer, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedServer);
				_selectedServer = value;
				OnSelectedServerChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedServer);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public long BytesDownloaded
	{
		get
		{
			return _bytesDownloaded;
		}
		set
		{
			if (!EqualityComparer<long>.Default.Equals(_bytesDownloaded, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BytesDownloaded);
				_bytesDownloaded = value;
				OnBytesDownloadedChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BytesDownloaded);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public long BytesUploaded
	{
		get
		{
			return _bytesUploaded;
		}
		set
		{
			if (!EqualityComparer<long>.Default.Equals(_bytesUploaded, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BytesUploaded);
				_bytesUploaded = value;
				OnBytesUploadedChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BytesUploaded);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? ClipboardOffer
	{
		get
		{
			return _clipboardOffer;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_clipboardOffer, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ClipboardOffer);
				_clipboardOffer = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ClipboardOffer);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShareCopied
	{
		get
		{
			return _shareCopied;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_shareCopied, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShareCopied);
				_shareCopied = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShareCopied);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UsageToday
	{
		get
		{
			return _usageToday;
		}
		[MemberNotNull("_usageToday")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_usageToday, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UsageToday);
				_usageToday = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UsageToday);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UsageWeek
	{
		get
		{
			return _usageWeek;
		}
		[MemberNotNull("_usageWeek")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_usageWeek, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UsageWeek);
				_usageWeek = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UsageWeek);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UsageMonth
	{
		get
		{
			return _usageMonth;
		}
		[MemberNotNull("_usageMonth")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_usageMonth, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UsageMonth);
				_usageMonth = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UsageMonth);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UsageBusiest
	{
		get
		{
			return _usageBusiest;
		}
		[MemberNotNull("_usageBusiest")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_usageBusiest, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UsageBusiest);
				_usageBusiest = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UsageBusiest);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UsageAverage
	{
		get
		{
			return _usageAverage;
		}
		[MemberNotNull("_usageAverage")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_usageAverage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UsageAverage);
				_usageAverage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UsageAverage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasUsage
	{
		get
		{
			return _hasUsage;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasUsage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasUsage);
				_hasUsage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasUsage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public UsageDetailViewModel? SelectedBar
	{
		get
		{
			return _selectedBar;
		}
		set
		{
			if (!EqualityComparer<UsageDetailViewModel>.Default.Equals(_selectedBar, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedBar);
				_selectedBar = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedBar);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChartSpan
	{
		get
		{
			return _chartSpan;
		}
		[MemberNotNull("_chartSpan")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chartSpan, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChartSpan);
				_chartSpan = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChartSpan);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShowDownloadLine
	{
		get
		{
			return _showDownloadLine;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_showDownloadLine, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShowDownloadLine);
				_showDownloadLine = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShowDownloadLine);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShowUploadLine
	{
		get
		{
			return _showUploadLine;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_showUploadLine, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShowUploadLine);
				_showUploadLine = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShowUploadLine);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasSessions
	{
		get
		{
			return _hasSessions;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasSessions, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasSessions);
				_hasSessions = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasSessions);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string SessionFailureNotice
	{
		get
		{
			return _sessionFailureNotice;
		}
		[MemberNotNull("_sessionFailureNotice")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_sessionFailureNotice, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SessionFailureNotice);
				_sessionFailureNotice = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SessionFailureNotice);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasServerUsage
	{
		get
		{
			return _hasServerUsage;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasServerUsage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasServerUsage);
				_hasServerUsage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasServerUsage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int AppUsageDays
	{
		get
		{
			return _appUsageDays;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_appUsageDays, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageDays);
				_appUsageDays = value;
				OnAppUsageDaysChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageDays);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasAppUsage
	{
		get
		{
			return _hasAppUsage;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasAppUsage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasAppUsage);
				_hasAppUsage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasAppUsage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageTotal
	{
		get
		{
			return _appUsageTotal;
		}
		[MemberNotNull("_appUsageTotal")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageTotal, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageTotal);
				_appUsageTotal = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageTotal);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageCount
	{
		get
		{
			return _appUsageCount;
		}
		[MemberNotNull("_appUsageCount")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageCount);
				_appUsageCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageCount);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageLeader
	{
		get
		{
			return _appUsageLeader;
		}
		[MemberNotNull("_appUsageLeader")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageLeader, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageLeader);
				_appUsageLeader = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageLeader);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageLeaderShare
	{
		get
		{
			return _appUsageLeaderShare;
		}
		[MemberNotNull("_appUsageLeaderShare")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageLeaderShare, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageLeaderShare);
				_appUsageLeaderShare = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageLeaderShare);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageLiveCount
	{
		get
		{
			return _appUsageLiveCount;
		}
		[MemberNotNull("_appUsageLiveCount")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageLiveCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageLiveCount);
				_appUsageLiveCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageLiveCount);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AppUsageUnavailable
	{
		get
		{
			return _appUsageUnavailable;
		}
		[MemberNotNull("_appUsageUnavailable")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_appUsageUnavailable, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AppUsageUnavailable);
				_appUsageUnavailable = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AppUsageUnavailable);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ExitAddress
	{
		get
		{
			return _exitAddress;
		}
		[MemberNotNull("_exitAddress")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_exitAddress, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ExitAddress);
				_exitAddress = value;
				OnExitAddressChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ExitAddress);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ExitCountry
	{
		get
		{
			return _exitCountry;
		}
		[MemberNotNull("_exitCountry")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_exitCountry, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ExitCountry);
				_exitCountry = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ExitCountry);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCheckingExit
	{
		get
		{
			return _isCheckingExit;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCheckingExit, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCheckingExit);
				_isCheckingExit = value;
				OnIsCheckingExitChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCheckingExit);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsExitVisible
	{
		get
		{
			return _isExitVisible;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isExitVisible, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsExitVisible);
				_isExitVisible = value;
				OnIsExitVisibleChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsExitVisible);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool RouteIranDirect
	{
		get
		{
			return _routeIranDirect;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_routeIranDirect, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.RouteIranDirect);
				_routeIranDirect = value;
				OnRouteIranDirectChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.RouteIranDirect);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool FailoverEnabled
	{
		get
		{
			return _failoverEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_failoverEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.FailoverEnabled);
				_failoverEnabled = value;
				OnFailoverEnabledChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.FailoverEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool KillSwitch
	{
		get
		{
			return _killSwitch;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_killSwitch, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KillSwitch);
				_killSwitch = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KillSwitch);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string StatusText
	{
		get
		{
			return _statusText;
		}
		[MemberNotNull("_statusText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusText);
				_statusText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string StatusDetail
	{
		get
		{
			return _statusDetail;
		}
		[MemberNotNull("_statusDetail")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusDetail, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusDetail);
				_statusDetail = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusDetail);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsBusy
	{
		get
		{
			return _isBusy;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isBusy, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsBusy);
				_isBusy = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsBusy);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string BusyMessage
	{
		get
		{
			return _busyMessage;
		}
		[MemberNotNull("_busyMessage")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_busyMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BusyMessage);
				_busyMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BusyMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? ErrorMessage
	{
		get
		{
			return _errorMessage;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_errorMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ErrorMessage);
				_errorMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ErrorMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ConnectionState State
	{
		get
		{
			return _state;
		}
		set
		{
			if (!EqualityComparer<ConnectionState>.Default.Equals(_state, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.State);
				_state = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.State);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string LatencyText
	{
		get
		{
			return _latencyText;
		}
		[MemberNotNull("_latencyText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_latencyText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LatencyText);
				_latencyText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LatencyText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string CurrentServerText
	{
		get
		{
			return _currentServerText;
		}
		[MemberNotNull("_currentServerText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_currentServerText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CurrentServerText);
				_currentServerText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CurrentServerText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsRefreshing
	{
		get
		{
			return _isRefreshing;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isRefreshing, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsRefreshing);
				_isRefreshing = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsRefreshing);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string LastRefreshText
	{
		get
		{
			return _lastRefreshText;
		}
		[MemberNotNull("_lastRefreshText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_lastRefreshText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LastRefreshText);
				_lastRefreshText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LastRefreshText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string LastDiagnostic
	{
		get
		{
			return _lastDiagnostic;
		}
		[MemberNotNull("_lastDiagnostic")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_lastDiagnostic, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LastDiagnostic);
				_lastDiagnostic = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LastDiagnostic);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ShareAddress
	{
		get
		{
			return _shareAddress;
		}
		[MemberNotNull("_shareAddress")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_shareAddress, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShareAddress);
				_shareAddress = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShareAddress);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSharingEnabled
	{
		get
		{
			return _isSharingEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSharingEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSharingEnabled);
				_isSharingEnabled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSharingEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShowAutoUpdateSuggestion
	{
		get
		{
			return _showAutoUpdateSuggestion;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_showAutoUpdateSuggestion, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShowAutoUpdateSuggestion);
				_showAutoUpdateSuggestion = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShowAutoUpdateSuggestion);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsAddOpen
	{
		get
		{
			return _isAddOpen;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isAddOpen, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsAddOpen);
				_isAddOpen = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsAddOpen);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string NewSource
	{
		get
		{
			return _newSource;
		}
		[MemberNotNull("_newSource")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_newSource, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NewSource);
				_newSource = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NewSource);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? AddMessage
	{
		get
		{
			return _addMessage;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_addMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AddMessage);
				_addMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AddMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool AutoUpdateEnabled
	{
		get
		{
			return _autoUpdateEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_autoUpdateEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AutoUpdateEnabled);
				_autoUpdateEnabled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AutoUpdateEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int AutoUpdateHours
	{
		get
		{
			return _autoUpdateHours;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_autoUpdateHours, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AutoUpdateHours);
				_autoUpdateHours = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AutoUpdateHours);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string CustomHours
	{
		get
		{
			return _customHours;
		}
		[MemberNotNull("_customHours")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_customHours, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CustomHours);
				_customHours = value;
				OnCustomHoursChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CustomHours);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int SelectedInterval
	{
		get
		{
			return _selectedInterval;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_selectedInterval, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedInterval);
				_selectedInterval = value;
				OnSelectedIntervalChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedInterval);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IntervalConfirmed
	{
		get
		{
			return _intervalConfirmed;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_intervalConfirmed, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IntervalConfirmed);
				_intervalConfirmed = value;
				OnIntervalConfirmedChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IntervalConfirmed);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsUpdatePanelOpen
	{
		get
		{
			return _isUpdatePanelOpen;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isUpdatePanelOpen, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsUpdatePanelOpen);
				_isUpdatePanelOpen = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsUpdatePanelOpen);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? SelectedSourceId
	{
		get
		{
			return _selectedSourceId;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedSourceId, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedSourceId);
				_selectedSourceId = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedSourceId);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ConnectButtonShape ConnectShape
	{
		get
		{
			return _connectShape;
		}
		set
		{
			if (!EqualityComparer<ConnectButtonShape>.Default.Equals(_connectShape, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ConnectShape);
				_connectShape = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ConnectShape);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double ConnectSize
	{
		get
		{
			return _connectSize;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_connectSize, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ConnectSize);
				_connectSize = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ConnectSize);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool SortByName
	{
		get
		{
			return _sortByName;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_sortByName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SortByName);
				_sortByName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SortByName);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool SortDescending
	{
		get
		{
			return _sortDescending;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_sortDescending, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SortDescending);
				_sortDescending = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SortDescending);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool UseCustomOrder
	{
		get
		{
			return _useCustomOrder;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_useCustomOrder, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UseCustomOrder);
				_useCustomOrder = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UseCustomOrder);
                RaiseSortState();
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool NeedsReconnect
	{
		get
		{
			return _needsReconnect;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_needsReconnect, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NeedsReconnect);
				_needsReconnect = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NeedsReconnect);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasQuickServers
	{
		get
		{
			return _hasQuickServers;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasQuickServers, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasQuickServers);
				_hasQuickServers = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasQuickServers);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string TodayTotal
	{
		get
		{
			return _todayTotal;
		}
		[MemberNotNull("_todayTotal")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_todayTotal, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TodayTotal);
				_todayTotal = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TodayTotal);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSubscription
	{
		get
		{
			return _isSubscription;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSubscription, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSubscription);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AllowOwnSources);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.EmptyServersText);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShowBuyBanner);
				_isSubscription = value;
				OnIsSubscriptionChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSubscription);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AllowOwnSources);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.EmptyServersText);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShowBuyBanner);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int NavIndex
	{
		get
		{
			return _navIndex;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_navIndex, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NavIndex);
				_navIndex = value;
				OnNavIndexChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NavIndex);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool NavRailPinned
	{
		get
		{
			return _navRailPinned;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_navRailPinned, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NavRailPinned);
				_navRailPinned = value;
				OnNavRailPinnedChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NavRailPinned);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsTunSelected
	{
		get
		{
			return _isTunSelected;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isTunSelected, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsTunSelected);
				_isTunSelected = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsTunSelected);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool BestServerOnTop
	{
		get
		{
			return _bestServerOnTop;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_bestServerOnTop, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BestServerOnTop);
				_bestServerOnTop = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BestServerOnTop);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<UsageBarViewModel?> OpenBarCommand => openBarCommand ?? (openBarCommand = new RelayCommand<UsageBarViewModel>(OpenBar));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> SetAppUsageDaysCommand => setAppUsageDaysCommand ?? (setAppUsageDaysCommand = new RelayCommand<string>(SetAppUsageDays));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ToggleExitVisibleCommand => toggleExitVisibleCommand ?? (toggleExitVisibleCommand = new RelayCommand(ToggleExitVisible));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ReconnectCommand => reconnectCommand ?? (reconnectCommand = new AsyncRelayCommand(ReconnectAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ToggleKillSwitchCommand => toggleKillSwitchCommand ?? (toggleKillSwitchCommand = new AsyncRelayCommand(ToggleKillSwitchAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> QuickConnectCommand => quickConnectCommand ?? (quickConnectCommand = new AsyncRelayCommand<ServerRowViewModel>(QuickConnectAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand SwitchToSubscriptionCommand => switchToSubscriptionCommand ?? (switchToSubscriptionCommand = new RelayCommand(SwitchToSubscription));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ToggleNavRailCommand => toggleNavRailCommand ?? (toggleNavRailCommand = new RelayCommand(ToggleNavRail));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ShowPlansCommand => showPlansCommand ?? (showPlansCommand = new RelayCommand(ShowPlans));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand BuyCommand => buyCommand ?? (buyCommand = new RelayCommand(Buy));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand LicenceCommand => licenceCommand ?? (licenceCommand = new RelayCommand(Licence));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand BuyOrRenewCommand => buyOrRenewCommand ?? (buyOrRenewCommand = new RelayCommand(BuyOrRenew));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand RenewNowCommand => renewNowCommand ?? (renewNowCommand = new RelayCommand(RenewNow));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<int> GoToCommand => goToCommand ?? (goToCommand = new RelayCommand<int>(GoTo));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RefreshServersCommand => refreshServersCommand ?? (refreshServersCommand = new AsyncRelayCommand(RefreshServersAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand UpdateSubscriptionsCommand => updateSubscriptionsCommand ?? (updateSubscriptionsCommand = new AsyncRelayCommand(UpdateSubscriptionsAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ToggleConnectionCommand => toggleConnectionCommand ?? (toggleConnectionCommand = new AsyncRelayCommand(ToggleConnectionAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ConnectBestCommand => connectBestCommand ?? (connectBestCommand = new AsyncRelayCommand(ConnectBestAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<string?> SortByCommand => sortByCommand ?? (sortByCommand = new AsyncRelayCommand<string>(SortByAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? syncFromMobileCommand;
	public IAsyncRelayCommand SyncFromMobileCommand => syncFromMobileCommand ??= new AsyncRelayCommand(SyncFromMobileAsync);

	public IAsyncRelayCommand AddSourceCommand => addSourceCommand ?? (addSourceCommand = new AsyncRelayCommand(AddSourceAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> EditServerCommand => editServerCommand ?? (editServerCommand = new AsyncRelayCommand<ServerRowViewModel>(EditServerAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand AcceptClipboardCommand => acceptClipboardCommand ?? (acceptClipboardCommand = new AsyncRelayCommand(AcceptClipboardAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DismissClipboardCommand => dismissClipboardCommand ?? (dismissClipboardCommand = new RelayCommand(DismissClipboard));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand CopyShareAddressCommand => copyShareAddressCommand ?? (copyShareAddressCommand = new AsyncRelayCommand(CopyShareAddressAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> MoveUpCommand => moveUpCommand ?? (moveUpCommand = new AsyncRelayCommand<ServerRowViewModel>(MoveUpAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> MoveDownCommand => moveDownCommand ?? (moveDownCommand = new AsyncRelayCommand<ServerRowViewModel>(MoveDownAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> ToggleFavouriteCommand => toggleFavouriteCommand ?? (toggleFavouriteCommand = new AsyncRelayCommand<ServerRowViewModel>(ToggleFavouriteAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<SourceFilterViewModel?> RemoveSourceCommand => removeSourceCommand ?? (removeSourceCommand = new AsyncRelayCommand<SourceFilterViewModel>(RemoveSourceAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> SelectSourceCommand => selectSourceCommand ?? (selectSourceCommand = new RelayCommand<string>(SelectSource));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<ServerRowViewModel?> PingOneCommand => pingOneCommand ?? (pingOneCommand = new AsyncRelayCommand<ServerRowViewModel>(PingOneAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<object?> SetAutoUpdateCommand => setAutoUpdateCommand ?? (setAutoUpdateCommand = new AsyncRelayCommand<object>(SetAutoUpdateAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ConfirmIntervalCommand => confirmIntervalCommand ?? (confirmIntervalCommand = new AsyncRelayCommand(ConfirmIntervalAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<SourceFilterViewModel?> EditSourceCommand => editSourceCommand ?? (editSourceCommand = new AsyncRelayCommand<SourceFilterViewModel>(EditSourceAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand AcceptAutoUpdateCommand => acceptAutoUpdateCommand ?? (acceptAutoUpdateCommand = new AsyncRelayCommand(AcceptAutoUpdateAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand DismissAutoUpdateCommand => dismissAutoUpdateCommand ?? (dismissAutoUpdateCommand = new AsyncRelayCommand(DismissAutoUpdateAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ConnectToLastCommand => connectToLastCommand ?? (connectToLastCommand = new AsyncRelayCommand(ConnectToLastAsync));

	public event EventHandler? ExitAddressReplaced;

	public event EventHandler? SwitchToSubscriptionRequested;

	public DashboardViewModel(ConnectionManager connection, SubscriptionServerProvider servers, IHealthChecker health, SettingsCoordinator settingsCoordinator, IAppLogger logger, SettingsViewModel settings, SubscriptionsViewModel subscriptions)
	{
		_connection = connection;
		_servers = servers;
		_health = health;
		_settingsCoordinator = settingsCoordinator;
		_logger = logger;
        _exitLookup = new ExitAddressCheck(logger).QueryAsync;
		Settings = settings;
		Settings.Dashboard = this;
		Subscriptions = subscriptions;
		ServerView = CollectionViewSource.GetDefaultView(Servers);
        // Keep one globally ordered list; favorite groups can override numeric ping order.
		NavIndex = 0;
		foreach (NavEntryViewModel navEntry in NavEntries)
		{
			navEntry.IsCurrent = navEntry.Index == 0;
		}
		_connection.SnapshotChanged += OnSnapshotChanged;
        System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
		_connection.AppUsageIncreased += OnAppUsageIncreased;
		Settings.SettingsChanged += OnSettingsChanged;
		Settings.ButtonPreviewed += (object? _, (ConnectButtonShape Shape, double Size, bool BestOnTop) button) =>
		{
			ConnectShape = button.Shape;
			ConnectSize = Math.Clamp(button.Size, 96.0, 260.0);
			BestServerOnTop = button.BestOnTop;
		};
		Subscriptions.SourcesChanged += OnSourcesChanged;
		_sessionTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1L)
		};
		_sessionTimer.Tick += (object? _, EventArgs _) =>
		{
			OnPropertyChanged("SessionDuration");
            foreach (var card in SubscriptionCards) card.RefreshExpiry();
            RefreshExitAddressIfSettled(State);
		};
		_sessionTimer.Start();
		_autoUpdateTimer = new DispatcherTimer();
		_autoUpdateTimer.Tick += async (object? _, EventArgs _) =>
		{
			await AutoUpdateAsync().ConfigureAwait(continueOnCapturedContext: true);
		};
		_proxyGuard = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(5L)
		};
		_proxyGuard.Tick += async (object? _, EventArgs _) =>
		{
			await GuardProxyAsync().ConfigureAwait(continueOnCapturedContext: true);
		};
		_proxyGuard.Start();
	}

	private async Task GuardProxyAsync()
	{
        var active = _connection.ActiveOptions;
		if (State != ConnectionState.Connected || active?.Mode != TunnelMode.SystemProxy)
		{
			_proxyLost = 0;
			return;
		}
		if (!ProxyOwnership.IsTakenOver(active.HttpPort))
		{
			_proxyLost = 0;
			return;
		}
		_logger.Log(LogLevel.Warning, "Another program has taken the system proxy. Taking it back.");
        if (await _connection.ReassertProxyAsync(CancellationToken.None))
        {
            _proxyLost = 0;
            ErrorMessage = Strings.Get("Proxy.TakenBack");
        }
        else if (++_proxyLost == 3)
        {
            _logger.Log(LogLevel.Error, "Another application is preventing Nexora from owning the system proxy.");
            ErrorMessage = Strings.Get("Proxy.Retrying");
        }
	}

	private void RecordUsage(long downloaded, long uploaded)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		UsageHistory usageHistory = _settings.UsageFor(CurrentEdition);
		long downloaded2 = usageHistory.ForDay(now).Downloaded;
		long uploaded2 = usageHistory.ForDay(now).Uploaded;
		UsageHistory updated = usageHistory.Add(downloaded, uploaded, now);
		UsageDay usageDay = updated.ForDay(now);
		long num = usageDay.Downloaded - downloaded2;
		long num2 = usageDay.Uploaded - uploaded2;
		if (num > 0 || num2 > 0)
		{
			updated = updated.AddHour(Math.Max(num, 0L), Math.Max(num2, 0L), now);
		}
		_settings = _settings.WithUsage(CurrentEdition, updated);
		ShowUsage(updated, now);
		if (!(now - _usageSavedAt < TimeSpan.FromMinutes(1L)))
		{
			_usageSavedAt = now;
			AppEdition edition = CurrentEdition;
			_settingsCoordinator.UpdateAsync((AppSettings current) => current.WithUsage(edition, updated));
		}
	}

	private void ShowUsage(UsageHistory usage, DateTimeOffset now)
	{
		UsageToday = Describe(usage.ForDay(now).Total);
		UsageWeek = Describe(usage.OverLast(7, now).Total);
		UsageMonth = Describe(usage.OverLast(30, now).Total);
		ShowToday(usage, now);
		UsageBars.Clear();
		if (AppUsageDays == 1)
		{
			List<UsageDay> list = new List<UsageDay>(24);
			for (int i = 0; i < 24; i++)
			{
				list.Add(usage.ForHour(now.Date.AddHours(i)));
			}
			long num = ((list.Count > 0) ? list.Max((UsageDay h) => h.Total) : 0);
			string b = UsageHistory.HourKey(now);
			foreach (UsageDay item in list)
			{
				UsageBars.Add(new UsageBarViewModel(item, num, string.Equals(item.Date, b, StringComparison.Ordinal), isHour: true,
                    showLabel: UsageBars.Count % 4 == 0 || UsageBars.Count == 23));
			}
			HasUsage = num > 0;
			UsageBusiest = Describe(num);
			List<UsageDay> list2 = list.Where((UsageDay h) => h.Total > 0).ToList();
			UsageAverage = FormatUsageBytes(list.Sum(h => h.Total) / Math.Max(1, now.Hour + 1));
			ChartSpan = Strings.Get("Usage.SpanToday");
            RefreshUsageSummary();
			return;
		}
		int appUsageDays = AppUsageDays;
		List<UsageDay> list3 = new List<UsageDay>(appUsageDays);
		for (int num2 = appUsageDays - 1; num2 >= 0; num2--)
		{
			list3.Add(usage.ForDay(now.AddDays(-num2)));
		}
		long num3 = ((list3.Count > 0) ? list3.Max((UsageDay d) => d.Total) : 0);
		string b2 = UsageHistory.Key(now);
		foreach (UsageDay item2 in list3)
		{
			UsageBars.Add(new UsageBarViewModel(item2, num3, string.Equals(item2.Date, b2, StringComparison.Ordinal),
                showLabel: appUsageDays <= 7 || UsageBars.Count % 5 == 0 || UsageBars.Count == appUsageDays - 1));
		}
		HasUsage = num3 > 0;
		UsageBusiest = Describe(num3);
		List<UsageDay> list4 = list3.Where((UsageDay d) => d.Total > 0).ToList();
		UsageAverage = FormatUsageBytes(list3.Sum(d => d.Total) / appUsageDays);
		ChartSpan = Strings.Format("Usage.SpanDays", appUsageDays.ToString(CultureInfo.CurrentCulture));
        RefreshUsageSummary();
		static string Describe(long bytes)
		{
			if (bytes > 0)
			{
				return ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes);
			}
			return "—";
		}
	}

	[RelayCommand]
	private void OpenBar(UsageBarViewModel? bar)
	{
		if (bar != null)
		{
			ErrorMessage = null;
			UsageDetailViewModel selectedBar = SelectedBar;
			if (selectedBar != null && string.Equals(selectedBar.Key, bar.Date, StringComparison.Ordinal))
			{
				SelectedBar = null;
			}
			else if (!bar.IsHour && AppUsageDays != 1 && string.Equals(bar.Date, UsageHistory.Key(DateTimeOffset.Now), StringComparison.Ordinal))
			{
				AppUsageDays = 1;
			}
			else
			{
				SelectedBar = DescribeBar(bar);
			}
		}
	}

	private UsageDetailViewModel DescribeBar(UsageBarViewModel bar)
	{
		long periodTotal = UsageBars.Sum((UsageBarViewModel b) => b.Downloaded + b.Uploaded);
		long busiest = ((UsageBars.Count > 0) ? UsageBars.Max((UsageBarViewModel b) => b.Downloaded + b.Uploaded) : 0);
		List<ConnectionRecord> sessions = _settings.History.Sessions.Where((ConnectionRecord session) => session.FromSubscription == IsSubscription && Covers(bar, session.StartedUtc.ToLocalTime())).ToList();
		return new UsageDetailViewModel(bar, periodTotal, busiest, sessions, _settings.Mode);
		static bool Covers(UsageBarViewModel usageBarViewModel, DateTimeOffset when)
		{
			return string.Equals(usageBarViewModel.IsHour ? UsageHistory.HourKey(when) : UsageHistory.Key(when), usageBarViewModel.Date, StringComparison.Ordinal);
		}
	}

	private void RecordHistory(ConnectionSnapshot snapshot)
	{
		ConnectionState historyState = _historyState;
		ConnectionState state = snapshot.State;
		if (historyState == state)
		{
			return;
		}
		_historyState = state;
		ConnectionHistory history = _settings.History;
		switch (state)
		{
		default:
			return;
		case ConnectionState.Preparing:
		case ConnectionState.Connecting:
			if ((uint)(historyState - 1) > 1u)
			{
				_sessionDownloaded = 0L;
				_sessionUploaded = 0L;
				history = history.Begin(DisplayName(snapshot.Server) ?? Strings.Get("History.UnknownServer"), DateTimeOffset.UtcNow, IsSubscription);
				break;
			}
			return;
		case ConnectionState.Faulted:
			history = history.End(ConnectionEnding.Failure, snapshot.Error?.Code.ToString() ?? string.Empty, DateTimeOffset.UtcNow, _sessionDownloaded, _sessionUploaded);
			break;
		case ConnectionState.Disconnected:
			history = history.End(ConnectionEnding.ByRequest, string.Empty, DateTimeOffset.UtcNow, _sessionDownloaded, _sessionUploaded);
			break;
		case ConnectionState.Connected:
		case ConnectionState.Reconnecting:
		case ConnectionState.Disconnecting:
			return;
		}
		if ((object)history != _settings.History)
		{
			_settings = _settings with
			{
				History = history
			};
			ShowHistory(history);
			ShowServerUsage(history, DateTimeOffset.Now);
			_settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				History = history
			});
		}
	}

	private void ShowHistory(ConnectionHistory history)
	{
		Sessions.Clear();
		foreach (ConnectionRecord item in history.Newest())
		{
			Sessions.Add(new SessionRowViewModel(item));
		}
		HasSessions = Sessions.Count > 0;
		int num = Math.Min(history.Sessions.Count, 10);
		int num2 = history.FailuresAmongLast(num);
		SessionFailureNotice = ((num >= 4 && num2 * 2 >= num) ? Strings.Format("History.ManyFailures", num2.ToString(CultureInfo.CurrentCulture), num.ToString(CultureInfo.CurrentCulture)) : string.Empty);
	}

	public void CloseHistory()
	{
		ConnectionHistory history = _settings.History.End(ConnectionEnding.Shutdown, string.Empty, DateTimeOffset.UtcNow, _sessionDownloaded, _sessionUploaded);
		if ((object)history != _settings.History)
		{
			_settings = _settings with
			{
				History = history
			};
			_settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				History = history
			});
		}
	}

	private void ShowServerUsage(ConnectionHistory history, DateTimeOffset now)
	{
		DateTime date = now.AddDays(-(AppUsageDays - 1)).Date;
		Dictionary<string, (long, TimeSpan, int)> dictionary = new Dictionary<string, (long, TimeSpan, int)>(StringComparer.CurrentCultureIgnoreCase);
		foreach (ConnectionRecord session in history.Sessions)
		{
			if (!(session.StartedUtc.ToLocalTime().Date < date) && session.FromSubscription == IsSubscription)
			{
				string key = ((session.ServerName.Length > 0) ? session.ServerName : Strings.Get("History.UnknownServer"));
				(long, TimeSpan, int) valueOrDefault = dictionary.GetValueOrDefault(key);
				dictionary[key] = (valueOrDefault.Item1 + session.Total, valueOrDefault.Item2 + (session.Duration ?? TimeSpan.Zero), valueOrDefault.Item3 + 1);
			}
		}
        long everything = dictionary.Values.Sum(t => t.Item1);
		List<KeyValuePair<string, (long, TimeSpan, int)>> list = dictionary.Where((KeyValuePair<string, (long Bytes, TimeSpan Time, int Sessions)> t) => t.Value.Bytes > 0 || t.Value.Time > TimeSpan.Zero).OrderByDescending((KeyValuePair<string, (long Bytes, TimeSpan Time, int Sessions)> t) => t.Value.Bytes).ThenByDescending((KeyValuePair<string, (long Bytes, TimeSpan Time, int Sessions)> t) => t.Value.Time)
			.Take(12)
			.ToList();
		TopServers.Clear();
		long busiest = ((list.Count > 0) ? list[0].Value.Item1 : 0);
		int num = 1;
		foreach (KeyValuePair<string, (long, TimeSpan, int)> item in list)
		{
			var (name, tuple2) = item;
			ServerRowViewModel known = _allRows.FirstOrDefault(r => r.IsLocation &&
                (string.Equals(r.Name, name, StringComparison.CurrentCultureIgnoreCase) ||
                 string.Equals(r.Server.Name, name, StringComparison.OrdinalIgnoreCase)));
			TopServers.Add(new ServerUsageRowViewModel(name, tuple2.Item1, tuple2.Item2, tuple2.Item3, busiest, everything, num++, known));
		}
		HasServerUsage = TopServers.Count > 0;
	}

	[RelayCommand]
	private void SetAppUsageDays(string days)
	{
		if (int.TryParse(days, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			if (result is 1 or 7 or 30) AppUsageDays = result;
		}
	}

	private void RecordAppUsage(IReadOnlyList<AppUsage> increases)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		AppUsageHistory appUsageHistory = _settings.AppUsageFor(CurrentEdition);
		AppUsageHistory updated = appUsageHistory.Add(increases, now);
		if ((object)updated == appUsageHistory)
		{
			return;
		}
		_settings = _settings.WithAppUsage(CurrentEdition, updated);
		_liveProcesses.Clear();
		foreach (AppUsage increase in increases)
		{
			if (increase.Total > 0)
			{
				_liveProcesses.Add(increase.Process);
			}
		}
		ShowAppUsage(updated, now);
		if (!(now - _appUsageSavedAt < TimeSpan.FromMinutes(1L)))
		{
			_appUsageSavedAt = now;
			AppEdition edition = CurrentEdition;
			_settingsCoordinator.UpdateAsync((AppSettings appSettings) => appSettings.WithAppUsage(edition, updated));
		}
	}

	private void ShowAppUsage(AppUsageHistory usage, DateTimeOffset now)
	{
		OnPropertyChanged("AppUsageIsToday");
		OnPropertyChanged("AppUsageIsWeek");
		OnPropertyChanged("AppUsageIsMonth");
		OnPropertyChanged("CanAttributeUsage");
		IReadOnlyList<AppUsage> readOnlyList = usage.OverLast(AppUsageDays, now);
		TopApps.Clear();
		long num = 0L;
		foreach (AppUsage item in readOnlyList)
		{
			num += item.Total;
		}
		long busiest = ((readOnlyList.Count > 0) ? readOnlyList[0].Total : 0);
		int num2 = 1;
		foreach (AppUsage item2 in readOnlyList)
		{
			TopApps.Add(new AppUsageRowViewModel(item2, busiest, num, num2++)
			{
				IsLive = _liveProcesses.Contains(item2.Process)
			});
		}
		HasAppUsage = readOnlyList.Count > 0;
		AppUsageTotal = ((num > 0) ? (ByteSize.Number(num) + " " + ByteSize.Unit(num)) : "—");
		AppUsageCount = ((readOnlyList.Count > 0) ? Strings.Format("Usage.ProgramCount", readOnlyList.Count.ToString(CultureInfo.CurrentCulture)) : "—");
		if (readOnlyList.Count > 0)
		{
			AppUsageLeader = KnownPrograms.NameOf(readOnlyList[0].Process);
			AppUsageLeaderShare = ((TopApps.Count > 0) ? TopApps[0].PercentText : string.Empty);
		}
		else
		{
			AppUsageLeader = "—";
			AppUsageLeaderShare = string.Empty;
		}
		int count = _liveProcesses.Count;
		AppUsageLiveCount = ((count > 0) ? Strings.Format("Usage.LiveCount", count.ToString(CultureInfo.CurrentCulture)) : string.Empty);
		AppUsageUnavailable = ((readOnlyList.Count > 0) ? string.Empty : Strings.Get(CanAttributeUsage ? "Usage.PerAppEmpty" : "Usage.PerAppNoCore"));
	}

	private void RaiseExit()
	{
		OnPropertyChanged("ExitAddressText");
		OnPropertyChanged("ExitToggleText");
	}

	[RelayCommand]
	private void ToggleExitVisible()
	{
		IsExitVisible = !IsExitVisible;
	}

    private CancellationTokenSource? _exitCts;
    private Func<int, CancellationToken, Task<ExitAddress>> _exitLookup;
    private bool _exitNetworkRefreshPending;
    private string? _lastConnectedServerId;
    private async Task CheckExitAddressAsync(bool restart = false)
    {
        if (_disposed || (IsCheckingExit && !restart)) return;
        if (restart) _exitCts?.Cancel();
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        _exitCts = cts;
        int generation = ++_exitGeneration;
        IsCheckingExit = true;
        try
        {
            int port = IsConnected && _connection.Snapshot.Mode == TunnelMode.SystemProxy ? _settings.HttpPort : 0;
            var connection = _connection.Snapshot;
            var result = await _exitLookup(port, cts.Token).WaitAsync(cts.Token);
            if (generation != _exitGeneration || _disposed) return;
            if (!result.IsKnown) return;
            bool changed = !string.Equals(ExitAddress, result.Address, StringComparison.Ordinal);
            ExitAddress = result.Address;
            ExitCountry = Countries.DisplayName(result.CountryCode.Length > 0 ? result.CountryCode : IpCountryLookup.Resolve(result.Address));
            if (changed && result.IsKnown) ExitAddressReplaced?.Invoke(this, EventArgs.Empty);
            if (connection.State == ConnectionState.Connected && connection.Server != null)
                _connection.ConfirmInternetAccess(connection.Server.Id, connection.Mode);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            _logger.Log(LogLevel.Debug, "The exit address could not be checked.", exception);
        }
        finally
        {
            if (generation == _exitGeneration)
            {
                IsCheckingExit = false;
                _exitFetchedAt = DateTimeOffset.UtcNow;
                _exitCts = null;
            }
            cts.Dispose();
        }
    }

    private void RefreshExitAddressIfSettled(ConnectionState state)
    {
        if (state is not (ConnectionState.Disconnected or ConnectionState.Connected or ConnectionState.Faulted))
        {
            if (_exitCheckedFor != state)
            {
                _exitCheckedFor = state;
                _exitGeneration++;
                _exitCts?.Cancel();
                _exitCts = null;
                IsCheckingExit = false;
                ExitAddress = ""; ExitCountry = "";
            }
            return;
        }
        var settled = state == ConnectionState.Connected ? ConnectionState.Connected : ConnectionState.Disconnected;
        if (_exitCheckedFor != settled)
        {
            _exitCheckedFor = settled;
            ExitAddress = ""; ExitCountry = "";
            _ = CheckExitAddressAsync(true);
        }
        else if (!IsCheckingExit && DateTimeOffset.UtcNow - _exitFetchedAt > (ExitAddress.Length == 0 ? RetryExitAfter : RecheckExitAfter))
            _ = CheckExitAddressAsync();
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs args)
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => {
            if (_disposed || State is not (ConnectionState.Connected or ConnectionState.Disconnected or ConnectionState.Faulted)) return;
            _ = RefreshExitAfterNetworkChangeAsync();
        }));
    }

    private async Task RefreshExitAfterNetworkChangeAsync()
    {
        if (_disposed || _exitNetworkRefreshPending) return;
        _exitNetworkRefreshPending = true;
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            if (!_disposed && State is ConnectionState.Connected or ConnectionState.Disconnected or ConnectionState.Faulted)
                await CheckExitAddressAsync();
        }
        finally { _exitNetworkRefreshPending = false; }
    }

    private static string SourceTag(SubscriptionSource source)
    {
        var name = source.Name.Trim();
        bool generatedName = name.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(name,
            @"^(?:اشتراک|Subscription)(?:\s*\d+)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (source.Kind == SubscriptionKind.Url && generatedName && !string.IsNullOrWhiteSpace(source.Info?.AccountName))
            return source.Info.AccountName;
        return name.Length > 0 ? name : Strings.Get(source.Kind == SubscriptionKind.Url ? "Subs.DefaultName" : "Group.DefaultName");
    }

    private IEnumerable<ServerRowViewModel> VisibleSourceRows() => SelectedSourceId == null
        ? Enumerable.Empty<ServerRowViewModel>()
        : _allRows.Where(r => r.SourceId == SelectedSourceId && (r.IsLocation || r.Kind == ServerRowKind.Notice));

	public TrayMenuState TrayState()
	{
		string? activeId = IsConnected ? _connection.Snapshot.Server?.Id : null;
		TrayServer Entry(ServerRowViewModel r) => new(r.Server.Id, r.Server.Id == activeId,
            r.Protocol, Countries.DisplayName(r.CountryCode));
		var sources = EditionSources.Where(s => s.IsEnabled).ToArray();
		var groups = sources.Select(s => new TrayGroup(SourceTag(s),
			_allRows.Where(r => r.IsLocation && r.SourceId == s.Id).Select(Entry).ToArray())).ToList();
		var sourceIds = EditionSources.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
		var personal = _allRows.Where(r => r.IsLocation && (r.SourceId == null || !sourceIds.Contains(r.SourceId))).Select(Entry).ToArray();
		if (personal.Length > 0) groups.Add(new TrayGroup(Strings.Get("Tray.Personal"), personal));
        string activeLabel = CurrentServerText;
        var connectedGroup = groups.FirstOrDefault(group => group.Servers.Any(server => server.Connected));
        if (connectedGroup != null)
        {
            var active = connectedGroup.Servers.Select((server, index) => (server, index)).First(entry => entry.server.Connected);
            activeLabel = connectedGroup.Name + " · " + active.server.Label(active.index + 1);
        }
        return new(IsConnected, activeLabel,
            IsBusyConnecting || State == ConnectionState.Disconnecting, Settings.IsTunMode, groups);
	}

	public async Task ConnectFromTrayAsync(string serverId)
	{
		if (IsBusyConnecting || State == ConnectionState.Disconnecting) return;
		ServerRowViewModel row = _allRows.FirstOrDefault(r => r.IsLocation && string.Equals(r.Server.Id, serverId, StringComparison.Ordinal));
		if (row == null)
		{
			return;
		}
		if (IsConnected)
		{
			if (_connection.Snapshot.Server?.Id == serverId) return;
			if (!ConfirmSwitching())
			{
				return;
			}
			await _connection.DisconnectAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
		}
		SelectSource(row.SourceId);
		SelectedServer = row;
		await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
	}

	public async Task ToggleFromTrayAsync()
	{
		if (IsConnected)
		{
			if (ConfirmStopping()) await _connection.DisconnectAsync(CancellationToken.None);
		}
		else await ToggleConnectionAsync();
	}

	private async Task FailoverAsync()
	{
		if (_failingOver || !FailoverEnabled || Servers.Count == 0)
		{
			return;
		}
		_failingOver = true;
		try
		{
			ServerRowViewModel selectedServer = SelectedServer;
			if (selectedServer != null)
			{
				_failoverTried.Add(selectedServer.Server.Id);
			}
			BusyMessage = Strings.Get("Route.FailoverWorking");
			IsBusy = true;
			for (int attempt = 0; attempt < 6; attempt++)
			{
				List<ServerRowViewModel> candidates = _allRows.Where((ServerRowViewModel r) => r.IsLocation && !_failoverTried.Contains(r.Server.Id)).ToList();
				if (candidates.Count == 0)
				{
					_failoverTried.Clear();
					_logger.Log(LogLevel.Warning, "Automatic move gave up: every server in the list has already been tried.");
					ErrorMessage = Strings.Get("Route.FailoverExhausted");
					return;
				}
				if (attempt == 0)
				{
					IHealthChecker health = _health;
					List<VpnServer> list = new List<VpnServer>();
					list.AddRange(candidates.Select((ServerRowViewModel r) => r.Server));
					foreach (ServerHealth result in await health.CheckManyAsync(new _003C_003Ez__ReadOnlyList<VpnServer>(list), 16, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true))
					{
						_healthByServerId[result.ServerId] = result;
						_allRows.FirstOrDefault((ServerRowViewModel r) => string.Equals(r.Server.Id, result.ServerId, StringComparison.Ordinal))?.ApplyHealth(result);
					}
				}
				ServerRowViewModel serverRowViewModel = (from r in candidates
					where r.IsReachable && r.LatencyMilliseconds.HasValue
					orderby r.LatencyMilliseconds
					select r).FirstOrDefault();
				if (serverRowViewModel == null)
				{
					_failoverTried.Clear();
					_logger.Log(LogLevel.Warning, $"Automatic move gave up: none of the {candidates.Count} remaining servers answered.");
					ErrorMessage = Strings.Get("Route.FailoverExhausted");
					return;
				}
				_failoverTried.Add(serverRowViewModel.Server.Id);
				_logger.Log(LogLevel.Information, $"Moving to {serverRowViewModel.Server} after the previous server stopped answering (attempt {attempt + 1} of {6}).");
				BusyMessage = Strings.Format("Route.FailoverTrying", DisplayName(serverRowViewModel.Server) ?? serverRowViewModel.Name, (attempt + 1).ToString(CultureInfo.CurrentCulture), 6.ToString(CultureInfo.CurrentCulture));
				SelectedServer = serverRowViewModel;
				ApplyFilter();
				await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
				if (State == ConnectionState.Connected)
				{
					_logger.Log(LogLevel.Information, $"The automatic move succeeded on attempt {attempt + 1}.");
					return;
				}
				_logger.Log(LogLevel.Information, $"Attempt {attempt + 1} finished in state {State}.");
				if (State != ConnectionState.Faulted)
				{
					return;
				}
			}
			_logger.Log(LogLevel.Warning, $"Automatic move gave up after {6} attempts.");
			ErrorMessage = Strings.Get("Route.FailoverExhausted");
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The automatic move to another server failed.", exception);
		}
		finally
		{
			IsBusy = false;
			BusyMessage = string.Empty;
			_failingOver = false;
		}
	}

	private async Task SaveRoutingAsync()
	{
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			RouteIranDirect = RouteIranDirect,
			FailoverEnabled = FailoverEnabled,
			KillSwitch = KillSwitch
		}).ConfigureAwait(continueOnCapturedContext: true);
		_connection.UpdateSettings(_settings);
        RefreshReconnectRequirement();
	}

	private async Task SaveRoutingThenApplyAsync()
	{
		await SaveRoutingAsync().ConfigureAwait(continueOnCapturedContext: true);
		await ApplyNeedsReconnectAsync().ConfigureAwait(continueOnCapturedContext: true);
	}

	public async Task<bool> ApplyNeedsReconnectAsync(string titleKey = "Apply.Title", string bodyKey = "Apply.Body")
	{
        RefreshReconnectRequirement();
        if (!NeedsReconnect) return true;
		ApplyQuestionWindow applyQuestionWindow = new ApplyQuestionWindow(titleKey, bodyKey);
		applyQuestionWindow.Owner = OwnerWindow();
		applyQuestionWindow.ShowDialog();
		if (!applyQuestionWindow.ReconnectNow)
		{
            RefreshReconnectRequirement();
			return false;
		}
        return await ReconnectAsync().ConfigureAwait(true);
	}

	[RelayCommand]
	private async Task<bool> ReconnectAsync()
	{
        var server = _connection.Snapshot.Server ?? SelectedServer?.Server;
        if (server == null || !await PrepareConnectionModeAsync(server)) return false;
		BusyMessage = Strings.Get("Apply.Working");
		IsBusy = true;
		try
		{
            _connection.UpdateSettings(_settingsCoordinator.Current);
            bool connected = await _connection.ReconnectAsync(server);
            RefreshReconnectRequirement();
            return connected;
		}
		catch (Exception ex)
		{
			_logger.Log(LogLevel.Error, "Reconnecting to apply a change failed.", ex);
			ErrorMessage = Describe(ex);
            return false;
		}
		finally
		{
			IsBusy = false;
			BusyMessage = string.Empty;
		}
	}

	[RelayCommand]
    private async Task ToggleKillSwitchAsync()
    {
        KillSwitch = !KillSwitch;
        await SaveRoutingAsync();
        if (State == ConnectionState.Faulted && _connection.IsKillSwitchEngaged && !KillSwitch)
        {
            await _connection.DisconnectAsync(CancellationToken.None);
            return;
        }
        await ApplyNeedsReconnectAsync();
    }

	private void ShowQuickServers()
	{
		List<ServerRowViewModel> list = (from r in _allRows
			where r.IsLocation && r.IsReachable && r.LatencyMilliseconds.HasValue
			orderby r.IsFavourite descending, r.LatencyMilliseconds
			select r).Take(3).ToList();
		QuickServers.Clear();
		foreach (ServerRowViewModel item in list)
		{
			QuickServers.Add(item);
		}
		HasQuickServers = QuickServers.Count > 0;
	}

	[RelayCommand]
	private async Task QuickConnectAsync(ServerRowViewModel? row)
	{
		if (row == null)
		{
			return;
		}
		if (IsConnected && SelectedServer?.Server.Id == row.Server.Id)
		{
			await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
			return;
		}
		if (IsConnected)
		{
			if (!await PrepareConnectionModeAsync(row.Server)) return;
			if (!ConfirmSwitching())
			{
				return;
			}
			await _connection.DisconnectAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
		}
		SelectedServer = row;
		await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
	}

	private void ShowToday(UsageHistory usage, DateTimeOffset now)
	{
		UsageDay usageDay = usage.ForDay(now);
		TodayTotal = ((usageDay.Total > 0) ? (ByteSize.Number(usageDay.Total) + " " + ByteSize.Unit(usageDay.Total)) : "—");
	}

	public void ShowAccountEntry(bool show)
	{
		IsSubscription = false;
	}

	[RelayCommand]
	private void SwitchToSubscription()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	

	private Task RefetchSubscriptionIfDeadAsync() => Task.CompletedTask;

	

	private bool BelongsHere(SubscriptionSource source)
	{
		return source.FromSubscription == IsSubscription;
	}

	[RelayCommand]
	private void ToggleNavRail()
	{
		NavRailPinned = !NavRailPinned;
	}

	[RelayCommand]
	public void ShowPlans()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	[RelayCommand]
	private void Buy()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	[RelayCommand]
	private void Licence()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	[RelayCommand]
	private void BuyOrRenew()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	[RelayCommand]
	private void RenewNow()
	{
		// Vendor purchases are unavailable in the standalone client.
		NavIndex = 0;
	}

	private Task LoadAccountAsync() => Task.CompletedTask;

	[RelayCommand]
	private void GoTo(int index)
	{
		if (index < 0 || index >= NavEntries.Count)
		{
			return;
		}
		if (Settings.IsPreviewingTheme && index != NavIndex)
		{
			Settings.AskAboutTheme(Settings.PreviewThemeKey);
			if (Settings.IsPreviewingTheme)
			{
				return;
			}
		}
		ErrorMessage = null;
		if (index == 4)
		{
			BuyOrRenew();
		}
		else
		{
			NavIndex = index;
		}
	}

	public void ShowSettings()
	{
		NavIndex = 3;
	}

	private async Task MoveToSelectedAsync()
	{
		ServerRowViewModel target = SelectedServer;
		if (target == null)
		{
			return;
		}
        if (!await PrepareConnectionModeAsync(target.Server)) return;
		BusyMessage = Strings.Get("Apply.Working");
		IsBusy = true;
		try
		{
			await _connection.DisconnectAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
			SelectedServer = target;
			await _connection.ConnectAsync(target.Server, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
		}
		catch (Exception ex)
		{
			_logger.Log(LogLevel.Error, "Moving to another server failed.", ex);
			ErrorMessage = Describe(ex);
		}
		finally
		{
			IsBusy = false;
			BusyMessage = string.Empty;
		}
	}

	public async Task InitialiseAsync()
	{
		_settings = await _settingsCoordinator.LoadAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
		await Settings.LoadAsync().ConfigureAwait(continueOnCapturedContext: true);
        foreach (var health in await Nexora.Infrastructure.Storage.PingCache.LoadAsync(_logger))
            _healthByServerId[health.ServerId] = health;
        Subscriptions.Load(_settings);
        _servers.Sources = EditionSources;
		_connection.UpdateSettings(_settings);
		IsSharingEnabled = _settings.ShareOnLocalNetwork;
		AutoUpdateEnabled = _settings.AutoUpdateSubscriptions;
		AutoUpdateHours = _settings.AutoUpdateIntervalHours;
		SelectedInterval = (UpdateIntervals.Contains(AutoUpdateHours) ? AutoUpdateHours : 0);
		IntervalConfirmed = true;
		CustomHours = ((SelectedInterval == 0) ? AutoUpdateHours.ToString(CultureInfo.InvariantCulture) : string.Empty);
		ServerRowViewModel.Translate = _settings.TranslateServerNames;
		ShowUsage(_settings.UsageFor(CurrentEdition), DateTimeOffset.Now);
		ShowAppUsage(_settings.AppUsageFor(CurrentEdition), DateTimeOffset.Now);
		ConnectionHistory closed = _settings.History.CloseOrphans();
		if ((object)closed != _settings.History)
		{
			_settings = _settings with
			{
				History = closed
			};
			_settingsCoordinator.UpdateAsync((AppSettings appSettings) => appSettings with
			{
				History = closed
			});
		}
		ShowServerUsage(closed, DateTimeOffset.Now);
		RouteIranDirect = _settings.RouteIranDirect;
		FailoverEnabled = _settings.FailoverEnabled;
		KillSwitch = _settings.KillSwitch;
		_useOriginalServerOrder = _settings.UseOriginalServerOrder;
		SortByName = _settings.SortServersByName;
		SortDescending = _settings.SortDescending;
		NavRailPinned = _settings.NavRailPinned;
		_customOrder = _settings.ServerOrder.ToList();
		HashSet<string> hashSet = new HashSet<string>(_settings.FavouriteServerIds, StringComparer.Ordinal);
		foreach (ServerRowViewModel allRow in _allRows)
		{
			allRow.IsFavourite = hashSet.Contains(allRow.Server.Id);
		}
		UseCustomOrder = _settings.UseCustomOrder;
        RaiseSortState();
		ApplyButtonAppearance(_settings);
		UpdateShareAddress();
		ConfigureAutoUpdate();
		RebuildSourceFilters();
		RefreshExitAddressIfSettled(_connection.State);
		if (!string.IsNullOrWhiteSpace(_settings.LastServerName))
		{
			CurrentServerText = _settings.LastServerName;
			StatusDetail = _settings.LastServerName;
		}
		// Saved configurations are read from disk before any network call, whatever the
		// source list looks like, so a filtered or dead subscription link never blocks start-up.
		await ShowSavedConfigsAsync().ConfigureAwait(continueOnCapturedContext: true);
		_ = LoadAndAutoConnectInBackgroundAsync();
		if (EditionSources.Count > 0)
		{
			ShowAutoUpdateSuggestion = !_settings.AutoUpdateSubscriptions && !_settings.AutoUpdatePrompted;
			// Auto-connect runs from the saved list only; nothing is fetched until the user refreshes.
		}
	}

	/// <summary>Shows the configurations saved by the last successful refresh, before any network call.</summary>
	private async Task ShowSavedConfigsAsync()
	{
		try
		{
			IReadOnlyList<VpnServer> cached = ApplyOverrides(await Task.Run(() => _servers.GetCachedServersAsync(CancellationToken.None)));
			if (cached.Count == 0 || _allRows.Count > 0)
			{
				return;
			}
			foreach (VpnServer server in cached)
			{
				_allRows.Add(new ServerRowViewModel(server)
				{
					SourceId = _servers.SourceByServerId.GetValueOrDefault(server.Id),
					IsEdited = _settings.ServerOverrides.Any((ServerOverride o) => string.Equals(o.ServerId, server.Id, StringComparison.Ordinal))
				});
			}
            foreach (var row in _allRows)
                if (_healthByServerId.TryGetValue(row.Server.Id, out var health) && Nexora.Infrastructure.Storage.PingCache.Matches(health, row.Server)) row.ApplyHealth(health);
            ApplyFilter();
            RestoreSelection();
            RebuildSourceFilters();
			_logger.Log(LogLevel.Information, $"Showing {cached.Count} saved configurations while the subscriptions refresh.");

		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The saved configurations could not be shown.", exception);
		}
	}

	/// <summary>Connects from the list saved on disk; the subscriptions are refreshed only when the user asks for it.</summary>
	private async Task LoadAndAutoConnectInBackgroundAsync()
	{
		try
		{
			await AutoConnectIfAskedAsync().ConfigureAwait(continueOnCapturedContext: true);
		}
		catch (Exception ex)
		{
			_logger.Log(LogLevel.Error, "Auto-connect after start-up failed.", ex);
		}
	}

	private async Task AutoConnectIfAskedAsync()
	{
		if (_settings.AutoConnectOnStartup && _allRows.Count != 0)
		{
			ServerRowViewModel serverRowViewModel = SelectedServer ?? _allRows.FirstOrDefault(s => s.IsLocation && s.Server.Id == _settings.LastServerId) ?? _allRows.FirstOrDefault(s => s.IsLocation && s.IsReachable);
			if (serverRowViewModel != null)
			{
                SelectSource(serverRowViewModel.SourceId);
				SelectedServer = serverRowViewModel;
				_logger.Log(LogLevel.Information, "Connecting on start-up, as configured.");
				await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
			}
		}
	}

	[RelayCommand]
	private Task RefreshServersAsync()
	{
		return PingCurrentServersAsync();
	}

	[RelayCommand]
    private async Task UpdateSubscriptionsAsync()
    {
        var sources = EditionSources.Where(x => x.Kind == SubscriptionKind.Url && x.IsEnabled).ToArray();
        if (sources.Length == 0) { AddMessage = Strings.Get("Error.LoadFirst"); return; }
        string? chosen = sources.Length == 1 ? sources[0].Id : SelectedSourceId;
        if (sources.Length > 1)
        {
            var choices = sources.Select(x => new ChooseSourceWindow.Choice(x.Id, SourceTag(x), Strings.Get("Subs.RefreshDetail"))).ToList();
            choices.Add(new ChooseSourceWindow.Choice(null, Strings.Get("Subs.RefreshAll"), Strings.Get("Subs.RefreshDetail")));
            var dialog = new ChooseSourceWindow(choices, "Subs.RefreshTitle", "Subs.RefreshBody") { Owner = OwnerWindow() };
            dialog.ShowDialog();
            if (!dialog.Confirmed) return;
            chosen = dialog.ChosenId;
        }
        await LoadServersAsync(chosen);
    }

    private readonly SemaphoreSlim _subscriptionLoadGate = new(1, 1);
    private CancellationTokenSource? _subscriptionUpdateCts;
    public IRelayCommand CancelSubscriptionUpdateCommand => new RelayCommand(() => _subscriptionUpdateCts?.Cancel());
    public bool IsUpdatingSubscriptions { get; private set; }
	private async Task LoadServersAsync(string? explicitSourceId = null, bool automatic = false)
	{
        await _subscriptionLoadGate.WaitAsync();
        if (_disposed) { _subscriptionLoadGate.Release(); return; }
        IsUpdatingSubscriptions = true;
        OnPropertyChanged(nameof(IsUpdatingSubscriptions));
        using var updateCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        _subscriptionUpdateCts = updateCts;
        CancellationToken token = updateCts.Token;
        if (!automatic) LastRefreshText = "";
		ErrorMessage = null;
		IsBusy = true;

		BusyMessage = Strings.Get("Servers.Loading");
		try
		{
            var now = DateTimeOffset.UtcNow;
            var sources = (automatic ? _settingsCoordinator.Current.Subscriptions : EditionSources)
                .Where(source => source.IsEnabled && source.Kind == SubscriptionKind.Url &&
                    (explicitSourceId == null || source.Id == explicitSourceId) &&
                    (!automatic || IsRefreshDue(source, now))).ToArray();
            if (sources.Length == 0) return;
            var provider = _servers.ForSources(sources);
			IReadOnlyList<VpnServer> readOnlyList4 = ApplyOverrides(await provider.GetServersAsync(token).ConfigureAwait(continueOnCapturedContext: true));
            token.ThrowIfCancellationRequested();
            if (_disposed) return;
            var currentSources = _settingsCoordinator.Current.Subscriptions.Where(s => s.IsEnabled).ToDictionary(s => s.Id, StringComparer.Ordinal);
            var loadedIds = provider.Sources.Where(s => currentSources.TryGetValue(s.Id, out var current) &&
                current.Value == s.Value && current.Kind == s.Kind).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            readOnlyList4 = readOnlyList4.Where(s => loadedIds.Contains(provider.SourceByServerId.GetValueOrDefault(s.Id) ?? "") &&
                EditionSources.Any(source => source.Id == provider.SourceByServerId.GetValueOrDefault(s.Id))).ToArray();
            // A slow fetch must not erase newly imported groups or resurrect removed/edited sources.
            var collection = _allRows.Where(r => r.SourceId == null ||
                (currentSources.ContainsKey(r.SourceId) && !loadedIds.Contains(r.SourceId))).ToList();
			_allRows.Clear();
			_allRows.AddRange(collection);
			foreach (VpnServer server in readOnlyList4)
			{
				_allRows.Add(new ServerRowViewModel(server)
				{
					SourceId = provider.SourceByServerId.GetValueOrDefault(server.Id),
					IsEdited = _settings.ServerOverrides.Any((ServerOverride o) => string.Equals(o.ServerId, server.Id, StringComparison.Ordinal))
				});
			}
			foreach (var row in _allRows) row.ApplyConnection(_connection.Snapshot);
			ApplyFilter();
            await Subscriptions.RecordRefreshAsync(provider, loadedIds);
            foreach (var id in loadedIds)
            {
                if (provider.LastFailures.ContainsKey(id)) _subscriptionRetryAfter[id] = DateTimeOffset.UtcNow.AddMinutes(15);
                else _subscriptionRetryAfter.Remove(id);
            }
            var failures = loadedIds.Where(provider.LastFailures.ContainsKey)
                .Select(id => (id, DescribeSubscriptionFailure(provider.LastFailures[id])));
            var inactive = loadedIds.Where(id => !provider.LastFailures.ContainsKey(id) &&
                    provider.LastInfo.TryGetValue(id, out var info) && info.StatusAt(now) != SubscriptionAccountStatus.ActiveOrUnknown)
                .Select(id => (id, DescribeSubscriptionAccount(provider.LastInfo[id].StatusAt(now))));
            var reasons = failures.Concat(inactive).ToArray();
            if (reasons.Length > 0) ErrorMessage = SubscriptionFailures(reasons);
            int updated = loadedIds.Count - provider.LastFailures.Keys.Count(loadedIds.Contains);
            if (updated > 0 && !automatic) LastRefreshText = Strings.Format("Subs.RefreshSucceeded", updated);

			RebuildSourceFilters();
            foreach (var row in _allRows)
                if (_healthByServerId.TryGetValue(row.Server.Id, out var cached) && Nexora.Infrastructure.Storage.PingCache.Matches(cached, row.Server)) row.ApplyHealth(cached);
            ApplyFilter(); RestoreSelection();
        }

		catch (OperationCanceledException)
		{
			LastRefreshText = Strings.Get("Subs.RefreshCanceled");
		}
		catch (Exception ex2)
		{
			_logger.Log(LogLevel.Error, "Refreshing the server list failed.", ex2);
            ErrorMessage = SubscriptionFailures(EditionSources.Where(s => s.IsEnabled &&
                (explicitSourceId == null || s.Id == explicitSourceId)).Select(s => (s.Id, Strings.Get("Subs.RefreshSaveError"))));
		}
		finally
		{
			IsBusy = false;
            _subscriptionUpdateCts = null;
            IsUpdatingSubscriptions = false;
            OnPropertyChanged(nameof(IsUpdatingSubscriptions));
            _subscriptionLoadGate.Release();
			BusyMessage = string.Empty;
		}
	}

	private void RestoreSelection()
	{
		string previousId = SelectedServer?.Server.Id ?? _settings.LastServerId;
		ServerRowViewModel serverRowViewModel = ((previousId == null) ? null : Servers.FirstOrDefault((ServerRowViewModel s) => string.Equals(s.Server.Id, previousId, StringComparison.Ordinal)));
		if (IsConnected && serverRowViewModel == null)
		{
			return;
		}
		ServerRowViewModel serverRowViewModel2 = serverRowViewModel ?? Servers.FirstOrDefault((ServerRowViewModel s) => s.IsReachable && s.IsLocation) ?? Servers.FirstOrDefault((ServerRowViewModel s) => s.IsLocation);
		if (serverRowViewModel2 == SelectedServer)
		{
			return;
		}
		_revertingSelection = true;
		try
		{
			SelectedServer = serverRowViewModel2;
		}
		finally
		{
			_revertingSelection = false;
		}
	}

	private static Window? OwnerWindow()
	{
		Window window = Application.Current?.MainWindow;
		if (window == null || !window.IsVisible)
		{
			return null;
		}
		return window;
	}

	private bool ConfirmSwitching()
	{
		if (!_settings.ConfirmBeforeDisconnect)
		{
			return true;
		}
		Window window = OwnerWindow();
		if (window == null)
		{
			return true;
		}
		ConfirmWindow confirmWindow = new ConfirmWindow("Switch.Title", "Switch.Body", "Switch.Yes", "Switch.No");
		confirmWindow.Owner = window;
		confirmWindow.ShowDialog();
		if (confirmWindow.DoNotAskAgain)
		{
			_settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				ConfirmBeforeDisconnect = false
			});
			_settings = _settings with
			{
				ConfirmBeforeDisconnect = false
			};
		}
		return confirmWindow.Confirmed;
	}

	private bool ConfirmStopping()
	{
		if (!_settings.ConfirmBeforeDisconnect)
		{
			return true;
		}
		Window window = Application.Current?.MainWindow;
		if (window == null || !window.IsVisible)
		{
			return true;
		}
		ConnectionState state = State;
		bool flag = (uint)(state - 1) <= 1u;
		bool flag2 = flag;
		ConfirmWindow confirmWindow = new ConfirmWindow(flag2 ? "Cancel.Title" : "Disconnect.Title", flag2 ? "Cancel.Body" : "Disconnect.Body", flag2 ? "Cancel.Yes" : "Disconnect.Yes", flag2 ? "Cancel.No" : "Disconnect.No")
		{
			Owner = window
		};
		confirmWindow.ShowDialog();
		if (confirmWindow.Confirmed && confirmWindow.DoNotAskAgain)
		{
			_settings = _settings with
			{
				ConfirmBeforeDisconnect = false
			};
			Settings.Adopt(_settings);
			_settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				ConfirmBeforeDisconnect = false
			});
		}
		return confirmWindow.Confirmed;
	}

	[RelayCommand(AllowConcurrentExecutions = true)]
	private async Task ToggleConnectionAsync()
	{
		ErrorMessage = null;
		try
		{
            if (State == ConnectionState.Faulted && _connection.IsKillSwitchEngaged)
            {
                await _connection.DisconnectAsync(CancellationToken.None);
                return;
            }
            if (CanCancelConnecting)
            {
                await _connection.DisconnectAsync(CancellationToken.None);
                return;
            }
            if (State == ConnectionState.Connected && SelectedServer != null && SelectedServer.Server.Id != _connection.Snapshot.Server?.Id)
            {
                if (ConfirmSwitching()) await MoveToSelectedAsync();
                return;
            }
			ConnectionState state = State;
			if ((uint)(state - 1) <= 3u)
			{
				if (ConfirmStopping())
				{
					await _connection.DisconnectAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
				}
				return;
			}
			if (!CanConnect)
			{
				_logger.Log(LogLevel.Warning, $"Connect refused: the connection is in state {State}, which does not accept one.");
				return;
			}
			var target = ResolveConnectionRow();
            if (target != null && SelectedServer != target)
            {
                if (target.SourceId != SelectedSourceId) SelectSource(target.SourceId);
                SelectedServer = target;
            }
            VpnServer vpnServer = target?.Server;
			if ((object)vpnServer == null)
			{
				_logger.Log(LogLevel.Warning, "Connect refused: no server is selected.");
				ErrorMessage = Strings.Get("Error.SelectServer");
			}
			else if (await PrepareConnectionModeAsync(vpnServer) && !(await _connection.ConnectAsync(vpnServer, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true)))
			{
				_logger.Log(LogLevel.Warning, "Connect refused: another connect or disconnect already holds the tunnel.");
			}
		}
		catch (Exception ex)
		{
			_logger.Log(LogLevel.Error, "The connect command failed.", ex);
			ErrorMessage = Describe(ex);
		}
	}

	private ServerRowViewModel? ResolveConnectionRow()
    {
        if (SelectedServer is { IsLocation: true } selected) return selected;
        string? lastId = _lastConnectedServerId ?? _settingsCoordinator.Current.LastServerId ?? _settings.LastServerId;
        return _allRows.FirstOrDefault(r => r.IsLocation && r.Server.Id == lastId)
            ?? Servers.FirstOrDefault(r => r.IsLocation);
    }

	[RelayCommand]
	private async Task ConnectBestAsync()
	{
		ErrorMessage = null;
		if (_allRows.Count == 0)
		{
			ErrorMessage = Strings.Get("Error.LoadFirst");
			return;
		}
		try
		{
            if (IsRefreshing || IsUpdatingSubscriptions || IsBusyConnecting) return;
			string scopeId = SelectedSourceId;
			// Ask which servers to test whenever the answer is not obvious: more than one
			// subscription, or hand-added servers sitting next to a subscription.
			if (EditionSources.Count > 1 || (EditionSources.Count > 0 && _allRows.Any((ServerRowViewModel r) => r.SourceId == null)))
			{
				List<ChooseSourceWindow.Choice> list = new List<ChooseSourceWindow.Choice>();
				foreach (SubscriptionSource source in EditionSources.Where(source => scopeId == null || source.Id == scopeId))
				{
					int num = Enumerable.Count(_allRows, (ServerRowViewModel r) => string.Equals(r.SourceId, source.Id, StringComparison.Ordinal));
					list.Add(new ChooseSourceWindow.Choice(source.Id, source.Name, Strings.Format("Best.ServerCount", num)));
				}
				list.Add(new ChooseSourceWindow.Choice(null, Strings.Get("Best.All"), Strings.Get("Best.AllDetail")));
				Window window = OwnerWindow();
				if (window != null)
				{
					ChooseSourceWindow chooseSourceWindow = new ChooseSourceWindow(list)
					{
						Owner = window
					};
					chooseSourceWindow.ShowDialog();
					if (!chooseSourceWindow.Confirmed)
					{
						return;
					}
					scopeId = chooseSourceWindow.ChosenId;
				}
			}
			IEnumerable<ServerRowViewModel> source2;
			if (scopeId != null)
			{
				source2 = _allRows.Where((ServerRowViewModel r) => string.Equals(r.SourceId, scopeId, StringComparison.Ordinal));
			}
			else
			{
				IEnumerable<ServerRowViewModel> allRows = _allRows;
				source2 = allRows;
			}
			List<VpnServer> servers = (from r in source2
				where r.IsLocation
				select r.Server).ToList();
			if (servers.Count == 0)
			{
				ErrorMessage = Strings.Get("Error.LoadFirst");
				return;
			}
            var toTest = servers.Where(server => !_healthByServerId.TryGetValue(server.Id, out var health)
                || health.IsStale(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2))).Select(server =>
                    _allRows.First(row => row.Server.Id == server.Id)).ToArray();
            if (toTest.Length > 0)
            {
                await RunPingRowsAsync(toTest);
                if (_refreshCts?.IsCancellationRequested == true) return;
            }

			if (Nexora.Core.Selection.FastestServer.Select(servers, id => _healthByServerId.GetValueOrDefault(id), DateTimeOffset.UtcNow) == null)
			{
				ErrorMessage = Strings.Get("Best.NoneReachable");
				return;
			}
			if (IsConnected && !ConfirmSwitching()) return;
			await _connection.ConnectToBestAsync(servers, (string id) => _healthByServerId.GetValueOrDefault(id), CancellationToken.None,
                server => Application.Current.Dispatcher.InvokeAsync(() => PrepareConnectionModeAsync(server)).Task.Unwrap()).ConfigureAwait(continueOnCapturedContext: true);
			LastRefreshText = Strings.Format("Servers.LastPing", DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture));
			VpnServer chosen = _connection.Snapshot.Server;
			if ((object)chosen != null)
			{
				SelectedServer = Servers.FirstOrDefault((ServerRowViewModel s) => string.Equals(s.Server.Id, chosen.Id, StringComparison.Ordinal));
			}
		}
		catch (Exception ex)
		{
			_logger.Log(LogLevel.Error, "Best-location connect failed.", ex);
			ErrorMessage = Describe(ex);
		}
	}

	[RelayCommand]
	private async Task SortByAsync(string? column)
	{
        bool original = column == "original";
        bool name = column?.StartsWith("name", StringComparison.OrdinalIgnoreCase) == true;
        bool toggle = column is "name" or "ping";
        bool wasSame = !UseCustomOrder && !_useOriginalServerOrder && name == SortByName;
        SortDescending = toggle ? wasSame && !SortDescending : column?.EndsWith("-desc", StringComparison.Ordinal) == true;
        SortByName = name;
        UseCustomOrder = false;
        _useOriginalServerOrder = original;
        RaiseSortState();
        ApplyFilter();
        _settings = await _settingsCoordinator.UpdateAsync(current => current with
        {
            SortServersByName = SortByName,
            SortDescending = SortDescending,
            UseCustomOrder = false,
            UseOriginalServerOrder = original
        }).ConfigureAwait(true);
	}

	[RelayCommand]
	private async Task AddSourceAsync()
	{
		AddSourceWindow addSourceWindow = new AddSourceWindow
		{
			Owner = OwnerWindow()
		};
		if (addSourceWindow.ShowDialog() == true && addSourceWindow.SourceText.Length != 0)
		{
			await AddTextAsync(addSourceWindow.SourceText, addSourceWindow.SourceName).ConfigureAwait(continueOnCapturedContext: true);
		}
	}


	[RelayCommand]
	private Task SyncFromMobileAsync() => ShowPortableTransferAsync();

    private async Task ShowPortableTransferAsync(string? input = null)
    {
        var choices = _settingsCoordinator.Current.Subscriptions.Select(source => new PortableSyncChoice {
            Name = source.Name, Detail = Strings.Get(source.Kind == SubscriptionKind.Url ? "Transfer.Subscription" : "Transfer.Group"),
            IsSource = true, Entry = new MobileSyncEntry(source.Value, source.Name, source.Kind == SubscriptionKind.Url)
        }).ToList();
        foreach (var row in _allRows)
        {
            string link;
            try { link = string.IsNullOrWhiteSpace(row.Server.OriginalLink) ? ShareLinkBuilder.Build(row.Server) : row.Server.OriginalLink; }
            catch (NotSupportedException) { continue; }
            if (string.IsNullOrWhiteSpace(link)) continue;
            string? group = _settingsCoordinator.Current.Subscriptions.FirstOrDefault(x => x.Id == row.SourceId)?.Name;
            choices.Add(new PortableSyncChoice { Name = row.Name, Detail = Strings.Get("Transfer.Config") + " · " + row.Server.Protocol,
                IsSelected = input == null && row == SelectedServer,
                Entry = new MobileSyncEntry(link, group, false) });
        }
        var current = _settingsCoordinator.Current;
        var features = new MobileSyncFeatures(current.ContentFilter.HasFlag(ContentFilterCategories.Ads), current.ContentFilter.HasFlag(ContentFilterCategories.Malware),
            current.ContentFilter.HasFlag(ContentFilterCategories.AdultContent), current.FragmentTls, current.RouteIranDirect);
        var dialog = new PortableSyncWindow(choices, features) { Owner = OwnerWindow() };
        if (input != null) dialog.LoadInput(input);
        if (dialog.ShowDialog() != true || dialog.Received == null) return;
        int added = await Subscriptions.ImportSyncAsync(dialog.Received.Entries, dialog.Received.Features, notify: false);
        _settings = _settingsCoordinator.Current;
        _servers.Sources = EditionSources;
        var saved = ApplyOverrides(await _servers.GetCachedServersAsync(CancellationToken.None));
        _allRows.Clear();
        foreach (var server in saved)
        {
            var row = new ServerRowViewModel(server) { SourceId = _servers.SourceByServerId.GetValueOrDefault(server.Id),
                IsEdited = _settings.ServerOverrides.Any(o => o.ServerId == server.Id) };
            row.ApplyConnection(_connection.Snapshot);
            if (_healthByServerId.TryGetValue(server.Id, out var health)) row.ApplyHealth(health);
            _allRows.Add(row);
        }
        ApplyFilter(); RestoreSelection(); RebuildSourceFilters(); ConfigureAutoUpdate();
        await Settings.LoadAsync();
        _connection.UpdateSettings(_settingsCoordinator.Current);
        AddMessage = Strings.Format("Transfer.Imported", added);
    }

	private async Task AddTextAsync(string text, string? name)
	{
		string text2 = (text ?? string.Empty).Trim();
        if (PortableSyncTransfer.IsTransfer(text2)) { await ShowPortableTransferAsync(text2); return; }
		if (text2.Length == 0)
		{
			return;
		}

		if (!QrImportService.IsSubscriptionUrl(text2))
		{
			ExtractedConfigs extracted = ConfigTextExtractor.Extract(text2);
			if (!string.IsNullOrWhiteSpace(name) && OpenVpnProfileParser.LooksLikeProfile(text2) &&
                OpenVpnProfileParser.TryParse(text2, out var importedProfile, out _))
                extracted = new ExtractedConfigs(new[] { ShareLinkBuilder.Build(importedProfile! with { Name = name.Trim() }) }, extracted.Rejected);
			if (extracted.Links.Count > 0 && (extracted.Links.Count > 1 || text2.Contains('\n') || text2.Contains('\r') ||
                !ShareLinkParser.TryParse(text2, out VpnServer _, out string _)))
			{
				var imported = await Subscriptions.AddConfigurationsAsync(extracted.Links, null, name, notify: false);
                await ReloadImportedGroupAsync(imported.SourceId);
				AddMessage = extracted.Rejected.Count == 0
                    ? Strings.Format("Group.BatchAdded", imported.AddedCount, imported.Name)
                    : Strings.Format("Group.BatchPartial", imported.AddedCount, extracted.Rejected.Count, imported.Name);
				return;
			}
		}
        if (QrImportService.IsSubscriptionUrl(text2))
        {
            AddMessage = await Subscriptions.AddAsync(text2, name);
            return;
        }
        if (!ShareLinkParser.TryParse(text2, out _, out _))
        {
            AddMessage = Strings.Get(WireGuardConf.LooksLikeProfile(text2) ? "Import.WireGuardInvalid" : "Subs.ImportUnknown");
            return;
        }
		GroupChooserWindow chooser = new GroupChooserWindow(text2, EditionSources)
		{
			Owner = OwnerWindow()
		};
		if (chooser.ShowDialog() == true)
		{
			AddMessage = await Subscriptions.AddConfigurationAsync(text2, chooser.SelectedGroupId, chooser.NewGroupName).ConfigureAwait(continueOnCapturedContext: true);
			SubscriptionSource subscriptionSource = EditionSources.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Name, chooser.NewGroupName, StringComparison.Ordinal));
			if ((object)subscriptionSource != null)
			{
				SelectSource(subscriptionSource.Id);
			}
		}
	}

    private int _importReloadVersion;
    private async Task ReloadImportedGroupAsync(string sourceId)
    {
        int version = ++_importReloadVersion;
        _settings = _settingsCoordinator.Current;
        _servers.Sources = EditionSources;
        // Concurrent subscription fetches and imports must not replace the
        // source-id map while this reload is constructing its rows.
        var provider = _servers.ForSources(EditionSources.ToArray());
        var saved = ApplyOverrides(await provider.GetCachedServersAsync(CancellationToken.None));
        if (_disposed || version != _importReloadVersion) return;
        _allRows.Clear();
        foreach (var server in saved)
        {
            var row = new ServerRowViewModel(server) { SourceId = provider.SourceByServerId.GetValueOrDefault(server.Id),
                IsEdited = _settings.ServerOverrides.Any(o => o.ServerId == server.Id) };
            row.ApplyConnection(_connection.Snapshot);
            if (_healthByServerId.TryGetValue(server.Id, out var health) && Nexora.Infrastructure.Storage.PingCache.Matches(health, server)) row.ApplyHealth(health);
            _allRows.Add(row);
        }
        RebuildSourceFilters();
        SelectSource(sourceId);
        RestoreSelection();
        ConfigureAutoUpdate();
    }

	[RelayCommand]
	private async Task EditServerAsync(ServerRowViewModel? row)
	{
		if (row == null)
		{
			return;
		}
		ServerOverride serverOverride = _settings.ServerOverrides.FirstOrDefault((ServerOverride o) => string.Equals(o.ServerId, row.Server.Id, StringComparison.Ordinal));
		ConfigEditorWindow dialog = new ConfigEditorWindow(row.Server, serverOverride?.Link)
		{
			Owner = OwnerWindow()
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			List<ServerOverride> list = current.ServerOverrides.Where((ServerOverride o) => !string.Equals(o.ServerId, dialog.ServerId, StringComparison.Ordinal)).ToList();
			if (dialog.ResetRequested || dialog.ResultLink.Length == 0)
			{
				return current with
				{
					ServerOverrides = list
				};
			}
			list.Add(new ServerOverride
			{
				ServerId = dialog.ServerId,
				Link = dialog.ResultLink
			});
			return current with
			{
				ServerOverrides = list
			};
		}).ConfigureAwait(continueOnCapturedContext: true);
		AddMessage = Strings.Get(dialog.ResetRequested ? "Edit.ResetDone" : "Edit.Saved");
        _healthByServerId.Remove(row.Server.Id);
        await ReloadImportedGroupAsync(row.SourceId ?? "");
        SelectedServer = Servers.FirstOrDefault(r => r.Server.Id == row.Server.Id);
	}

	public void OfferClipboard()
	{
		try
		{
			if (!Clipboard.ContainsText())
			{
				_logger.Log(LogLevel.Debug, "Ctrl+V pressed, but the clipboard holds no text.");
				return;
			}
			string text = Clipboard.GetText().Trim();
			if (text.Length != 0)
			{
				bool flag = !text.Contains('\n') && !text.Contains('\r') && ShareLinkParser.TryParse(text, out VpnServer _, out string _);
				bool flag2 = !flag && QrImportService.IsSubscriptionUrl(text);
                bool transfer = PortableSyncTransfer.IsTransfer(text);
				bool flag3 = transfer || (!flag && !flag2 && ConfigTextExtractor.Extract(text).Links.Count > 0);
				if (!flag && !flag2 && !flag3)
				{
					_logger.Log(LogLevel.Debug, "The clipboard holds nothing this application can add.");
					return;
				}
				_clipboardText = text;
				ClipboardOffer = Strings.Get(transfer ? "Transfer.Found" : flag ? "Paste.Found" : flag3 ? "Paste.FoundConfigs" : "Paste.FoundSub");
				_logger.Log(LogLevel.Information, flag ? "Offering to add a configuration found on the clipboard." : "Offering to add a subscription found on the clipboard.");
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "Reading the clipboard failed.", exception);
		}
	}

	[RelayCommand]
	private async Task AcceptClipboardAsync()
	{
		string clipboardText = _clipboardText;
		ClipboardOffer = null;
		_clipboardText = string.Empty;
		if (clipboardText.Length != 0)
		{
			await AddTextAsync(clipboardText, null).ConfigureAwait(continueOnCapturedContext: true);
		}
	}

	/// <summary>Adds a configuration file dropped onto the window (TR.conf, WireGuard, OpenVPN or a text of links).</summary>
	public async Task ImportDroppedFileAsync(string path)
	{
		try
		{
			FileInfo file = new FileInfo(path);
			if (!file.Exists)
			{
				AddMessage = Strings.Get("Subs.FileReadFailed");
				return;
			}
			if (file.Length > PortableSyncTransfer.MaxBodyBytes)
			{
				AddMessage = Strings.Get("Subs.FileTooLarge");
				return;
			}
			string content = File.ReadAllText(path).Trim();
			if (content.Length == 0)
			{
				AddMessage = Strings.Get("Subs.FileReadFailed");
				return;
			}
			await AddTextAsync(content, Path.GetFileNameWithoutExtension(path)).ConfigureAwait(continueOnCapturedContext: true);
		}
		catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException)
		{
			_logger.Log(LogLevel.Warning, "The dropped file could not be read.", exception);
			AddMessage = Strings.Get("Subs.FileReadFailed");
		}
	}

	[RelayCommand]
	private void DismissClipboard()
	{
		ClipboardOffer = null;
		_clipboardText = string.Empty;
	}

	public string CopyNotice
	{
		get
		{
			return _copyNotice;
		}
		private set
		{
			if (!string.Equals(_copyNotice, value, StringComparison.Ordinal))
			{
				_copyNotice = value;
				OnPropertyChanged("CopyNotice");
			}
		}
	}

	public async Task CopySelectedConfigAsync()
	{
		ServerRowViewModel? row = SelectedServer;
		if (row == null)
		{
			return;
		}
		string text;
		try
		{
			text = string.IsNullOrWhiteSpace(row.Server.OriginalLink) ? ShareLinkBuilder.Build(row.Server) : row.Server.OriginalLink;
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "Building the config link failed.", exception);
			return;
		}
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			Clipboard.SetText(text);
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "Copying the config link failed.", exception);
			return;
		}
		CopyNotice = Strings.Get("Subs.ConfigCopied");
		try
		{
			await Task.Delay(2500);
		}
		catch (Exception)
		{
		}
		CopyNotice = string.Empty;
	}

	private async Task CopyShareAddressAsync()
	{
		if (string.IsNullOrWhiteSpace(ShareAddress))
		{
			return;
		}
		try
		{
			Clipboard.SetText(ShareAddress);
			ShareCopied = true;
			await Task.Delay(TimeSpan.FromSeconds(2L)).ConfigureAwait(continueOnCapturedContext: true);
			ShareCopied = false;
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Debug, "Copying the shared address failed.", exception);
		}
	}

	[RelayCommand]
	private Task MoveUpAsync(ServerRowViewModel? row)
	{
		return MoveAsync(row, -1);
	}

	[RelayCommand]
	private Task MoveDownAsync(ServerRowViewModel? row)
	{
		return MoveAsync(row, 1);
	}

	private async Task MoveAsync(ServerRowViewModel? row, int offset)
	{
		if (row != null)
		{
			int num = Servers.Select((ServerRowViewModel r) => r.Server.Id).ToList().IndexOf(row.Server.Id);
			if (num >= 0)
			{
				await MoveToAsync(row, num + offset).ConfigureAwait(continueOnCapturedContext: true);
			}
		}
	}

	public void BeginDrag(ServerRowViewModel? row)
	{
		_dragStartedAt = ((row == null) ? (-1) : Servers.IndexOf(row));
		IsArranging = row != null;
	}

	public bool DragOver(ServerRowViewModel? row, ServerRowViewModel? target)
	{
		if (row == null || target == null || row == target)
		{
			return false;
		}
		int num = Servers.IndexOf(row);
		int num2 = Servers.IndexOf(target);
		if (num < 0 || num2 < 0 || num == num2)
		{
			return false;
		}
		Servers.Move(num, num2);
		return true;
	}

	public void CancelDrag()
	{
		if (IsArranging)
		{
			IsArranging = false;
			_dragStartedAt = -1;
			ApplyFilter();
		}
	}

	public async Task EndDragAsync(ServerRowViewModel? row)
	{
		int num = ((row == null) ? (-1) : Servers.IndexOf(row));
		IsArranging = false;
		if (row == null || num < 0 || num == _dragStartedAt)
		{
			_dragStartedAt = -1;
			ApplyFilter();
			return;
		}
		_dragStartedAt = -1;
		List<string> list = new List<string>(Servers.Select((ServerRowViewModel r) => r.Server.Id).ToList());
		IEnumerable<string> enumerable;
		if (_customOrder.Count <= 0)
		{
			enumerable = _allRows.Select((ServerRowViewModel r) => r.Server.Id);
		}
		else
		{
			IEnumerable<string> customOrder = _customOrder;
			enumerable = customOrder;
		}
		foreach (string item in enumerable)
		{
			if (!list.Contains(item, StringComparer.Ordinal))
			{
				list.Add(item);
			}
		}
		foreach (ServerRowViewModel allRow in _allRows)
		{
			if (!list.Contains(allRow.Server.Id, StringComparer.Ordinal))
			{
				list.Add(allRow.Server.Id);
			}
		}
		_customOrder = list;
		UseCustomOrder = true;
		SelectedServer = row;
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings appSettings) => appSettings with
		{
			ServerOrder = _customOrder,
			UseCustomOrder = true
		}).ConfigureAwait(continueOnCapturedContext: true);
	}

	public async Task MoveToAsync(ServerRowViewModel? row, int targetVisibleIndex)
	{
		if (row == null)
		{
			return;
		}
		if (!UseCustomOrder || _customOrder.Count == 0)
		{
			_customOrder = Servers.Select((ServerRowViewModel r) => r.Server.Id).ToList();
			foreach (ServerRowViewModel allRow in _allRows)
			{
				if (!_customOrder.Contains(allRow.Server.Id, StringComparer.Ordinal))
				{
					_customOrder.Add(allRow.Server.Id);
				}
			}
			UseCustomOrder = true;
		}
		int num = _customOrder.IndexOf(row.Server.Id);
		if (num < 0)
		{
			return;
		}
		List<string> list = Servers.Select((ServerRowViewModel r) => r.Server.Id).ToList();
		int num2 = list.IndexOf(row.Server.Id);
		if (num2 < 0 || targetVisibleIndex == num2)
		{
			return;
		}
		targetVisibleIndex = Math.Clamp(targetVisibleIndex, 0, list.Count - 1);
		int num3 = _customOrder.IndexOf(list[targetVisibleIndex]);
		if (num3 >= 0)
		{
			_customOrder.RemoveAt(num);
			int num4 = _customOrder.IndexOf(list[targetVisibleIndex]);
			num4 = ((num4 < 0) ? Math.Min(num3, _customOrder.Count) : num4);
			if (targetVisibleIndex > num2)
			{
				num4 = Math.Min(num4 + 1, _customOrder.Count);
			}
			_customOrder.Insert(num4, row.Server.Id);
			ApplyFilter();
			SelectedServer = row;
			_settings = await _settingsCoordinator.UpdateAsync((AppSettings appSettings) => appSettings with
			{
				ServerOrder = _customOrder,
				UseCustomOrder = true
			}).ConfigureAwait(continueOnCapturedContext: true);
		}
	}

	[RelayCommand]
	private async Task ToggleFavouriteAsync(ServerRowViewModel? row)
	{
		if (row != null)
		{
			row.IsFavourite = !row.IsFavourite;
			List<string> favourites = (from r in _allRows
				where r.IsFavourite
				select r.Server.Id).ToList();
			ApplyFilter();
			_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				FavouriteServerIds = favourites
			}).ConfigureAwait(continueOnCapturedContext: true);
		}
	}

    public Func<SourceFilterViewModel, bool>? ConfirmSourceRemoval { get; set; }

	[RelayCommand]
	private async Task RemoveSourceAsync(SourceFilterViewModel? filter)
	{
        if (filter?.SourceId is not string sourceId || Subscriptions.Find(sourceId) == null) return;
        bool OwnsConnection() => _connection.Snapshot.Server is { } server &&
            (_servers.SourceByServerId.GetValueOrDefault(server.Id) == sourceId ||
             server.Id.EndsWith("@" + sourceId, StringComparison.Ordinal));
        bool accepted;
        if (ConfirmSourceRemoval != null) accepted = ConfirmSourceRemoval(filter);
        else
        {
            var dialog = new ConfirmWindow("RemoveSource.Title", OwnsConnection() ? "RemoveSource.ActiveBody" : "RemoveSource.Body",
                "RemoveSource.Yes", "RemoveSource.No", allowDoNotAskAgain: false) { Owner = OwnerWindow() };
            dialog.ShowDialog();
            accepted = dialog.Confirmed;
        }
        if (!accepted) return;
        if (OwnsConnection())
        {
            await _connection.DisconnectAsync(CancellationToken.None);
            // Do not delete a configuration while its connection is still active.
            if (_connection.HasRunningCore || _connection.State is not (ConnectionState.Disconnected or ConnectionState.Faulted)) return;
        }
        await Subscriptions.RemoveAsync(sourceId, notify: false);
        await ReloadImportedGroupAsync(SelectedSourceId == sourceId ? "" : SelectedSourceId ?? "");
	}

	[RelayCommand]
	private void SelectSource(string? sourceId)
	{
		SelectedSourceId = string.IsNullOrEmpty(sourceId) || !EditionSources.Any(s => s.Id == sourceId) ? null : sourceId;
        if (SelectedServer?.SourceId != SelectedSourceId) SelectedServer = null;
		foreach (SourceFilterViewModel sourceFilter in SourceFilters)
		{
			sourceFilter.IsSelected = string.Equals(sourceFilter.SourceId, SelectedSourceId, StringComparison.Ordinal);
		}
		ApplyFilter();
	}

	[RelayCommand]
    private async Task PingOneAsync(ServerRowViewModel? row)
    {
        if (row is not null && row.IsLocation) await RunPingRowsAsync(new[] { row });
    }

	[RelayCommand]
	private async Task SetAutoUpdateAsync(object? parameter)
	{
		string s;
		if (parameter is int num)
		{
			s = num.ToString(CultureInfo.InvariantCulture);
		}
		else
		{
			s = ((!(parameter is string text)) ? null : text);
		}
		if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			AutoUpdateHours = Math.Clamp(result, 1, 168);
			AutoUpdateEnabled = true;
		}
		else
		{
			AutoUpdateEnabled = !AutoUpdateEnabled;
		}
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			AutoUpdateSubscriptions = AutoUpdateEnabled,
			AutoUpdateIntervalHours = AutoUpdateHours,
			AutoUpdatePrompted = true
		}).ConfigureAwait(continueOnCapturedContext: true);
		Settings.Adopt(_settings);
		ShowAutoUpdateSuggestion = false;
		ConfigureAutoUpdate();
	}

	private void ApplyButtonAppearance(AppSettings settings)
	{
		IsTunSelected = settings.Mode == TunnelMode.Tun;
		ConnectShape = settings.ConnectButtonShape;
		ConnectSize = Math.Clamp(settings.ConnectButtonSize, 96.0, 260.0);
		BestServerOnTop = settings.BestServerOnTop;
		OnPropertyChanged("ConnectButtonText");
	}

	[RelayCommand]
	private async Task ConfirmIntervalAsync()
	{
		bool flag = !int.TryParse(CustomHours, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours);
		if (!flag)
		{
			bool flag2 = ((hours < 1 || hours > 168) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			ErrorMessage = Strings.Get("Update.OutOfRange");
			return;
		}
		await ApplyIntervalAsync(hours).ConfigureAwait(continueOnCapturedContext: true);
		if (UpdateIntervals.Contains(hours))
		{
			_movingIntervalEntry = true;
			try
			{
				SelectedInterval = hours;
			}
			finally
			{
				_movingIntervalEntry = false;
			}
		}
		else
		{
			IntervalConfirmed = true;
		}
		OnPropertyChanged("IntervalSummary");
	}

	private async Task ApplyIntervalAsync(int hours)
	{
		AutoUpdateHours = Math.Clamp(hours, 1, 168);
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			AutoUpdateIntervalHours = AutoUpdateHours,
			AutoUpdateSubscriptions = AutoUpdateEnabled,
			AutoUpdatePrompted = true
		}).ConfigureAwait(continueOnCapturedContext: true);
		Settings.Adopt(_settings);
		ConfigureAutoUpdate();
	}

	[RelayCommand]
	private async Task EditSourceAsync(SourceFilterViewModel? filter)
	{
		if (filter?.SourceId == null)
		{
			return;
		}
		SubscriptionSource subscriptionSource = Subscriptions.Find(filter.SourceId);
		if ((object)subscriptionSource != null)
		{
			AddSourceWindow addSourceWindow = new AddSourceWindow
			{
				Owner = OwnerWindow()
			};
			addSourceWindow.LoadForEdit(subscriptionSource.Value, subscriptionSource.Name);
			if (addSourceWindow.ShowDialog() == true && addSourceWindow.SourceText.Length != 0)
			{
				AddMessage = await Subscriptions.EditAsync(filter.SourceId, addSourceWindow.SourceText, addSourceWindow.SourceName).ConfigureAwait(continueOnCapturedContext: true);
			}
		}
	}

	private IReadOnlyList<VpnServer> ApplyOverrides(IReadOnlyList<VpnServer> servers)
	{
		if (_settings.ServerOverrides.Count == 0)
		{
			return servers;
		}
		Dictionary<string, string> dictionary = _settings.ServerOverrides.GroupBy((ServerOverride o) => o.ServerId, StringComparer.Ordinal).ToDictionary((IGrouping<string, ServerOverride> g) => g.Key, (IGrouping<string, ServerOverride> g) => g.Last().Link, StringComparer.Ordinal);
		List<VpnServer> list = new List<VpnServer>(servers.Count);
		foreach (VpnServer server2 in servers)
		{
			if (dictionary.TryGetValue(server2.Id, out var value) && ShareLinkParser.TryParse(value, out VpnServer server, out string _))
			{
				list.Add(server with
				{
					Id = server2.Id,
					Source = server2.Source
				});
			}
			else
			{
				list.Add(server2);
			}
		}
		return list;
	}

	private void RebuildSourceFilters()
	{
        if (SelectedSourceId != null && !EditionSources.Any(s => s.Id == SelectedSourceId))
            SelectedSourceId = null;
		OnPropertyChanged("HasSeveralSources");
		SourceFilters.Clear();
		SourceFilters.Add(new SourceFilterViewModel(null, Strings.Get("Subs.All"), 0)
		{
			IsSelected = (SelectedSourceId == null)
		});
		foreach (SubscriptionSource source in EditionSources)
		{
			int count = Enumerable.Count(_allRows, (ServerRowViewModel r) => r.IsLocation && string.Equals(r.SourceId, source.Id, StringComparison.Ordinal));
            var sourceRows = _allRows.Where(r => r.SourceId == source.Id).ToArray();
            string detail = string.Join(" · ", new[] { SourceSummary.Protocols(source, sourceRows), SourceSummary.Countries(sourceRows) }.Where(s => s.Length > 0));
			SourceFilters.Add(new SourceFilterViewModel(source.Id, SourceTag(source), count, detail)
			{
				IsSelected = string.Equals(source.Id, SelectedSourceId, StringComparison.Ordinal)
			});
		}
		if (SelectedSourceId != null && !EditionSources.Any((SubscriptionSource x) => string.Equals(x.Id, SelectedSourceId, StringComparison.Ordinal)))
		{
			SelectedSourceId = null;
			ApplyFilter();
		}
	}

	private void ApplyFilter(bool updateSummary = true)
	{
		if (IsArranging)
		{
			return;
		}
		string chosenId = SelectedServer?.Server.Id;
		ApplyFilterCore(updateSummary);
		if (chosenId != null && SelectedServer == null)
		{
			SelectedServer = Servers.FirstOrDefault((ServerRowViewModel r) => string.Equals(r.Server.Id, chosenId, StringComparison.Ordinal));
		}
	}

	private void ApplyFilterCore(bool updateSummary)
	{
        if (updateSummary)
        {
            ServerRowViewModel.NumberDuplicateNames(_allRows);
            RefreshSubscriptionCards();
            ShowQuickServers();
        }
        IEnumerable<ServerRowViewModel> source = VisibleSourceRows();
		if (UseCustomOrder && _customOrder.Count > 0)
		{
			Dictionary<string, int> position = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int num = 0; num < _customOrder.Count; num++)
			{
				position[_customOrder[num]] = num;
			}
			List<ServerRowViewModel> list = source.OrderBy((ServerRowViewModel r) => (!position.TryGetValue(r.Server.Id, out var value)) ? int.MaxValue : value).ThenBy((ServerRowViewModel r) => r.Name, StringComparer.CurrentCulture).ToList();
            SyncServerRows(list);
            return;
		}
        if (!_useOriginalServerOrder)
        {
            if (SortByName)
                source = SortDescending
                    ? source.OrderByDescending(r => r.Name, StringComparer.CurrentCulture)
                    : source.OrderBy(r => r.Name, StringComparer.CurrentCulture);
            else
            {
                // Only measured, successful pings participate in numeric ranking.
                // Favorites and the selected/connected row must not override latency.
                var measuredFirst = source.OrderBy(r => r.HasBeenTested && (!r.IsReachable || !r.LatencyMilliseconds.HasValue) ? 2 :
                    !r.IsPinging && r.IsLocation && r.IsReachable && r.LatencyMilliseconds.HasValue ? 0 : 1);
                source = SortDescending
                    ? measuredFirst.ThenByDescending(r => r.IsReachable ? r.LatencyMilliseconds ?? -1 : -1)
                    : measuredFirst.ThenBy(r => r.IsReachable ? r.LatencyMilliseconds ?? int.MaxValue : int.MaxValue);
            }
        }
        SyncServerRows(source.ToArray());
	}

    private void SyncServerRows(System.Collections.Generic.IEnumerable<ServerRowViewModel> source)
    {
        var desired = source.ToArray();
        var keep = desired.ToHashSet();
        for (int i = Servers.Count - 1; i >= 0; i--) if (!keep.Contains(Servers[i])) Servers.RemoveAt(i);
        for (int i = 0; i < desired.Length; i++)
        {
            int current = Servers.IndexOf(desired[i]);
            if (current < 0) Servers.Insert(i, desired[i]);
            else if (current != i) Servers.Move(current, i);
        }
    }

	[RelayCommand]
	private async Task AcceptAutoUpdateAsync()
	{
		await AnswerAutoUpdateAsync(enable: true).ConfigureAwait(continueOnCapturedContext: true);
	}

	[RelayCommand]
	private async Task DismissAutoUpdateAsync()
	{
		await AnswerAutoUpdateAsync(enable: false).ConfigureAwait(continueOnCapturedContext: true);
	}

	private async Task AnswerAutoUpdateAsync(bool enable)
	{
        AutoUpdateEnabled = enable;
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			AutoUpdateSubscriptions = enable,
			AutoUpdatePrompted = true
		}).ConfigureAwait(continueOnCapturedContext: true);
		Settings.Adopt(_settings);
		ShowAutoUpdateSuggestion = false;
		ConfigureAutoUpdate();
	}

    private readonly Dictionary<string, DateTimeOffset> _subscriptionRetryAfter = new(StringComparer.Ordinal);

    private bool IsRefreshDue(SubscriptionSource source, DateTimeOffset now) =>
        !source.IsInactiveAt(now) &&
        (!_subscriptionRetryAfter.TryGetValue(source.Id, out var retry) || now >= retry) &&
        (source.LastUpdatedUtc is not { } last || now - last >= TimeSpan.FromHours(Math.Clamp(_settingsCoordinator.Current.AutoUpdateIntervalHours, 1, 168)));

    private void ConfigureAutoUpdate()
    {
        var settings = _settingsCoordinator.Current;
        if (settings.AutoUpdateSubscriptions && settings.Subscriptions.Any(s => s.IsEnabled && s.Kind == SubscriptionKind.Url))
        {
            if (_autoUpdateTimer.IsEnabled) return;
            _autoUpdateTimer.Interval = TimeSpan.FromSeconds(30);
            _autoUpdateTimer.Start();
        }
        else _autoUpdateTimer.Stop();
    }

    private async Task AutoUpdateAsync()
    {
        var settings = _settingsCoordinator.Current;
        if (_disposed || !settings.AutoUpdateSubscriptions || IsBusy || IsRefreshing || IsUpdatingSubscriptions ||
            State is ConnectionState.Preparing or ConnectionState.Connecting or ConnectionState.Reconnecting or ConnectionState.Disconnecting)
            return;

        var now = DateTimeOffset.UtcNow;
        if (settings.Subscriptions.Any(s => s.Kind == SubscriptionKind.Url && s.IsEnabled && IsRefreshDue(s, now)))
            await LoadServersAsync(automatic: true);
    }

	private async void OnSourcesChanged(object? sender, EventArgs e)
	{
        try
        {
            var previous = _servers.Sources.ToDictionary(s => s.Id, StringComparer.Ordinal);
            _settings = Subscriptions.CurrentSettings;
            var sources = EditionSources.ToArray();
            var changed = sources.Where(s => s.IsEnabled && s.Kind == SubscriptionKind.Url &&
                (!previous.TryGetValue(s.Id, out var old) || old.Value != s.Value || !old.IsEnabled)).ToArray();
            string target = sources.LastOrDefault(s => !previous.ContainsKey(s.Id))?.Id ?? SelectedSourceId ?? "";
            // Manual configs and saved groups appear immediately, without fetching or probing other subscriptions.
            await ReloadImportedGroupAsync(target);
            foreach (var source in changed)
                await LoadServersAsync(source.Id);
        }
        catch (Exception exception)
        {
            _logger.Log(LogLevel.Warning, "Updating changed sources failed.", exception);
            ErrorMessage = Describe(exception);
        }
	}

	private void OnSettingsChanged(object? sender, AppSettings settings)
	{
		_settings = settings;
        AutoUpdateEnabled = settings.AutoUpdateSubscriptions;
        AutoUpdateHours = settings.AutoUpdateIntervalHours;
		IsSharingEnabled = settings.ShareOnLocalNetwork;
		ApplyButtonAppearance(settings);
		UpdateShareAddress();
		ConfigureAutoUpdate();
		ServerRowViewModel.Translate = settings.TranslateServerNames;
		foreach (ServerRowViewModel allRow in _allRows)
		{
			allRow.RefreshLanguage();
		}
		RebuildSourceFilters();
		ApplyFilter();
        StatusText = Strings.Get("Status." + (State == ConnectionState.Faulted ? "Failed" : State.ToString()));
        CurrentServerText = DisplayName(_connection.Snapshot.Server) ?? "—";
        StatusDetail = _connection.Snapshot.Server != null ? CurrentServerText : Strings.Get("Detail.ChooseServer");
		RaiseLanguageDependent();
        OnPropertyChanged(nameof(PingButtonText));
        Subscriptions.Load(settings);
	}

	private async Task RememberServerAsync(VpnServer server)
	{
		string nameNow = DisplayName(server) ?? server.Name;
		if (!string.Equals(_settings.LastServerId, server.Id, StringComparison.Ordinal) || !string.Equals(_settings.LastServerName, nameNow, StringComparison.Ordinal))
		{
			List<string> recent = new List<string> { server.Id };
			recent.AddRange(_settings.RecentServerIds.Where((string id) => !string.Equals(id, server.Id, StringComparison.Ordinal)).Take(9));
			_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) => current with
			{
				LastServerId = server.Id,
				LastServerName = nameNow,
				RecentServerIds = recent
			}).ConfigureAwait(continueOnCapturedContext: true);
			RaiseLastServer();
		}
	}

	private void RaiseLastServer()
	{
		OnPropertyChanged("LastServerName");
		OnPropertyChanged("HasLastServer");
	}

	[RelayCommand]
	private async Task ConnectToLastAsync()
	{
		ServerRowViewModel serverRowViewModel = Servers.FirstOrDefault((ServerRowViewModel r) => string.Equals(r.Server.Id, _settings.LastServerId, StringComparison.Ordinal));
		if (serverRowViewModel == null)
		{
			ErrorMessage = EmptyServersText;
			return;
		}
		SelectedServer = serverRowViewModel;
		await ToggleConnectionAsync().ConfigureAwait(continueOnCapturedContext: true);
	}

	private void UpdateShareAddress()
	{
		if (!_settings.ShareOnLocalNetwork)
		{
			ShareAddress = string.Empty;
			return;
		}
		try
		{
			using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
			socket.Connect("8.8.8.8", 65530);
			string value = (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
			string shareAddress;
			if (!string.IsNullOrEmpty(value))
			{
				IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
				DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(1, 2, invariantCulture);
				handler.AppendFormatted(value);
				handler.AppendLiteral(":");
				handler.AppendFormatted(_settings.HttpPort);
				shareAddress = string.Create(invariantCulture, ref handler);
			}
			else
			{
				shareAddress = string.Empty;
			}
			ShareAddress = shareAddress;
		}
		catch (SocketException)
		{
			ShareAddress = string.Empty;
		}
	}

	private string LatencyForPanel(ConnectionSnapshot snapshot)
    {
        return snapshot.TrafficVerified && snapshot.Latency.HasValue
            ? $"{snapshot.Latency.Value.TotalMilliseconds:F0} {Strings.Get("Servers.PingUnit")}" : "—";
    }

	private void OnAppUsageIncreased(object? sender, IReadOnlyList<AppUsage> increases)
	{
		Dispatcher dispatcher = Application.Current?.Dispatcher;
		if (dispatcher == null || dispatcher.CheckAccess())
		{
			RecordAppUsage(increases);
			return;
		}
		dispatcher.BeginInvoke((Action)(() =>
		{
			RecordAppUsage(increases);
		}));
	}

	private void OnSnapshotChanged(object? sender, ConnectionSnapshot snapshot)
	{
		Application.Current?.Dispatcher.Invoke(() =>
		{
			State = snapshot.State;
            RefreshReconnectRequirement();
            foreach (var row in _allRows) row.ApplyConnection(snapshot);
            AdoptConnectedLatency(snapshot);
			string statusText = snapshot.State switch
			{
				ConnectionState.Connected => Strings.Get("Status.Connected"), 
				ConnectionState.Connecting => Strings.Get("Status.Connecting"), 
				ConnectionState.Preparing => Strings.Get("Status.Preparing"), 
				ConnectionState.Reconnecting => Strings.Get("Status.Reconnecting"), 
				ConnectionState.Disconnecting => Strings.Get("Status.Disconnecting"), 
				ConnectionState.Faulted => Strings.Get("Status.Failed"), 
				_ => Strings.Get("Status.Disconnected"), 
			};
			StatusText = statusText;
			switch (snapshot.State)
			{
			case ConnectionState.Connected:
				statusText = DisplayName(snapshot.Server) ?? Strings.Get("Status.Connected");
				break;
			case ConnectionState.Preparing:
			case ConnectionState.Connecting:
				statusText = DisplayName(snapshot.Server) ?? Strings.Get("Detail.PleaseWait");
				break;
			case ConnectionState.Reconnecting:
				statusText = Strings.Get("Detail.Restoring");
				break;
			case ConnectionState.Faulted:
				statusText = Strings.Get("Detail.Failed");
				break;
			default:
				statusText = Strings.Get("Detail.ChooseServer");
				break;
			}
			StatusDetail = statusText;
			LatencyText = LatencyForPanel(snapshot);
			CurrentServerText = DisplayName(snapshot.Server) ?? "—";
			BytesDownloaded = snapshot.BytesDownloaded;
			BytesUploaded = snapshot.BytesUploaded;
			if (snapshot.BytesDownloaded > 0 || snapshot.BytesUploaded > 0)
			{
				_sessionDownloaded = snapshot.BytesDownloaded;
				_sessionUploaded = snapshot.BytesUploaded;
			}
			RecordHistory(snapshot);
			RefreshExitAddressIfSettled(snapshot.State);
			RaiseLastServer();
			if (snapshot.State == ConnectionState.Connected)
			{
				Speed.Add(snapshot.BytesDownloaded, snapshot.BytesUploaded, DateTimeOffset.Now);
			}
			else if (Speed.HasData)
			{
				Speed.Reset();
			}
			if (snapshot.State == ConnectionState.Connected)
			{
				RecordUsage(snapshot.BytesDownloaded, snapshot.BytesUploaded);
			}
			if (snapshot.State == ConnectionState.Connected)
			{
				_lastConnectedServerId = snapshot.Server?.Id ?? _lastConnectedServerId;
				VpnServer server = snapshot.Server;
				if ((object)server != null)
				{
					RememberServerAsync(server);
				}
			}
			if (snapshot.State == ConnectionState.Faulted && (object)snapshot.Error != null)
			{
				ErrorMessage = FriendlyError(snapshot.Error);
                if (_connection.IsKillSwitchEngaged)
                    ErrorMessage += " " + Strings.Get("KillSwitch.Blocked");
				LastDiagnostic = snapshot.Error.Diagnostic ?? snapshot.Error.Code.ToString();
				if (FailoverEnabled && !_connection.IsChoosingBestServer)
				{
					FailoverAsync();
				}
			}
			if (snapshot.State == ConnectionState.Connected)
			{
				_failoverTried.Clear();
			}
			RaiseLanguageDependent();
		});
	}

	private string? DisplayName(VpnServer? server)
	{
		if ((object)server == null)
		{
			return null;
		}
		return (_allRows.FirstOrDefault((ServerRowViewModel r) => string.Equals(r.Server.Id, server.Id, StringComparison.Ordinal)) ?? new ServerRowViewModel(server)).Name;
	}

	private void RaiseLanguageDependent()
	{
		OnPropertyChanged("DownloadNumber");
		OnPropertyChanged("DownloadUnit");
		OnPropertyChanged("UploadNumber");
		OnPropertyChanged("UploadUnit");
		OnPropertyChanged("ConnectButtonText");
		OnPropertyChanged("IsConnected");
		OnPropertyChanged("IsBusyConnecting");
		OnPropertyChanged("CanConnect");
		OnPropertyChanged("CanCancelConnecting");
		OnPropertyChanged("CanChangeServer");
		OnPropertyChanged("ServerListLockReason");
		OnPropertyChanged("SessionDuration");
		OnPropertyChanged("IntervalSummary");
		foreach (NavEntryViewModel navEntry in NavEntries)
		{
			navEntry.RefreshLanguage();
		}
	}

	private static string FriendlyError(VpnError error)
	{
		switch (error.Code)
		{
		case VpnErrorCode.ServerUnreachable:
			return Strings.Get("Error.ServerNoResponse");
		case VpnErrorCode.ConnectionTimeout:
			return Strings.Get("Error.Timeout");
		case VpnErrorCode.HandshakeFailed:
			return Strings.Get("Error.TrafficVerification");
        case VpnErrorCode.NoInternet:
            return Strings.Get("Error.TunNoInternet");
		case VpnErrorCode.TlsHandshakeFailed:
			return Strings.Get("Error.Tls");
        case VpnErrorCode.CertificatePinRequired:
            return Strings.Get("Error.CertificatePin");
		case VpnErrorCode.DnsResolutionFailed:
			return Strings.Get("Error.Dns");
		case VpnErrorCode.AuthenticationFailed:
			return Strings.Get("Error.Authentication");
		case VpnErrorCode.LocalPortUnavailable:
			return Strings.Get("Error.PortBusy");
		case VpnErrorCode.ConnectionLost:
			return Strings.Get("Error.Dropped");
		case VpnErrorCode.ElevationDenied:
			return Strings.Get("Error.NeedsAdmin");
		case VpnErrorCode.CoreBinaryMissing:
			return Strings.Get("Error.CoreMissing");
		case VpnErrorCode.CoreStartFailed:
			return Strings.Get("Error.CoreFailed");
        case VpnErrorCode.KillSwitchFailed:
            return Strings.Get("Error.KillSwitch");
		case VpnErrorCode.ProxyApplyFailed:
			return Strings.Get("Error.ProxyFailed");
        case VpnErrorCode.SubscriptionExpired:
            return Strings.Get("Subs.RefreshExpired");
        case VpnErrorCode.TrafficQuotaExceeded:
            return Strings.Get("Subs.RefreshQuota");
        case VpnErrorCode.TunAdapterUnavailable:
            return Strings.Get("Error.TunAdapter");
		case VpnErrorCode.ServerListEmpty:
			return Strings.Get("Error.NoServers");
		case VpnErrorCode.BackendUnavailable:
			return Strings.Get("Error.Subscription");
		case VpnErrorCode.InvalidConfiguration:
			return Strings.Get("Error.BadConfig");
		case VpnErrorCode.UnsupportedProtocol:
			return Strings.Get("Error.Unsupported");
		default:
			return Strings.Get("Error.Generic");
		}
	}

	private static string Describe(Exception ex)
	{
		if (!(ex is VpnException ex2))
		{
			if (!(ex is HttpRequestException))
			{
				if (ex is TaskCanceledException)
				{
					return Strings.Get("Error.Generic");
				}
				return Strings.Get("Error.Generic");
			}
			return Strings.Get("Error.Subscription");
		}
		return FriendlyError(ex2.Error);
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			_sessionTimer.Stop();
			_autoUpdateTimer.Stop();
			_connection.SnapshotChanged -= OnSnapshotChanged;
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            _exitGeneration++;
            _exitCts?.Cancel();
			_connection.AppUsageIncreased -= OnAppUsageIncreased;
			Settings.SettingsChanged -= OnSettingsChanged;
			_proxyGuard.Stop();
			Subscriptions.SourcesChanged -= OnSourcesChanged;
			_refreshCts?.Cancel();
            _refreshCts?.Dispose();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnSelectedServerChanged(ServerRowViewModel? value)
    {
        RefreshSubscriptionCards();
        // Browsing, copying and exporting must never alter the active tunnel.
        OnPropertyChanged(nameof(ConnectButtonText));
    }

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBytesDownloadedChanged(long value)
	{
		OnPropertyChanged("DownloadNumber");
		OnPropertyChanged("DownloadUnit");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBytesUploadedChanged(long value)
	{
		OnPropertyChanged("UploadNumber");
		OnPropertyChanged("UploadUnit");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAppUsageDaysChanged(int value)
	{
		SelectedBar = null;
		DateTimeOffset now = DateTimeOffset.Now;
		ShowUsage(_settings.UsageFor(CurrentEdition), now);
		ShowAppUsage(_settings.AppUsageFor(CurrentEdition), now);
		ShowServerUsage(_settings.History, now);
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnExitAddressChanged(string value)
	{
		RaiseExit();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsCheckingExitChanged(bool value)
	{
		OnPropertyChanged("ExitAddressText");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsExitVisibleChanged(bool value)
	{
		RaiseExit();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnRouteIranDirectChanged(bool value)
	{
		SaveRoutingThenApplyAsync();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnFailoverEnabledChanged(bool value)
	{
		SaveRoutingAsync();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnCustomHoursChanged(string value)
	{
		string text = new string(new ReadOnlySpan<char>(value.Where(char.IsAsciiDigit).ToArray()));
		if (!string.Equals(text, value, StringComparison.Ordinal))
		{
			CustomHours = text;
			return;
		}
		IntervalConfirmed = false;
		OnPropertyChanged("IntervalSummary");
		OnPropertyChanged("CanConfirmInterval");
		OnPropertyChanged("ShowIntervalConfirm");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnSelectedIntervalChanged(int value)
	{
		OnPropertyChanged("IsCustomInterval");
		OnPropertyChanged("ShowIntervalConfirm");
		if (value == 0)
		{
			CustomHours = AutoUpdateHours.ToString(CultureInfo.InvariantCulture);
			IntervalConfirmed = false;
			OnPropertyChanged("IntervalSummary");
			OnPropertyChanged("CanConfirmInterval");
			OnPropertyChanged("ShowIntervalConfirm");
		}
		else
		{
			OnPropertyChanged("IntervalSummary");
			if (!_movingIntervalEntry)
			{
				ApplyIntervalAsync(value);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIntervalConfirmedChanged(bool value)
	{
		OnPropertyChanged("ShowIntervalConfirm");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsSubscriptionChanged(bool value)
	{
		if ((object)_settings != null)
		{
			_servers.Sources = EditionSources;
			RefreshServersAsync();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnNavIndexChanged(int value)
	{
		foreach (NavEntryViewModel navEntry in NavEntries)
		{
			navEntry.IsCurrent = navEntry.Index == value;
		}
		OnPropertyChanged("TabIndex");
		if (value == 4)
		{
			LoadAccountAsync();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnNavRailPinnedChanged(bool value)
	{
		_settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			NavRailPinned = value
		});
	}
}
