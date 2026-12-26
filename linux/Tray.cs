using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using SkiaSharp;

/// The icon in the system tray, plus the menu that opens from it. The classic XEmbed tray protocol is
/// used, which KDE, Xfce, MATE, Cinnamon and LXQt show natively; GNOME only does with a tray extension.
/// Runs on its own thread with its own X connection, because the cat's thread owns the other one.
static unsafe class Tray
{
    public static string WantKey;                 // the style the current head was drawn for
    public static volatile SKBitmap Head;         // the cat's thread swaps in a freshly drawn head
    public static int HeadPx = 28;

    static readonly Dictionary<string, SKBitmap> cache = new Dictionary<string, SKBitmap>();

    /// Called from the cat thread whenever the style has changed. Heads are cached, because every style is
    /// drawn the same way each time and the pictures are tiny.
    public static void Update(string key, Func<SKBitmap> draw)
    {
        lock (cache)
        {
            if (!cache.TryGetValue(key, out var b))
            {
                if (cache.Count > 40)
                {
                    foreach (var kv in cache) if (kv.Value != Head) kv.Value.Dispose();
                    cache.Clear();
                }
                cache[key] = b = draw();
            }
            Head = b; WantKey = key;
        }
    }

    const string X = "libX11.so.6";
    [DllImport(X)] static extern IntPtr XOpenDisplay(string name);
    [DllImport(X)] static extern int XDefaultScreen(IntPtr d);
    [DllImport(X)] static extern IntPtr XRootWindow(IntPtr d, int screen);
    [DllImport(X)] static extern int XDisplayWidth(IntPtr d, int screen);
    [DllImport(X)] static extern int XDisplayHeight(IntPtr d, int screen);
    [DllImport(X)] static extern IntPtr XInternAtom(IntPtr d, string name, bool only);
    [DllImport(X)] static extern IntPtr XGetSelectionOwner(IntPtr d, IntPtr atom);
    [DllImport(X)] static extern int XReparentWindow(IntPtr d, IntPtr w, IntPtr parent, int x, int y);
    [DllImport(X)] static extern int XMapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] static extern int XUnmapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] static extern int XSelectInput(IntPtr d, IntPtr w, long mask);
    [DllImport(X)] static extern int XPending(IntPtr d);
    [DllImport(X)] static extern int XNextEvent(IntPtr d, X11.XEvent* e);
    [DllImport(X)] static extern int XFlush(IntPtr d);
    [DllImport(X)] static extern int XChangeProperty(IntPtr d, IntPtr w, IntPtr prop, IntPtr type, int format, int mode, long[] data, int count);
    [DllImport(X)] static extern int XTranslateCoordinates(IntPtr d, IntPtr src, IntPtr dest, int srcX, int srcY, out int destX, out int destY, out IntPtr child);
    [DllImport(X)] static extern int XGrabPointer(IntPtr d, IntPtr w, bool owner, uint mask, int a, int b, IntPtr confine, IntPtr cursor, uint time);
    [DllImport(X)] static extern int XUngrabPointer(IntPtr d, uint time);
    [DllImport("libc.so.6")] static extern int kill(int pid, int sig);

    static Model model; static IntPtr dpy, root; static int screen; static double S = 1;
    static Ui.WinCanvas icon, menu; static IntPtr traySel, embedInfo;
    static IntPtr owner; static long lastLook; static bool mapped;
    static readonly List<(string label, bool on, Action run)> items = new();
    static readonly List<(int idx, float y, float h)> rows = new();
    static (int w, int h) size; static int hover = -1; static bool open;
    static SKBitmap lastBmp; static bool lastDim;

    public static void Start(Model m)
    {
        model = m;
        new Thread(() => { try { Loop(); } catch (Exception e) { Program.Oops(e); } }) { IsBackground = true, Name = "tray" }.Start();
    }

    static void Loop()
    {
        dpy = XOpenDisplay(null);
        if (dpy == IntPtr.Zero) return;                       // no X at all: the tray is optional, stay quiet
        screen = XDefaultScreen(dpy); root = XRootWindow(dpy, screen);
        S = Ui.Scale(dpy);
        traySel = XInternAtom(dpy, "_NET_SYSTEM_TRAY_S" + screen, false);
        embedInfo = XInternAtom(dpy, "_XEMBED_INFO", false);
        int px = (int)Math.Max(22, Math.Min(44, Math.Round(26 * S)));
        icon = new Ui.WinCanvas(dpy, screen, root, 0, 0, px, px, false, X11.ButtonPressMask | X11.StructureNotifyMask | X11.ExposureMask);
        HeadPx = px;
        long[] info = { 0, 1 };                               // XEmbed version 0, XEMBED_MAPPED
        XChangeProperty(dpy, icon.Win, embedInfo, embedInfo, 32, X11.PropModeReplace, info, 2);
        XFlush(dpy);

        var ev = stackalloc X11.XEvent[1];
        while (true)
        {
            Look();
            while (XPending(dpy) > 0) { XNextEvent(dpy, ev); Handle(ev); }
            Draw();
            Thread.Sleep(40);
        }
    }

    /// Finds the tray manager, or notices that the old one has gone. The selection owner is the tray's
    /// window; when a tray exits, its children are handed back to the root, so the icon has to be hidden
    /// until the next manager shows up.
    static void Look()
    {
        long now = Environment.TickCount64;
        if (now - lastLook < 2000) return;
        lastLook = now;
        var o = XGetSelectionOwner(dpy, traySel);
        if (o == owner) return;
        owner = o;
        if (owner == IntPtr.Zero)
        {
            if (mapped) { icon.Show(false); mapped = false; }
            return;
        }
        // _XEMBED_INFO is already on the window, so the tray reads it when the icon is reparented in.
        XReparentWindow(dpy, icon.Win, owner, 0, 0);
        XMapWindow(dpy, icon.Win);
        mapped = true;
        Draw(true);
        XFlush(dpy);
    }

    static void Handle(X11.XEvent* e)
    {
        var p = (X11.XPointerEvent*)e;
        int type = p->type;
        if (p->window == icon.Win)
        {
            if (type == X11.ButtonPress) { if (open) Close(); else OpenMenu(); }
            else if (type == X11.ConfigureNotify)
            {
                var c = (X11.XConfigureEvent*)e;
                if (c->width > 0 && c->height > 0 && (c->width != icon.W || c->height != icon.H))
                {
                    icon.W = c->width; icon.H = c->height;
                    Draw(true);
                }
            }
            else if (type == X11.Expose) Draw(true);
        }
        else if (menu != null && open && p->window == menu.Win)
        {
            if (type == X11.MotionNotify)
            {
                int sel = Item(p->x, p->y);
                if (sel != hover) { hover = sel; DrawMenu(); }
            }
            else if (type == X11.ButtonPress)
            {
                int sel = Item(p->x, p->y);
                Close();
                if (sel >= 0 && items[sel].run != null) try { items[sel].run(); } catch (Exception ex) { Program.Oops(ex); }
            }
        }
    }

    static void OpenMenu()
    {
        bool on = model.set.enabled;
        items.Clear();
        items.Add((Ui.T("开启猫猫", "Turn on"), on, () => model.Toggle(true)));
        items.Add((Ui.T("关闭猫猫", "Turn off"), !on, () => model.Toggle(false)));
        items.Add((Ui.T("自定义…", "Customize…"), false, () => { try { Process.Start(new ProcessStartInfo(Program.Exe, "--studio") { UseShellExecute = false }); } catch (Exception e) { Program.Oops(e); } }));
        items.Add((Ui.T("音效", "Sound effects"), model.set.sounds, () => { model.set.sounds = !model.set.sounds; model.SaveSoon(); }));
        items.Add((Ui.T("登录时自动打开", "Open at login"), model.AtLogin, () => model.AtLogin = !model.AtLogin));
        items.Add((null, false, null));                       // separator
        items.Add((Ui.T("退出 Cat Cursor", "Quit Cat Cursor"), false, Quit));

        float line = 36 * (float)S, sep = 9 * (float)S, pad = 8 * (float)S;
        float wide = 0;
        using (var f = Ui.Font(13 * (float)S))
            foreach (var it in items)
                if (it.label != null) wide = Math.Max(wide, f.MeasureText(it.label));
        float w = Math.Max(150 * (float)S, wide + 46 * (float)S);
        rows.Clear(); float y = pad;
        for (int i = 0; i < items.Count; i++)
        {
            float h = items[i].label == null ? sep : line;
            rows.Add((i, y, h)); y += h;
        }
        size = ((int)w, (int)(pad * 2 + y - pad));

        if (menu == null) menu = new Ui.WinCanvas(dpy, screen, root, 0, 0, size.w, size.h, false,
            X11.ButtonPressMask | X11.ButtonReleaseMask | X11.PointerMotionMask | X11.ExposureMask);
        menu.Canvas(size.w, size.h);
        XTranslateCoordinates(dpy, icon.Win, root, 0, 0, out int ix, out int iy, out _);
        int x = Math.Max(4, Math.Min(ix, XDisplayWidth(dpy, screen) - size.w - 4));
        int my = iy + icon.H + 4;
        if (my + size.h > XDisplayHeight(dpy, screen) - 4) my = Math.Max(4, iy - size.h - 4);
        menu.Move(x, my);
        hover = -1; open = true;
        DrawMenu();
        menu.Show(true);
        XGrabPointer(dpy, menu.Win, true, (uint)(X11.ButtonPressMask | X11.ButtonReleaseMask | X11.PointerMotionMask), 1, 1, IntPtr.Zero, IntPtr.Zero, 0);
    }

    static void Close()
    {
        open = false;
        if (menu != null) menu.Show(false);
        XUngrabPointer(dpy, 0);
    }

    /// Which menu row the pointer is on, or -1 when it is on the padding or a separator.
    static int Item(int x, int y)
    {
        if (x < 0 || x > size.w) return -1;
        float fy = y;
        foreach (var (idx, ry, rh) in rows)
            if (fy >= ry && fy < ry + rh) return idx;
        return -1;
    }

    static void DrawMenu()
    {
        var s = menu.Canvas(size.w, size.h);
        s.Clear();
        using (var g = s.Canvas)
        {
            float Sf = (float)S;
            var bg = new SKColor(250, 250, 248, 248);
            var line = new SKColor(224, 222, 218);
            var ink = new SKColor(38, 38, 40);
            var frame = new SKPaint { IsAntialias = true, Color = bg };
            g.DrawRoundRect(0, 0, size.w, size.h, 10 * Sf, 10 * Sf, frame);
            using (var border = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = line })
                g.DrawRoundRect(0.5f, 0.5f, size.w - 1, size.h - 1, 10 * Sf, 10 * Sf, border);
            using var f = Ui.Font(13 * Sf);
            foreach (var (idx, y, h) in rows)
            {
                if (items[idx].label == null)
                {
                    using var rule = new SKPaint { Color = line };
                    g.DrawRect(10 * Sf, y + h / 2, size.w - 20 * Sf, 1, rule);
                    continue;
                }
                if (idx == hover)
                    using (var hi = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 22) })
                        g.DrawRoundRect(6 * Sf, y + 2, size.w - 12 * Sf, h - 4, 8 * Sf, 8 * Sf, hi);
                var col = idx == hover ? ink : (items[idx].on ? ink : new SKColor(90, 90, 95));
                g.DrawText(items[idx].label, 28 * Sf, y + h / 2 + 4.5f * Sf, f, new SKPaint { Color = col, IsAntialias = true });
                if (items[idx].on)
                {
                    using var dot = new SKPaint { IsAntialias = true, Color = Style.Rgb("F08C2E") };
                    g.DrawCircle(15 * Sf, y + h / 2, 3.5f * Sf, dot);
                }
            }
        }
        menu.Present();
    }

    /// Draws the head that the cat's thread handed over, dimmed when the cat is off. When there is no head
    /// yet (or the cat cannot draw at all) a plain silhouette stands in.
    static void Draw(bool force = false)
    {
        var bmp = Head;
        bool dim = !model.set.enabled;
        if (!force && bmp == lastBmp && dim == lastDim && icon.Surf != null && icon.Surf.w == icon.W && icon.Surf.h == icon.H) return;
        lastBmp = bmp; lastDim = dim;
        if (!mapped) return;
        var s = icon.Canvas(icon.W, icon.H);
        s.Clear();
        using (var g = s.Canvas)
        {
            if (bmp == null) Silhouette(g, icon.W, icon.H);
            else g.DrawBitmap(bmp, new SKRect(0, 0, icon.W, icon.H), new SKPaint { IsAntialias = true, Color = dim ? new SKColor(0, 0, 0, 110) : new SKColor(255, 255, 255, 255) });
        }
        icon.Present();
    }

    static void Silhouette(SKCanvas g, int w, int h)
    {
        using var p = new SKPaint { Color = new SKColor(138, 138, 145, 235), IsAntialias = true };
        float cx = w / 2f, cy = h * 0.62f, r = w * 0.30f;
        var ear = new SKPath();
        ear.MoveTo(cx - r * 0.9f, cy - r * 0.3f); ear.LineTo(cx - r * 0.5f, cy - r * 1.5f); ear.LineTo(cx - r * 0.02f, cy - r * 0.72f); ear.Close();
        ear.MoveTo(cx + r * 0.9f, cy - r * 0.3f); ear.LineTo(cx + r * 0.5f, cy - r * 1.5f); ear.LineTo(cx + r * 0.02f, cy - r * 0.72f); ear.Close();
        g.DrawPath(ear, p);
        g.DrawCircle(cx, cy, r, p);
    }

    /// Asks the other CatCursor process to stop; the runtime turns SIGTERM into a clean exit, and the
    /// pointer comes back through ProcessExit.
    static void Quit()
    {
        foreach (var p in Process.GetProcessesByName("CatCursor"))
            if (p.Id != Environment.ProcessId)
                try { kill(p.Id, 15); p.Dispose(); } catch (Exception) { }
    }
}
