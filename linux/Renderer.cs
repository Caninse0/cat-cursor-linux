using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

/// Draws the cat with OpenGL 3.30 through EGL. It works off screen and copies the frame into a Surface,
/// so it never touches the window itself and needs no graphics card beyond what Mesa provides.
sealed unsafe class Renderer
{
    static Renderer shared; static readonly object gate = new object();
    public static Renderer Shared { get { lock (gate) return shared ?? (shared = new Renderer()); } }

    uint program, vao, cbU, cbP;
    IntPtr scratch; int scratchSize;
    sealed class Target { public int w, h; public uint tex, fbo; public long used; }
    readonly List<Target> targets = new List<Target>(); long clock;

    Renderer() { Create(); }

    void Create()
    {
        GLContext.Make();
        uint vs = Compile("cat.vert.glsl", 0x8B31), fs = Compile("cat.glsl", 0x8B30);
        program = GL.glCreateProgram(); GL.glAttachShader(program, vs); GL.glAttachShader(program, fs); GL.glLinkProgram(program);
        int ok; GL.glGetProgramiv(program, GL.LINK_STATUS, &ok);
        if (ok == 0) throw new InvalidOperationException("Shader link: " + Log(program, true));
        GL.glDeleteShader(vs); GL.glDeleteShader(fs);
        GL.glUseProgram(program);
        GL.glUniformBlockBinding(program, GL.glGetUniformBlockIndex(program, "C0"), 0);
        GL.glUniformBlockBinding(program, GL.glGetUniformBlockIndex(program, "C1"), 1);
        uint b; GL.glGenBuffers(1, &b); cbU = b; GL.glGenBuffers(1, &b); cbP = b;
        GL.glGenVertexArrays(1, &b); vao = b;
    }

    static uint Compile(string name, int type)
    {
        string src; using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var m = new MemoryStream()) { r.CopyTo(m); src = Encoding.UTF8.GetString(m.ToArray()); }
        uint s = GL.glCreateShader(type);
        GL.glShaderSource(s, 1, new[] { src }, new[] { src.Length }); GL.glCompileShader(s);
        int ok; GL.glGetShaderiv(s, GL.COMPILE_STATUS, &ok);
        if (ok == 0) throw new InvalidOperationException("Shader " + name + ": " + Log(s, false));
        return s;
    }
    static string Log(uint o, bool program)
    {
        var buf = stackalloc byte[4096]; int len;
        if (program) GL.glGetProgramInfoLog(o, 4096, &len, buf); else GL.glGetShaderInfoLog(o, 4096, &len, buf);
        return Encoding.UTF8.GetString(buf, Math.Max(0, Math.Min(4096, len)));
    }

    Target For(int w, int h)
    {
        var t = targets.Find(x => x.w == w && x.h == h);
        if (t == null)
        {
            if (targets.Count >= 6) { targets.Sort((a, b) => a.used.CompareTo(b.used)); Free(targets[0]); targets.RemoveAt(0); }
            t = new Target { w = w, h = h };
            uint id;
            GL.glGenTextures(1, &id); t.tex = id; GL.glBindTexture(GL.TEXTURE_2D, t.tex);
            GL.glTexParameteri(GL.TEXTURE_2D, GL.TEXTURE_MIN_FILTER, GL.NEAREST); GL.glTexParameteri(GL.TEXTURE_2D, GL.TEXTURE_MAG_FILTER, GL.NEAREST);
            GL.glTexImage2D(GL.TEXTURE_2D, 0, GL.RGBA8, w, h, 0, GL.RGBA, GL.UNSIGNED_BYTE, null);
            GL.glGenFramebuffers(1, &id); t.fbo = id; GL.glBindFramebuffer(GL.FRAMEBUFFER, t.fbo);
            GL.glFramebufferTexture2D(GL.FRAMEBUFFER, GL.COLOR_ATTACHMENT0, GL.TEXTURE_2D, t.tex, 0);
            if (GL.glCheckFramebufferStatus(GL.FRAMEBUFFER) != GL.FRAMEBUFFER_COMPLETE) throw new InvalidOperationException("OpenGL could not make a picture of " + w + " x " + h);
            targets.Add(t);
        }
        t.used = ++clock; return t;
    }
    static void Free(Target t) { uint f = t.fbo, x = t.tex; GL.glDeleteFramebuffers(1, &f); GL.glDeleteTextures(1, &x); }

    /// Fills the surface with one frame. `ox`, `oy` is the canvas point at the bottom left corner.
    public void Draw(RigFrame f, Surface to, float scale, float ox = 0, float oy = 0)
    {
        lock (this)
        {
            try { Try(f, to, scale, ox, oy); }
            catch (Exception e) when (e is InvalidOperationException || e is AccessViolationException)
            {
                // The driver was updated or fell over: start over once, then let the error through.
                foreach (var t in targets) Free(t);
                targets.Clear(); GLContext.Drop(); Create(); Try(f, to, scale, ox, oy);
            }
        }
    }

    void Try(RigFrame f, Surface to, float scale, float ox, float oy)
    {
        var u = f.u; int n = Math.Min(100, f.prims.Count);
        u.view.x = scale; u.view.y = to.h; u.view.z = n; u.headC.x -= ox; u.headC.y -= oy;
        var pr = stackalloc Prim[100];
        for (int i = 0; i < n; i++)
        {
            var q = f.prims[i];
            q.a.x -= ox; q.a.y -= oy; q.b.x -= ox; q.b.y -= oy; q.sh.x -= ox; q.sh.y -= oy; q.sh.z -= ox; q.sh.w -= oy; pr[i] = q;
        }
        var t = For(to.w, to.h);
        GL.glBindBuffer(GL.ARRAY_BUFFER, cbU); GL.glBufferData(GL.ARRAY_BUFFER, (IntPtr)sizeof(Uniforms), &u, GL.STATIC_DRAW);
        GL.glBindBuffer(GL.ARRAY_BUFFER, cbP); GL.glBufferData(GL.ARRAY_BUFFER, (IntPtr)(sizeof(Prim) * n), pr, GL.STATIC_DRAW);
        GL.glBindFramebuffer(GL.FRAMEBUFFER, t.fbo);
        GL.glViewport(0, 0, to.w, to.h);
        GL.glClearColor(0, 0, 0, 0); GL.glClear(GL.COLOR_BUFFER_BIT);
        GL.glUseProgram(program); GL.glBindVertexArray(vao);
        GL.glBindBufferBase(GL.UNIFORM_BUFFER, 0, cbU); GL.glBindBufferBase(GL.UNIFORM_BUFFER, 1, cbP);
        GL.glDrawArrays(GL.TRIANGLES, 0, 3);

        // OpenGL hands the bottom row back first and in red-first order. The surface keeps the top row first in blue-first
        // order, so turn the picture over and swap the channels while copying.
        int need = to.w * to.h * 4;
        if (scratchSize < need) { if (scratch != IntPtr.Zero) Marshal.FreeHGlobal(scratch); scratch = Marshal.AllocHGlobal(need); scratchSize = need; }
        GL.glPixelStorei(GL.PACK_ALIGNMENT, 4);
        GL.glReadPixels(0, 0, to.w, to.h, GL.RGBA, GL.UNSIGNED_BYTE, (void*)scratch);
        var src = (byte*)scratch; var dst = (byte*)to.bits;
        for (int y = 0; y < to.h; y++)
        {
            var s = src + (long)(to.h - 1 - y) * to.w * 4; var d = dst + (long)y * to.w * 4;
            for (int x = 0; x < to.w; x++, s += 4, d += 4) { d[0] = s[2]; d[1] = s[1]; d[2] = s[0]; d[3] = s[3]; }
        }
    }
}
