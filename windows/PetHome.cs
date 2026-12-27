using System;
using System.Drawing;
using System.Drawing.Drawing2D;

sealed class PetHome : IDisposable
{
    Layer layer;
    (int x,int y,int w,int h,string name,bool bed,bool hello,int alpha) last;
    public void Dispose(){layer?.Dispose();layer=null;}
    public static void Draw(Graphics g,float x,float bottom,float size)
    {
        var state=g.Save();
        g.TranslateTransform(x,bottom);
        g.ScaleTransform(size,size);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var trim=new Pen(Style.Rgb("704139"),2);
        using var cushion=new LinearGradientBrush(new Rectangle(-49,-19,98,20),Style.Rgb("FFD899"),Style.Rgb("DA7055"),90f);
        g.FillEllipse(cushion,-48,-18,96,17);
        g.DrawEllipse(trim,-48,-18,96,17);
        g.FillEllipse(Brushes.PapayaWhip,-39,-16,78,10);
        g.Restore(state);
    }
    public void Show(double anchor,Native.RECT rect,double size,double scale,string name,bool bed,bool hello,double alpha)
    {
        int w=Math.Max((int)Math.Ceiling(104*size*scale),(int)Math.Ceiling(150*scale));
        int h=(int)Math.Ceiling((115*size+25)*scale);
        int x=Math.Max(rect.l,Math.Min(rect.r-w,(int)Math.Round(anchor*scale-w*.5)));
        int y=rect.b-h;
        var key=(x,y,w,h,name,bed,hello,(int)Math.Round(alpha*255));
        if(layer!=null && last==key)return;
        bool fresh=layer==null;
        layer??=new Layer(false);
        var c=layer.Canvas(w,h);
        if(fresh || last.w!=w || last.h!=h || last.name!=name || last.bed!=bed || last.hello!=hello || last.x!=x)
        {
            c.Clear();
            using var g=Graphics.FromImage(c.bmp);
            if(bed)Draw(g,(float)(anchor*scale-x),h,(float)(size*scale));
            if(hello || name.Length>0)
            {
                string text=hello ? "♥ "+name : name;
                using var font=new Font("Segoe UI", (float)(12*scale),FontStyle.Bold,GraphicsUnit.Pixel);
                using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
                float width=Math.Min(w,g.MeasureString(text,font).Width+(float)(12*scale));
                var label=new RectangleF((w-width)/2,0,width,(float)(21*scale));
                using var bg=new SolidBrush(Color.FromArgb(190,44,32,35));
                g.FillRectangle(bg,label);
                g.DrawString(text,font,hello ? Brushes.PeachPuff : Brushes.White,label,format);
            }
        }
        layer.Present(x,y,alpha);
        if(fresh)layer.Show(true);
        last=key;
    }
}

sealed class Welcome
{
    bool armed;
    double next;
    public double remaining;
    public void Reset(){armed=false;remaining=next=0;}
    internal void Observe(uint age)
    {
        if(age>=300000) armed=true;
        else if(armed){armed=false;if(age<2000)remaining=3;}
    }
    public void Step(double dt,bool enabled)
    {
        if(!enabled){Reset();return;}
        remaining=Math.Max(0,remaining-dt);
        if((next-=dt)>0)return;
        next=.5;
        var input=new Native.LASTINPUT {size=8};
        if(Native.GetLastInputInfo(ref input))Observe(unchecked((uint)Environment.TickCount-input.time));
    }
}
