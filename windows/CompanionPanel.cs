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
        string[] labels={T("Поведение","Behavior"),T("Эффекты","Effects"),T("Пауза","Pause"),T("Профили и файлы","Profiles & files"),T("Питомцы","Pets"),T("Нагрузка","Performance")};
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
        if(mixer==3 || mixer==7) SampleButton();
        if(mixer==3)
        {
            Toggle(T("Режим наблюдателя","Observer mode"),()=>c.observer,v=>c.observer=v);
            Toggle(T("Прогулки и игры у окон","Desktop adventures"),()=>c.desktopLife,v=>c.desktopLife=v);
            Toggle(T("Режим чтения","Reading mode"),()=>c.reading,v=>c.reading=v);
            Note(T("При наборе и выделении текста питомец отходит к панели задач.","Move aside while typing or dragging a selection."));
            Head(T("Место отдыха","Rest position"));
            Choices(new[]{T("Справа","Right"),T("Центр","Center"),T("Слева","Left")},c.restSide,i=>c.restSide=i);
            Head(T("До прогулки","Start exploring after"));
            int[] delays={5,12,30,60,120};
            Choices(delays.Select(v=>v+T(" с"," s")).ToArray(),Array.IndexOf(delays,c.adventureDelay),i=>c.adventureDelay=delays[i]);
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
            Head(T("Автопереключение","Automatic profiles"));
            Note(T("Выберите профиль ниже и назначьте ему приложение. При выходе вернётся прежний профиль. Пауза имеет приоритет.","Choose a profile below and assign an app. Leaving the app restores your previous profile. Pause has priority."));
            var picker=new ComboBox{ItemsSource=Enumerable.Range(0,4).Select(ProfileName).ToArray(),SelectedIndex=c.profile,Height=28,Margin=new Thickness(0,0,4,6)};
            side.Children.Add(picker);
            side.Children.Add(Link(T("+ Приложение","+ Application"),()=>{
                var d=new Microsoft.Win32.OpenFileDialog{Filter="Windows (*.exe)|*.exe",Multiselect=true};
                if(d.ShowDialog(this)!=true)return;
                foreach(string file in d.FileNames.Select(Path.GetFileName))
                    if(!file.Equals("Cat Cursor.exe",StringComparison.OrdinalIgnoreCase))model.Rule(file,picker.SelectedIndex);
                OpenMixer(6);
            }));
            side.Children.Add(Link(T("+ Рабочий стол","+ Desktop"),()=>{model.Rule(Model.DesktopKey,picker.SelectedIndex);OpenMixer(6);}));
            foreach(var pair in c.appProfiles){
                string title=pair.Key==Model.DesktopKey?T("Рабочий стол","Desktop"):pair.Key;
                var remove=Link("×  "+title+" → "+ProfileName(pair.Value),()=>{model.Rule(pair.Key,-1);OpenMixer(6);});
                remove.ToolTip=T("Удалить правило для ","Remove rule for ")+title;
                side.Children.Add(remove);
            }
            Head(T("Облик","Style"));
            var files=new UniformGrid{Columns=2};
            files.Children.Add(Link(T("Импорт","Import"),()=>Extras.Import(this,model)));
            files.Children.Add(Link(T("Экспорт","Export"),()=>Extras.Export(this,model)));
            side.Children.Add(files);
            Head(T("Обновления · ","Updates · ")+Extras.Current);
            Toggle(T("Проверять при запуске","Check at startup"),()=>c.autoUpdate,v=>c.autoUpdate=v);
            side.Children.Add(Link(T("Проверить обновления","Check for updates"),()=>Extras.Update(this,model)));
            Note(T("Источник — Keshbel/cat-cursor на GitHub. Архив скачивается по запросу. Установка вручную.","Updates come from Keshbel/cat-cursor on GitHub. Download on request and install manually."));
        }
        if(mixer==7)
        {
            Toggle(T("Общение с питомцем","Interact with pet"),()=>c.interact,v=>c.interact=v);
            Note(T("Наведите мышь на питомца и зажмите левые Ctrl + Alt без клика. Подержите полсекунды, чтобы погладить, подождите секунду, чтобы покормить, или двигайте мышью, чтобы перенести.","Hover and hold left Ctrl + left Alt without clicking. Hold half a second to pet, wait a second to feed or move to carry."));
            Head(T("Характер","Personality"));
            var moods=new ComboBox{ItemsSource=new[]{T("Обычный","Default"),T("Ленивый","Lazy"),T("Любопытный","Curious"),T("Игривый","Playful"),T("Спокойный","Calm")},Height=28,SelectedIndex=c.personality,Margin=new Thickness(0,0,4,8)};
            moods.SelectionChanged+=(o,e)=>{if(moods.SelectedIndex>=0){c.personality=moods.SelectedIndex;model.SaveSoon();}};
            side.Children.Add(moods);
            Toggle(T("Учитывать время суток","Time of day"),()=>c.circadian,v=>c.circadian=v);
            Head(T("Друзья у панели задач","Taskbar friends"));
            Choices(new[]{T("Без друзей","None"),"+1","+2"},c.friends,i=>c.friends=i);
            Note(T("Друзья наблюдают друг за другом и играют вместе. Дополнительные питомцы увеличивают нагрузку.","Friends watch each other and play together. Extra pets use more resources."));
        }
        if(mixer==8)
        {
            Toggle(T("Экономия заряда","Battery saver"),()=>c.batterySaver,v=>c.batterySaver=v);
            Note(T("При работе от батареи — до 30 кадров в секунду. В покое питомец обновляется реже.","Limit rendering to 30 FPS on battery. Idle pets redraw less often."));
            Head(T("Основной процесс","Main process"));
            var stats=Note(T("Измеряем…","Measuring…"));
            stats.FontSize=15;stats.LineHeight=24;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            RuntimeStats meter=null;
            timer.Tick+=(o,e)=>{if(IsActive && meter!=null)stats.Text=meter.Sample();};
            stats.Loaded+=(o,e)=>{meter=new RuntimeStats();timer.Start();};
            stats.Unloaded+=(o,e)=>{timer.Stop();meter=null;};
            Note(T("FPS показывает отрисовку основного питомца. GPU — самый загруженный движок процесса. Прочерк означает, что счётчик недоступен. Статистика остаётся на компьютере.","FPS measures the main pet. GPU shows the busiest engine of this process. A dash means no counter is available. Measurements stay on this PC."));
        }
    }

    internal void CaptureCompanion(string dir)
    {
        for(int i=0;i<=8;i++)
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
