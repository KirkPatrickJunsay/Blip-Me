using System.Globalization;
using BlipMe.Shared;

namespace BlipMe.App.Converters;

/// <summary>Maps a <see cref="ClaudeState"/> to its semantic palette color (matches Theme.xaml).</summary>
public sealed class StateToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ClaudeState s
            ? s switch
            {
                ClaudeState.Busy => Color.FromArgb("#3B82F6"),
                ClaudeState.Waiting => Color.FromArgb("#F59E0B"),
                ClaudeState.Done => Color.FromArgb("#22C55E"),
                _ => Color.FromArgb("#61708A")
            }
            : Color.FromArgb("#61708A");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
