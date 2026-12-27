using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// Only preferences that should follow a profile live here. Application-wide
// options such as updates, language and exclusions stay on Settings.
partial class Preferences
{
    public string selected = "midnight", toy = "yarn";
    public bool discreet, autoGame = true, hidePointer = true, showDot = true, hideTyping = true, naps = true, sounds = true;
    public double size = 72, opacity = 1, soundVolume = .5;
    public volatile Dictionary<string,double> levels = new Dictionary<string,double>();
    public bool observer, desktopLife, smartFade = true, focus, trails = true;
    public int fps = 60;
    public bool reading, interact, circadian, batterySaver = true;
    public int restSide, adventureDelay = 12, friends, personality;
    public double followSpeed = 1, effectSize = 1, effectOpacity = 1;
    public volatile Dictionary<string,double> intensity = new Dictionary<string,double>();

    public double Strength(Power power) => intensity != null && intensity.TryGetValue(power.ToString(),out var value) ? Limit(value,0,1) : 1;
    public void Strength(Power power,double value)
    {
        var next = new Dictionary<string,double>(intensity ?? new Dictionary<string,double>());
        next[power.ToString()] = Limit(value,0,1);
        intensity = next;
    }
    static double Limit(double x,double min,double max) => double.IsNaN(x) ? min : Math.Max(min,Math.Min(max,x));
    public void Normalize()
    {
        NormalizePets();
        NormalizeActivities();
        shakeSensitivity = Limit(shakeSensitivity,.5,2);
        restSide = Math.Max(0, Math.Min(2, restSide));
        adventureDelay = Math.Max(5, Math.Min(120, adventureDelay));
        friends = Math.Max(0, Math.Min(2, friends));
        personality = Math.Max(0, Math.Min(4, personality));
        size = Limit(size,Settings.MinSize,Settings.MaxSize); opacity = Limit(opacity,.3,1);
        soundVolume = Limit(soundVolume,0,1); followSpeed = Limit(followSpeed,.4,2);
        effectSize = Limit(effectSize,.4,2); effectOpacity = Limit(effectOpacity,0,1);
        if (fps != 0 && fps != 30 && fps != 60 && fps != 120) fps = 60;
    }
    public void CopyTo(Preferences target)
    {
        // Both dictionaries are copy-on-write.
        foreach (var f in typeof(Preferences).GetFields()) f.SetValue(target,f.GetValue(this));
        target.Normalize();
    }
}

sealed partial class Model
{
    long resumeAt;
    public bool Snoozing => Interlocked.Read(ref resumeAt) > DateTime.UtcNow.Ticks;
    public void Snooze(int minutes) => Interlocked.Exchange(ref resumeAt,minutes <= 0 ? 0 : DateTime.UtcNow.AddMinutes(minutes).Ticks);
    public void Profile(int index)
    {
        if(index < 0 || index > 3) return;
        set.returnProfile = -1;
        ignoredApp = activeApp;
        SwitchProfile(index);
        SaveSoon();
    }
    void SwitchProfile(int index)
    {
        if (index == set.profile || index < 0 || index > 3) return;
        var profiles = new Dictionary<string,Preferences>(set.profiles ?? new Dictionary<string,Preferences>());
        var saved = new Preferences(); set.CopyTo(saved);
        profiles[set.profile.ToString()] = saved;
        if (!profiles.TryGetValue(index.ToString(),out var p) || p == null)
        {
            p = new Preferences(); saved.CopyTo(p);
            p.hidePointer = false; p.autoGame = true;
            p.observer = index == 1; p.desktopLife = index == 2;
            p.focus = index == 3; p.smartFade = index != 2;
            p.discreet = index != 2; p.fps = index == 2 ? 60 : 30;
            if(index != 2) { p.sounds = false; p.size = Math.Min(40,p.size); p.trails = false; }
        }
        set.profiles = profiles; set.profile = index; p.CopyTo(set);
        if (!All.Any(s=>s.id==set.selected)) set.selected = "midnight";
        Touch();
    }
    public void Daily(DateTime date)
    {
        string day=date.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        if(!set.daily || day==set.lastDay) return;
        var choices=Style.Builtins.Where(s=>s.id!=set.selected).ToArray();
        set.lastDay=day;
        Select(choices[new Random().Next(choices.Length)].id);
    }
}

sealed class Attention
{
    static readonly IntPtr text = Native.LoadCursor(IntPtr.Zero,(IntPtr)32513);
    static readonly IntPtr hand = Native.LoadCursor(IntPtr.Zero,(IntPtr)32649);
    double effort, rest, cooldown;
    public bool Focused {get; private set;}
    public double Step(double dt,Settings s,MouseSample m,bool typed,bool menu,IntPtr cursor)
    {
        bool input = typed || m.left || m.right || m.other || m.leftClicks+m.rightClicks+m.otherClicks>0 || m.scroll!=0;
        if (!s.focus) { effort=rest=0; Focused=false; }
        else
        {
            rest = input ? 0 : rest+dt;
            if(input) effort = Math.Min(15,effort + (typed || m.leftClicks+m.rightClicks>0 ? .8 : dt*1.6));
            else effort=Math.Max(0,effort-dt*.42);
            if(effort>=7) Focused=true;
            if(rest>=4){Focused=false;effort=0;}
        }
        cooldown = menu || cursor!=IntPtr.Zero && (cursor==text || cursor==hand) ? .22 : Math.Max(0,cooldown-dt);
        return Focused ? 0 : s.smartFade && cooldown>0 ? .12 : 1;
    }
}
