using System;
using System.Runtime.InteropServices;
using SkiaSharp;

/// Shared ground for the parts of the app that own a window of their own: a picture that can be blitted
/// into an X window, a font that can show Chinese when the machine has one, and the few labels the tray
/// and the Studio window use. The tray and the Studio each have their own X connection, so every call
/// here takes the display as an argument instead of using the cat's shared one.
static unsafe class Ui
{
    public static readonly bool Zh = (Environment.GetEnvironmentVariable("LANG") ?? "").ToLowerInvariant().Contains("zh");
    public static string T(string zh, string en) => Zh ? zh : en;

    public static double Scale(IntPtr dpy)
    {
        try
        {
            var p = XGetDefault(dpy, "Xft", "dpi");
            var s = p == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(p);
            if (s != null && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dpi) && dpi > 0) return dpi / 96.0;
        }
        catch (Exception) { }
        return 1;
    }

    /// A typeface that can actually show Chinese. fontconfig's default answer often cannot, and the text
    /// would come out as boxes; ask for a known CJK family and keep it only when the answer really is one.
    public static SKTypeface Face
    {
        get
        {
            if (face == null)
            {
                if (Zh) foreach (var n in new[] { "Noto Sans CJK SC", "Source Han Sans SC", "WenQuanYi Micro Hei", "AR PL UMing CN" })
                    {
                        var t = SKFontManager.Default.MatchFamily(n);
                        var f = t == null ? null : t.FamilyName ?? "";
                        if (f.Contains("CJK") || f.Contains("Han") || f.Contains("WenQuanYi") || f.Contains("UMing")) { face = t; break; }
                    }
                if (face == null) face = SKTypeface.Default;
            }
            return face;
        }
    }
    static SKTypeface face;

    public static SKFont Font(float size, bool bold = false)
    {
        var t = bold ? (boldFace ??= SKTypeface.FromFamilyName(Face.FamilyName, SKFontStyle.Bold)) : Face;
        return new SKFont(t, size) { Edging = SKFontEdging.Antialias };
    }
    static SKTypeface boldFace;

    const string X = "libX11.so.6";
    [DllImport(X)] static extern IntPtr XGetDefault(IntPtr d, string program, string option);
    [DllImport(X)] static extern int XMatchVisualInfo(IntPtr d, int screen, int depth, int klass, out X11.VisualInfo info);
    [DllImport(X)] static extern IntPtr XCreateColormap(IntPtr d, IntPtr w, IntPtr visual, int alloc);
    [DllImport(X)] static extern IntPtr XCreateWindow(IntPtr d, IntPtr parent, int x, int y, uint w, uint h, uint border, int depth, uint klass, IntPtr visual, ulong mask, ref X11.WinAttr attr);
    [DllImport(X)] static extern int XDestroyWindow(IntPtr d, IntPtr w);
    [DllImport(X)] static extern int XMapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] static extern int XUnmapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] static extern int XMoveResizeWindow(IntPtr d, IntPtr w, int x, int y, uint width, uint height);
    [DllImport(X)] static extern IntPtr XCreateGC(IntPtr d, IntPtr draw, ulong mask, IntPtr attr);
    [DllImport(X)] static extern int XFreeGC(IntPtr d, IntPtr gc);
    [DllImport(X)] static extern IntPtr XCreateImage(IntPtr d, IntPtr visual, uint depth, int format, int offset, IntPtr data, uint w, uint h, int pad, int bytes);
    [DllImport(X)] static extern int XPutImage(IntPtr d, IntPtr draw, IntPtr gc, IntPtr image, int sx, int sy, int dx, int dy, uint w, uint h);
    [DllImport(X)] static extern void XDestroyImage(IntPtr image);
    [DllImport(X)] static extern int XFlush(IntPtr d);

    /// One 32-bit window with a Skia surface that can be drawn into and blitted to the screen. Used by the
    /// tray icon, the pop-up menu and the Studio window; `managed` keeps the window manager's decorations.
    public sealed class WinCanvas : IDisposable
    {
        public IntPtr Win; public Surface Surf;
        readonly IntPtr dpy, gc, cmap; IntPtr image; readonly X11.VisualInfo vis;
        public int W, H;

        public WinCanvas(IntPtr dpy, int screen, IntPtr parent, int x, int y, int w, int h, bool managed, long events)
        {
            this.dpy = dpy; W = w; H = h;
            XMatchVisualInfo(dpy, screen, 32, X11.TrueColor, out vis);
            cmap = XCreateColormap(dpy, parent, vis.visual, X11.AllocNone);
            var attr = new X11.WinAttr { background_pixel = 0, border_pixel = 0, colormap = cmap, event_mask = events };
            ulong mask = X11.CWBackPixel | X11.CWBorderPixel | X11.CWColormap | X11.CWEventMask;
            if (!managed) { attr.override_redirect = 1; mask |= X11.CWOverrideRedirect; }
            Win = XCreateWindow(dpy, parent, x, y, (uint)w, (uint)h, 0, vis.depth, X11.InputOutput, vis.visual, mask, ref attr);
            gc = XCreateGC(dpy, Win, 0, IntPtr.Zero);
        }

        /// The drawing surface, remade when the size changes. The XImage is told the bytes per line and the
        /// pixel memory stays ours: XDestroyImage would free it.
        public Surface Canvas(int w, int h)
        {
            if (Surf != null && Surf.w == w && Surf.h == h) return Surf;
            DropImage(); Surf?.Dispose();
            Surf = new Surface(w, h);
            image = XCreateImage(dpy, vis.visual, (uint)vis.depth, X11.ZPixmap, 0, Surf.bits, (uint)w, (uint)h, 32, w * 4);
            W = w; H = h;
            return Surf;
        }
        void DropImage()
        {
            if (image == IntPtr.Zero) return;
            var im = (X11.XImage*)image; im->data = IntPtr.Zero;
            XDestroyImage(image); image = IntPtr.Zero;
        }

        public void Present() { XPutImage(dpy, Win, gc, image, 0, 0, 0, 0, (uint)Surf.w, (uint)Surf.h); XFlush(dpy); }
        public void Move(int x, int y) { XMoveResizeWindow(dpy, Win, x, y, (uint)W, (uint)H); XFlush(dpy); }
        public void Show(bool on) { if (on) XMapWindow(dpy, Win); else XUnmapWindow(dpy, Win); XFlush(dpy); }
        public void Dispose() { DropImage(); XFreeGC(dpy, gc); XDestroyWindow(dpy, Win); Surf?.Dispose(); Surf = null; }
    }
}
