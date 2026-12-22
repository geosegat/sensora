using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace MonitorSensores;

/// <summary>
/// Text with an outline around the letters, so the widget can be read over any background, white
/// included. Font and size come from the parent, as in a TextBlock; without an Outline it is plain text.
/// </summary>
public sealed class OutlinedText : FrameworkElement
{
    /// <summary>Outline pen for each unit of font size; half of it falls under the letters.</summary>
    private const double PenScale = 0.17;

    /// <summary>Break long text into lines instead of cutting it with "…".</summary>
    public bool Wrap { get; set; }

    private static DependencyProperty Register(string name, Type type, object? initial, FrameworkPropertyMetadataOptions affects) =>
        DependencyProperty.Register(name, type, typeof(OutlinedText), new FrameworkPropertyMetadata(initial, affects));

    public static readonly DependencyProperty TextProperty = Register(nameof(Text), typeof(string), "",
        FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender);
    public static readonly DependencyProperty FillProperty = Register(nameof(Fill), typeof(Brush), Brushes.White,
        FrameworkPropertyMetadataOptions.AffectsRender);
    public static readonly DependencyProperty OutlineProperty = Register(nameof(Outline), typeof(Brush), null,
        FrameworkPropertyMetadataOptions.AffectsRender);

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Outline { get => (Brush?)GetValue(OutlineProperty); set => SetValue(OutlineProperty, value); }

    private FormattedText Format(double maxWidth)
    {
        var face = new Typeface(TextElement.GetFontFamily(this), TextElement.GetFontStyle(this),
            TextElement.GetFontWeight(this), TextElement.GetFontStretch(this));
        var text = new FormattedText(Text ?? "", L.Culture, FlowDirection.LeftToRight, face, TextElement.GetFontSize(this),
            Fill, VisualTreeHelper.GetDpi(this).PixelsPerDip) { Trimming = TextTrimming.CharacterEllipsis };
        if (!Wrap) text.MaxLineCount = 1;
        if (maxWidth > 0 && !double.IsInfinity(maxWidth)) text.MaxTextWidth = maxWidth;
        return text;
    }

    protected override Size MeasureOverride(Size available)
    {
        FormattedText text = Format(available.Width);
        return new Size(Math.Min(Math.Ceiling(text.Width), available.Width), text.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        FormattedText text = Format(ActualWidth);
        if (Outline is Brush outline)
        {
            var pen = new Pen(outline, TextElement.GetFontSize(this) * PenScale) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            dc.DrawGeometry(null, pen, text.BuildGeometry(default));
        }
        dc.DrawText(text, default);
    }
}
