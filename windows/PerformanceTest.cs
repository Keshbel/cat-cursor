using System;
using System.Linq;
using System.Runtime.InteropServices;

static class PerformanceTest
{
    static void Check(bool ok, string issue)
    {
        if (!ok) throw new InvalidOperationException(issue);
    }

    public static void Verify()
    {
        var meter = new RuntimeStats.FrameMeter();
        meter.Record(18, 0);
        meter.Record(4, 60);
        meter.Record(17, 30);
        var report = meter.Read();
        Check(report.frames == 3 && report.missed == 1 && report.mean == 13 && report.peak == 18 &&
              meter.Pressure == 0 && meter.Read().frames == 0, "Frame sampling or transient load");
        for (int i = 0; i < 6; i++) meter.Record(10, 120);
        Check(meter.Pressure == 2, "Sustained overload");
        for (int i = 0; i < 31; i++) meter.Record(1, 30);
        Check(meter.Pressure == 1, "Gradual recovery");
        for (int i = 0; i < 31; i++) meter.Record(1, 30);
        Check(meter.Pressure == 0, "Recovery");

        foreach (var hero in Style.Builtins.Where(x => x.hero != Power.none))
        {
            var fx = new Powers();
            for (int i = 0; i < 50; i++)
            {
                fx.Pressure = i < 20 ? 0 : i < 35 ? 1 : 2;
                fx.Step(.003, hero, new P2(i * 35, 0), 1, Act.run, Act.bothPaws, default);
                Check(!fx.Empty && fx.ParticleCount <= (256 >> fx.Pressure) &&
                      fx.ArcCount <= (48 >> fx.Pressure), "Particle limit " + hero.id);
            }
        }

        // Recreate the same pose after overwriting the destination. The cache
        // must restore the original pixels and must invalidate on animation.
        var bear = Style.Builtins.First(x => x.id == "bear");
        var a = new Animator();
        a.play(Act.idle);
        a.seek(.2f);
        using var surface = new Surface(141, 129);
        var renderer = Renderer.Shared;
        var f = Rig.Build(a.pose, bear, a.heading, EyeMode.open, -1, a.time);
        var pixels = new byte[surface.w * surface.h * 4];
        var copy = new byte[pixels.Length];
        renderer.Draw(f, surface, .58f);
        Marshal.Copy(surface.bits, pixels, 0, pixels.Length);
        long hits = renderer.CacheHits;
        surface.Clear();
        f.u.view.w += .13f;
        renderer.Draw(f, surface, .58f);
        Marshal.Copy(surface.bits, copy, 0, copy.Length);
        Check(renderer.CacheHits == hits + 1 && pixels.Any(x => x != 0) && pixels.SequenceEqual(copy), "Repeated frame");
        renderer.Draw(f, surface, .58f, 4);
        f.u.p1.z = (int)EyeMode.dizzy;
        renderer.Draw(f, surface, .58f, 4);
        f.u.view.w += .17f;
        renderer.Draw(f, surface, .58f, 4);
        var prim = f.prims[0];
        prim.a.x += .1f;
        f.prims[0] = prim;
        renderer.Draw(f, surface, .58f, 4);
        Check(renderer.CacheHits == hits + 1, "Stale geometry, origin or dizzy eyes");
    }
}
