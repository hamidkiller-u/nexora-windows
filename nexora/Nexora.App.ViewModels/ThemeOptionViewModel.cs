using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;

namespace Nexora.App.ViewModels;

public sealed class ThemeOptionViewModel(ThemeDefinition definition) : ObservableObject
{
	[ObservableProperty]
	private bool _isSelected;

	public string Key { get; } = definition.Key;

	public string Background { get; } = definition.Background;

	public string Panel { get; } = definition.Panel;

	public string Accent { get; } = definition.Accent;

	public string Raised { get; } = definition.Raised;

	public string Border { get; } = definition.Border;

	public string DisplayName => Strings.Get("Theme." + Key);

	public CornerRadius FrameRadius { get; } = new CornerRadius(Math.Round(7.0 * definition.CornerScale, 1));

	public CornerRadius PanelRadius { get; } = new CornerRadius(Math.Round(4.0 * definition.CornerScale, 1));

	public CornerRadius RowRadius { get; } = new CornerRadius(Math.Round(3.0 * definition.CornerScale, 1));

    internal void RefreshLanguage()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(Family));
    }

	public bool IsLight { get; } = definition.IsLight;

	public string Family => Strings.Get(definition.IsLight ? "Theme.LightGroup" : "Theme.DarkGroup");

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSelected
	{
		get
		{
			return _isSelected;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSelected, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSelected);
				_isSelected = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSelected);
			}
		}
	}
}
