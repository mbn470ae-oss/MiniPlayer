using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Four colours for the box: taken from the cover (greys and white included), or picked by the colour wheel
static class Palette
{
    public static Color[] FromCover(BitmapSource src)
    {
        var small = new FormatConvertedBitmap(new TransformedBitmap(src, new ScaleTransform(24.0 / src.PixelWidth, 24.0 / src.PixelHeight)), PixelFormats.Bgra32, null, 0);
        var px = new byte[small.PixelWidth * small.PixelHeight * 4];
        small.CopyPixels(px, small.PixelWidth * 4, 0);
        var count = new int[64];
        var sum = new double[64, 3];
        for (int i = 0; i < px.Length; i += 4)
        {
            int key = (px[i + 2] >> 6) * 16 + (px[i + 1] >> 6) * 4 + (px[i] >> 6);
            count[key]++;
            for (int j = 0; j < 3; j++) sum[key, j] += px[i + 2 - j];
        }
        var ranked = Enumerable.Range(0, 64).Where(i => count[i] >= 8)
            .Select(i => Color.FromRgb((byte)(sum[i, 0] / count[i]), (byte)(sum[i, 1] / count[i]), (byte)(sum[i, 2] / count[i])) is var c
                ? (c, weight: count[i] * (1 + 2 * Saturation(c)) * (Max(c) < 45 ? .1 : 1)) : default)
            .OrderByDescending(x => x.weight);
        var picked = new List<Color>();
        foreach (var (c, _) in ranked)
            if (picked.Count < 4 && picked.All(p => Distance(p, Lift(c)) > 60)) picked.Add(Lift(c));
        return Finish(picked);
    }

    // no cover: one smooth black-and-white gradient, from light to dark
    public static Color[] Mono() => new[] { Color.FromRgb(232, 232, 236), Color.FromRgb(165, 165, 172), Color.FromRgb(104, 104, 112), Color.FromRgb(52, 52, 60) };

    static Color[] Finish(List<Color> list)
    {
        if (list.Count == 0) list.Add(Colors.Gainsboro);
        if (list.Count == 1)
        {
            // one colour only: a grey cover gets light and dark greys, a colourful one its wheel opposite
            var a = list[0];
            list.Add(Saturation(a) < .2 ? Color.FromRgb((byte)(a.R / 2), (byte)(a.G / 2), (byte)(a.B / 2)) : Player.Hsv(Hue(a) + 150));
        }
        return Enumerable.Range(0, 4).Select(i => list[i % list.Count]).ToArray();
    }

    static int Max(Color c) => Math.Max(c.R, Math.Max(c.G, c.B));
    static double Saturation(Color c) => Max(c) == 0 ? 0 : (Max(c) - Math.Min(c.R, Math.Min(c.G, c.B))) / (double)Max(c);
    static double Distance(Color a, Color b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
    static Color Lift(Color c)
    {
        int m = Max(c);
        if (m >= 150) return c;
        if (m < 20) return Color.FromRgb(120, 120, 125);
        double k = 150.0 / m;
        return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
    }
    static double Hue(Color c)
    {
        double max = Max(c), d = max - Math.Min(c.R, Math.Min(c.G, c.B));
        if (d == 0) return 0;
        double h = max == c.R ? (c.G - c.B) / d : max == c.G ? (c.B - c.R) / d + 2 : (c.R - c.G) / d + 4;
        return (h * 60 + 360) % 360;
    }

    public static Color Blend(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
