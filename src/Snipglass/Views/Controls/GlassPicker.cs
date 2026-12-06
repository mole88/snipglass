using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Snipglass.Views.Controls;

public sealed record PickerOption(string Label, object? Value, string? ShortLabel = null);

/// <summary>
/// Minimal value picker: shows the current value with a chevron and opens a menu on click.
/// </summary>
public class GlassPicker : System.Windows.Controls.Button
{
    private readonly TextBlock _label;
    private IReadOnlyList<PickerOption> _options = [];
    private object? _selectedValue;

    public GlassPicker()
    {
        SetResourceReference(StyleProperty, "GlassPickerButton");

        _label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var chevron = new SymbolIcon(SymbolRegular.ChevronDown12)
        {
            FontSize = 11,
            Margin = new Thickness(6, 1, 0, 0),
            Opacity = 0.6,
            VerticalAlignment = VerticalAlignment.Center
        };

        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(_label);
        content.Children.Add(chevron);
        Content = content;

        Click += (_, _) => OpenMenu();
    }

    public event EventHandler<object?>? SelectionChanged;

    public bool UseShortLabel { get; set; }

    public IReadOnlyList<PickerOption> Options
    {
        get => _options;
        set
        {
            _options = value ?? [];
            Refresh();
        }
    }

    public object? SelectedValue
    {
        get => _selectedValue;
        set
        {
            _selectedValue = value;
            Refresh();
        }
    }

    private PickerOption? SelectedOption =>
        _options.FirstOrDefault(o => Equals(o.Value, _selectedValue)) ?? _options.FirstOrDefault();

    private void Refresh()
    {
        var option = SelectedOption;
        _label.Text = option is null
            ? string.Empty
            : UseShortLabel && option.ShortLabel is { } shortLabel ? shortLabel : option.Label;
    }

    private void OpenMenu()
    {
        if (_options.Count == 0)
        {
            return;
        }

        var current = SelectedOption;
        var menu = new ContextMenu
        {
            PlacementTarget = this,
            Placement = PlacementMode.Bottom
        };

        foreach (var option in _options)
        {
            var item = new MenuItem
            {
                Header = option.Label,
                IsChecked = ReferenceEquals(option, current)
            };
            item.Click += (_, _) =>
            {
                if (Equals(option.Value, _selectedValue))
                {
                    return;
                }

                SelectedValue = option.Value;
                SelectionChanged?.Invoke(this, option.Value);
            };
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }
}
