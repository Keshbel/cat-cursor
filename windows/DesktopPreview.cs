using System;
using System.Drawing;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows;

using D = System.Drawing;
using Image = System.Windows.Controls.Image;

// A self-contained, accelerated demonstration. The virtual windows never
// inspect the live desktop. The same Advance method drives the real overlay.
sealed partial class DesktopLife
{
    internal sealed class Demo : IDisposable
    {
        readonly DesktopLife life = new DesktopLife();
        readonly Follower lead = new Follower();
        readonly Animator[] pals = { new Animator(), new Animator() };
        readonly Settings sample = new Settings();
        readonly Surface sprite = new Surface(240,220);
        readonly Surface sceneImage = new Surface(436,326);
        readonly WriteableBitmap frame = new WriteableBitmap(436,326,96,96,PixelFormats.Pbgra32,null);
        double time;
        public Demo()
        {
            life.scene = new Scene { monitor=(IntPtr)1, active=(IntPtr)2,
                screen=new Native.RECT{r=436,b=326},work=new Native.RECT{r=436,b=300},
                window=new Native.RECT{l=30,t=136,r=180,b=276} };
        }
        public void Dispose() { sprite.Dispose(); sceneImage.Dispose(); }

        public WriteableBitmap Draw(Settings options, Style style, double elapsed)
        {
            sample.observer=true;
            sample.desktopLife=options.desktopLife;
            sample.restSide=options.restSide;
            sample.adventureDelay=5;
            lead.size=.86;
            var mouse=new MouseSample {p=new P2(112,-190)};
            if(time==0 || time>29)
            {
                life.ResetMotion();
                life.last=mouse.p; life.calm=4;
                lead.pos=new P2(sample.restSide==0?355:sample.restSide==1?218:81,-293);
                time=.001;
            }
            for(double d=elapsed*2;d>0;d-=.04)
            {
                double step=Math.Min(.04,d);
                time+=step;
                if(life.calm>=24 && life.calm<25 && life.support!=IntPtr.Zero){
                    life.neighbor=(IntPtr)3;
                    life.landing=new Native.RECT{l=222,t=157,r=362,b=289};
                }
                life.Advance(step,mouse,1,lead,sample);
                lead.anim.idleLife.Mood(options.personality,options.circadian?DateTime.Now.Hour:-1,options.naps,lead.calm,lead.anim.time,0);
                IdleShowcase.Update(lead.anim,style,mouse.p,lead.pos,lead.size,true,sample.desktopLife,step);
            }
            using(var g=Graphics.FromImage(sceneImage.bmp))
            {
                g.Clear(Style.Rgb("CDE1F7"));
                void Box(int x,int y,int width,int h,string rgb)
                {
                    using var b=new D.SolidBrush(Style.Rgb(rgb));
                    g.FillRectangle(b,x,y,width,h);
                }
                void Window(int x,int y,int width,int h)
                {
                    Box(x+2,y+4,width,h,"9BB6D3");Box(x,y,width,h,"FFFCF6");
                    Box(x,y,width,23,"7597C0");Box(x+10,y+10,45,3,"F8F1E8");
                    for(int i=0;i<3;i++)Box(x+13,y+44+13*i,width-42-i*10,5,"CCD9E7");
                }
                Window(30,136,150,140);Window(222,157,140,132);
                Box(0,300,436,26,"F3F7FC");
                for(int i=0;i<3;i++)Box(188+i*24,306,14,14,new[]{"5992D5","E3A34A","59AF9F"}[i]);
                void Pet(Animator a,Style s,double x,double y,double size)
                {
                    Still.Live(sprite,a,s,1);
                    g.DrawImage(sprite.bmp,(float)(x-120*size),(float)(-y-162*size),(float)(240*size),(float)(220*size));
                }
                for(int i=0;i<options.friends;i++)
                {
                    var pal=pals[i];
                    double x=Friends.Position(i,options.friends,0,436,.56,sample.restSide==0?355:sample.restSide==1?218:81,time%22,out float wave,out float speed);
                    pal.heading=lead.pos.x>x?-.67f:-2.47f;
                    pal.play(Math.Abs(speed)>10?Act.walk:Act.sit);
                    pal.idleLife.Mood(options.personality,-1,false,0,pal.time,wave);
                    pal.step((float)elapsed);
                    Pet(pal,Friends.Look(i,style,options),x,-296,.56);
                }
                if(options.petBed) PetHome.Draw(g,sample.restSide==0?355:sample.restSide==1?218:81,300,.86f);
                Pet(lead.anim,style,lead.pos.x,lead.pos.y,lead.size);
            }
            Native.GdiFlush();
            frame.WritePixels(new Int32Rect(0,0,436,326),sceneImage.bits,436*326*4,436*4);
            return frame;
        }
    }
}

sealed partial class Studio
{
    readonly Image desktopSample = new Image { Width=436,Height=326,Visibility=Visibility.Collapsed };
    DesktopLife.Demo sampleLife;
    void StopSample()
    {
        sampleLife?.Dispose();
        sampleLife=null;
        desktopSample.Source=null;
        desktopSample.Visibility=Visibility.Collapsed;
    }
    void SampleButton()
    {
        side.Children.Add(Link(sampleLife==null ? T("Показать рабочий стол ×2","Preview desktop ×2") : T("Вернуть крупный план","Close desktop preview"),()=>{
            if(sampleLife!=null)StopSample();
            else { sampleLife=new DesktopLife.Demo();desktopSample.Visibility=Visibility.Visible; }
            OpenMixer(mixer);
        }));
    }
}
