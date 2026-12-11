using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace InstantReplay;

public sealed class GalleryFilterStrip : Grid
{
    public static readonly DependencyProperty FilterTemplateProperty = DependencyProperty.Register(
        nameof(FilterTemplate), typeof(DataTemplate), typeof(GalleryFilterStrip), new PropertyMetadata(null));

    public DataTemplate? FilterTemplate
    {
        get => (DataTemplate?)GetValue(FilterTemplateProperty);
        set => SetValue(FilterTemplateProperty, value);
    }

    private const double Spacing = 6;
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, Spacing = Spacing };
    private readonly Button _more = new() { Content = "…", MinWidth = 34, Padding = new Thickness(8, 0, 8, 0) };
    private readonly MenuFlyout _menu = new();
    private readonly List<Button> _buttons = [];
    private IReadOnlyList<CategoryFilter> _filters = [];
    private string _active = "all";

    public GalleryFilterStrip()
    {
        Children.Add(_row);
        _more.Style = (Style)Application.Current.Resources["GalleryChipStyle"];
        _more.Flyout = _menu;
        AutomationProperties.SetName(_more, "more replay groups");
        SizeChanged += (_, _) => ArrangeFilters();
        Loaded += (_, _) => ArrangeFilters();
    }

    public event Action<string>? FilterSelected;

    public void Update(IReadOnlyList<CategoryFilter> filters, string active)
    {
        if (_active == active && _filters.SequenceEqual(filters)) return;
        bool itemsChanged = !_filters.SequenceEqual(filters);
        _active = active;
        if (itemsChanged)
        {
            _filters = filters;
            _buttons.Clear();
            foreach (var filter in filters)
            {
                var button = new Button { Content = filter, ContentTemplate = FilterTemplate, Tag = filter };
                ToolTipService.SetToolTip(button, filter.Name);
                button.Click += (_, _) => FilterSelected?.Invoke(filter.Name);
                _buttons.Add(button);
            }
        }

        foreach (var button in _buttons)
        {
            var filter = (CategoryFilter)button.Tag;
            bool selected = string.Equals(filter.Name, _active, StringComparison.OrdinalIgnoreCase);
            button.Style = (Style)Application.Current.Resources[selected ? "GalleryChipSelectedStyle" : "GalleryChipStyle"];
            AutomationProperties.SetName(button, $"{filter.Name}, {filter.Count} clips");
            AutomationProperties.SetItemStatus(button, selected ? "selected" : "");
        }
        ArrangeFilters();
    }

    private void ArrangeFilters()
    {
        if (ActualWidth <= 0 || _buttons.Count == 0) return;
        var unbounded = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        var widths = _buttons.Select(button =>
        {
            button.Measure(unbounded);
            return Math.Ceiling(button.DesiredSize.Width);
        }).ToArray();
        _more.Measure(unbounded);
        bool overflow = widths.Sum() + Spacing * (widths.Length - 1) > ActualWidth;
        var included = new bool[widths.Length];
        if (!overflow) Array.Fill(included, true);
        else
        {
            double remaining = ActualWidth - _more.DesiredSize.Width;
            int selected = Math.Max(0, _buttons.FindIndex(button =>
                string.Equals(((CategoryFilter)button.Tag).Name, _active, StringComparison.OrdinalIgnoreCase)));
            foreach (int i in new[] { 0, selected }.Distinct())
            {
                included[i] = true;
                remaining -= widths[i] + Spacing;
            }
            for (int i = 1; i < widths.Length; i++)
            {
                if (included[i]) continue;
                if (widths[i] + Spacing > remaining) continue;
                included[i] = true;
                remaining -= widths[i] + Spacing;
            }
        }

        var visible = _buttons.Where((_, i) => included[i]).ToList();
        if (overflow) visible.Add(_more);
        if (!_row.Children.SequenceEqual(visible))
        {
            object? focused = XamlRoot is not null ? FocusManager.GetFocusedElement(XamlRoot) : null;
            bool ownedFocus = focused is Button b && _row.Children.Contains(b);
            _row.Children.Clear();
            foreach (var button in visible) _row.Children.Add(button);
            if (ownedFocus && focused is Button previous)
                (visible.Contains(previous) ? previous : visible[^1]).Focus(FocusState.Programmatic);
        }

        var hidden = _filters.Where((_, i) => !included[i]).ToArray();
        if (_menu.Items.Count == hidden.Length && _menu.Items.OfType<MenuFlyoutItem>()
                .Select(item => item.Tag).SequenceEqual(hidden.Cast<object>())) return;
        _menu.Hide();
        _menu.Items.Clear();
        foreach (var filter in hidden)
        {
            var item = new MenuFlyoutItem { Text = filter.DisplayText, Tag = filter };
            AutomationProperties.SetName(item, $"{filter.Name}, {filter.Count} clips");
            item.Click += (_, _) =>
            {
                FilterSelected?.Invoke(filter.Name);
                _buttons.FirstOrDefault(b => ((CategoryFilter)b.Tag).Name == filter.Name)?.Focus(FocusState.Programmatic);
            };
            _menu.Items.Add(item);
        }
    }
}
