using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using static System.Math;

enum Power { none, lightning, fire, ice, quake, shadow, stars }

// Coordinates in desktop points, y up. The preview supplies drift to scroll past the animal.
sealed class Powers
{
    enum Shape { Flame, Flake, Star, Ring, Smoke, Rock }
    struct Bit
    {
        public P2 p, v;
        public double age, life, radius, grow, turn, spin, floor;
        public Shape shape;
        public Color color;
    }
    struct Arc
    {
        public P2[] points;
        public double age, life, width;
        public Color color;
    }
    struct Bolt
    {
        public PointF a, b;
        public float width;
        public Color color;
    }
    readonly List<Bit> bits = new(256);
    readonly List<Arc> arcs = new(48);
    readonly List<Bolt> bolts = new(512);
    readonly List<(P2 p, double t, bool fast)> trail = new(128);
    readonly double[,] noise = new double[4, 64];
    readonly (P2 p, double fade)[] path = new (P2, double)[62];
    static readonly int[] heights = { 50, 34, 20, 8 };
    // Desktop-only pressure level. Previews and offline captures retain full fidelity.
    internal int Pressure;
    int ParticleLimit => 256 >> Pressure;
    int ArcLimit => 48 >> Pressure;
    internal int ParticleCount => bits.Count;
    internal int ArcCount => arcs.Count;
    Power kind;
    double strength = 1;
    double clock, owed, nextIdle = 1.5, strandAt = -1;
    Color main, second;
    string firstHex, secondHex;
    bool customPalette;
    int trailBolts;
    public RectangleF Bounds { get; private set; }
    public bool Empty => bits.Count == 0 && bolts.Count == 0;
    static double R(double a, double b) => M.random(a, b);
    static Color Fade(Color c, double f) => Color.FromArgb((int)(c.A * Max(0, Min(1, f))), c);
    static P2 Offset(P2 p, double x, double y, double k) => new(p.x + x*k, p.y + y*k);

    public void Clear()
    {
        bits.Clear(); arcs.Clear(); bolts.Clear(); trail.Clear();
        Bounds = RectangleF.Empty;
        owed = 0; strandAt = -1; trailBolts = 0;
    }

    public void Step(double dt, Style s, P2 feet, double k, Act act, Act? cue, P2 paw, P2 drift = default, bool quiet = false, Settings options = null)
    {
        var power = s.animal == Animal.picture ? Power.none : s.hero;
        strength = options?.Strength(power) ?? 1;
        if (strength <= 0 || options?.effectOpacity == 0) { Clear(); return; }
        if (Pressure > 0)
        {
            strength *= Pressure == 1 ? .65 : .35;
            if (bits.Count > ParticleLimit) bits.RemoveRange(0, bits.Count - ParticleLimit);
            if (arcs.Count > ArcLimit) arcs.RemoveRange(0, arcs.Count - ArcLimit);
        }
        k *= options?.effectSize ?? 1;
        if (options?.trails == false) trail.Clear();
        if (kind != power || k <= 0) { Clear(); kind = power; }
        clock += dt;
        if (kind == Power.none || k <= 0) return;
        if (firstHex != s.accent || secondHex != s.Secondary || customPalette != (s.powerSecondary != null))
        {
            Clear();
            main = Style.Rgb(firstHex = s.accent);
            second = Style.Rgb(secondHex = s.Secondary);
            customPalette = s.powerSecondary != null;
        }
        double drag = Exp(-2.2 * dt);
        int live = 0;
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            b.age += dt; b.radius += b.grow*k*dt; b.turn += b.spin*dt;
            if (b.age >= b.life || b.radius <= 0) continue;
            if (b.shape == Shape.Rock) b.v.y -= 620*k*dt;
            b.p = Offset(b.p, b.v.x + drift.x, b.v.y + drift.y, dt);
            if (b.shape == Shape.Rock && b.p.y < b.floor)
            {
                b.p.y = b.floor; b.v.y *= -.35; b.v.x *= .6;
            }
            b.v.x *= drag;
            if (b.shape != Shape.Rock) b.v.y *= drag;
            bits[live++] = b;
        }
        bits.RemoveRange(live, bits.Count-live);
        live = 0;
        for (int i = 0; i < arcs.Count; i++)
        {
            var a = arcs[i]; a.age += dt;
            if (a.age >= a.life) continue;
            for (int j = 0; j < a.points.Length; j++) a.points[j] = Offset(a.points[j], drift.x, drift.y, dt);
            arcs[live++] = a;
        }
        arcs.RemoveRange(live, arcs.Count-live);
        live = 0;
        for (int i = 0; i < trail.Count; i++)
        {
            var t = trail[i];
            if (clock - t.t <= .34) trail[live++] = (Offset(t.p, drift.x, drift.y, dt), t.t, t.fast);
        }
        trail.RemoveRange(live, trail.Count-live);
        if (!quiet)
        {
            var last = trail.Count == 0 ? feet : trail[trail.Count-1].p;
            double dx = feet.x-last.x, dy = feet.y-last.y, dist = M.hypot(dx, dy);
            bool fast = options?.trails != false && (act == Act.run || (act == Act.drag || act == Act.walk) && dist / Max(.001, dt) / k > 170);
            if (trail.Count == 128) trail.RemoveAt(0);
            trail.Add((feet, clock, fast));
            if (fast && kind != Power.lightning && dist < 600)
            {
                owed += strength * Min(16, dist/k/(kind == Power.fire ? 3.2 : kind == Power.shadow ? 4.5 : 6) + .25);
                while (owed >= 1)
                {
                    owed--;
                    var p = Offset(Offset(last, dx, dy, R(0,1)), R(-9,9), R(8,48), k);
                    TrailBit(p, feet.y, k);
                }
            }
            var body = Offset(feet, 0, 30, k);
            if (cue == Act.leftPaw || cue == Act.rightPaw || cue == Act.bothPaws)
                Burst(paw, k, cue == Act.bothPaws ? 1.5 : 1, feet.y);
            if (cue == Act.meow || cue == Act.fall) Burst(body, k, 1.3, feet.y);
            if ((act == Act.idle || act == Act.sit) && clock > nextIdle)
            {
                nextIdle = clock + R(.35,1.1)/strength;
                double side = R(0,1) < .5 ? 1 : -1;
                var p = Offset(body, side*R(16,34), R(-18,26), k);
                switch (kind)
                {
                    case Power.lightning: Flash(p, Offset(p, side*R(8,20), R(-20,20), k), k, .16, R(0,1)<.5 ? main : second, k); break;
                    case Power.fire: Flame(p, .7*k); break;
                    case Power.ice: Add(Shape.Flake, Offset(p,0,26,k), k, R(-6,6), -22, 1.6, 4, -1.5, main, 0, 1); break;
                    case Power.shadow: Smoke(new P2(p.x, feet.y + 6*k), .8*k); break;
                    case Power.stars: Add(Shape.Star, p, k, 0, 9, .9, 9, -5, main, 0, .8); break;
                }
            }
        }
        BuildFrame(k);
    }

    void Add(Shape shape, P2 p, double k, double vx, double vy, double life, double radius, double grow, Color color,
             double turn = 0, double spin = 0, double floor = 0)
    {
        if (bits.Count == ParticleLimit) bits.RemoveRange(0, 16);
        bits.Add(new Bit { shape = shape, p = p, v = new P2(vx*k, vy*k), life = life, radius = radius*k,
                           grow = grow, color = color, turn = turn, spin = spin, floor = floor });
    }
    void Flame(P2 p, double k, double? x = null, double? y = null) =>
        Add(Shape.Flame, p, k, x ?? R(-14,14), y ?? R(28,85), R(.3,.62), R(9,17), -20, R(0,1)<.6 ? main : second);
    void Smoke(P2 p, double k, double? x = null, double? y = null) =>
        Add(Shape.Smoke, p, k, x ?? R(-16,16), y ?? R(2,26), R(.5,.95), R(9,16), 12, Fade(R(0,1)<.7 ? second : main,.55), R(0,6), R(-2,2));
    void Rock(P2 p, double k, double x, double y, double floor) =>
        Add(Shape.Rock, p, k, x, y, R(.55,.9), R(4,8), -1, customPalette ? second : Color.FromArgb(139,123,107), R(0,6), R(-9,9), floor);

    void TrailBit(P2 p, double floor, double k)
    {
        switch (kind)
        {
            case Power.fire: Flame(p,k); break;
            case Power.ice:
                if (R(0,1)<.55) Add(Shape.Flake,p,k,R(-20,20),R(-25,15),R(.6,1.1),R(3,6.5),-1,main,R(0,3),R(-2,2));
                else Add(Shape.Smoke,new P2(p.x,floor+R(-2,5)*k),k,0,0,.9,R(4,8),-4,customPalette ? Color.FromArgb(140,second) : Color.FromArgb(140,234,248,255));
                break;
            case Power.quake:
                if (R(0,1)<.35) Rock(new P2(p.x,floor+3*k),k,R(-60,60),R(60,150),floor+R(-6,4)*k);
                else Add(Shape.Smoke,new P2(p.x,floor+R(0,6)*k),k,R(-14,14),R(5,24),.55,R(4,8),12,Color.FromArgb(128,203,183,156));
                break;
            case Power.shadow: Smoke(p,k); break;
            case Power.stars: Add(Shape.Star,p,k,R(-18,18),R(-18,18),R(.5,1),R(6,13),-7,R(0,1)<.65 ? main : second,R(-.4,.4),R(-1,1)); break;
        }
    }

    void Flash(P2 p, P2 end, double width, double life, Color color, double k)
    {
        int n = kind == Power.ice ? 1 : 7;
        var points = new P2[n+1]; points[0] = p; points[n] = end;
        double dx = end.x-p.x, dy = end.y-p.y, l = Max(1,M.hypot(dx,dy));
        for (int i = 1; i < n; i++)
            points[i] = Offset(Offset(p,dx,dy,(double)i/n),-dy,dx,R(-1,1)*Min(9*k,l*.2)/l);
        if (arcs.Count == ArcLimit) arcs.RemoveAt(0);
        arcs.Add(new Arc { points = points, life = life, color = color, width = width });
    }

    void Burst(P2 p, double k, double big, double floor)
    {
        int count = (int)Ceiling(strength * big * (kind switch { Power.lightning => 7, Power.fire => 16, Power.ice => 8, Power.quake => 9, _ => 12 }));
        double off = R(0,6), iceOff = R(0,6);
        if (kind == Power.lightning) Add(Shape.Ring,p,k,0,0,.22,6,130*big,main);
        if (kind == Power.quake)
        {
            Add(Shape.Ring,p,k,0,0,.42,4+1/k,120*big,main);
            Add(Shape.Ring,p,k,0,0,.56,2+1/k,85*big,second);
        }
        for (int i = 0; i < count; i++)
        {
            double angle = off + i*2*PI/count + R(-.2,.2), x = Cos(angle), y = Sin(angle);
            switch (kind)
            {
                case Power.lightning: Flash(p,Offset(p,x,y*.75,R(26,52)*k*big),1.5*k,R(.14,.3),i%2 == 0 ? main : second,k); break;
                case Power.fire: Flame(p,k,x*R(50,130)*big,y*R(30,80)*big+35); break;
                case Power.ice:
                    Flash(p,Offset(p,x,y*.7,R(16,30)*k*big),2.6*k,.4,main,k);
                    angle = iceOff + i*2*PI/count + R(-.2,.2);
                    Add(Shape.Flake,p,k,Cos(angle)*R(40,110),Sin(angle)*R(30,80)+20,.75,R(4,7),-3,customPalette ? second : main,0,R(-4,4));
                    break;
                case Power.quake: Rock(p,k,x*R(50,130),R(110,230)*big,floor+R(-10,4)*k); break;
                case Power.shadow: Smoke(p,k,x*R(40,100)*big,y*R(25,60)*big); break;
                case Power.stars: Add(Shape.Star,p,k,x*R(60,150)*big,y*R(50,110)*big,R(.45,.8),R(8,15),-9,i%3 == 0 ? second : main,R(-.5,.5),R(-2,2)); break;
            }
        }
    }

    void Include(double x, double y, double radius)
    {
        float r = (float)radius + 2;
        var rect = new RectangleF((float)x-r, (float)y-r, 2*r, 2*r);
        Bounds = Bounds.IsEmpty ? rect : RectangleF.Union(Bounds, rect);
    }

    void Segment(P2 a, P2 b, double width, Color color)
    {
        if (width <= 0 || color.A == 0) return;
        Include(a.x,a.y,width*4+1); Include(b.x,b.y,width*4+1);
        bolts.Add(new Bolt { a = new PointF((float)a.x,(float)a.y), b = new PointF((float)b.x,(float)b.y),
                             width = (float)width, color = color });
    }

    void BuildFrame(double k)
    {
        Bounds = RectangleF.Empty;
        bolts.Clear();
        if (kind == Power.lightning && trail.Count > 2) Lightning(k);
        trailBolts = bolts.Count;
        foreach (var b in bits) Include(b.p.x,b.p.y,b.radius*1.35);
        foreach (var a in arcs)
        {
            var color = Fade(a.color, (1-a.age/a.life)*1.8);
            int n = a.points.Length-1;
            // Subdivide long ice rays so their tips taper like the shorter lightning segments.
            int steps = n == 1 ? 5 : 1;
            for (int i = 0; i < n; i++)
            {
                var p = a.points[i]; var q = a.points[i+1]; var last = p;
                for (int j = 1; j <= steps; j++)
                {
                    var end = Offset(p,q.x-p.x,q.y-p.y,(double)j/steps);
                    Segment(last,end,a.width*(1-.8*(i+(j-.5)/steps)/n),color);
                    last = end;
                }
            }
        }
    }

    void Lightning(double k)
    {
        if (clock-strandAt > .045)
        {
            strandAt = clock;
            for (int n = 0; n < 4; n++)
                for (int j = 0; j < 64; j++) noise[n,j] = R(-1,1);
        }
        int count = 0;
        int samples = Pressure == 0 ? path.Length : Pressure == 1 ? 44 : 28;
        double carry = 0;
        for (int i = trail.Count-1; i > 0 && count < samples; i--)
        {
            if (!trail[i].fast) continue;
            var a = trail[i].p; var b = trail[i-1].p;
            double dx = b.x-a.x, dy = b.y-a.y, len = M.hypot(dx,dy);
            if (len >= 900) break;
            if (len <= .01) continue;
            while (carry <= len && count < samples)
            {
                path[count++] = (Offset(a,dx,dy,carry/len), Max(0,1-(clock-trail[i].t)/.34));
                carry += 13*k;
            }
            carry -= len;
        }
        for (int n = 0; n < Ceiling(4*strength); n++)
        {
            P2 At(int i)
            {
                double f = Min(1,i/3.0);
                return Offset(path[i].p,noise[(n+1)%4,i]*6*f,heights[n]+noise[n,i]*11*f,k);
            }
            for (int i = 0; i+1 < count && path[i].fade > .02; i++)
            {
                double f = path[i].fade;
                var c = Fade(n%2 == 0 ? main : second,f*1.6);
                var p = At(i);
                Segment(p,At(i+1),(n == 1 ? 3 : 2)*k*(f+path[i+1].fade)*.5,c);
                if (i > 1 && Abs(noise[(n+2)%4,i]) > .86)
                    Segment(p,Offset(p,noise[n,i+1]*18,noise[(n+3)%4,i]*20,k),(.55*f+.15)*k,c);
            }
        }
    }

    // Reuse a single brush and pen across particles. Paths live in unit-radius coordinates.
    public void Draw(Graphics g)
    {
        if (Empty) return;
        var state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Color.White);
            using var pen = new Pen(Color.White) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            void Stroke(int start, int end, bool core)
            {
                for (int i = start; i < end; i++)
                {
                    var b = bolts[i];
                    if (!core)
                    {
                        pen.Color = Fade(b.color,.12); pen.Width = b.width*6+2;
                        g.DrawLine(pen,b.a,b.b);
                        pen.Color = b.color; pen.Width = b.width*2.5f+1;
                    }
                    else { pen.Color = Color.FromArgb(b.color.A,Color.White); pen.Width = Max(.15f,b.width*1.1f); }
                    g.DrawLine(pen,b.a,b.b);
                }
            }
            Stroke(0,trailBolts,false);
            using var world = g.Transform;
            using var shape = new GraphicsPath();
            Shape? previous = null;
            foreach (var b in bits)
            {
                var c = Fade(b.color,(1-b.age/b.life)*(b.shape == Shape.Smoke ? 1.2 : 2.2));
                if (c.A == 0 || b.radius < .1) continue;
                if (previous != b.shape) { BuildShape(shape,b.shape); previous = b.shape; }
                g.TranslateTransform((float)b.p.x,(float)b.p.y);
                g.ScaleTransform((float)b.radius,(float)b.radius);
                if (b.turn != 0) g.RotateTransform((float)(b.turn*180/PI));
                brush.Color = c;
                switch (b.shape)
                {
                    case Shape.Ring:
                        pen.Color = Fade(c,.9); pen.Width = .18f;
                        g.ScaleTransform(1,.5f); g.DrawEllipse(pen,-.86f,-.86f,1.72f,1.72f);
                        break;
                    case Shape.Flame:
                        brush.Color = Fade(c,.38); g.FillPath(brush,shape);
                        g.ScaleTransform(.85f,.85f); brush.Color = c; g.FillPath(brush,shape);
                        brush.Color = customPalette ? Color.FromArgb(c.A,main) : Color.FromArgb(c.A,255,190,85); g.FillEllipse(brush,-.5f,-.73f,1,1);
                        brush.Color = customPalette ? Color.FromArgb(c.A,Color.White) : Color.FromArgb(c.A,255,245,184); g.FillEllipse(brush,-.31f,-.56f,.62f,.62f);
                        break;
                    case Shape.Flake:
                        pen.Color = Fade(c,.85); pen.Width = .4f; g.DrawPath(pen,shape);
                        pen.Color = Color.FromArgb(c.A,Color.White); pen.Width = .18f; g.DrawPath(pen,shape);
                        break;
                    case Shape.Star:
                        brush.Color = Fade(c,.12); g.FillEllipse(brush,-.6f,-.6f,1.2f,1.2f);
                        brush.Color = c; g.FillPath(brush,shape);
                        brush.Color = Color.FromArgb(c.A,Color.White); g.ScaleTransform(.32f,.32f); g.FillPath(brush,shape);
                        break;
                    case Shape.Smoke:
                        brush.Color = Fade(c,.29);
                        for (int j = 0; j < 4; j++) { g.FillPath(brush,shape); g.ScaleTransform(.9f,.9f); }
                        break;
                    case Shape.Rock:
                        g.FillPath(brush,shape);
                        pen.Color = Color.FromArgb(c.A,250,247,242); pen.Width = .16f; g.DrawPath(pen,shape);
                        break;
                }
                g.Transform = world;
            }
            Stroke(trailBolts,bolts.Count,false);
            Stroke(0,bolts.Count,true);
        }
        finally { g.Restore(state); }
    }

    static void BuildShape(GraphicsPath p, Shape shape)
    {
        p.Reset();
        switch (shape)
        {
            case Shape.Flame:
                p.AddBezier(0,1.28f,-.6f,1.18f,-1,.49f,-1,0);
                p.AddArc(-1,-1,2,2,180,180);
                p.AddBezier(1,0,1,.49f,.6f,1.18f,0,1.28f);
                p.CloseFigure();
                break;
            case Shape.Flake:
                for (int i = 0; i < 6; i++)
                {
                    float x = (float)Cos(i*PI/3), y = (float)Sin(i*PI/3);
                    p.StartFigure(); p.AddLine(0,0,x,y);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        p.StartFigure();
                        p.AddLine(.52f*x,.52f*y,.78f*x-.26f*y*j,.78f*y+.26f*x*j);
                    }
                }
                break;
            case Shape.Star:
                p.AddBezier(1,0,.32f,.07f,.07f,.32f,0,1);
                p.AddBezier(0,1,-.07f,.32f,-.32f,.07f,-1,0);
                p.AddBezier(-1,0,-.32f,-.07f,-.07f,-.32f,0,-1);
                p.AddBezier(0,-1,.07f,-.32f,.32f,-.07f,1,0);
                p.CloseFigure();
                break;
            case Shape.Smoke:
                p.FillMode = FillMode.Winding;
                p.AddEllipse(-.47f,-.62f,1.44f,1.44f);
                p.AddEllipse(-.94f,-.54f,1.24f,1.24f);
                p.AddEllipse(-.66f,-.94f,1.32f,1.32f);
                break;
            case Shape.Rock:
                p.AddPolygon(new PointF[] { new(-.72f,.28f), new(-.28f,.72f), new(.28f,.72f), new(.72f,.28f),
                                           new(.72f,-.28f), new(.28f,-.72f), new(-.28f,-.72f), new(-.72f,-.28f) });
                break;
        }
    }
}
