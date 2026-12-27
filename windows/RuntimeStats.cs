using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class RuntimeStats
{
    static int frames;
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
    public static void Frame() => Interlocked.Increment(ref frames);

    readonly Stopwatch clock = Stopwatch.StartNew();
    int count = Volatile.Read(ref frames);
    double cpu;
    Task<string> gpu;
    string lastGpu = "…";
    public RuntimeStats()
    {
        using var p = Process.GetCurrentProcess();
        cpu = p.TotalProcessorTime.TotalSeconds;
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
        int current = Volatile.Read(ref frames);
        double dt = Math.Max(.001,clock.Elapsed.TotalSeconds);
        double load = (total-cpu)*100/dt/Environment.ProcessorCount;
        double fps = (current-count)/dt;
        cpu=total; count=current; clock.Restart();
        if (gpu == null || gpu.IsCompleted)
        {
            if (gpu != null) lastGpu = gpu.Result;
            int id = p.Id;
            gpu = Task.Run(()=>Gpu(id));
        }
        return $"CPU  {load:0.00}%     GPU  {lastGpu}\nRAM  {p.WorkingSet64/1048576d:0.0} MiB     {fps:0} FPS";
    }
}
