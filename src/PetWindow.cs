using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace KittenTyping;

// Draws with whatever it is given, and takes the mouse wherever something is
// drawn: Windows itself passes clicks through the fully transparent parts.
sealed class Stage(Action<DrawingContext> draw) : FrameworkElement
{
    protected override void OnRender(DrawingContext dc) => draw(dc);
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
}

// The kitten on screen: feeds Cat events and stops drawing once it sits still.
sealed class PetWindow : Window
{
    const double Margin_ = 24;   // room for the desk to sway when the cat is carried

    readonly Config config;
    readonly Cat cat;
    readonly Stage stage, backdrop;
    readonly Stopwatch clock = Stopwatch.StartNew();
    IntPtr handle;
    Drawing? desk;
    Look look = new();
    bool drawing, covered;
    double lastFrame;

    // Top left corner of the window in real pixels, which all screens share, and pixels per unit.
    double left, top, dpi = 1;

    Native.POINT? from;
    Native.POINT lastMouse, polled;
    bool polledOnce;
    double stroked;
    readonly bool[] button = new bool[2];

    public bool Shown { get; private set; } = true;

    public PetWindow(Config config)
    {
        this.config = config;
        cat = new Cat(Now);
        Title = "Kitten typing";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        stage = new Stage(Paint);
        backdrop = new Stage(PaintBackdrop);
        var layers = new System.Windows.Controls.Grid();
        layers.Children.Add(backdrop);
        layers.Children.Add(stage);
        Content = layers;
        ApplyLook();

        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Native.MakePet(handle);
            HwndSource.FromHwnd(handle).AddHook(Hook);
            Native.ListenToKeyboard(handle);
            Place();
        };
        DpiChanged += (_, _) => { if (!cat.Held) Dispatcher.BeginInvoke(Place); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(Place);

        Every(50, PollMouse);
        // Slower than the cat, and still while it sleeps: snow should not cost a busy processor.
        Every(66, () => { if (Visible && config.NewYear && !cat.Asleep) backdrop.InvalidateVisual(); });
        Every(500, CheckFullscreen);
        Every(5000, () => { if (Visible && !cat.Asleep) { cat.Fidget(Now); Go(); } });
        Every(60_000, () => { if (Looks.FestiveNow(config.Festive, DateTime.Now) != look.Festive) ApplyLook(); });
        Music.Watch(playing => Dispatcher.BeginInvoke(() => { cat.Playing = playing; Go(); }));
        Go();
    }

    double Now => clock.Elapsed.TotalSeconds;
    bool Visible => Shown && !covered;
    double Unit => config.Scale * dpi;   // real pixels per unit of the cat's own drawing
    double StageW => Cat.W * Unit;
    double StageH => Cat.H * Unit;
    double StageX => left + Margin_ * Unit;
    double StageY => top + Margin_ * Unit;

    static void Every(int ms, Action action)
    {
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => action();
        t.Start();
    }

    // ------------------------------------------------------------- drawing

    void Go()
    {
        if (drawing || !Visible) return;
        drawing = true;
        CompositionTarget.Rendering += Frame;
    }

    void Frame(object? sender, EventArgs e)
    {
        double now = Now;
        if (now - lastFrame < 0.012) return;   // 60 a second is plenty on fast screens
        lastFrame = now;
        var head = new Point(StageX + StageW * 0.49, StageY + StageH * 0.36);
        if (!cat.Tick(now, head) || !Visible) { CompositionTarget.Rendering -= Frame; drawing = false; }
        stage.InvalidateVisual();
    }

    void PaintBackdrop(DrawingContext dc)
    {
        dc.PushTransform(new MatrixTransform(config.Scale, 0, 0, config.Scale, Margin_ * config.Scale, Margin_ * config.Scale));
        Backdrop.Draw(dc, Now);
        dc.Pop();
    }

    void Paint(DrawingContext dc)
    {
        dc.PushTransform(new MatrixTransform(config.Scale, 0, 0, config.Scale, Margin_ * config.Scale, Margin_ * config.Scale));
        dc.PushTransform(new TranslateTransform(cat.DeskX, cat.DeskY));
        dc.DrawDrawing(desk);
        dc.Pop();
        cat.Draw(new Canvas2D(dc), Looks.Coats[config.Coat], look);
        dc.Pop();
    }

    public void ApplyLook()
    {
        bool festive = Looks.FestiveNow(config.Festive, DateTime.Now);
        // The backdrop has its own snow.
        look = new Look { Highlight = config.Highlight, Outline = config.Outline, Festive = festive, Snow = !config.NewYear, Caps = Looks.Keycaps[festive ? "festive" : config.Keycaps], Phones = Looks.Headphones[config.Headphones] };
        var g = new DrawingGroup();
        using (var dc = g.Open()) Cat.DrawDesk(new Canvas2D(dc), look.Caps, config.Letters);
        g.Freeze();
        desk = g;
        backdrop.Visibility = config.NewYear ? Visibility.Visible : Visibility.Collapsed;
        backdrop.InvalidateVisual();
        Opacity = config.Opacity;
        Width = (Cat.W + 2 * Margin_) * config.Scale;
        Height = (Cat.H + 2 * Margin_) * config.Scale;
        if (handle != IntPtr.Zero) Place();
        stage.InvalidateVisual();
        Go();
    }

    // --------------------------------------------------------------- place

    Screen Home => Screen.AllScreens.FirstOrDefault(s => s.DeviceName == config.Monitor) ?? Screen.PrimaryScreen ?? Screen.AllScreens[0];

    void Place()
    {
        if (cat.Held) return;
        var area = Home.WorkingArea;
        dpi = Native.ScaleAt(area.Left + area.Width / 2, area.Top + area.Height / 2);
        left = area.Left + (area.Width - StageW) * config.X - Margin_ * Unit;
        top = area.Top + (area.Height - StageH) * config.Y - Margin_ * Unit;
        Native.MoveTo(handle, left, top);
    }

    void CheckFullscreen()
    {
        bool now = !config.OverFullscreen && !cat.Held && Native.Fullscreen(Home.Bounds);
        if (now == covered) return;
        covered = now;
        ShowOrHide();
    }

    public void Toggle() { Shown = !Shown; ShowOrHide(); }

    void ShowOrHide()
    {
        Visibility = Visible ? Visibility.Visible : Visibility.Hidden;
        if (Visible) { Place(); Go(); }
    }

    public void Wear(string coat)
    {
        if (!Shown) Toggle();
        if (coat == config.Coat) return;
        cat.Swap(Looks.Coats[config.Coat], Now);
        config.Coat = coat;
        config.Save();
        Go();
    }

    // -------------------------------------------------------------- events

    IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == 0x00FF && Native.KeyDown(l) is { } code && Visible)
        {
            if (Native.PasswordWindow()) cat.Shut(Now);
            else { cat.Press(code, Now); Sounds.Play(config.KeySound, config.Volume); }
            Go();
        }
        return IntPtr.Zero;
    }

    void PollMouse()
    {
        if (!Visible || !Native.GetCursorPos(out var p)) return;
        if (!polledOnce || Math.Abs(p.X - polled.X) > 1 || Math.Abs(p.Y - polled.Y) > 1)
        {
            cat.Move(p.X, p.Y, Now);
            polled = p;
            if (polledOnce) Go();
            polledOnce = true;
        }
        for (int i = 0; i < 2; i++)
        {
            int state = Native.GetAsyncKeyState(i + 1);
            bool down = (state & 0x8000) != 0;
            if (!button[i] && (down || (state & 1) != 0)) { cat.Click(i == 1, Now); Sounds.Play(config.MouseSound, config.Volume); Go(); }
            button[i] = down;
        }
    }

    void CatSound(string name) { if (config.CatSounds) Sounds.Play(name, config.Volume); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Native.GetCursorPos(out var p);
        from = lastMouse = p;
        stroked = 0;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Native.GetCursorPos(out var p);
        double dx = p.X - lastMouse.X, dy = p.Y - lastMouse.Y;
        lastMouse = p;
        if (from is { } f)
        {
            if (!cat.Held)
            {
                if (Math.Sqrt(Math.Pow(p.X - f.X, 2) + Math.Pow(p.Y - f.Y, 2)) <= 6 * dpi) return;
                cat.Grab(Now);
                CatSound("boing");
            }
            var all = System.Windows.Forms.SystemInformation.VirtualScreen;
            left = Math.Clamp(left + dx, all.Left - Margin_ * Unit, all.Right - StageW - Margin_ * Unit);
            top = Math.Clamp(top + dy, all.Top - Margin_ * Unit, all.Bottom - StageH - Margin_ * Unit);
            Native.MoveTo(handle, left, top);
            cat.Drag(dx / dpi, dy / dpi, Now);
        }
        else if (e.GetPosition(this).Y < (Margin_ + Cat.H * 0.45) * config.Scale)
        {
            // A pointer passing over is not a stroke.
            stroked += Math.Min(20, Math.Sqrt(dx * dx + dy * dy) / dpi);
            if (stroked < 90) return;
            if (Now - cat.PetAt > 1) CatSound("purr");
            cat.Pet(Now);
        }
        Go();
    }

    protected override void OnMouseLeave(MouseEventArgs e) => stroked = 0;
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    // It settles wholly on whichever screen has the middle of it.
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        from = null;
        if (!cat.Held) return;
        var screen = Screen.FromPoint(new System.Drawing.Point((int)(StageX + StageW / 2), (int)(StageY + StageH / 2)));
        var area = screen.WorkingArea;
        config.Monitor = screen.DeviceName;
        config.X = Math.Clamp((StageX - area.Left) / Math.Max(1, area.Width - StageW), 0, 1);
        config.Y = Math.Clamp((StageY - area.Top) / Math.Max(1, area.Height - StageH), 0, 1);
        config.Save();
        cat.Drop(Now);
        Place();
        Go();
    }

    CoatPicker? picker;

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (cat.Held) return;
        if (picker != null) { picker.Dismiss(); return; }
        picker = new CoatPicker(config.Coat, new Rect(StageX, StageY, StageW, StageH), Wear);
        picker.Closed += (_, _) => picker = null;
        picker.Show();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (cat.Held) return;
        config.Scale = Math.Round(Math.Clamp(config.Scale + (e.Delta > 0 ? 0.05 : -0.05), 0.4, 2), 2);
        config.Save();
        ApplyLook();
    }
}
