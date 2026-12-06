using System;
using System.Globalization;
using System.Windows.Data;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class ResponsiveColumnsConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var layout = values[0] is ServerListLayout mode ? mode : ServerListLayout.TwoColumns;
        int wanted = layout switch { ServerListLayout.ThreeColumns => 3, ServerListLayout.FourColumns => 4,
            ServerListLayout.SingleColumn or ServerListLayout.Compact or ServerListLayout.Roomy => 1, _ => 2 };
        double width = values[1] is double actual ? actual : 800;
        return Math.Max(1, Math.Min(wanted, (int)(width / 290)));
    }
    public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
