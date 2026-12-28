using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

// Observe the foreground window only. No hooks or injection into the game.
sealed class GameMode
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Native.RECT rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Native.POINT point);

    readonly HashSet<string> registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Func<IntPtr> foreground;
    readonly Func<bool> exclusive;
    readonly Func<IntPtr, uint, string> image;
    IntPtr last;
    uint lastPid;
    bool cached, game, excluded, shell;
    int checkedAt;

    public GameMode(Func<IntPtr> foreground = null, Func<bool> exclusive = null, Func<IntPtr, uint, string> image = null)
    {
        this.image = image ?? ((window, pid) => ImagePath(pid));
        this.foreground = foreground ?? Native.GetForegroundWindow;
        this.exclusive = exclusive ?? (() => Native.SHQueryUserNotificationState(out int state) == 0 && state == 3);
        try
        {
            using var store = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
            if (store == null) return;
            foreach (string key in store.GetSubKeyNames())
            {
                using var item = store.OpenSubKey(key);
                if (item?.GetValue("MatchedExeFullPath") is string file && file.Length > 0) registered.Add(file);
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { }
    }

    internal static string ImagePath(uint pid)
    {
        IntPtr handle = Native.OpenProcess(0x1000, false, pid);
        if (handle == IntPtr.Zero) return "";
        try
        {
            var name = new StringBuilder(2048); int n = name.Capacity;
            return QueryFullProcessImageName(handle, 0, name, ref n) ? name.ToString() : "";
        }
        finally { Native.CloseHandle(handle); }
    }

    // null means that an otherwise unknown app may still be a borderless game.
    internal bool? Classify(string image, string window)
    {
        string path = image.ToLowerInvariant();
        string file = Path.GetFileName(path);
        switch (file)
        {
            case "explorer.exe": case "shellexperiencehost.exe": case "startmenuexperiencehost.exe":
            case "unity hub.exe": case "unrealeditor.exe": case "ue4editor.exe":
            case "robloxstudiobeta.exe": case "blender.exe": case "cat cursor.exe":
            case "steam.exe": case "steamwebhelper.exe": case "epicgameslauncher.exe":
            case "leagueclient.exe": case "leagueclientux.exe": case "riotclientux.exe":
            case "discord.exe": case "chrome.exe": case "browser.exe": case "firefox.exe": case "msedge.exe":
            case "code.exe": case "codex.exe": case "chatgpt.exe": return false;
            case "league of legends.exe": case "tftclient.exe": case "valorant.exe":
            case "cs2.exe": case "dota2.exe": case "robloxplayerbeta.exe": case "osu!.exe":
            case "minecraft.windows.exe": case "unity.exe": return true;
        }
        if (DesktopSurface(window) ||
            path.Contains(@"\wallpaper_engine\") || path.Contains(@"\steamworks shared\") ||
            file.Contains("crashreport") || file.EndsWith("launcher.exe")) return false;
        if (window == "UnityWndClass" || window == "UnrealWindow" || window == "Valve001" ||
            window == "RiotWindowClass" || window == "Godot" ||
            file.EndsWith("-shipping.exe") || path.Contains(@"\steamapps\common\") ||
            path.Contains(@"\xboxgames\") || path.Contains(@"\gog games\") ||
            path.Contains(@"\epic games\") && !path.Contains(@"\engine\") && !path.Contains(@"\launcher\") ||
            (file == "javaw.exe" && (path.Contains("minecraft") || window == "GLFW30" || window == "LWJGL")) ||
            registered.Contains(image)) return true;
        return null;
    }

    internal static bool DesktopSurface(string cls) =>
        cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";

    internal static bool Fills(Native.RECT r, Native.RECT area) =>
        area.r > area.l && area.b > area.t && r.l <= area.l + 1 && r.t <= area.t + 1 &&
        r.r >= area.r - 1 && r.b >= area.b - 1;

    static bool VideoPlayer(string file)
    {
        switch (file.ToLowerInvariant())
        {
            case "vlc.exe": case "mpv.exe": case "mpvnet.exe": case "wmplayer.exe":
            case "mpc-hc.exe": case "mpc-hc64.exe": case "mpc-be.exe": case "mpc-be64.exe":
            case "potplayermini.exe": case "potplayermini64.exe": case "videoui.exe": return true;
            default: return false;
        }
    }

    internal static bool CoversMonitor(IntPtr hwnd, string file = "")
    {
        var info = new Native.MONITORINFO { size = Marshal.SizeOf(typeof(Native.MONITORINFO)) };
        // Maximized work windows can extend past the monitor because of invisible resize borders.
        if (IsZoomed(hwnd)) return VideoPlayer(file);
        var origin = new Native.POINT();
        if (!Native.GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref info) ||
            !GetClientRect(hwnd, out var r) || !ClientToScreen(hwnd, ref origin)) return false;
        r.l += origin.x; r.r += origin.x;
        r.t += origin.y; r.b += origin.y;
        return Fills(r,info.all) || VideoPlayer(file) && Fills(r,info.work);
    }

    string currentFile;
    string[] lastRules;
    bool lastAuto;
    public bool Active() => Active(true,Array.Empty<string>());
    public bool Active(bool auto,string[] rules)
    {
        var hwnd = foreground();
        if (hwnd == IntPtr.Zero) return cached;
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        int now = Environment.TickCount;
        if (hwnd != last || pid != lastPid)
        {
            last = hwnd; lastPid = pid;
            var cls = new StringBuilder(256);
            GetClassName(hwnd, cls, cls.Capacity);
            shell = DesktopSurface(cls.ToString());
            string path = image(hwnd,pid);
            currentFile = Path.GetFileName(path);
            Model.RememberApp(currentFile,cls.ToString(),pid);
            var result = Classify(path, cls.ToString());
            excluded = result == false; game = result == true;
        }
        else if (lastRules == rules && lastAuto == auto && unchecked((uint)(now - checkedAt)) < 180) return cached;
        checkedAt = now;
        lastRules = rules; lastAuto = auto;
        bool listed = Array.Exists(rules,x=>string.Equals(x,currentFile,StringComparison.OrdinalIgnoreCase));
        return cached = !IsIconic(hwnd) && (listed || !shell &&
            (CoversMonitor(hwnd,currentFile) || auto && !excluded && (game || exclusive())));
    }
}
