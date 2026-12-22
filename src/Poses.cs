using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KittenTyping;

// For working on the cat: --poses out.png draws every pose and coat, --icon out.ico the program's icon.
static class Poses
{
    static byte[] Png(int w, int h, Action<DrawingContext> draw)
    {
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen()) draw(dc);
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(b));
        using var m = new MemoryStream();
        enc.Save(m);
        return m.ToArray();
    }

    static Cat Run(Action<Cat, double, Func<double, bool>> script, double seconds)
    {
        var cat = new Cat(0);
        double before = -1;
        for (double t = 0; t < seconds; t += 1.0 / 60) { script(cat, t, at => before < at && t >= at); cat.Tick(t, default); before = t; }
        return cat;
    }

    public static void Sheet(string path)
    {
        (string, string, Look, Action<Cat, double, Func<double, bool>>, double)[] poses =
        [
            ("sit", "black", new(), (_, _, _) => { }, 1),
            ("type A", "black", new(), (c, t, at) => { if (at(.5)) c.Press(38, t); }, .58),
            ("type L", "black", new(), (c, t, at) => { if (at(.2)) c.Press(38, t); if (at(.5)) c.Press(46, t); }, .58),
            ("mouse L", "black", new(), (c, t, at) => { if (at(0)) c.Move(5, 5, t); if (at(.4)) { c.Move(90, 40, t); c.Click(false, t); } }, .56),
            ("mouse R", "black", new(), (c, t, at) => { if (at(0)) c.Move(5, 5, t); if (at(.4)) { c.Move(90, 40, t); c.Click(true, t); } }, .56),
            ("festive", "tuxedo", new() { Festive = true, Caps = Looks.Keycaps["festive"] }, (c, t, at) => { if (at(.8)) c.Press(65, t); }, .87),
            ("festive, music", "cow", new() { Festive = true, Snow = false, Caps = Looks.Keycaps["festive"] }, (c, _, _) => c.Playing = true, 1.5),
            ("asleep", "black", new(), (c, t, at) => { if (at(0)) c.FallAsleep(t); }, 2),
            ("petted", "orange", new(), (c, t, _) => c.Pet(t), 1.3),
            ("held", "black", new(), (c, t, at) => { if (at(.1)) c.Grab(t); if (t is > .2 and < .5) c.Drag(14, -6, t); }, .7),
            ("yarn", "black", new(), (c, t, at) => { if (at(0)) c.PlayYarn(t); }, 1.35),
            ("headphones", "black", new(), (c, _, _) => c.Playing = true, 1.5),
            ("outline, mint", "black", new() { Outline = true, Caps = Looks.Keycaps["mint"] }, (_, _, _) => { }, 1),
            ("swap", "tuxedo", new(), (c, t, at) => { if (at(.1)) c.Swap(Looks.Coats["calico"], t); }, 1),
            ("kneading", "grey", new(), (c, t, _) => { if (t < 1) c.Pet(t); }, 2.3),
        ];
        int n = poses.Length + Looks.Coats.Count, columns = 7;
        File.WriteAllBytes(path, Png(columns * 260, (n + columns - 1) / columns * 330, dc =>
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x4a, 0x2a, 0x26)), null, new Rect(0, 0, 9999, 9999));
            int i = 0;
            foreach (var (name, coat, look, script, seconds) in poses) Cell(name, coat, look, Run(script, seconds));
            foreach (var name in Looks.Coats.Keys) Cell(name, name, new(), Run((_, _, _) => { }, 1));

            void Cell(string name, string coat, Look look, Cat cat)
            {
                var cell = new Rect(i % columns * 260, i / columns * 330, 260, 330);
                i++;
                dc.PushClip(new RectangleGeometry(cell));
                dc.PushTransform(new MatrixTransform(.7, 0, 0, .7, cell.X, cell.Y));
                if (name is "petted" or "festive, music") Backdrop.Draw(dc, 3);
                dc.PushTransform(new TranslateTransform(cat.DeskX, cat.DeskY));
                Cat.DrawDesk(new Canvas2D(dc), look.Caps, name == "type L");
                dc.Pop();
                cat.Draw(new Canvas2D(dc), Looks.Coats[coat], look);
                dc.DrawText(new FormattedText(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 20, Brushes.White, 1), new Point(8, 4));
                dc.Pop(); dc.Pop();
            }
        }));
    }

    public static void Icon(string path)
    {
        int[] sizes = [16, 20, 24, 32, 48, 256];
        var cat = Run((_, _, _) => { }, 1);
        using var w = new BinaryWriter(File.Create(path));
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        var images = Array.ConvertAll(sizes, size => Png(size, size, dc =>
        {
            // Just the head: the box from (106, 72) to (254, 220).
            double k = size / 148.0;
            dc.PushClip(new EllipseGeometry(new Point(size / 2.0, size / 2.0), size * .72, size * .5));
            dc.PushTransform(new MatrixTransform(k, 0, 0, k, -106 * k, -72 * k));
            cat.Draw(new Canvas2D(dc), Looks.Coats["orange"], new Look());
        }));
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);
            w.Write(images[i].Length); w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) w.Write(image);
    }
}
