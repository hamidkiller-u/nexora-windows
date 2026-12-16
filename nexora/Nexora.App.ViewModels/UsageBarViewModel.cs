using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Nexora.App.Localization;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class UsageBarViewModel : ObservableObject
{
	public bool IsHour { get; }

	public string Date { get; }

	public string Label { get; }

	public string FullDate { get; }

	public double Height { get; }

	public long Downloaded { get; }

	public long Uploaded { get; }

	public bool IsToday { get; }
    public bool ShowLabel { get; }
    public string DownloadedText => Format(Downloaded);
    public string UploadedText => Format(Uploaded);
    public string TotalText => Format(Downloaded + Uploaded);
    public double DownloadHeight => Downloaded + Uploaded > 0 ? Height * Downloaded / (Downloaded + Uploaded) : 0;
    public double UploadHeight => Downloaded + Uploaded > 0 ? Height * Uploaded / (Downloaded + Uploaded) : 0;
    private static string Format(long bytes) => ByteSize.Number(bytes) + " " + ByteSize.Unit(bytes);

	public string Summary
	{
		get
		{
			long num = Downloaded + Uploaded;
			if (num == 0L)
			{
				return FullDate;
			}
			return $"{FullDate}\n{Strings.Get("Usage.Down")}: {ByteSize.Number(Downloaded)} {ByteSize.Unit(Downloaded)}\n{Strings.Get("Usage.Up")}: {ByteSize.Number(Uploaded)} {ByteSize.Unit(Uploaded)}\n{Strings.Get("Usage.Total")}: {ByteSize.Number(num)} {ByteSize.Unit(num)}";
		}
	}

	public UsageBarViewModel(UsageDay day, long busiest, bool isToday, bool isHour = false, bool showLabel = true)
	{
		ShowLabel = showLabel;
		IsHour = isHour;
		Date = day.Date;
		Downloaded = day.Downloaded;
		Uploaded = day.Uploaded;
		IsToday = isToday;
		double num = ((busiest > 0) ? ((double)day.Total / (double)busiest) : 0.0);
		Height = ((day.Total > 0) ? Math.Max(num * 132.0, 3.0) : 0.0);
		DateTimeOffset dateTimeOffset = (DateTimeOffset.TryParse(isHour ? (day.Date.Replace(' ', 'T') + ":00") : day.Date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var result) ? result : DateTimeOffset.Now);
		CultureInfo currentCulture = CultureInfo.CurrentCulture;
		Calendar calendar = currentCulture.DateTimeFormat.Calendar;
		if (isHour)
		{
			Label = dateTimeOffset.LocalDateTime.Hour.ToString(currentCulture);
			FullDate = dateTimeOffset.LocalDateTime.ToString("d", currentCulture) + " " + dateTimeOffset.LocalDateTime.ToString("HH:00", CultureInfo.InvariantCulture);
		}
		else
		{
			Label = calendar.GetDayOfMonth(dateTimeOffset.LocalDateTime).ToString(currentCulture);
			FullDate = dateTimeOffset.LocalDateTime.ToString("d", currentCulture);
		}
	}
}
