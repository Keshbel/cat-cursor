using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

sealed partial class Model
{
    internal const string DesktopKey = "@desktop";
    string activeApp, ignoredApp, candidate, cachedName;
    IntPtr cachedHandle;
    uint cachedPid;
    readonly uint ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

    public event Action RulesChanged;
    public void Rule(string key, int index)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        key = key.ToLowerInvariant();
        var rules = new Dictionary<string,int>(set.appProfiles);
        if (index < 0) rules.Remove(key);
        else if (index <= 3) rules[key] = index;
        set.appProfiles = rules;
        RulesChanged?.Invoke();
        ignoredApp = null;
        if (rules.Count == 0) ApplyApp("");
        SaveSoon();
    }

    // Sample on the UI thread, even while the overlay is hidden. Ignore short
    // transitions and the settings window so edits apply to the visible profile.
    public void CheckApp()
    {
        if (set.appProfiles.Count == 0) return;
        var h = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(h, out uint pid);
        if (pid == 0 || pid == ownPid) { candidate = null; return; }
        if (h != cachedHandle || pid != cachedPid)
        {
            var name = new StringBuilder(256);
            GameMode.GetClassName(h,name,name.Capacity);
            var cls = name.ToString();
            if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "#32768") return;
            cachedHandle = h; cachedPid = pid;
            cachedName = cls == "Progman" || cls == "WorkerW" ? DesktopKey :
                Path.GetFileName(GameMode.ImagePath(pid)).ToLowerInvariant();
        }
        if (candidate == cachedName) ApplyApp(candidate);
        candidate = cachedName;
    }

    internal void ApplyApp(string key)
    {
        if (key != activeApp) ignoredApp = null;
        activeApp = key;
        if (key == ignoredApp) return;
        if (set.appProfiles.TryGetValue(key, out int next))
        {
            if (next == set.profile) return;
            if (set.returnProfile < 0) set.returnProfile = set.profile;
            SwitchProfile(next);
        }
        else if (set.returnProfile >= 0)
        {
            int original = set.returnProfile;
            set.returnProfile = -1;
            SwitchProfile(original);
            SaveSoon();
        }
    }

    public static void VerifyRules()
    {
        var m = new Model();
        m.set = new Settings { size = 53 };
        m.Rule("UNITY.EXE",1); m.Rule(DesktopKey,2);
        m.ApplyApp("unity.exe");
        if (m.set.profile != 1 || !m.set.autoGame) throw new InvalidDataException("Work");
        m.set.size = 37;
        m.ApplyApp(DesktopKey); if (m.set.profile != 2) throw new InvalidDataException("Desktop");
        m.ApplyApp("other"); if (m.set.size != 53 || m.set.profile != 0) throw new InvalidDataException("Return");
        m.ApplyApp("unity.exe"); if (m.set.size != 37) throw new InvalidDataException("Profile edits");
        m.Profile(3); m.ApplyApp("unity.exe"); if (m.set.profile != 3) throw new InvalidDataException("Override");
        m.ApplyApp(""); m.ApplyApp("unity.exe"); m.Save();
        if (new Model().set.profile != 3) throw new InvalidDataException("Restore after restart");
        m.Rule("unity.exe",-1); m.Rule(DesktopKey,-1);
        if (m.set.profile != 3 || m.set.appProfiles.Any()) throw new InvalidDataException("Rule removal");
    }
}
