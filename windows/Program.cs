using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;

static class Program
{
    public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
    const string Id = @"Local\CatCursor.App";
    static Tray tray;

    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        string After(string flag) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (After("--guard") is string pid) return Guard(int.Parse(pid));
        bool testing = args.Any(a => a.EndsWith("test") || a == "--sheet" || a == "--icon");
        try
        {
            if (After("--sheet") is string sheet) { Still.Sheet(sheet); Toys.Sheet(Path.ChangeExtension(sheet, null) + "-toys.png"); return 0; }
            if (After("--icon") is string icon) { Still.Ico(Style.Builtins[0], icon); return 0; }
            if (After("--companiontest") is string qa) { CompanionTest.Run(qa); return 0; }
            if (After("--gametest") is string report) { GameModeTest.Run(report); return 0; }
            if (After("--herotest") is string heroes) { HeroTest.Run(heroes); return 0; }
            if (After("--logictest") is string log) return SelfTest.Logic(log) ? 0 : 1;
            if (After("--screentest") is string shots) return SelfTest.Screen(shots) ? 0 : 1;
            if (After("--studiotest") is string win) return SelfTest.StudioTest(win) ? 0 : 1;
            return Run(args);
        }
        catch (Exception e)
        {
            SystemPointer.Restore();
            if (testing) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "catcursor-error.txt"), e + "\n"); return 3; }
            Oops(e); return 2;
        }
    }

    static int Run(string[] args)
    {
        using (var one = new Mutex(true, Id, out bool first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Show"))
        {
            if (!first) { show.Set(); return 0; }       // already running: just open its window
            AppDomain.CurrentDomain.UnhandledException += (o, e) => SystemPointer.Restore(true);
            AppDomain.CurrentDomain.ProcessExit += (o, e) => SystemPointer.Restore();
            Process.Start(new ProcessStartInfo(Exe, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            var model = new Model(); var overlay = new Overlay(model); tray = new Tray(model, overlay, app);
            model.Toggled += () => { if (model.set.enabled) overlay.Start(); else overlay.Stop(); };
            model.Daily(DateTime.Today);
            var appRules = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            appRules.Tick += (s,e) => model.CheckApp();
            void UpdateTimer() => appRules.IsEnabled = model.set.appProfiles.Count > 0;
            model.RulesChanged += UpdateTimer;
            UpdateTimer();
            var daily = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            daily.Tick += (s,e) => model.Daily(DateTime.Today); daily.Start();
            if (model.set.enabled) overlay.Start();
            if(model.set.autoUpdate && Environment.GetEnvironmentVariable("CATCURSOR_DIR")==null)
                app.Dispatcher.BeginInvoke(new Action(()=>Extras.AutoUpdate(model)));
            if (!args.Contains("--background")) tray.OpenStudio();
            app.SessionEnding += (o, e) => { overlay.Stop(); model.Save(); };
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(tray.OpenStudio)), null, -1, false);
            app.Run();
            wait.Unregister(null); overlay.Stop(); model.Save(); tray.Dispose(); return 0;
        }
    }

    /// A second, sleeping copy of the app that gives the arrow back if the first one is killed.
    static int Guard(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        Thread.Sleep(150);
        if (!Mutex.TryOpenExisting(Id, out var again)) SystemPointer.Restore(true); else again.Dispose();     // unless it was started anew
        return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); } catch (IOException) { }
        if (Interlocked.Exchange(ref told, 1) == 0 && Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null)
            MessageBox.Show(Lang.L("error.stopped", "reason", e.Message) + "\n\n" + Lang.L("error.details", "file", Path.Combine(Store.Folder, "errors.txt")), "Cat Cursor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : NativeWindow, IDisposable
{
    readonly Model model; readonly Overlay overlay; readonly System.Windows.Application app; readonly NotifyIcon icon; Studio studio; string drawn; IntPtr handle;

    readonly bool pauseKey;
    public Tray(Model m, Overlay o, System.Windows.Application a)
    {
        model = m; overlay = o; app = a; CreateHandle(new CreateParams());
        Native.RegisterHotKey(Handle, 1, 0x4000 | 1 | 2 | 4, 'C');       // Ctrl + Alt + Shift + C
        pauseKey = Native.RegisterHotKey(Handle,2,0x4000 | 1 | 2 | 4,'P');
        icon = new NotifyIcon { Text = "Cat Cursor", ContextMenuStrip = new ContextMenuStrip { ImageScalingSize = new Size(28, 28) } };
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        icon.ContextMenuStrip.Opening += (s, e) => { Fill(icon.ContextMenuStrip.Items); e.Cancel = false; };
        Fill(icon.ContextMenuStrip.Items); Draw(); icon.Visible = true; model.Changed += Draw;
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) {
        if (m.WParam.ToInt32()==2) model.Snooze(model.Snoozing ? 0 : model.set.pauseMinutes);
        else { model.Snooze(0); model.Toggle(!model.set.enabled); }
    } base.WndProc(ref m); }

    /// The icon follows the chosen style.
    void Draw()
    {
        var s = model.Current; if (drawn == s.Key) return; drawn = s.Key;
        using (var b = Still.Head(s, Math.Max(16, SystemInformation.SmallIconSize.Width))) { var h = b.GetHicon(); icon.Icon = Icon.FromHandle(h); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); handle = h; }
    }
    void Fill(ToolStripItemCollection l)
    {
        void Add(string t, Action a, bool on = false, string keys = null, bool ok = true) => l.Add(new ToolStripMenuItem(t, null, (s, e) => a()) { Checked = on, ShortcutKeyDisplayString = keys, Enabled = ok });
        l.Clear();
        Add(Lang.L(model.set.enabled ? "menu.off" : "menu.on"), () => model.Toggle(!model.set.enabled), false, "Ctrl+Alt+Shift+C"); l.Add(new ToolStripSeparator());
        string T(string ru,string en) => Lang.Now.code=="ru" ? ru : en;
        var pause = new ToolStripMenuItem(model.Snoozing ? T("Возобновить","Resume") : T("Пауза","Pause"));
        if(model.Snoozing) pause.Click += (o,e)=>model.Snooze(0);
        else foreach(int minutes in new[]{5,15,30}) pause.DropDownItems.Add(new ToolStripMenuItem(minutes+T(" мин"," min"),null,(o,e)=>{ model.set.pauseMinutes=minutes; model.SaveSoon(); model.Snooze(minutes); }));
        if (pauseKey) pause.ShortcutKeyDisplayString="Ctrl+Alt+Shift+P";
        pause.Enabled=model.set.enabled; l.Add(pause);
        var profiles = new ToolStripMenuItem(T("Профиль","Profile"));
        foreach(int i in Enumerable.Range(0,4)) profiles.DropDownItems.Add(new ToolStripMenuItem(Studio.ProfileName(i),null,(o,e)=>model.Profile(i)){Checked=i==model.set.profile});
        l.Add(profiles);
        var styles = new ToolStripMenuItem(Lang.L("menu.style")); ((ToolStripDropDownMenu)styles.DropDown).ImageScalingSize = new Size(28, 28);
        foreach (var s in model.All) { string id = s.id; styles.DropDownItems.Add(new ToolStripMenuItem(s.Title.Replace("&", "&&"), Studio.ThumbPicture(s, 56), (o, e) => model.Select(id)) { Checked = id == model.Current.id }); }
        l.Add(styles);
        Add(Lang.L(overlay.HasYarn ? "menu.yarnAway" : "menu.yarnThrow"), overlay.ToggleYarn, ok: model.set.enabled);
        Add(Lang.L("menu.sounds"), () => model.EnableSounds(!model.set.sounds), model.set.sounds); l.Add(new ToolStripSeparator());
        Add(Lang.L("mix.open"), () => { OpenStudio(); studio.ShowMixer(); });
        Add(Lang.L("menu.customize"), OpenStudio); Add(Lang.L("menu.quit"), app.Shutdown);
    }
    public void OpenStudio()
    {
        if (studio == null) { studio = new Studio(model); studio.Closed += (o, e) => studio = null; System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(studio); }
        else studio.OpenTab(5);
        if (studio.WindowState == System.Windows.WindowState.Minimized) studio.WindowState = System.Windows.WindowState.Normal;
        studio.Show(); studio.Activate();
    }
    public void Dispose() { Native.UnregisterHotKey(Handle, 1); if(pauseKey) Native.UnregisterHotKey(Handle,2); icon.Visible = false; icon.Dispose(); DestroyHandle(); }
}
