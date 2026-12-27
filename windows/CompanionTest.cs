using System;
using System.IO;
using System.Linq;
using System.Windows;

static class CompanionTest
{
    public static void Run(string dir)
    {
        if(Environment.GetEnvironmentVariable("CATCURSOR_DIR")==null)throw new InvalidOperationException();
        Directory.CreateDirectory(dir);
        using var log=new StreamWriter(Path.Combine(dir,"checks.txt")){AutoFlush=true};
        void Check(string test,bool ok){log.WriteLine((ok?"PASS ":"FAIL ")+test);if(!ok)throw new InvalidOperationException(test);}

        ActivityTest.Verify();Check("quiet work, activities, affection and interruption",true);
        PerformanceTest.Verify();Check("renderer and particle budgets",true);
        UtilityTest.Verify();Check("settings tools",true);
        PetDetailsTest.Verify();Check("pet preferences",true);
        Friends.Verify();Check("friends and time",true);
        LooksTest.Verify();Check("looks and colors",true);
        Check("battery cap",RuntimeStats.Cap(0,true)==30 && RuntimeStats.Cap(120,true)==30 && RuntimeStats.Cap(120,false)==120);
        DesktopLife.Verify(); Check("desktop observer, edges, taskbar, click return",true);
        using(var demo=new DesktopLife.Demo())
        {
            var options=new Settings { desktopLife=true, friends=2 };
            var bear=Style.Builtins.First(x=>x.id=="bear");
            for(int i=0;i<228;i++)
            {
                var image=demo.Draw(options,bear,.05);
                if(i==162 || i==183 || i==203 || i==219)
                {
                    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                    using var file=File.Create(Path.Combine(dir,"demo-"+i+".png"));
                    encoder.Save(file);
                }
            }
        }
        Check("desktop preview with two companions",File.Exists(Path.Combine(dir,"demo-219.png")));
        IdleShowcase.Verify(dir);Check("idle routines and gaze",true);
        Extras.Verify();Check("style exchange and update validation",true);
        var m=new Model();m.Speak("ru"); m.Select("santa");
        var c=m.set;c.size=58;c.sounds=false;c.soundVolume=.05;c.hidePointer=false;
        c.SetLevel(Act.roll,Animal.cat,0);
        c.React(Act.fall,false);c.shakeSensitivity=.8;
        c.Strength(Power.fire,.35);m.Profile(1);
        Check("observer work preset",c.observer && !c.sounds);
        c.size=32;c.SetLevel(Act.roll,Animal.cat,.6);c.Strength(Power.fire,1);
        m.Profile(0);
        Check("restore personal", c.size==58 && !c.observer && c.Level(Act.roll,Animal.cat)==0 && c.Strength(Power.fire)==.35);
        m.Save();
        var copy=new Model();
        Check("per-profile reaction preferences", !copy.set.React(Act.fall) && copy.set.shakeSensitivity==.8);
        c.React(Act.fall,true);c.shakeSensitivity=1;
        copy.Profile(1);
        Check("saved work preferences",copy.set.size==32 && copy.set.Level(Act.roll,Animal.cat)==.6);
        m.Snooze(5);Check("temporary pause",m.Snoozing);m.Snooze(0);Check("resume",!m.Snoozing);
        c.daily=true; m.Daily(DateTime.Today);string id=c.selected;m.Daily(DateTime.Today);
        Check("daily style once",id!="santa" && id==c.selected);
        c.daily=false;m.Select("santa");
        var focus=new Attention();c.focus=true;
        for(int i=0;i<20;i++) focus.Step(.05,c,default,true,false,IntPtr.Zero);
        Check("focused",focus.Focused);
        for(int i=0;i<90;i++)focus.Step(.05,c,default,false,false,IntPtr.Zero);
        Check("rest",!focus.Focused);c.focus=false;c.smartFade=true;
        Check("fade controls",focus.Step(.01,c,default,false,true,IntPtr.Zero)<.2);
        var p=new Powers();c.trails=false;
        foreach(var hero in Style.Builtins.Where(x=>x.hero!=Power.none)){
            for(int i=0;i<10;i++)p.Step(.02,hero,new P2(10*i,0),1,Act.run,null,default,options:c);
            Check(hero.id+" no trail",p.Empty);
            p.Step(.02,hero,default,1,Act.leftPaw,Act.leftPaw,default,options:c);
            Check(hero.id+" click",!p.Empty);c.Strength(hero.hero,0);
            p.Step(.02,hero,default,1,Act.leftPaw,Act.leftPaw,default,options:c);
            Check(hero.id+" muted",p.Empty);c.Strength(hero.hero,1);
        }
        c.trails=true;
        var studio=new Studio(m){Left=-26000,Top=-26000,WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false};
        studio.Show();studio.CaptureCompanion(dir);studio.Close();
        Check("preview keeps selected character",m.Current.id=="santa");
        Model.VerifyRules();Check("rules, manual override and restart",true);
    }
}
