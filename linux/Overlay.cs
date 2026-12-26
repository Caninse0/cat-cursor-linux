using System;
using System.Threading;

/// The cat on the screen. Runs on its own thread, so nothing else can make it stutter.
sealed unsafe class Overlay
{
    readonly Model model; Thread thread; volatile bool stop;
    public Follower follower;
    public Exception failed;

    public Overlay(Model m) { model = m; }

    public void Start()
    {
        if (thread != null) return;
        stop = false;
        thread = new Thread(() => { try { Loop(); } catch (Exception e) { failed = e; X11.RestorePointer(); Program.Oops(e); } }) { IsBackground = true, Name = "cat" };
        thread.Start();
    }
    public void Stop() { if (thread == null) return; stop = true; if (Thread.CurrentThread != thread) thread.Join(3000); thread = null; X11.RestorePointer(); }

    void Loop()
    {
        X11.Open();
        using (var win = new Layer(false)) using (var dot = new Layer(false)) using (var ears = new Ears())
        {
            follower = new Follower();
            X11.Pointer(out int px, out int py, out _);double S = X11.Scale(), before = 0, slow = 1, raise = 0, fade = 1;
            follower.jump(new P2(px / S + 60, -py / S + 30));
            win.Canvas(8, 8);dot.Canvas(8, 8);dot.Show(true);long arrowPrint = X11.ArrowFingerprint(); bool busy = false, away = false, typing = false, swapped = false; double volume = -1; double? said = null;
            bool catShown = true, dotShown = true; int dotRaise = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!stop)
            {
                ears.Drain();
                double now = clock.Elapsed.TotalSeconds, dt = Math.Max(0.001, Math.Min(0.05, now - before)); before = now; slow += dt; raise += dt;
                X11.Pointer(out px, out py, out uint buttons, out IntPtr rootChild);

                if (slow > 0.2)     // things that only need checking a few times a second
                {
                    slow = 0;
                    double s2 = X11.Scale(); if (Math.Abs(s2 - S) > 0.001) { follower.jump(new P2(follower.pos.x * S / s2, follower.pos.y * S / s2)); S = s2; }
                    var map = new byte[3]; X11.XGetPointerMapping(X11.Display, map, 3); swapped = map.Length >= 3 && map[0] == 3;
                    var v = Volume.Read(); if (v >= 0 && volume >= 0 && Math.Abs(v - volume) > 0.004) said = v; volume = v;
                    away = X11.Fullscreen();
                    // If the desktop itself ever shows the pointer, that is the arrow for certain, and it also
                    // picks up a change of cursor theme without having to move the pointer on purpose.
                    if (rootChild == IntPtr.Zero) arrowPrint = X11.Fingerprint();
                    // the tray icon needs a head of the current style; draw it here, where the GL context lives
                    if (model.Current.Key != Tray.WantKey) { var st = model.Current; Tray.Update(st.Key, () => Still.Head(st, Tray.HeadPx)); }
                }

                bool left = (buttons & 1) != 0, middle = (buttons & 2) != 0, right = (buttons & 4) != 0;
                var m = new MouseSample
                {
                    p = new P2(px / S, -py / S),
                    left = swapped ? right : left, right = swapped ? left : right, other = middle,
                    leftClicks = swapped ? ears.right : ears.left, rightClicks = swapped ? ears.left : ears.right, otherClicks = ears.other,
                    scroll = ears.scroll, volume = said is double sd ? (float)sd : (float?)null, busy = busy, small = false
                };
                said = null;
                // Something was typed if a key went down and the mouse did nothing. No key is ever read.
                if (ears.keys > 0 && model.set.hideTyping && follower.idle > 0.3) typing = true;
                ears.left = ears.right = ears.other = ears.events = ears.keys = 0; ears.scroll = 0;

                double k = model.set.size / 100; follower.size = k; follower.allowSleep = model.set.naps;
                var was = follower.pos; follower.step(dt, m);
                if (follower.cue is Act cue) model.Sound(cue);
                if (follower.idle < 0.05) typing = false;

                // GNOME Shell puts its own menus and banners above every X window, so the cat cannot be drawn over
                // them. The real pointer is handed back there, and the cat steps aside.
                bool overShell = X11.PointerOverShell(rootChild);
                bool aside = away || overShell;

                // Hide the real arrow, and draw a dot in its place so the pointer is still findable.
                bool hide = model.set.hidePointer && !aside;
                if (hide) { if (raise > 2) X11.HidePointer(); } else X11.RestorePointer();

                fade += ((typing || aside ? 0 : 1) - fade) * (1 - Math.Exp(-10 * dt));
                double z = S * k * follower.shrink, x0 = follower.pos.x * S - Rig.OriginX * z, y0 = -follower.pos.y * S + Rig.OriginY * z;
                int left2 = (int)Math.Floor(x0), bottom = (int)Math.Ceiling(y0), w = (int)Math.Ceiling(Rig.CanvasW * z) + 1, h = (int)Math.Ceiling(Rig.CanvasH * z) + 1;
                if (fade > 0.01)
                {
                    var c = win.Canvas(w, h);
                    Still.Live(c, follower.anim, model.Current, (float)z, (float)((left2 - x0) / z), (float)((y0 - bottom) / z));
                    win.Show(true);            // it may have been taken off the screen while the cat was hiding
                    win.Present(left2, bottom - h);
                    catShown = true;
                }
                else if (catShown) { win.Show(false); catShown = false; }

                // The dot, or the real pointer's picture when it is not the plain arrow (text, hand, resize).
                // It stays up whenever the real pointer is hidden, so the mouse can always be found.
                if (hide && model.set.showDot) { DrawPointer(dot, px, py, S, arrowPrint); dotShown = true; }
                else if (dotShown) { dot.Show(false); dotShown = false; }

                if (raise > 2) { raise = 0; win.Raise(); dot.Raise(); dotRaise = 0; }
                // The dot is small and clicks fall through it, so it is lifted above pop-up menus that opened
                // after the last full raise. That keeps the mouse findable on top of a menu.
                else if (dotShown && ++dotRaise >= 15) { dotRaise = 0; dot.Raise(); }

                // Napping costs next to nothing: drop the frame rate when little is happening.
                bool quiet = follower.idle > 1.5 && M.hypot(follower.pos.x - was.x, follower.pos.y - was.y) < 0.05;
                if (follower.anim.act == Act.sleep && follower.idle > 45 || fade < 0.01) Thread.Sleep(55);
                else if (quiet) Thread.Sleep(26);
                else Thread.Sleep(8);
            }
        }
        X11.RestorePointer();
    }

    /// Draws either a small dot or the current system pointer's own picture at the pointer's place.
    void DrawPointer(Layer dot, int px, int py, double S, long arrowPrint)
    {
        int n = Math.Max(16, (int)(32 * S));
        var img = X11.CursorPicture();
        if (img != null)
        {
            try
            {
                // Not the plain arrow: show the real pointer so its meaning (text, hand, resize) is not lost.
                long now = X11.Fingerprint(img);
                if (arrowPrint != 0 && now != arrowPrint && now != 0 && img->width > 0 && img->height > 0)
                {
                    // The picture has to be at least as big as the pointer, or it gets cut off at the edge.
                    int side = Math.Max(n, Math.Max(img->width, img->height));
                    var c = dot.Canvas(side, side); c.Clear();
                    var px4 = (uint*)c.bits;
                    for (int y = 0; y < img->height; y++)
                        for (int x = 0; x < img->width; x++)
                            px4[y * c.w + x] = X11.Pixel(img, y * img->width + x);
                    int hotX = img->xhot, hotY = img->yhot;
                    dot.Show(true);
                    dot.Present(px - hotX, py - hotY);
                    return;
                }
            }
            finally { X11.XFree((IntPtr)img); }
        }
        var d = dot.Canvas(n, n); d.Clear();
        using (var g = d.Canvas)
        {
            float r = 4.5f * (float)S, mid = n / 2f;
            g.DrawCircle(mid, mid, r, new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true });
            g.DrawCircle(mid, mid, r - 1.5f * (float)S, new SkiaSharp.SKPaint { Color = new SkiaSharp.SKColor(64, 64, 64), IsAntialias = true });
        }
        dot.Show(true);
        dot.Present(px - n / 2, py - n / 2);
    }
}

/// The system's output volume, for the cat's "you changed the volume" reaction.
static class Volume
{
    static double last = -1; static long tried;
    /// 0 to 1, or -1 when it cannot be read.
    public static double Read()
    {
        long now = Environment.TickCount64;
        if (now - tried < 200) return last;
        tried = now;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("wpctl", "get-volume @DEFAULT_AUDIO_SINK@") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string text = p.StandardOutput.ReadToEnd(); p.WaitForExit(1500);
                // "Volume: 0.42" or "Volume: 0.42 [MUTED]"
                int at = text.IndexOf(':');
                if (at >= 0 && double.TryParse(text.Substring(at + 1).Trim().Split(' ')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
                    return last = Math.Max(0, Math.Min(1, v));
            }
        }
        catch (Exception) { }
        return last;
    }
}
