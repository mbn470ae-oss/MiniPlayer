using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The inside of the box: one linear base plus three soft colour blobs
class Skin
{
    public readonly LinearGradientBrush Base = new(Colors.Black, Colors.Black, 25);
    public readonly Border[] Layers = new Border[3];
    readonly RadialGradientBrush[] blobs = new RadialGradientBrush[3];
    static readonly Color Night = Color.FromRgb(11, 10, 15);

    public Skin()
    {
        Base.GradientStops.Insert(1, new GradientStop(Night, .5));
        for (int i = 0; i < 3; i++)
        {
            blobs[i] = new RadialGradientBrush();
            foreach (var at in new[] { 0, .35, .7, 1 }) blobs[i].GradientStops.Add(new GradientStop(Colors.Transparent, at));
            Layers[i] = new Border { Background = blobs[i], IsHitTestVisible = false };
        }
    }

    // mix a colour into the dark base, so white text stays readable
    static Color Tint(Color c, double t) => Color.FromRgb((byte)(Night.R + (c.R - Night.R) * t),
        (byte)(Night.G + (c.G - Night.G) * t), (byte)(Night.B + (c.B - Night.B) * t));

    bool Linear(string style) => style == "flow" || style == "wave";

    // style null = moving gradient off
    public void Paint(Color a, Color b, Color c, string style)
    {
        var s = Base.GradientStops;
        bool blobbed = style != null && !Linear(style);
        if (style == null) { s[0].Color = Tint(a, .22); s[1].Color = Tint(a, .11); s[2].Color = Night; }
        else if (blobbed) { s[0].Color = Tint(a, .2); s[1].Color = Tint(b, .17); s[2].Color = Tint(c, .2); }
        // neighbouring colours only, no dark stop, so they melt into each other
        else { s[0].Color = Tint(a, .48); s[1].Color = Tint(b, .42); s[2].Color = Tint(c, .48); }

        Base.SpreadMethod = GradientSpreadMethod.Pad;
        Base.StartPoint = new(0, 0); Base.EndPoint = new(.9, .42);
        var colors = new[] { b, c, a };
        for (int i = 0; i < 3; i++)
        {
            Layers[i].Visibility = blobbed && !(style == "orbit" && i == 2) ? Visibility.Visible : Visibility.Collapsed;
            Layers[i].Opacity = 1;
            var col = Tint(colors[i], .6);
            var stops = blobs[i].GradientStops;
            // gentle falloff, no visible edge
            byte[] alpha = { 235, 170, 60, 0 };
            for (int n = 0; n < 4; n++) stops[n].Color = Color.FromArgb(alpha[n], col.R, col.G, col.B);
        }
    }

    public void Move(string style, double t, CornerRadius corner)
    {
        if (style == "flow")
        {
            double dx = .6 * Math.Cos(t * .9), dy = .6 * Math.Sin(t * .9);
            Base.StartPoint = new(.5 - dx, .5 - dy); Base.EndPoint = new(.5 + dx, .5 + dy);
            return;
        }
        if (style == "wave")
        {
            // mirrored repeat: shifting by two lengths lands on the same picture, so it loops without a jump
            double u = t * .35 % 2;
            Base.SpreadMethod = GradientSpreadMethod.Reflect;
            Base.StartPoint = new(u * .7, u * .35); Base.EndPoint = new((u + 1) * .7, (u + 1) * .35);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            Layers[i].CornerRadius = corner;
            double x, y, rx = .55, ry = 1.1;
            if (style == "orbit")
            {
                x = .5 + .38 * Math.Cos(t * 1.1 + i * Math.PI); y = .5 + .55 * Math.Sin(t * 1.1 + i * Math.PI);
                rx = .42; ry = .95;
            }
            else if (style == "pulse")
            {
                double p = (t * .4 + i / 3.0) % 1;
                x = .15; y = .5; rx = .1 + p * 1.1; ry = .3 + p * 2.4;
                Layers[i].Opacity = Math.Sin(p * Math.PI);
            }
            else if (style == "lava")
            {
                x = .2 + .3 * i + .08 * Math.Sin(t * .7 + i); y = .5 + .65 * Math.Sin(t * (.6 + .2 * i) + i * 2);
                rx = .3; ry = .85;
            }
            else // aurora
            {
                x = .5 + .45 * Math.Sin(t * (.5 + .17 * i) + i * 2.1); y = .5 + .5 * Math.Cos(t * (.4 + .13 * i) + i);
            }
            blobs[i].Center = blobs[i].GradientOrigin = new(x, y);
            blobs[i].RadiusX = rx; blobs[i].RadiusY = ry;
        }
    }
}
