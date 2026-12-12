using System;
namespace Nexora.App.Localization;
public static class UpdateTime
{
    public static string Format(DateTimeOffset updated, DateTimeOffset now)
    {
        var age = now - updated;
        string relative = age.TotalDays >= 1 ? Strings.Format("Time.Days", (long)age.TotalDays)
            : age.TotalHours >= 1 ? Strings.Format("Time.Hours", (int)age.TotalHours)
            : age.TotalMinutes >= 1 ? Strings.Format("Time.Minutes", (int)age.TotalMinutes) : Strings.Get("Time.Now");
        return updated.ToLocalTime().ToString("HH:mm") + " · " + relative;
    }
}
