using System;
using System.Runtime.InteropServices;
using SkiaSharp;

/// A picture in memory that both the OpenGL read-back and Skia can write to. Premultiplied BGRA, top row first.
sealed unsafe class Surface : IDisposable
{
    public readonly int w, h;
    public readonly IntPtr bits;
    readonly SKSurface sk;

    public Surface(int w, int h)
    {
        this.w = w; this.h = h;
        bits = Marshal.AllocHGlobal(w * h * 4);
        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        sk = SKSurface.Create(info, bits, w * 4);
        Clear();
    }
    public void Clear() { new Span<byte>((void*)bits, w * h * 4).Clear(); }
    public SKCanvas Canvas => sk.Canvas;
    public void Dispose() { sk.Dispose(); Marshal.FreeHGlobal(bits); }
    /// A copy that owns its memory, for saving or for pictures that outlive the surface.
    public SKBitmap Copy()
    {
        var c = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var g = new SKCanvas(c)) g.DrawSurface(sk, 0, 0);
        return c;
    }
}
