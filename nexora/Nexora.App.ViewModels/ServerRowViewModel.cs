using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class ServerRowViewModel : ObservableObject
{
	[ObservableProperty]
	private bool _isPinging;

	[ObservableProperty]
	private bool _isReachable = true;

	[ObservableProperty]
	private int _signalBars;

	[ObservableProperty]
	private bool _isFavourite;

	public static bool Translate { get; set; } = true;

    private ConnectionState _connectionState;
    public bool IsActiveConnection => _connectionState == ConnectionState.Connected;
    public bool IsConnectionPending => _connectionState is ConnectionState.Preparing or ConnectionState.Connecting or ConnectionState.Reconnecting;
    public bool HasConnectionStatus => IsActiveConnection || IsConnectionPending;
    public string ConnectionLabel => HasConnectionStatus ? Strings.Get(IsActiveConnection ? "Status.Connected" : "Status.Connecting") : string.Empty;
    public void ApplyConnection(ConnectionSnapshot snapshot)
    {
        var state = snapshot.Server?.Id == Server.Id ? snapshot.State : ConnectionState.Disconnected;
        if (_connectionState == state) return;
        _connectionState = state;
        OnPropertyChanged(nameof(IsActiveConnection)); OnPropertyChanged(nameof(IsConnectionPending));
        OnPropertyChanged(nameof(HasConnectionStatus)); OnPropertyChanged(nameof(ConnectionLabel));
    }
    public bool IsTunnel { get; }

	public string? EntryFlagUri
	{
		get
		{
			if (!IsTunnel)
			{
				return null;
			}
			return Countries.FlagUri("ir");
		}
	}

	public ServerRowKind Kind { get; }

	public bool IsLocation => Kind == ServerRowKind.Location;

	public string Glyph => ServerLabel.Glyph(Kind);

	public bool HasGlyph => Kind != ServerRowKind.Location;

	public VpnServer Server { get; }

	public string? CountryCode { get; }

	public string? SourceId { get; init; }

	public bool IsEdited { get; init; }

	private string Qualifier { get; }

	public string? FlagUri => Countries.FlagUri(CountryCode);

	public bool HasCountry => CountryCode != null;

	private string BaseName
	{
		get
		{
			if (!Translate)
			{
				string text = Server.Name;
				if (text.Length <= 0)
				{
					return Server.Host;
				}
				return text;
			}
			string text2 = Countries.DisplayName(CountryCode);
			if (Kind != ServerRowKind.Location)
			{
				string text3 = Countries.LocaliseQualifier(ServerLabel.Display(Server.Name));
				if (text3.Length <= 0)
				{
					return Server.Host;
				}
				return text3;
			}
			if (text2.Length == 0)
			{
				string text4 = Countries.LocaliseQualifier(CleanLabel(Server.Name));
				if (text4.Length <= 0)
				{
					return Server.Host;
				}
				return text4;
			}
			string text5 = Countries.LocaliseQualifier(Qualifier);
			if (text5.Length != 0)
			{
				return text2 + " " + text5;
			}
			return text2;
		}
	}

    private int? _duplicateNumber;
    public string Name => BaseName + (Translate && _duplicateNumber.HasValue
        ? " " + _duplicateNumber.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);

    // Number against the complete list, so filtering and sorting never renumber servers.
    public static void NumberDuplicateNames(IEnumerable<ServerRowViewModel> servers)
    {
        var rows = servers.ToList();
        var numbers = new Dictionary<ServerRowViewModel, int>();
        var reserved = rows.Select(r => r.BaseName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var group in rows.Where(r => r.IsLocation).GroupBy(r => r.BaseName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            int next = 1;
            foreach (var row in group.OrderBy(r => r.Server.Id, StringComparer.Ordinal))
            {
                while (!reserved.Add(group.Key + " " + next.ToString(CultureInfo.InvariantCulture))) next++;
                numbers[row] = next++;
            }
        }
        foreach (var row in rows)
        {
            int? number = numbers.TryGetValue(row, out int value) ? value : null;
            if (row._duplicateNumber == number) continue;
            row._duplicateNumber = number;
            row.OnPropertyChanged(nameof(Name));
        }
    }

	public string Protocol
	{
		get
		{
			string name = ProtocolLabels.Short(Server.Protocol);
			if (name.StartsWith("WIREGUARD", StringComparison.Ordinal))
			{
				return "WG";
			}
			if (name.StartsWith("OPENVPN", StringComparison.Ordinal))
			{
				return "OVPN";
			}
			if (name.StartsWith("HYSTERIA2", StringComparison.Ordinal))
			{
				return "HY2";
			}
			return name;
		}
	}

	public bool IsAdFree { get; }

	public bool SupportsTun { get; } = true;

	public int? LatencyMilliseconds { get; private set; }

	public bool HasBeenTested { get; private set; }
    private string? _probeKind;
    private string? _failureReason;

    public bool TrafficVerified { get; private set; }
    public string LatencyTip => _probeKind != null ? Strings.Format("Ping.EndpointOnly", _probeKind)
        : IsPinging || IsReachable ? LatencyText
        : _failureReason switch
        {
            "ConnectionTimeout" => Strings.Get("Error.Timeout"),
            "DnsResolutionFailed" => Strings.Get("Error.Dns"),
            "TlsHandshakeFailed" => Strings.Get("Error.Tls"),
            "InvalidConfiguration" => Strings.Get("Error.BadConfig"),
            "LocalPortUnavailable" => Strings.Get("Error.PortBusy"),
            "NoVerifiedHttpResponse" => Strings.Get("Error.TrafficVerification"),
            _ => LatencyText
        };
	public string LatencyText
	{
		get
		{
			if (IsPinging) return Strings.Get("Servers.Pinging");
			if (!HasBeenTested)
			{
				return Strings.Get("Servers.NotTested");
			}
            if (_probeKind != null && LatencyMilliseconds == null)
                return Strings.Get("Ping.NoEndpointReply");
			if (!IsReachable)
			{
				return Strings.Get("Servers.Unreachable");
			}
			int? latencyMilliseconds = LatencyMilliseconds;
			if (!latencyMilliseconds.HasValue)
			{
				return Strings.Get("Servers.Unreachable");
			}
            return (_probeKind == null ? "" : Strings.Get("Ping.Endpoint") + " · ") + Math.Max(1, latencyMilliseconds.GetValueOrDefault()).ToString(CultureInfo.InvariantCulture) + " " + Strings.Get("Servers.PingUnit");
		}
	}

	public string FavouriteGlyph
	{
		get
		{
			if (!IsFavourite)
			{
				return "☆";
			}
			return "★";
		}
	}

	public string FavouriteTip => Strings.Get(IsFavourite ? "Servers.Unfavourite" : "Servers.Favourite");

	public string GroupName => Strings.Get(IsFavourite ? "Servers.Favourites" : "Servers.AllServers");

	public string Quality
	{
		get
		{
			if (!HasBeenTested || !IsReachable)
			{
				return "Untested";
			}
			int? latencyMilliseconds = LatencyMilliseconds;
			if (latencyMilliseconds.HasValue)
			{
				int valueOrDefault = latencyMilliseconds.GetValueOrDefault();
				if (valueOrDefault > 250)
				{
					if (valueOrDefault <= 500)
					{
						return "Fair";
					}
					return "Poor";
				}
				return "Good";
			}
			return "Poor";
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsPinging
	{
		get
		{
			return _isPinging;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isPinging, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPinging);
				_isPinging = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPinging);
                OnPropertyChanged(nameof(LatencyText));
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsReachable
	{
		get
		{
			return _isReachable;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isReachable, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsReachable);
				_isReachable = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsReachable);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int SignalBars
	{
		get
		{
			return _signalBars;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_signalBars, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SignalBars);
				_signalBars = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SignalBars);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsFavourite
	{
		get
		{
			return _isFavourite;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isFavourite, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsFavourite);
				_isFavourite = value;
				OnIsFavouriteChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsFavourite);
			}
		}
	}

	public ServerRowViewModel(VpnServer server)
	{
		Server = server;
		string? text = Countries.FromFlagEmoji(server.Name);
		string text2 = ServerLabel.Normalise(server.Name);
		if (text == null)
		{
			text = Countries.Resolve(string.IsNullOrWhiteSpace(server.CountryCode) ? server.Transport.GetValueOrDefault("country", server.Transport.GetValueOrDefault("country_code", "")) : server.CountryCode, text2, server.Host);
		}
		string text3 = text;
		Kind = ServerLabel.Classify(text2);
		CountryCode = ((Kind == ServerRowKind.Location) ? text3 : null);
		Qualifier = BuildQualifier(server.Name, CountryCode);
		IsAdFree = Countries.IsAdFree(text2);
		IsTunnel = Kind == ServerRowKind.Location && Countries.IsTunnel(text2);
	}

	public void ApplyHealth(ServerHealth health)
	{
		ArgumentNullException.ThrowIfNull(health, "health");
		HasBeenTested = true;
        TrafficVerified = health.TrafficVerified;
        _probeKind = health.ProbeKind;
        _failureReason = health.FailureReason;
		TimeSpan? latency = health.Latency;
		LatencyMilliseconds = ((!latency.HasValue) ? ((int?)null) : new int?((int)latency.GetValueOrDefault().TotalMilliseconds));
		IsReachable = health.Status != ServerHealthStatus.Offline;
		int? latencyMilliseconds = LatencyMilliseconds;
		int signalBars = 0;
		if (IsReachable && latencyMilliseconds.HasValue)
		{
			int valueOrDefault = latencyMilliseconds.GetValueOrDefault();
			if (valueOrDefault <= 250)
			{
				signalBars = ((valueOrDefault > 120) ? 3 : 4);
			}
			else
			{
				signalBars = ((valueOrDefault > 500) ? 1 : 2);
			}
		}
		else
		{
			signalBars = 0;
		}
		SignalBars = signalBars;
		OnPropertyChanged("LatencyMilliseconds");
		OnPropertyChanged("LatencyText");
		OnPropertyChanged(nameof(LatencyTip));
		OnPropertyChanged("Quality");
	}

	public void MarkUntested()
	{
		HasBeenTested = false;
        TrafficVerified = false;
        _probeKind = null;
        _failureReason = null;
		LatencyMilliseconds = null;
		SignalBars = 0;
		IsReachable = true;
		OnPropertyChanged("LatencyText");
		OnPropertyChanged(nameof(LatencyTip));
		OnPropertyChanged("Quality");
	}

	public void RefreshLanguage()
	{
		OnPropertyChanged("Name");
        OnPropertyChanged(nameof(ConnectionLabel));
		OnPropertyChanged("LatencyText");
		OnPropertyChanged(nameof(LatencyTip));
		OnPropertyChanged("FavouriteTip");
		OnPropertyChanged("GroupName");
	}

	private static string BuildQualifier(string label, string? countryCode)
	{
		if (countryCode == null)
		{
			return string.Empty;
		}
		// A short enclosed badge duplicates the resolved country (the flag takes precedence).
		string text = CleanLabel(Regex.Replace(label, @"(?:\uD83C[\uDD30-\uDD49\uDD50-\uDD69\uDD70-\uDD89]){2,3}(?!(?:\uD83C[\uDD30-\uDD49\uDD50-\uDD69\uDD70-\uDD89]))", " "));
		foreach (string item in from a in Countries.Aliases(countryCode)
			orderby a.Length descending
			select a)
		{
			string pattern = @"(?<![\p{L}\p{Nd}])" + Regex.Escape(item) + @"(?![\p{L}])";
			// NO in a country badge is a country; the common qualifier "no ads" is not.
			if (item.Equals("no", StringComparison.OrdinalIgnoreCase)) pattern += @"(?!\s+ads?\b)";
			if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				text = LabelTranslator.TransformUnprotected(text, part => Regex.Replace(part, pattern, " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
			}
		}
		string cleaned = text.Trim(new char[7] { ' ', '|', '-', '_', '·', '،', ',' }).Trim();
		return cleaned.Any(char.IsLetterOrDigit) ? ServerLabel.StripDecoration(cleaned) : string.Empty;
	}

	private static string CleanLabel(string label)
	{
		return ServerLabel.Display(label);
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnIsFavouriteChanged(bool value)
	{
		OnPropertyChanged("FavouriteGlyph");
		OnPropertyChanged("FavouriteTip");
		OnPropertyChanged("GroupName");
	}
}
