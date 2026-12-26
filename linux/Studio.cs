using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using SkiaSharp;

/// The settings window, which the upstream apps call the Studio. It runs as its own process (from the
/// tray menu, or with --studio) so the cat can keep its X connection to itself. Everything is drawn with
/// Skia: character cards on the left, switches and sliders on the right. Changes land in settings.json,
/// and the running cat notices them within a second through Model.Poll().
static unsafe class Studio
{
    const int CW = 660, CH = 560;                          // the window's size in points, before scaling

    public static int Run()
    {
        var model = new Model();
        X11.Open();
        double S = X11.Scale();
        int W = (int)(CW * S), H = (int)(CH * S);
        var vis = X11.Argb();
        var cmap = X11.XCreateColormap(X11.Display, X11.Root, vis.visual, X11.AllocNone);
        var attr = new X11.WinAttr { background_pixel = 0, border_pixel = 0, colormap = cmap };
        var win = X11.XCreateWindow(X11.Display, X11.Root, 0, 0, (uint)W, (uint)H, 0, vis.depth, X11.InputOutput, vis.visual,
            X11.CWBackPixel | X11.CWBorderPixel | X11.CWColormap, ref attr);
        var gc = X11.XCreateGC(X11.Display, win, 0, IntPtr.Zero);
        X11.XStoreName(X11.Display, win, "Cat Cursor Studio");
        var title = Encoding.UTF8.GetBytes("Cat Cursor Studio");
        X11.XChangeProperty(X11.Display, win, X11.Atom("_NET_WM_NAME"), X11.Atom("UTF8_STRING"), 8, X11.PropModeReplace, title, title.Length);
        var hint = X11.XAllocClassHint();
        if (hint != IntPtr.Zero)
        {
            Marshal.WriteIntPtr(hint, Marshal.StringToHGlobalAnsi("cat-cursor"));
            Marshal.WriteIntPtr(hint, 8, Marshal.StringToHGlobalAnsi("CatCursor"));
            X11.XSetClassHint(X11.Display, win, hint);
        }
        var del = X11.Atom("WM_DELETE_WINDOW");
        X11.XSetWMProtocols(X11.Display, win, new[] { del }, 1);
        X11.XSelectInput(X11.Display, win, X11.ExposureMask | X11.ButtonPressMask | X11.ButtonReleaseMask | X11.PointerMotionMask | X11.StructureNotifyMask);
        X11.XMapWindow(X11.Display, win);
        X11.XFlush(X11.Display);

        using var surf = new Surface(W, H);
        // The XImage shares the surface's pixels and is dropped without freeing them.
        var image = X11.XCreateImage(X11.Display, vis.visual, (uint)vis.depth, X11.ZPixmap, 0, surf.bits, (uint)W, (uint)H, 32, W * 4);
        var ui = new View(model, S);
        ui.Dirty = true;
        var e = (X11.XEvent*)Marshal.AllocHGlobal(192);
        try
        {
            while (true)
            {
                bool got = false;
                while (X11.XPending(X11.Display) > 0)
                {
                    X11.XNextEvent(X11.Display, e); got = true;
                    var p = (X11.XPointerEvent*)e;
                    switch (p->type)
                    {
                        case X11.ClientMessage:
                            if (((X11.XClientMessageEvent*)e)->data[0] == (long)del.ToInt64()) goto done;
                            break;
                        case X11.DestroyNotify:
                            goto done;
                        case X11.ButtonPress:
                            ui.Click(p->x, p->y); break;
                        case X11.ButtonRelease:
                            ui.Release(); break;
                        case X11.MotionNotify:
                            ui.Move(p->x, p->y); break;
                        case X11.Expose:
                        case X11.ConfigureNotify:
                            ui.Dirty = true; break;
                    }
                }
                if (ui.Dirty)
                {
                    ui.Dirty = false;
                    using (var g = surf.Canvas) ui.Render(g);
                    X11.XPutImage(X11.Display, win, gc, image, 0, 0, 0, 0, (uint)W, (uint)H);
                    X11.XFlush(X11.Display);
                }
                if (!got) Thread.Sleep(12);
            }
        done: ;
        }
        finally
        {
            var im = (X11.XImage*)image; im->data = IntPtr.Zero;
            X11.XDestroyImage(image);
            X11.XDestroyWindow(X11.Display, win); X11.XFreeGC(X11.Display, gc);
            Marshal.FreeHGlobal((IntPtr)e);
        }
        model.Save();
        return 0;
    }

    /// Renders one frame of the window to a PNG, without a display. Same job as --sheet: something to look
    /// at on a machine that is not showing anything.
    public static void Shot(string path)
    {
        var model = new Model();
        using var surf = new Surface((int)(CW * 1.5), (int)(CH * 1.5));
        using (var g = surf.Canvas) new View(model, 1.5).Render(g);
        using var png = surf.Copy();
        using (var f = File.Create(path)) png.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    /// The widgets. Layout is rebuilt on every render, so hit testing always matches what is on screen.
    sealed class View
    {
        readonly Model model; readonly double S;
        public bool Dirty;
        readonly Dictionary<string, SKBitmap> heads = new();
        readonly List<(SKRect rect, string id)> hot = new();
        readonly Dictionary<string, SKRect> tracks = new();
        string drag, hover;

        static readonly SKColor Bg = new SKColor(244, 243, 240), Panel = new SKColor(252, 252, 251), CardBg = new SKColor(255, 255, 255),
            Line = new SKColor(224, 222, 218), Ink = new SKColor(40, 40, 42), Sub = new SKColor(115, 115, 120),
            Accent = new SKColor(240, 140, 46), AccentSoft = new SKColor(240, 140, 46, 45), Danger = new SKColor(198, 58, 48);

        static readonly Dictionary<string, (string zh, string en)> Names = new()
        {
            { "midnight", ("午夜", "Midnight") }, { "marmalade", ("橘子酱", "Marmalade") }, { "tuxedo", ("燕尾服", "Tuxedo") },
            { "calico", ("三花", "Calico") }, { "siamese", ("暹罗", "Siamese") }, { "smoke", ("烟灰", "Smoke") },
            { "fox", ("狐狸", "Fox") }, { "bunny", ("兔子", "Bunny") }, { "bear", ("小熊", "Bear") },
            { "puppy", ("小狗", "Puppy") }, { "santa", ("圣诞猫", "Santa Paws") }, { "frog", ("表情", "Emoji") },
        };

        public View(Model model, double S) { this.model = model; this.S = S; }

        SKBitmap Head(Style s)
        {
            int px = (int)(52 * S);
            if (heads.TryGetValue(s.id, out var b)) return b.Width == px ? b : heads[s.id] = Still.Head(s, px);
            return heads[s.id] = Still.Head(s, px);
        }

        string Name(Style s)
        {
            if (Names.TryGetValue(s.id, out var n)) return Ui.Zh ? n.zh : n.en;
            return s.name;
        }

        SKRect R(float x, float y, float w, float h) => new SKRect(x * (float)S, y * (float)S, (x + w) * (float)S, (y + h) * (float)S);

        /// Text at point coordinates, which are scaled here; `center`/`right` align on the scaled x.
        void Text(SKCanvas g, string s, float x, float y, float size, SKColor c, bool bold = false, bool right = false, bool center = false)
        {
            using var f = Ui.Font(size * (float)S, bold);
            float w = f.MeasureText(s);
            x *= (float)S; y *= (float)S;
            if (center) x -= w / 2; else if (right) x -= w;
            g.DrawText(s, x, y, f, new SKPaint { Color = c, IsAntialias = true });
        }

        /// Text at device coordinates, for centering inside rectangles that are already scaled.
        void TextD(SKCanvas g, string s, float x, float y, float size, SKColor c, bool center = false)
        {
            using var f = Ui.Font(size * (float)S);
            float w = f.MeasureText(s);
            if (center) x -= w / 2;
            g.DrawText(s, x, y, f, new SKPaint { Color = c, IsAntialias = true });
        }

        public void Render(SKCanvas g)
        {
            hot.Clear(); tracks.Clear();
            float Sf = (float)S;
            g.Clear(Bg);
            using (var panel = new SKPaint { Color = Panel })
            {
                g.DrawRect(0, 0, 292 * Sf, CH * Sf, panel);
                g.DrawRect(296 * Sf, 0, 4 * Sf, CH * Sf, panel);
            }

            // ---- left column: the characters ----------------------------------------------
            Text(g, Ui.T("样式", "Style"), 24, 40, 14, Ink, bold: true);
            var all = new List<Style>(model.All);
            int cap = 12;
            for (int i = 0; i < Math.Min(all.Count, cap); i++)
            {
                int col = i % 3, row = i / 3;
                Card(g, all[i], 24 + col * 90, 56 + row * 100, all[i].id == model.set.selected);
            }
            if (all.Count > cap)
            {
                var r = R(24 + 2 * 90, 56 + 3 * 100, 80, 92);
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.4f * Sf, Color = Line, PathEffect = SKPathEffect.CreateDash(new float[] { 4 * Sf, 4 * Sf }, 0) })
                    g.DrawRoundRect(r, 8 * Sf, 8 * Sf, p);
                TextD(g, "+" + (all.Count - cap), r.MidX, r.MidY + 5 * Sf, 12, Sub, center: true);
            }

            // ---- right column: the switches and sliders ------------------------------------
            float x = 316, w = CW - x - 24;
            Text(g, Ui.T("设置外观", "Settings"), x, 40, 14, Ink, bold: true);
            float y = 64;
            Row(g, "enabled", Ui.T("开启猫猫", "Turn on"), x, y, w); y += 34;
            Row(g, "hidePointer", Ui.T("隐藏系统鼠标箭头", "Hide the system arrow"), x, y, w); y += 34;
            Row(g, "showDot", Ui.T("点击位置显示小圆点", "Show a dot at the pointer"), x, y, w); y += 34;
            Row(g, "hideTyping", Ui.T("打字时让到一边", "Step aside while typing"), x, y, w); y += 34;
            Row(g, "naps", Ui.T("离开时打盹", "Nap when you are away"), x, y, w); y += 34;
            Row(g, "sounds", Ui.T("音效", "Sound effects"), x, y, w); y += 34;
            Row(g, "atLogin", Ui.T("登录时自动打开", "Open at login"), x, y, w); y += 46;
            Slider(g, "size", Ui.T("大小", "Size"), x, y, w); y += 56;
            Slider(g, "opacity", Ui.T("不透明度", "Opacity"), x, y, w); y += 56;
            Slider(g, "volume", Ui.T("音量", "Volume"), x, y, w); y += 50;

            // the quit button
            quitRect = R(x, y, w, 36);
            bool qh = hover == "quit";
            using (var b = new SKPaint { IsAntialias = true, Color = qh ? new SKColor(198, 58, 48) : new SKColor(198, 58, 48, 210) })
                g.DrawRoundRect(quitRect, 10 * Sf, 10 * Sf, b);
            TextD(g, Ui.T("退出 Cat Cursor", "Quit Cat Cursor"), quitRect.MidX, quitRect.MidY + 5 * Sf, 12.5f, new SKColor(255, 255, 255), center: true);
            hot.Add((quitRect, "quit"));
        }
        SKRect quitRect;

        void Card(SKCanvas g, Style st, float x, float y, bool selected)
        {
            var r = R(x, y, 80, 92);
            using (var p = new SKPaint { IsAntialias = true, Color = selected ? AccentSoft : CardBg })
                g.DrawRoundRect(r, 8 * (float)S, 8 * (float)S, p);
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (selected ? 2 : 1) * (float)S, Color = selected ? Accent : Line })
                g.DrawRoundRect(r, 8 * (float)S, 8 * (float)S, p);
            var b = Head(st);
            var img = R(x + 14, y + 6, 52, 52);
            g.DrawBitmap(b, img, new SKPaint { IsAntialias = true });
            TextD(g, Name(st), r.MidX, (y + 78) * (float)S, 10.5f, selected ? Ink : Sub, center: true);
            hot.Add((r, "style:" + st.id));
        }

        void Row(SKCanvas g, string id, string label, float x, float y, float w)
        {
            Text(g, label, x + 30, y + 14, 12.5f, Ink);
            Check(g, R(x, y + 4, 16, 16), Val(id));
            hot.Add((R(x, y, w, 26), id));
        }

        void Check(SKCanvas g, SKRect r, bool on)
        {
            float s = (float)S;
            using (var p = new SKPaint { IsAntialias = true, Color = on ? Accent : CardBg })
                g.DrawRoundRect(r, 5 * s, 5 * s, p);
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.4f * s, Color = on ? Accent : Line })
                g.DrawRoundRect(r, 5 * s, 5 * s, p);
            if (on)
            {
                var mark = new SKPath();
                mark.MoveTo(r.Left + 3.5f * s, r.MidY); mark.LineTo(r.MidX - 1 * s, r.Bottom - 4.5f * s); mark.LineTo(r.Right - 3.5f * s, r.Top + 4.5f * s);
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2 * s, Color = new SKColor(255, 255, 255), StrokeCap = SKStrokeCap.Round })
                    g.DrawPath(mark, p);
            }
        }

        void Slider(SKCanvas g, string id, string label, float x, float y, float w)
        {
            Text(g, label, x, y + 12, 12.5f, Ink);
            Text(g, Value(id), x + w, y + 12, 12.5f, Sub, right: true);
            float Sf = (float)S;
            var track = new SKRect(x * Sf, (y + 26) * Sf, (x + w) * Sf, (y + 30) * Sf);
            var (min, max) = Range(id);
            double k = (Get(id) - min) / (max - min);
            var fill = new SKRect(track.Left, track.Top, track.Left + (float)(track.Width * Math.Max(0, Math.Min(1, k))), track.Bottom);
            using (var p = new SKPaint { IsAntialias = true, Color = Line }) g.DrawRoundRect(track, 2 * Sf, 2 * Sf, p);
            using (var p = new SKPaint { IsAntialias = true, Color = Accent }) g.DrawRoundRect(fill, 2 * Sf, 2 * Sf, p);
            float kx = fill.Right;
            using (var p = new SKPaint { IsAntialias = true, Color = Accent }) g.DrawCircle(kx, track.MidY, 7 * Sf, p);
            using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f * Sf, Color = new SKColor(255, 255, 255) }) g.DrawCircle(kx, track.MidY, 7 * Sf, p);
            tracks[id] = track;
            hot.Add((new SKRect(track.Left, track.Top - 12 * Sf, track.Right, track.Bottom + 12 * Sf), id));
        }

        bool Val(string id) => id switch
        {
            "enabled" => model.set.enabled, "hidePointer" => model.set.hidePointer, "showDot" => model.set.showDot,
            "hideTyping" => model.set.hideTyping, "naps" => model.set.naps, "sounds" => model.set.sounds,
            "atLogin" => model.AtLogin, _ => false,
        };
        (double min, double max) Range(string id) => id switch { "size" => (36.0, 150.0), "opacity" => (0.3, 1.0), _ => (0.05, 1.0) };
        double Get(string id) => id switch { "size" => model.set.size, "opacity" => model.set.opacity, _ => model.set.soundVolume };
        string Value(string id) => id switch
        {
            "size" => Math.Round(Get(id)) + " px",
            "opacity" => Math.Round(Get(id) * 100) + "%",
            _ => Math.Round(Get(id) * 100) + "%",
        };

        void Set(string id, double v)
        {
            v = Math.Max(Range(id).min, Math.Min(Range(id).max, v));
            if (id == "size") model.set.size = Math.Round(v);
            else if (id == "opacity") model.set.opacity = v;
            else if (id == "volume") model.set.soundVolume = v;
        }

        void Toggle(string id)
        {
            switch (id)
            {
                case "enabled": model.Toggle(!model.set.enabled); return;
                case "atLogin": model.AtLogin = !model.AtLogin; return;
                case "hidePointer": model.set.hidePointer = !model.set.hidePointer; break;
                case "showDot": model.set.showDot = !model.set.showDot; break;
                case "hideTyping": model.set.hideTyping = !model.set.hideTyping; break;
                case "naps": model.set.naps = !model.set.naps; break;
                case "sounds": model.set.sounds = !model.set.sounds; break;
            }
            model.SaveSoon();
        }

        string Hit(int px, int py)
        {
            var p = new SKPoint(px, py);
            for (int i = hot.Count - 1; i >= 0; i--) if (hot[i].rect.Contains(p)) return hot[i].id;
            return null;
        }

        public void Click(int px, int py)
        {
            var id = Hit(px, py);
            if (id == null) return;
            if (id == "quit") QuitCat();
            else if (id.StartsWith("style:")) model.Select(id.Substring(6));
            else if (tracks.ContainsKey(id)) { drag = id; Set(id, ValueAt(id, px)); }
            else Toggle(id);
            Dirty = true;
        }
        public void Release() { if (drag != null) { model.SaveSoon(); drag = null; Dirty = true; } }
        public void Move(int px, int py)
        {
            if (drag != null) { Set(drag, ValueAt(drag, px)); Dirty = true; }
            var h = Hit(px, py);
            if (h != hover) { hover = h; Dirty = true; }
        }
        double ValueAt(string id, int px)
        {
            var t = tracks[id];
            double k = Math.Max(0, Math.Min(1, (px - t.Left) / Math.Max(1, t.Width)));
            var (min, max) = Range(id);
            return min + k * (max - min);
        }

        [DllImport("libc.so.6")] static extern int kill(int pid, int sig);
        void QuitCat()
        {
            foreach (var p in Process.GetProcessesByName("CatCursor"))
                if (p.Id != Environment.ProcessId)
                    try { kill(p.Id, 15); p.Dispose(); } catch (Exception) { }
        }
    }
}
