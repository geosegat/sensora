using System.Windows;
using System.Windows.Media.Animation;

namespace MonitorSensores;

/// <summary>
/// Opening screen shown on its own while the sensors start. The S fills like a thermometer, from the
/// bottom up, empties and fills again until loading is done; then it fades out and only then the main window opens.
/// </summary>
public partial class SplashWindow : Window
{
    private const double Size = 256;

    public SplashWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var appear = TimeSpan.FromMilliseconds(220);
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, appear));
            Zoom.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(1, appear) { EasingFunction = new CubicEase() });
            Zoom.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(1, appear) { EasingFunction = new CubicEase() });
            StartFilling();
        };
    }

    /// <summary>Fill bottom → top, hold, drain, again.</summary>
    private void StartFilling()
    {
        var cycle = TimeSpan.FromSeconds(2.4);
        var fill = new RectAnimationUsingKeyFrames { Duration = cycle, RepeatBehavior = RepeatBehavior.Forever };
        fill.KeyFrames.Add(new DiscreteRectKeyFrame(Top(0), KeyTime.FromPercent(0)));
        fill.KeyFrames.Add(new EasingRectKeyFrame(Top(1), KeyTime.FromPercent(0.7), new SineEase { EasingMode = EasingMode.EaseInOut }));
        fill.KeyFrames.Add(new LinearRectKeyFrame(Top(1), KeyTime.FromPercent(0.85)));
        fill.KeyFrames.Add(new EasingRectKeyFrame(Top(0), KeyTime.FromPercent(1), new SineEase { EasingMode = EasingMode.EaseIn }));
        Level.BeginAnimation(System.Windows.Media.RectangleGeometry.RectProperty, fill);
    }

    /// <summary>Clip rectangle that shows the S up to the given fraction of its height.</summary>
    private static Rect Top(double fraction) => new(0, Size * (1 - fraction), Size, Size);

    /// <summary>Fades the opening screen out quickly and closes it; always finishes, even if the animation doesn't.</summary>
    public async Task FinishAsync()
    {
        Topmost = false;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        Root.BeginAnimation(OpacityProperty, fade);
        await Task.Delay(160);
        Close();
    }
}
