using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class RuntimeStats
{
    internal sealed class FrameMeter
    {
        int pressure, strikes, frames, missed;
        double total, peak, cool;
        public int Pressure => Volatile.Read(ref pressure);

        public void Record(double ms, int fps)
        {
            double budget = 1000d / (fps > 0 ? fps : 60);
            lock (this)
            {
                frames++;
                total += ms;
                peak = Math.Max(peak, ms);
                if (ms > budget) missed++;

                // Ignore isolated spikes. Restore density in stages after sustained headroom.
                if (ms >= .75 * budget)
                {
                    cool = 0;
                    if (++strikes >= 3)
                    {
                        pressure = Math.Min(2, pressure + 1);
                        strikes = 0;
                    }
                }
                else
                {
                    strikes = Math.Max(0, strikes - 1);
                    cool = ms < .5 * budget ? cool + budget : 0;
                    if (cool >= 1000) { pressure = Math.Max(0, pressure - 1); cool = 0; }
                }
            }
        }

        public (int frames, double mean, double peak, int missed) Read()
        {
            lock (this)
            {
                var result = (frames, total / Math.Max(1, frames), peak, missed);
                frames = missed = 0;
                total = peak = 0;
                return result;
            }
        }
    }

    static readonly FrameMeter meter = new FrameMeter();
    public static int Pressure => meter.Pressure;
    static int lastPower = unchecked(Environment.TickCount - 5000);
    static volatile bool battery;
    public static bool BatterySaver(Settings s)
    {
        if (!s.batterySaver) return false;
        int now = Environment.TickCount;
        if (unchecked((uint)(now - lastPower)) >= 4000)
        {
            battery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
            lastPower = now;
        }
        return battery;
    }
    public static int Cap(int fps,bool saving) => saving && (fps == 0 || fps > 30) ? 30 : fps;
    public static void Frame(long start, int fps) =>
        meter.Record((Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency, fps);

    readonly Stopwatch clock = Stopwatch.StartNew();
    double cpu;
    Task<string> gpu;
    string lastGpu = "…";
    public RuntimeStats()
    {
        using var p = Process.GetCurrentProcess();
        cpu = p.TotalProcessorTime.TotalSeconds;
        meter.Read();
    }
    // GPU counters are optional and expensive. Only sample on demand, off the UI thread.
    static string Gpu(int id)
    {
        try
        {
            // Read all engines in one snapshot rather than querying the
            // entire Windows performance provider for every individual engine.
            var category = new PerformanceCounterCategory("GPU Engine");
            var first = category.ReadCategory()["Utilization Percentage"];
            if (first == null) return "—";
            string prefix = "pid_"+id+"_";
            var names = first.Keys.Cast<string>().Where(n=>n.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
            if (names.Length == 0) return "—";
            Thread.Sleep(650);
            var second = category.ReadCategory()["Utilization Percentage"];
            float load = names.Where(n=>second.Contains(n))
                .Select(n=>CounterSample.Calculate(first[n].Sample,second[n].Sample))
                .DefaultIfEmpty(-1).Max();
            return load < 0 ? "—" : Math.Min(100,load).ToString("0.0")+"%";
        }
        catch (Exception e) when (!(e is OutOfMemoryException)) { return "—"; }
    }
    public string Sample()
    {
        using var p = Process.GetCurrentProcess();
        double total = p.TotalProcessorTime.TotalSeconds;
        var sample = meter.Read();
        double dt = Math.Max(.001,clock.Elapsed.TotalSeconds);
        double load = (total-cpu)*100/dt/Environment.ProcessorCount;
        double fps = sample.frames/dt;
        cpu=total; clock.Restart();
        if (gpu == null || gpu.IsCompleted)
        {
            if (gpu != null) lastGpu = gpu.Result;
            int id = p.Id;
            gpu = Task.Run(()=>Gpu(id));
        }
        string timings = Lang.Now.code == "ru"
            ? $"Кадр  {sample.mean:0.00} мс  ·  пик {sample.peak:0.00} мс\nМедленных кадров  {sample.missed} / {sample.frames}"
            : $"Frame  {sample.mean:0.00} ms  ·  peak {sample.peak:0.00} ms\nOver budget  {sample.missed} / {sample.frames}";
        return $"CPU  {load:0.00}%     GPU  {lastGpu}\nRAM  {p.WorkingSet64/1048576d:0.0} MiB     {fps:0} FPS\n{timings}";
    }
}
