using System;
using System.Collections.Generic;
using System.Windows;

namespace KittenTyping;

sealed class Key
{
    public int Code;
    public string Label = "";
    public double X, Y;
    public bool Front, Mod, Accent, Left;
    public Point[] Quad = [];
}

sealed class Spring(double rest, double stiffness, double damping)
{
    public readonly double K = stiffness, D = damping;
    public double X = rest, V, To = rest;
}

// The cat: springs, poses and drawing. Ported from plugin/cat.js of
// https://github.com/xelland042/kitten-typing (MIT, see LICENSE).
sealed class Cat
{
    public const double W = 370, H = 460;   // the box everything is drawn in
    const double B = 382;                   // where the cat sits: the keyboard's top edge
    const double MouseX = 41, MouseY = 401;
    const double Typing = 1.5, Mousing = 1.2, Petting = 0.9, Kneading = 2.6, Sleep = 60, Yarn = 3.9, SwapTime = 1.7;
    const double Push = 150;                // how far apart two cats stand when one shoves the other off
    const double Never = -99;

    // ------------------------------------------------------------ keyboard

    // Keycodes are PC scan codes + 8, as on Linux.
    static readonly (int Code, double Width, string Label)[][] rows =
    [
        [(49, 1, "`"), (10, 1, "1"), (11, 1, "2"), (12, 1, "3"), (13, 1, "4"), (14, 1, "5"), (15, 1, "6"), (16, 1, "7"), (17, 1, "8"), (18, 1, "9"), (19, 1, "0"), (20, 1, "-"), (21, 1, "="), (22, 2, "⌫")],
        [(23, 1.5, "⇥"), (24, 1, "Q"), (25, 1, "W"), (26, 1, "E"), (27, 1, "R"), (28, 1, "T"), (29, 1, "Y"), (30, 1, "U"), (31, 1, "I"), (32, 1, "O"), (33, 1, "P"), (34, 1, "["), (35, 1, "]"), (51, 1.5, "\\")],
        [(66, 1.75, "⇪"), (38, 1, "A"), (39, 1, "S"), (40, 1, "D"), (41, 1, "F"), (42, 1, "G"), (43, 1, "H"), (44, 1, "J"), (45, 1, "K"), (46, 1, "L"), (47, 1, ";"), (48, 1, "'"), (36, 2.25, "⏎")],
        [(50, 2.25, "⇧"), (52, 1, "Z"), (53, 1, "X"), (54, 1, "C"), (55, 1, "V"), (56, 1, "B"), (57, 1, "N"), (58, 1, "M"), (59, 1, ","), (60, 1, "."), (61, 1, "/"), (62, 2.75, "⇧")],
        [(37, 1.25, ""), (133, 1.25, ""), (64, 1.25, ""), (65, 6.25, ""), (108, 1.25, ""), (134, 1.25, ""), (135, 1.25, ""), (105, 1.25, "")],
    ];
    static readonly Dictionary<int, int> alias = new() { [9] = 49, [91] = 60, [104] = 36, [111] = 62, [113] = 134, [114] = 105, [116] = 135, [119] = 22 };
    static readonly Dictionary<int, Key> keys = new();
    static readonly List<int> rightHand = new();

    static Point DeskPoint(double u, double v)
    {
        double t = v / 5;
        return new(84 - 7 * t + (244 + 18 * t) * u / 15, B + 6 + 46 * t);
    }

    static Cat()
    {
        // Drawn turned around, because the cat is the typist.
        for (int r = 0; r < rows.Length; r++)
        {
            double at = 0;
            foreach (var (code, width, label) in rows[r])
            {
                double u0 = 15 - at - width, u1 = 15 - at, v = 4 - r, g = 0.07, h = 0.12, mid = (u0 + u1) / 2;
                at += width;
                var c = DeskPoint(mid, v + 0.5);
                keys[code] = new Key
                {
                    Code = code, Label = label, X = c.X, Y = c.Y, Front = v == 4,
                    Mod = width > 1 && code != 65, Accent = code is 36 or 49, Left = mid > 8.1,
                    Quad = [DeskPoint(u0 + g, v + h), DeskPoint(u1 - g, v + h), DeskPoint(u1 - g, v + 1 - h), DeskPoint(u0 + g, v + 1 - h)]
                };
                if (mid <= 8.1 && width <= 1) rightHand.Add(code);
            }
        }
    }

    // Keys the cat's keyboard lacks (F-keys, number pad) land somewhere on the right.
    static Key Resolve(int code) =>
        keys.TryGetValue(alias.GetValueOrDefault(code, code), out var k) ? k : keys[rightHand[Random.Shared.Next(rightHand.Count)]];

    // ------------------------------------------------------------ movement

    readonly Spring hx = new(180, 170, 17), hy = new(160, 170, 17), rot = new(0, 150, 15),
        lx = new(200, 4000, 110), ly = new(B + 2, 4000, 110), rx = new(160, 4000, 110), ry = new(B + 2, 4000, 110),
        lookx = new(0, 260, 30), looky = new(0, 260, 30), lid = new(0, 900, 60), wide = new(0, 160, 24),
        tail = new(0, 26, 5), curl = new(0, 14, 7.5), earL = new(0, 500, 22), earR = new(0, 500, 22),
        mx = new(0, 200, 26), my = new(0, 200, 26), lift = new(0, 210, 13), swing = new(0, 60, 5),
        deskx = new(0, 150, 14), desky = new(0, 150, 14), phones = new(0, 130, 15);
    readonly Spring[] springs;

    sealed class Flake { public double X, Y, R, V; }
    readonly Flake[] flakes = new Flake[22];

    sealed class Paw { public double Until = Never, X, Y, GlowAt = Never; public Point[]? Glow; }
    readonly Paw left = new(), right = new();

    double now, last, active, keyAt = Never, mouseAt = Never, clickAt = Never, petStart = Never, kneadAt = Never,
        shutAt = Never, yarnAt = Never, swapAt = Never, blinkAt = Never;
    bool keyLeft, clickRight;
    int taps;
    Coat? oldCoat;
    Point? cursor;

    public double PetAt { get; private set; } = Never;
    public bool Held { get; private set; }
    public bool Asleep { get; private set; }
    public bool Playing;
    public double DeskX => deskx.X;
    public double DeskY => desky.X;

    public Cat(double now)
    {
        this.now = last = active = now;
        springs = [hx, hy, rot, lx, ly, rx, ry, lookx, looky, lid, wide, tail, curl, earL, earR, mx, my, lift, swing, deskx, desky, phones];
        for (int i = 0; i < flakes.Length; i++)
            flakes[i] = new Flake { X = Random.Shared.NextDouble() * W, Y = Random.Shared.NextDouble() * H, R = 1.2 + Random.Shared.NextDouble() * 2.6, V = 24 + Random.Shared.NextDouble() * 40 };
    }

    void Wake(double at) { now = active = at; yarnAt = Never; }

    public void Press(int code, double at)
    {
        Wake(at);
        var k = Resolve(code);
        bool isLeft = k.Code == 65 ? !keyLeft : k.Left;
        keyAt = at;
        keyLeft = isLeft;
        taps++;
        var paw = isLeft ? left : right;
        paw.Until = at + 0.085; paw.X = k.X; paw.Y = k.Y - 7;
        paw.Glow = k.Quad; paw.GlowAt = at;
    }

    public void Shut(double at) { Wake(at); shutAt = at; }

    public void Move(double x, double y, double at)
    {
        if (cursor is { } c && !Held)
        {
            mx.To = Math.Clamp(mx.To + (x - c.X) * 0.06, -12, 12);
            my.To = Math.Clamp(my.To + (y - c.Y) * 0.05, -7, 7);
            mouseAt = at;
            Wake(at);
        }
        cursor = new(x, y);
    }

    public void Click(bool right, double at) { Wake(at); clickAt = mouseAt = at; clickRight = right; }

    public void Pet(double at)
    {
        if (at - PetAt > Petting) petStart = at;
        PetAt = at;
        Wake(at);
    }

    public void Grab(double at) { Held = true; Wake(at); }

    public void Drag(double dx, double dy, double at)
    {
        Wake(at);
        deskx.X = Math.Clamp(deskx.X - dx * 0.5, -34, 34);
        desky.X = Math.Clamp(desky.X - dy * 0.5, -20, 20);
        swing.V = Math.Clamp(swing.V + dx * 0.05, -5, 5);
    }

    public void Drop(double at) { Held = false; Wake(at); }

    public void Swap(Coat old, double at) { oldCoat = old; swapAt = at; Wake(at); }

    public void PlayYarn(double at) => yarnAt = at;
    public void FallAsleep(double at) { active = at - Sleep - 1; Asleep = true; }

    // Something small to do while nothing happens, every few seconds until it is asleep.
    public void Fidget(double at)
    {
        now = at;
        if (at - active > Sleep) { Asleep = true; return; }
        double r = Random.Shared.NextDouble();
        if (at - active > 12 && r < 0.2) yarnAt = at;
        else if (r < 0.55) blinkAt = at;
        else if (r < 0.7) earL.V += 9;
        else if (r < 0.8) earR.V += 9;
        else tail.V += Random.Shared.Next(2) == 0 ? 9 : -9;
    }

    static (double X, double Y, double A, bool Left, bool Near) YarnPos(double t)
    {
        double floor = B - 14;
        if (t < 0.7) return (150, 60 + (floor - 60) * (t / 0.7) * (t / 0.7), Math.Min(1, t * 5), false, t > 0.5);
        int i = (int)Math.Floor((t - 0.7) / 0.6);
        double u = (t - 0.7) % 0.6 / 0.6;
        if (i >= 4) { u = Math.Clamp((t - 3.1) / 0.8, 0, 1); return (150 + 200 * u, floor, 1 - u * u, true, false); }
        bool odd = i % 2 == 1;
        return (odd ? 212 - 62 * u : 150 + 62 * u, floor - 136 * u * (1 - u), 1, u < 0.5 == odd, u < 0.25 || u > 0.75);
    }

    // Where everything wants to be right now.
    bool Aim(Point home)
    {
        bool typing = now - keyAt < Typing, mousing = now - mouseAt < Mousing, petted = now - PetAt < Petting,
            playing = now - yarnAt < Yarn, swapping = now - swapAt < SwapTime;
        var yarn = playing ? YarnPos(now - yarnAt) : default;
        Asleep = Asleep && now - active > Sleep;
        if (!petted && PetAt > petStart + 0.6 && now - PetAt < Petting + 0.1) kneadAt = now;
        bool kneading = now - kneadAt < Kneading;

        hx.To = 180; hy.To = 160; rot.To = 0;
        rx.To = 160; lx.To = 200; ry.To = ly.To = B + 2;
        lookx.To = looky.To = 0;
        wide.To = Held || playing ? 1 : 0;
        curl.To = Asleep ? 1 : 0;
        lift.To = Held ? 34 : 0;
        phones.To = Playing ? 1 : 0;
        lid.To = Asleep || petted || now - shutAt < 1.6 || now - blinkAt < 0.11 ? 1 : 0;

        if (cursor is { } c)
        {
            double dx = c.X - home.X, dy = c.Y - home.Y, d = Math.Max(Math.Sqrt(dx * dx + dy * dy), 160);
            lookx.To = dx / d; looky.To = dy / d;
        }

        if (Held)
        {
            hy.To = 148; rx.To = 168 - swing.X * 20; lx.To = 193 - swing.X * 20; ry.To = ly.To = B - 54;
            lookx.To = looky.To = 0;
        }
        else if (swapping) { lookx.To = 0.5; looky.To = 0.1; }
        else if (Asleep) { hy.To = 186; rot.To = 0.1; }
        else
        {
            if (typing)
            {
                int side = keyLeft ? 1 : -1;
                hx.To = 180 + side * 5; hy.To = 176; rot.To = side * 0.05;
                rx.To = 143; lx.To = 217; ry.To = ly.To = B - 50;
                lookx.To = side * 0.45; looky.To = 0.9;
                if (now <= left.Until) { lx.To = left.X; ly.To = left.Y; }
                if (now <= right.Until) { rx.To = right.X; ry.To = right.Y; }
            }
            if (mousing && now > right.Until)
            {
                hx.To = typing ? 166 : 148; hy.To = 170; rot.To = -0.07;
                rx.To = MouseX + 4 + mx.X; ry.To = MouseY - 13 + my.X;
                if (!typing) { lookx.To = -0.65; looky.To = 0.7; ly.To = B + 4; lx.To = 206; }
            }
            if (petted) { rot.To = Math.Sin((now - petStart) * 5) * 0.05; hy.To = 166; }
            else if (kneading)
            {
                double wave = Math.Sin((now - kneadAt) * 9);
                ry.To = B + 2 - 13 * Math.Max(0, wave);
                ly.To = B + 2 - 13 * Math.Max(0, -wave);
            }
            if (playing)
            {
                lookx.To = Math.Clamp((yarn.X - 180) / 60, -1, 1); looky.To = Math.Clamp((yarn.Y - 160) / 200, -1, 1);
                if (yarn.Near)
                {
                    (yarn.Left ? lx : rx).To = yarn.X;
                    (yarn.Left ? ly : ry).To = yarn.Y - 12;
                }
            }
        }
        return typing || mousing || petted || kneading || playing || swapping || Held || now - blinkAt < 0.2 || now - shutAt < 1.7;
    }

    // One frame. False means nothing moves and the caller can stop drawing altogether.
    public bool Tick(double at, Point home)
    {
        double dt = Math.Clamp(at - last, 0, 1.0 / 30);
        now = last = at;
        bool busy = Aim(home);
        foreach (var s in springs)
        {
            for (int i = 0; i < 4; i++)
            {
                s.V += (s.K * (s.To - s.X) - s.D * s.V) * dt / 4;
                s.X += s.V * dt / 4;
            }
            if (Math.Abs(s.V) + Math.Abs(s.To - s.X) > 0.02) busy = true;
            else { s.X = s.To; s.V = 0; }
        }
        foreach (var f in flakes)
        {
            f.Y += f.V * dt; f.X += Math.Sin(now + f.R * 9) * 8 * dt;
            if (f.Y > H) { f.Y = 0; f.X = Random.Shared.NextDouble() * W; }
        }
        return busy;
    }

    // ------------------------------------------------------------- drawing

    static void Oval(Canvas2D c, double x, double y, double rx, double ry, double rot = 0)
    {
        c.Save(); c.Translate(x, y); c.Rotate(rot); c.Scale(Math.Max(rx, 0.01), Math.Max(ry, 0.01));
        c.Begin(); c.Arc(0, 0, 1, 0, Math.PI * 2); c.Close(); c.Restore();
    }

    static void Blob(Canvas2D c, double x, double y, double rx, double ry, string color, double rot = 0)
    {
        Oval(c, x, y, rx, ry, rot); c.Fill = color; c.DoFill();
    }

    static void Poly(Canvas2D c, params Point[] pts)
    {
        c.Begin(); c.MoveTo(pts[0].X, pts[0].Y);
        for (int i = 1; i < pts.Length; i++) c.LineTo(pts[i].X, pts[i].Y);
        c.Close();
    }

    static void Box(Canvas2D c, double x, double y, double w, double h, double r, string color)
    {
        c.Begin();
        c.Arc(x + w - r, y + r, r, -Math.PI / 2, 0); c.Arc(x + w - r, y + h - r, r, 0, Math.PI / 2);
        c.Arc(x + r, y + h - r, r, Math.PI / 2, Math.PI); c.Arc(x + r, y + r, r, Math.PI, Math.PI * 1.5);
        c.Close(); c.Fill = color; c.DoFill();
    }

    public static void DrawDesk(Canvas2D c, Keycaps caps, bool letters)
    {
        c.RoundJoin = true;
        Poly(c, new(82, B + 7), new(330, B + 7), new(345, B + 62), new(70, B + 62));
        c.Fill = c.Stroke = caps.Base; c.LineWidth = 9; c.DoFill(); c.DoStroke();
        foreach (var k in keys.Values)
        {
            var q = k.Quad;
            if (k.Front) q = [q[0], q[1], new(q[2].X + 0.6, q[2].Y + 5), new(q[3].X - 0.6, q[3].Y + 5)];
            Poly(c, q);
            c.Fill = c.Stroke = k.Accent ? caps.Accent : k.Mod ? caps.Mod : caps.Key; c.LineWidth = 0.9; c.DoFill(); c.DoStroke();
            if (!letters || k.Label == "") continue;
            c.Save(); c.Translate(k.X, k.Y); c.Rotate(Math.PI); c.Scale(1, 0.75);
            c.Fill = caps.Ink; c.Text(k.Label, 0, 0, 8, true); c.Restore();
        }
    }

    static void HeadPath(Canvas2D c)
    {
        c.Begin(); c.MoveTo(-64, 4);
        c.Bezier(-65, -34, -38, -53, 0, -53); c.Bezier(38, -53, 65, -34, 64, 4);
        c.Bezier(63, 36, 36, 50, 0, 50); c.Bezier(-36, 50, -63, 36, -64, 4); c.Close();
    }

    static void BodyPath(Canvas2D c, double x, double y)
    {
        c.Begin(); c.MoveTo(x - 47, y + 30);
        c.Bezier(x - 58, y + 92, 105, B - 92, 106, B - 44); c.Bezier(107, B - 12, 130, B - 2, 152, B - 2);
        c.LineTo(208, B - 2); c.Bezier(230, B - 2, 253, B - 12, 254, B - 44);
        c.Bezier(255, B - 92, x + 58, y + 92, x + 47, y + 30); c.Close();
    }

    void TailPath(Canvas2D c)
    {
        double t = tail.X, k = curl.X;
        double M(double a, double b) => a + (b - a) * k;
        c.Begin(); c.MoveTo(236, B - 46);
        c.Bezier(276, B - 40, M(284, 312), M(B - 62, B - 46), M(292, 318), M(B - 78 - t * 9, B - 24));
        c.Quad(M(300, 322), M(B - 98 - t * 14, B - 12), M(322 - Math.Abs(t) * 5, 304), M(B - 100 - t * 26, B - 10));
    }

    static void DrawEar(Canvas2D c, int side, double turn, Coat k, bool outline = false)
    {
        c.Save(); c.Scale(side, 1); c.Translate(38, -36); c.Rotate(turn * 0.35);
        c.Begin(); c.MoveTo(24, 24); c.Bezier(27, -8, 20, -42, 10, -47); c.Bezier(2, -49, -16, -30, -26, -12); c.Close();
        if (outline) { c.DoStroke(); c.Restore(); return; }
        c.Fill = k.Ears ?? k.Fur; c.DoFill();
        c.Begin(); c.MoveTo(16, 8); c.Bezier(18, -12, 13, -32, 8, -35); c.Bezier(2, -35, -8, -20, -13, -8); c.Close();
        c.Fill = k.Ear; c.DoFill(); c.Restore();
    }

    void DrawEye(Canvas2D c, int side, string color)
    {
        double open = 1 - Math.Clamp(lid.X, 0, 1), ex = 17, ey = 14.5 * open;
        c.Save(); c.Translate(side * 26, 0); c.Rotate(side * -0.1);
        if (open < 0.14)
        {
            c.Begin(); c.MoveTo(-14, 3); c.Quad(0, 9, 14, 3);
            c.Stroke = color; c.LineWidth = 2.6; c.RoundCap = true; c.DoStroke();
        }
        else
        {
            Blob(c, 0, 0, ex, ey, color);
            c.Save(); Oval(c, 0, 0, ex, ey); c.Clip();
            double w = 5 + wide.X * 3.6;
            Blob(c, lookx.X * 8.5, looky.X * 4.5, w, 9.6 + wide.X, "#0b0a0c");
            Blob(c, lookx.X * 8.5 - w * 0.3, looky.X * 4.5 - 4.5, 1.7, 2.1, "#d9ffffff");
            c.Restore();
        }
        c.Restore();
    }

    // Two sides and a round paw, left open at the shoulder so the outline fades into the fur.
    static void ArmPath(Canvas2D c, double sx, double sy, double px, double py)
    {
        double dx = px - sx, dy = py - sy, d = Math.Sqrt(dx * dx + dy * dy);
        if (d == 0) d = 1;
        double nx = -dy / d, ny = dx / d, w = 14.5, a = Math.Atan2(dy, dx);
        c.Begin(); c.MoveTo(sx + nx * 19, sy + ny * 19);
        c.Quad(sx + dx * 0.55 + nx * 13, sy + dy * 0.55 + ny * 13, px + nx * w, py + ny * w);
        c.Arc(px, py, w, a + Math.PI / 2, a - Math.PI / 2);
        c.Quad(sx + dx * 0.55 - nx * 13, sy + dy * 0.55 - ny * 13, sx - nx * 19, sy - ny * 19);
    }

    static void DrawArm(Canvas2D c, double sx, double sy, double px, double py, Coat k)
    {
        double a = Math.Atan2(py - sy, px - sx);
        ArmPath(c, sx, sy, px, py); c.Fill = k.Fur; c.DoFill();
        if (k.Paws != null) { c.Save(); c.Clip(); Blob(c, px + Math.Cos(a) * 4, py + Math.Sin(a) * 4, 17, 15, k.Paws); c.Restore(); }
        ArmPath(c, sx, sy, px, py); c.Stroke = k.Line; c.LineWidth = 1.7; c.RoundCap = true; c.DoStroke();
    }

    static void DrawHat(Canvas2D c)
    {
        c.Save(); c.Translate(24, -46); c.Rotate(0.36);
        c.Begin(); c.MoveTo(-36, -4); c.Bezier(-26, -44, 4, -64, 44, -50); c.Bezier(26, -42, 30, -24, 35, -4); c.Close();
        c.Fill = "#d8413a"; c.DoFill();
        c.Begin(); c.MoveTo(18, -34); c.Quad(24, -46, 40, -49); c.Stroke = "#b32e29"; c.LineWidth = 2; c.DoStroke();
        Box(c, -44, -9, 87, 18, 9, "#fdfbf4"); Blob(c, 47, -49, 11, 11, "#fdfbf4"); c.Restore();
    }

    static void DrawScarf(Canvas2D c, double x, double y)
    {
        c.Save(); c.Translate(x, y + 46);
        c.Save(); c.Translate(-38, 8); c.Rotate(0.12); Box(c, -11, 0, 24, 56, 4, "#c93a33");
        c.Fill = "#fbe9df";
        foreach (int v in new[] { 34, 42 }) { Poly(c, new(-11, v), new(13, v), new(13, v + 4), new(-11, v + 4)); c.DoFill(); }
        c.Stroke = "#c93a33"; c.LineWidth = 2;
        for (int i = -8; i < 13; i += 5) { c.Begin(); c.MoveTo(i, 55); c.LineTo(i, 62); c.DoStroke(); }
        c.Restore();
        c.Begin(); c.MoveTo(-55, -12); c.Quad(0, 12, 55, -12); c.Quad(62, 2, 54, 10); c.Quad(0, 32, -54, 10); c.Quad(-62, 2, -55, -12); c.Close();
        c.Fill = "#d8413a"; c.DoFill();
        c.Stroke = "#59781414"; c.LineWidth = 1.6;
        foreach (int u in new[] { -34, -12, 12, 34 }) { c.Begin(); c.MoveTo(u, -2 - Math.Abs(u) * 0.1); c.LineTo(u + 4, 16 - Math.Abs(u) * 0.12); c.DoStroke(); }
        c.Restore();
    }

    // Just the cat, sitting, for choosing a coat.
    public static void DrawSitting(Canvas2D c, Coat k) => new Cat(0).DrawCat(c, k, new Look(), 0);

    void DrawCat(Canvas2D c, Coat k, Look opt, double dx)
    {
        double x = hx.X, y = hy.X, held = lift.X / 34;
        double sx = x * 0.45 + 99, sy = B - 104 + (y - 160) * 0.3, drop = lift.X * (1 - held);
        double[] feet = [134, 226];
        c.Save();
        c.Alpha = Math.Clamp((Push + dx) / 80, 0, 1);   // the old cat fades as it is pushed off the left
        c.Translate(dx, -lift.X);
        if (held > 0.02) { c.Translate(x, y - 40); c.Rotate(swing.X * 0.35 * held); c.Translate(-x, 40 - y); }

        if (opt.Outline)
        {
            // Every part stroked in white first: what the fur does not cover is the silhouette.
            c.Stroke = "#ffffff"; c.LineWidth = 4; c.RoundCap = c.RoundJoin = true;
            foreach (var fx in feet) { Oval(c, fx, B - 8 + held * 9, 17, 13); c.DoStroke(); }
            BodyPath(c, x, y); c.DoStroke();
            ArmPath(c, sx + 27, sy, lx.X, ly.X + drop); c.DoStroke(); ArmPath(c, sx - 27, sy, rx.X, ry.X + drop); c.DoStroke();
            c.Save(); c.Translate(x, y); c.Rotate(rot.X); HeadPath(c); c.DoStroke();
            DrawEar(c, -1, earL.X, k, true); DrawEar(c, 1, earR.X, k, true); c.Restore();
            TailPath(c); c.LineWidth = 23; c.DoStroke();
        }
        TailPath(c); c.Stroke = k.Tail ?? k.Fur; c.LineWidth = 19; c.RoundCap = c.RoundJoin = true; c.DoStroke();
        if (opt.Festive && curl.X < 0.3)
        {
            double tx = 291, ty = B - 72 - tail.X * 8;   // a bell on the tail
            c.Begin(); c.MoveTo(tx - 10, ty + 3); c.LineTo(tx + 10, ty - 3); c.Stroke = "#d8413a"; c.LineWidth = 5; c.DoStroke();
            Blob(c, tx + 3, ty + 9, 6.5, 6.5, "#efbf3f"); Blob(c, tx + 3, ty + 11, 1.6, 2.2, "#7a5512");
        }
        foreach (var fx in feet)
        {
            Oval(c, fx, B - 8 + held * 9, 17, 13); c.Fill = k.Paws ?? k.Fur; c.DoFill();
            c.Stroke = k.Line; c.LineWidth = 1.7; c.DoStroke();
        }
        BodyPath(c, x, y); c.Fill = k.Fur; c.DoFill();

        c.Save(); BodyPath(c, x, y); c.Clip();
        if (k.Bib != null) Blob(c, x * 0.6 + 72, y + 78, 27, 40, k.Bib);
        foreach (var p in k.Patches) if (p.Part == "body") Blob(c, p.X, p.Y, p.Rx, p.Ry, p.Color);
        if (k.Stripes != null)
        {
            c.Stroke = k.Stripes; c.LineWidth = 5; c.RoundCap = true;
            for (int i = 0; i < 4; i++)
            {
                c.Begin(); c.MoveTo(98, B - 120 + i * 24); c.Quad(116, B - 116 + i * 24, 126 - i * 2, B - 106 + i * 24); c.DoStroke();
                c.Begin(); c.MoveTo(262, B - 120 + i * 24); c.Quad(244, B - 116 + i * 24, 234 + i * 2, B - 106 + i * 24); c.DoStroke();
            }
        }
        c.Restore();

        c.Save(); c.Translate(x, y); c.Rotate(rot.X);
        DrawEar(c, -1, earL.X, k); DrawEar(c, 1, earR.X, k);
        HeadPath(c); c.Fill = k.Fur; c.DoFill();
        c.Save(); HeadPath(c); c.Clip();
        if (k.Mask != null) Blob(c, 0, 14, 42, 36, k.Mask);
        if (k.Bib != null) Blob(c, 0, 40, 24, 22, k.Bib);
        foreach (var p in k.Patches) if (p.Part == "head") Blob(c, p.X, p.Y, p.Rx, p.Ry, p.Color);
        c.Restore();
        if (k.Stripes != null)
            foreach (int u in new[] { -13, 0, 13 }) Blob(c, u, -31 - (u != 0 ? 0 : 3), 3, u != 0 ? 8 : 10, k.Stripes, u * -0.012);
        c.Stroke = k.Line; c.LineWidth = 1.3; c.RoundCap = true;
        foreach (int d in new[] { -1, 1 })
            for (int n = 0; n < 3; n++)
            {
                double u = -5 + 7 * n;
                c.Begin(); c.MoveTo(d * 40, 21 + u * 0.7); c.Quad(d * 56, 19 + u, d * 72, 18 + u * 1.9 + n); c.DoStroke();
            }
        c.Begin(); c.MoveTo(-4, 16); c.LineTo(4, 16); c.LineTo(0, 20.5); c.Close();
        c.Fill = c.Stroke = "#d98a8a"; c.RoundJoin = true; c.LineWidth = 2; c.DoFill(); c.DoStroke();
        DrawEye(c, -1, k.Eye); DrawEye(c, 1, k.Eye2 ?? k.Eye);
        if (phones.X > 0.02)
        {
            var p = opt.Phones;
            c.Save(); c.Alpha *= Math.Clamp(phones.X, 0, 1); c.Translate(0, (1 - phones.X) * -70);
            c.Begin(); c.MoveTo(-66, -4); c.Bezier(-62, -76, 62, -76, 66, -4); c.Stroke = p[0]; c.LineWidth = 7; c.DoStroke();
            foreach (int d in new[] { -1, 1 }) { Box(c, d * 68 - 9, -22, 18, 46, 8, p[1]); Box(c, d * 79 - 4, -16, 8, 34, 4, p[2]); }
            c.Restore();
        }
        if (opt.Festive) DrawHat(c);
        c.Restore();
        if (opt.Festive) DrawScarf(c, x, y);

        DrawArm(c, sx + 27, sy, lx.X, ly.X + drop, k);
        DrawArm(c, sx - 27, sy, rx.X, ry.X + drop, k);
        c.Restore();
    }

    static readonly string[] lights = ["#e2443c", "#efbf3f", "#3fa35c", "#4b84e0", "#e583a6"];

    static void Heart(Canvas2D c, double x, double y, double r)
    {
        c.Begin(); c.MoveTo(x, y + r); c.Bezier(x - r * 2, y - r * 0.4, x - r * 0.8, y - r * 1.5, x, y - r * 0.4);
        c.Bezier(x + r * 0.8, y - r * 1.5, x + r * 2, y - r * 0.4, x, y + r); c.Fill = "#ff7d9c"; c.DoFill();
    }

    public void Draw(Canvas2D c, Coat k, Look opt)
    {
        c.Save(); c.Translate(deskx.X, desky.X);
        if (opt.Highlight)
            foreach (var paw in new[] { left, right })
            {
                if (paw.Glow == null || now - paw.GlowAt > 0.45) continue;
                c.Alpha = 0.85 * (1 - (now - paw.GlowAt) / 0.45); Poly(c, paw.Glow); c.Fill = k.Eye; c.DoFill();
            }
        c.Alpha = 1;
        double px = MouseX + mx.X, py = MouseY + my.X;
        Blob(c, px, py + 2, 21, 18, "#40000000", -0.35); Blob(c, px, py, 20.5, 17.5, opt.Mouse, -0.35);
        if (now - clickAt < 0.18)
        {
            // Its buttons face us, like the keyboard: the left one is on our right.
            double side = clickRight ? px - 24 : px;
            c.Save(); Oval(c, px, py, 20.5, 17.5, -0.35); c.Clip();
            Poly(c, new(side, py), new(side + 24, py), new(side + 24, py + 24), new(side, py + 24)); c.Fill = opt.Caps.Accent; c.DoFill(); c.Restore();
        }
        c.Begin(); c.MoveTo(px - 2, py + 6); c.LineTo(px + 1, py - 3); c.Stroke = opt.Caps.Accent; c.LineWidth = 3; c.RoundCap = true; c.DoStroke();
        if (opt.Festive)
        {
            c.Begin(); c.MoveTo(72, B + 58);
            for (int j = 0; j < 12; j++) c.Quad(83 + j * 23, B + 66, 94 + j * 23, B + 58);
            c.Stroke = "#123d24"; c.LineWidth = 1.6; c.DoStroke();
            for (int j = 0; j < 12; j++) { c.Alpha = (j + taps) % 3 != 0 ? 1 : 0.45; Blob(c, 83 + j * 23, B + 64, 4.6, 5.8, lights[j % 5]); }
            c.Alpha = 1;
        }
        c.Restore();

        double t = (now - swapAt) / SwapTime;
        if (t < 1 && oldCoat != null)
        {
            double e = t < 0.5 ? 2 * t * t : 1 - 2 * (1 - t) * (1 - t);
            DrawCat(c, oldCoat, opt, Math.Min(0, W * (1 - e) - Push)); DrawCat(c, k, opt, W * (1 - e));
        }
        else DrawCat(c, k, opt, 0);

        if (now - yarnAt < Yarn)
        {
            var b = YarnPos(now - yarnAt);
            c.Save(); c.Alpha = b.A; c.Translate(b.X, b.Y); c.Rotate(b.X * 0.07); Blob(c, 0, 0, 15, 15, "#ef6f8a");
            c.Stroke = "#c44463"; c.LineWidth = 1.5;
            foreach (int u in new[] { -7, 0, 7 }) { c.Begin(); c.MoveTo(-12, u); c.Quad(0, u - 7, 12, u); c.DoStroke(); }
            c.Restore();
        }
        if (now - PetAt < Petting)
            for (int n = 0; n < 3; n++)
            {
                double u = ((now - petStart) * 0.7 + n / 3.0) % 1;
                c.Alpha = 1 - u; Heart(c, hx.X + 62 + n * 11, hy.X - 20 - u * 60, 6); c.Alpha = 1;
            }
        if (Asleep)
        {
            c.Fill = "#cfd8ff";
            c.Text("z", 250, 128, 15, false); c.Text("z", 264, 108, 20, false); c.Text("z", 282, 82, 26, false);
        }
        if (opt.Festive && opt.Snow)
            foreach (var f in flakes) { c.Alpha = 0.85 * Math.Min(1, Math.Min(f.Y / 60, (H - f.Y) / 60)); Blob(c, f.X, f.Y, f.R, f.R, "#ffffff"); }
        c.Alpha = 1;
    }
}
