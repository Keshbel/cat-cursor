using System;
using System.Drawing;

// A separate click-through layer keeps long trails behind the small D3D character.
sealed class PowerLayer : IDisposable
{
    readonly Powers powers = new Powers();
    Layer layer;
    public bool Visible { get; private set; }
    public static P2 Paw(P2 feet, double angle, double k) =>
        new P2(feet.x + Math.Cos(angle) * 33 * k, feet.y + Math.Sin(angle) * 13.86 * k);
    public void Reset() { powers.Clear(); Hide(); }
    void Hide() { if (Visible) layer.Show(false); Visible = false; }

    // True when the foreground character needs to be brought back above the trail.
    public bool Step(double dt, Style s, Follower f, double scale, double alpha, bool quiet, Settings options = null)
    {
        double k = f.size * f.shrink;
        powers.Pressure = RuntimeStats.Pressure;
        powers.Step(dt, s, f.pos, k, f.anim.act, f.cue, f.tapPoint ?? Paw(f.pos, f.anim.heading, k), quiet: quiet, options: options);
        alpha *= options?.effectOpacity ?? 1;
        if (powers.Empty || alpha < 0.01) { Hide(); return false; }
        var bounds = powers.Bounds;
        // Round sizes to reduce bitmap churn. Bound memory across multi-monitor jumps.
        int left = (int)Math.Floor(bounds.Left * scale) - 2, top = (int)Math.Floor(-bounds.Bottom * scale) - 2;
        int w = Math.Max(64, (int)Math.Ceiling((bounds.Width * scale + 5) / 64) * 64);
        int h = Math.Max(64, (int)Math.Ceiling((bounds.Height * scale + 5) / 64) * 64);
        if ((long)w * h > 3000000 || w > 8192 || h > 8192) { Reset(); return false; }
        layer ??= new Layer(false);
        var canvas = layer.Canvas(w, h);
        canvas.Clear();
        using (var g = Graphics.FromImage(canvas.bmp))
        {
            Effects.Setup(g, h, (float)scale, (float)(left / scale), (float)(-(top + h) / scale));
            powers.Draw(g);
        }
        layer.Present(left, top, alpha);
        if (Visible) return false;
        layer.Show(true); Visible = true;
        return true;
    }
    public void Dispose() => layer?.Dispose();
}
