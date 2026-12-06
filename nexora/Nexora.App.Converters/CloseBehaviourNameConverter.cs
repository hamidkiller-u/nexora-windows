using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class CloseBehaviourNameConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is CloseBehaviour closeBehaviour)
		{
			return Strings.Get(closeBehaviour switch
			{
				CloseBehaviour.MinimiseToTray => "Settings.CloseTray", 
				CloseBehaviour.Quit => "Settings.CloseQuit", 
				_ => "Settings.CloseAsk", 
			});
		}
		return string.Empty;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException("This converter is display-only.");
	}
}
