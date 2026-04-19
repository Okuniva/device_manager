using System.Globalization;

namespace EmulatorManager.Utils;

/// <summary>
/// Converter to check if a value is not null
/// </summary>
public class IsNotNullConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value != null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter to invert a boolean value
/// </summary>
public class InvertedBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is bool boolValue && !boolValue;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is bool boolValue && !boolValue;
    }
}

/// <summary>
/// Converter to convert boolean IsRunning to status badge color
/// </summary>
public class BoolToStatusColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isRunning && isRunning)
        {
            // Return online/green color
            return Application.Current?.Resources["StatusOnline"] ?? Colors.Green;
        }
        else
        {
            // Return offline/gray color
            return Application.Current?.Resources["StatusOffline"] ?? Colors.Gray;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Packs a TestCommand + device ID binding into a typed <see cref="DeviceCommandParameter"/>.
/// Replaces the generic object[] approach so the ViewModel receives a strongly-typed value.
/// </summary>
public class DeviceCommandConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is [EmulatorManager.Models.TestCommand command, string deviceId])
            return new EmulatorManager.Models.DeviceCommandParameter(command, deviceId);

        return null;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter to get color based on APK checksum status
/// </summary>
public class ApkStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not EmulatorManager.Models.ApkChecksumStatus status)
            return Colors.Transparent;
        
        return status switch
        {
            EmulatorManager.Models.ApkChecksumStatus.Match => 
                Application.Current?.Resources["Success"] ?? Colors.Green,
            EmulatorManager.Models.ApkChecksumStatus.Mismatch => 
                Application.Current?.Resources["Warning"] ?? Colors.Orange,
            EmulatorManager.Models.ApkChecksumStatus.NotInstalled => 
                Application.Current?.Resources["Error"] ?? Colors.Red,
            EmulatorManager.Models.ApkChecksumStatus.Checking => 
                Application.Current?.Resources["StatusPending"] ?? Colors.Orange,
            EmulatorManager.Models.ApkChecksumStatus.Error => 
                Application.Current?.Resources["Error"] ?? Colors.Red,
            EmulatorManager.Models.ApkChecksumStatus.NotConfigured => 
                Application.Current?.Resources["TextSecondary"] ?? Colors.Gray,
            _ => Application.Current?.Resources["TextSecondary"] ?? Colors.Gray
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class SelectionKeyToStrokeConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length < 2) return null;
        var selectedId = values[0] as string;
        var selectionKey = values[1] as string;
        var isSelected = !string.IsNullOrEmpty(selectedId) && selectedId == selectionKey;
        var primaryColor = Application.Current?.Resources["Primary"] is Color pc ? pc : Color.FromArgb("#FF6B73");
        var borderColor = Application.Current?.Resources["Border"] is Color bc ? bc : Color.FromArgb("#30363D");
        var color = isSelected ? primaryColor : borderColor;
        return new SolidColorBrush(color);
    }

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

