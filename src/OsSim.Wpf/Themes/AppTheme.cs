using System.Windows;
using System.Windows.Media;

namespace OsSim.Wpf.Themes;

/// <summary>
/// Centralized Light/Dark theme state for OsSim.Wpf, synchronized with OsSim.Avalonia's palette.
/// </summary>
public static class AppTheme
{
    public static bool IsDark { get; private set; }

    public static event Action? ThemeChanged;

    public static void Apply(bool isDark)
    {
        if (IsDark == isDark) return;
        IsDark = isDark;

        if (System.Windows.Application.Current?.Resources is { } resources)
        {
            if (isDark)
            {
                SetBrush(resources, "CanvasBrush", "#0F1320");
                SetBrush(resources, "SurfaceBrush", "#171C2C");
                SetBrush(resources, "SurfaceSoftBrush", "#1E2538");
                SetBrush(resources, "PrimaryBrush", "#818CF8");
                SetBrush(resources, "PrimaryContainerBrush", "#6366F1");
                SetBrush(resources, "NavigationBadgeBrush", "#262C4D");
                SetBrush(resources, "PrimarySoftBrush", "#252A4A");
                SetBrush(resources, "SuccessSoftBrush", "#122F28");
                SetBrush(resources, "WarningSoftBrush", "#332512");
                SetBrush(resources, "DangerSoftBrush", "#381822");
                SetBrush(resources, "AccentBrush", "#34D399");
                SetBrush(resources, "TextBrush", "#EEF2FF");
                SetBrush(resources, "MutedBrush", "#9AA8C7");
                SetBrush(resources, "BorderBrushSoft", "#2A334B");
                SetBrush(resources, "SuccessBrush", "#10B981");
                SetBrush(resources, "WarningBrush", "#FBBF24");
                SetBrush(resources, "DangerBrush", "#FB7185");
            }
            else
            {
                SetBrush(resources, "CanvasBrush", "#F5F6FC");
                SetBrush(resources, "SurfaceBrush", "#FFFFFF");
                SetBrush(resources, "SurfaceSoftBrush", "#F0F1FB");
                SetBrush(resources, "PrimaryBrush", "#4035C8");
                SetBrush(resources, "PrimaryContainerBrush", "#5148D8");
                SetBrush(resources, "NavigationBadgeBrush", "#E6E4FF");
                SetBrush(resources, "PrimarySoftBrush", "#EFEEFF");
                SetBrush(resources, "SuccessSoftBrush", "#E8F5EF");
                SetBrush(resources, "WarningSoftBrush", "#FFF3E7");
                SetBrush(resources, "DangerSoftBrush", "#FCEEEF");
                SetBrush(resources, "AccentBrush", "#006C4A");
                SetBrush(resources, "TextBrush", "#171B2D");
                SetBrush(resources, "MutedBrush", "#5D6277");
                SetBrush(resources, "BorderBrushSoft", "#DADDEF");
                SetBrush(resources, "SuccessBrush", "#087A55");
                SetBrush(resources, "WarningBrush", "#A85A12");
                SetBrush(resources, "DangerBrush", "#B43B45");
            }
        }

        ThemeChanged?.Invoke();
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        resources[key] = new SolidColorBrush(color);
    }
}
