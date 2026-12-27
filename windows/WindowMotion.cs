using System;
using System.Runtime.InteropServices;
using static M;

sealed partial class DesktopLife
{
    // Only inspect geometry. Probe the next ledge once per outing, not on each frame.
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    delegate bool Visit(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback, IntPtr data);

    static bool Fits(Native.RECT w, Native.RECT work, double unit) =>
        w.t >= work.t + 105*unit && w.r <= work.r - 80*unit &&
        w.r > work.l + 200*unit && w.r - w.l >= 155*unit &&
        w.b - w.t > 130*unit && w.t < work.b - 90*unit;

    static bool VisibleTop(IntPtr handle, Native.RECT work, double unit, out Native.RECT bounds)
    {
        bounds = default;
        if (!IsWindowVisible(handle) || IsIconic(handle) || !GetWindowRect(handle, out bounds) ||
            !Fits(bounds, work, unit)) return false;
        // An obscured, cloaked or virtual-desktop window must not be a landing pad.
        var point = new Native.POINT { x = bounds.r - (int)(70*unit), y = bounds.t + 12 };
        return GetAncestor(WindowFromPoint(point), 2) == handle;
    }

    void FindNext(double unit)
    {
        searched = true;
        double best = double.MaxValue;
        EnumWindows((hwnd, _) => {
            if (hwnd == scene.active || !VisibleTop(hwnd, scene.work, unit, out var r)) return true;
            double dx = r.r - scene.window.r, dy = r.t - scene.window.t;
            double distance = hypot(dx, dy);
            if (Math.Abs(dx) >= 92*unit && distance < best && distance <= 640*Math.Max(1, unit)
                && Math.Abs(dy) < 225*Math.Max(1, unit))
            {
                best = distance; neighbor = hwnd; landing = r;
            }
            return true;
        }, IntPtr.Zero);
    }

    IntPtr neighbor, support;
    Native.RECT landing;
    bool searched, falling, carrying, touching;
    P2 launch, hand, offset, inertia;
    double leap, down, readingLeft, holding, treat, stroke, afterDrop, drag;
    bool gesture;

    void ClearSupport()
    {
        support = neighbor = IntPtr.Zero;
        searched = false; inertia = default; leap = 0;
    }

    void ResetMotion()
    {
        ClearSupport();
        falling = carrying = touching = false;
        down = readingLeft = holding = treat = stroke = afterDrop = drag = 0;
    }

    // The overlay stays click-through. This gesture samples only two left-side
    // modifier states when enabled. Right Alt (AltGr) should still type normally.
    internal int Strokes { get; private set; }

    bool Interact(double dt, MouseSample mouse, Follower f, Settings settings, bool click,
                  double left, double right, double bottom, double top)
    {
        var anim = f.anim;
        anim.idleLife.Feeding = false;
        if (!settings.interact || click || scene.monitor == IntPtr.Zero)
        {
            carrying = touching = false;
            holding = treat = stroke = afterDrop = 0;
            return false;
        }
        double k = f.size;
        if (gesture && !touching && !falling &&
            Math.Abs(mouse.p.x - f.pos.x) <= 48*k && mouse.p.y - f.pos.y >= -20*k && mouse.p.y - f.pos.y <= 100*k)
        {
            touching = true;
            hand = mouse.p;
            offset = new P2(f.pos.x - hand.x, f.pos.y - hand.y);
            holding = 0;
        }
        if (!gesture && touching)
        {
            touching = false;
            if (carrying)
            {
                carrying = false;
                falling = true;
                down = 0;
                afterDrop = 1.5;
            }
        }
        stroke -= dt; treat -= dt;
        if (touching)
        {
            double prior = holding;
            holding += dt;
            if (hypot(mouse.p.x-hand.x, mouse.p.y-hand.y) > Math.Max(6, 14*k))
            {
                carrying = true; stroke = treat = 0;
            }
            if (!carrying && prior < .12 && holding >= .12) { stroke = 1; Strokes++; }
            if (!carrying && prior < 1 && holding >= 1) treat = 2.2;
        }
        if (!touching && stroke <= 0 && treat <= 0) return false;
        if (!parked) { f.Detach(); parked = true; }
        ClearSupport();
        calm = f.idle = f.calm = 0;
        if (carrying)
        {
            f.pos.x = Math.Max(left+48*k, Math.Min(right-48*k, mouse.p.x+offset.x));
            f.pos.y = Math.Max(bottom, Math.Min(top-95*k, mouse.p.y+offset.y));
        }
        anim.idleLife.Feeding = treat > 0;
        anim.heading += wrapAngle(-PI/2 - anim.heading) * (float)(1 - Math.Exp(-12*dt));
        anim.play(carrying ? Act.drag : treat > 0 || stroke <= 0 ? Act.sit : Act.meow);
        anim.step((float)dt);
        return true;
    }

    // Exact damped spring, stable even when the frame cap or DPI changes.
    static double Slide(double x, double goal, ref double velocity, double dt)
    {
        const double decay = 13, omega = 19;
        double sin = Math.Sin(omega*dt), cos = Math.Cos(omega*dt), factor = Math.Exp(-decay*dt);
        double a = x - goal, b = (velocity + decay*a)/omega;
        double next = factor*(a*cos + b*sin);
        velocity = factor*omega*(b*cos - a*sin) - decay*next;
        return goal + next;
    }
}
