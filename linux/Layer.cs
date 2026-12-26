using System;
using System.Runtime.InteropServices;

/// A see-through window that always stays on top and lets clicks through.
sealed unsafe class Layer : IDisposable
{
    readonly IntPtr win, gc;
    IntPtr image; Surface surface; readonly X11.VisualInfo visual; readonly bool clickable;

    public Layer(bool clickable)
    {
        this.clickable = clickable;
        X11.Open(); IntPtr d = X11.Display; visual = X11.Argb();
        var colormap = X11.XCreateColormap(d, X11.Root, visual.visual, X11.AllocNone);
        var attr = new X11.WinAttr
        {
            background_pixel = 0, border_pixel = 0, colormap = colormap,
            override_redirect = 1,                 // no window manager decoration, and it may sit above everything
            event_mask = X11.ExposureMask,
            save_under = 1
        };
        win = X11.XCreateWindow(d, X11.Root, 0, 0, 8, 8, 0, visual.depth, X11.InputOutput, visual.visual,
            X11.CWBackPixel | X11.CWBorderPixel | X11.CWColormap | X11.CWOverrideRedirect | X11.CWEventMask | X11.CWSaveUnder, ref attr);
        gc = X11.XCreateGC(d, win, 0, IntPtr.Zero);

        // Tell the window manager what this is, so it stays out of the task bar and above ordinary windows.
        IntPtr type = X11.Atom("_NET_WM_WINDOW_TYPE"), dock = X11.Atom("_NET_WM_WINDOW_TYPE_DOCK");
        X11.XChangeProperty(d, win, type, X11.XA_ATOM, 32, X11.PropModeReplace, BitConverter.GetBytes(dock.ToInt64()), 1);
        var state = X11.Atom("_NET_WM_STATE");
        var states = new byte[24];
        for (int i = 0; i < 3; i++) BitConverter.GetBytes(X11.Atom(new[] { "_NET_WM_STATE_ABOVE", "_NET_WM_STATE_SKIP_TASKBAR", "_NET_WM_STATE_SKIP_PAGER" }[i]).ToInt64()).CopyTo(states, i * 8);
        X11.XChangeProperty(d, win, state, X11.XA_ATOM, 32, X11.PropModeReplace, states, 3);
        var desktop = X11.Atom("_NET_WM_DESKTOP");
        X11.XChangeProperty(d, win, desktop, X11.XA_CARDINAL, 32, X11.PropModeReplace, BitConverter.GetBytes(uint.MaxValue), 1);
        if (!clickable) EmptyInput();
        X11.XMapWindow(d, win); X11.XFlush(d);
    }

    /// Clicks fall straight through to whatever is underneath.
    void EmptyInput() => X11.XShapeCombineRectangles(X11.Display, win, X11.ShapeInput, 0, 0, IntPtr.Zero, 0, X11.ShapeSet, X11.Unsorted);

    public Surface Canvas(int w, int h)
    {
        if (surface != null && surface.w == w && surface.h == h) return surface;
        DropImage(); surface?.Dispose(); surface = new Surface(w, h);
        // XCreateImage is told the bytes per line, and the pixel memory stays ours: XDestroyImage would free it.
        image = X11.XCreateImage(X11.Display, visual.visual, (uint)visual.depth, X11.ZPixmap, 0, surface.bits, (uint)w, (uint)h, 32, w * 4);
        return surface;
    }
    /// Frees the XImage record without touching the pixel memory, which belongs to the Surface.
    void DropImage()
    {
        if (image == IntPtr.Zero) return;
        var im = (X11.XImage*)image; im->data = IntPtr.Zero;
        X11.XDestroyImage(image); image = IntPtr.Zero;
    }

    public void Present(int x, int y)
    {
        var d = X11.Display;
        // The picture changes size with the cat (it shrinks over menus, grows with the size setting), so the
        // window has to be resized as well as moved before the new picture is put into it.
        X11.XMoveResizeWindow(d, win, x, y, (uint)surface.w, (uint)surface.h);
        X11.XPutImage(d, win, gc, image, 0, 0, 0, 0, (uint)surface.w, (uint)surface.h);
        X11.XFlush(d);
    }
    public void Show(bool on) { if (on) X11.XMapWindow(X11.Display, win); else X11.XUnmapWindow(X11.Display, win); X11.XFlush(X11.Display); }
    /// Other always-on-top windows may have covered us.
    public void Raise() { X11.XRaiseWindow(X11.Display, win); X11.XFlush(X11.Display); }
    public IntPtr Handle => win;
    public void Dispose()
    {
        var d = X11.Display;
        if (d == IntPtr.Zero) return;
        DropImage();
        X11.XFreeGC(d, gc); X11.XDestroyWindow(d, win); surface?.Dispose(); surface = null;
    }
}

/// Hears clicks and scrolling anywhere on the screen, and notices that a key was pressed without ever reading which one.
sealed unsafe class Ears : IDisposable
{
    public int left, right, other, events, keys; public double scroll;
    readonly IntPtr mask;

    public Ears()
    {
        var d = X11.Display;
        int major = 2, minor = 2;
        if (X11.XIQueryVersion(d, &major, &minor) != 0) throw new InvalidOperationException("This X server has no XInput2, so the cat cannot hear the mouse.");
        mask = Marshal.AllocHGlobal(X11.XIMaskLen);
        new Span<byte>((void*)mask, X11.XIMaskLen).Clear();
        var bits = (byte*)mask;
        // one bit per event number: raw key press, raw button press and release, raw motion
        foreach (int ev in new[] { X11.XI_RawKeyPress, X11.XI_RawButtonPress, X11.XI_RawButtonRelease, X11.XI_RawMotion }) bits[ev >> 3] |= (byte)(1 << (ev & 7));

        // Raw events cannot be selected on "all devices": the server wants a real device number, and it answers
        // with an error for any number that is not one. The two master devices are always the lowest ones in use,
        // so they are found by asking for each number in turn and keeping the ones the server accepts.
        // (Device 1 and 0 are never masters on a current server, which is why the list starts at 2.)
        int found = 0;
        for (int id = 2; id <= 5 && found < 2; id++)
        {
            var m = new X11.XIMask { deviceid = id, mask_len = X11.XIMaskLen, mask = mask };
            bool ok = X11.XISelectEvents(d, X11.Root, &m, 1) == 0 && X11.TryRequest();
            if (ok) found++;
        }
        if (found == 0) throw new InvalidOperationException("Could not listen to the mouse: this X server accepted no input device.");
    }

    /// Takes the queued events off the connection. XInput2 events are longer than the event union, so the
    /// payload has to be fetched with XGetEventData before the button number can be read.
    public void Drain()
    {
        var d = X11.Display;
        var e = (X11.XEvent*)Marshal.AllocHGlobal(192);
        try
        {
            while (X11.XPending(d) > 0)
            {
                X11.XNextEvent(d, e);
                var cookie = (X11.Cookie*)e;
                if (cookie->type != 35 /* GenericEvent */ || cookie->extension != (IntPtr)X11.XiOpcode) continue;
                if (!X11.XGetEventData(d, cookie)) continue;
                try
                {
                    var raw = (X11.RawEvent*)cookie->data;
                    if (raw == null) continue;
                    events++;
                    if (raw->evtype == X11.XI_RawKeyPress) { keys++; continue; }
                    if (raw->evtype != X11.XI_RawButtonPress) continue;
                    int detail = raw->detail;
                    // buttons 1, 2, 3 are left, middle, right; 4 and 5 are the wheel, 6 and 7 the wheel sideways
                    if (detail == 1) left++; else if (detail == 3) right++; else if (detail == 2) other++;
                    else if (detail == 4) scroll += 6; else if (detail == 5) scroll -= 6;
                }
                finally { X11.XFreeEventData(d, cookie); }
            }
        }
        finally { Marshal.FreeHGlobal((IntPtr)e); }
    }

    public void Dispose() { if (mask != IntPtr.Zero) Marshal.FreeHGlobal(mask); }
}
