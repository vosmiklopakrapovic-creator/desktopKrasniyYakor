using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace desktopKrasniyYakor.Helpers
{
    public class ThresholdConverter : IValueConverter
    {
        // Пороги - меняй здесь
        public static int YellowThreshold { get; set; } = 50;  // Желтый от 50 штук
        public static int RedThreshold { get; set; } = 100;     // Красный от 100 штук

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int count)
            {
                if (count >= RedThreshold)
                    return new SolidColorBrush(Color.FromRgb(248, 215, 218)); // Светло-красный
                else if (count >= YellowThreshold)
                    return new SolidColorBrush(Color.FromRgb(255, 243, 205)); // Светло-желтый
            }
            return Brushes.White;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}