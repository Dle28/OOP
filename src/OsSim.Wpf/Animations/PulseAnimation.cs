using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OsSim.Wpf.Animations;

public static class PulseAnimation
{
    public static readonly DependencyProperty PulseVersionProperty = DependencyProperty.RegisterAttached(
        "PulseVersion",
        typeof(long),
        typeof(PulseAnimation),
        new PropertyMetadata(0L, OnPulseVersionChanged));

    public static readonly DependencyProperty DelayMillisecondsProperty = DependencyProperty.RegisterAttached(
        "DelayMilliseconds",
        typeof(double),
        typeof(PulseAnimation),
        new PropertyMetadata(0d, OnDelayChanged));

    public static long GetPulseVersion(DependencyObject element) =>
        (long)element.GetValue(PulseVersionProperty);

    public static void SetPulseVersion(DependencyObject element, long value) =>
        element.SetValue(PulseVersionProperty, value);

    public static double GetDelayMilliseconds(DependencyObject element) =>
        (double)element.GetValue(DelayMillisecondsProperty);

    public static void SetDelayMilliseconds(DependencyObject element, double value) =>
        element.SetValue(DelayMillisecondsProperty, value);

    private static readonly DependencyProperty LastScheduledVersionProperty = DependencyProperty.RegisterAttached(
        "LastScheduledVersion",
        typeof(long),
        typeof(PulseAnimation),
        new PropertyMetadata(0L));

    private static void OnPulseVersionChanged(DependencyObject target, DependencyPropertyChangedEventArgs args) =>
        SchedulePulse(target);

    private static void OnDelayChanged(DependencyObject target, DependencyPropertyChangedEventArgs args) =>
        SchedulePulse(target);

    private static void SchedulePulse(DependencyObject target)
    {
        if (target is not FrameworkElement element)
        {
            return;
        }

        if (!element.IsLoaded)
        {
            element.Loaded -= OnElementLoaded;
            element.Loaded += OnElementLoaded;
            return;
        }

        var version = GetPulseVersion(element);
        if (!SystemParameters.ClientAreaAnimation || version <= 0 ||
            (long)element.GetValue(LastScheduledVersionProperty) == version ||
            element.RenderTransform is not ScaleTransform scale)
        {
            return;
        }

        element.SetValue(LastScheduledVersionProperty, version);

        // Transforms declared in a DataTemplate may be frozen and shared by WPF.
        // Clone them into an element-local mutable transform before starting animation.
        if (scale.IsFrozen)
        {
            scale = scale.CloneCurrentValue();
            element.RenderTransform = scale;
        }

        var animation = new DoubleAnimation(1, 1.06, TimeSpan.FromMilliseconds(150))
        {
            BeginTime = TimeSpan.FromMilliseconds(Math.Max(0, GetDelayMilliseconds(element))),
            AutoReverse = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };

        try
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation.Clone());
        }
        catch (InvalidOperationException)
        {
            // A presentation element can be sealed during template replacement.
            // Keep the simulation usable even if WPF refuses this cosmetic pulse.
        }
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement element)
        {
            element.Loaded -= OnElementLoaded;
            SchedulePulse(element);
        }
    }
}
