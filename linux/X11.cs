using System;
using System.Runtime.InteropServices;

/// The X11 calls the cat needs: a see-through window that clicks pass through, the pointer, raw input, and hiding the arrow.
static unsafe class X11
{
    const string X = "libX11.so.6", Ext = "libXext.so.6", Fix = "libXfixes.so.3", Xi = "libXi.so.6";

    [StructLayout(LayoutKind.Sequential)] public struct VisualInfo { public IntPtr visual; public ulong visualid; public int screen, depth, klass; public ulong red, green, blue; public int colormap, bits; }
    [StructLayout(LayoutKind.Sequential)] public struct WinAttr
    {
        public ulong background_pixmap, background_pixel, border_pixmap, border_pixel;
        public int bit_gravity, win_gravity, backing_store;
        public ulong backing_planes, backing_pixel;
        public int save_under;
        public long event_mask, do_not_propagate_mask;
        public int override_redirect;
        public IntPtr colormap, cursor;
    }
    [StructLayout(LayoutKind.Sequential)] public struct XImage
    {
        public int width, height, xoffset, format; public IntPtr data; public int byte_order, bitmap_unit, bitmap_bit_order, bitmap_pad, depth, bytes_per_line, bits_per_pixel;
        public ulong red_mask, green_mask, blue_mask; public IntPtr obdata; public IntPtr funcs;
    }
    /// The 192-byte union every X event is delivered in. It is only ever filled through a pointer.
    [StructLayout(LayoutKind.Sequential)] public struct XEvent { public fixed byte pad[192]; }

    /// Button presses and pointer motion, read only as far as the position and the button. Motion events
    /// have `is_hint` where the button field sits, which is never read here.
    [StructLayout(LayoutKind.Sequential)] public struct XPointerEvent
    {
        public int type; public ulong serial; public int send_event; public IntPtr display;
        public IntPtr window, root, subwindow; public ulong time;
        public int x, y, x_root, y_root; public uint state, button; public int same_screen;
    }
    [StructLayout(LayoutKind.Sequential)] public struct XConfigureEvent
    {
        public int type; public ulong serial; public int send_event; public IntPtr display;
        public IntPtr event_win, window; public int x, y; public int width, height, border_width; public IntPtr above; public int override_redirect;
    }
    [StructLayout(LayoutKind.Sequential)] public struct XClientMessageEvent
    {
        public int type; public ulong serial; public int send_event; public IntPtr display;
        public IntPtr window, message_type; public int format;
        public fixed long data[5];
    }
    /// XGenericEvent followed by the XInput2 raw event fields, laid out exactly as Xlib packs them on 64-bit.
    [StructLayout(LayoutKind.Sequential)] public struct RawEvent
    {
        public int type; public ulong serial; public int send_event; public IntPtr display;
        public int extension, evtype; public ulong time;
        public int deviceid, sourceid, detail, flags;
        public int mask_len; public IntPtr mask, values;
    }
    [StructLayout(LayoutKind.Sequential)] public struct XIMask { public int deviceid, mask_len; public IntPtr mask; }

    [DllImport(X)] public static extern IntPtr XOpenDisplay(string name);
    [DllImport(X)] public static extern int XCloseDisplay(IntPtr d);
    [DllImport(X)] public static extern int XDefaultScreen(IntPtr d);
    [DllImport(X)] public static extern IntPtr XRootWindow(IntPtr d, int screen);
    [DllImport(X)] public static extern int XDisplayWidth(IntPtr d, int screen);
    [DllImport(X)] public static extern int XDisplayHeight(IntPtr d, int screen);
    [DllImport(X)] public static extern int XDefaultDepth(IntPtr d, int screen);
    [DllImport(X)] public static extern int XMatchVisualInfo(IntPtr d, int screen, int depth, int klass, out VisualInfo info);
    [DllImport(X)] public static extern IntPtr XCreateColormap(IntPtr d, IntPtr w, IntPtr visual, int alloc);
    [DllImport(X)] public static extern IntPtr XCreateWindow(IntPtr d, IntPtr parent, int x, int y, uint w, uint h, uint border, int depth, uint klass, IntPtr visual, ulong mask, ref WinAttr attr);
    [DllImport(X)] public static extern int XDestroyWindow(IntPtr d, IntPtr w);
    [DllImport(X)] public static extern int XMapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] public static extern int XUnmapWindow(IntPtr d, IntPtr w);
    [DllImport(X)] public static extern int XMoveWindow(IntPtr d, IntPtr w, int x, int y);
    [DllImport(X)] public static extern int XResizeWindow(IntPtr d, IntPtr w, uint width, uint height);
    [DllImport(X)] public static extern int XMoveResizeWindow(IntPtr d, IntPtr w, int x, int y, uint width, uint height);
    [DllImport(X)] public static extern int XRaiseWindow(IntPtr d, IntPtr w);
    [DllImport(X)] public static extern int XWarpPointer(IntPtr d, IntPtr src, IntPtr dest, int srcX, int srcY, uint srcW, uint srcH, int destX, int destY);
    [DllImport(X)] public static extern int XSelectInput(IntPtr d, IntPtr w, long mask);
    [DllImport(X)] public static extern int XPending(IntPtr d);
    [DllImport(X)] public static extern int XNextEvent(IntPtr d, XEvent* e);
    [DllImport(X)] public static extern int XFlush(IntPtr d);
    /// An XInput2 event that is larger than the 192-byte union. Its payload only exists after XGetEventData.
    [StructLayout(LayoutKind.Sequential)] public struct Cookie
    {
        public int type; public long serial; public int send_event; public IntPtr display;
        public int extension, evtype; public uint cookie; public IntPtr data;
    }
    [DllImport(X)] public static extern bool XGetEventData(IntPtr d, Cookie* cookie);
    [DllImport(X)] public static extern void XFreeEventData(IntPtr d, Cookie* cookie);
    [DllImport(X)] public static extern int XSync(IntPtr d, bool discard);
    [DllImport(X)] public static extern int XConnectionNumber(IntPtr d);
    [DllImport(X)] public static extern IntPtr XInternAtom(IntPtr d, string name, bool only);
    [DllImport(X)] public static extern int XChangeProperty(IntPtr d, IntPtr w, IntPtr property, IntPtr type, int format, int mode, byte[] data, int count);
    [DllImport(X)] public static extern IntPtr XCreateGC(IntPtr d, IntPtr draw, ulong mask, IntPtr attr);
    [DllImport(X)] public static extern int XFreeGC(IntPtr d, IntPtr gc);
    [DllImport(X)] public static extern IntPtr XCreateImage(IntPtr d, IntPtr visual, uint depth, int format, int offset, IntPtr data, uint w, uint h, int pad, int bytes);
    [DllImport(X)] public static extern int XPutImage(IntPtr d, IntPtr draw, IntPtr gc, IntPtr image, int sx, int sy, int dx, int dy, uint w, uint h);
    [DllImport(X)] public static extern void XDestroyImage(IntPtr image);
    [DllImport(X)] public static extern int XQueryPointer(IntPtr d, IntPtr w, out IntPtr root, out IntPtr child, out int rx, out int ry, out int wx, out int wy, out uint mask);
    [DllImport(X)] public static extern int XGetPointerMapping(IntPtr d, byte[] map, int n);
    [DllImport(X)] public static extern IntPtr XCreateFontCursor(IntPtr d, uint shape);
    [DllImport(X)] public static extern IntPtr XCreatePixmapCursor(IntPtr d, IntPtr src, IntPtr mask, IntPtr fg, IntPtr bg, uint x, uint y);
    [DllImport(X)] public static extern int XDefineCursor(IntPtr d, IntPtr w, IntPtr cursor);
    [DllImport(X)] public static extern IntPtr XCreatePixmap(IntPtr d, IntPtr draw, uint w, uint h, uint depth);
    [DllImport(X)] public static extern int XFreePixmap(IntPtr d, IntPtr pixmap);
    [DllImport(X)] public static extern IntPtr XCreateBitmapFromData(IntPtr d, IntPtr draw, byte[] data, uint w, uint h);
    [DllImport(X)] public static extern int XFree(IntPtr p);
    [DllImport(X)] public static extern IntPtr XDefaultVisual(IntPtr d, int screen);
    [DllImport(X)] public static extern IntPtr XGetDefault(IntPtr d, string program, string option);
    [DllImport(X)] public static extern IntPtr XResourceManagerString(IntPtr d);
    [DllImport(X)] public static extern bool XQueryExtension(IntPtr d, string name, int* op, int* ev, int* err);
    [DllImport(X)] public static extern int XGetWindowProperty(IntPtr d, IntPtr w, IntPtr type, long off, long len, bool delete, IntPtr req, out IntPtr actualType, out int actualFormat, out ulong nitems, out ulong left, out IntPtr data);
    [DllImport(X)] public static extern int XSetErrorHandler(IntPtr handler);
    [DllImport(X)] public static extern int XGetErrorText(IntPtr d, int code, byte[] text, int len);
    [DllImport(X)] public static extern int XSetIOErrorHandler(IntPtr handler);
    [DllImport(X)] public static extern int XStoreName(IntPtr d, IntPtr w, string name);
    [DllImport(X)] public static extern int XSetWMProtocols(IntPtr d, IntPtr w, IntPtr[] protocols, int count);
    [DllImport(X)] public static extern IntPtr XAllocClassHint();
    [DllImport(X)] public static extern int XSetClassHint(IntPtr d, IntPtr w, IntPtr hint);

    [DllImport(Ext)] public static extern int XShapeCombineRectangles(IntPtr d, IntPtr dest, int kind, int xoff, int yoff, IntPtr rects, int n, int op, int order);
    [DllImport(Ext)] public static extern int XShapeCombineMask(IntPtr d, IntPtr dest, int kind, int xoff, int yoff, IntPtr src, int op);

    /// Laid out exactly as Xfixes declares it: short x, y; unsigned short width, height, xhot, yhot;
    /// unsigned long cursor_serial; unsigned long *pixels; Atom atom; const char *name.
    [StructLayout(LayoutKind.Sequential)] public struct CursorImage
    {
        public short x, y; public ushort width, height, xhot, yhot;
        public ulong cursor_serial; public IntPtr pixels; public IntPtr atom, name;
    }
    [DllImport(Fix)] public static extern void XFixesHideCursor(IntPtr d, IntPtr w);
    [DllImport(Fix)] public static extern void XFixesShowCursor(IntPtr d, IntPtr w);
    [DllImport(Fix)] public static extern IntPtr XFixesGetCursorImage(IntPtr d);
    [DllImport(Fix)] public static extern int XFixesQueryExtension(IntPtr d, out int ev, out int err);

    // The field order is exactly as Xlib declares it: deviceid, name, use, attachment, enabled, num_classes, classes.
    [DllImport(Xi)] public static extern int XIQueryVersion(IntPtr d, int* major, int* minor);
    [DllImport(Xi)] public static extern int XISelectEvents(IntPtr d, IntPtr w, XIMask* masks, int n);

    // window classes and attribute bits
    public const int InputOutput = 1, CopyFromParent = 0, AllocNone = 0, ZPixmap = 2, TrueColor = 4, MSBFirst = 1, LSBFirst = 0;
    public const ulong CWBackPixel = 1 << 1, CWBorderPixel = 1 << 3, CWOverrideRedirect = 1 << 12, CWColormap = 1 << 13, CWEventMask = 1 << 10, CWSaveUnder = 1 << 9;
    public const long StructureNotifyMask = 1L << 17, ExposureMask = 1L << 15;
    public const long ButtonPressMask = 1L << 2, ButtonReleaseMask = 1L << 3, PointerMotionMask = 1L << 6;
    // core event numbers
    public const int ButtonPress = 4, ButtonRelease = 5, MotionNotify = 6, Expose = 12, DestroyNotify = 17, ConfigureNotify = 22, ClientMessage = 33;
    // shape
    public const int ShapeInput = 2, ShapeSet = 0, Unsorted = 0;
    // atoms and property modes
    public const int PropModeReplace = 0; public static readonly IntPtr XA_ATOM = (IntPtr)4, XA_CARDINAL = (IntPtr)6, XA_WINDOW = (IntPtr)33;

    // raw input: XInput2 event numbers, and the bits that select them
    public const int XI_RawKeyPress = 13, XI_RawKeyRelease = 14, XI_RawButtonPress = 15, XI_RawButtonRelease = 16, XI_RawMotion = 17;
    public const int XIAllDevices = -1, XIAllMasterDevices = -2;
    /// 4 bytes covers every XInput2 event up to number 31, which is what every current server expects.
    public const int XIMaskLen = 4;

    static IntPtr dpy; static int screen; static IntPtr root; static bool hidden;
    static int errors;

    /// Xlib stops the whole program on the first protocol error unless it is told otherwise. Probing for a
    /// device number deliberately makes requests the server rejects, so the errors are counted and swallowed.
    delegate int ErrorHandler(IntPtr dpy, IntPtr ev);
    [DllImport(X)] static extern int XSetErrorHandler(ErrorHandler handler);
    static readonly ErrorHandler OnError = (d, e) => { errors++; return 0; };
    static bool installed;
    static void Install() { if (!installed) { XSetErrorHandler(OnError); installed = true; } }
    /// Whether the requests since the last call all went through.
    public static bool TryRequest() { XSync(dpy, false); bool ok = errors == 0; errors = 0; return ok; }

    public static IntPtr Display => dpy;
    public static IntPtr Root => root;
    public static int Screen => screen;

    /// Opens the display and finds the 32-bit visual the see-through windows are drawn in.
    public static void Open()
    {
        if (dpy != IntPtr.Zero) return;
        dpy = XOpenDisplay(null);
        if (dpy == IntPtr.Zero) throw new InvalidOperationException("Cat Cursor needs an X11 display. If you are on Wayland, log in with \"Ubuntu on Xorg\" or set XDG_SESSION_TYPE=x11.");
        screen = XDefaultScreen(dpy); root = XRootWindow(dpy, screen);
        Install();
    }
    public static void Close() { if (dpy != IntPtr.Zero) { XCloseDisplay(dpy); dpy = IntPtr.Zero; } }

    public static VisualInfo Argb()
    {
        if (XMatchVisualInfo(dpy, screen, 32, TrueColor, out var v) != 0) return v;
        throw new InvalidOperationException("This X server has no 32-bit colour, so the cat cannot be drawn see-through.");
    }

    public static IntPtr Atom(string name) => XInternAtom(dpy, name, false);

    /// Hides the real arrow. It is asked again every couple of seconds, because applications take the pointer back.
    public static void HidePointer() { Open(); XFixesHideCursor(dpy, root); hidden = true; }
    public static void RestorePointer() { if (dpy != IntPtr.Zero && hidden) { XFixesShowCursor(dpy, root); XFlush(dpy); hidden = false; } }
    /// For the guard process, which has no display of its own open yet and must show the arrow no matter what.
    public static void RestorePointer(bool force)
    {
        if (dpy == IntPtr.Zero) { dpy = XOpenDisplay(null); if (dpy == IntPtr.Zero) return; screen = XDefaultScreen(dpy); root = XRootWindow(dpy, screen); Install(); }
        XFixesShowCursor(dpy, root); XFlush(dpy); hidden = false;
    }
    public static bool PointerHidden => hidden;

    /// The pointer in root pixels, and which buttons are down (1 = left, 2 = middle, 4 = right).
    /// `overRoot` is true when the pointer is on the desktop itself rather than on an application window.
    public static void Pointer(out int x, out int y, out uint mask, out IntPtr child)
    {
        XQueryPointer(dpy, root, out _, out child, out x, out y, out _, out _, out mask);
    }
    public static void Pointer(out int x, out int y, out uint mask) { XQueryPointer(dpy, root, out _, out _, out x, out y, out _, out _, out mask); }

    /// What the arrow looks like right now, as a number. For spotting a pointer that is not the plain arrow.
    public static long Fingerprint() => Fingerprint(CursorPicture());
    public static long Fingerprint(CursorImage* img)
    {
        if (img == null) return 0;
        int n = img->width * img->height;
        if (n <= 0 || img->pixels == IntPtr.Zero) return 0;
        long h = 17;
        for (int i = 0; i < n; i++) h = h * 31 + (uint)Pixel(img, i);
        h = h * 31 + (uint)(img->width * 1000 + img->height * 10 + (img->xhot & 7));
        return h;
    }
    /// One pixel of the pointer picture, as 0xAARRGGBB.
    /// Xfixes stores them in an array of `unsigned long`, which is 8 bytes on 64-bit machines even though each
    /// pixel only uses the low 32 bits. Reading them as 4-byte values gives interleaved garbage.
    public static uint Pixel(CursorImage* img, int i) => (uint)((ulong*)img->pixels)[i];
    /// Whether the pointer is on one of GNOME Shell's own windows.
    /// Shell draws its menus, notification banners and on-screen displays on a stage of its own, which is put
    /// together above every X window. Nothing drawn from here can appear over them, so the real pointer has to
    /// come back while the pointer is on one.
    public static bool PointerOverShell(IntPtr rootChild)
    {
        if (rootChild == shellChecked) return shellAnswer;
        shellChecked = rootChild;
        IntPtr w = rootChild;
        for (int depth = 0; depth < 12 && w != IntPtr.Zero; depth++)
        {
            if (IsShellWindow(w)) { shellAnswer = true; return true; }
            if (XQueryPointer(dpy, w, out _, out IntPtr child, out _, out _, out _, out _, out _) == 0 || child == IntPtr.Zero) break;
            w = child;
        }
        shellAnswer = false; return false;
    }
    static IntPtr shellChecked; static bool shellAnswer;

    /// GNOME Shell is written in GJS, so its windows say so in their class. Other desktops are not special-cased:
    /// they composite ordinary windows the same way the cat is drawn, so nothing needs to change for them.
    static bool IsShellWindow(IntPtr w)
    {
        IntPtr type; int fmt; ulong n, left; IntPtr data;
        if (XGetWindowProperty(dpy, w, Atom("WM_CLASS"), 0, 64, false, IntPtr.Zero, out type, out fmt, out n, out left, out data) != 0 || data == IntPtr.Zero) return false;
        try
        {
            var s = Marshal.PtrToStringAnsi(data, (int)Math.Min(n, 256)) ?? "";
            return s.Contains("gjs") || s.Contains("gnome-shell");
        }
        finally { XFree(data); }
    }

    /// A copy of the pointer's picture, so a text or resize pointer can be drawn by the cat itself.
    public static CursorImage* CursorPicture() => (CursorImage*)XFixesGetCursorImage(dpy);

    /// The fingerprint of the plain arrow, found out for certain instead of guessed.
    /// X11 has no call that hands out "the arrow", but a window that sets no cursor of its own shows whatever
    /// the root window shows, which is the arrow. So the pointer is put on a one-pixel window of our own for a
    /// single frame, the picture is read, and the pointer is put straight back where it was.
    public static long ArrowFingerprint()
    {
        Open();
        var v = Argb();
        var attr = new WinAttr { background_pixel = 0, border_pixel = 0, override_redirect = 1, colormap = XCreateColormap(dpy, root, v.visual, AllocNone) };
        IntPtr probe = XCreateWindow(dpy, root, 0, 0, 1, 1, 0, v.depth, InputOutput, v.visual,
            CWBackPixel | CWBorderPixel | CWColormap | CWOverrideRedirect, ref attr);
        XRaiseWindow(dpy, probe); XMapWindow(dpy, probe); XSync(dpy, false);
        Pointer(out int x, out int y, out _);
        XWarpPointer(dpy, IntPtr.Zero, root, 0, 0, 0, 0, 0, 0); XSync(dpy, false);
        long print = Fingerprint();
        XWarpPointer(dpy, IntPtr.Zero, root, 0, 0, 0, 0, x, y); XSync(dpy, false);
        XDestroyWindow(dpy, probe); XFlush(dpy);
        return print;
    }

    static int xiOpcode;
    /// The XInput2 extension's opcode, needed to tell its events apart from other extensions'.
    public static int XiOpcode
    {
        get
        {
            if (xiOpcode == 0) { int op, ev, err; if (!XQueryExtension(dpy, "XInputExtension", &op, &ev, &err)) op = -1; xiOpcode = op; }
            return xiOpcode;
        }
    }

    /// How many screen pixels make one "point". 96 dpi is 1.0, a 192 dpi screen is 2.0.
    public static double Scale()
    {
        try
        {
            // The pointer belongs to Xlib's resource database, so it is only read, never freed.
            var p = XGetDefault(dpy, "Xft", "dpi");
            var s = p == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(p);
            if (s != null && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dpi) && dpi > 0) return dpi / 96.0;
        }
        catch (Exception) { }
        return 1;
    }

    /// Whether a window is covering the whole screen, which is what a full-screen game or video looks like.
    public static bool Fullscreen()
    {
        try
        {
            IntPtr type; int format; ulong n, left; IntPtr data;
            if (XGetWindowProperty(dpy, root, Atom("_NET_ACTIVE_WINDOW"), 0, 1, false, XA_WINDOW, out type, out format, out n, out left, out data) != 0 || n == 0) return false;
            long active = Marshal.ReadInt64(data); XFree(data);
            if (active == 0) return false;
            if (XGetWindowProperty(dpy, (IntPtr)active, Atom("_NET_WM_STATE"), 0, 64, false, XA_ATOM, out type, out format, out n, out left, out data) != 0 || n == 0) return false;
            long full = (long)Atom("_NET_WM_STATE_FULLSCREEN"); bool found = false;
            for (ulong i = 0; i < n; i++) if (Marshal.ReadInt64(data, (int)i * 8) == full) found = true;
            XFree(data); return found;
        }
        catch (Exception) { return false; }
    }
}
