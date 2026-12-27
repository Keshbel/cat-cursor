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
    public bool Feeding;
    public string Treat;
    public bool Special => Feeding || greeting > 0 || weight > 0 || yawn > 0 || stretching;
    public bool Honey => Feeding || !dozing && !stretching && animal == Animal.bear && weight > .015f;
    public float Turn => !Feeding && !dozing && !stretching && animal == Animal.fox && weight > 0 ? 2 * PI * smooth((phase - .18f) / .64f) : 0;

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

    public static void Update(Animator a, Style style, P2 pointer, P2 feet, double size,
                              bool observer, bool desktopLife, double dt)
    {
        var life = a.idleLife;
        bool still = a.act == Act.idle || a.act == Act.sit;
        float dx = 0, dy = 0;
        if (observer && still && style.animal != Animal.picture)
        {
            // Use the projected centre of the head rather than the feet.
            dx = (float)((pointer.x - feet.x) / size) - cos(a.heading) * a.pose.head.x;
            dy = (float)((pointer.y - feet.y) / size) - (.9075f * a.pose.head.z + .42f * sin(a.heading) * a.pose.head.x);
            float length = max(34, hypot(dx, dy));
            dx /= length; dy /= length;
        }
        float blend = 1 - (float)Math.Exp(-11 * dt);
        life.Gaze = new V2(life.Gaze.x + (dx - life.Gaze.x) * blend,
                           life.Gaze.y + (dy - life.Gaze.y) * blend);
        if (style.animal != life.animal) life.clock = 0;
        life.animal = style.animal;
        life.clock = desktopLife && still ? (life.clock + (float)dt) % 18 : 0;
        life.phase = clamp01((life.clock - 2.4f) / 3.2f);
        life.weight = smooth(life.phase / .16f) * smooth((1 - life.phase) / .18f);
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
        p.headYaw += Gaze.x * .31f;
        p.headPitch += Gaze.y * .24f;
        switch (personality)
        {
            case 1: // Lazy
                p.head.z -= 5; p.headPitch -= .12f; p.eyeOpen *= .67f;
                break;
            case 2: // Curious
                p.headRoll += .28f * sin(time * 1.7f);
                p.headYaw += .17f * Gaze.x; p.head.z += 2;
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
    }
}
