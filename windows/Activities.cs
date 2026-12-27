using System;

partial class Preferences
{
    public bool quietWork = true, livelyEyes = true, holdLedge = true, rememberPet = true;
    // Index 0 is the window peek. 1..3 match the three idle poses.
    public volatile double[] activityChance = { .45, .16, .3, .12 };
    public volatile int[] activityDelay = { 60, 30, 30, 60 };
    public volatile int[] strokes = new int[6];

    internal void NormalizeActivities()
    {
        if(activityChance?.Length!=4) activityChance=new[]{.45,.16,.3,.12};
        if(activityDelay?.Length!=4) activityDelay=new[]{60,30,30,60};
        if(strokes?.Length!=6) strokes=new int[6];
        var odds=(double[])activityChance.Clone();
        var delay=(int[])activityDelay.Clone();
        var counts=(int[])strokes.Clone();
        for(int i=0;i<4;i++)
        {
            odds[i]=Limit(odds[i],0,1);
            if(delay[i]!=15 && delay[i]!=30 && delay[i]!=60 && delay[i]!=120) delay[i]=60;
        }
        for(int i=0;i<counts.Length;i++) counts[i]=Math.Max(0,Math.Min(12,counts[i]));
        activityChance=odds;activityDelay=delay;strokes=counts;
    }
    internal bool Stroke(Animal species)
    {
        int i=(int)species;
        if(!rememberPet || (uint)i>=strokes.Length || strokes[i]>=12) return false;
        var copy=(int[])strokes.Clone(); copy[i]++; strokes=copy; return true;
    }
}

sealed class WorkSpace
{
    double held, delay, clickAge=10, scrollAge=10;
    int clicks;
    internal bool Step(double dt,Preferences s,MouseSample m)
    {
        clickAge+=dt;scrollAge+=dt;
        if(clickAge>.85) clicks=0;
        int presses=m.leftClicks+m.rightClicks+m.otherClicks;
        if(presses>0){clicks+=presses;clickAge=0;}
        held=m.left || m.right ? held+dt : 0;
        bool scroll=m.scroll!=0 && scrollAge<.32;
        if(m.scroll!=0) scrollAge=0;
        if(!s.quietWork || s.observer || s.hidePointer || s.keepClear)
        {
            delay=0;clicks=0;return false;
        }
        if (presses>0 && clicks<3) delay=0;
        if (held>.19 || (presses>0 && clicks>=3) || scroll || m.typed) delay=1.2;
        else delay=Math.Max(0,delay-dt);
        return delay>0;
    }
}

sealed class IdleDirector
{
    readonly Random dice;
    readonly double[] due=new double[4];
    static readonly double[] length={3,1.3,2.4,2.9,2.1};
    internal static float Duration(int kind) => (float)length[kind];
    double elapsed, quiet, gap, phase, tripLast=-1, away;
    P2? last;
    bool peek, pending;
    int kind, first=1, extraStrokes;
    internal void Petted(int count,bool increased=true)
    {
        if(increased) extraStrokes=0;
        else count=++extraStrokes;
        if(count>0 && count%3==0) pending=true;
    }
    internal int Kind => kind;
    internal bool Peek => peek;
    internal IdleDirector(int? seed=null) { dice=seed.HasValue ? new Random(seed.Value) : new Random(); }

    internal void Step(double dt,MouseSample m,Preferences s,Follower f,Animal species,bool busy,uint idleMs)
    {
        var life=f.anim.idleLife;
        life.LivelyGaze=s.livelyEyes;
        life.SpeciesRoutine=species!=Animal.fox || s.activityChance[3]>0;
        elapsed+=dt;
        bool input=!last.HasValue || m.left || m.right || m.other || m.typed || m.scroll!=0 ||
            m.leftClicks+m.rightClicks+m.otherClicks>0 || M.hypot(m.p.x-last.Value.x,m.p.y-last.Value.y)>.5;
        last=m.p;
        quiet=input || busy ? 0 : quiet+dt;
        if(!s.rememberPet) {away=0;pending=false;}
        else if(idleMs>=300000) {away=idleMs;pending=false;}
        else if(away>0 && idleMs<2000) {pending=true;away=0;}
        double trip=f.calm-s.adventureDelay;
        if(trip<9 || trip>=12 || !s.desktopLife || quiet<3 || s.activityChance[0]<=0) peek=false;
        else if(tripLast<9 && elapsed>=due[0])
        {
            peek=dice.NextDouble()<s.activityChance[0];
            due[0]=elapsed+s.activityDelay[0];
        }
        tripLast=trip;

        bool resting=f.anim.act==Act.idle || f.anim.act==Act.sit;
        bool outing=s.desktopLife && trip>=-3 && trip<22;
        bool allowed=resting && !peek && !outing && quiet>=3 && species!=Animal.picture;
        if(kind>0 && (!allowed || (kind==4 ? !s.rememberPet : s.activityChance[kind]<=0) || (phase+=dt/length[kind])>=1))
        {
            kind=0;phase=0;gap=elapsed+7;
        }
        if(kind==0 && allowed && !life.Special && elapsed>=gap)
        {
            if(pending) {kind=4;pending=false;}
            else if(quiet>=7)
            {
                for(int n=0;n<3;n++)
                {
                    int i=(first-1+n)%3+1;
                    if(elapsed<due[i]) continue;
                    due[i]=elapsed+s.activityDelay[i];
                    if(dice.NextDouble()<s.activityChance[i]) {kind=i;first=i%3+1;break;}
                }
            }
        }
        int index=(int)species;
        float warmth=s.rememberPet && (uint)index<s.strokes.Length ? s.strokes[index]/12f : 0;
        life.Flourish(kind,(float)phase,warmth);
    }
}
