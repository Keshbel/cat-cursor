using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

static class HeroTest
{
    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var heroes = Style.Builtins.Where(x => x.hero != Power.none).ToArray();
        if (heroes.Select(x => x.hero).Distinct().Count() != 6) throw new Exception("Missing power");
        using var bitmap = new Bitmap(1080, 620);
        using var g = Graphics.FromImage(bitmap);
        using var label = new Font("Segoe UI", 16, FontStyle.Bold);
        using var sub = new Font("Segoe UI", 11);
        using var ink = new SolidBrush(Color.FromArgb(179,197,225));
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if (Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null)
            throw new InvalidOperationException("Set CATCURSOR_DIR to an isolated test directory.");
        using var layer = new PowerLayer();
        var model = new Model(); model.set.sounds = false;
        model.set.size = Settings.MinSize;
        model.Save();
        model = new Model();
        if (model.set.size != Settings.MinSize) throw new Exception("Minimum size did not persist");
        var studio = new Studio(model);
        studio.ShowActivated = false; studio.ShowInTaskbar = false;
        studio.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
        studio.Left = -26000; studio.Top = -26000;
        studio.Show(); studio.UpdateLayout();
        studio.VerifyVolume(); studio.UpdateLayout();
        studio.Snap(Path.Combine(dir,"cursor.png"));
        studio.VerifyMixer(dir);
        for (int j = 0; j < heroes.Length; j++)
        {
            var s = heroes[j];
            if (Style.FromJson(s.ToJson()).Key != s.Key) throw new Exception("JSON " + s.id);
            model.Select(s.id); studio.OpenTab(3); studio.UpdateLayout();
            var follower = new Follower { size = model.set.size / 100, pos = new P2(-26000, -26000), cue = Act.leftPaw };
            using (var tiny = Still.Image(s, Act.run, 0.4f, -2.35f, (float)follower.size))
                tiny.Save(Path.Combine(dir, s.id + "-min.png"), ImageFormat.Png);
            layer.Step(0.016, s, follower, 1, 0.76, false);
            if (!layer.Visible) throw new Exception("Missing layer " + s.id);
            layer.Step(0.016, Style.Builtins[8], follower, 1, 0.76, false);
            if (layer.Visible) throw new Exception("Layer stayed visible");
            studio.PreviewRun();
            var pump = new System.Windows.Threading.DispatcherFrame();
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += (o,e) => { timer.Stop(); pump.Continue = false; };
            timer.Start(); System.Windows.Threading.Dispatcher.PushFrame(pump);
            if (j == 3) studio.Snap(Path.Combine(dir,"extras.png"));
            foreach (var cue in new[]{ Act.leftPaw, Act.rightPaw, Act.bothPaws, Act.fall, Act.meow })
            {
                var test = new Powers();
                test.Step(1.0/60,s,default,1,cue,cue,new P2(30,0));
                if (test.Empty || test.Bounds.IsEmpty) throw new Exception(s.id+" "+cue);
                test.Step(1.0/60,Style.Builtins[8],default,1,Act.idle,null,default);
                if (!test.Empty) throw new Exception("Leaked particles");
            }
        }
        studio.Close();
        var effects = heroes.Select(_ => new Powers()).ToArray();
        for (int i = 0; i < 120; i++)
        {
            g.ResetTransform(); g.Clear(Color.FromArgb(22,26,40));
            for (int j = 0; j < heroes.Length; j++)
            {
                var s = heroes[j]; var p = effects[j];
                int x = j%3*360, y = j/3*310;
                var state = g.Save();
                g.SetClip(new Rectangle(x,y,360,310));
                g.TranslateTransform(x,y);
                g.DrawString(s.name,label,Brushes.White,20,16);
                g.DrawString(Lang.L("power."+s.hero),sub,ink,23,48);
                var act = i < 60 ? Act.run : i < 76 ? Act.bothPaws : Act.idle;
                var feet = new P2(i < 60 ? 162 + i*.8 : 210, 87);
                float heading = i < 60 ? -.52f : -.52f - Math.Min(1, (i-60)/16f)*.96f;
                double z = 1.48;
                var paw = PowerLayer.Paw(feet,heading,z);
                p.Step(1.0/30,s,feet,z,act,i==60 ? act : (Act?)null,paw,new P2(i < 60 ? -310 : 0,0));
                if (i == 42 && p.Empty) throw new Exception("No trail "+s.id);
                g.TranslateTransform(0,310); g.ScaleTransform(1,-1);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                p.Draw(g);
                g.Restore(state);
                using var body = Still.Image(s,act,(i<60?i:i-60)/30f,heading,(float)z);
                state = g.Save(); g.SetClip(new Rectangle(x,y,360,310));
                g.DrawImageUnscaled(body,x+(int)(feet.x-120*z),y+310-(int)(feet.y+162*z));
                g.Restore(state);
            }
            bitmap.Save(Path.Combine(dir,i.ToString("D3")+".png"),ImageFormat.Png);
        }
    }
}
