using System;

static class ActivityTest
{
    internal static void Verify()
    {
        void Check(bool ok,string label) { if(!ok) throw new InvalidOperationException(label); }
        var c=new Settings {hidePointer=false, desktopLife=true, adventureDelay=30, toy="none"};
        var work=new WorkSpace();
        var click=new MouseSample {leftClicks=1, p=new P2(500,500)};
        Check(!work.Step(.02,c,click) && !work.Step(.12,c,click),"single and double click");
        Check(work.Step(.12,c,click),"frequent clicks");
        for(int i=0;i<70;i++)work.Step(.02,c,default);
        Check(!work.Step(.02,c,default),"work mode release");
        var scroll=new MouseSample{scroll=1};
        Check(!work.Step(.02,c,scroll) && work.Step(.02,c,scroll),"repeated wheel");
        c.quietWork=false;
        Check(!work.Step(.02,c,click),"optional work mode");
        c.quietWork=true;
        var f=new Follower {size=.76,reactions=c};
        f.jump(click.p);
        var drag=new MouseSample{left=true,p=click.p};
        for(int i=0;i<60;i++)
        {
            f.working=work.Step(1d/60,c,drag);
            f.step(1d/60,drag);
        }
        Check(f.working && M.hypot(f.pos.x-500,f.pos.y-500)<28,"stay close during selection");
        f.step(1d/60,click);
        Check(f.tapPoint?.x==500,"tap during quiet work");
        var motion=new MouseSample {p=click.p};
        for(int i=0;i<36;i++)
        {
            motion.p.x+=16;
            f.step(1d/60,motion);
            Check(M.hypot(f.pos.x-motion.p.x,f.pos.y-motion.p.y)<56,"follow after click");
        }
        for(int i=0;i<120;i++) f.working=work.Step(1d/60,c,default);
        f.step(1d/60,click);
        Check(f.tapPoint?.x==500,"tap returns");
        for(int i=0;i<18;i++) c.Stroke(Animal.cat);
        var copy=SettingsFile.Read(SettingsFile.Write(c),new Settings());
        Check(copy.strokes[0]==12 && copy.strokes[(int)Animal.bear]==0,"saved stroke count");
        copy.rememberPet=false;
        Check(!copy.Stroke(Animal.bear),"disabled memory");
        for(int action=0;action<=4;action++)
        {
            var d=new IdleDirector(42);
            f=new Follower();f.anim.play(Act.sit);
            c.activityChance=new double[4];
            if(action<4)c.activityChance[action]=1;
            for(int i=0;i<900;i++)
            {
                f.calm=action==0 ? 32+i*.01 : i*.01;
                d.Step(.01,default,c,f,Animal.cat,false,(uint)(action==4 && i<50?310000:0));
                if(d.Peek || d.Kind>0) break;
            }
            Check(action==0 ? d.Peek : d.Kind==action,"start activity "+action);
            d.Step(.01,click,c,f,Animal.cat,false,0);
            Check(!d.Peek && d.Kind==0,"cancel on click "+action);
        }
        var idle=new IdleDirector(2);
        for(int i=0;i<2000;i++)
        {
            idle.Step(.02,default,c,f,Animal.cat,false,0);
            Check(idle.Kind==0,"zero odds");
        }
        idle.Petted(3);
        idle.Step(.02,default,c,f,Animal.cat,false,0);
        Check(idle.Kind==4,"affectionate response");
        var repeat=new IdleDirector(3);
        c.activityDelay=new[]{15,15,15,15};
        c.activityChance=new[]{0d,1d,1d,1d};
        int previous=0, seen=0;
        var last=new int[4];
        for(int i=0;i<3500;i++)
        {
            repeat.Step(.02,default,c,f,Animal.cat,false,0);
            int k=repeat.Kind;
            if(k!=0 && k!=previous)
            {
                Check(last[k]==0 || i-last[k]>=750,"activity spacing");
                last[k]=i; seen|=1<<k;
            }
            previous=k;
        }
        Check(seen==14,"fair activity rotation");
        c.activityChance=null;c.activityDelay=new int[0];c.strokes=new[]{-5};
        c.Normalize();
        Check(c.strokes.Length==6 && c.activityChance.Length==4 && c.activityDelay.Length==4,"normalize activities");
    }
}
