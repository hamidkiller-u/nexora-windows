using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.ViewModels;

public sealed class SubscriptionRowViewModel(SubscriptionSource source) : ObservableObject
{
	[ObservableProperty]
	private string _name = source.Name;

	[ObservableProperty]
	private int _serverCount = source.ServerCount;

	public SubscriptionSource Source { get; private set; } = source;

	public string Id => Source.Id;

	public string KindLabel => Strings.Get((Source.Kind == SubscriptionKind.Url) ? "Subs.KindLink" : "Subs.KindManual");

	public string Preview
	{
		get
		{
			if (Source.Kind == SubscriptionKind.Manual)
			{
				return Strings.Format("Subs.ManualCount", Source.ServerCount);
			}
			if (!Uri.TryCreate(Source.Value, UriKind.Absolute, out Uri result))
			{
				return Strings.Get("Subs.KindLink");
			}
			return result.Host;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string Name
	{
		get
		{
			return _name;
		}
		[MemberNotNull("_name")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_name, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Name);
				_name = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Name);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public int ServerCount
	{
		get
		{
			return _serverCount;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_serverCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ServerCount);
				_serverCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ServerCount);
			}
		}
	}

	public void Update(SubscriptionSource source)
	{
		Source = source;
		Name = source.Name;
		ServerCount = source.ServerCount;
		OnPropertyChanged("Preview");
		OnPropertyChanged("KindLabel");
	}
}
