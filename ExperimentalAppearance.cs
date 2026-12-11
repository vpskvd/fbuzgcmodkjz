using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace InstantReplay;

internal sealed class ExperimentalAppearance
{
    private ResourceDictionary? _override;

    public bool SetEnabled(bool enabled)
    {
        if (enabled == (_override is not null)) return false;
        var merged = Application.Current.Resources.MergedDictionaries;
        if (enabled)
        {
            _override = new ResourceDictionary();
            _override.ThemeDictionaries.Add("Dark", CreatePalette(dark: true));
            _override.ThemeDictionaries.Add("Light", CreatePalette(dark: false));
            merged.Add(_override);
        }
        else if (_override is { } previous)
        {
            merged.Remove(previous);
            _override = null;
        }
        return true;
    }

    // The alternate palette uses the installed Apple Design stylesheet's grouped system
    // surfaces, label colors, separators and contrast-checked accent roles.
    private static ResourceDictionary CreatePalette(bool dark)
    {
        var palette = new ResourceDictionary();
        Set(dark ? 0xFF000000 : 0xFFF2F2F7, "BgBrush", "ViewerMatteBrush");
        Set(dark ? 0xFF1C1C1E : 0xFFFFFFFF, "SurfaceBrush", "HeroCardBrush", "HeaderBarBrush",
            "FloatingSurfaceBrush", "FlyoutAcrylicBrush", "ComboBoxDropDownBackground", "ContentDialogBackground",
            "MenuFlyoutPresenterBackground", "ToolTipBackground");
        Set(dark ? 0x3D787880u : 0x1F787880u, "SurfaceElevatedBrush", "CardSecondaryBrush", "KeycapBgBrush",
            "NavSelectorTrayBrush", "ControlFillBrush", "DangerFillBrush", "ComboBoxBackground", "TextControlBackground",
            "ToggleSwitchFillOff");
        Set(dark ? 0xFF2C2C2E : 0xFFE5E5EA, "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");
        Set(dark ? 0x99545458 : 0x4A3C3C43, "HairlineBrush", "SurfaceBorderBrush", "ControlElevationBorderBrush",
            "KeycapBorderBrush", "ComboBoxBorderBrush", "WindowRimBorderBrush", "DangerBorderBrush", "ToggleSwitchStrokeOff");
        Set(dark ? 0xFFFFFFFF : 0xFF000000, "TextPrimaryBrush", "DefaultTextForegroundThemeBrush",
            "TextFillColorPrimaryBrush", "ComboBoxForeground", "ToolTipForeground", "MenuFlyoutItemForeground");
        Set(dark ? 0x99EBEBF5 : 0xBA3C3C43, "TextSecondaryBrush", "TextTertiaryBrush");
        Set(dark ? 0xFF0974DF : 0xFF0071EC, "AccentBrush", "AccentButtonBorderBrush", "ToggleSwitchFillOn");
        Set(0xFFFFFFFF, "AccentTextBrush", "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver",
            "ToggleSwitchKnobFillOnPressed");
        Set(dark ? 0xFF3F9EFF : 0xFF0062CE, "AccentIndicatorBrush", "ComboBoxItemForegroundSelected",
            "NavActivePillBorderBrush", "ComboBoxBorderBrushPointerOver");
        Set(dark ? 0xFF2C2C2E : 0xFFE5E5EA, "NavActivePillBrush", "ComboBoxItemBackgroundSelected");
        Set(dark ? 0x240A84FFu : 0x1A007AFFu, "AccentDimBrush");
        Set(dark ? 0xFFFF6961 : 0xFFB2241B, "RecBrush", "DangerTextBrush", "ErrorBrush");
        Set(dark ? 0xFFD1D1D6 : 0xFF3A3A3C, "SuccessBrush");
        return palette;

        void Set(uint argb, params string[] names)
        {
            foreach (string name in names)
                palette[name] = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        }
    }
}
