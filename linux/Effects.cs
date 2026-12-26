using System;
using System.Linq;
using SkiaSharp;

/// Hand-drawn extras around the character: speech bubble, Zzz, hearts, stars, tap marks. Canvas units, y up.
static class Effects
{
    static readonly SKColor White = Style.Rgb("FAFAF7");
    static readonly SKTypeface Bubble = new[] { "Comic Sans MS", "Comic Neue", "Chalkboard SE", "Segoe Print", "Noto Sans", "DejaVu Sans" }
        .Select(n => { try { return SKTypeface.FromFamilyName(n, SKFontStyle.Bold); } catch (Exception) { return null; } })
        .FirstOrDefault(f => f != null && f.FamilyName != null) ?? SKTypeface.Default;

    public static bool Active(Animator a) => a.act == Act.leftPaw || a.act == Act.rightPaw || a.act == Act.bothPaws || a.act == Act.sleep || a.act == Act.meow || a.act == Act.purr || a.act == Act.fall;

    /// Sets up `c` so that canvas units, y up, land on the picture.
    public static void Setup(SKCanvas c, int h, float scale, float ox = 0, float oy = 0)
    {
        c.ResetMatrix(); c.Translate(-ox * scale, h + oy * scale); c.Scale(scale, -scale);
    }
    static float Sin(double x) => (float)Math.Sin(x);
    static float Cos(double x) => (float)Math.Cos(x);
    static SKColor Fade(SKColor c, double k) => c.WithAlpha((byte)(c.Alpha * Math.Max(0, Math.Min(1, k))));
    static SKColor Grey(double w, double k) => Fade(new SKColor((byte)(w * 255), (byte)(w * 255), (byte)(w * 255)), k);
    static SKPaint Fill(SKColor c) => new SKPaint { Color = c, IsAntialias = true, Style = SKPaintStyle.Fill };
    static SKPaint Round(SKColor c, float w) => new SKPaint { Color = c, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = w, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    public static void Draw(SKCanvas c, Animator a, RigFrame f, Style s, bool bones = false)
    {
        float t = a.t, hx = f.head.x, hy = f.head.y, top = f.earTop.y; var accent = Style.Rgb(s.accent);
        switch (a.act)
        {
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws:
            {
                float k = (t - 0.09f) / 0.3f; if (k <= 0 || k >= 1) break;
                double way = Math.Atan2(Math.Sin(a.heading) * 0.42, Math.Cos(a.heading));
                for (int i = -2; i <= 2; i++)
                {
                    double q = way + i * 0.5; float r0 = 9 + 7 * k, r1 = r0 + 7 * (1 - k * 0.6f), ux = Cos(q), uy = Sin(q) * 0.75f;
                    Line(c, new[] { new SKPoint(f.paw.x + ux * r0, f.paw.y + uy * r0), new SKPoint(f.paw.x + ux * r1, f.paw.y + uy * r1) }, Grey(0.1, 1 - k), 1.7f, Fade(White, 0.8 * (1 - k)));
                }
                break;
            }
            case Act.sleep when t > 1.2f:
                for (int i = 0; i < 3; i++)
                {
                    float k = ((t - 1.2f) / 2.7f + i / 3f) % 1;
                    Text(c, "Z", hx + 12 + 17 * k + Sin(k * 7) * 2, top + 2 + 36 * k, 9 + 9 * k, Grey(0.15, Math.Min(1, k * 6) * (1 - k)), White, 0.15f);
                }
                break;
            case Act.meow:
            {
                float pop = Math.Min(1, t / 0.13f), fade = Math.Max(0, (t - 0.88f) / 0.22f), size = (0.62f + 0.5f * a.loudness) * (pop < 1 ? pop * 1.12f : 1) * (1 - fade * 0.35f), al = 1 - fade;
                if (size <= 0.05f) break;
                float left = Math.Cos(a.heading) > 0.2 ? 1 : -1, w = Math.Max(60, Width(s.word, 23) + 28), half = w / 2 * size;
                float x = Math.Min(Math.Max(hx + left * 26, half + 4), Rig.CanvasW - half - 4), y = Math.Min(top + 24, Rig.CanvasH - 21);
                c.Save(); c.Translate(x, y); c.Scale(size, size);
                foreach (var (dx, dy, r) in new[] { (-left * 14, -24f, 4.2f), (-left * 18, -32f, 2.6f) }) Oval(c, new SKRect(dx - r, dy - r * 0.85f, dx + r, dy + r * 0.85f), 2, al);
                c.RotateDegrees((Sin(t * 18) * 0.02f + 0.02f) * 57.3f);
                Oval(c, new SKRect(-w / 2, -17, w / 2, 17), 3, al);
                Text(c, s.word, 0, 0, 23, Grey(0.04, al), null, 0.03f); c.Restore();
                break;
            }
            case Act.purr:
            {
                for (int i = 0; i < 4; i++)
                {
                    float k = t / 1.5f - i * 0.16f; if (k <= 0 || k >= 1) continue;
                    Heart(c, hx + (i % 2 == 0 ? 1 : -1) * (17 + i * 4) + Sin(k * 8) * 2, top - 8 + 34 * k, 5.5f + i % 3 * 1.6f, Fade(accent, 1 - k * k), Fade(White, 1 - k * k));
                }
                float v = Sin(t * 45);
                foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 2; i++)
                    {
                        float x = 120 + side * ((i == 0 ? 46 : 51) + v), m = x + side * 10 / 3f;
                        using (var p = Round(Grey(0.45, i == 0 ? 0.75 : 0.35), 1.6f)) { var path = new SKPath(); path.MoveTo(x, 82); path.CubicTo(m, 89.3f, m, 96.7f, x, 104); c.DrawPath(path, p); }
                    }
                break;
            }
            case Act.fall when t > 0.8f:
            {
                double fade = Math.Min(1, (t - 0.8) * 5) * Math.Min(1, Math.Max(0, (2.6 - t) * 4));
                for (int i = 0; i < 5; i++) { double q = i / 5.0 * 2 * Math.PI + t * 4; Star(c, hx + Cos(q) * 23, hy + 27 + Sin(q) * 7, 4.2f - Sin(q), Fade(accent, fade), Fade(White, fade)); }
                break;
            }
        }
        if (!bones) return;
        var cols = new[] { "E8536B", "4FB3E0", "E8536B", "4FB3E0", "9A6BE8", "E5B437", "62D08C", "62D08C" };
        for (int i = 0; i < f.bones.Count; i++)
        {
            var col = Style.Rgb(cols[i % 8]); var pts = f.bones[i].Select(p => new SKPoint(p.x, p.y)).ToArray();
            Line(c, pts, col, 1.3f, null);
            using (var p = Round(col, 0.7f)) foreach (var q in pts) { c.DrawOval(new SKRect(q.X - 1.5f, q.Y - 1.5f, q.X + 1.5f, q.Y + 1.5f), Fill(SKColors.White)); c.DrawOval(new SKRect(q.X - 1.5f, q.Y - 1.5f, q.X + 1.5f, q.Y + 1.5f), p); }
        }
    }

    static void Line(SKCanvas c, SKPoint[] p, SKColor col, float w, SKColor? halo)
    {
        var path = new SKPath(); path.MoveTo(p[0]); for (int i = 1; i < p.Length; i++) path.LineTo(p[i]);
        using (var q = Round(halo ?? col, halo.HasValue ? w + 2.4f : w)) c.DrawPath(path, q);
        if (halo.HasValue) using (var q = Round(col, w)) c.DrawPath(path, q);
    }
    static void Oval(SKCanvas c, SKRect r, float w, double al)
    {
        using (var b = Fill(Fade(SKColors.White, al))) c.DrawOval(r, b);
        using (var p = Round(Grey(0.04, al), w)) c.DrawOval(r, p);
        if (r.Width > 30) using (var p = Round(Grey(0.04, al), w * 0.55f)) c.DrawOval(new SKRect(r.Left + 0.6f - 1.1f, r.Top + 1 - 0.8f, r.Right - 0.6f - 1.1f, r.Bottom - 1 - 0.8f), p);
    }
    /// The outline of a line of text, so it can be filled and haloed like the Mac and Windows builds do.
    static SKPath Glyphs(string s, float size)
    {
        var font = new SKFont(Bubble, size) { Edging = SKFontEdging.Antialias };
        var path = font.GetTextPath(s, new SKPoint(0, 0));
        return path ?? new SKPath();
    }
    static float Width(string s, float size) { using (var p = Glyphs(s, size)) return p.Bounds.Width; }
    static void Text(SKCanvas c, string s, float x, float y, float size, SKColor col, SKColor? halo, float tilt)
    {
        if (string.IsNullOrEmpty(s) || col.Alpha == 0) return;
        using (var p = Glyphs(s, size))
        {
            var b = p.Bounds; c.Save();
            c.Translate(x, y); c.RotateDegrees(tilt * 57.3f); c.Scale(1, -1); c.Translate(-b.Left - b.Width / 2, -b.Top - b.Height / 2);
            if (halo is SKColor h) using (var q = Round(Fade(h, col.Alpha / 255.0 * 0.9), size * 0.2f)) c.DrawPath(p, q);
            using (var q = Fill(col)) c.DrawPath(p, q);
            c.Restore();
        }
    }
    static void Shape(SKCanvas c, SKPath p, SKColor col, SKColor halo) { using (var q = Round(halo, 2.4f)) c.DrawPath(p, q); using (var b = Fill(col)) c.DrawPath(p, b); }
    static void Heart(SKCanvas c, float x, float y, float r, SKColor col, SKColor halo)
    {
        SKPoint Q(float a, float b) => new SKPoint(x + a * r, y + b * r);
        using (var p = new SKPath()) { p.MoveTo(Q(0, -0.9f)); p.CubicTo(Q(-1.5f, 0.1f), Q(-0.8f, 1.25f), Q(0, 0.5f)); p.CubicTo(Q(0.8f, 1.25f), Q(1.5f, 0.1f), Q(0, -0.9f)); p.Close(); Shape(c, p, col, halo); }
    }
    static void Star(SKCanvas c, float x, float y, float r, SKColor col, SKColor halo)
    {
        using (var p = new SKPath())
        {
            for (int i = 0; i < 10; i++) { double q = i / 10.0 * 2 * Math.PI + Math.PI / 2; float k = i % 2 == 0 ? r : r * 0.48f; var pt = new SKPoint(x + Cos(q) * k, y + Sin(q) * k); if (i == 0) p.MoveTo(pt); else p.LineTo(pt); }
            p.Close(); Shape(c, p, col, halo);
        }
    }
}
