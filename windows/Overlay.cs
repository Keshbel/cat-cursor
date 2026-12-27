using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

/// A see-through window that always stays on top.
class Layer : NativeWindow, IDisposable
{
    Surface s;
    public Layer(bool clickable) => CreateHandle(new CreateParams { Caption = "Cat Cursor layer", Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x8 | 0x80 | 0x08000000 | (clickable ? 0 : 0x20) });
    public Surface Canvas(int w, int h) { if (s == null || s.w != w || s.h != h) { s?.Dispose(); s = new Surface(w, h); } return s; }
    public void Present(int x, int y, double alpha)
    {
        var at = new Native.POINT { x = x, y = y }; var zero = new Native.POINT(); var size = new Native.SIZE { w = s.w, h = s.h };
        var b = new Native.BLEND { alpha = (byte)Math.Round(255 * Math.Max(0, Math.Min(1, alpha))), format = 1 };
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, s.dc, ref zero, 0, ref b, 2);
    }
    public void Show(bool on) => Native.ShowWindow(Handle, on ? 8 : 0);
    public void Raise() => Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x413);        // other always-on-top windows may have covered us
    public void Dispose() { DestroyHandle(); s?.Dispose(); s = null; }
}

/// Hears clicks and scrolling anywhere on the screen. It never registers for the keyboard.
sealed class Ears : NativeWindow, IDisposable
{
    public int left, right, other, events; public double scroll;
    readonly byte[] buf = new byte[128];
    public Ears()
    {
        CreateHandle(new CreateParams { Parent = (IntPtr)(-3) });
        Listen(true);
    }
    public void Listen(bool on)
    {
        Native.RegisterRawInputDevices(new[] { new Native.RAWDEVICE { page = 1, usage = 2, flags = on ? 0x100 : 1, target = on ? Handle : IntPtr.Zero } }, 1, 8 + IntPtr.Size);
        left = right = other = events = 0; scroll = 0;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFF)
        {
            int n = buf.Length, head = 8 + 2 * IntPtr.Size;
            if (Native.GetRawInputData(m.LParam, 0x10000003, buf, ref n, head) > 0 && BitConverter.ToInt32(buf, 0) == 0)
            {
                events++; int f = BitConverter.ToUInt16(buf, head + 4); short d = BitConverter.ToInt16(buf, head + 6);
                if ((f & 1) != 0) left++; if ((f & 4) != 0) right++; if ((f & 0x10) != 0) other++;
                if ((f & 0xC00) != 0) scroll += d / 120.0 * 6;
            }
        }
        base.WndProc(ref m);
    }
    public void Dispose() => DestroyHandle();
}

/// The cat on the screen. Runs on its own thread, so a busy settings window never makes it stutter.
sealed class Overlay
{
    readonly Model model; Thread thread; volatile bool stop;
    readonly ConcurrentQueue<Action> todo = new ConcurrentQueue<Action>();
    public Follower follower; public Yarn yarn;
    public volatile bool HasYarn;
    /// Self-test only: replaces the real mouse, and sees every finished frame.
    public Func<double, MouseSample?> script; public Func<Hearing> hearing = Reach.Now; public Action<double, Surface, Follower> watch; public Action done;
    public Exception failed;
    internal Func<bool> gameActive;
    internal volatile bool paused;
    internal IntPtr layerHandle;

    public Overlay(Model m) { model = m; }
    public void Start()
    {
        if (thread != null) return;
        stop = false; thread = new Thread(() => { try { Loop(); } catch (Exception e) { failed = e; SystemPointer.Restore(true); Program.Oops(e); } }) { IsBackground = true, Name = "cat" };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
    }
    public void Stop() { if (thread == null) return; stop = true; if (Thread.CurrentThread != thread) thread.Join(3000); thread = null; HasYarn = false; SystemPointer.Restore(); }
    public void ToggleYarn() => todo.Enqueue(() => { if (yarn.Present) yarn.Remove(); else yarn.Toss(model.set.ToyFor(model.Current.animal)); });

    // Wake immediately on raw mouse input instead of sleeping through a tap.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr handles, uint timeout, uint mask, uint flags);
    static void Rest(uint ms)
    {
        if (MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, ms, 0x0400, 0) == uint.MaxValue)
            Thread.Sleep((int)ms);
    }

    static bool Down(int key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0;

    void Loop()
    {
        var games = new GameMode();
        Func<bool> detect = () => model.Snoozing || (gameActive != null ? model.set.autoGame && gameActive()
            : (model.set.autoGame || model.set.exclusions.Length>0) && games.Active(model.set.autoGame,model.set.exclusions));
        bool precise = Native.timeBeginPeriod(1) == 0;
        try { RunOverlay(detect, ref precise); }
        finally
        {
            if (precise) Native.timeEndPeriod(1);
            Sounds.Paused = false; paused = false;
        }
    }

    void RunOverlay(Func<bool> detect, ref bool precise)
    {
        var life = new DesktopLife();
        using var friends = new Friends();
        using var frameTimer = new FrameTimer();
        bool blank = false;
        double nextDraw = 0;
        var attention = new Attention();
        var work = new WorkSpace();
        var director = new IdleDirector();
        using (var trail = new PowerLayer()) using (var win = new Layer(false)) using (var ears = new Ears())
        {
            layerHandle = win.Handle;
            yarn = new Yarn(); follower = new Follower();
            Native.GetCursorPos(out var at); double S = Native.Scale(at), before = 0, slow = 1, raise = 0, fade = 1, scripted = 0;
            follower.jump(new P2(at.x / S + 60, -at.y / S + 30)); win.Canvas(8, 8).Clear(); win.Present(at.x, at.y, 0); win.Show(true);
            float? volume = SystemVolume.Read(), said = null; bool busy = false, menu = false, typing = false, away = false, swapped = false, deaf = false; uint lastInput = 0; string pointer = "";
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!stop)
            {
                while (Native.PeekMessage(out var msg, IntPtr.Zero, 0, 0, 1)) { Native.TranslateMessage(ref msg); Native.DispatchMessage(ref msg); }
                if ((script == null || gameActive != null) && detect())
                {
                    if (!paused)
                    {
                        Sounds.Paused = true;
                        win.Show(false); life = new DesktopLife(); friends.Reset(); trail.Reset(); yarn.Remove(); HasYarn = false;
                        SystemPointer.Restore(); pointer = "";
                        ears.Listen(false);
                        if (precise) { Native.timeEndPeriod(1); precise = false; }
                        paused = true;
                    }
                    Thread.Sleep(100);
                    continue;
                }
                if (paused)
                {
                    precise = Native.timeBeginPeriod(1) == 0;
                    Native.GetCursorPos(out at); S = Native.Scale(at);
                    follower = new Follower();
                    follower.jump(new P2(at.x / S, -at.y / S));
                    volume = SystemVolume.Read(); said = null; typing = false;
                    var input = new Native.LASTINPUT { size = 8 }; Native.GetLastInputInfo(ref input); lastInput = input.time;
                    slow = 1; fade = 0;
                    ears.Listen(true); win.Present(at.x, at.y, 0); win.Show(true);
                    attention = new Attention(); work = new WorkSpace(); director = new IdleDirector(); nextDraw = 0; blank = false;
                    Sounds.Paused = false; paused = false;
                }
                while (todo.TryDequeue(out var job)) job();
                double now = clock.Elapsed.TotalSeconds, dt = Math.Max(0.001, Math.Min(0.05, now - before)); before = now; slow += dt; raise += dt;
                if (Native.GetCursorPos(out var spot)) at = spot;       // refused on the permission screen: stay where we were
                var ci = new Native.CURSORINFO { size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.CURSORINFO)) }; bool known = Native.GetCursorInfo(ref ci);

                if (slow > 0.2)     // things that only need checking a few times a second
                {
                    if (model.set.keepClear || model.set.quietWork)
                    {
                        var info = new Native.MONITORINFO { size = 40 };
                        if (Native.GetMonitorInfo(Native.MonitorFromPoint(at, 2), ref info))
                        {
                            double margin = (140 * model.set.size / 100 + 12) * S;
                            if (at.x > info.all.r - margin) follower.clearSide = -1;
                            else if (at.x < info.all.l + margin) follower.clearSide = 1;
                        }
                    }
                    slow = 0; swapped = Native.GetSystemMetrics(23) != 0;
                    double s2 = Native.Scale(at); if (s2 != S) { trail.Reset(); follower.jump(new P2(follower.pos.x * S / s2, follower.pos.y * S / s2)); S = s2; }     // moved to a screen with another zoom level
                    var v = SystemVolume.Read(); if (v is float a && volume is float b && Math.Abs(a - b) > 0.004f) said = a; volume = v;
                    busy = known && (ci.cursor == SystemPointer.Starting || ci.cursor == SystemPointer.Wait);
                    var gt = new Native.GUITHREAD { size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.GUITHREAD)) };
                    menu = Native.GetGUIThreadInfo(0, ref gt) && (gt.flags & 0x14) != 0;
                    away = false;
                    var hears = script == null ? hearing() : Hearing.all; deaf = hears != Hearing.all; away |= hears == Hearing.elsewhere;
                    if (!away) win.Raise();     // the taskbar comes forward whenever it is used
                }
                // Something was typed if Windows saw input and the mouse did nothing. No key is ever read.
                // Windows hides clicks in administrator programs from us, so there the guess would be wrong.
                var li = new Native.LASTINPUT { size = 8 }; Native.GetLastInputInfo(ref li); bool typed = li.time != lastInput && ears.events == 0; lastInput = li.time;
                MouseSample m;
                if (script != null) { scripted += dt; if (!(script(scripted) is MouseSample x)) { done?.Invoke(); return; } m = x; }
                else
                {
                    m = new MouseSample { p = new P2(at.x / S, -at.y / S), left = Down(swapped ? 2 : 1), right = Down(swapped ? 1 : 2), other = Down(4), leftClicks = swapped ? ears.right : ears.left, rightClicks = swapped ? ears.left : ears.right, otherClicks = ears.other, scroll = ears.scroll, volume = said, busy = busy, small = menu, typed = typed };
                    said = null;
                }
                if (typed && !deaf && model.set.hideTyping && follower.idle > 0.3) typing = true;
                ears.left = ears.right = ears.other = ears.events = 0; ears.scroll = 0;

                double k = model.set.size / 100; follower.size = k; follower.allowSleep = model.set.naps; follower.toy = model.set.ToyFor(model.Current.animal);
                follower.reactions = model.set;
                bool discreet = script == null && model.set.discreet && (!model.set.hidePointer || model.set.keepClear);
                var prefs = model.set;
                var animal = model.Current.animal;
                int strokes = life.Strokes;
                if (script == null)
                {
                    follower.working = work.Step(dt,prefs,m);
                    director.Step(dt,m,prefs,follower,animal,follower.working || away || typing || menu || attention.Focused,
                        unchecked((uint)Environment.TickCount-li.time));
                    life.Behaviour(director.Peek,prefs.holdLedge);
                }
                bool detached = script == null && life.Step(dt,m,S,follower,model.set,model.Current);
                if (script != null) follower.step(dt,m);
                if (strokes != life.Strokes && prefs.rememberPet && animal!=Animal.picture)
                {
                    bool increased=prefs.Stroke(animal);
                    director.Petted(prefs.strokes[(int)animal],increased);
                    if (increased) System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(model.SaveSoon));
                }
                double attentionAlpha = script == null ? attention.Step(dt,model.set,m,typed && !deaf,menu,known ? ci.cursor : IntPtr.Zero) : 1;
                if (script == null && !detached && !follower.working && !attention.Focused && !model.mixing && follower.cue is Act cue) model.Sound(cue);
                if (follower.idle < 0.05 || deaf || !model.set.hideTyping || !discreet && follower.calm > 30 && follower.anim.act == Act.play) typing = false;     // long over: come back and play

                // The arrow becomes the dot. Asked again now and then, because Windows reloads its pointers when the theme changes.
                string want = script != null || !model.set.hidePointer || model.set.keepClear || away || detached || attentionAlpha < 1 ? "own" : (model.set.showDot && !typing ? "dot" : "none") + S;
                if (want != pointer || raise > 2) { if (want == "own") SystemPointer.Restore(); else SystemPointer.Replace(want.StartsWith("dot"), S); pointer = want; }
                if (raise > 2) raise = 0;

                double target = away || typing && !detached ? 0 : detached ? (attention.Focused ? 0 : 1) : Math.Min(attentionAlpha, discreet && follower.idle > 2.5 ? 0.32 : 1);
                if (follower.working && !detached) target = Math.Min(target,.16);
                fade += (target - fade) * (1 - Math.Exp(-10 * dt));
                double z = S * k * follower.shrink, x0 = follower.pos.x * S - Rig.OriginX * z, y0 = -follower.pos.y * S + Rig.OriginY * z;
                int left = (int)Math.Floor(x0), bottom = (int)Math.Ceiling(y0), w = (int)Math.Ceiling(Rig.CanvasW * z) + 1, h = (int)Math.Ceiling(Rig.CanvasH * z) + 1;
                var style = model.Current;
                bool saving = script == null && RuntimeStats.BatterySaver(model.set);
                int cap = RuntimeStats.Cap(model.set.fps, saving);
                long renderStart = System.Diagnostics.Stopwatch.GetTimestamp();
                if (detached || follower.working) trail.Reset();
                else if (trail.Step(dt, style, follower, S, fade * model.set.opacity, fade < 0.5,model.set)) win.Raise();
                if (script == null) friends.Step(dt, at, S, follower, model.set, style, detached, fade * model.set.opacity, yarn);
                int fps = FramePacer.Rate(cap, follower.idle, detached || trail.Visible || yarn.Moving ||
                    m.left || m.right || m.other || follower.anim.act != Act.idle && follower.anim.act != Act.sit && follower.anim.act != Act.sleep);
                if (fade <= .01 && script == null)
                {
                    if (!blank) win.Present(left, bottom - h, 0);
                    blank = true;
                }
                else
                {
                    blank = false;
                    var c = win.Canvas(w, h); Still.Live(c, follower.anim, style, (float)z, (float)((left - x0) / z), (float)((y0 - bottom) / z));
                    if (detached) life.Clip(c,left,bottom-h);
                    win.Present(left, bottom - h, fade * model.set.opacity); RuntimeStats.Frame(renderStart, fps); watch?.Invoke(scripted, c, follower);
                }

                yarn.Step(dt, at, m.left, S); HasYarn = yarn.Present;

                if (script != null) Thread.Sleep(8);
                else if (blank) { nextDraw = 0; Rest(80); }
                else if (fps == 0) { nextDraw = 0; if (Native.DwmFlush() != 0) Thread.Sleep(15); }
                else
                {
                    // Carry fractional milliseconds across frames without catching up after stalls.
                    double period = 1d / fps;
                    if (nextDraw < now - period || nextDraw > now + period) nextDraw = now;
                    nextDraw += period;
                    frameTimer.Wait(nextDraw - clock.Elapsed.TotalSeconds);
                }
            }
            yarn.Remove();
        }
    }
}
