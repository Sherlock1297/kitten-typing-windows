using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace KittenTyping;

// Every coat at once, so any of them is one click away. Closes on a click
// elsewhere or Esc.
sealed class CoatPicker : Window
{
    const double Tile = 72, Gap = 6, Inset = 10;
    static readonly Size size = new(4 * Tile + 3 * Gap + 2 * Inset, 4 * Tile * 1.2 + 3 * Gap + 2 * Inset);
    bool closing;

    // cat: where the cat is, in real pixels.
    public CoatPicker(string current, Rect cat, Action<string> picked)
    {
        Title = "Kitten coats";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        ShowInTaskbar = false;
        Topmost = true;
        Width = size.Width;
        Height = size.Height;

        var tiles = new WrapPanel { Margin = new Thickness(Inset, Inset, Inset - Gap, Inset - Gap) };
        foreach (var name in Looks.Coats.Keys) tiles.Children.Add(MakeTile(name, name == current, () => { Dismiss(); picked(name); }));
        // Tiles carry their gap on the right and below, so the panel is one gap wider than what shows.
        Content = new Border { CornerRadius = new CornerRadius(10), Background = Paint("#2b303b"), Child = tiles };

        SourceInitialized += (_, _) =>
        {
            var middle = new Point(cat.X + cat.Width / 2, cat.Y + cat.Height / 2);
            var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)middle.X, (int)middle.Y)).WorkingArea;
            double dpi = Native.ScaleAt((int)middle.X, (int)middle.Y), w = size.Width * dpi, h = size.Height * dpi;
            // Above the cat; beside it when there is no room.
            double x = middle.X - w / 2, y = cat.Top - h;
            if (y < area.Top) { x = cat.Left - w >= area.Left ? cat.Left - w : cat.Right; y = middle.Y - h / 2; }
            Native.MoveTo(new WindowInteropHelper(this).Handle, Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - w)), Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - h)));
        };
        Loaded += (_, _) => Activate();
        Deactivated += (_, _) => Dismiss();
        KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Dismiss(); };
    }

    public void Dismiss()
    {
        if (closing) return;
        closing = true;
        Close();
    }

    static SolidColorBrush Paint(string color) => new((Color)ColorConverter.ConvertFromString(color));

    static Border MakeTile(string name, bool current, Action pick)
    {
        // Neither black nor white: both kinds of cat have to show on it.
        Brush rest = Paint("#69758a"), over = Paint("#8d99ab");
        var stage = new Stage(dc =>
        {
            double zoom = Tile / 290;
            dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom, -52 * zoom, -52 * zoom));
            Cat.DrawSitting(new Canvas2D(dc), Looks.Coats[name]);
            dc.Pop();
        });
        var frame = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(current ? 3 : 0), BorderBrush = Paint("#f0ab51") };
        var both = new Grid();
        both.Children.Add(stage);
        both.Children.Add(frame);
        var tile = new Border { Width = Tile, Height = Tile * 1.2, Margin = new Thickness(0, 0, Gap, Gap), CornerRadius = new CornerRadius(6), Background = rest, Child = both, Cursor = Cursors.Hand };
        tile.MouseEnter += (_, _) => tile.Background = over;
        tile.MouseLeave += (_, _) => tile.Background = rest;
        tile.MouseLeftButtonUp += (_, _) => pick();
        return tile;
    }
}
