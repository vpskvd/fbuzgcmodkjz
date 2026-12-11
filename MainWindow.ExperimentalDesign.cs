using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace InstantReplay;

public partial class MainWindow
{
    private readonly ExperimentalAppearance _experimentalAppearance = new();
    private readonly Windows.UI.ViewManagement.AccessibilitySettings _designAccessibility = new();
    private bool _designRailVisible;
    private bool UseExperimentalDesign => _settings.ExperimentalDesign && !_designAccessibility.HighContrast;

    private void ExperimentalDesignToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _settings.ExperimentalDesign = ExperimentalDesignToggle.IsOn;
        _settings.SaveFields(nameof(Settings.ExperimentalDesign));
        ApplyDesignMode();
    }

    private void ApplyDesignMode()
    {
        bool paletteChanged = _experimentalAppearance.SetEnabled(UseExperimentalDesign);
        UpdateDesignLayout();
        // A theme invalidation refreshes existing controls without replacing the visual tree.
        if (paletteChanged && RootGrid.XamlRoot is not null)
            RootGrid.RequestedTheme = _settings.DarkMode ? ElementTheme.Light : ElementTheme.Dark;
        ApplyAppTheme(_settings.DarkMode);
        ViewerToolbar_SizeChanged(null!, null!);
        UpdateTitleBarDragRegions();
    }

    private void UpdateDesignLayout()
    {
        bool experimental = UseExperimentalDesign;
        bool sidebar = experimental && !_isVideoFullscreen && RootGrid.ActualWidth >= 740;
        if (_designRailVisible != sidebar)
        {
            _designRailVisible = sidebar;
            if (sidebar)
            {
                FloatingHeader.Children.Remove(NavSegmentedCapsule);
                DesignRailHost.Child = NavSegmentedCapsule;
            }
            else
            {
                DesignRailHost.Child = null;
                FloatingHeader.Children.Add(NavSegmentedCapsule);
            }
            DesignRailColumn.Width = new GridLength(sidebar ? 128 : 0);
            DesignRailHost.Visibility = sidebar ? Visibility.Visible : Visibility.Collapsed;
            DesignWindowTitle.Visibility = sidebar ? Visibility.Visible : Visibility.Collapsed;
            DesignNavigationItems.Orientation = sidebar ? Orientation.Vertical : Orientation.Horizontal;
            NavSegmentedCapsule.VerticalAlignment = sidebar ? VerticalAlignment.Top : VerticalAlignment.Center;
            NavSegmentedCapsule.Height = sidebar ? 68 : 36;
            NavSegmentedCapsule.CornerRadius = new CornerRadius(sidebar ? 14 : 10);
            NavActivePill.VerticalAlignment = sidebar ? VerticalAlignment.Top : VerticalAlignment.Center;
            UpdateNavPillVisual(animate: false);
        }

        // Move the existing commands as a group. Their state, handlers and shortcuts do not change.
        Grid.SetRow(ReplayActions, experimental ? 1 : 0);
        Grid.SetColumn(ReplayActions, experimental ? 1 : 2);
        Grid.SetColumnSpan(ReplayActions, experimental ? 2 : 1);
        ReplaySummaryGrid.RowSpacing = experimental ? 12 : 0;
        HeroCard.Padding = experimental ? new Thickness(16) : new Thickness(20);
        HeroCard.CornerRadius = new CornerRadius(experimental ? 14 : 8);
        SettingsContent.Spacing = experimental ? 20 : 24;
        ViewerToolbar.CornerRadius = new CornerRadius(experimental ? 14 : 8);
        EditorBar.CornerRadius = new CornerRadius(experimental ? 14 : 8);
    }
}
