using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;

namespace Nexora.App.ViewModels;

public sealed class SpeedGraph : ObservableObject
{
	public const int Points = 60;

	private readonly double[] _down = new double[60];

	private readonly double[] _up = new double[60];

	private long _lastDown;

	private long _lastUp;

	private DateTimeOffset _lastAt;

	private bool _started;

	[ObservableProperty]
	private Geometry _downloadLine = Geometry.Empty;

	[ObservableProperty]
	private Geometry _downloadArea = Geometry.Empty;

	[ObservableProperty]
	private Geometry _uploadLine = Geometry.Empty;

	[ObservableProperty]
	private string _downloadSpeed = "—";

	[ObservableProperty]
	private string _uploadSpeed = "—";

	[ObservableProperty]
	private string _scaleLabel = string.Empty;

	[ObservableProperty]
	private string _peakSpeed = "—";

	[ObservableProperty]
	private bool _hasData;

	public Size Canvas { get; set; } = new Size(560.0, 120.0);

	public static string WindowLabel => Strings.Format("Speed.Window", 60.ToString(CultureInfo.CurrentCulture));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public Geometry DownloadLine
	{
		get
		{
			return _downloadLine;
		}
		[MemberNotNull("_downloadLine")]
		set
		{
			if (!EqualityComparer<Geometry>.Default.Equals(_downloadLine, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DownloadLine);
				_downloadLine = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DownloadLine);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public Geometry DownloadArea
	{
		get
		{
			return _downloadArea;
		}
		[MemberNotNull("_downloadArea")]
		set
		{
			if (!EqualityComparer<Geometry>.Default.Equals(_downloadArea, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DownloadArea);
				_downloadArea = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DownloadArea);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public Geometry UploadLine
	{
		get
		{
			return _uploadLine;
		}
		[MemberNotNull("_uploadLine")]
		set
		{
			if (!EqualityComparer<Geometry>.Default.Equals(_uploadLine, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UploadLine);
				_uploadLine = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UploadLine);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string DownloadSpeed
	{
		get
		{
			return _downloadSpeed;
		}
		[MemberNotNull("_downloadSpeed")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_downloadSpeed, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DownloadSpeed);
				_downloadSpeed = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DownloadSpeed);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string UploadSpeed
	{
		get
		{
			return _uploadSpeed;
		}
		[MemberNotNull("_uploadSpeed")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_uploadSpeed, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.UploadSpeed);
				_uploadSpeed = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.UploadSpeed);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ScaleLabel
	{
		get
		{
			return _scaleLabel;
		}
		[MemberNotNull("_scaleLabel")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_scaleLabel, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ScaleLabel);
				_scaleLabel = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ScaleLabel);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string PeakSpeed
	{
		get
		{
			return _peakSpeed;
		}
		[MemberNotNull("_peakSpeed")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_peakSpeed, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PeakSpeed);
				_peakSpeed = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PeakSpeed);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasData
	{
		get
		{
			return _hasData;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasData, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasData);
				_hasData = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasData);
			}
		}
	}

	public void Add(long downloaded, long uploaded, DateTimeOffset now)
	{
		if (!_started)
		{
			_started = true;
			_lastDown = downloaded;
			_lastUp = uploaded;
			_lastAt = now;
			return;
		}
		double totalSeconds = (now - _lastAt).TotalSeconds;
		if (!(totalSeconds <= 0.05))
		{
			double num = ((downloaded >= _lastDown) ? ((double)(downloaded - _lastDown) / totalSeconds) : 0.0);
			double num2 = ((uploaded >= _lastUp) ? ((double)(uploaded - _lastUp) / totalSeconds) : 0.0);
			_lastDown = downloaded;
			_lastUp = uploaded;
			_lastAt = now;
			Shift(_down, num);
			Shift(_up, num2);
			Redraw(num, num2);
		}
	}

	public void Reset()
	{
		Array.Clear(_down);
		Array.Clear(_up);
		_started = false;
		_lastDown = 0L;
		_lastUp = 0L;
		DownloadLine = Geometry.Empty;
		DownloadArea = Geometry.Empty;
		UploadLine = Geometry.Empty;
		DownloadSpeed = "—";
		UploadSpeed = "—";
		PeakSpeed = "—";
		ScaleLabel = string.Empty;
		HasData = false;
	}

	private static void Shift(double[] series, double value)
	{
		Array.Copy(series, 1, series, 0, series.Length - 1);
		series[^1] = value;
	}

	private void Redraw(double downRate, double upRate)
	{
		double num = Math.Max(Max(_down), Max(_up));
		double num2 = Math.Max(num, 65536.0);
		double num3 = Math.Max(Canvas.Width, 1.0);
		double height = Math.Max(Canvas.Height, 1.0);
		double step = num3 / 59.0;
		DownloadLine = BuildLine(_down, num2, step, height, close: false);
		DownloadArea = BuildLine(_down, num2, step, height, close: true);
		UploadLine = BuildLine(_up, num2, step, height, close: false);
		DownloadSpeed = PerSecond(downRate);
		UploadSpeed = PerSecond(upRate);
		PeakSpeed = PerSecond(num);
		ScaleLabel = PerSecond(num2);
		HasData = true;
	}

	private static double Max(double[] series)
	{
		double num = 0.0;
		foreach (double num2 in series)
		{
			if (num2 > num)
			{
				num = num2;
			}
		}
		return num;
	}

	private static PathGeometry BuildLine(double[] series, double scale, double step, double height, bool close)
	{
		PathFigure pathFigure = new PathFigure
		{
			StartPoint = new Point(0.0, height - series[0] / scale * height),
			IsClosed = close,
			IsFilled = close
		};
		for (int i = 1; i < series.Length; i++)
		{
			pathFigure.Segments.Add(new LineSegment(new Point((double)i * step, height - series[i] / scale * height), isStroked: true));
		}
		if (close)
		{
			pathFigure.Segments.Add(new LineSegment(new Point((double)(series.Length - 1) * step, height), isStroked: false));
			pathFigure.Segments.Add(new LineSegment(new Point(0.0, height), isStroked: false));
		}
		PathGeometry pathGeometry = new PathGeometry();
		pathGeometry.Figures.Add(pathFigure);
		pathGeometry.Freeze();
		return pathGeometry;
	}

	private static string PerSecond(double bytesPerSecond)
	{
		long bytes = (long)Math.Round(bytesPerSecond);
		return Strings.Format("Speed.PerSecond", ByteSize.Number(bytes), ByteSize.Unit(bytes));
	}
}
