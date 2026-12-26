using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

/// Draws one live character, or a still picture of one: the contact sheet, icons, test frames.
static class Still
{
    public static readonly SKRect Whole = new SKRect(0, 0, 240, 220);

    /// Draws the character as it is right now. (ox, oy) is the canvas point at the bottom left corner of the picture.
    public static void Live(Surface to, Animator a, Style s, float scale, float ox = 0, float oy = 0, bool bones = false)
    {
        bool pic = s.animal == Animal.picture;
        var f = Rig.Build(a.pose, s, a.heading + a.spin, a.eyes, a.act == Act.loading ? M.frac(a.time * 1.1f) : -1, a.time);
        if (pic) to.Clear(); else Renderer.Shared.Draw(f, to, scale, ox, oy);
        if (!pic && !bones && !Effects.Active(a)) return;
        using (var c = to.Canvas) { Effects.Setup(c, to.h, scale, ox, oy); if (pic) Sticker.Draw(c, a, s); Effects.Draw(c, a, f, s, bones && !pic); }
    }

    public static SKBitmap Image(Style s, Act act = Act.idle, float t = 0, float heading = -2.3f, float scale = 2, SKRect? crop = null, float shadow = 1, bool bones = false, Func<Pose, Pose> tweak = null)
    {
        var r = crop ?? Whole; int w = Math.Max(1, (int)(r.Width * scale)), h = Math.Max(1, (int)(r.Height * scale));
        var a = new Animator { heading = heading }; if (act == Act.walk) a.gait = 1.6f; else if (act == Act.run) a.gait = 2.6f;
        a.play(act); a.seek(t);
        using (var to = new Surface(w, h))
        {
            if (s.animal == Animal.picture)
            {
                to.Clear();
                using (var c = to.Canvas) { Effects.Setup(c, h, scale, r.Left, r.Top); Sticker.Put(c, s, 60, 46, 120, 120); }
            }
            else
            {
                var f = Rig.Build(tweak == null ? a.pose : tweak(a.pose), s, heading + a.spin, a.eyes, act == Act.loading ? M.frac(t) : -1, t, shadow);
                Renderer.Shared.Draw(f, to, scale, r.Left, r.Top);
                using (var c = to.Canvas) { Effects.Setup(c, h, scale, r.Left, r.Top); Effects.Draw(c, a, f, s, bones); }
            }
            return to.Copy();
        }
    }

    /// Just the head, for the panel icon.
    public static SKBitmap Head(Style s, int px)
    {
        float side = s.animal == Animal.bunny ? 106 : 78;
        if (s.animal == Animal.picture) { var b = new SKBitmap(px, px, SKColorType.Bgra8888, SKAlphaType.Premul); using (var c = new SKCanvas(b)) c.DrawBitmap(Sticker.Image(s), new SKRect(0, 0, px, px), new SKPaint { IsAntialias = true }); return b; }
        return Image(s, Act.sit, 0, -1.75f, px / side + 0.0001f, new SKRect(120 - side / 2, 92, 120 + side / 2, 92 + side), 0, false, p => { p.headPitch = 0.3f; p.headRoll = 0.1f; p.eyeOpen = 1; p.earBack = 0; return p; });
    }

    /// The tray icon's picture, as a PNG: the head of the currently selected character.
    public static void Icon(string path)
    {
        var m = new Model();
        using (var b = Head(m.Current, 64)) using (var f = File.Create(path)) b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    /// The same contact sheet as the Mac and Windows apps' --sheet, so the three can be compared side by side.
    public static void Sheet(string path)
    {
        var acts = new (Act a, float[] t)[] { (Act.idle, new[] { 0, 0.6f, 1.2f, 1.7f }), (Act.walk, new[] { 0, 0.15f, 0.3f, 0.45f }), (Act.run, new[] { 0, 0.1f, 0.2f, 0.3f }), (Act.sit, new[] { 0, 0.8f, 1.6f, 2.4f }), (Act.loading, new[] { 0, 0.4f, 0.9f, 1.3f }), (Act.sleep, new[] { 0.6f, 1.5f, 2.4f, 3.3f }),
            (Act.leftPaw, new[] { 0.03f, 0.12f, 0.2f, 0.4f }), (Act.rightPaw, new[] { 0.03f, 0.12f, 0.2f, 0.4f }), (Act.bothPaws, new[] { 0.03f, 0.12f, 0.2f, 0.4f }), (Act.fall, new[] { 0.2f, 0.5f, 1.4f, 2.4f }), (Act.purr, new[] { 0.2f, 0.7f, 1.0f, 1.5f }), (Act.stretch, new[] { 0.1f, 0.3f, 0.6f, 1.0f }),
            (Act.meow, new[] { 0.08f, 0.3f, 0.6f, 1.0f }), (Act.roll, new[] { 0, 0.3f, 0.7f, 1.0f }), (Act.drag, new[] { 0, 0.2f, 0.4f, 0.6f }), (Act.wake, new[] { 0.05f, 0.3f, 0.5f, 0.8f }) };
        const int cw = 200, chh = 184; var B = Style.Builtins;
        using (var sheet = new SKBitmap(cw * 8, chh * 13, SKColorType.Bgra8888, SKAlphaType.Premul)) using (var g = new SKCanvas(sheet))
        {
            g.Clear(Style.Rgb("E8E8E8"));
            void Put(SKBitmap i, int col, int row) { using (i) g.DrawBitmap(i, new SKRect(col * cw, row * chh, col * cw + cw, row * chh + chh), new SKPaint { IsAntialias = true }); }
            for (int n = 0; n < acts.Length; n++) for (int k = 0; k < 4; k++) Put(Image(B[0], acts[n].a, acts[n].t[k], scale: 1), n % 2 * 4 + k, n / 2);
            for (int k = 0; k < 8; k++) Put(Image(B[0], Act.walk, 0.2f, k * M.PI / 4, 1), k, 8);
            for (int k = 0; k < 8; k++) Put(Image(B[1], Act.walk, 0.2f, k * M.PI / 4, 1), k, 9);
            for (int k = 0; k < B.Length; k++) Put(Image(B[k], k < 8 ? Act.idle : Act.sit, scale: 1), k % 8, 10 + k / 8);
            for (int k = 0; k < 4; k++) Put(Image(B[k + 6], Act.walk, 0.2f, -0.6f, 1), 4 + k, 11);
            for (int k = 0; k < 8; k++) Put(Image(B[k + 2], new[] { Act.sit, Act.sleep, Act.meow, Act.run }[k % 4], k % 4 == 2 ? 0.3f : 1.5f, scale: 1, bones: k == 7), k, 12);
            using (var f = File.Create(path)) sheet.Encode(f, SKEncodedImageFormat.Png, 100);
        }
    }
}

/// "Picture" characters: an emoji or the user's own image with a sticker edge.
static class Sticker
{
    static readonly Dictionary<string, SKBitmap> cache = new Dictionary<string, SKBitmap>();
    const int N = 360;

    public static SKBitmap Image(Style s)
    {
        string key = $"{s.emoji}|{s.imageFile}|{s.outline}|{s.outlineWidth}";
        lock (cache)
        {
            if (cache.TryGetValue(key, out var hit)) return hit;
            if (cache.Count > 30) cache.Clear();
            return cache[key] = Make(s);
        }
    }
    static SKBitmap Make(Style s)
    {
        var o = new SKBitmap(N, N, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var art = new Surface(N, N)) using (var g = new SKCanvas(o))
        {
            art.Clear(); bool done = false;
            if (s.imageFile != null) try
                {
                    using (var i = SKBitmap.Decode(Path.Combine(Store.Folder, Path.GetFileName(s.imageFile))))
                        if (i != null)
                        {
                            using (var q = art.Canvas)
                            {
                                float k = Math.Min(300f / i.Width, 300f / i.Height), w = i.Width * k, h = i.Height * k;
                                q.DrawBitmap(i, new SKRect(180 - w / 2, 330 - h, 180 + w / 2, 330), new SKPaint { IsAntialias = true });
                            }
                            done = true;
                        }
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is NotSupportedException) { }     // the picture was removed or is damaged
            if (!done) using (var q = art.Canvas)
            {
                // No colour emoji font is guaranteed on Linux, so this draws the outline of the emoji in the accent colour.
                var font = new SKFont(SKTypeface.Default, 230) { Edging = SKFontEdging.Antialias };
                string text = string.IsNullOrEmpty(s.emoji) ? "\U0001F43E" : s.emoji;
                float w = font.MeasureText(text);
                q.DrawText(text, 180 - w / 2, 300, font, new SKPaint { Color = Style.Rgb(s.accent), IsAntialias = true });
            }
            var edge = Style.Rgb(s.outline); float width = 10 * s.outlineWidth;
            var tint = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(edge, SKBlendMode.SrcIn), IsAntialias = true };
            using (var picture = art.Copy())
            {
                for (int i = 0; i < 32; i++)
                {
                    double q = i / 32.0 * 2 * Math.PI; float x = (float)Math.Cos(q) * width, y = (float)Math.Sin(q) * width;
                    g.DrawBitmap(picture, x, y, tint);
                }
                g.DrawBitmap(picture, 0, 0);
            }
        }
        return o;
    }
    /// Draws into y-up canvas units.
    public static void Put(SKCanvas g, Style s, float x, float y, float w, float h)
    {
        g.Save(); g.Translate(x, y + h); g.Scale(1, -1);
        g.DrawBitmap(Image(s), new SKRect(0, 0, w, h), new SKPaint { IsAntialias = true });
        g.Restore();
    }

    public static void Draw(SKCanvas g, Animator a, Style s)
    {
        double t = a.t, T = a.time, w = a.phase * 2 * Math.PI, left = Math.Cos(a.heading) <= 0 ? 1 : -1, x = 0, y = 0, rot = 0, sx = 1, sy = 1;
        switch (a.act)
        {
            case Act.walk: case Act.drag: y = Math.Abs(Math.Sin(w)) * 9; rot = Math.Sin(w) * 0.12; sy = 1 + Math.Sin(w * 2) * 0.05; sx = 2 - sy; break;
            case Act.run: y = Math.Abs(Math.Sin(w)) * 16; rot = left * 0.2 + Math.Sin(w) * 0.08; sy = 1 + Math.Abs(Math.Sin(w)) * 0.1; sx = 2 - sy; break;
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: { double k = t < 0.07 ? t / 0.07 : Math.Max(0, 1 - (t - 0.07) / 0.3); sy = 1 - 0.25 * k; sx = 1 + 0.2 * k; rot = left * 0.18 * k; break; }
            case Act.fall: rot = t < 0.8 ? t / 0.8 * 4 * Math.PI : Math.PI * 0.5 * left * Math.Min(1, Math.Max(0, (2.6 - t) * 3)); y = t < 0.8 ? 8 : 0; break;
            case Act.purr: rot = Math.Sin(T * 12) * 0.12; x = Math.Sin(T * 40) * 0.8; break;
            case Act.roll: rot = a.rollAngle * left; break;
            case Act.sleep: { double k = Math.Min(1, t * 2); sy = 1 - 0.28 * k + Math.Sin(T * 1.6) * 0.03; sx = 1 + 0.14 * k; break; }
            case Act.meow: sy = 1 + Math.Sin(Math.Min(1, t) * Math.PI) * 0.14; sx = 2 - sy; break;
            case Act.stretch: case Act.wake: sx = 1 + Math.Sin(Math.Min(1, t) * Math.PI) * 0.22; sy = 2 - sx; break;
            case Act.loading: rot = Math.Sin(T * 3) * 0.15; break;
            default: sy = 1 + Math.Sin(T * 2.4) * 0.025; sx = 2 - sy; break;
        }
        const float D = 78; bool spin = a.act == Act.roll || a.act == Act.fall; float foot = spin ? 0.5f : s.imageFile == null ? 0.2f : 0.08f;
        g.DrawOval(new SKRect(122 - 28 * (float)sx, 50, 122 + 32 * (float)sx, 66), new SKPaint { Color = new SKColor(0, 0, 0, 33), IsAntialias = true });
        g.Save();
        g.Translate(120 + (float)x, 58 + (float)y + (spin ? D * 0.42f : 0)); g.RotateDegrees((float)(rot * 57.29578)); g.Scale((float)sx, (float)sy);
        Put(g, s, -D / 2, -D * foot, D, D); g.Restore();
    }
}
