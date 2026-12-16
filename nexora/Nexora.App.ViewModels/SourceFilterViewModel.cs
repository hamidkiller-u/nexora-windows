using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;

namespace Nexora.App.ViewModels;

public sealed class SourceFilterViewModel(string? sourceId, string name, int count, string detail = "") : ObservableObject
{
	[ObservableProperty]
	private bool _isSelected;

	public string? SourceId { get; } = sourceId;

	public string CommandParameter { get; } = sourceId ?? string.Empty;

	public string Name { get; } = name;

	public int Count { get; } = count;
    public string Detail { get; } = detail;
    public bool HasDetail => Detail.Length > 0;
    public string CountHint => Nexora.App.Localization.Strings.Format("Subs.ConfigCount", Count);

	public bool CanRemove { get; } = sourceId != null;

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
