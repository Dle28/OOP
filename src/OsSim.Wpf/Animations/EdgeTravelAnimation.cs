using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OsSim.Wpf.Animations;

public static class EdgeTravelAnimation
{
    public static readonly DependencyProperty RouteGeometryProperty = DependencyProperty.RegisterAttached(
        "RouteGeometry",
        typeof(PathGeometry),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(null, OnAnimationInputChanged));

    public static readonly DependencyProperty MotionVersionProperty = DependencyProperty.RegisterAttached(
        "MotionVersion",
        typeof(long),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(0L, OnAnimationInputChanged));

    public static readonly DependencyProperty ReverseFlowProperty = DependencyProperty.RegisterAttached(
        "ReverseFlow",
        typeof(bool),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(false, OnReverseFlowChanged));

    public static readonly DependencyProperty DelayMillisecondsProperty = DependencyProperty.RegisterAttached(
        "DelayMilliseconds",
        typeof(double),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(0d, OnAnimationInputChanged));

    public static readonly DependencyProperty DurationMillisecondsProperty = DependencyProperty.RegisterAttached(
        "DurationMilliseconds",
        typeof(double),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(420d, OnAnimationInputChanged));

    private static readonly DependencyProperty ProgressProperty = DependencyProperty.RegisterAttached(
        "Progress",
        typeof(double),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(0d, OnProgressChanged));

    private static readonly DependencyProperty LastStartedVersionProperty = DependencyProperty.RegisterAttached(
        "LastStartedVersion",
        typeof(long),
        typeof(EdgeTravelAnimation),
        new PropertyMetadata(0L));

    public static PathGeometry? GetRouteGeometry(DependencyObject element) =>
        (PathGeometry?)element.GetValue(RouteGeometryProperty);

    public static void SetRouteGeometry(DependencyObject element, PathGeometry? value) =>
        element.SetValue(RouteGeometryProperty, value);

    public static long GetMotionVersion(DependencyObject element) =>
        (long)element.GetValue(MotionVersionProperty);

    public static void SetMotionVersion(DependencyObject element, long value) =>
        element.SetValue(MotionVersionProperty, value);

    public static bool GetReverseFlow(DependencyObject element) =>
        (bool)element.GetValue(ReverseFlowProperty);

    public static void SetReverseFlow(DependencyObject element, bool value) =>
        element.SetValue(ReverseFlowProperty, value);

    public static double GetDelayMilliseconds(DependencyObject element) =>
        (double)element.GetValue(DelayMillisecondsProperty);

    public static void SetDelayMilliseconds(DependencyObject element, double value) =>
        element.SetValue(DelayMillisecondsProperty, value);

    public static double GetDurationMilliseconds(DependencyObject element) =>
        (double)element.GetValue(DurationMillisecondsProperty);

    public static void SetDurationMilliseconds(DependencyObject element, double value) =>
        element.SetValue(DurationMillisecondsProperty, value);

    private static void OnAnimationInputChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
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

        TryStart(element);
    }

    private static void OnProgressChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is FrameworkElement element && GetRouteGeometry(element) is { } geometry)
        {
            PositionOnRoute(element, geometry, (double)args.NewValue);
        }
    }

    private static void OnReverseFlowChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is FrameworkElement element && GetRouteGeometry(element) is { } geometry)
        {
            PositionOnRoute(element, geometry, (double)element.GetValue(ProgressProperty));
        }
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement element)
        {
            element.Loaded -= OnElementLoaded;
            TryStart(element);
        }
    }

    private static void TryStart(FrameworkElement element)
    {
        var version = GetMotionVersion(element);
        var route = GetRouteGeometry(element);
        if (version <= 0 || route is null ||
            (long)element.GetValue(LastStartedVersionProperty) == version)
        {
            return;
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            element.SetValue(LastStartedVersionProperty, version);
            element.Visibility = Visibility.Collapsed;
            return;
        }

        var flattenedRoute = route.GetFlattenedPathGeometry(0.5, ToleranceType.Absolute);
        if (flattenedRoute.IsEmpty())
        {
            return;
        }

        element.SetValue(LastStartedVersionProperty, version);
        element.Visibility = Visibility.Visible;
        element.SetValue(ProgressProperty, 0d);
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(
            Math.Max(1, GetDurationMilliseconds(element))))
        {
            BeginTime = TimeSpan.FromMilliseconds(Math.Max(0, GetDelayMilliseconds(element))),
            FillBehavior = FillBehavior.Stop
        };
        animation.Completed += (_, _) =>
        {
            if ((long)element.GetValue(LastStartedVersionProperty) == version)
            {
                element.BeginAnimation(ProgressProperty, null);
                element.Visibility = Visibility.Collapsed;
            }
        };

        try
        {
            element.BeginAnimation(ProgressProperty, animation, HandoffBehavior.SnapshotAndReplace);
        }
        catch (InvalidOperationException)
        {
            element.Visibility = Visibility.Collapsed;
        }
    }

    private static void PositionOnRoute(FrameworkElement element, PathGeometry route, double progress)
    {
        var flattenedRoute = route.GetFlattenedPathGeometry(0.5, ToleranceType.Absolute);
        if (flattenedRoute.IsEmpty())
        {
            return;
        }

        var fraction = Math.Clamp(progress, 0, 1);
        if (GetReverseFlow(element))
        {
            fraction = 1 - fraction;
        }

        flattenedRoute.GetPointAtFractionLength(fraction, out var point, out _);
        var width = element.ActualWidth > 0 ? element.ActualWidth : element.Width;
        var height = element.ActualHeight > 0 ? element.ActualHeight : element.Height;
        Canvas.SetLeft(element, point.X - Math.Max(0, width) / 2);
        Canvas.SetTop(element, point.Y - Math.Max(0, height) / 2);
    }
}
