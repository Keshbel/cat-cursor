using System;
using System.Runtime.InteropServices;
using static M;

// Positions are desktop coordinates in logical points, positive y upward.
// Inspect only the active window rectangle. Never move or focus other apps.
sealed class DesktopLife
{
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Native.RECT bounds);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);

    struct Scene
    {
        public Native.RECT work, screen, window;
        public IntPtr monitor, active;
        public bool peek, moving;

        public static Scene Read(P2 pointer, double scale, bool includeWindow)
        {
            var p = new Native.POINT { x = (int)Math.Round(pointer.x * scale), y = (int)Math.Round(-pointer.y * scale) };
            var info = new Native.MONITORINFO { size = Marshal.SizeOf(typeof(Native.MONITORINFO)) };
            var id = Native.MonitorFromPoint(p, 2);
            if (!Native.GetMonitorInfo(id, ref info)) return default;
            var scene = new Scene { monitor = id, work = info.work, screen = info.all };
            if (!includeWindow) return scene;
            // Do not peek through the seam onto a neighbouring monitor.
            scene.peek = info.all.r == info.work.r && Native.MonitorFromPoint(new Native.POINT {
                x = info.all.r + 1, y = info.work.b - (int)(38 * scale) }, 0) == IntPtr.Zero;
            var window = Native.GetForegroundWindow();
            if (window != IntPtr.Zero && !IsIconic(window) && GetWindowRect(window, out scene.window))
            {
                scene.active = window;
                var t = new Native.GUITHREAD { size = Marshal.SizeOf(typeof(Native.GUITHREAD)) };
                scene.moving = Native.GetGUIThreadInfo(0, ref t) && (t.flags & 2) != 0 && t.moveSize == window;
            }
            return scene;
        }
    }

    Scene scene;
    P2? last;
    Follower current;
    double calm, refresh, lastScale;
    bool parked;
    float pitch;

    public bool Step(double dt, MouseSample mouse, double scale, Follower f, Settings settings, Style style)
    {
        if (current != f)
        {
            current = f; last = null; parked = false; calm = refresh = pitch = 0;
        }
        if (settings.observer || settings.desktopLife)
        {
            refresh -= dt;
            if (refresh <= 0 || lastScale != scale)
            {
                scene = Scene.Read(mouse.p, scale, settings.desktopLife);
                lastScale = scale;
                refresh = scene.moving || mouse.left ? .035 : .18;
            }
        }
        bool detached = Advance(dt, mouse, scale, f, settings);
        IdleShowcase.Update(f.anim, style, mouse.p, f.pos, f.size, detached, settings.desktopLife, dt);
        return detached;
    }

    bool Advance(double dt, MouseSample m, double scale, Follower f, Settings s)
    {
        f.followSpeed = Math.Min(2, Math.Max(.4, s.followSpeed));
        var anim = f.anim;
        anim.pose.rollY += pitch;
        pitch = 0;
        bool input = !last.HasValue || hypot(m.p.x - last.Value.x, m.p.y - last.Value.y) > .5 ||
            m.typed || m.left || m.right || m.other || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0;
        last = m.p;
        calm = input || !(s.observer || s.desktopLife) ? 0 : calm + dt;
        double k = f.size;
        var work = scene.work;
        double right = work.r / scale, left = work.l / scale, ground = -work.b / scale + 8*k;
        double home = right - 94*k;
        var w = scene.window;
        bool ledge = s.desktopLife && scene.active != IntPtr.Zero &&
            w.t >= work.t + 105*k*scale && w.r <= work.r - 80*k*scale &&
            w.r > work.l + 200*k*scale && w.r - w.l >= 155*k*scale &&
            w.b - w.t > 130*k*scale && w.t < work.b - 90*k*scale;
        bool riding = ledge && scene.moving && m.leftClicks + m.rightClicks + m.otherClicks == 0;
        if (scene.monitor == IntPtr.Zero || !(s.observer || s.desktopLife && calm >= 12 || riding))
        {
            if (parked)
            {
                f.jump(m.p);
                f.idle = f.calm = 0;
                anim.play(Act.idle);
                parked = false;
            }
            f.step(dt, m);
            return false;
        }
        if (!parked)
        {
            f.Detach();
            parked = true;
        }

        f.calm = f.idle = calm;
        // A short promenade, then peer over the edge. For a floating window,
        // approach its right side, climb up and perch on the title bar.
        double x = home, y = ground;
        bool peek = false, climbing = false;
        if (riding || ledge && calm >= 21 && calm < 34)
        {
            double top = -w.t / scale + 4*k;
            double foot = Math.Max(ground, -w.b / scale + 26*k);
            double edge = w.r / scale;
            if (!riding && calm < 29)
            {
                float t = clamp01((float)((calm - 24) / 5));
                x = edge + 14*k;
                y = foot + (top - foot) * smooth(t);
                climbing = calm >= 23.8;
            }
            else
            {
                x = edge - 70*k;
                y = top;
            }
        }
        else if (calm >= 12 && calm < 21)
        {
            double range = Math.Min((right-left)*.32, 320*k);
            x -= range * Math.Sin(Math.PI * Math.Min(1, (calm-12)/6));
            if (s.desktopLife && scene.peek && calm >= 18)
            {
                peek = true;
                x = right + (calm < 19 ? 49 : 5)*k;
            }
        }

        double dx = x - f.pos.x, dy = y - f.pos.y;
        double distance = hypot(dx,dy);
        // Long jumps are screen changes. Never sweep across another monitor.
        bool snap = f.pos.x < left || f.pos.x > scene.screen.r / scale + 60*k ||
            f.pos.y < ground - 20*k || f.pos.y > -work.t / scale;
        double amount = snap ? 1 : 1 - Math.Exp(-(riding ? 28 : climbing ? 12 : 6)*dt);
        f.pos.x += dx * amount;
        f.pos.y += dy * amount;
        double speed = snap ? 0 : distance * amount / (k*dt);
        bool walking = speed > 16 && !riding && !peek;
        float heading = climbing || peek ? -2.96f : walking ? dx > 0 ? -.38f : -2.76f : -PI / 2;
        anim.heading += wrapAngle(heading - anim.heading) * (float)(1 - Math.Exp(-9*dt));
        anim.gait = clamp((float)speed/65, 1.1f, 3.2f);
        anim.push = riding ? clamp((float)(dx/(k*45)), -1, 1) : 0;
        Act act = climbing ? Act.walk : walking ? speed > 225 ? Act.run : Act.walk :
            calm >= 42 && f.allowSleep ? Act.sleep : riding ? Act.loading : Act.sit;
        if (anim.act == Act.sleep && act == Act.sit) act = Act.wake;
        if (anim.act == Act.wake && !anim.finished && act == Act.sit) act = Act.wake;
        anim.play(act);
        anim.step((float)dt);
        if (climbing)
        {
            pitch = 1.36f * smooth((float)((calm-23.8)/.45)) * smooth((float)((29-calm)/.45));
            anim.pose.rollY -= pitch;
        }
        return true;
    }

    internal static void Verify()
    {
        void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("Desktop life: " + description);
        }
        var life = new DesktopLife { scene = new Scene {
            monitor = (IntPtr)1, active = (IntPtr)2, peek = true,
            screen = new Native.RECT { l = -1920, r = 0, t = 0, b = 1080 },
            work = new Native.RECT { l = -1920, r = 0, t = 0, b = 1020 },
            window = new Native.RECT { l = -1400, r = -500, t = 300, b = 970 }
        } };
        var settings = new Settings { observer = true, desktopLife = true };
        var f = new Follower();
        var mouse = new MouseSample { p = new P2(-640,-350) };
        bool Step() => life.Advance(.02, mouse, 1.5, f, settings);
        void Wait(double seconds) { for (int i=0; i<(int)(seconds*50); i++) Step(); }
        Check(Step() && f.pos.x < 0 && f.pos.y == -672, "scaled work area");
        Wait(2);
        mouse.leftClicks = 1;
        Check(Step() && f.cue == null && f.anim.act == Act.sit, "observe ignores clicks");
        mouse.leftClicks = 0;
        Wait(14.5);
        Check(f.pos.x < -240 && f.anim.act == Act.walk, "walk");
        Wait(5);
        Check(f.pos.x > 0, "peek");
        Wait(7);
        Check(f.anim.pose.rollY < -1 && f.pos.y > -620 && f.pos.y < -200, "climb");
        Wait(5);
        Check(Math.Abs(f.pos.y + 196) < 1, "perch");
        life.scene.moving = true;
        life.scene.window.r -= 150;
        mouse.left = true;
        Wait(.5);
        Check(Math.Abs(f.pos.x + 503.333) < 1 && f.anim.act == Act.loading, "ride");
        life.scene.moving = mouse.left = false;
        Wait(43);
        Check(f.anim.act == Act.sleep && Math.Abs(f.pos.y+672) < 1, "sleep");
        settings.observer = false;
        mouse.leftClicks = 1;
        Check(!Step() && f.cue == Act.leftPaw, "immediate click on return");
        var slow = new Follower(); var fast = new Follower();
        settings.desktopLife = false;
        mouse.leftClicks = 0;
        settings.followSpeed = .4; life.Advance(.02,mouse,1.5,slow,settings);
        settings.followSpeed = 2; life.Advance(.02,mouse,1.5,fast,settings);
        Check(fast.pos.x < slow.pos.x && fast.pos.x > mouse.p.x, "follow speed");
    }
}
