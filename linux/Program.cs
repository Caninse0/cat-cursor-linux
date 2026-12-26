using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class Program
{
    public static readonly string Exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;

    static int Main(string[] args)
    {
        string After(string flag) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        bool testing = args.Any(a => a.EndsWith("test") || a == "--sheet" || a == "--icon" || a == "--studio-shot");
        try
        {
            if (After("--sheet") is string sheet) { Still.Sheet(sheet); return 0; }
            if (After("--icon") is string icon) { Still.Icon(icon); return 0; }
            if (After("--studio-shot") is string shot) { Studio.Shot(shot); return 0; }
            if (args.Contains("--studio")) return Studio.Run();
            if (After("--logictest") is string log) return SelfTest.Logic(log) ? 0 : 1;
            if (After("--guard") is string guard) return Guard(int.Parse(guard));
            if (args.Contains("--gl")) { Console.WriteLine(GLContext.Describe()); return 0; }
            return Run(args);
        }
        catch (Exception e)
        {
            try { X11.RestorePointer(); } catch (Exception) { }
            if (testing) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "catcursor-error.txt"), e + "\n"); return 3; }
            Oops(e); return 2;
        }
    }

    /// A second, sleeping copy of the app that gives the arrow back if the first one is killed.
    static int Guard(int pid)
    {
        try { using (var p = System.Diagnostics.Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        System.Threading.Thread.Sleep(150);
        // Only if nothing else started in the meantime, so a fresh start is never robbed of its own pointer.
        if (!System.Diagnostics.Process.GetProcessesByName("CatCursor").Any(p => p.Id != Environment.ProcessId)) X11.RestorePointer(true);
        return 0;
    }

    static int Run(string[] args)
    {
        var model = new Model(); var overlay = new Overlay(model);
        model.Toggled += () => { if (model.set.enabled) overlay.Start(); else overlay.Stop(); };
        Tray.Start(model);
        // The guard has to start before anything opens the display. A child inherits the X connection, and while it
        // holds it the server keeps the cat's windows alive after the app itself has gone.
        if (model.set.hidePointer) try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Exe, "--guard " + Environment.ProcessId) { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception) { }
        if (model.set.enabled) overlay.Start();
        using (var poll = new System.Threading.Timer(_ => model.Poll()))
        {
            poll.Change(1000, 1000);
            using (var wait = new System.Threading.ManualResetEventSlim(false))
            {
                Console.CancelKeyPress += (o, e) => { e.Cancel = true; wait.Set(); };
                AppDomain.CurrentDomain.ProcessExit += (o, e) => { overlay.Stop(); model.Save(); X11.RestorePointer(); };
                wait.Wait();
            }
        }
        overlay.Stop(); model.Save(); X11.RestorePointer(); return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); } catch (IOException) { }
        if (System.Threading.Interlocked.Exchange(ref told, 1) == 0 && Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null)
            Console.Error.WriteLine("Cat Cursor had to stop: " + e.Message + "\n\nThe details are in " + Path.Combine(Store.Folder, "errors.txt"));
    }
}
