using System;

partial class Preferences
{
    public bool keepClear;
    public double shakeSensitivity = 1;
    public int disabledReactions;
    public bool React(Act a) => (disabledReactions & (1 << (int)a)) == 0;
    public void React(Act a, bool enabled)
    {
        int mask = 1 << (int)a;
        disabledReactions = enabled ? disabledReactions & ~mask : disabledReactions | mask;
    }
}

static class FramePacer
{
    public static int Rate(int cap, double idle, bool active)
    {
        if (active || idle < .25) return cap;
        int target = idle < .75 ? 45 : 30;
        return cap == 0 ? target : Math.Min(cap, target);
    }
}
