using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf.Interactions;

/// <summary>
/// Routes Thumb drag deltas from the RAG canvas to its presentation view model.
/// </summary>
public static class RagNodeDragBehavior
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(RagNodeDragBehavior),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command",
        typeof(ICommand),
        typeof(RagNodeDragBehavior),
        new PropertyMetadata(null));

    public static readonly DependencyProperty NodeKeyProperty = DependencyProperty.RegisterAttached(
        "NodeKey",
        typeof(string),
        typeof(RagNodeDragBehavior),
        new PropertyMetadata(string.Empty));

    public static bool GetIsEnabled(DependencyObject element) =>
        (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static ICommand? GetCommand(DependencyObject element) =>
        (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) =>
        element.SetValue(CommandProperty, value);

    public static string GetNodeKey(DependencyObject element) =>
        (string)element.GetValue(NodeKeyProperty);

    public static void SetNodeKey(DependencyObject element, string value) =>
        element.SetValue(NodeKeyProperty, value);

    private static void OnIsEnabledChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is not Thumb thumb)
        {
            throw new ArgumentException("RAG node drag behavior can only be attached to a Thumb.", nameof(target));
        }

        if ((bool)args.NewValue)
        {
            thumb.DragDelta += OnDragDelta;
        }
        else
        {
            thumb.DragDelta -= OnDragDelta;
        }
    }

    private static void OnDragDelta(object sender, DragDeltaEventArgs args)
    {
        if (sender is not Thumb thumb || GetCommand(thumb) is not { } command)
        {
            return;
        }

        var request = new BankerRagNodeDragDelta(
            GetNodeKey(thumb),
            args.HorizontalChange,
            args.VerticalChange);
        if (command.CanExecute(request))
        {
            command.Execute(request);
        }
    }
}
