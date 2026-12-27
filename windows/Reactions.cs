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
        // Breathing, tail motion and transitions continue even with a stationary pointer.
        return active || idle < 1.5 || cap == 0 ? cap : Math.Min(cap, 60);
    }
}
