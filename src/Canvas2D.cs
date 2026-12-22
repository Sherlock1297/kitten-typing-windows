using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace KittenTyping;

// The few HTML canvas calls cat.js uses, on top of WPF, so Cat.cs can stay a
// line-by-line port. Points are transformed as they are added, like in a canvas.
// A path is always one figure: nothing here needs more.
sealed class Canvas2D
{
    struct State
    {
        public Matrix M;
        public double Alpha, LineWidth;
        public string Fill, Stroke;
        public bool RoundCap, RoundJoin;
        public int Clips;
    }

    readonly DrawingContext dc;
    readonly Stack<State> stack = new();
    readonly List<(char Op, Point A, Point B, Point C)> path = new();
    State s = new() { M = Matrix.Identity, Alpha = 1, LineWidth = 1, Fill = "#000000", Stroke = "#000000" };
    bool closed;
    Point current;                       // in untransformed coordinates
    StreamGeometry? built;
    static readonly Dictionary<string, Color> colors = new();
    static readonly Typeface bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public Canvas2D(DrawingContext dc) => this.dc = dc;

    public double Alpha { get => s.Alpha; set => s.Alpha = value; }
    public double LineWidth { set => s.LineWidth = value; }
    public string Fill { set => s.Fill = value; }
    public string Stroke { set => s.Stroke = value; }
    public bool RoundCap { set => s.RoundCap = value; }
    public bool RoundJoin { set => s.RoundJoin = value; }

    public void Save() { stack.Push(s); s.Clips = 0; }
    public void Restore()
    {
        for (int i = 0; i < s.Clips; i++) dc.Pop();
        s = stack.Pop();
    }
    public void Translate(double x, double y) => s.M.TranslatePrepend(x, y);
    public void Rotate(double rad) => s.M.RotatePrepend(rad * 180 / Math.PI);
    public void Scale(double x, double y) => s.M.ScalePrepend(x, y);

    Point T(double x, double y) => s.M.Transform(new Point(x, y));

    public void Begin() { path.Clear(); closed = false; built = null; }
    public void MoveTo(double x, double y) { path.Add(('M', T(x, y), default, default)); current = new(x, y); built = null; }
    public void LineTo(double x, double y) { path.Add(('L', T(x, y), default, default)); current = new(x, y); built = null; }
    public void Bezier(double ax, double ay, double bx, double by, double x, double y)
    {
        path.Add(('C', T(ax, ay), T(bx, by), T(x, y))); current = new(x, y); built = null;
    }
    public void Quad(double ax, double ay, double x, double y) =>
        Bezier(current.X + (ax - current.X) * 2 / 3, current.Y + (ay - current.Y) * 2 / 3, x + (ax - x) * 2 / 3, y + (ay - y) * 2 / 3, x, y);
    public void Close() { closed = true; built = null; }

    // An arc as quarter-turn (or shorter) curves, joined to whatever came before.
    public void Arc(double cx, double cy, double r, double from, double to)
    {
        double sx = cx + r * Math.Cos(from), sy = cy + r * Math.Sin(from);
        if (path.Count == 0) MoveTo(sx, sy); else LineTo(sx, sy);
        int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(to - from) / (Math.PI / 2) - 1e-9));
        double step = (to - from) / n, k = 4.0 / 3 * Math.Tan(step / 4) * r;
        for (int i = 0; i < n; i++)
        {
            double a = from + step * i, b = a + step;
            Bezier(cx + r * Math.Cos(a) - k * Math.Sin(a), cy + r * Math.Sin(a) + k * Math.Cos(a),
                   cx + r * Math.Cos(b) + k * Math.Sin(b), cy + r * Math.Sin(b) - k * Math.Cos(b),
                   cx + r * Math.Cos(b), cy + r * Math.Sin(b));
        }
    }

    StreamGeometry Geometry()
    {
        if (built != null) return built;
        built = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var g = built.Open())
            foreach (var p in path)
            {
                if (p.Op == 'M') g.BeginFigure(p.A, true, closed);
                else if (p.Op == 'L') g.LineTo(p.A, true, true);
                else g.BezierTo(p.A, p.B, p.C, true, true);
            }
        built.Freeze();
        return built;
    }

    SolidColorBrush Brush(string color)
    {
        if (!colors.TryGetValue(color, out var c)) colors[color] = c = (Color)ColorConverter.ConvertFromString(color);
        c.A = (byte)Math.Round(c.A * Math.Clamp(s.Alpha, 0, 1));
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public void DoFill() => dc.DrawGeometry(Brush(s.Fill), null, Geometry());
    public void DoStroke()
    {
        var cap = s.RoundCap ? PenLineCap.Round : PenLineCap.Flat;
        var pen = new Pen(Brush(s.Stroke), s.LineWidth) { StartLineCap = cap, EndLineCap = cap, LineJoin = s.RoundJoin ? PenLineJoin.Round : PenLineJoin.Miter };
        pen.Freeze();
        dc.DrawGeometry(null, pen, Geometry());
    }
    public void Clip() { dc.PushClip(Geometry()); s.Clips++; }

    public void Text(string text, double x, double y, double size, bool centered)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, size, Brush(s.Fill), 1);
        dc.PushTransform(new MatrixTransform(s.M));
        dc.DrawText(ft, centered ? new Point(x - ft.Width / 2, y - ft.Height / 2) : new Point(x, y - ft.Baseline));
        dc.Pop();
    }
}
