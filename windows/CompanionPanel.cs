using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

sealed partial class Studio
{
    Style previewHero;
    static string T(string ru,string en) => Lang.Now.code=="ru" ? ru : en;
    internal static string ProfileName(int i) => new[]{T("Личный","Personal"), T("Работа","Work"), T("Отдых","Relax"), T("Игры","Games")}[i];
    Button Link(string label,Action action,bool selected=false)
    {
        var b=Pill("",action,false);
        b.Content=label; b.Margin=new Thickness(0,0,4,5);
        b.Background=selected ? Gold : Toy.B(Toy.Tile(model)); b.Foreground=selected ? Ink : Dark;
        AutomationProperties.SetName(b,label);
        return b;
    }
    void Navigation()
    {
        var row=new UniformGrid{Columns=2,Margin=new Thickness(0,0,-4,5)};
        string[] labels={T("Поведение","Behavior"),T("Эффекты","Effects"),T("Пауза","Pause"),T("Профили и файлы","Profiles & files")};
        for(int i=0;i<labels.Length;i++)
        {
            int page=i+3;
            row.Children.Add(Link(labels[i],()=>OpenMixer(page),mixer==page));
        }
        side.Children.Add(row);
    }
    void CompanionPage()
    {
        var c=model.set;
        side.Children.Add(Link(T("← Настройки курсора","← Cursor settings"),()=>OpenMixer(0)));
        Navigation();
        void Toggle(string name,Func<bool> get,Action<bool> put) =>
            Check(name,get,v=>{ put(v); model.SaveSoon(); });
        void Scale(string name,double lo,double hi,Func<double> get,Action<double> put) =>
            Slide(name,"opacity",lo,hi,s=>get(),v=>{put(v);model.SaveSoon();});
        void Choices(string[] labels,int active,Action<int> change)
        {
            var grid=new UniformGrid{Columns=labels.Length,Margin=new Thickness(0,0,-4,6)};
            for(int i=0;i<labels.Length;i++)
            {
                int n=i;
                grid.Children.Add(Link(labels[i],()=>{change(n);model.SaveSoon();OpenMixer(mixer);},n==active));
            }
            side.Children.Add(grid);
        }
        if(mixer==3)
        {
            Toggle(T("Режим наблюдателя","Observer mode"),()=>c.observer,v=>c.observer=v);
            Toggle(T("Прогулки и игры у окон","Desktop adventures"),()=>c.desktopLife,v=>c.desktopLife=v);
            Toggle(T("Бледнеть над текстом и ссылками","Fade over text and links"),()=>c.smartFade,v=>c.smartFade=v);
            Toggle(T("Режим концентрации","Focus mode"),()=>c.focus,v=>c.focus=v);
            Toggle(T("Новый облик каждый день","A new style each day"),()=>c.daily,v=>{c.daily=v;if(v)model.Daily(DateTime.Today);});
            Scale(T("Скорость следования","Follow speed"),.4,2,()=>c.followSpeed,v=>c.followSpeed=v);
            Head(T("Лимит FPS","Frame rate limit"));
            int[] rates={30,60,120,0};
            Choices(new[]{"30","60","120",T("Экран","Display")},Array.IndexOf(rates,c.fps),i=>c.fps=rates[i]);
            Note(T("Наблюдатель сидит у панели задач и следит за мышью. Прогулки начинаются во время простоя. Режим концентрации скрывает питомца при частых нажатиях и возвращает после паузы.","The observer watches from the taskbar. Adventures start during idle time. Focus mode hides your companion during rapid input until you take a break."));
        }
        if(mixer==4)
        {
            var heroes=global::Style.Builtins.Where(x=>x.hero!=Power.none).ToArray();
            previewHero ??= model.Current.hero!=Power.none ? model.Current : heroes[0];
            var drop=new ComboBox{ItemsSource=heroes.Select(x=>x.Title+" · "+L("power."+x.hero)).ToArray(),Height=28,
                SelectedIndex=Array.FindIndex(heroes,x=>x.hero==previewHero.hero)};
            drop.SelectionChanged+=(o,e)=>{if(drop.SelectedIndex>=0){previewHero=heroes[drop.SelectedIndex];powers.Clear();Fill();Play(Act.bothPaws);}};
            Row(T("Предпросмотр без смены облика","Preview without changing your style"),drop);
            var actions=new UniformGrid{Columns=2};
            actions.Children.Add(Link(T("Показать бег","Preview run"),()=>Play(Act.run)));
            actions.Children.Add(Link(T("Показать клик","Preview click"),()=>Play(Act.bothPaws)));
            side.Children.Add(actions);
            Scale(T("Интенсивность героя","Hero intensity"),0,1,()=>c.Strength(previewHero.hero),v=>{c.Strength(previewHero.hero,v);Play(Act.bothPaws);});
            Toggle(T("След при движении","Movement trails"),()=>c.trails,v=>{c.trails=v;powers.Clear();Play(Act.run);});
            Scale(T("Размер эффектов","Effect size"),.4,2,()=>c.effectSize,v=>{c.effectSize=v;Play(Act.bothPaws);});
            Scale(T("Непрозрачность эффектов","Effect opacity"),0,1,()=>c.effectOpacity,v=>{c.effectOpacity=v;Play(Act.bothPaws);});
            Play(Act.run);
        }
        if(mixer==5)
        {
            Toggle(L("cursor.game"),()=>c.autoGame,v=>c.autoGame=v);
            Head(T("Быстрая пауза · Ctrl + Alt + Shift + P","Quick pause · Ctrl + Alt + Shift + P"));
            int[] times={5,15,30};
            Choices(times.Select(n=>n+T(" мин"," min")).ToArray(),Array.IndexOf(times,c.pauseMinutes),i=>c.pauseMinutes=times[i]);
            var pause=Link("",()=>{model.Snooze(model.Snoozing ? 0 : c.pauseMinutes);OpenMixer(5);},true);
            void UpdatePause()
            {
                string text=model.Snoozing ? T("Возобновить","Resume") : T("Поставить на паузу","Pause now");
                pause.Content=text; AutomationProperties.SetName(pause,text);
            }
            UpdatePause();
            var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(1) };
            timer.Tick+=(o,e)=>UpdatePause();
            pause.Loaded+=(o,e)=>timer.Start(); pause.Unloaded+=(o,e)=>timer.Stop();
            side.Children.Add(pause);
            Head(T("Скрывать в приложениях","Hide in these apps"));
            Note(T("Выберите EXE. Правило действует для всех окон с таким именем процесса, даже при выключенной паузе в играх.","Choose an EXE. Matching process names pause the companion even when game pause is off."));
            side.Children.Add(Link(T("+ Добавить приложение","+ Add application"),()=>{
                var d=new Microsoft.Win32.OpenFileDialog{Filter="Windows (*.exe)|*.exe",Multiselect=true};
                if(d.ShowDialog(this)!=true)return;
                c.exclusions=c.exclusions.Concat(d.FileNames.Select(Path.GetFileName)).Where(x=>!string.IsNullOrEmpty(x)&&!string.Equals(x,"Cat Cursor.exe",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                model.SaveSoon();OpenMixer(5);
            }));
            foreach(var file in c.exclusions)
                side.Children.Add(Link("×   "+file,()=>{c.exclusions=c.exclusions.Where(x=>x!=file).ToArray();model.SaveSoon();OpenMixer(5);}));
        }
        if(mixer==6)
        {
            var profiles=new UniformGrid{Columns=2};
            for(int i=0;i<4;i++){int n=i; profiles.Children.Add(Link(ProfileName(n),()=>model.Profile(n),n==c.profile));}
            side.Children.Add(profiles);
            Note(T("Изменения запоминаются в текущем профиле. Язык, исключения и обновления общие.","Changes stay with this profile. Language, excluded apps and updates are shared."));
            Head(T("Облик","Style"));
            var files=new UniformGrid{Columns=2};
            files.Children.Add(Link(T("Импорт","Import"),()=>Extras.Import(this,model)));
            files.Children.Add(Link(T("Экспорт","Export"),()=>Extras.Export(this,model)));
            side.Children.Add(files);
            Head(T("Обновления · Windows 1.4.0-win.3","Updates · Windows 1.4.0-win.3"));
            Toggle(T("Проверять при запуске","Check at startup"),()=>c.autoUpdate,v=>c.autoUpdate=v);
            side.Children.Add(Link(T("Проверить обновления","Check for updates"),()=>Extras.Update(this,model)));
            Note(T("Источник — Keshbel/cat-cursor на GitHub. Архив скачивается по запросу. Установка вручную.","Updates come from Keshbel/cat-cursor on GitHub. Download on request and install manually."));
        }
    }

    internal void CaptureCompanion(string dir)
    {
        for(int i=0;i<=6;i++)
        {
            if(i==1||i==2)continue;
            OpenMixer(i);UpdateLayout();
            var pump=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
            timer.Tick+=(o,e)=>{timer.Stop();pump.Continue=false;};
            timer.Start();Dispatcher.PushFrame(pump);
            Snap(Path.Combine(dir,"panel-"+i+".png"));
        }
    }
}
