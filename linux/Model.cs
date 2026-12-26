using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

static class Store
{
    /// Tests set CATCURSOR_DIR and get their own settings, so they never touch the real ones.
    public static readonly string Folder = Environment.GetEnvironmentVariable("CATCURSOR_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "cat-cursor");
    static Store() { Directory.CreateDirectory(Folder); }

    // Settings and the style dictionaries are plain fields, so fields have to be switched on explicitly.
    public static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { WriteIndented = true, IncludeFields = true };

    /// Writes through a temporary file, so a crash never leaves half a settings file behind.
    public static void Write(string name, object o)
    {
        string p = Path.Combine(Folder, name), t = p + ".new";
        File.WriteAllText(t, JsonSerializer.Serialize(o, Opts));
        if (File.Exists(p)) File.Replace(t, p, null); else File.Move(t, p);
    }
}

sealed class Settings
{
    public string selected = "midnight";
    public bool enabled = true, hidePointer = true, showDot = true, hideTyping = true, naps = true, sounds = true;
    public double size = 72, opacity = 1, soundVolume = 0.5;
}

sealed class Model
{
    public Settings set = new Settings();
    public readonly List<Style> custom = new List<Style>();
    volatile Style now = Style.Builtins[0];
    public Style Current => now;                    // the cat's thread reads this, so a style is replaced, never changed in place
    public event Action Changed;                    // the style, or the list of styles
    public event Action Toggled;
    Timer saving;

    public Model()
    {
        string s = Path.Combine(Store.Folder, "settings.json"), l = Path.Combine(Store.Folder, "styles.json");
        try { if (File.Exists(s)) set = JsonSerializer.Deserialize<Settings>(File.ReadAllText(s), Store.Opts) ?? set; } catch (Exception e) when (e is JsonException || e is IOException || e is NotSupportedException) { }
        set.size = Math.Max(36, Math.Min(150, set.size)); set.opacity = Math.Max(0.3, Math.Min(1, set.opacity)); set.soundVolume = Math.Max(0.05, Math.Min(1, set.soundVolume));
        try
        {
            if (File.Exists(l))
                foreach (var node in JsonNode.Parse(File.ReadAllText(l)) as JsonArray ?? new JsonArray())
                    if (node is JsonObject o) custom.Add(Style.FromJson(o));
        }
        catch (Exception e) when (!(e is OutOfMemoryException))
        {
            custom.Clear();
            try { File.Copy(l, Path.Combine(Store.Folder, "styles-unreadable-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".json")); } catch (IOException) { }
        }
        now = Find();
    }

    Style Find() => custom.Concat(Style.Builtins).FirstOrDefault(x => x.id == set.selected) ?? Style.Builtins[0];
    public IEnumerable<Style> All => Style.Builtins.Concat(custom);
    void Touch() { now = Find(); SaveSoon(); Changed?.Invoke(); }
    public void Select(string id) { set.selected = id; Touch(); }

    /// Changing a built-in style makes a copy first, so the originals always stay.
    public void Edit(Action<Style> change)
    {
        var old = now; var s = old.Copy(); change(s);
        if (s.Key == old.Key) return;
        if (s.IsBuiltin) { s.id = NewId(); if (s.name == old.name) s.name = "My " + old.name; custom.Add(s); set.selected = s.id; }
        else { int i = custom.FindIndex(x => x.id == s.id); if (i < 0) return; custom[i] = s; }
        Touch();
    }
    static string NewId() => Guid.NewGuid().ToString().ToUpperInvariant();
    public void Add(Style s) { custom.Add(s); Select(s.id); }
    public void Duplicate() { var s = now.Copy(); s.id = NewId(); s.name = "My " + s.name.Replace("My ", ""); Add(s); }
    public void Remove(Style s) { custom.RemoveAll(x => x.id == s.id); if (set.selected == s.id) set.selected = "midnight"; Touch(); }
    public void UsePicture(string file) { string n = NewId() + Path.GetExtension(file); File.Copy(file, Path.Combine(Store.Folder, n)); Edit(s => { s.animal = Animal.picture; s.imageFile = n; }); }

    public void Toggle(bool on) { if (set.enabled == on) return; set.enabled = on; SaveSoon(); Toggled?.Invoke(); }
    public void Sound(Act a) { if (set.sounds) Sounds.Play(a, now.animal, set.soundVolume); }

    public void SaveSoon() { if (saving == null) saving = new Timer(_ => Save()); saving.Change(400, Timeout.Infinite); }
    public void Save()
    {
        lock (custom) try
            {
                Store.Write("settings.json", set);
                Store.Write("styles.json", custom.Select(s => s.ToJson()).ToArray());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }        // disk full or locked: try again at the next change
    }

    /// A .desktop file in the user's autostart folder, which every desktop environment honours.
    static string Autostart => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "autostart", "cat-cursor.desktop");
    public bool AtLogin
    {
        get { try { return File.Exists(Autostart) && File.ReadAllText(Autostart).Contains(Program.Exe); } catch (IOException) { return false; } }
        set
        {
            try
            {
                if (value) { Directory.CreateDirectory(Path.GetDirectoryName(Autostart)); File.WriteAllText(Autostart, "[Desktop Entry]\nType=Application\nName=Cat Cursor\nExec=" + Program.Exe + " --background\nIcon=cat-cursor\nTerminal=false\nX-GNOME-Autostart-enabled=true\n"); }
                else if (File.Exists(Autostart)) File.Delete(Autostart);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
