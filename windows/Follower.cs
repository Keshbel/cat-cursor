using System;
using System.Collections.Generic;
using System.Linq;
using static M;

struct P2 { public double x, y; public P2(double x, double y) { this.x = x; this.y = y; } }

/// One frame of mouse state. The live app reads it from Windows; the self-test feeds a script. y points up.
struct MouseSample
{
    public P2 p;
    public bool left, right, other;                     // currently held
    public int leftClicks, rightClicks, otherClicks;    // new presses since last frame
    public double scroll;
    public float? volume;                               // set when the volume just changed
    public bool busy, small, typed;
}

/// Decides what the cat does and where it stands. Position is the cat's feet.
sealed class Follower
{
    public readonly Animator anim = new Animator();
    public P2 pos = new P2(400, 400);
    public Preferences reactions;
    public bool working;
    public int clearSide = 1;
    bool Respond(Act act) => reactions?.React(act) ?? true;
    public double followSpeed = 1;
    public double size = 1;             // points per rig unit
    public bool allowSleep = true;
    public Plaything toy = Plaything.none;      // what it plays with when nothing happens
    public double calm; double playFrom = 12, playFor = 15;   // calm: no mouse and no keyboard
    public double shrink = 1, idle, gap;
    public Act? cue;                    // set for the one frame where a move with a sound begins
    public P2? tapPoint { get; private set; }
    P2? last, trail, downAt;            // trail: dragged behind the pointer like a leash, so the cat faces where it is going
    double lastFast = -10, velocity, scrollIdle = 9, dirX, runX, runStart, clock, cooldown, nextStretch = 14;
    float wanted = -2.3f; bool dragging;
    readonly List<(double at, double speed)> reversals = new List<(double, double)>();

    public void step(double dt, MouseSample m)
    {
        clock += dt; cooldown -= dt; cue = null;
        var from = last ?? m.p; last = m.p;
        double dx = m.p.x - from.x, moved = hypot(dx, m.p.y - from.y), wasIdle = idle;
        if (moved > 0.5 || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0) idle = 0; else idle += dt;
        if (idle < wasIdle) nextStretch = random(12, 17);
        if (idle == 0 || m.typed) { if (calm > 0) { playFrom = random(11, 14); playFor = random(14, 20); } calm = 0; } else calm += dt;
        shrink += ((m.small ? 0.62 : 1) - shrink) * (1 - Math.Exp(-12 * dt));
        double k = size * shrink; var act = anim.act;

        // Shake: several quick left-right reversals. Speed tells petting from shaking.
        bool input = m.left || m.right || m.other || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0;
        double sensitivity = reactions?.shakeSensitivity ?? 1;
        if (input || cooldown > 0 || (!Respond(Act.fall) && !Respond(Act.purr)))
        {
            reversals.Clear(); runX = dirX = 0;
        }
        else if (dx != 0)
        {
            if (dx * dirX < 0)
            {
                if (Math.Abs(runX) > 14 / sensitivity && clock - runStart < 0.6) reversals.Add((clock, Math.Abs(runX) / Math.Max(0.01, clock - runStart)));
                runX = 0; runStart = clock;
            }
            if (runX == 0) runStart = clock - dt;
            runX += dx; dirX = dx;
        }
        if (reversals.Count > 0) reversals.RemoveAll(r => clock - r.at > 1.3);
        Act? shake = null;
        // Three brisk reversals are enough for a short deliberate shake.
        int needed = (int)Math.Max(3, Math.Ceiling(4 / sensitivity - 1));
        if (reversals.Count >= needed)
        {
            double strokeSpeed = reversals.Average(r => r.speed);
            bool brisk = strokeSpeed > 620 / Math.Sqrt(sensitivity) && clock - reversals[0].at < .25 * needed;
            if (brisk || reversals.Count >= needed + 1)
            {
                var response = brisk ? Act.fall : Act.purr;
                if (Respond(response)) { shake = response; cooldown = 3; }
                reversals.Clear();
            }
        }

        // Where to look and stand: paws just behind the pointer.
        P2 to = new P2(m.p.x - pos.x, m.p.y - pos.y); double dist = hypot(to.x, to.y);
        var tail = trail ?? m.p; double px = m.p.x - tail.x, py = m.p.y - tail.y, leash = hypot(px, py), reachLeash = 12 * k;
        trail = tail;
        if (leash > reachLeash)
        {
            trail = new P2(m.p.x - px / leash * reachLeash, m.p.y - py / leash * reachLeash);
            wanted = (float)Math.Atan2(py / 0.62, px);
        }
        // Settle facing the viewer, so the body never hides what the pointer is on for long.
        else if (idle > 0.35 && !m.left) wanted = cos(wanted) <= 0 ? -2.35f : -0.8f;
        {
            float turn = wrapAngle(wanted - anim.heading);
            // Turn around through the front, so the face stays in view.
            if (abs(turn) > 2.2f && sin(wanted) < 0.4f && sin(anim.heading + turn / 2) > 0.1f) turn -= turn > 0 ? 2 * PI : -2 * PI;
            float maxTurn = (float)dt * 15, now = clamp(turn * (float)(1 - Math.Exp(-18 * dt)), -maxTurn, maxTurn);
            anim.heading = wrapAngle(anim.heading + now);
            anim.turnRate += (now / (float)dt - anim.turnRate) * (float)(1 - Math.Exp(-20 * dt));
        }
        var g = Rig.ProjectGround(cos(anim.heading) * 33, sin(anim.heading) * 33);
        double ex = m.p.x - g.x * k - pos.x, ey = m.p.y - (g.y * k - 1) - pos.y, err = hypot(ex, ey), speed = 0;
        gap = dist;
        bool separate = reactions?.keepClear == true;
        if (separate)
        {
            ex = m.p.x + clearSide * (76 * k + 10) - pos.x;
            ey = m.p.y - 28 * k - pos.y;
            err = hypot(ex,ey);
        }
        // Keep the soft finish near the paw, but recover quickly after long moves.
        double rate = (m.left ? 22 : 14) + Math.Min(120, .65 * Math.Max(0, err - 8*k));
        double f = 1 - Math.Exp(-rate * followSpeed * dt);
        pos.x += ex * f; pos.y += ey * f; speed = err * f / dt;
        double unit = speed / k;        // rig units per second
        double push = (unit - velocity) * (1 - Math.Exp(-9 * dt)); velocity += push;
        anim.push = clamp((float)(push / dt) / 2200, -1, 1);

        // Pick the move, most urgent first.
        anim.held = m.left || m.right || m.other;
        if (m.leftClicks > 0) downAt = m.p;
        if (!m.left) { downAt = null; dragging = false; } else if (downAt is P2 d && hypot(m.p.x - d.x, m.p.y - d.y) > 6) dragging = true;
        scrollIdle = m.scroll != 0 ? 0 : scrollIdle + dt;
        bool moving = unit > 26 || err > 9 * k;
        void Hit(Act a) { anim.play(a, true); cue = a; }
        // Do not mistake slowing at the end of each stroke for fine aiming.
        // This grace period only affects the pose. Tracking and buttons stay live.
        if (moved > 180 * dt || shake.HasValue) lastFast = clock;
        bool precise = moved > 0 && clock - lastFast >= .10;
        bool cancel = (act == Act.fall || act == Act.purr) && (precise || input || !Respond(act));
        if (m.leftClicks > 0 && Respond(Act.leftPaw)) Hit(Act.leftPaw);
        else if (m.rightClicks > 0 && Respond(Act.rightPaw)) Hit(Act.rightPaw);
        else if (m.otherClicks > 0 && Respond(Act.bothPaws)) Hit(Act.bothPaws);
        else if (dragging && Respond(Act.drag)) anim.play(Act.drag);
        else if (shake is Act s && Respond(s)) Hit(s);
        else if (m.volume is float v && Respond(Act.meow))
        {
            anim.loudness = v; bool again = act == Act.meow; Hit(Act.meow);
            if (again) anim.step(0.13f);        // already talking: skip the pop-in
        }
        else if (!cancel && Respond(act) && act.Duration() != null && !anim.finished && !(moving && (act == Act.stretch || act == Act.wake) && dist > 70 * k)) { }
        else if (Respond(Act.roll) && (moved == 0 || m.scroll != 0) && scrollIdle < 0.32 && (Math.Abs(m.scroll) > 0 || act == Act.roll)) { if (act != Act.roll) cue = Act.roll; anim.play(Act.roll); }
        else if (moving)
        {
            if (act == Act.sleep && anim.t > 3 && dist < 90 * k) anim.play(Act.wake);
            else anim.play(unit > (act == Act.run ? 190 : 260) ? Act.run : Act.walk);
        }
        else if (m.busy && Respond(Act.loading)) anim.play(Act.loading);
        else if (act == Act.sleep && idle < 0.1) anim.play(Act.wake);
        else if (idle > (toy == Plaything.none ? 40 : 80) && allowSleep) anim.play(Act.sleep);
        else if (Respond(Act.play) && toy != Plaything.none && calm > playFrom)
        {
            anim.toys = toy;
            if (calm < playFrom + playFor) anim.play(Act.play); else { playFrom = calm + random(8, 14); playFor = random(14, 20); anim.play(Act.sit); }
        }
        else if (idle > 6) { if (Respond(Act.stretch) && idle > nextStretch) { nextStretch = idle + random(14, 24); anim.play(Act.stretch, true); } else anim.play(Act.sit); }
        else anim.play(Act.idle);

        anim.gait = anim.act == Act.run ? (float)Math.Min(3.4, Math.Max(2, unit / 120)) : (float)Math.Min(2.6, Math.Max(1.1, unit / 55));
        if (m.scroll != 0) anim.rollSpeed = clamp((float)Math.Abs(m.scroll) * 1.1f + 4, 4, 16) * (m.scroll > 0 ? -1 : 1);
        anim.step((float)dt);

        // A click can arrive before the follower catches up. Keep the impact at
        // the sampled pointer location while the paw lands, then resume pursuit.
        if (separate || anim.act != Act.leftPaw && anim.act != Act.rightPaw && anim.act != Act.bothPaws)
            tapPoint = null;
        else
        {
            if (cue.HasValue) tapPoint = m.p;
            if (tapPoint is P2 hit)
            {
                double drift = hypot(m.p.x - hit.x, m.p.y - hit.y);
                if (anim.t >= 0.30f || drift > 10*k + 2 || anim.t > 0.16f && drift > 3)
                    tapPoint = null;
                else
                {
                    var paw = Rig.TapPoint(anim);
                    double contact = smooth(clamp01((anim.t - 0.075f) / 0.065f));
                    double approach = Math.Min(1, dt / Math.Max(dt, 0.09 - anim.t));
                    double tx = hit.x - k * (g.x + (paw.x - Rig.OriginX - g.x) * contact);
                    double ty = hit.y - k * (g.y + (paw.y - Rig.OriginY - g.y) * contact);
                    pos.x += (tx - pos.x) * approach;
                    pos.y += (ty - pos.y) * approach;
                }
            }
        }
    }
    public void Detach()
    {
        cue = null; tapPoint = last = trail = downAt = null;
        velocity = dirX = runX = gap = cooldown = 0;
        lastFast = -10; dragging = anim.held = false; scrollIdle = 9; reversals.Clear();
        shrink = 1; anim.push = anim.turnRate = 0;
    }
    public void jump(P2 p) { pos = p; last = p; trail = null; }
}
