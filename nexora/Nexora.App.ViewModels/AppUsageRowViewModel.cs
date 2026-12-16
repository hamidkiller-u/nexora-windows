using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class AppUsageRowViewModel : ObservableObject
{
	[ObservableProperty]
	private bool _isLive;

	public string Process { get; }

	public string Name { get; }

	public string FileName { get; }

	public ProgramKind Kind { get; }

	public string Glyph { get; }

	public string KindLabel { get; }

	public int Rank { get; }

	public long Downloaded { get; }

	public long Uploaded { get; }

	public long Total => Downloaded + Uploaded;

	public double Share { get; }

	public string PercentText { get; }

	public string TimeText { get; }

	public string TotalText => Describe(Total);

	public string DownloadedText => Describe(Downloaded);

	public string UploadedText => Describe(Uploaded);

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsLive
	{
		get
		{
			return _isLive;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isLive, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsLive);
				_isLive = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsLive);
			}
		}
	}

	public AppUsageRowViewModel(AppUsage usage, long busiest, long everything, int rank)
	{
		Process = usage.Process;
		Downloaded = usage.Downloaded;
		Uploaded = usage.Uploaded;
		Rank = rank;
		Name = KnownPrograms.NameOf(usage.Process);
		Kind = KnownPrograms.KindOf(usage.Process);
		Glyph = KnownPrograms.GlyphOf(Kind);
		KindLabel = Strings.Get(KnownPrograms.LabelKeyOf(Kind));
		FileName = (string.Equals(Name, usage.Process, StringComparison.OrdinalIgnoreCase) ? string.Empty : usage.Process);
		Share = busiest > 0 && usage.Total > 0 ? Math.Clamp((double)usage.Total / busiest, 0, 1) : 0;
		TimeText = ServerUsageRowViewModel.Describe(TimeSpan.FromSeconds(usage.Seconds));
		double num = ((everything > 0) ? ((double)usage.Total * 100.0 / (double)everything) : 0.0);
		PercentText = num <= 0 ? Strings.Format("Usage.Percent", "0") : num >= 1 ? Strings.Format("Usage.Percent", Math.Round(num).ToString("F0", CultureInfo.CurrentCulture)) : Strings.Get("Usage.PercentTiny");
	}

	private static string Describe(long bytes)
	{
		if (bytes > 0)
		{
			return ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes);
		}
		return "—";
	}
}
