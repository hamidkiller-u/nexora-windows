using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.ViewModels;

public sealed class AppearanceViewModel : ObservableObject
{
	private static readonly string[] Palette = new string[20]
	{
		"#22D3EE", "#38BDF8", "#60A5FA", "#818CF8", "#A78BFA", "#C084FC", "#E879F9", "#F472B6", "#FB7185", "#F87171",
		"#FB923C", "#FBBF24", "#F0B90B", "#FACC15", "#A3E635", "#4ADE80", "#34D399", "#2DD4BF", "#94A3B8", "#E2E8F0"
	};

	private bool _loading;

	[ObservableProperty]
	private string _accentHex = string.Empty;

	[ObservableProperty]
	private ConnectButtonShape _buttonShape;

	[ObservableProperty]
	private double _buttonSize = 168.0;

	[ObservableProperty]
	private string _pendingAccentHex = string.Empty;

	[ObservableProperty]
	private bool _bestOnTop;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? applyColourCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? cancelColourCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? chooseColourCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? resetColourCommand;

	public IReadOnlyList<ColourOptionViewModel> Colours { get; }

	public IReadOnlyList<ConnectButtonShape> ConnectButtonShapes { get; }

	public IReadOnlyList<double> ConnectButtonSizes { get; } = new _003C_003Ez__ReadOnlyArray<double>(new double[5] { 112.0, 142.0, 168.0, 204.0, 248.0 });

	public double SelectedSize
	{
		get
		{
			return ConnectButtonSizes.MinBy((double s) => Math.Abs(s - ButtonSize));
		}
		set
		{
			ButtonSize = value;
		}
	}

	public bool HasPendingColour => !string.Equals(PendingAccentHex, AccentHex, StringComparison.OrdinalIgnoreCase);

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string AccentHex
	{
		get
		{
			return _accentHex;
		}
		[MemberNotNull("_accentHex")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_accentHex, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AccentHex);
				_accentHex = value;
				OnAccentHexChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AccentHex);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ConnectButtonShape ButtonShape
	{
		get
		{
			return _buttonShape;
		}
		set
		{
			if (!EqualityComparer<ConnectButtonShape>.Default.Equals(_buttonShape, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ButtonShape);
				_buttonShape = value;
				OnButtonShapeChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ButtonShape);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double ButtonSize
	{
		get
		{
			return _buttonSize;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_buttonSize, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ButtonSize);
				_buttonSize = value;
				OnButtonSizeChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ButtonSize);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string PendingAccentHex
	{
		get
		{
			return _pendingAccentHex;
		}
		[MemberNotNull("_pendingAccentHex")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_pendingAccentHex, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PendingAccentHex);
				_pendingAccentHex = value;
				OnPendingAccentHexChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PendingAccentHex);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool BestOnTop
	{
		get
		{
			return _bestOnTop;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_bestOnTop, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.BestOnTop);
				_bestOnTop = value;
				OnBestOnTopChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.BestOnTop);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ApplyColourCommand => applyColourCommand ?? (applyColourCommand = new RelayCommand(ApplyColour));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CancelColourCommand => cancelColourCommand ?? (cancelColourCommand = new RelayCommand(CancelColour));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> ChooseColourCommand => chooseColourCommand ?? (chooseColourCommand = new RelayCommand<string>(ChooseColour));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ResetColourCommand => resetColourCommand ?? (resetColourCommand = new RelayCommand(ResetColour));

	public event EventHandler? Changed;

	public event EventHandler<string>? ColourPreviewed;

	public AppearanceViewModel()
	{
		List<ColourOptionViewModel> list = new List<ColourOptionViewModel>();
		list.AddRange(Palette.Select((string p) => new ColourOptionViewModel(p)));
		Colours = new _003C_003Ez__ReadOnlyList<ColourOptionViewModel>(list);
		List<ConnectButtonShape> list2 = new List<ConnectButtonShape>();
		list2.AddRange(Enum.GetValues<ConnectButtonShape>().Where(Offered));
		ConnectButtonShapes = new _003C_003Ez__ReadOnlyList<ConnectButtonShape>(list2);
	}

	private static bool Offered(ConnectButtonShape shape)
	{
		bool flag = ((shape == ConnectButtonShape.Power || shape == ConnectButtonShape.PowerRing) ? true : false);
		return !flag;
	}

	public static ConnectButtonShape Sanitise(ConnectButtonShape shape)
	{
		return shape switch
		{
			ConnectButtonShape.Power => ConnectButtonShape.Circle, 
			ConnectButtonShape.PowerRing => ConnectButtonShape.Ring, 
			_ => shape, 
		};
	}

	[RelayCommand]
	private void ApplyColour()
	{
		AccentHex = PendingAccentHex;
		OnPropertyChanged("HasPendingColour");
	}

	[RelayCommand]
	private void CancelColour()
	{
		PendingAccentHex = AccentHex;
		OnPropertyChanged("HasPendingColour");
	}

	public void Load(AppSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings, "settings");
		_loading = true;
		try
		{
			AccentHex = settings.AccentColour;
			ButtonShape = Sanitise(settings.ConnectButtonShape);
			ButtonSize = ((settings.ConnectButtonSize <= 0.0) ? 168.0 : settings.ConnectButtonSize);
			BestOnTop = settings.BestServerOnTop;
			PendingAccentHex = settings.AccentColour;
		}
		finally
		{
			_loading = false;
		}
		SyncSelection();
		OnPropertyChanged("HasPendingColour");
	}

	public void ApplyPreset(AppearancePreset preset)
	{
		ArgumentNullException.ThrowIfNull(preset, "preset");
		_loading = true;
		try
		{
			AccentHex = preset.AccentColour;
			ButtonShape = Sanitise(preset.ConnectButtonShape);
			ButtonSize = ((preset.ConnectButtonSize <= 0.0) ? 168.0 : preset.ConnectButtonSize);
			BestOnTop = preset.BestServerOnTop;
			PendingAccentHex = preset.AccentColour;
		}
		finally
		{
			_loading = false;
		}
		SyncSelection();
		OnPropertyChanged("HasPendingColour");
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void Notify()
	{
		if (!_loading)
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	[RelayCommand]
	private void ChooseColour(string? hex)
	{
		if (!string.IsNullOrWhiteSpace(hex))
		{
			AccentHex = hex;
		}
	}

	[RelayCommand]
	private void ResetColour()
	{
		AccentHex = string.Empty;
	}

	public void AdoptAccent(string hex)
	{
		_loading = true;
		try
		{
			AccentHex = hex;
			PendingAccentHex = hex;
		}
		finally
		{
			_loading = false;
		}
		SyncSelection();
		OnPropertyChanged("HasPendingColour");
	}

	private void SyncSelection()
	{
		foreach (ColourOptionViewModel colour in Colours)
		{
			colour.IsSelected = string.Equals(colour.Hex, AccentHex, StringComparison.OrdinalIgnoreCase);
		}
	}

	public static string ToHex(Color colour)
	{
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(1, 3, invariantCulture);
		handler.AppendLiteral("#");
		handler.AppendFormatted(colour.R, "X2");
		handler.AppendFormatted(colour.G, "X2");
		handler.AppendFormatted(colour.B, "X2");
		return string.Create(invariantCulture, ref handler);
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnAccentHexChanged(string value)
	{
		if (value.Length == 0 || AppTheme.ParseOrNull(value).HasValue)
		{
			SyncSelection();
			OnPropertyChanged("HasPendingColour");
			Notify();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnButtonShapeChanged(ConnectButtonShape value)
	{
		Notify();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnButtonSizeChanged(double value)
	{
		OnPropertyChanged("SelectedSize");
		Notify();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnPendingAccentHexChanged(string value)
	{
		OnPropertyChanged("HasPendingColour");
		if (value.Length == 0 || AppTheme.ParseOrNull(value).HasValue)
		{
			ColourPreviewed?.Invoke(this, value);
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnBestOnTopChanged(bool value)
	{
		Notify();
	}
}
