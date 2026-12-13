using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.Views;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;

namespace Nexora.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
	private readonly SettingsCoordinator _settingsCoordinator;

	private readonly ConnectionManager _connection;

	private readonly IAppLogger _logger;

	private readonly WindowsStartupRegistration _startup;

	private readonly UpdateService _updates;

	private bool _wired;
    private bool _fragmentTls, _exclusiveConnection;
    public bool FragmentTls
    {
        get => _fragmentTls;
        set { if (SetProperty(ref _fragmentTls, value)) Apply(); }
    }
    public bool ExclusiveConnection
    {
        get => _exclusiveConnection;
        set { if (SetProperty(ref _exclusiveConnection, value)) Apply(); }
    }


	private AppSettings _settings;

	private bool _loading;

	[ObservableProperty]
	private bool _isTunMode;

	[ObservableProperty]
	private bool _blockAds;

	[ObservableProperty]
	private bool _blockAdultContent;

	[ObservableProperty]
	private bool _blockMalware;

	[ObservableProperty]
	private bool _autoConnectOnStartup;

	[ObservableProperty]
	private bool _confirmBeforeDisconnect;

	[ObservableProperty]
	private CloseBehaviour _closeBehaviour;

	[ObservableProperty]
	private bool _startWithWindows;

	[ObservableProperty]
	private bool _autoUpdateSubscriptions;

	[ObservableProperty]
	private bool _shareOnLocalNetwork;

	[ObservableProperty]
	private bool _translateServerNames;

	[ObservableProperty]
	private bool _splitTunnelEnabled;

	[ObservableProperty]
	private string _socksPort;

	[ObservableProperty]
	private string _httpPort;

	[ObservableProperty]
	private string _tunnelDns;

	[ObservableProperty]
	private bool _isPersian;

	[ObservableProperty]
	private string _themeKey;

	[ObservableProperty]
	private string _accentColour;

	[ObservableProperty]
	private bool _coloursOnly;

	[ObservableProperty]
	private string _newBypassSite;

	[ObservableProperty]
	private string _directDns;

	[ObservableProperty]
	private bool _fakeDns;

	[ObservableProperty]
	private DomainStrategy _directDomainStrategy;

	[ObservableProperty]
	private bool _isSubscriptionEdition;

	public const double FollowTheme = -1.0;

	[ObservableProperty]
	private double _roundness;

	[ObservableProperty]
	private double _airiness;

	[ObservableProperty]
	private double _edgeWeight;

	[ObservableProperty]
	private ServerListLayout _serverLayout;

	[ObservableProperty]
	private string _presetName;

	private static readonly JsonSerializerOptions LookFileFormat = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	[ObservableProperty]
	private string? _statusMessage;

	[ObservableProperty]
	private bool _isCheckingForUpdate;

	[ObservableProperty]
	private string _updateStatus;

	private bool _asking;

	private (ConnectButtonShape Shape, double Size, bool BestOnTop)? _shapeInForce;

	private string? _themeInForce;

	private string? _accentInForce;

	[ObservableProperty]
	private string _previewThemeKey;
    private AppearancePreset? _lookBeforePreview;

	[ObservableProperty]
	private bool _isPreviewingTheme;

	[ObservableProperty]
	private bool _languageChangePending;

	private bool _languageAtStart;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? addBypassSiteCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? removeBypassSiteCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? savePresetCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<AppearancePreset?>? exportPresetCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? importPresetCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<AppearancePreset?>? applyPresetCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<AppearancePreset?>? deletePresetCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? setModeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? setLanguageCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? checkForUpdateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? addBypassAppCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? removeBypassAppCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? chooseThemeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? acceptThemeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? cancelThemeCommand;

	public IReadOnlyList<CloseBehaviour> CloseBehaviours { get; }

	public AppearanceViewModel Appearance { get; }

	public ObservableCollection<string> BypassApps { get; }

	public ObservableCollection<string> BypassSites { get; }

	public bool HasBypassSites => BypassSites.Count > 0;

	public bool HasBypassApps => BypassApps.Count > 0;

	public IReadOnlyList<DomainStrategy> DomainStrategies { get; }

	public string EditionExplanation => Strings.Get(IsSubscriptionEdition ? "Edition.PaidBody" : "Edition.FreeBody");

	public bool IsPreRelease { get; }

	public IReadOnlyList<ThemeOptionViewModel> Themes { get; }

	public IReadOnlyList<double> RoundnessChoices { get; }

	public IReadOnlyList<double> DensityChoices { get; }

	public IReadOnlyList<double> EdgeChoices { get; }

	public IReadOnlyList<ServerListLayout> ServerLayouts { get; }

	public bool ThemeShapesToo
	{
		get
		{
			return !ColoursOnly;
		}
        set
        {
            if (ColoursOnly == !value) return;
            ColoursOnly = !value;
            if (!_loading && IsPreviewingTheme)
            {
                ShowThemeShape(PreviewThemeKey);
                Repaint(PreviewThemeKey, null);
            }
        }
	}

	private double? RoundnessOrNull
	{
		get
		{
			if (!(Roundness < 0.0))
			{
				return Roundness;
			}
			return null;
		}
	}

	private double? AirinessOrNull
	{
		get
		{
			if (!(Airiness < 0.0))
			{
				return Airiness;
			}
			return null;
		}
	}

	private double? EdgeOrNull
	{
		get
		{
			if (!(EdgeWeight < 0.0))
			{
				return EdgeWeight;
			}
			return null;
		}
	}

	public ObservableCollection<AppearancePreset> Presets { get; }

	public bool HasPresets => Presets.Count > 0;

	public bool IsProxyMode => !IsTunMode;

	public bool IsEnglish => !IsPersian;

	public bool SplitTunnelAvailable => IsTunMode;

	public string SplitTunnelNote => Strings.Get(IsTunMode ? "Settings.SplitTunnelOn" : "Settings.SplitTunnelOff");

	public string ModeExplanation => Strings.Get(IsTunMode ? "Settings.ModeTun" : "Settings.ModeProxy");

	public string Version => typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.9.0";

	public DashboardViewModel? Dashboard { get; set; }

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsTunMode
	{
		get
		{
			return _isTunMode;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isTunMode, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsTunMode);
				_isTunMode = value;
				OnIsTunModeChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsTunMode);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool BlockAds
	{
		get
		{
			return _blockAds;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_blockAds, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BlockAds);
				_blockAds = value;
				OnBlockAdsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BlockAds);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool BlockAdultContent
	{
		get
		{
			return _blockAdultContent;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_blockAdultContent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BlockAdultContent);
				_blockAdultContent = value;
				OnBlockAdultContentChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BlockAdultContent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool BlockMalware
	{
		get
		{
			return _blockMalware;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_blockMalware, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BlockMalware);
				_blockMalware = value;
				OnBlockMalwareChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BlockMalware);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool AutoConnectOnStartup
	{
		get
		{
			return _autoConnectOnStartup;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_autoConnectOnStartup, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AutoConnectOnStartup);
				_autoConnectOnStartup = value;
				OnAutoConnectOnStartupChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AutoConnectOnStartup);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ConfirmBeforeDisconnect
	{
		get
		{
			return _confirmBeforeDisconnect;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_confirmBeforeDisconnect, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ConfirmBeforeDisconnect);
				_confirmBeforeDisconnect = value;
				OnConfirmBeforeDisconnectChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ConfirmBeforeDisconnect);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public CloseBehaviour CloseBehaviour
	{
		get
		{
			return _closeBehaviour;
		}
		set
		{
			if (!EqualityComparer<CloseBehaviour>.Default.Equals(_closeBehaviour, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CloseBehaviour);
				_closeBehaviour = value;
				OnCloseBehaviourChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CloseBehaviour);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool StartWithWindows
	{
		get
		{
			return _startWithWindows;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_startWithWindows, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StartWithWindows);
				_startWithWindows = value;
				OnStartWithWindowsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StartWithWindows);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool AutoUpdateSubscriptions
	{
		get
		{
			return _autoUpdateSubscriptions;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_autoUpdateSubscriptions, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AutoUpdateSubscriptions);
				_autoUpdateSubscriptions = value;
				OnAutoUpdateSubscriptionsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AutoUpdateSubscriptions);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShareOnLocalNetwork
	{
		get
		{
			return _shareOnLocalNetwork;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_shareOnLocalNetwork, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShareOnLocalNetwork);
				_shareOnLocalNetwork = value;
				OnShareOnLocalNetworkChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShareOnLocalNetwork);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool TranslateServerNames
	{
		get
		{
			return _translateServerNames;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_translateServerNames, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TranslateServerNames);
				_translateServerNames = value;
				OnTranslateServerNamesChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TranslateServerNames);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool SplitTunnelEnabled
	{
		get
		{
			return _splitTunnelEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_splitTunnelEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SplitTunnelEnabled);
				_splitTunnelEnabled = value;
				OnSplitTunnelEnabledChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SplitTunnelEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string SocksPort
	{
		get
		{
			return _socksPort;
		}
		[MemberNotNull("_socksPort")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_socksPort, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SocksPort);
				_socksPort = value;
				OnSocksPortChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SocksPort);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string HttpPort
	{
		get
		{
			return _httpPort;
		}
		[MemberNotNull("_httpPort")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_httpPort, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HttpPort);
				_httpPort = value;
				OnHttpPortChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HttpPort);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string TunnelDns
	{
		get
		{
			return _tunnelDns;
		}
		[MemberNotNull("_tunnelDns")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_tunnelDns, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TunnelDns);
				_tunnelDns = value;
				OnTunnelDnsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TunnelDns);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsPersian
	{
		get
		{
			return _isPersian;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isPersian, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPersian);
				_isPersian = value;
				OnIsPersianChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPersian);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
    public string DisplayThemeKey => IsPreviewingTheme ? PreviewThemeKey : ThemeKey;

	public string ThemeKey
	{
		get
		{
			return _themeKey;
		}
		[MemberNotNull("_themeKey")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_themeKey, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ThemeKey);
				_themeKey = value;
				OnThemeKeyChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ThemeKey);
                OnPropertyChanged(nameof(DisplayThemeKey));
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AccentColour
	{
		get
		{
			return _accentColour;
		}
		[MemberNotNull("_accentColour")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_accentColour, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AccentColour);
				_accentColour = value;
				OnAccentColourChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AccentColour);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ColoursOnly
	{
		get
		{
			return _coloursOnly;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_coloursOnly, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ColoursOnly);
				_coloursOnly = value;
				OnColoursOnlyChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ColoursOnly);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string NewBypassSite
	{
		get
		{
			return _newBypassSite;
		}
		[MemberNotNull("_newBypassSite")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_newBypassSite, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NewBypassSite);
				_newBypassSite = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NewBypassSite);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string DirectDns
	{
		get
		{
			return _directDns;
		}
		[MemberNotNull("_directDns")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_directDns, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DirectDns);
				_directDns = value;
				OnDirectDnsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DirectDns);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool FakeDns
	{
		get
		{
			return _fakeDns;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_fakeDns, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.FakeDns);
				_fakeDns = value;
				OnFakeDnsChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.FakeDns);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public DomainStrategy DirectDomainStrategy
	{
		get
		{
			return _directDomainStrategy;
		}
		set
		{
			if (!EqualityComparer<DomainStrategy>.Default.Equals(_directDomainStrategy, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DirectDomainStrategy);
				_directDomainStrategy = value;
				OnDirectDomainStrategyChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DirectDomainStrategy);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSubscriptionEdition
	{
		get
		{
			return _isSubscriptionEdition;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSubscriptionEdition, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSubscriptionEdition);
				_isSubscriptionEdition = value;
				OnIsSubscriptionEditionChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSubscriptionEdition);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double Roundness
	{
		get
		{
			return _roundness;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_roundness, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Roundness);
				_roundness = value;
				OnRoundnessChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Roundness);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double Airiness
	{
		get
		{
			return _airiness;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_airiness, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Airiness);
				_airiness = value;
				OnAirinessChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Airiness);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double EdgeWeight
	{
		get
		{
			return _edgeWeight;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_edgeWeight, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.EdgeWeight);
				_edgeWeight = value;
				OnEdgeWeightChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.EdgeWeight);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ServerListLayout ServerLayout
	{
		get
		{
			return _serverLayout;
		}
		set
		{
			if (!EqualityComparer<ServerListLayout>.Default.Equals(_serverLayout, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ServerLayout);
				_serverLayout = value;
				OnServerLayoutChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ServerLayout);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string PresetName
	{
		get
		{
			return _presetName;
		}
		[MemberNotNull("_presetName")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_presetName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PresetName);
				_presetName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PresetName);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? StatusMessage
	{
		get
		{
			return _statusMessage;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusMessage);
				_statusMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCheckingForUpdate
	{
		get
		{
			return _isCheckingForUpdate;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCheckingForUpdate, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCheckingForUpdate);
				_isCheckingForUpdate = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCheckingForUpdate);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UpdateStatus
	{
		get
		{
			return _updateStatus;
		}
		[MemberNotNull("_updateStatus")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_updateStatus, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UpdateStatus);
				_updateStatus = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UpdateStatus);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string PreviewThemeKey
	{
		get
		{
			return _previewThemeKey;
		}
		[MemberNotNull("_previewThemeKey")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_previewThemeKey, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PreviewThemeKey);
				_previewThemeKey = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PreviewThemeKey);
                OnPropertyChanged(nameof(DisplayThemeKey));
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsPreviewingTheme
	{
		get
		{
			return _isPreviewingTheme;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isPreviewingTheme, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPreviewingTheme);
				_isPreviewingTheme = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPreviewingTheme);
                OnPropertyChanged(nameof(DisplayThemeKey));
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool LanguageChangePending
	{
		get
		{
			return _languageChangePending;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_languageChangePending, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LanguageChangePending);
				_languageChangePending = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LanguageChangePending);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand AddBypassSiteCommand => addBypassSiteCommand ?? (addBypassSiteCommand = new RelayCommand(AddBypassSite));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> RemoveBypassSiteCommand => removeBypassSiteCommand ?? (removeBypassSiteCommand = new RelayCommand<string>(RemoveBypassSite));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand SavePresetCommand => savePresetCommand ?? (savePresetCommand = new AsyncRelayCommand(SavePresetAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<AppearancePreset?> ExportPresetCommand => exportPresetCommand ?? (exportPresetCommand = new AsyncRelayCommand<AppearancePreset>(ExportPresetAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ImportPresetCommand => importPresetCommand ?? (importPresetCommand = new AsyncRelayCommand(ImportPresetAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<AppearancePreset?> ApplyPresetCommand => applyPresetCommand ?? (applyPresetCommand = new RelayCommand<AppearancePreset>(ApplyPreset));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<AppearancePreset?> DeletePresetCommand => deletePresetCommand ?? (deletePresetCommand = new AsyncRelayCommand<AppearancePreset>(DeletePresetAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> SetModeCommand => setModeCommand ?? (setModeCommand = new RelayCommand<string>(SetMode));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> SetLanguageCommand => setLanguageCommand ?? (setLanguageCommand = new RelayCommand<string>(SetLanguage));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand CheckForUpdateCommand => checkForUpdateCommand ?? (checkForUpdateCommand = new AsyncRelayCommand(CheckForUpdateAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand AddBypassAppCommand => addBypassAppCommand ?? (addBypassAppCommand = new RelayCommand(AddBypassApp));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> RemoveBypassAppCommand => removeBypassAppCommand ?? (removeBypassAppCommand = new RelayCommand<string>(RemoveBypassApp));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> ChooseThemeCommand => chooseThemeCommand ?? (chooseThemeCommand = new RelayCommand<string>(ChooseTheme));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand AcceptThemeCommand => acceptThemeCommand ?? (acceptThemeCommand = new RelayCommand(AcceptTheme));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CancelThemeCommand => cancelThemeCommand ?? (cancelThemeCommand = new RelayCommand(CancelTheme));

	public event EventHandler<AppSettings>? SettingsChanged;

	public event EventHandler<bool>? EditionChanged;

	public event EventHandler<UpdateManifest>? UpdateAvailable;

	public event EventHandler<(ConnectButtonShape Shape, double Size, bool BestOnTop)>? ButtonPreviewed;

	public event EventHandler? SignedOut;

	public event EventHandler? RestartRequested;

	public SettingsViewModel(SettingsCoordinator settings, ConnectionManager connection, IAppLogger logger, WindowsStartupRegistration startup, UpdateService updates)
	{
		_settingsCoordinator = settings;
		_connection = connection;
		_logger = logger;
		_startup = startup;
		_updates = updates;
		_settings = AppSettings.Default;
		_confirmBeforeDisconnect = true;
		CloseBehaviours = new _003C_003Ez__ReadOnlyArray<CloseBehaviour>(Enum.GetValues<CloseBehaviour>().ToArray());
		_translateServerNames = true;
		_socksPort = "10808";
		_httpPort = "10809";
		_tunnelDns = "1.1.1.1";
		_themeKey = "default";
		_accentColour = string.Empty;
		Appearance = new AppearanceViewModel();
		BypassApps = new ObservableCollection<string>();
		BypassSites = new ObservableCollection<string>();
		_newBypassSite = string.Empty;
		_directDns = "8.8.8.8";
		DomainStrategies = new _003C_003Ez__ReadOnlyArray<DomainStrategy>(Enum.GetValues<DomainStrategy>().ToArray());
		Version version = Assembly.GetExecutingAssembly().GetName().Version;
		IsPreRelease = (object)version != null && version.Major < 1;
		List<ThemeOptionViewModel> list = new List<ThemeOptionViewModel>();
		list.AddRange(AppTheme.All.Select((ThemeDefinition t) => new ThemeOptionViewModel(t)));
		Themes = new _003C_003Ez__ReadOnlyList<ThemeOptionViewModel>(list);
		RoundnessChoices = new _003C_003Ez__ReadOnlyArray<double>(new double[6] { -1.0, 0.0, 0.5, 1.0, 1.6, 2.2 });
		DensityChoices = new _003C_003Ez__ReadOnlyArray<double>(new double[4] { -1.0, 0.8, 1.0, 1.3 });
		EdgeChoices = new _003C_003Ez__ReadOnlyArray<double>(new double[4] { -1.0, 0.0, 1.0, 1.6 });
		_roundness = -1.0;
		_airiness = -1.0;
		_edgeWeight = -1.0;
		_serverLayout = ServerListLayout.TwoColumns;
		ServerLayouts = new[] { ServerListLayout.Compact, ServerListLayout.SingleColumn, ServerListLayout.TwoColumns, ServerListLayout.ThreeColumns, ServerListLayout.FourColumns, ServerListLayout.Roomy };
		Presets = new ObservableCollection<AppearancePreset>();
		_presetName = string.Empty;
		_updateStatus = string.Empty;
		_previewThemeKey = string.Empty;
	}

	public void RememberCloseBehaviour(CloseBehaviour behaviour)
	{
		CloseBehaviour = behaviour;
		_settingsCoordinator.UpdateAsync((AppSettings current) => current with
		{
			CloseBehaviour = behaviour
		});
	}

	[RelayCommand]
	private void AddBypassSite()
	{
		string text = NewBypassSite.Trim().ToLowerInvariant();
		string[] array = new string[2] { "https://", "http://" };
		foreach (string text2 in array)
		{
			if (text.StartsWith(text2, StringComparison.Ordinal))
			{
				text = text.Substring(text2.Length);
			}
		}
		int num = text.IndexOf('/', StringComparison.Ordinal);
		if (num >= 0)
		{
			text = text.Substring(0, num);
		}
		text = text.Trim(new char[2] { '.', ' ' });
		if (text.Length < 3 || !text.Contains('.', StringComparison.Ordinal) || text.Contains(' ', StringComparison.Ordinal))
		{
			StatusMessage = Strings.Get("Settings.SiteInvalid");
			return;
		}
		if (!BypassSites.Contains(text, StringComparer.OrdinalIgnoreCase))
		{
			BypassSites.Add(text);
		}
		NewBypassSite = string.Empty;
		StatusMessage = string.Empty;
		ApplyAndReconnect();
	}

	[RelayCommand]
	private void RemoveBypassSite(string? site)
	{
		if (site != null && BypassSites.Remove(site))
		{
			ApplyAndReconnect();
		}
	}

	private void Repaint(string? themeKey, string? accent)
	{
		AppTheme.Apply(themeKey, accent, RoundnessOrNull, AirinessOrNull, EdgeOrNull);
	}

	[RelayCommand]
	private async Task SavePresetAsync()
	{
		string name = PresetName.Trim();
		if (name.Length == 0)
		{
			StatusMessage = Strings.Get("Custom.PresetNeedsName");
			return;
		}
		AppearancePreset preset = CurrentLook(name);
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<AppearancePreset> list = new List<AppearancePreset>();
			list.AddRange(current.AppearancePresets.Where((AppearancePreset x) => !string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
			list.Add(preset);
			appSettings = appSettings with { AppearancePresets = new _003C_003Ez__ReadOnlyList<AppearancePreset>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		ReloadPresets();
		PresetName = string.Empty;
		StatusMessage = Strings.Format("Custom.PresetSaved", name);
	}

	private AppearancePreset CurrentLook(string name)
	{
		return new AppearancePreset
		{
			Name = name,
			ThemeKey = ThemeKey,
			AccentColour = AccentColour,
			ConnectButtonShape = Appearance.ButtonShape,
			ConnectButtonSize = Appearance.ButtonSize,
			BestServerOnTop = Appearance.BestOnTop,
            ColoursOnly = ColoursOnly,
            CornerRoundness = RoundnessOrNull, Density = AirinessOrNull, BorderWeight = EdgeOrNull, ServerListLayout = ServerLayout
		};
	}

	[RelayCommand]
	private async Task ExportPresetAsync(AppearancePreset? preset)
	{
		AppearancePreset appearancePreset = preset ?? CurrentLook((PresetName.Trim().Length > 0) ? PresetName.Trim() : Strings.Get("Custom.Presets"));
		SaveFileDialog dialog = new SaveFileDialog
		{
			FileName = SafeFileName(appearancePreset.Name) + ".json",
			Filter = Strings.Get("Custom.FileFilter") + "|*.json",
			AddExtension = true
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			string contents = JsonSerializer.Serialize(appearancePreset, LookFileFormat);
			await File.WriteAllTextAsync(dialog.FileName, contents).ConfigureAwait(continueOnCapturedContext: true);
			StatusMessage = Strings.Format("Custom.Exported", Path.GetFileName(dialog.FileName));
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "Saving a look failed.", exception);
			StatusMessage = Strings.Get("Custom.ImportFailed");
		}
	}

	[RelayCommand]
	private async Task ImportPresetAsync()
	{
		OpenFileDialog dialog = new OpenFileDialog
		{
			Filter = Strings.Get("Custom.FileFilter") + "|*.json",
			Multiselect = false
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		AppearancePreset appearancePreset;
		try
		{
			appearancePreset = JsonSerializer.Deserialize<AppearancePreset>(await File.ReadAllTextAsync(dialog.FileName).ConfigureAwait(continueOnCapturedContext: true));
		}
		catch (Exception)
		{
			StatusMessage = Strings.Get("Custom.ImportFailed");
			return;
		}
		if ((object)appearancePreset == null || string.IsNullOrWhiteSpace(appearancePreset.ThemeKey))
		{
			StatusMessage = Strings.Get("Custom.ImportFailed");
			return;
		}
		string name = (string.IsNullOrWhiteSpace(appearancePreset.Name) ? Path.GetFileNameWithoutExtension(dialog.FileName) : appearancePreset.Name);
		AppearancePreset stored = appearancePreset with
		{
			Id = Guid.CreateVersion7().ToString("n"),
			Name = name
		};
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<AppearancePreset> list = new List<AppearancePreset>();
			list.AddRange(current.AppearancePresets.Where((AppearancePreset x) => !string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
			list.Add(stored);
			appSettings = appSettings with { AppearancePresets = new _003C_003Ez__ReadOnlyList<AppearancePreset>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		ReloadPresets();
		ApplyPreset(stored);
		StatusMessage = Strings.Format("Custom.Imported", name);
	}

	private static string SafeFileName(string name)
	{
		string text = new string(new ReadOnlySpan<char>(name.Where((char c) => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()));
		if (text.Trim().Length <= 0)
		{
			return "look";
		}
		return text.Trim();
	}

	[RelayCommand]
	private void ApplyPreset(AppearancePreset? preset)
	{
		if ((object)preset == null)
		{
			return;
		}
		if (IsPreviewingTheme) CancelTheme();
		_loading = true;
		try
		{
			ThemeKey = preset.ThemeKey;
			AccentColour = preset.AccentColour;
            ColoursOnly = preset.ColoursOnly;
            Roundness = preset.CornerRoundness ?? -1; Airiness = preset.Density ?? -1; EdgeWeight = preset.BorderWeight ?? -1; ServerLayout = preset.ServerListLayout;
		}
		finally
		{
			_loading = false;
		}
		foreach (ThemeOptionViewModel theme in Themes)
		{
			theme.IsSelected = string.Equals(theme.Key, ThemeKey, StringComparison.OrdinalIgnoreCase);
		}
		Repaint(ThemeKey, AccentColour);
		Appearance.ApplyPreset(preset);
		StatusMessage = Strings.Get("Custom.RestartHint");
	}

	[RelayCommand]
	private async Task DeletePresetAsync(AppearancePreset? preset)
	{
		if ((object)preset == null)
		{
			return;
		}
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<AppearancePreset> list = new List<AppearancePreset>();
			list.AddRange(current.AppearancePresets.Where((AppearancePreset x) => !string.Equals(x.Id, preset.Id, StringComparison.Ordinal)));
			appSettings = appSettings with { AppearancePresets = new _003C_003Ez__ReadOnlyList<AppearancePreset>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		ReloadPresets();
	}

	private void ReloadPresets()
	{
		Presets.Clear();
		foreach (AppearancePreset appearancePreset in _settings.AppearancePresets)
		{
			Presets.Add(appearancePreset);
		}
		OnPropertyChanged("HasPresets");
	}

	[RelayCommand]
	private void SetMode(string? mode)
	{
		bool flag = string.Equals(mode, "tun", StringComparison.OrdinalIgnoreCase);
		if (flag != IsTunMode)
		{
			DashboardViewModel dashboard = Dashboard;
			if (dashboard != null && dashboard.IsBusyConnecting)
			{
				StatusMessage = Strings.Get("Settings.BusyConnecting");
				OnPropertyChanged("IsTunMode");
				OnPropertyChanged("IsProxyMode");
			}
			else
			{
				IsTunMode = flag;
			}
		}
	}

	[RelayCommand]
	private void SetLanguage(string? code)
	{
		IsPersian = string.Equals(code, "fa", StringComparison.OrdinalIgnoreCase);
	}

	[RelayCommand]
	private async Task CheckForUpdateAsync()
	{
		if (IsCheckingForUpdate || _updates == null)
		{
			return;
		}
		IsCheckingForUpdate = true;
		UpdateStatus = Strings.Get("AppUpdate.Checking");
		try
		{
			string updateManifestUrl = BrandingSource.Instance.UpdateManifestUrl;
			UpdateManifest updateManifest = await _updates.CheckAsync(updateManifestUrl, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
			Version version = Assembly.GetExecutingAssembly().GetName().Version;
			if ((object)updateManifest == null)
			{
				UpdateStatus = Strings.Get("AppUpdate.NoAnswer");
				return;
			}
			if ((object)version == null || !updateManifest.IsNewerThan(version))
			{
				UpdateStatus = Strings.Get("AppUpdate.UpToDate");
				return;
			}
			UpdateStatus = string.Empty;
			UpdateAvailable?.Invoke(this, updateManifest);
		}
		finally
		{
			IsCheckingForUpdate = false;
		}
	}

	public async Task LoadAsync()
	{
		_loading = true;
		try
		{
			_settings = await _settingsCoordinator.LoadAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: true);
			IsTunMode = _settings.Mode == TunnelMode.Tun;
            FragmentTls = _settings.FragmentTls; ExclusiveConnection = _settings.ExclusiveConnection;
			BlockAds = _settings.ContentFilter.HasFlag(ContentFilterCategories.Ads);
			BlockAdultContent = _settings.ContentFilter.HasFlag(ContentFilterCategories.AdultContent);
			BlockMalware = _settings.ContentFilter.HasFlag(ContentFilterCategories.Malware);
			DirectDns = _settings.DirectDns;
			FakeDns = _settings.FakeDns;
			DirectDomainStrategy = _settings.DirectDomainStrategy;
			AutoConnectOnStartup = _settings.AutoConnectOnStartup;
			ConfirmBeforeDisconnect = _settings.ConfirmBeforeDisconnect;
			CloseBehaviour = _settings.CloseBehaviour;
			StartWithWindows = _startup.IsRegistered;
			AutoUpdateSubscriptions = _settings.AutoUpdateSubscriptions;
			ShareOnLocalNetwork = _settings.ShareOnLocalNetwork;
			TranslateServerNames = _settings.TranslateServerNames;
			SplitTunnelEnabled = _settings.SplitTunnelEnabled;
			SocksPort = _settings.SocksPort.ToString(CultureInfo.InvariantCulture);
			HttpPort = _settings.HttpPort.ToString(CultureInfo.InvariantCulture);
			TunnelDns = _settings.TunnelDns;
			IsPersian = _settings.Language == AppLanguage.Persian;
			_languageAtStart = _settings.Language == AppLanguage.Persian;
			ThemeKey = AppTheme.Resolve(_settings.ThemeKey).Key;
			PreviewThemeKey = ThemeKey;
			_themeInForce = ThemeKey;
			_accentInForce = _settings.AccentColour;
			AccentColour = _settings.AccentColour;
			IsSubscriptionEdition = false;
			ColoursOnly = _settings.ColoursOnly;
			OnPropertyChanged("ThemeShapesToo");
			Roundness = _settings.CornerRoundness ?? (-1.0);
			Airiness = _settings.Density ?? (-1.0);
			EdgeWeight = _settings.BorderWeight ?? (-1.0);
			ServerLayout = _settings.ServerListLayout;
			Appearance.Load(_settings);
			ReloadPresets();
			if (!_wired)
			{
				Appearance.ColourPreviewed += (object? _, string hex) =>
				{
					Repaint(ThemeKey, hex);
				};
				Appearance.Changed += (object? _, EventArgs _) =>
				{
					AccentColour = Appearance.AccentHex;
					Repaint(ThemeKey, Appearance.AccentHex);
					Apply();
				};
				BypassApps.CollectionChanged += (object? _, NotifyCollectionChangedEventArgs _) =>
				{
					OnPropertyChanged("HasBypassApps");
					Apply();
				};
				BypassSites.CollectionChanged += (object? _, NotifyCollectionChangedEventArgs _) =>
				{
					OnPropertyChanged("HasBypassSites");
					Apply();
				};
				_wired = true;
			}
			BypassApps.Clear();
			foreach (string splitTunnelBypassApp in _settings.SplitTunnelBypassApps)
			{
				BypassApps.Add(splitTunnelBypassApp);
			}
			BypassSites.Clear();
			foreach (string splitTunnelBypassSite in _settings.SplitTunnelBypassSites)
			{
				BypassSites.Add(splitTunnelBypassSite);
			}
			foreach (ThemeOptionViewModel theme in Themes)
			{
				theme.IsSelected = string.Equals(theme.Key, ThemeKey, StringComparison.OrdinalIgnoreCase);
			}
			RaiseDerived();
		}
		finally
		{
			_loading = false;
		}
	}

	public void Adopt(AppSettings settings)
	{
		_settings = settings;
		_loading = true;
		try
		{
			AutoUpdateSubscriptions = settings.AutoUpdateSubscriptions;
			ConfirmBeforeDisconnect = settings.ConfirmBeforeDisconnect;
			IsTunMode = settings.Mode == TunnelMode.Tun;
		}
		finally
		{
			_loading = false;
		}
	}

	[RelayCommand]
	private void AddBypassApp()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = Strings.Get("Settings.ChooseApps"),
			Filter = Strings.Get("Settings.AppFilter") + "|*.exe",
			Multiselect = true,
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		bool flag = false;
		string[] fileNames = openFileDialog.FileNames;
		for (int i = 0; i < fileNames.Length; i++)
		{
			string fileName = Path.GetFileName(fileNames[i]);
			if (fileName.Length > 0 && !BypassApps.Contains(fileName, StringComparer.OrdinalIgnoreCase))
			{
				BypassApps.Add(fileName);
				flag = true;
			}
		}
		if (flag)
		{
			ApplyAndReconnect();
		}
	}

	[RelayCommand]
	private void RemoveBypassApp(string? app)
	{
		if (app != null && BypassApps.Remove(app))
		{
			ApplyAndReconnect();
		}
	}

	[RelayCommand]
	private void ChooseTheme(string? key)
	{
		if (string.IsNullOrWhiteSpace(key))
		{
			return;
		}
        key = AppTheme.Resolve(key).Key;
        if (IsThemeUnchanged(key)) return;
        if (!IsPreviewingTheme) _lookBeforePreview = CurrentLook("preview");
		if (_themeInForce == null)
		{
			_themeInForce = ThemeKey;
			_accentInForce = AccentColour;
		}
		(ConnectButtonShape, double, bool) valueOrDefault = _shapeInForce.GetValueOrDefault();
		if (!_shapeInForce.HasValue)
		{
			valueOrDefault = (Appearance.ButtonShape, Appearance.ButtonSize, Appearance.BestOnTop);
			_shapeInForce = valueOrDefault;
		}
		PreviewThemeKey = key;
		IsPreviewingTheme = true;
		foreach (ThemeOptionViewModel theme in Themes)
		{
			theme.IsSelected = string.Equals(theme.Key, key, StringComparison.OrdinalIgnoreCase);
		}
		ShowThemeShape(key);
		Repaint(key, null);
		AskAboutTheme(key);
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

	public void AskAboutTheme(string key)
	{
		if (_asking || key.Length == 0)
		{
			return;
		}
		Window window = Application.Current?.MainWindow;
		if (window == null || !window.IsVisible)
		{
			return;
		}
		_asking = true;
		try
		{
			ThemeConfirmWindow themeConfirmWindow = new ThemeConfirmWindow(Strings.Get("Theme." + key), ThemeShapesToo)
			{
				Owner = window
			};
			themeConfirmWindow.ScopeChanged += (object? _, bool shapes) =>
			{
				ThemeShapesToo = shapes;
			};
			themeConfirmWindow.ShowDialog();
			switch (themeConfirmWindow.Answer)
			{
			case ThemeAnswer.Apply:
				ThemeShapesToo = themeConfirmWindow.ApplyShapes;
				AcceptThemeCommand.Execute(null);
				break;
			case ThemeAnswer.Revert:
				CancelThemeCommand.Execute(null);
				break;
			}
		}
		finally
		{
			_asking = false;
		}
	}

	private void ShowThemeShape(string key)
	{
		bool loading = _loading;
		_loading = true;
		try
		{
			if (ThemeShapesToo)
			{
				ThemeDefinition themeDefinition = AppTheme.Resolve(key);
				Appearance.ButtonShape = themeDefinition.Shape;
				Appearance.ButtonSize = Math.Clamp(168.0 * themeDefinition.ButtonScale, 96.0, 260.0);
                Appearance.BestOnTop = themeDefinition.BestOnTop;
                Roundness = themeDefinition.CornerScale; Airiness = themeDefinition.Density; EdgeWeight = themeDefinition.BorderWeight;
                ServerLayout = key == "android" ? ServerListLayout.SingleColumn : ServerListLayout.TwoColumns;
			}
			else
			{
                if (_lookBeforePreview is { } original) { Roundness = original.CornerRoundness ?? -1; Airiness = original.Density ?? -1; EdgeWeight = original.BorderWeight ?? -1; ServerLayout = original.ServerListLayout; }
				(ConnectButtonShape, double, bool)? shapeInForce = _shapeInForce;
				if (shapeInForce.HasValue)
				{
					(ConnectButtonShape, double, bool) valueOrDefault = shapeInForce.GetValueOrDefault();
					Appearance.ButtonShape = valueOrDefault.Item1;
					Appearance.ButtonSize = valueOrDefault.Item2;
					Appearance.BestOnTop = valueOrDefault.Item3;
				}
			}
		}
		finally
		{
			_loading = loading;
		}
		ShowButton();
	}

	private void ShowButton()
	{
		ButtonPreviewed?.Invoke(this, (Appearance.ButtonShape, Appearance.ButtonSize, Appearance.BestOnTop));
	}

	[RelayCommand]
    private void AcceptTheme()
    {
        if (PreviewThemeKey.Length == 0) return;
        _loading = true;
        try
        {
            AccentColour = ""; Appearance.AdoptAccent("");
            ThemeKey = PreviewThemeKey;
            ShowThemeShape(ThemeKey);
            _themeInForce = ThemeKey; _accentInForce = "";
            _shapeInForce = null; _lookBeforePreview = null; IsPreviewingTheme = false;
        }
        finally { _loading = false; }
        Repaint(ThemeKey, AccentColour); ShowButton(); Apply();
    }

	[RelayCommand]
    private void CancelTheme()
    {
        _loading = true;
        try
        {
            if (_lookBeforePreview is { } look)
            {
                ThemeKey = look.ThemeKey; AccentColour = look.AccentColour; ColoursOnly = look.ColoursOnly;
                Roundness = look.CornerRoundness ?? -1; Airiness = look.Density ?? -1; EdgeWeight = look.BorderWeight ?? -1;
                ServerLayout = look.ServerListLayout; Appearance.ApplyPreset(look);
            }
            PreviewThemeKey = ThemeKey; IsPreviewingTheme = false; _shapeInForce = null; _lookBeforePreview = null;
            foreach (var theme in Themes) theme.IsSelected = theme.Key == ThemeKey;
        }
        finally { _loading = false; }
        ShowButton(); Repaint(ThemeKey, AccentColour);
    }

    public bool IsThemeUnchanged(string key)
    {
        var theme = AppTheme.Resolve(key);
        if (IsPreviewingTheme || theme.Key != AppTheme.Resolve(ThemeKey).Key || AccentColour.Length > 0) return false;
        if (!ThemeShapesToo) return true;
        return Appearance.ButtonShape == theme.Shape && Math.Abs(Appearance.ButtonSize - 168 * theme.ButtonScale) < .1 &&
            Appearance.BestOnTop == theme.BestOnTop && Math.Abs((Roundness < 0 ? theme.CornerScale : Roundness) - theme.CornerScale) < .01 &&
            Math.Abs((Airiness < 0 ? theme.Density : Airiness) - theme.Density) < .01 && Math.Abs((EdgeWeight < 0 ? theme.BorderWeight : EdgeWeight) - theme.BorderWeight) < .01 &&
            ServerLayout == (key == "android" ? ServerListLayout.SingleColumn : ServerListLayout.TwoColumns);
    }

	private void RaiseDerived()
	{
		OnPropertyChanged("SplitTunnelAvailable");
		OnPropertyChanged("IsProxyMode");
		OnPropertyChanged("IsEnglish");
		OnPropertyChanged("SplitTunnelNote");
		OnPropertyChanged("ModeExplanation");
	}

    private bool _presentationSaving;
    public Func<string, bool>? ConfirmPresentationChange { get; set; }
    private async Task SavePresentationAsync(bool language)
    {
        if (_loading || _presentationSaving) return;
        _presentationSaving = true;
        var previous = _settingsCoordinator.Current;
        try
        {
            string key = language ? "Language.ConfirmBody" : TranslateServerNames ? "Translation.EnableConfirm" : "Translation.DisableConfirm";
            bool accepted = ConfirmPresentationChange?.Invoke(key) ?? ConfirmPresentation(key);
            if (!accepted) { RestorePresentation(previous); return; }
            var updated = await _settingsCoordinator.UpdateAsync(current => language
                ? current with { Language = IsPersian ? AppLanguage.Persian : AppLanguage.English }
                : current with { TranslateServerNames = TranslateServerNames });
            _settings = updated;
            var culture = new CultureInfo(updated.Language == AppLanguage.Persian ? "fa-IR" : "en-US");
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = culture;
            Strings.Use(updated.Language);
            if (Application.Current != null)
                foreach (Window window in Application.Current.Windows) Nexora.App.App.ApplyFlowDirection(window, updated.Language);
            LanguageChangePending = false;
            SettingsChanged?.Invoke(this, updated);
            RaiseDerived();
        }
        catch (SettingsPersistenceException) { RestorePresentation(previous); StatusMessage = Strings.Get("Error.SettingsSave"); }
        finally { _presentationSaving = false; }
    }
    private bool ConfirmPresentation(string key)
    {
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        if (owner == null || !owner.IsVisible) return true;
        return MessageBox.Show(owner, Strings.Get(key), Strings.Get("Language.ConfirmTitle"),
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }
    private void RestorePresentation(AppSettings previous)
    {
        _loading = true;
        try { IsPersian = previous.Language == AppLanguage.Persian; TranslateServerNames = previous.TranslateServerNames; }
        finally { _loading = false; }
    }


	private void Apply()
	{
        if (IsPreviewingTheme || _loading) return;
		if (!_loading)
		{
			SaveAsync();
		}
	}

	private void ApplyAndReconnect(string titleKey = "Apply.Title", string bodyKey = "Apply.Body")
	{
		if (!_loading && !IsPreviewingTheme)
		{
			ApplyAndReconnectAsync(titleKey, bodyKey);
		}
	}

	private async Task ApplyAndReconnectAsync(string titleKey, string bodyKey)
	{
		if (!await SaveAsync().ConfigureAwait(continueOnCapturedContext: true)) return;
		DashboardViewModel dashboard = Dashboard;
		if (dashboard != null)
		{
			await dashboard.ApplyNeedsReconnectAsync(titleKey, bodyKey).ConfigureAwait(continueOnCapturedContext: true);
		}
	}

	private async Task<bool> SaveAsync()
	{
		if (!TryParsePort(SocksPort, out var socks) || !TryParsePort(HttpPort, out var http))
		{
			StatusMessage = Strings.Get("Error.Ports");
			return false;
		}
		if (socks == http)
		{
			StatusMessage = Strings.Get("Error.SamePort");
			return false;
		}
		ContentFilterCategories filter = ContentFilterCategories.None;
		if (BlockAds)
		{
			filter |= ContentFilterCategories.Ads;
		}
		if (BlockAdultContent)
		{
			filter |= ContentFilterCategories.AdultContent;
		}
		if (BlockMalware)
		{
			filter |= ContentFilterCategories.Malware;
		}
		List<string> apps = BypassApps.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		try
		{
		_settings = await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with
			{
				Mode = (IsTunMode ? TunnelMode.Tun : TunnelMode.SystemProxy),
				ContentFilter = filter,
                FragmentTls = FragmentTls, ExclusiveConnection = ExclusiveConnection,
				DirectDns = DirectDns,
				FakeDns = FakeDns,
				DirectDomainStrategy = DirectDomainStrategy,
				AutoConnectOnStartup = AutoConnectOnStartup,
				ConfirmBeforeDisconnect = ConfirmBeforeDisconnect,
				CloseBehaviour = CloseBehaviour,
				StartWithWindows = StartWithWindows,
				AutoUpdateSubscriptions = AutoUpdateSubscriptions,
				ShareOnLocalNetwork = ShareOnLocalNetwork,
				TranslateServerNames = TranslateServerNames,
				SplitTunnelEnabled = SplitTunnelEnabled,
				SplitTunnelBypassApps = apps
			};
			List<string> list = new List<string>();
			list.AddRange(BypassSites.Distinct(StringComparer.OrdinalIgnoreCase));
			appSettings = appSettings with { SplitTunnelBypassSites = new _003C_003Ez__ReadOnlyList<string>(list) };
			appSettings = appSettings with { SocksPort = socks };
			appSettings = appSettings with { HttpPort = http };
			appSettings = appSettings with { TunnelDns = (string.IsNullOrWhiteSpace(TunnelDns) ? "1.1.1.1" : TunnelDns.Trim()) };
			appSettings = appSettings with { Language = ((!IsPersian) ? AppLanguage.English : AppLanguage.Persian) };
			appSettings = appSettings with { ThemeKey = ThemeKey };
			appSettings = appSettings with { AccentColour = AccentColour };
			appSettings = appSettings with { ColoursOnly = ColoursOnly };
			appSettings = appSettings with { CornerRoundness = RoundnessOrNull };
			appSettings = appSettings with { Density = AirinessOrNull };
			appSettings = appSettings with { BorderWeight = EdgeOrNull };
			appSettings = appSettings with { ServerListLayout = ServerLayout };
			appSettings = appSettings with { ConnectButtonShape = Appearance.ButtonShape };
			appSettings = appSettings with { ConnectButtonSize = Appearance.ButtonSize };
			appSettings = appSettings with { BestServerOnTop = Appearance.BestOnTop };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		_connection.UpdateSettings(_settings);
		SettingsChanged?.Invoke(this, _settings);
		StatusMessage = _connection.State == ConnectionState.Connected && _connection.ActiveOptions is { } active &&
            !active.EquivalentForConnection(_settings.ToVpnOptions()) ? Strings.Get("Settings.SavedReconnect") : string.Empty;
		return true;
		}
		catch (SettingsPersistenceException)
		{
			StatusMessage = Strings.Get("Error.SettingsSave");
			return false;
		}
	}

	private static bool TryParsePort(string text, out int port)
	{
		text = new string(text.Trim().Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c).ToArray());
		if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out port))
		{
			int num = port;
			if (num >= 1024)
			{
				return num <= 65535;
			}
			return false;
		}
		return false;
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsTunModeChanged(bool value)
	{
		RaiseDerived();
		ApplyAndReconnect("Mode.Reconnect", "Mode.Body");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBlockAdsChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBlockAdultContentChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBlockMalwareChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAutoConnectOnStartupChanged(bool value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnConfirmBeforeDisconnectChanged(bool value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnCloseBehaviourChanged(CloseBehaviour value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnStartWithWindowsChanged(bool value)
	{
		if (_loading)
		{
			return;
		}
		bool flag = _startup.Set(value);
		if (flag != value)
		{
			_loading = true;
			try
			{
				StartWithWindows = flag;
			}
			finally
			{
				_loading = false;
			}
		}
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAutoUpdateSubscriptionsChanged(bool value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnShareOnLocalNetworkChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnTranslateServerNamesChanged(bool value)
	{
        if (!_loading) _ = SavePresentationAsync(false);
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnSplitTunnelEnabledChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnSocksPortChanged(string value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnHttpPortChanged(string value)
	{
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnTunnelDnsChanged(string value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
    private void OnIsPersianChanged(bool value)
    {
        OnPropertyChanged("IsEnglish");
        if (!_loading) _ = SavePresentationAsync(true);
    }

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnThemeKeyChanged(string value)
	{
		foreach (ThemeOptionViewModel theme in Themes)
		{
			theme.IsSelected = string.Equals(theme.Key, value, StringComparison.OrdinalIgnoreCase);
		}
		if (!ColoursOnly && !_loading)
		{
			ThemeDefinition themeDefinition = AppTheme.Resolve(value);
			Appearance.ButtonShape = themeDefinition.Shape;
			Appearance.ButtonSize = Math.Clamp(168.0 * themeDefinition.ButtonScale, 96.0, 260.0);
			Appearance.BestOnTop = themeDefinition.BestOnTop;
		}
		Repaint(value, AccentColour);
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAccentColourChanged(string value)
	{
		if (value.Length == 0 || AppTheme.ParseOrNull(value).HasValue)
		{
			Repaint(ThemeKey, value);
			Apply();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnColoursOnlyChanged(bool value)
	{
		OnPropertyChanged("ThemeShapesToo");
		RaiseDerived();
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnDirectDnsChanged(string value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnFakeDnsChanged(bool value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnDirectDomainStrategyChanged(DomainStrategy value)
	{
		ApplyAndReconnect();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsSubscriptionEditionChanged(bool value)
	{
		// The client edition cannot be switched to a paid vendor edition.
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnRoundnessChanged(double value)
	{
		Repaint(IsPreviewingTheme ? PreviewThemeKey : ThemeKey, AccentColour);
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAirinessChanged(double value)
	{
		Repaint(IsPreviewingTheme ? PreviewThemeKey : ThemeKey, AccentColour);
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnEdgeWeightChanged(double value)
	{
		Repaint(IsPreviewingTheme ? PreviewThemeKey : ThemeKey, AccentColour);
		Apply();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnServerLayoutChanged(ServerListLayout value)
	{
		Apply();
	}
}
