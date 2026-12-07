using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Globalization;

namespace ServerPickerX.Converters
{
    public class PacketLossColorConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            string str = value as string ?? string.Empty;
            if (double.TryParse(str.Replace("%", string.Empty, StringComparison.OrdinalIgnoreCase).Trim(), NumberStyles.Any, culture, out double val))
            {
                if (val < 5) return ResolveBrush("SemanticGreenBrush", Brushes.LimeGreen);
                if (val <= 20) return ResolveBrush("SemanticAmberBrush", Brushes.Orange);
                return ResolveBrush("SemanticRedBrush", Brushes.Red);
            }

            return ResolveBrush("OledTextMutedBrush", Brushes.Gray);
        }

        private static IBrush ResolveBrush(string resourceKey, IBrush fallback)
        {
            if (Application.Current?.TryFindResource(resourceKey, out object? res) == true && res is IBrush brush)
            {
                return brush;
            }

            return fallback;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
