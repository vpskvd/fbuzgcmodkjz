using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace InstantReplay;

public static class OpticalText
{
    public static readonly DependencyProperty IsCenteredProperty = DependencyProperty.RegisterAttached(
        "IsCentered", typeof(bool), typeof(OpticalText), new PropertyMetadata(false, OnCenteringChanged));

    public static bool GetIsCentered(DependencyObject target) => (bool)target.GetValue(IsCenteredProperty);
    public static void SetIsCentered(DependencyObject target, bool value) => target.SetValue(IsCenteredProperty, value);

    private static void OnCenteringChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is not TextBlock label || args.NewValue is not true) return;
        label.Loaded += static (sender, _) => Center((TextBlock)sender);
        label.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnMetricsChanged);
        label.RegisterPropertyChangedCallback(TextBlock.FontFamilyProperty, OnMetricsChanged);
        label.RegisterPropertyChangedCallback(TextBlock.FontSizeProperty, OnMetricsChanged);
        label.RegisterPropertyChangedCallback(TextBlock.FontWeightProperty, OnMetricsChanged);
        label.RegisterPropertyChangedCallback(TextBlock.FontStyleProperty, OnMetricsChanged);
        label.RegisterPropertyChangedCallback(TextBlock.FontStretchProperty, OnMetricsChanged);
        if (label.IsLoaded) Center(label);
    }

    private static void OnMetricsChanged(DependencyObject sender, DependencyProperty property)
    {
        if (sender is TextBlock { IsLoaded: true } label) Center(label);
    }

    private static void Center(TextBlock label)
    {
        if (!GetIsCentered(label)) return;

        // XAML centers the advance width and line height. Adjust by the actual glyph bounds.
        var (x, y) = MeasureInkOffset(label);
        if (label.RenderTransform is not TranslateTransform offset)
            label.RenderTransform = offset = new TranslateTransform();
        offset.X = x;
        offset.Y = y;
    }

    private static readonly Lazy<nint> Factory = new(() =>
    {
        var iid = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"); // IDWriteFactory
        return DWriteCreateFactory(0, in iid, out nint factory) >= 0 ? factory : 0;
    });

    [DllImport("dwrite.dll")]
    private static extern int DWriteCreateFactory(int type, in Guid iid, out nint factory);

    [StructLayout(LayoutKind.Sequential)]
    private struct TextMetrics
    {
        public float Left, Top, Width, WidthIncludingTrailingWhitespace, Height, LayoutWidth, LayoutHeight;
        public uint MaxBidiReorderingDepth, LineCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OverhangMetrics
    {
        public float Left, Top, Right, Bottom;
    }

    private static unsafe (double X, double Y) MeasureInkOffset(TextBlock label)
    {
        string text = label.Text;
        if (string.IsNullOrWhiteSpace(text) || Factory.Value == 0) return default;

        string family = label.FontFamily.Source;
        string locale = CultureInfo.CurrentUICulture.Name;
        if (locale.Length == 0) locale = "en-US";
        nint factory = Factory.Value;
        nint format = 0;
        nint layout = 0;
        try
        {
            // These are the IDWriteFactory and IDWriteTextLayout methods in the Windows SDK's dwrite.h.
            const int createTextFormatSlot = 15, createTextLayoutSlot = 18;
            const int getMetricsSlot = 60, getOverhangMetricsSlot = 61;
            var factoryMethods = *(nint**)factory;
            var createFormat = (delegate* unmanaged[Stdcall]<nint, char*, nint, int, int, int, float, char*, nint*, int>)factoryMethods[createTextFormatSlot];
            fixed (char* familyName = family, localeName = locale)
            {
                if (createFormat(factory, familyName, 0, label.FontWeight.Weight, (int)label.FontStyle,
                        (int)label.FontStretch, (float)label.FontSize, localeName, &format) < 0) return default;
            }

            var createLayout = (delegate* unmanaged[Stdcall]<nint, char*, uint, nint, float, float, nint*, int>)factoryMethods[createTextLayoutSlot];
            fixed (char* contents = text)
            {
                if (createLayout(factory, contents, (uint)text.Length, format, 2048, 128, &layout) < 0) return default;
            }

            var layoutMethods = *(nint**)layout;
            var getMetrics = (delegate* unmanaged[Stdcall]<nint, TextMetrics*, int>)layoutMethods[getMetricsSlot];
            var getOverhang = (delegate* unmanaged[Stdcall]<nint, OverhangMetrics*, int>)layoutMethods[getOverhangMetricsSlot];
            TextMetrics metrics;
            OverhangMetrics ink;
            if (getMetrics(layout, &metrics) < 0 || metrics.LineCount != 1 || getOverhang(layout, &ink) < 0)
                return default;

            return ((metrics.Width - metrics.LayoutWidth + ink.Left - ink.Right) / 2,
                (metrics.Height - metrics.LayoutHeight + ink.Top - ink.Bottom) / 2);
        }
        finally
        {
            if (layout != 0) Marshal.Release(layout);
            if (format != 0) Marshal.Release(format);
        }
    }
}
