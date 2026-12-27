using System;
using System.Linq;
using System.Runtime.InteropServices;
using static M;

// Additional pets stay by the taskbar. No hooks, audio or extra render
// threads. Only active pets allocate a click-through layer.
sealed class Friends : IDisposable
{
    sealed class Guest
    {
        public readonly Layer layer = new Layer(false);
        public readonly Animator anim = new Animator();
        public bool visible;
    }
    readonly Guest[] guests = new Guest[2];
    static readonly Style fox = Style.Builtins.First(x => x.id == "fox");
    static readonly Style bunny = Style.Builtins.First(x => x.id == "bunny");
    static readonly Style tabby = Style.Builtins.First(x => x.id == "marmalade");

    double elapsed, refresh, time, checkClock, greetingAt = -10;
    readonly PetHome home = new PetHome();
    readonly Welcome welcome = new Welcome();
    int hour, recipient=-1;
    double reaction;
    Native.MONITORINFO monitor;

    void Trim(int keep)
    {
        for (int i = keep; i < guests.Length; i++)
        {
            guests[i]?.layer.Dispose();
            guests[i] = null;
        }
    }

    public void Reset()
    {
        Trim(0);
        home.Dispose();
        welcome.Reset();
        reaction=0;
        elapsed = refresh = time = checkClock = 0;
        greetingAt = -10;
    }

    public void Dispose() => Reset();

    static float Wave(double t)
    {
        return t < 0 || t >= 1 ? 0 : sin((float)t * PI);
    }

    // Approach, wave in turn, then step back. Aim the greeting at the
    // main pet when it is parked, otherwise use a fixed safe margin.
    internal static Style Look(int index,Style style,Preferences settings=null)
    {
        string id=index==0?settings?.friendOne:settings?.friendTwo;
        if(!string.IsNullOrEmpty(id))
            foreach(var look in Style.Builtins) if(look.id==id)return look;
        return index == 0 ? style.animal == Animal.fox ? tabby : fox :
            style.animal == Animal.bunny ? tabby : bunny;
    }
    internal static double Position(int index, int count, double left, double right, double size,
                           double anchor, double cycle, out float wave, out float speed)
    {
        double approach = Math.Min(1, Math.Max(0, Math.Min(cycle - 1, 6 - cycle) / 1.5));
        double dir = anchor > (left + right) * .5 ? -1 : 1;
        double distance = 118 + 151 * index - (24 + 70 * index) * smooth((float)approach);
        double x = anchor + dir * distance * size;
        speed = (float)(-dir * (cycle < 3 ? 1 : -1) * (24 + 70 * index) * 4 * approach * (1 - approach));
        wave = Wave(cycle - (count == 2 ? 2.6 + index * .92 : 2.6));
        return Math.Max(left + 65 * size, Math.Min(right - 65 * size, x));
    }

    public void Step(double dt, Native.POINT at, double scale, Follower main, Settings s, Style style, bool detached, double alpha, Yarn yarn=null)
    {
        int count = Math.Min(2, Math.Max(0, s.friends));
        if (s.circadian && (checkClock -= dt) <= 0)
        {
            hour = DateTime.Now.Hour;
            checkClock = 5;
        }
        int local = s.circadian ? hour : -1;
        var a = main.anim;
        a.idleLife.Treat=s.TreatFor(style.animal);
        welcome.Step(dt,s.petWelcome);
        bool hello=welcome.remaining>0;
        bool showHome=(s.petBed || hello) && alpha>.01;
        if(!showHome)home.Dispose();
        bool drop=yarn?.Dropped==true && alpha>.01;
        reaction=Math.Max(0,reaction-dt);
        float returning=hello ? Wave(3-welcome.remaining) : 0;
        double cycle = time % (s.personality == 3 ? 12 : s.personality == 1 || s.personality == 4 ? 36 : 22);
        a.idleLife.Mood(s.personality, local, s.naps, main.calm, a.time,
            max(returning,recipient==2 && reaction>0 ? Wave(1-reaction) :
                count == 1 && detached && alpha > .01 ? Wave(cycle - 3.52) : 0));
        if(count==0 && guests[0]!=null)Trim(0);
        if(count==0 && !showHome && !(drop && detached))return;
        Trim(count);
        if (alpha <= .01)
        {
            for (int i = 0; i < count; i++)
                if (guests[i]?.visible == true) { guests[i].layer.Show(false); guests[i].visible = false; }
            refresh = 0;
            return;
        }
        time += dt;
        if (count == 1 && time - greetingAt > 4 &&
            (main.cue == Act.leftPaw || main.cue == Act.rightPaw || main.cue == Act.bothPaws))
            greetingAt = time;
        elapsed += dt;
        if (!drop && elapsed < 1d / 18 && guests[0]?.visible == true) return;
        double delta = elapsed;
        elapsed = 0;
        if ((refresh -= delta) <= 0 || at.x < monitor.all.l || at.x >= monitor.all.r || at.y < monitor.all.t || at.y >= monitor.all.b)
        {
            monitor.size = Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (!Native.GetMonitorInfo(Native.MonitorFromPoint(at, 2), ref monitor)) { Reset(); return; }
            refresh = 1;
        }
        double left = monitor.work.l / scale, right = monitor.work.r / scale;
        double size = Math.Min(main.size * .85, (right - left) / (s.restSide == 1 ? 700 : 490));
        if (size <= 0) { Reset(); return; }
        double y = -monitor.work.b / scale + 8 * size;
        // Keep a stable home when the lead pet walks away or climbs a window.
        double margin = Math.Min(94 * main.size, (right - left) * .24);
        double anchor = s.restSide == 1 ? (left + right) * .5 : s.restSide == 2 ? left + margin : right - margin;
        bool sleep = s.naps && (a.act == Act.sleep || s.circadian && (local >= 22 || local < 6) && main.calm > 8);
        if (sleep) cycle = 0;
        if(showHome)home.Show(anchor,monitor.work,main.size,scale,s.petName??"",s.petBed,hello,alpha);
        if(drop)
        {
            var target=new DropTarget(yarn.X,yarn.Y,scale,monitor.work);
            if(detached)target.Offer(2,main.pos.x,main.pos.y,main.size);
            for(int i=0;i<count;i++)target.Offer(i,Position(i,count,left,right,size,anchor,cycle,out _,out _),y,size);
            if(target.slot>=0)
            {
                recipient=target.slot;
                reaction=1;
                yarn.Catch(target.x,target.y);
            }
        }
        for (int i = 0; i < count; i++)
        {
            var guest = guests[i] ??= new Guest();
            var pet = guest.anim;
            var look = Look(i,style,s);
            double x = Position(i, count, left, right, size, anchor, cycle, out float wave, out float speed);
            wave=max(wave,returning);
            bool playing=recipient==i && reaction>0;
            if(playing){wave=Wave(1-reaction);speed=0;}
            if (count == 1) wave = max(wave, Wave(time - greetingAt - .15));
            P2 aim = count == 1 ? main.pos :
                new P2(Position(1-i, count, left, right, size, anchor, cycle, out _, out _), y);
            aim.y += 52 * size;
            pet.idleLife.LivelyGaze = s.livelyEyes;
            if (s.livelyEyes) aim = new P2(at.x / scale, -at.y / scale);
            float direction = abs(speed) > 10 ? speed : (float)(aim.x - x);
            float heading = direction > 0 ? -.67f : -PI + .67f;
            pet.heading += wrapAngle(heading - pet.heading) * (1 - (float)Math.Exp(-9 * delta));
            pet.play(sleep && !playing ? Act.sleep : abs(speed) > 10 ? Act.walk : Act.sit);
            pet.gait = clamp(abs(speed) / 50, 1, 2);
            pet.idleLife.Mood(s.personality, local, s.naps && !playing, playing ? 0 : main.calm, pet.time, wave);
            IdleShowcase.Update(pet, look, aim, new P2(x, y), size, true, false, delta);
            // Animator springs integrate up to 50 ms per step.
            for (double d = delta; d > 0; d -= .05) pet.step((float)Math.Min(.05,d));
            double z = size * scale;
            var canvas = guest.layer.Canvas((int)Math.Ceiling(Rig.CanvasW*z)+1,(int)Math.Ceiling(Rig.CanvasH*z)+1);
            Still.Live(canvas,pet,look,(float)z);
            guest.layer.Present((int)Math.Round(x * scale - Rig.OriginX*z),
                (int)Math.Round(-y * scale + Rig.OriginY*z) - canvas.h, alpha);
            if (!guest.visible) { guest.layer.Show(true); guest.visible = true; }
        }
    }

    // A handoff is possible only after releasing the explicitly spawned toy.
    // Use the nearest body centre in physical pixels, even on a left-hand display.
    internal sealed class DropTarget
    {
        readonly double px,py,scale;
        readonly Native.RECT work;
        double best=double.MaxValue;
        internal double x,y;
        internal int slot=-1;
        public DropTarget(double px,double py,double scale,Native.RECT work)
        {
            this.px=px;this.py=py;this.scale=scale;this.work=work;
        }
        public void Offer(int index,double cx,double cy,double k)
        {
            double d=hypot(cx*scale-px,(-cy-38*k)*scale-py);
            if(d>Math.Max(24,56*k)*scale || d>=best)return;
            best=d;slot=index;
            x=Math.Max(work.l+18*scale,Math.Min(work.r-18*scale,(cx+24*k)*scale));
            y=Math.Max(work.t+18*scale,Math.Min(work.b-18*scale,(-cy-14*k)*scale));
        }
    }

    internal static void Verify()
    {
        void Check(bool ok,string name) { if (!ok) throw new InvalidOperationException("Friends: " + name); }
        foreach (double anchor in new[] {-1830d,-94d})
        {
            for (int i=0;i<220;i++)
            {
                double x = Position(0,2,-1920,0,1,anchor,i*.1,out float wave,out _);
                double y = Position(1,2,-1920,0,1,anchor,i*.1,out float reply,out _);
                Check(x < 0 && y > -1920 && Math.Abs(x-y) >= 80,"spacing on second monitor");
                if (i==31) Check(wave>.95f && reply==0,"wave");
                if (i==40) Check(reply>.95f && wave==0,"reply");
            }
        }
        var a = new Animator();
        a.play(Act.sit);
        Pose Sample(int character, int hour, double quiet, bool naps=true)
        {
            a.idleLife.Mood(character,hour,naps,quiet,.25f,0);
            a.seek(.25f);
            return a.pose;
        }
        var rest = Sample(0,-1,12);
        Check(Sample(0,6,2.4).fl.x>rest.fl.x+10,"morning stretch");
        Check(Sample(0,20,4).mouth>.7,"yawn");
        Check(Sample(0,23,12).head.z<30 && Sample(0,2,12,false).head.z>40,"night with naps");
        Check(Sample(1,-1,2).eyeOpen < rest.eyeOpen && Sample(2,-1,2).head.z > rest.head.z &&
              Sample(3,-1,2).lift > rest.lift && abs(Sample(4,-1,2).tailSide)<abs(rest.tailSide),"personality");
        a.idleLife.Feeding=true;
        Check(Sample(0,23,12).fr.z>30 && a.idleLife.Honey,"feeding priority");
    }
}
