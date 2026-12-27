using System;
using System.Runtime.InteropServices;
using static M;

// Positions are desktop coordinates in logical points, positive y upward.
// Use only window geometry. Never move or focus other apps.
sealed partial class DesktopLife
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
                if (DwmGetWindowAttribute(window,9,out var frame,16)==0 && frame.r>frame.l && frame.b>frame.t)
                    scene.window = frame;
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
            ClearPose(); perch = IntPtr.Zero; hold = brace = lean = 0;
            ResetMotion(); current = f; last = null; parked = false; calm = refresh = pitch = 0;
        }
        gesture = settings.interact && Native.GetAsyncKeyState(0xA2) < 0 && Native.GetAsyncKeyState(0xA4) < 0;
        if (settings.observer || settings.desktopLife || settings.interact || settings.reading)
        {
            refresh -= dt;
            if (refresh <= 0 || lastScale != scale)
            {
                var prior = scene.monitor;
                scene = Scene.Read(mouse.p, scale, settings.desktopLife);
                if (scene.monitor != prior || lastScale != scale) ResetMotion();
                lastScale = scale;
                if (neighbor != IntPtr.Zero && !VisibleTop(neighbor,scene.work,scale*f.size,out landing))
                    neighbor = IntPtr.Zero;
                refresh = scene.moving || mouse.left ? .035 : .18;
            }
        }
        if (settings.desktopLife && !searched && support != IntPtr.Zero && !scene.moving &&
            calm >= settings.adventureDelay + 19 && calm < settings.adventureDelay + 20)
            FindNext(scale*f.size);
        bool detached = Advance(dt, mouse, scale, f, settings);
        IdleShowcase.Update(f.anim, style, mouse.p, f.pos, f.size * f.shrink, detached, settings.desktopLife && !touching && treat <= 0, dt);
        return detached;
    }

    bool Advance(double dt, MouseSample m, double scale, Follower f, Settings s)
    {
        ClearPose();
        f.followSpeed = Math.Min(2, Math.Max(.4, s.followSpeed));
        var anim = f.anim;
        anim.pose.rollY += pitch;
        pitch = 0;
        bool moved = last.HasValue && hypot(m.p.x - last.Value.x, m.p.y - last.Value.y) > .5;
        bool input = !last.HasValue || moved ||
            m.typed || m.left || m.right || m.other || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0;
        last = m.p;
        // While observing from a title bar, a mouse move towards Close must
        // not end the visit before Windows can report the disappearing ledge.
        bool keepWatching = s.observer && s.desktopLife && support != IntPtr.Zero &&
            calm >= s.adventureDelay + 17 && !scene.moving;
        calm = input && !keepWatching || !(s.observer || s.desktopLife) ? 0 : calm + dt;
        double k = f.size;
        var work = scene.work;
        double right = work.r / scale, left = work.l / scale, ground = -work.b / scale + 8*k;
        double home = s.restSide == 1 ? (left+right)/2 : s.restSide == 2 ? left+94*k : right-94*k;
        double ceiling = -work.t / scale;
        bool click = m.leftClicks + m.rightClicks + m.otherClicks > 0;
        if (Interact(dt,m,f,s,click || m.left || m.right || m.other || m.scroll != 0,left,right,ground,ceiling)) return true;

        // A click without selection must still tap at its original location.
        drag = m.left ? drag + (moved ? dt : 0) : 0;
        readingLeft = !s.reading || click ? 0 : m.typed || drag > .06 ? 1.5 : Math.Max(0,readingLeft-dt);
        double trip = calm - Math.Max(5,Math.Min(120,s.adventureDelay));
        var w = scene.window;
        bool ledge = s.desktopLife && scene.active != IntPtr.Zero && Fits(w,work,k*scale);
        // Dragging a window during normal work must not summon the pet.
        bool riding = ledge && scene.moving && !click && !m.typed && m.scroll == 0 &&
            (s.observer || support == scene.active && !input);
        bool windowTime = ledge && trip >= 9 && trip < 22;
        bool airborne = leap > 0 && leap < 1;
        if (support != IntPtr.Zero && (!ledge || support != scene.active || !riding && !windowTime ||
            leap > 0 && neighbor == IntPtr.Zero))
        {
            ClearSupport();
            falling = f.pos.y > ground + 1;
            down = 0;
            if (trip >= 9) calm = s.adventureDelay + 22;
            windowTime = airborne = false;
        }
        if ((click || moved || m.scroll != 0 || m.typed) && !s.observer || !(s.desktopLife || s.interact) || scene.monitor == IntPtr.Zero)
        {
            ClearSupport();
            falling = false; afterDrop = 0;
        }
        if (!falling) afterDrop = Math.Max(0, afterDrop - dt);
        if (scene.monitor == IntPtr.Zero || !(s.observer || s.desktopLife && trip >= 0 || riding ||
            readingLeft > 0 || falling || afterDrop > 0))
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
        bool peek = false, climbing = false, looking = false;
        if (falling)
        {
            down += 1850 * dt;
            x = f.pos.x; y = Math.Max(ground, f.pos.y - down*dt);
            if (y <= ground) falling = false;
        }
        else if (afterDrop > 0) x = f.pos.x;
        else if (riding || windowTime)
        {
            support = scene.active;
            if (riding) { leap = 0; neighbor = IntPtr.Zero; searched = false; }
            double top = -w.t / scale + 4*k;
            double foot = Math.Max(ground, -w.b / scale + 26*k);
            double edge = w.r / scale;
            if (!riding && trip < 17)
            {
                float t = clamp01((float)((trip - 12) / 5));
                x = edge + 14*k;
                y = foot + (top - foot) * smooth(t);
                climbing = trip >= 11.8;
                if (allowPeek && !input && !climbing)
                {
                    float t0 = (float)(trip-9);
                    occlusion = smooth((t0-.25f)/.35f)*smooth((2.8f-t0)/.35f);
                    looking = occlusion>0;
                    // Duck behind the edge, then slowly lean out to look around.
                    double hide = smooth((t0-.3f)/.55f)*smooth((1.55f-t0)/.6f);
                    x -= (20*occlusion+29*hide)*k;
                    y += 14*occlusion*k;
                }
            }
            else if (!riding && trip >= 19 && neighbor != IntPtr.Zero)
            {
                if (leap == 0) launch = f.pos;
                leap = Math.Min(1, leap + dt/.76);
                airborne = leap < 1;
                double target = -landing.t / scale + 4*k;
                double apex = Math.Min(88*k, Math.Max(0,ceiling-100*k-Math.Max(target,launch.y)));
                x = launch.x + (landing.r / scale - 70*k - launch.x) * leap;
                y = launch.y + (target-launch.y)*leap + 4*apex*leap*(1-leap);
            }
            else { x = edge - 70*k; y = top; }
        }
        else if (s.desktopLife && trip >= 0 && trip < 9)
        {
            double range = Math.Min((right-left)*.32, 320*k);
            x += (s.restSide == 2 ? 1 : -1)*range*Math.Sin(Math.PI*Math.Min(1,trip/6));
            if (s.desktopLife && s.restSide == 0 && scene.peek && trip >= 6)
            {
                peek = true;
                x = right + (trip < 7 ? 49 : 5)*k;
            }
        }

        double dx = x - f.pos.x, dy = y - f.pos.y;
        double distance = hypot(dx,dy);
        // Long jumps are screen changes. Never sweep across another monitor.
        bool snap = f.pos.x < left || f.pos.x > scene.screen.r / scale + 60*k ||
            f.pos.y < ground - 20*k || f.pos.y > -work.t / scale;
        double speed;
        if (riding && !snap)
        {
            f.pos.x = Math.Max(left+50*k,Math.Min(right-50*k,Slide(f.pos.x,x,ref inertia.x,dt)));
            f.pos.y = Math.Max(ground,Math.Min(ceiling-98*k,Slide(f.pos.y,y,ref inertia.y,dt)));
            speed = 0;
        }
        else
        {
            inertia = default;
            double amount = snap || down > 0 || leap > 0 ? 1 : 1 - Math.Exp(-(climbing ? 12 : 6)*dt);
            if (!falling) down = 0;
            f.pos.x += dx * amount;
            f.pos.y += dy * amount;
            speed = snap || falling || airborne ? 0 : distance * amount / (k*dt);
        }
        bool walking = speed > 16 && !riding && !peek && !looking;
        float heading = looking ? -.82f : climbing || peek ? -2.96f : walking ? dx > 0 ? -.38f : -2.76f : -PI / 2;
        anim.heading += wrapAngle(heading - anim.heading) * (float)(1 - Math.Exp(-9*dt));
        anim.gait = clamp((float)speed/65, 1.1f, 3.2f);
        anim.push = riding ? clamp((float)(dx/(k*45)), -1, 1) : 0;
        Act act = falling || airborne ? Act.drag : climbing ? Act.walk : walking ? speed > 225 ? Act.run : Act.walk :
            trip >= 30 && f.allowSleep ? Act.sleep : riding ? Act.loading : Act.sit;
        if (anim.act == Act.sleep && act == Act.sit) act = Act.wake;
        if (anim.act == Act.wake && !anim.finished && act == Act.sit) act = Act.wake;
        anim.play(act);
        anim.step((float)dt);
        if (climbing)
        {
            pitch = 1.36f * smooth((float)((trip-11.8)/.45)) * smooth((float)((17-trip)/.45));
            anim.pose.rollY -= pitch;
        }
        bool perched = support != IntPtr.Zero && !falling && leap == 0 && !climbing &&
            (riding || windowTime && trip >= 17) && (!input || riding && s.observer && m.left);
        Decorate(anim,dt,scale,k,perched,looking);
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
        // Synthetic floating window on the negative-coordinate 150% monitor.
        var edge = new DesktopLife { scene=life.scene, last=mouse.p, calm=settings.adventureDelay+9 };
        var pet = new Follower { size=.76, pos=new P2(-320,-627) };
        edge.Behaviour(true,true);
        void Frames(int count)
        {
            for(int i=0;i<count;i++) edge.Advance(1d/60,mouse,1.5,pet,settings);
        }
        Frames(60);
        Check(edge.occlusion==1 && pet.pos.x < -340,"duck behind right edge");
        using (var test=new Surface(8,8))
        {
            using(var g=System.Drawing.Graphics.FromImage(test.bmp)) g.Clear(System.Drawing.Color.White);
            edge.Clip(test,-504,296);
            Check(test.bmp.GetPixel(2,5).A==0 && test.bmp.GetPixel(5,5).A==255 &&
                  test.bmp.GetPixel(2,2).A==255,"clip only pixels behind the window");
        }
        Frames(60);
        Check(edge.occlusion==1 && pet.pos.x > -340 && pet.pos.x < -333,"lean out");
        Frames(60);
        Check(edge.occlusion==0,"finish peeking before ascent");
        Frames(360);
        Check(edge.perch==edge.scene.active,"prepare to brace");
        edge.scene.window.r -= 90;
        Frames(6);
        Check(edge.brace>.8 && pet.anim.pose.fl.y>12 && pet.anim.pose.fr.y< -12,"hold on at sudden displacement");
        Frames(70);
        Check(edge.brace<.001,"recover from window motion");
        settings.observer=false;
        var returning = new DesktopLife { scene=edge.scene, last=mouse.p, calm=settings.adventureDelay+18 };
        var walker = new Follower { size=.76, pos=pet.pos };
        Check(returning.Advance(.02,mouse,1.5,walker,settings) && returning.support!=IntPtr.Zero,"rest on ledge");
        var move = new MouseSample {p=new P2(-820,-420)};
        Check(!returning.Advance(.02,move,1.5,walker,settings) &&
              hypot(walker.pos.x-move.p.x,walker.pos.y-move.p.y)<28,"return from ledge on motion");
        mouse.leftClicks=1;
        Check(!edge.Advance(.02,mouse,1.5,pet,settings) && pet.cue==Act.leftPaw,"edge releases click");
        mouse.leftClicks=0;
        mouse.left=true;
        edge.scene.moving=true;
        Check(!edge.Advance(.02,mouse,1.5,pet,settings),"dragging does not summon pet");
        mouse.left=false;
        settings.observer=true;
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
        // A second ledge becomes available during the original window visit.
        life.scene.window.r = -500;
        settings.observer = settings.desktopLife = true;
        settings.adventureDelay = 5;
        settings.restSide = 2;
        life.calm = 0;
        Wait(2);
        Check(Math.Abs(f.pos.x + 1186) < 1, "left rest");
        Wait(5.3);
        Check(f.pos.x > -940 && f.anim.act == Act.walk, "early outing");
        Wait(16.5);
        Check(Math.Abs(f.pos.y + 196) < 1, "first landing");
        mouse.leftClicks = 1;
        Check(Step() && life.support == life.scene.active, "observer still perched while closing");
        mouse.leftClicks = 0;
        life.neighbor = (IntPtr)3;
        life.landing = new Native.RECT { l = -1640, t = 300, r = -950, b = 740 };
        Wait(.56);
        Check(f.pos.y > -135 && f.pos.x < -465 && f.pos.x > -680, "jump arc");
        Wait(.6);
        Check(Math.Abs(f.pos.x + 703.333) < 1 && Math.Abs(f.pos.y + 196) < 1, "second landing");
        life.neighbor = IntPtr.Zero;
        Wait(.14);
        Check(f.pos.y < -200 && f.pos.y > -250 && life.falling, "support lost");
        Wait(.65);
        Check(Math.Abs(f.pos.y + 672) < 1 && !life.falling, "land on taskbar");
        life.calm = 22;
        Wait(1);
        life.scene.active = IntPtr.Zero;
        Wait(.2);
        Check(life.falling && f.pos.y < -219 && f.pos.y > -260, "foreground closed");
        Wait(.7);
        settings.desktopLife = false;
        settings.interact = true;
        settings.restSide = 1;
        Wait(2);
        Check(Math.Abs(f.pos.x + 640) < 1, "center rest");
        mouse.p = new P2(f.pos.x, f.pos.y+40);
        life.gesture = true;
        Wait(.3);
        Check(f.anim.act == Act.meow, "stroke");
        Wait(1);
        Check(f.anim.idleLife.Feeding && f.anim.act == Act.sit, "treat");
        mouse.p = new P2(-450,-300);
        Wait(.2);
        Check(life.carrying && !f.anim.idleLife.Feeding && Math.Abs(f.pos.y+340) < 1, "carry");
        life.gesture = false;
        Wait(.9);
        Check(!life.carrying && Math.Abs(f.pos.y+672) < 1 && Math.Abs(f.pos.x+450) < 1, "drop");
        settings.interact = settings.observer = false;
        settings.reading = true;
        mouse.typed = true;
        Wait(1);
        Check(life.parked && Math.Abs(f.pos.x+640) < 1, "typing rest");
        mouse.typed = false;
        Wait(1.7);
        Check(!life.parked, "resume from typing");
        mouse.left = true;
        for (int i=0; i<10; i++) { mouse.p.x -= 2; Step(); }
        Check(life.parked, "selection rest");
        mouse.left = false; mouse.leftClicks = 1;
        Check(!Step() && f.cue == Act.leftPaw, "click takes priority");
    }
}
