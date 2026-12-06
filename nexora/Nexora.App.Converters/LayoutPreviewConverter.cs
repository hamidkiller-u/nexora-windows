using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Nexora.App.Localization;
using Nexora.Core.Configuration;

namespace Nexora.App.Converters;

public sealed class LayoutPreviewConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var mode = value is ServerListLayout layout ? layout : ServerListLayout.TwoColumns;
        int columns = mode switch { ServerListLayout.TwoColumns => 2, ServerListLayout.ThreeColumns => 3, ServerListLayout.FourColumns => 4, _ => 1 };
        int rows = mode == ServerListLayout.Compact ? 4 : mode == ServerListLayout.SingleColumn ? 3 : 2;
        var drawing = new DrawingGroup();
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(97, 109, 124)), .8);
        var accent = new SolidColorBrush(Color.FromRgb(242, 179, 55));
        var line = new Pen(new SolidColorBrush(Color.FromRgb(177, 185, 197)), 1.4);
        using (var dc = drawing.Open())
        {
            double cellWidth = 168d / columns, cellHeight = 46d / rows;
            for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
            {
                var box = new Rect(x * cellWidth + 2, y * cellHeight + 1, cellWidth - 4, cellHeight - 3);
                dc.DrawRoundedRectangle(null, outline, box, 2, 2);
                dc.DrawEllipse(accent, null, new Point(box.Right - 6, box.Top + 5), 1.7, 1.7);
                dc.DrawLine(line, new Point(box.Left + 5, box.Top + 5), new Point(box.Right - 12, box.Top + 5));
                if (cellHeight > 14) dc.DrawLine(new Pen(accent, 1), new Point(box.Left + 5, box.Bottom - 5), new Point(box.Left + Math.Min(24, box.Width / 2), box.Bottom - 5));
            }
        }
        drawing.Freeze();
        var image = new DrawingImage(drawing); image.Freeze(); return image;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class LayoutCaptionConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) => Strings.Get("Layout." + (parameter?.ToString() == "description" ? "Description." : "") + values[0]);
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
