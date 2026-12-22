using System;
using System.Windows;
using System.Windows.Media;

namespace KittenTyping;

// The New Year scene behind the cat, in the same 370 by 460 box. The scenery is
// drawn once; only the snow and the lights move.
static class Backdrop
{
    static readonly Rect card = new(2, 8, 366, 450);
    static readonly Geometry frame = Frozen(new RectangleGeometry(card, 26, 26));
    static readonly string[] bulbs = ["#ff5d5d", "#ffd35c", "#5fd68a", "#6db8ff", "#ff8fd0"];
    static readonly (double X, double Y)[] treeLights = [(58, 188), (42, 226), (76, 238), (30, 276), (62, 286), (90, 294), (22, 330), (52, 338), (84, 346)];
    static readonly Drawing scenery = Scenery();

    static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    static Color Rgb(string s) => (Color)ColorConverter.ConvertFromString(s);

    static void Dot(Canvas2D c, double x, double y, double r, string color, double ry = 0)
    {
        c.Save(); c.Translate(x, y); c.Scale(1, ry == 0 ? 1 : ry / r);
        c.Begin(); c.Arc(0, 0, r, 0, Math.PI * 2); c.Close(); c.Restore();
        c.Fill = color; c.DoFill();
    }

    static void Tree(Canvas2D c, double x, double ground, double k, string dark, string light)
    {
        c.Save(); c.Translate(x, ground); c.Scale(k, k);
        c.Begin(); c.MoveTo(-8, -26); c.LineTo(8, -26); c.LineTo(9, 4); c.LineTo(-9, 4); c.Close(); c.Fill = "#6b4630"; c.DoFill();
        for (int i = 0; i < 4; i++)
        {
            double w = 62 - i * 12, y = -20 - i * 42;
            c.Begin(); c.MoveTo(0, y - 72); c.Quad(w * 0.35, y - 24, w, y); c.Quad(0, y + 13, -w, y); c.Quad(-w * 0.35, y - 24, 0, y - 72); c.Close();
            c.Fill = i % 2 == 0 ? dark : light; c.DoFill();
            c.Begin(); c.MoveTo(-w, y); c.Quad(0, y + 13, w, y); c.Quad(0, y + 5, -w, y); c.Close(); c.Fill = "#eef6ff"; c.DoFill();   // snow on the branches
        }
        c.Restore();
    }

    static Drawing Scenery()
    {
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.PushClip(frame);
            dc.DrawRectangle(Frozen(new LinearGradientBrush(Rgb("#24457f"), Rgb("#a9cbec"), 90)), null, card);
            var c = new Canvas2D(dc);
            Dot(c, 306, 88, 34, "#22fff3c4"); Dot(c, 306, 88, 23, "#fff3c4");
            foreach (var (x, y, r) in new[] { (30.0, 78.0, 1.4), (72, 104, 1), (118, 70, 1.6), (176, 62, 1), (236, 72, 1.5), (262, 116, 1), (346, 134, 1.4), (22, 132, 1), (340, 58, 1) })
                Dot(c, x, y, r, "#ffffff");
            c.Begin(); c.MoveTo(0, 336); c.Quad(90, 282, 190, 326); c.Quad(290, 286, 370, 322); c.LineTo(370, 470); c.LineTo(0, 470); c.Close(); c.Fill = "#cfe2f6"; c.DoFill();
            Tree(c, 334, 352, .56, "#3f7f72", "#4b8f80");
            Tree(c, 292, 338, .36, "#5b9488", "#67a294");
            c.Begin(); c.MoveTo(0, 372); c.Quad(110, 338, 220, 362); c.Quad(300, 378, 370, 350); c.LineTo(370, 470); c.LineTo(0, 470); c.Close(); c.Fill = "#f3f8ff"; c.DoFill();
            Tree(c, 56, 372, 1, "#1f6b4a", "#267a55");
            c.Begin();
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5, r = i % 2 == 0 ? 13 : 5.5, x = 56 + r * Math.Cos(a), y = 154 + r * Math.Sin(a);
                if (i == 0) c.MoveTo(x, y); else c.LineTo(x, y);
            }
            c.Close(); c.Fill = "#ffd35c"; c.DoFill();
            // the garland's wire
            c.Begin(); c.MoveTo(0, 22);
            for (int i = 0; i < 3; i++) c.Quad(62 + i * 124, 62, 124 + i * 124, 22);
            c.Stroke = "#1d3a33"; c.LineWidth = 2; c.DoStroke();
            dc.Pop();
        }
        return Frozen(g);
    }

    static double Glow(int i, double t) => 0.55 + 0.45 * Math.Sin(t * 2.2 + i * 2.1);

    static double Hash(int i, int salt) { double v = Math.Sin(i * 127.1 + salt * 311.7) * 43758.5453; return v - Math.Floor(v); }

    public static void Draw(DrawingContext dc, double t)
    {
        dc.DrawDrawing(scenery);
        dc.PushClip(frame);
        var c = new Canvas2D(dc);
        for (int i = 0; i < 15; i++)
        {
            double u = (i % 5 + 0.5) / 5, x = (i / 5 + u) * 124, y = 22 + 80 * u * (1 - u) + 6;
            Light(x, y, 4.5, i);
        }
        for (int i = 0; i < treeLights.Length; i++) Light(treeLights[i].X, treeLights[i].Y, 4, i + 1);
        for (int i = 0; i < 42; i++)
        {
            double r = 1.2 + 2 * Hash(i, 1), fall = 14 + r * 9, y = 8 + (Hash(i, 2) * 460 + t * fall) % 460;
            double x = (Hash(i, 3) * 370 + 10 * Math.Sin(t * 0.7 + i) + 370) % 370;
            c.Alpha = 0.9; Dot(c, x, y, r, "#ffffff");
        }
        dc.Pop();

        void Light(double x, double y, double r, int i)
        {
            double glow = Glow(i, t);
            c.Alpha = 0.35 * glow; Dot(c, x, y, r * 2.2, bulbs[i % bulbs.Length]);
            c.Alpha = 0.6 + 0.4 * glow; Dot(c, x, y, r, bulbs[i % bulbs.Length], r * 1.2);
            c.Alpha = 1;
        }
    }
}
