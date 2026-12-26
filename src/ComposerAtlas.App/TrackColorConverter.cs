using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace ComposerAtlas.App;

/// <summary>Turns a stored track color such as #4E79A7 into a brush.</summary>
public sealed partial class TrackColorConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language) =>
        value is string hex && MainWindow.TryParseColor(hex, out var color) ? new SolidColorBrush(color) : null;

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}
