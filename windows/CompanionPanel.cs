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
        string[] labels={T("Поведение","Behavior"),T("Эффекты","Effects"),T("Пауза","Pause"),T("Профили и файлы","Profiles & files"),T("Питомцы","Pets"),T("Нагрузка","Performance"),
            T("Инструменты","Tools"),T("Мой питомец","My pet"),T("Реакции","Reactions"),T("Активности","Activities")};
        if (mixer >= 3)
        {
            var pages = new ComboBox { ItemsSource=labels, SelectedIndex=mixer-3, FontSize=16, Padding=new Thickness(7), Margin=new Thickness(0,0,4,10) };
            AutomationProperties.SetName(pages,T("Раздел настроек","Settings section"));
            pages.SelectionChanged+=(o,e)=>{if(pages.SelectedIndex>=0 && pages.SelectedIndex+3!=mixer)OpenMixer(pages.SelectedIndex+3);};
            side.Children.Add(pages);
            return;
        }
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
                grid.Children.Add(Link(labels[i],()=>{
                    double offset=panel.VerticalOffset;
                    change(n);model.SaveSoon();OpenMixer(mixer);
                    if(mixer==12)panel.ScrollToVerticalOffset(offset);
                },n==active));
            }
            side.Children.Add(grid);
        }
        if(mixer==12)
        {
            Toggle(T("Приглушать при работе","Fade and mute while working"),()=>c.quietWork,v=>c.quietWork=v);
            Note(T("При наборе текста, перетаскивании, частых кликах и прокрутке питомец остаётся рядом, становится прозрачнее и затихает. Работает с видимой стрелкой.","While typing, dragging, clicking repeatedly or scrolling, your pet stays close, fades and goes quiet. Requires a visible pointer."));
            Toggle(T("Живой взгляд","Independent gaze"),()=>c.livelyEyes,v=>c.livelyEyes=v);
            Toggle(T("Держаться за окно","Grip moving windows"),()=>c.holdLedge,v=>c.holdLedge=v);
            Toggle(T("Запоминать поглаживания","Remember petting"),()=>c.rememberPet,v=>c.rememberPet=v);
            Note(T("После трёх поглаживаний или пяти минут отсутствия питомец помашет лапой в паузу. Для каждого вида хранится счётчик до 12.","Your pet waves during a quiet moment after three strokes or five minutes away. Each species has a counter capped at 12."));
            void Demo(int kind) { Play(Act.idle); activityDemo=kind; activityPhase=0; }
            side.Children.Add(Link(T("Показать приветствие","Preview greeting"),()=>Demo(4)));
            Head(T("В свободное время","During idle time"));
            Note(T("Шанс при каждой попытке. 0% выключает действие. Интервал задаёт минимальное время до новой попытки.","Chance per attempt. Set to 0% to disable. The interval is the minimum time between attempts."));
            void Activity(int i,string ru,string en)
            {
                Head(T(ru,en));
                if(i==0) Note(T("Во время прогулки у края подходящего окна.","During an outing at a suitable window edge."));
                else side.Children.Add(Link(T("Показать","Preview"),()=>Demo(i)));
                Scale(T("Вероятность","Chance"),0,1,()=>c.activityChance[i],v=>{
                    var a=(double[])c.activityChance.Clone(); a[i]=v; c.activityChance=a;
                });
                int[] seconds={15,30,60,120};
                Choices(seconds.Select(t=>t+T(" с"," s")).ToArray(),Array.IndexOf(seconds,c.activityDelay[i]),j=>{
                    var a=(int[])c.activityDelay.Clone(); a[i]=seconds[j]; c.activityDelay=a;
                });
            }
            Activity(1,"Чихание","Sneeze");
            Activity(2,"Зевок","Yawn");
            Activity(3,"Погоня за хвостом","Chase tail");
            Activity(0,"Выглядывать из-за окна","Peek around windows");
        }
        if(mixer==9) UtilityPage();
        if(mixer==10) PetDetails();
        if(mixer==11)
        {
            Toggle(T("Держаться в стороне","Keep clear of pointer"),()=>c.keepClear,v=>c.keepClear=v);
            Note(T("Стрелка остаётся видимой. Питомец идёт сбоку и ставит лапку рядом с местом клика.","Keeps the arrow visible. Your pet walks alongside it and taps next to the click."));
            Scale(T("Чувствительность к тряске","Shake sensitivity"),.5,2,()=>c.shakeSensitivity,v=>c.shakeSensitivity=v);
            void Reaction(Act a,string ru,string en) => Toggle(T(ru,en),()=>c.React(a),v=>c.React(a,v));
            Reaction(Act.fall,"Кружение при тряске","Spin on hard shake");
            Reaction(Act.purr,"Мурлыканье","Purr on gentle shake");
            Reaction(Act.roll,"Кувырки при прокрутке","Roll on scroll");
            Head(T("Кнопки мыши","Mouse buttons"));
            Reaction(Act.leftPaw,"Левая кнопка","Left click");
            Reaction(Act.rightPaw,"Правая кнопка","Right click");
            Reaction(Act.bothPaws,"Средняя кнопка","Middle click");
            Reaction(Act.drag,"Перетаскивание","Dragging");
            Head(T("Другие реакции","Other reactions"));
            Reaction(Act.meow,"Смена громкости","Volume changes");
            Reaction(Act.loading,"Курсор ожидания","Busy cursor");
            Reaction(Act.stretch,"Потягивание","Stretch");
            Reaction(Act.play,"Игра в покое","Idle play");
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
            Note(T("В развёрнутых рабочих окнах питомец остаётся рядом. В полноэкранном режиме и развёрнутых видеоплеерах он скрывается.","Your pet stays in maximized work windows and hides in fullscreen mode and maximized video players."));
            Head(T("Быстрая пауза","Quick pause")+(string.IsNullOrEmpty(c.pauseKey) ? "" : " · "+c.pauseKey));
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
            if(c.offline){ Note(T("Автономный режим. Измените его в разделе инструментов.","Offline mode. Change this in Tools.")); return; }
            Toggle(T("Проверять при запуске","Check at startup"),()=>c.autoUpdate,v=>c.autoUpdate=v);
            side.Children.Add(Link(T("Проверить обновления","Check for updates"),()=>Extras.Update(this,model)));
            Note(T("Источник — Keshbel/cat-cursor на GitHub. Архив скачивается по запросу. Установка вручную.","Updates come from Keshbel/cat-cursor on GitHub. Download on request and install manually."));
        }
        if(mixer==7)
        {
            side.Children.Add(Link(T("Мой питомец","My pet"),()=>OpenMixer(10)));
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
            Note(T("При работе от батареи — до 30 кадров в секунду. В покое — до 60 кадров в секунду при заданном лимите.","Limit rendering to 30 FPS on battery. Idle rendering caps at 60 FPS unless using display sync."));
            Head(T("Основной процесс","Main process"));
            var stats=Note(T("Измеряем…","Measuring…"));
            Note(T("Превышения — кадры, отрисовка которых заняла больше отведённого времени. При синхронизации с экраном ориентир — 16,7 мс. Задержка мыши не измеряется.","Overruns count frames rendered over budget. Display sync uses a 16.7 ms reference. Mouse latency is not measured."));
            stats.FontSize=15;stats.LineHeight=24;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            RuntimeStats meter=null;
            timer.Tick+=(o,e)=>{if(IsActive && !Sounds.Paused && meter!=null)stats.Text=meter.Sample();};
            stats.Loaded+=(o,e)=>{meter=new RuntimeStats();timer.Start();};
            stats.Unloaded+=(o,e)=>{timer.Stop();meter=null;};
            Note(T("FPS показывает отрисовку основного питомца. GPU — самый загруженный движок процесса. Прочерк означает, что счётчик недоступен. Статистика остаётся на компьютере.","FPS measures the main pet. GPU shows the busiest engine of this process. A dash means no counter is available. Measurements stay on this PC."));
        }
    }

    internal void CaptureCompanion(string dir)
    {
        for(int i=0;i<=12;i++)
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
