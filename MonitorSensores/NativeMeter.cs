using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>
/// The meter, copied pixel for pixel from Task Manager's tray icon. Fill is Task Manager's blue
/// when normal, yellow when warm and red when hot.
/// Bindings: [0] Fraction (0–1), [1] Level.
/// </summary>
public sealed class NativeMeterConverter : IMultiValueConverter
{
    // Read off the live Task Manager tray icon at 100 %: 12 px wide, 13 px tall,
    // 10 × 11 dotted grid inside a sunken edge, filled from the bottom with a solid bar.
    private const int Width = 12, Height = 13;
    private const int InnerRows = Height - 2;

    private static readonly Dictionary<(int Rows, HeatLevel Level), ImageSource> Cache = new();

    /// <summary>Device pixels per icon pixel, so the icon stays crisp (whole pixels) at any display scale.</summary>
    public static int PixelScale { get; } = Math.Max(1, (int)Math.Round(GetDpiForSystem() / 96.0));

    private static double Dip(int px) => px * PixelScale * 96.0 / GetDpiForSystem();

    /// <summary>Size in WPF units that maps the image 1:1 onto device pixels.</summary>
    public static double DisplayWidth { get; } = Dip(Width);
    public static double DisplayHeight { get; } = Dip(Height);

    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        double fraction = values.Length > 0 && values[0] is double f ? f : 0;
        HeatLevel level = values.Length > 1 && values[1] is HeatLevel l ? l : HeatLevel.Ok;
        int rows = fraction <= 0 ? 0 : Math.Max(1, (int)Math.Round(Math.Clamp(fraction, 0, 1) * InnerRows));

        lock (Cache)
        {
            if (!Cache.TryGetValue((rows, level), out var image))
                Cache[(rows, level)] = image = Render(rows, level);
            return image;
        }
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static ImageSource Render(int filledRows, HeatLevel level)
    {
        const uint dark = 0xFF858586, light = 0xFFDCDCDC;
        // Normal is Speccy's green: lime bar, dark-green dotted grid above it. Warm/hot keep a grey grid.
        (uint grid, uint hole) = level is HeatLevel.Warm or HeatLevel.Hot ? (0xFF37393Du, 0xFF101319u) : (0xFF007700u, 0xFF003801u);
        uint fill = level switch
        {
            HeatLevel.Hot => 0xFFE5484Du,
            HeatLevel.Warm => 0xFFF2B33Du,
            _ => 0xFF00FF00u,
        };

        var icon = new uint[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                uint c;
                if (x == 0 || (y == 0 && x < Width - 1)) c = dark;          // left and top edge
                else if (x == Width - 1 || y == Height - 1) c = light;       // right and bottom edge
                else if (y >= Height - 1 - filledRows) c = fill;             // solid bar from the bottom
                else c = (y - 1) % 2 == 0 && (x - 1) % 2 == 0 ? hole : grid; // dotted grid
                icon[y * Width + x] = c;
            }

        int k = PixelScale, w = Width * k, h = Height * k;
        var pixels = new uint[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                pixels[y * w + x] = icon[(y / k) * Width + x / k];

        var bitmap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        bitmap.Freeze();
        return bitmap;
    }
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
}
