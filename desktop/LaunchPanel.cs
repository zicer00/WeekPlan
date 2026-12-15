using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Draw the first frame natively, while the WebView runtime is still starting.
internal sealed class LaunchPanel : Control
{
    const int HoldUntil = 1070, FadeMs = 180;
    readonly Stopwatch clock = new Stopwatch();
    readonly Timer frames = new Timer { Interval = 15 };
    readonly bool animate;
    bool ready, skip, dark;
    long fadeAt;
    public event Action Finished;
    internal bool FadeInCalendar { get { return animate && !skip; } }

    [DllImport("user32.dll")]
    static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

    internal LaunchPanel()
    {
        int enabled;
        animate = SystemParametersInfo(0x1042, 0, out enabled, 0) && enabled != 0;
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(248, 250, 255);
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
        frames.Tick += delegate { Step(); };
        MouseDown += delegate { Skip(); };
    }

    internal void Begin()
    {
        clock.Start();
        if (animate) frames.Start();
    }

    internal void CalendarReady(bool darkTheme)
    {
        dark = darkTheme;
        ready = true;
        fadeAt = Math.Max(clock.ElapsedMilliseconds, HoldUntil);
        Step();
    }

    internal void Skip()
    {
        skip = true;
        Step();
    }

    void Step()
    {
        long now = clock.ElapsedMilliseconds;
        if (ready && (!animate || skip || now >= fadeAt + FadeMs)) {
            frames.Stop();
            var finish = Finished;
            if (finish != null) finish();
            return;
        }
        if (skip) frames.Stop();
        if (ready && now >= fadeAt) Invalidate();
        else {
            int r = (int)(175 * Math.Max(1f, DeviceDpi / 96f));
            Invalidate(new Rectangle(Width / 2 - r, Height / 2 - r, 2 * r, 2 * r));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) frames.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        long now = clock.ElapsedMilliseconds;
        float fade = ready ? Smooth((now - fadeAt) / (float)FadeMs) : 0;
        Draw(e.Graphics, ClientSize, animate && !skip ? now : HoldUntil, fade, dark);
    }

    static float Clamp(float t) { return Math.Min(1f, Math.Max(0f, t)); }
    static float Smooth(float t) { t = Clamp(t); return t * t * (3 - 2 * t); }
    static float Out(float t) { t = 1 - Clamp(t); return 1 - t * t * t; }
    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    static GraphicsPath Round(float x, float y, float w, float h, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // The fold follows the bottom and right edges of the calendar as it opens.
    static void DrawMark(Graphics g, float ms)
    {
        float enter = Out(ms / 410);
        float settle = Smooth((ms - 255) / 230);
        float s = .62f + .43f * enter - .05f * settle;
        var transform = g.Save();
        g.TranslateTransform(0, -46 + 18 * (1 - enter));
        g.RotateTransform(-9 * (1 - enter) + 1.8f * (enter - settle));
        g.ScaleTransform(s, s);
        g.TranslateTransform(-56,-60);

        for (int i = 1; i <= 12; i++) {
            using (var shadow = Round(-i * .65f, 21 - i * .24f, 112 + i * 1.3f, 103 + i * .95f, 26 + i * .5f))
            using (var ink = new SolidBrush(Color.FromArgb(4, 37, 99, 220))) g.FillPath(ink, shadow);
        }
        using (var page = Round(0, 12, 112, 108, 25))
        using (var blue = new LinearGradientBrush(new PointF(30,5), new PointF(83,123),
            Color.FromArgb(34,125,255), Color.FromArgb(0,192,255))) {
            blue.WrapMode = WrapMode.TileFlipXY;
            blue.InterpolationColors = new ColorBlend {
                Colors = new[] { Color.FromArgb(52,142,255), Color.FromArgb(7,74,236), Color.FromArgb(0,134,255), Color.FromArgb(10,196,249) },
                Positions = new float[] { 0, .4f, .8f, 1 }
            };
            g.FillPath(blue, page);
            var clip = g.Save();
            g.SetClip(page, CombineMode.Intersect);
            using (var highlight = new GraphicsPath())
            using (var light = new LinearGradientBrush(new PointF(-4,20),new PointF(118,20),
                Color.FromArgb(87,197,248,255), Color.FromArgb(0,197,248,255))) {
                highlight.AddBezier(-2,47,36,32,85,37,115,33);
                highlight.AddLine(115,33,115,0);
                highlight.AddLine(115,0,-2,0);
                highlight.CloseFigure();
                g.FillPath(light,highlight);
            }
            float fold = 42 * Out((ms - 500) / 360);
            if (fold > 0.1f) {
                var corner = g.Save();
                g.TranslateTransform(112,120);
                g.ScaleTransform(fold,fold);
                using (var under = new GraphicsPath())
                using (var mint = new LinearGradientBrush(new PointF(-.39f,-.39f),new PointF(0,0),
                    Color.FromArgb(0,135,140), Color.FromArgb(72,246,197))) {
                    mint.WrapMode = WrapMode.TileFlipXY;
                    under.AddBezier(-1,0,-.6f,-.15f,-.21f,-.49f,0,-1);
                    under.AddLine(0,-1,.02f,.02f);
                    under.CloseFigure();
                    g.FillPath(mint,under);
                }
                using (var curl = new GraphicsPath())
                using (var sea = new LinearGradientBrush(new PointF(-.61f,-.61f),new PointF(-.23f,-.23f),
                    Color.White, Color.FromArgb(30,205,177))) {
                    sea.WrapMode = WrapMode.TileFlipXY;
                    curl.AddBezier(-1,0,-.62f,-.08f,-.88f,-.64f,-.44f,-.7f);
                    curl.AddBezier(-.44f,-.7f,-.14f,-.73f,-.03f,-.79f,0,-1);
                    curl.AddBezier(0,-1,-.08f,-.61f,-.64f,-.05f,-1,0);
                    g.FillPath(sea,curl);
                }
                g.Restore(corner);
            }
            g.Restore(clip);
        }
        foreach (float x in new float[] { 32,80 }) {
            using (var hole = Round(x-10,19,20,13,6))
            using (var shade = new SolidBrush(Color.FromArgb(14,60,171))) g.FillPath(shade,hole);
            float top = 8 * (1 - Out((ms - 75 - x) / 230));
            using (var ring = Round(x-6.5f,top,13,29-top,6.5f))
            using (var cyan = new LinearGradientBrush(new PointF(x-5,0),new PointF(x+6,29),
                Color.FromArgb(222,255,255),Color.FromArgb(93,198,255))) g.FillPath(cyan,ring);
        }
        float tick = Smooth((ms - 230) / 410);
        if (tick > 0) {
            using (var pen = new Pen(Color.White,14)) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                float a = Clamp(tick / .34f), b = Clamp((tick - .34f) / .66f);
                g.DrawLine(pen,30,70,30 + 18*a,70 + 18*a);
                if (b > 0) g.DrawLine(pen,48,88,48 + 37*b,88 - 38*b);
            }
        }
        g.Restore(transform);
    }

    internal static void Draw(Graphics g, Size size, float ms, float fade, bool dark)
    {
        var original = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color paper = Color.FromArgb(248,250,255);
        g.TranslateTransform(size.Width / 2f, size.Height / 2f);
        float scale = Math.Min(g.DpiX / 96f, Math.Min(size.Width / 320f, size.Height / 300f));
        g.ScaleTransform(scale,scale);
        DrawMark(g,ms);
        float textIn = Out((ms - 285) / 330);
        using (var font = new Font("Segoe UI",32,FontStyle.Bold,GraphicsUnit.Pixel))
        using (var ink = new SolidBrush(Mix(paper,Color.FromArgb(24,42,86),textIn)))
        using (var format = new StringFormat { Alignment=StringAlignment.Center }) {
            g.DrawString("WeekPlan",font,ink,0,31 + 9*(1-textIn),format);
        }
        for (int i=0; i<7; i++) {
            float t = Clamp((ms-385-68*i)/190);
            float bounce = (float)Math.Sin(t*Math.PI);
            float y = 94 - 5*bounce;
            if (ms > HoldUntil) y -= 3 * (float)Math.Pow(Math.Max(0, Math.Sin((ms-HoldUntil)/160 - i*.6)), 4);
            Color accent = Mix(Color.FromArgb(43,95,239),Color.FromArgb(27,196,174),i/6f);
            using (var ink = new SolidBrush(Mix(Color.FromArgb(220,228,246),accent,Smooth(t))))
                g.FillEllipse(ink,(i-3)*15-3,y-3,6,6);
        }
        using (var wash = new SolidBrush(Color.FromArgb((int)(255*(1-Out(ms/175))),paper)))
            g.FillRectangle(wash,-135,-140,270,280);
        g.Restore(original);
        if (fade > 0) {
            using (var veil = new SolidBrush(Color.FromArgb((int)(255*fade),
                dark ? Color.FromArgb(27,38,59) : Color.White)))
                g.FillRectangle(veil,0,0,size.Width,size.Height);
        }
    }
}
