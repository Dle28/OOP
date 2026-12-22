using Avalonia.Media;
using Avalonia.Styling;

namespace OsSim.Avalonia.Themes;

/// <summary>
/// Centralized Light/Dark theme state for OsSim.Avalonia.
/// Keeps Avalonia's RequestedThemeVariant, semantic ViewModel card palettes,
/// and custom DrawingContext canvases synchronized on theme switch.
/// </summary>
public static class AppTheme
{
    public static bool IsDark { get; private set; }

    public static event Action? ThemeChanged;

    public static void Apply(bool isDark)
    {
        if (IsDark == isDark) return;
        IsDark = isDark;

        if (global::Avalonia.Application.Current is { } app)
        {
            app.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        ThemeChanged?.Invoke();
    }

    public static string Pick(string lightHex, string darkHex) => IsDark ? darkHex : lightHex;

    public static Color PickColor(Color light, Color dark) => IsDark ? dark : light;
}
