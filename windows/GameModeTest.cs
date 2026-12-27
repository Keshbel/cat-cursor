using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class GameModeTest
{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    public static void Run(string file)
    {
        if (Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null) throw new InvalidOperationException();
        using var log = new StreamWriter(file) { AutoFlush = true };
        void Check(string name, bool pass)
        {
            log.WriteLine((pass ? "PASS " : "FAIL ") + name);
            if (!pass) throw new InvalidOperationException(name);
        }
        var rules = new GameMode();
        foreach (var path in new[] {
            @"C:\Riot Games\League of Legends\Game\League of Legends.exe",
            @"C:\Riot Games\Teamfight Tactics\Live\TFT\Binaries\Win64\TFTClient-Win64-Shipping.exe",
            @"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe",
            @"C:\Program Files (x86)\Steam\steamapps\common\REPO\REPO.exe",
            @"C:\Program Files (x86)\Steam\steamapps\common\dota 2 beta\game\bin\win64\dota2.exe",
            @"D:\SteamLibrary\steamapps\common\newgame\play.exe" })
            Check("windowed " + Path.GetFileName(path), rules.Classify(path,"") == true);
        Check("standalone Unity", rules.Classify("Player.exe","UnityWndClass") == true);
        Check("standalone Unreal", rules.Classify("Player.exe","UnrealWindow") == true);
        foreach (string exe in new[] { "Unity Hub.exe", "UnrealEditor.exe", "browser.exe", "LeagueClientUx.exe", "explorer.exe",
            @"D:\steamapps\common\wallpaper_engine\wallpaper64.exe" })
            Check("exclude "+exe, rules.Classify(exe,"") == false);

        // These native HWNDs stay hidden. Inject the foreground handle, image name and exclusive signal.
        using var desktop = new Form { StartPosition = FormStartPosition.Manual };
        using var full = new Form { StartPosition = FormStartPosition.Manual, FormBorderStyle = FormBorderStyle.None };
        using var direct = new Form { StartPosition = FormStartPosition.Manual };
        var normal = desktop.Handle; var borderless = full.Handle; var exclusive = direct.Handle;
        full.Bounds = Screen.PrimaryScreen.Bounds;
        Check("monitor client rectangle", GameMode.CoversMonitor(borderless) && !GameMode.CoversMonitor(normal));
        using var small = new Form { StartPosition = FormStartPosition.Manual };
        var windowed = small.Handle;
        using var editor = new Form { StartPosition = FormStartPosition.Manual };
        var unity = editor.Handle;
        var active = normal;
        var probe = new GameMode(() => Interlocked.CompareExchange(ref active,IntPtr.Zero,IntPtr.Zero), () => active == exclusive,
            (window, pid) => window == unity ? @"C:\Unity\Editor\Unity.exe" : window == windowed ? "TFTClient-Win64-Shipping.exe" : "Probe.exe");
        Check("explicit exclusion independent of game detection",probe.Active(false,new[]{"pRoBe.exe"}));
        Check("remove exclusion immediately",!probe.Active(false,Array.Empty<string>()));
        var model = new Model(); model.set.hidePointer = false; model.set.sounds = false;
        model.set.soundVolume = .02; model.set.autoGame = true; model.Select("bouldor"); model.Save();
        Check("quiet volume persists", new Model().set.soundVolume == .02);
        int frames = 0;
        var overlay = new Overlay(model) {
            gameActive = probe.Active,
            script = t => new MouseSample { p = new P2(-24000, -24000), leftClicks = 1 },
            watch = (t,canvas,f) => Interlocked.Increment(ref frames)
        };
        bool Wait(Func<bool> ok) => SpinWait.SpinUntil(ok,10000);
        try
        {
            overlay.Start();
            Check("desktop frames", Wait(() => Volatile.Read(ref frames)>4));
            foreach (var target in new[]{unity,windowed,borderless,exclusive})
            {
                string mode = target == unity ? "Unity Editor" : target == windowed ? "windowed" : target == borderless ? "borderless" : "exclusive";
                Interlocked.Exchange(ref active,target);
                Check(mode+" hidden", Wait(() => overlay.paused && !IsWindowVisible(overlay.layerHandle)));
                int before = Volatile.Read(ref frames);
                Check(mode+" muted", Sounds.Paused);
                Sounds.Play(Act.leftPaw,Animal.bear,.05);
                Thread.Sleep(260);
                Check(mode+" suspended", Sounds.Playing == 0 && before == Volatile.Read(ref frames));
                Interlocked.Exchange(ref active,normal);
                Check(mode+" resumed", Wait(() => !overlay.paused && !Sounds.Paused && Volatile.Read(ref frames)>before+2 && IsWindowVisible(overlay.layerHandle)));
            }
            model.Snooze(5);
            Check("temporary pause",Wait(()=>overlay.paused && Sounds.Paused));
            Interlocked.Exchange(ref active,unity);
            model.Snooze(0);
            Thread.Sleep(260);
            Check("Unity stays paused after timer",overlay.paused && Sounds.Paused);
            Interlocked.Exchange(ref active,normal);
            Check("return to desktop",Wait(()=>!overlay.paused && !Sounds.Paused));
            model.set.autoGame = false;
            Interlocked.Exchange(ref active,borderless);
            int start = Volatile.Read(ref frames);
            Check("switch off",Wait(() => Volatile.Read(ref frames)>start+8 && !overlay.paused));
            model.set.autoGame = true;
            Check("switch on",Wait(() => overlay.paused));
        }
        finally { overlay.Stop(); }
        Check("shutdown cleanup", !Sounds.Paused && overlay.failed == null);
    }
}
