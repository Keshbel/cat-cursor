using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using static M;

/// State belongs to the individual animator. The gallery and click poses do not
/// opt into idle routines, so the paw projection used for clicking stays exact.
sealed class IdleShowcase
{
    Animal animal;
    float clock, phase, weight;
    public V2 Gaze { get; private set; }
    public bool LivelyGaze, SpeciesRoutine = true;
    V2 headAim;
    int flourish;
    float progress, affection;
    bool performing => flourish != 0 && !Feeding && !dozing && !stretching && animal != Animal.picture;
    public void Flourish(int kind, float phase, float affection)
    {
        flourish = kind;
        progress = clamp01(phase);
        this.affection = clamp01(affection);
    }

    public bool Feeding;
    public string Treat;
    public bool Special => performing || Feeding || greeting > 0 || weight > 0 || yawn > 0 || stretching;
    public bool Honey => Feeding || !performing && !dozing && !stretching && animal == Animal.bear && weight > .015f;
    public float Turn => performing ? (flourish == 3 ? 2 * PI * smooth((progress - .18f) / .64f) : 0)
        : !Feeding && !dozing && !stretching && animal == Animal.fox && weight > 0 ? 2 * PI * smooth((phase - .18f) / .64f) : 0;

    int personality;
    float time, yawn, greeting;
    bool dozing, stretching;
    Animator sample;

    // Sample existing poses only while resting. This leaves the follower's
    // activity and paw target untouched as soon as the user moves or clicks.
    public void Mood(int character, int hour, bool naps, double quiet, float clock, float wave)
    {
        personality = character;
        time = clock;
        greeting = wave;
        dozing = naps && quiet > 8 && (hour >= 22 || hour >= 0 && hour < 6);
        stretching = hour >= 6 && hour < 11 && quiet >= 2 && quiet < 3.2;
        yawn = hour >= 19 && quiet >= 3 && quiet < 5 ? sin((float)(quiet - 3) * PI / 2) : 0;
    }

    static bool Tracks(Act act) => act == Act.sit || act == Act.idle || act == Act.walk ||
        act == Act.run || act == Act.loading || act == Act.drag || act == Act.meow ||
        act == Act.leftPaw || act == Act.rightPaw || act == Act.bothPaws;

    public static void Update(Animator a, Style style, P2 pointer, P2 feet, double size,
                              bool observer, bool desktopLife, double dt)
    {
        var life = a.idleLife;
        bool still = a.act == Act.idle || a.act == Act.sit;
        float dx = 0, dy = 0;
        if ((observer && still || life.LivelyGaze && Tracks(a.act)) && style.animal != Animal.picture)
        {
            // Use the projected centre of the head rather than the feet.
            var head = Rig.HeadOffset(a.pose, a.heading + a.spin + (still ? life.Turn : 0));
            dx = (float)((pointer.x - feet.x) / size) - head.x;
            dy = (float)((pointer.y - feet.y) / size) - head.y;
            float length = max(34, hypot(dx, dy));
            dx /= length; dy /= length;
        }
        // Pupils acquire a target before the neck turns.
        float blend = 1 - (float)Math.Exp(-(life.LivelyGaze ? 32 : 11) * dt);
        life.Gaze = new V2(life.Gaze.x + (dx - life.Gaze.x) * blend,
                           life.Gaze.y + (dy - life.Gaze.y) * blend);
        if (!life.LivelyGaze) life.headAim = observer ? life.Gaze : default;
        else
        {
            float turn = 1 - (float)Math.Exp(-5 * dt);
            float reach = smooth((hypot(dx, dy) - .24f) / .76f);
            life.headAim = new V2(life.headAim.x + (dx * reach - life.headAim.x) * turn,
                                  life.headAim.y + (dy * reach - life.headAim.y) * turn);
        }
        if (!still) life.flourish = 0;
        if (style.animal != life.animal) life.clock = 0;
        life.animal = style.animal;
        life.clock = desktopLife && still && life.SpeciesRoutine && !life.performing ? (life.clock + (float)dt) % 18 : 0;
        life.phase = clamp01((life.clock - 2.4f) / 3.2f);
        life.weight = smooth(life.phase / .16f) * smooth((1 - life.phase) / .18f);
    }

    public void Look(ref Pose p, Act act, float heading)
    {
        if (!LivelyGaze || !Tracks(act)) return;
        bool resting = act == Act.sit || act == Act.idle || act == Act.loading;
        float weight = hypot(headAim.x, headAim.y);
        float yaw = wrapAngle(-PI/2 + headAim.x * .82f - heading);
        // Keep the neck aligned with the body in a stride or when facing away.
        float limit = resting ? 1.08f : .52f;
        float turn = weight * (1 - smooth((abs(yaw)-1.9f)/1.1f));
        p.headYaw += (clamp(yaw,-limit,limit) - p.headYaw) * turn;
        p.headPitch += (.43f + headAim.y * .78f - p.headPitch) * weight * (resting ? 1 : .72f);
    }

    public void PoseGoal(ref Pose p)
    {
        if (Feeding)
        {
            float nibble = .5f + .5f * sin(time * 11);
            p.fl = new V3(25, 10, 32 + nibble * 5);
            p.fr = new V3(25, -10, 32 + nibble * 5);
            p.headPitch -= .5f;
            p.head.z -= 3 * nibble;
            p.mouth += .65f * nibble;
            return;
        }
        if (dozing || stretching)
        {
            sample ??= new Animator();
            sample.play(dozing ? Act.sleep : Act.stretch);
            sample.seek(dozing ? 1 + time % (PI * 10) : .6f);
            p = sample.pose;
            p.eyeOpen = 0;
            return;
        }
        if (!LivelyGaze)
        {
            p.headYaw += headAim.x * .31f;
            p.headPitch += headAim.y * .24f;
        }
        switch (personality)
        {
            case 1: // Lazy
                p.head.z -= 5; p.headPitch -= .12f; p.eyeOpen *= .67f;
                break;
            case 2: // Curious
                p.headRoll += .28f * sin(time * 1.7f);
                p.headYaw += .17f * headAim.x; p.head.z += 2;
                break;
            case 3: // Playful
                float hop = max(0, sin(time * 5)) * smooth(cos(time * 1.2f));
                p.lift += 5 * hop; p.tailSide += .38f * sin(time * 6);
                break;
            case 4: // Calm
                p.tailWave *= .2f; p.tailSide *= .55f; p.headRoll *= .3f;
                p.head.z += 1.4f * sin(time * 1.4f);
                break;
        }
        if (performing)
        {
            Express(ref p);
            return;
        }
        p.headPitch += .35f * yawn;
        p.mouth += .9f * yawn;
        p.eyeOpen *= 1 - yawn;
        if (greeting > 0 && weight == 0)
        {
            p.fr = V3.Mix(p.fr, new V3(28, -34, 45), greeting);
            p.headRoll += .21f * greeting;
        }
        if (weight <= 0) return;
        float w = weight, wave = sin(phase * 6 * PI), pulse = .5f - .5f * cos(phase * 6 * PI);
        switch (animal)
        {
            case Animal.cat: // Wash one cheek with three short strokes.
                p.fl = V3.Mix(p.fl, p.head + new V3(12, 14, -20 + pulse * 17), w);
                p.headRoll += (.12f + .2f * pulse) * w;
                p.headPitch -= .3f * w;
                p.eyeOpen *= 1 - pulse * w;
                break;
            case Animal.bear: // Raise the pot, sniff, then lower it between the paws.
                float z = 27 + pulse * 6;
                p.fl = V3.Mix(p.fl, new V3(25, 12, z), w);
                p.fr = V3.Mix(p.fr, new V3(25, -12, z), w);
                p.headPitch -= w * (.38f + .12f * pulse);
                p.head.z -= 2 * w * pulse;
                p.mouth += .5f * w * pulse;
                break;
            case Animal.fox: // Curl the tail forward and turn with short prancing steps.
                Chase(ref p, phase, w);
                break;
            case Animal.bunny: // Two hops, compress at takeoff and landing.
                float jump = max(0, sin((phase - .12f) * 5 * PI));
                p.lift += 16 * jump * w;
                p.squash += (.16f * jump - .075f) * w;
                p.earBack += .55f * w * jump;
                p.fl.z += 6 * w * jump; p.fr.z += 6 * w * jump;
                break;
            case Animal.dog: // Offer a paw and wag.
                p.fr = V3.Mix(p.fr, new V3(32, -12 + wave * 4, 25 + pulse * 9), w);
                p.headRoll += (.28f + .09f * wave) * w;
                p.tailSide += (sin(phase * 22 * PI) - p.tailSide) * w;
                p.tailUp += (.93f - p.tailUp) * w;
                p.mouth += .48f * w;
                break;
        }
    }

    static void Chase(ref Pose p, float phase, float w)
    {
        p.headYaw += w * 1.03f;
        p.head.y += w * 10;
        p.headPitch -= w * .28f;
        p.tailSide += (1.63f - p.tailSide) * w;
        p.tailSideCurl += (.28f - p.tailSideCurl) * w;
        p.tailUp += (.23f - p.tailUp) * w;
        p.tailCurl *= 1 - w;
        float step = sin(phase * 20 * PI);
        p.fl.z += 8 * max(0, step) * w; p.hr.z += 7 * max(0, step) * w;
        p.fr.z += 8 * max(0, -step) * w; p.hl.z += 7 * max(0, -step) * w;
        p.chest.z += 3 * abs(step) * w;
    }

    static float Pulse(float t, float start, float apex, float end) =>
        smooth((t - start) / (apex - start)) * smooth((end - t) / (end - apex));

    void Express(ref Pose p)
    {
        float t = progress;
        switch (flourish)
        {
            case 1:
                // Inhale, bow sharply on the sneeze, then rebound.
                float breath = Pulse(t, 0, .35f, .52f);
                float achoo = Pulse(t, .37f, .5f, .73f);
                float nod = breath + .32f * Pulse(t, .57f, .74f, 1);
                p.headPitch += .44f * nod - .85f * achoo;
                p.head.z += 4 * nod - 8 * achoo;
                p.chest.z -= 4 * achoo;
                p.squash -= .15f * achoo;
                p.mouth += .35f * breath + .95f * achoo;
                p.earBack += .65f * achoo;
                p.eyeOpen *= 1 - Pulse(t, .25f, .45f, .86f);
                break;
            case 2:
                float stretch = Pulse(t, 0, .48f, 1);
                p.headPitch += .48f * stretch;
                p.head.z += 5 * stretch;
                p.mouth += Pulse(t, .12f, .54f, .88f);
                p.eyeOpen *= 1 - stretch;
                p.earBack += .38f * stretch;
                break;
            case 3:
                Chase(ref p, t, smooth(t / .16f) * smooth((1 - t) / .18f));
                break;
            case 4:
                float lean = Pulse(t, 0, .42f, 1) * (.55f + .45f * affection);
                p.headRoll += .48f * lean;
                p.headPitch += .23f * lean;
                p.head.y += 6 * lean;
                p.eyeOpen *= 1 - Pulse(t, .12f, .42f, .83f);
                p.fr = V3.Mix(p.fr, new V3(26, -19, 28 + 5 * sin(t * PI * 4)), lean);
                p.tailSide += .38f * lean * sin(t * PI * 4);
                break;
        }
    }

    public void DrawHoney(Graphics g, V2 paw)
    {
        var state = g.Save();
        g.TranslateTransform(paw.x, paw.y + 4);
        if (Feeding && Treat == "fish")
        {
            Plaything.fish.Paint(g,0);
            g.Restore(state);
            return;
        }
        if (Feeding && Treat == "carrot")
        {
            using var leaf = new Pen(Color.ForestGreen,4) { EndCap=LineCap.Round };
            for(int i=-1;i<=1;i++)g.DrawLine(leaf,0,5,i*6,13-abs(i)*2);
            var shape = new[]{new PointF(-8,7),new PointF(8,7),new PointF(-3,-14)};
            g.FillPolygon(Brushes.Orange,shape);
            g.DrawPolygon(Pens.SaddleBrown,shape);
            g.Restore(state);
            return;
        }
        if (Feeding && (Treat ?? (animal == Animal.bear ? "honey" : "cookie")) != "honey")
        {
            using var biscuit = new SolidBrush(Style.Rgb("F1B461"));
            using var rimCookie = new Pen(Style.Rgb("75412F"), 1.5f);
            g.FillEllipse(biscuit, -11, -11, 22, 22);
            g.DrawEllipse(rimCookie, -11, -11, 22, 22);
            g.FillEllipse(Brushes.SaddleBrown, -4, -4, 8, 6);
            for (int i = -1; i <= 1; i++) g.FillEllipse(Brushes.SaddleBrown, i * 5 - 2, 4 - abs(i) * 2, 4, 4);
            g.Restore(state);
            return;
        }
        if (!Feeding) g.ScaleTransform(weight, weight);
        g.RotateTransform(5 * sin(phase * 6 * PI));
        using var jar = new GraphicsPath();
        jar.AddBezier(-9, 8, -16, 1, -12, -10, -7, -11);
        jar.AddBezier(-7, -11, -4, -12, 4, -12, 7, -11);
        jar.AddBezier(7, -11, 12, -10, 16, 1, 9, 8);
        jar.CloseFigure();
        using var glaze = new LinearGradientBrush(new PointF(-13, 0), new PointF(13, 0), Style.Rgb("E99650"), Style.Rgb("AB4328"));
        using var rim = new Pen(Style.Rgb("622F21"), 1.8f);
        using var amber = new SolidBrush(Style.Rgb("FFBC1D"));
        using var drip = new Pen(amber, 4) { EndCap = LineCap.Round };
        g.FillPath(glaze, jar); g.DrawPath(rim, jar);
        g.FillEllipse(Brushes.Cornsilk, -5, -8, 10, 9);
        g.FillEllipse(amber, -11, 4, 22, 8); g.DrawEllipse(rim, -11, 4, 22, 8);
        g.DrawLine(drip, 6, 6, 6, 1);
        g.FillEllipse(Brushes.LemonChiffon, -7, 8, 7, 2);
        g.Restore(state);
    }

    public static void Verify(string directory)
    {
        Directory.CreateDirectory(directory);
        using var sheet = new Bitmap(1000, 660);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Style.Rgb("CEDBE9"));
        using var canvas = new Surface(480, 440);
        var species = new[] { Animal.cat, Animal.bear, Animal.fox, Animal.bunny, Animal.dog };
        for (int i = 0; i < species.Length; i++)
        {
            var a = new Animator { heading = -PI / 2 };
            a.play(Act.sit); a.seek(0);
            var style = Style.Builtins.First(s => s.animal == species[i]);
            for (int k = 1; k <= 350; k++)
            {
                a.step(1f / 60);
                Update(a, style, new P2(k < 100 ? -240 : 240, 100), default, 1, true, true, 1d / 60);
                if (k == 60 && a.idleLife.Gaze.x > -.8f || k == 130 && a.idleLife.Gaze.x < .8f)
                    throw new InvalidOperationException("Gaze did not follow pointer");
                int row = k == 60 ? 0 : k == 206 ? 1 : k == 242 ? 2 : -1;
                if (row < 0) continue;
                if (i == 1 && a.idleLife.Honey != (row > 0)) throw new InvalidOperationException("Honey pose");
                if (i == 2 && row == 2 && a.idleLife.Turn < 3) throw new InvalidOperationException("Tail chase");
                Still.Live(canvas, a, style, 2);
                g.DrawImage(canvas.bmp, new Rectangle(200 * i, 220 * row, 200, 220), 85, 25, 310, 341, GraphicsUnit.Pixel);
            }
            if (a.idleLife.weight != 0) throw new InvalidOperationException("Idle routine did not finish");
        }
        sheet.Save(Path.Combine(directory, "idle-showcase.png"), ImageFormat.Png);
        VerifyGestures(directory, canvas);
        VerifyTracking(directory, canvas);
    }

    static void VerifyTracking(string directory, Surface canvas)
    {
        using var sheet = new Bitmap(1280, 900);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Style.Rgb("CEDBE9"));
        var style = Style.Builtins.First(s => s.id == "santa");
        const float dt = 1f/60;
        for (int i=0; i<12; i++)
        {
            var f = new Follower { size=.76 };
            var a = f.anim;
            a.idleLife.LivelyGaze = true;
            var m = new MouseSample { p=f.pos };
            int side = i%2 == 0 ? -1 : 1;
            if (i<4)
            {
                a.heading = -PI/2;
                a.play(Act.sit);
                m.p.x += side*45;
                m.p.y += i<2 ? 68 : 4;
            }
            for (int tick=0; tick<100; tick++)
            {
                if (i<4) a.step(dt);
                else
                {
                    if (tick<20 || i>=8) m.p.x += side*10;
                    m.left = i>=10;
                    m.leftClicks = (i>=6 && i<8 && tick==91 || i>=10 && tick==0) ? 1 : 0;
                    f.step(dt,m);
                }
                Update(a,style,m.p,f.pos,f.size,false,false,dt);
            }
            if (i>=10 && a.act!=Act.drag) throw new InvalidOperationException("Expected drag");
            if (i<4 && (side*a.pose.headYaw<.25f || (i<2 ? a.pose.headPitch<.6f : a.pose.headPitch>.25f)))
                throw new InvalidOperationException("Head missed target " + i);
            if (hypot(a.idleLife.Gaze.x,a.idleLife.Gaze.y)<.5f)
                throw new InvalidOperationException("Lost gaze in " + a.act);
            Still.Live(canvas,a,style,2);
            int x = i%4*320, y = i/4*300;
            g.DrawImage(canvas.bmp,new Rectangle(x,y,320,300),80,100,320,300,GraphicsUnit.Pixel);
            float px = x+160+(float)((m.p.x-f.pos.x)*2/f.size);
            float py = y+224-(float)((m.p.y-f.pos.y)*2/f.size);
            g.DrawLine(Pens.Red,px-6,py,px+6,py);
            g.DrawLine(Pens.Red,px,py-6,px,py+6);
        }
        sheet.Save(Path.Combine(directory,"tracking.png"),ImageFormat.Png);
    }

    static void VerifyGestures(string directory, Surface canvas)
    {
        var style = Style.Builtins.First(s => s.id == "santa");
        var a = new Animator { heading = -PI / 2 };
        a.play(Act.sit); a.seek(0);
        var life = a.idleLife;
        life.LivelyGaze = true;
        const float delta = 1f / 60;
        for (int i = 0; i < 10; i++)
            Update(a, style, new P2(-100, 64), default, 1, false, false, delta);
        if (life.Gaze.x > -.8f || life.headAim.x >= -.4f)
            throw new InvalidOperationException("Independent follower gaze");
        for (int i = 0; i < 11; i++)
            Update(a, style, new P2(120, 64), default, 1, true, true, delta);
        if (life.Gaze.x < .7f || life.headAim.x <= 0 || life.headAim.x > .5f)
            throw new InvalidOperationException("Eye and neck response");
        using var images = new Bitmap(1000, 660);
        using var g = Graphics.FromImage(images);
        g.Clear(Style.Rgb("CEDBE9"));
        for (int kind = 1; kind <= 4; kind++)
        {
            for (int frame = 0; frame <= 120; frame++)
            {
                life.Flourish(kind, frame / 120f, 1);
                a.step(delta);
                Update(a, style, new P2(120, 64), default, 1, true, true, delta);
                if (frame == 60)
                {
                    var p = Pose.Rest;
                    life.PoseGoal(ref p);
                    if (kind == 1 && p.head.z >= Pose.Rest.head.z ||
                        kind == 2 && p.mouth < .8f ||
                        kind == 3 && abs(life.Turn - PI) > .01f ||
                        kind == 4 && p.fr.z <= 20)
                        throw new InvalidOperationException("Idle gesture " + kind);
                }
                if (frame < 20 || frame % 20 != 0) continue;
                Still.Live(canvas, a, style, 2);
                g.DrawImage(canvas.bmp, new Rectangle(166 * (frame / 20 - 1), 165 * (kind - 1), 166, 165), 70, 32, 340, 338, GraphicsUnit.Pixel);
            }
        }
        life.Flourish(3, .50f, 1);
        a.play(Act.leftPaw, true);
        a.step(delta);
        Update(a, style, default, default, 1, true, true, delta);
        if (life.Turn != 0 || life.Special) throw new InvalidOperationException("Click failed to interrupt gesture");
        images.Save(Path.Combine(directory, "idle-gestures.png"), ImageFormat.Png);
    }
}
