using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

/// The few OpenGL 3.30 entry points the renderer needs, loaded by name through eglGetProcAddress.
static unsafe class GL
{
    const string Lib = "libGL.so.1";
    [DllImport(Lib)] static extern IntPtr glXGetProcAddress(string name);
    [DllImport(Lib)] static extern IntPtr glXGetProcAddressARB(string name);
    [DllImport("libEGL.so.1")] static extern IntPtr eglGetProcAddress(string name);

    static readonly Dictionary<string, IntPtr> cache = new Dictionary<string, IntPtr>();
    static IntPtr Find(string name)
    {
        lock (cache)
        {
            if (cache.TryGetValue(name, out var hit)) return hit;
            IntPtr p = eglGetProcAddress(name);
            if (p == IntPtr.Zero) p = glXGetProcAddressARB(name);
            if (p == IntPtr.Zero) p = glXGetProcAddress(name);
            if (p == IntPtr.Zero) throw new InvalidOperationException("This graphics driver has no " + name + ", so Cat Cursor cannot draw.");
            cache[name] = p; return p;
        }
    }
    static T Fn<T>(string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Find(name));

    // types
    public const int TEXTURE_2D = 0x0DE1, RGBA8 = 0x8058, RGBA = 0x1908, UNSIGNED_BYTE = 0x1401, TEXTURE_MIN_FILTER = 0x2801, TEXTURE_MAG_FILTER = 0x2800, NEAREST = 0x2600;
    public const int FRAMEBUFFER = 0x8D40, COLOR_ATTACHMENT0 = 0x8CE0, FRAMEBUFFER_COMPLETE = 0x8CD5, TRIANGLES = 0x0004, PACK_ALIGNMENT = 0x0D05, UNPACK_ALIGNMENT = 0x0CF5;
    public const int COMPILE_STATUS = 0x8B81, LINK_STATUS = 0x8B82, UNIFORM_BLOCK_INDEX = 0x8A3A, ARRAY_BUFFER = 0x8892, STATIC_DRAW = 0x88E4, VERTEX_ARRAY = 0x8074, UNIFORM_BUFFER = 0x8A11, COLOR_BUFFER_BIT = 0x4000;

    public delegate void GenTextures(int n, uint* t);
    public delegate void BindTexture(int target, uint t);
    public delegate void TexImage2D(int target, int level, int internalFormat, int w, int h, int border, int format, int type, void* data);
    public delegate void TexParameteri(int target, int pname, int param);
    public delegate void DeleteTextures(int n, uint* t);
    public delegate void GenFramebuffers(int n, uint* f);
    public delegate void BindFramebuffer(int target, uint f);
    public delegate void FramebufferTexture2D(int target, int attachment, int textarget, uint tex, int level);
    public delegate void DeleteFramebuffers(int n, uint* f);
    public delegate int CheckFramebufferStatus(int target);
    public delegate void Viewport(int x, int y, int w, int h);
    public delegate void ClearColor(float r, float g, float b, float a);
    public delegate void Clear(uint mask);
    public delegate void DrawArrays(int mode, int first, int count);
    public delegate void ReadPixels(int x, int y, int w, int h, int format, int type, void* data);
    public delegate void PixelStorei(int pname, int param);
    public delegate uint CreateShader(int type);
    public delegate void ShaderSource(uint s, int count, string[] src, int[] len);
    public delegate void CompileShader(uint s);
    public delegate void GetShaderiv(uint s, int pname, int* v);
    public delegate void GetShaderInfoLog(uint s, int max, int* len, byte* log);
    public delegate void DeleteShader(uint s);
    public delegate uint CreateProgram();
    public delegate void AttachShader(uint p, uint s);
    public delegate void LinkProgram(uint p);
    public delegate void GetProgramiv(uint p, int pname, int* v);
    public delegate void GetProgramInfoLog(uint p, int max, int* len, byte* log);
    public delegate void UseProgram(uint p);
    public delegate void DeleteProgram(uint p);
    public delegate int GetUniformBlockIndex(uint p, string name);
    public delegate void UniformBlockBinding(uint p, int index, int binding);
    public delegate void GenBuffers(int n, uint* b);
    public delegate void BindBuffer(int target, uint b);
    public delegate void BufferData(int target, IntPtr size, void* data, int usage);
    public delegate void DeleteBuffers(int n, uint* b);
    public delegate void BindBufferBase(int target, int index, uint b);
    public delegate void GenVertexArrays(int n, uint* a);
    public delegate void BindVertexArray(uint a);
    public delegate void DeleteVertexArrays(int n, uint* a);
    public delegate IntPtr GetString(int name);
    public delegate void GetIntegerv(int pname, int* v);

    public static GenTextures glGenTextures; public static BindTexture glBindTexture; public static TexImage2D glTexImage2D; public static TexParameteri glTexParameteri; public static DeleteTextures glDeleteTextures;
    public static GenFramebuffers glGenFramebuffers; public static BindFramebuffer glBindFramebuffer; public static FramebufferTexture2D glFramebufferTexture2D; public static DeleteFramebuffers glDeleteFramebuffers; public static CheckFramebufferStatus glCheckFramebufferStatus;
    public static Viewport glViewport; public static ClearColor glClearColor; public static Clear glClear; public static DrawArrays glDrawArrays; public static ReadPixels glReadPixels; public static PixelStorei glPixelStorei;
    public static CreateShader glCreateShader; public static ShaderSource glShaderSource; public static CompileShader glCompileShader; public static GetShaderiv glGetShaderiv; public static GetShaderInfoLog glGetShaderInfoLog; public static DeleteShader glDeleteShader;
    public static CreateProgram glCreateProgram; public static AttachShader glAttachShader; public static LinkProgram glLinkProgram; public static GetProgramiv glGetProgramiv; public static GetProgramInfoLog glGetProgramInfoLog; public static UseProgram glUseProgram; public static DeleteProgram glDeleteProgram;
    public static GetUniformBlockIndex glGetUniformBlockIndex; public static UniformBlockBinding glUniformBlockBinding;
    public static GenBuffers glGenBuffers; public static BindBuffer glBindBuffer; public static BufferData glBufferData; public static DeleteBuffers glDeleteBuffers; public static BindBufferBase glBindBufferBase;
    public static GenVertexArrays glGenVertexArrays; public static BindVertexArray glBindVertexArray; public static DeleteVertexArrays glDeleteVertexArrays;
    public static GetString glGetString; public static GetIntegerv glGetIntegerv;

    static bool loaded;
    public static void Load()
    {
        if (loaded) return;
        glGenTextures = Fn<GenTextures>("glGenTextures"); glBindTexture = Fn<BindTexture>("glBindTexture"); glTexImage2D = Fn<TexImage2D>("glTexImage2D"); glTexParameteri = Fn<TexParameteri>("glTexParameteri"); glDeleteTextures = Fn<DeleteTextures>("glDeleteTextures");
        glGenFramebuffers = Fn<GenFramebuffers>("glGenFramebuffers"); glBindFramebuffer = Fn<BindFramebuffer>("glBindFramebuffer"); glFramebufferTexture2D = Fn<FramebufferTexture2D>("glFramebufferTexture2D"); glDeleteFramebuffers = Fn<DeleteFramebuffers>("glDeleteFramebuffers"); glCheckFramebufferStatus = Fn<CheckFramebufferStatus>("glCheckFramebufferStatus");
        glViewport = Fn<Viewport>("glViewport"); glClearColor = Fn<ClearColor>("glClearColor"); glClear = Fn<Clear>("glClear"); glDrawArrays = Fn<DrawArrays>("glDrawArrays"); glReadPixels = Fn<ReadPixels>("glReadPixels"); glPixelStorei = Fn<PixelStorei>("glPixelStorei");
        glCreateShader = Fn<CreateShader>("glCreateShader"); glShaderSource = Fn<ShaderSource>("glShaderSource"); glCompileShader = Fn<CompileShader>("glCompileShader"); glGetShaderiv = Fn<GetShaderiv>("glGetShaderiv"); glGetShaderInfoLog = Fn<GetShaderInfoLog>("glGetShaderInfoLog"); glDeleteShader = Fn<DeleteShader>("glDeleteShader");
        glCreateProgram = Fn<CreateProgram>("glCreateProgram"); glAttachShader = Fn<AttachShader>("glAttachShader"); glLinkProgram = Fn<LinkProgram>("glLinkProgram"); glGetProgramiv = Fn<GetProgramiv>("glGetProgramiv"); glGetProgramInfoLog = Fn<GetProgramInfoLog>("glGetProgramInfoLog"); glUseProgram = Fn<UseProgram>("glUseProgram"); glDeleteProgram = Fn<DeleteProgram>("glDeleteProgram");
        glGetUniformBlockIndex = Fn<GetUniformBlockIndex>("glGetUniformBlockIndex"); glUniformBlockBinding = Fn<UniformBlockBinding>("glUniformBlockBinding");
        glGenBuffers = Fn<GenBuffers>("glGenBuffers"); glBindBuffer = Fn<BindBuffer>("glBindBuffer"); glBufferData = Fn<BufferData>("glBufferData"); glDeleteBuffers = Fn<DeleteBuffers>("glDeleteBuffers"); glBindBufferBase = Fn<BindBufferBase>("glBindBufferBase");
        glGenVertexArrays = Fn<GenVertexArrays>("glGenVertexArrays"); glBindVertexArray = Fn<BindVertexArray>("glBindVertexArray"); glDeleteVertexArrays = Fn<DeleteVertexArrays>("glDeleteVertexArrays");
        glGetString = Fn<GetString>("glGetString"); glGetIntegerv = Fn<GetIntegerv>("glGetIntegerv");
        loaded = true;
    }
}

/// An off-screen OpenGL context through EGL. No window needed: the cat is drawn into a texture and read back.
static unsafe class GLContext
{
    const string Lib = "libEGL.so.1";
    [DllImport(Lib)] static extern IntPtr eglGetPlatformDisplay(uint platform, IntPtr native, int[] attribs);
    [DllImport(Lib)] static extern IntPtr eglGetDisplay(IntPtr display);
    [DllImport(Lib)] static extern bool eglInitialize(IntPtr dpy, out int major, out int minor);
    [DllImport(Lib)] static extern bool eglBindAPI(uint api);
    [DllImport(Lib)] static extern IntPtr eglChooseConfig(IntPtr dpy, int[] attribs, IntPtr[] configs, int size, out int num);
    [DllImport(Lib)] static extern IntPtr eglCreatePbufferSurface(IntPtr dpy, IntPtr config, int[] attribs);
    [DllImport(Lib)] static extern IntPtr eglCreateContext(IntPtr dpy, IntPtr config, IntPtr share, int[] attribs);
    [DllImport(Lib)] static extern bool eglMakeCurrent(IntPtr dpy, IntPtr draw, IntPtr read, IntPtr ctx);
    [DllImport(Lib)] static extern bool eglDestroySurface(IntPtr dpy, IntPtr surface);
    [DllImport(Lib)] static extern bool eglDestroyContext(IntPtr dpy, IntPtr ctx);
    [DllImport(Lib)] static extern bool eglTerminate(IntPtr dpy);
    [DllImport(Lib)] static extern int eglGetError();

    const uint OPENGL_API = 0x30A2, EGL_PLATFORM_SURFACELESS_MESA = 0x31DD;
    const int SURFACE_TYPE = 0x3033, PBUFFER_BIT = 0x0001, RENDERABLE_TYPE = 0x3040, OPENGL_BIT = 0x0008, RED = 0x3024, GREEN = 0x3023, BLUE = 0x3022, ALPHA = 0x3021, NONE = 0x3038;
    const int CONTEXT_MAJOR = 0x3098, CONTEXT_MINOR = 0x30FB, PBUFFER_WIDTH = 0x3057, PBUFFER_HEIGHT = 0x3056, EGL_NO_CONTEXT = 0, EGL_NO_SURFACE = 0;

    static IntPtr dpy, surface, ctx; static bool made;

    public static void Make()
    {
        if (made) return;
        // The surfaceless platform draws into a texture with no window and no graphics card, which is all the cat needs.
        // It is tried first because the default display wants a DRM device that a plain desktop session often lacks.
        dpy = eglGetPlatformDisplay(EGL_PLATFORM_SURFACELESS_MESA, IntPtr.Zero, null);
        if (dpy == IntPtr.Zero || !eglInitialize(dpy, out _, out _))
        {
            dpy = eglGetDisplay(IntPtr.Zero);
            if (dpy == IntPtr.Zero || !eglInitialize(dpy, out _, out _)) throw new InvalidOperationException("No OpenGL through EGL on this machine (error " + eglGetError() + ").");
        }
        if (!eglBindAPI(OPENGL_API)) throw new InvalidOperationException("This graphics driver has no desktop OpenGL.");
        // The surfaceless platform only offers pbuffer configurations, so that bit has to stay.
        int[] want = { SURFACE_TYPE, PBUFFER_BIT, RENDERABLE_TYPE, OPENGL_BIT, RED, 8, GREEN, 8, BLUE, 8, ALPHA, 8, NONE };
        var configs = new IntPtr[1];
        if (eglChooseConfig(dpy, want, configs, 1, out int n) == IntPtr.Zero || n == 0) throw new InvalidOperationException("No suitable OpenGL configuration.");
        ctx = eglCreateContext(dpy, configs[0], IntPtr.Zero, new[] { CONTEXT_MAJOR, 3, CONTEXT_MINOR, 3, NONE });
        if (ctx == IntPtr.Zero) throw new InvalidOperationException("This graphics driver cannot start OpenGL 3.3.");
        // A 1 x 1 pbuffer only gives the context something to be current on; every real picture goes to a texture.
        surface = eglCreatePbufferSurface(dpy, configs[0], new[] { PBUFFER_WIDTH, 1, PBUFFER_HEIGHT, 1, NONE });
        if (surface == IntPtr.Zero || !eglMakeCurrent(dpy, surface, surface, ctx))
        {
            // Drivers with EGL_KHR_surfaceless_context are happy with no surface at all.
            if (!eglMakeCurrent(dpy, IntPtr.Zero, IntPtr.Zero, ctx)) throw new InvalidOperationException("Could not switch to OpenGL (error " + eglGetError() + ").");
        }
        GL.Load(); made = true;
    }
    public static void Drop()
    {
        if (!made) return;
        eglMakeCurrent(dpy, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (ctx != IntPtr.Zero) eglDestroyContext(dpy, ctx);
        if (surface != IntPtr.Zero) eglDestroySurface(dpy, surface);
        eglTerminate(dpy); dpy = ctx = surface = IntPtr.Zero; made = false;
    }
    public static string Describe()
    {
        try { Make(); return Marshal.PtrToStringAnsi(GL.glGetString(0x1F02)) + " on " + Marshal.PtrToStringAnsi(GL.glGetString(0x1F01)); } catch (Exception e) { return "unavailable: " + e.Message; }
    }
}
