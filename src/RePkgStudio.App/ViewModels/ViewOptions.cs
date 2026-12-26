using System.ComponentModel;
using System.Runtime.CompilerServices;
using RePkgStudio.Core.Models;

namespace RePkgStudio.App.ViewModels;

public sealed class WallpaperFilterOption : INotifyPropertyChanged
{
    private int _count;

    public required string Key { get; init; }
    public required string Name { get; init; }
    public int Count
    {
        get => _count;
        set
        {
            if (_count == value)
            {
                return;
            }

            _count = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => Count > 0 ? $"{Name}  {Count}" : Name;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class SortOption
{
    public required string Key { get; init; }
    public required string Name { get; init; }
}

public sealed class OutputCategoryFilter : INotifyPropertyChanged
{
    private int _count;

    public OutputCategory? Category { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public int Count
    {
        get => _count;
        set
        {
            if (_count == value)
            {
                return;
            }

            _count = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => $"{Name}  {Count}";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ThemeOption
{
    public ThemePreference Value { get; init; }
    public required string Name { get; init; }
}

public enum AppPage
{
    Home,
    Settings,
}
