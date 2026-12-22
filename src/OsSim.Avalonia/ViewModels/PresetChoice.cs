using CommunityToolkit.Mvvm.ComponentModel;

namespace OsSim.Avalonia.ViewModels;

public sealed class PresetChoice<T>(string key, string label, string description, T value) : ObservableObject
{
    private bool _isSelected;

    public string Key { get; } = key;
    public string Label { get; } = label;
    public string Description { get; } = description;
    public T Value { get; } = value;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public static void SelectOnly(IEnumerable<PresetChoice<T>> choices, Func<T, bool> matches)
    {
        var selected = false;
        foreach (var choice in choices)
        {
            choice.IsSelected = !selected && matches(choice.Value);
            selected |= choice.IsSelected;
        }
    }
}
