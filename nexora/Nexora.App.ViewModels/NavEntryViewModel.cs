using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;

namespace Nexora.App.ViewModels;

public sealed class NavEntryViewModel : ObservableObject
{
	[ObservableProperty]
	private bool _isCurrent;

	public int Index { get; }

	public string Key { get; }

	public string Glyph { get; }

	public string Name => Strings.Get(Key);

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCurrent
	{
		get
		{
			return _isCurrent;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCurrent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCurrent);
				_isCurrent = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCurrent);
			}
		}
	}

	public NavEntryViewModel(int index, string key, string glyph)
	{
		Index = index;
		Key = key;
		Glyph = glyph;
	}

	public void RefreshLanguage()
	{
		OnPropertyChanged("Name");
	}
}
