using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

static class Shortcuts
{
    static readonly string[] prefixes = { "Ctrl+Alt+Shift+", "Ctrl+Shift+", "Alt+Shift+", "Ctrl+Alt+" };
    static readonly int[] modifiers = { 7, 6, 5, 3 };
    public static readonly string[] Options = prefixes.SelectMany(p => "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => p+c)).ToArray();
    public static int Modifiers(string key) => modifiers[Array.IndexOf(Options,key) / 26];
    public static bool Valid(string[] keys)
    {
        var assigned = keys.Where(k => k != "").ToArray();
        return assigned.All(k => Options.Contains(k)) && assigned.Distinct().Count() == assigned.Length;
    }
}

sealed partial class Settings
{
    public bool offline;
    public string toggleKey = "Ctrl+Alt+Shift+C", pauseKey = "Ctrl+Alt+Shift+P", excludeKey = "";
    internal string[] Keys() => new[]{toggleKey,pauseKey,excludeKey};
    internal void SetKeys(string[] keys) { toggleKey=keys[0]; pauseKey=keys[1]; excludeKey=keys[2]; }
    internal void NormalizeKeys()
    {
        if (!Shortcuts.Valid(Keys())) SetKeys(new Settings().Keys());
        if (offline) autoUpdate=false;
    }
}

static class SettingsFile
{
    const string Format = "CatCursor.Windows/1";
    public const int Limit = 2 * 1024 * 1024;
    sealed class Document
    {
        public string format;
        public Settings settings;
    }
    static JavaScriptSerializer Serializer() => new JavaScriptSerializer { RecursionLimit=12, MaxJsonLength=Limit };
    public static object Wrap(Settings current) => new Document { format=Format,settings=current };
    public static string Write(Settings current)
    {
        var text=Serializer().Serialize(Wrap(current));
        if (System.Text.Encoding.UTF8.GetByteCount(text)>Limit) throw new InvalidDataException();
        return text;
    }

    static bool AppName(string file) => !string.IsNullOrWhiteSpace(file) && file.Length<=255 &&
        file.IndexOfAny(Path.GetInvalidFileNameChars())<0 && file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase);
    public static Settings Read(string text,Settings local)
    {
        var js=Serializer();
        if (!(js.DeserializeObject(text) is System.Collections.Generic.Dictionary<string,object> root) ||
            !root.TryGetValue("settings",out var raw) || !(raw is System.Collections.Generic.Dictionary<string,object> fields) ||
            !fields.ContainsKey("profiles") || !fields.ContainsKey("exclusions") || !fields.ContainsKey("selected") || !fields.ContainsKey("toggleKey"))
            throw new InvalidDataException();
        var doc=js.ConvertToType<Document>(root);
        var s=doc?.settings;
        if (doc?.format!=Format || s==null || s.profiles==null || s.appProfiles==null || s.exclusions==null ||
            s.profile<0 || s.profile>3 || s.returnProfile< -1 || s.returnProfile>3 ||
            !new[]{5,15,30}.Contains(s.pauseMinutes) || !Shortcuts.Valid(s.Keys()) ||
            s.profiles.Any(p=>p.Value==null || p.Key.Length!=1 || !"0123".Contains(p.Key)) ||
            s.exclusions.Any(x=>!AppName(x)) ||
            s.appProfiles.Any(p=>p.Value<0 || p.Value>3 || p.Key!=Model.DesktopKey && !AppName(p.Key)))
            throw new InvalidDataException();
        s.appProfiles=s.appProfiles.ToDictionary(p=>p.Key.ToLowerInvariant(),p=>p.Value);
        s.exclusions=s.exclusions.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var p in s.profiles.Values.Concat(new Preferences[]{s}))
        {
            if (string.IsNullOrWhiteSpace(p.selected) || string.IsNullOrWhiteSpace(p.toy) ||
                p.levels==null || p.intensity==null || p.levels.Values.Concat(p.intensity.Values).Any(v=>double.IsNaN(v)||double.IsInfinity(v)))
                throw new InvalidDataException();
            p.Normalize();
        }
        // Import cannot grant network access. Windows startup is stored separately.
        s.offline |= local.offline;
        s.autoUpdate &= local.autoUpdate && !s.offline;
        return s;
    }
}

sealed partial class Model
{
    internal Func<string[],bool> BindKeys;
    internal Func<string,bool> KeyActive;

    internal bool ImportSettings(Settings next)
    {
        var enabled=set.enabled;
        if (BindKeys!=null && !BindKeys(next.Keys())) return false;
        Extras.CancelUpdate();
        set=next;
        ignoredApp=activeApp=candidate=null;
        Lang.Use(next.language);
        Red=next.look!="parts";
        now=Find();
        if (next.returnProfile>=0) ApplyApp("");
        if (enabled!=set.enabled) Toggled?.Invoke();
        RulesChanged?.Invoke();
        Spoke?.Invoke();
        Touch();
        return true;
    }
}

sealed partial class Studio
{
    string KeyConflict => T("Сочетание занято или повторяется. Выберите другое.","Shortcut already in use. Choose another.");
    void UtilityPage()
    {
        var c=model.set;
        Head(T("Сеть","Network"));
        Check(T("Автономный режим","Offline mode"),()=>c.offline,v=>{
            c.offline=v;
            if (v) { c.autoUpdate=false; Extras.CancelUpdate(); }
            model.Save();
        });
        Note(T("Блокирует все проверки и загрузку обновлений. Автопроверка останется выключенной после выхода из этого режима.",
            "Blocks all update checks and downloads. Automatic checks stay off when you leave this mode."));
        Head(T("Горячие клавиши","Global shortcuts"));
        var labels=new[]{T("Включить или выключить","Turn on or off"),T("Пауза и продолжение","Pause and resume"),T("Скрывать в активном приложении","Hide in active app")};
        var keys=c.Keys();
        var choices=new[]{T("Не назначено","Unassigned")}.Concat(Shortcuts.Options).ToArray();
        var boxes=new ComboBox[keys.Length];
        for(int i=0;i<keys.Length;i++)
        {
            boxes[i]=new ComboBox { ItemsSource=choices, SelectedIndex=Array.IndexOf(Shortcuts.Options,keys[i])+1, MaxDropDownHeight=220,Padding=new Thickness(6) };
            Row(labels[i],boxes[i]);
        }
        var status=Note(T("Исключения также доступны через значок в трее.","You can also exclude apps from the tray menu."));
        if(model.KeyActive!=null && keys.Any(k=>k!="" && !model.KeyActive(k))) status.Text=KeyConflict;
        side.Children.Add(Link(T("Применить клавиши","Apply shortcuts"),()=>{
            var selected=boxes.Select(b=>b.SelectedIndex<=0 ? "" : Shortcuts.Options[b.SelectedIndex-1]).ToArray();
            if(!Shortcuts.Valid(selected) || model.BindKeys!=null && !model.BindKeys(selected)) { status.Text=KeyConflict;return; }
            c.SetKeys(selected);model.SaveSoon();
            status.Text=T("Сочетания сохранены.","Shortcuts saved.");
        },true));
        Head(T("Копия настроек","Settings backup"));
        Note(T("Включает профили, имена приложений и исключения. Автозагрузка остаётся на этом ПК. Свои облики переносите отдельно.",
            "Includes profiles, app names and exclusions. Windows startup stays local. Transfer custom styles separately."));
        side.Children.Add(Link(T("Экспорт настроек…","Export settings…"),()=>SettingsDialog(false)));
        side.Children.Add(Link(T("Импорт настроек…","Import settings…"),()=>SettingsDialog(true)));
    }

    void SettingsDialog(bool import)
    {
        FileDialog picker=import ? (FileDialog)new OpenFileDialog() : new SaveFileDialog { FileName="Cat-Cursor-settings.json" };
        picker.Filter="JSON (*.json)|*.json";picker.DefaultExt=".json";
        if(picker.ShowDialog(this)!=true) return;
        try
        {
            if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            if(!import)
            {
                File.WriteAllText(picker.FileName,SettingsFile.Write(model.set));
                return;
            }
            if(new FileInfo(picker.FileName).Length>SettingsFile.Limit) throw new InvalidDataException();
            var next=SettingsFile.Read(File.ReadAllText(picker.FileName),model.set);
            var prompt=T("Заменить настройки, профили и горячие клавиши? Предыдущая копия сохранится в файле ",
                "Replace settings, profiles and shortcuts? The previous settings will be saved in ")+
                Path.Combine(Store.Folder,"before-import.json");
            if(MessageBox.Show(this,prompt,"Cat Cursor",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            Store.Write("before-import.json",SettingsFile.Wrap(model.set));
            if(!model.ImportSettings(next)) MessageBox.Show(this,KeyConflict,"Cat Cursor");
        }
        catch(Exception ex) when (!(ex is OutOfMemoryException))
        {
            MessageBox.Show(this,T("Проверьте формат файла и права доступа.","Check the file format and permissions."),"Cat Cursor");
        }
    }
}

static class UtilityTest
{
    public static void Verify()
    {
        var source=new Settings { autoUpdate=true,excludeKey="Ctrl+Shift+Z",exclusions=new[]{"Test.exe"},profile=2 };
        source.profiles["1"]=new Preferences {size=43,observer=true};
        source.appProfiles["test.exe"]=1;
        source.SetLevel(Act.meow,Animal.bear,.12);
        var json=SettingsFile.Write(source);
        var copy=SettingsFile.Read(json,new Settings { offline=true });
        if(!copy.offline || copy.autoUpdate || copy.profile!=2 || copy.profiles["1"].size!=43 ||
           !copy.profiles["1"].observer || copy.exclusions.Single()!="Test.exe" || copy.appProfiles["test.exe"]!=1 ||
           copy.Level(Act.meow,Animal.bear)!=.12 || copy.excludeKey!=source.excludeKey || Shortcuts.Modifiers(copy.excludeKey)!=6 ||
           SettingsFile.Read(json,new Settings()).autoUpdate || !SettingsFile.Read(json,new Settings{autoUpdate=true}).autoUpdate)
            throw new InvalidDataException("Settings round trip");
        var offline=new Settings { offline=true, autoUpdate=true };
        if (Extras.UpdatesAllowed(offline,false,false) || Extras.UpdatesAllowed(offline,true,false) ||
            Extras.UpdatesAllowed(source,true,true) || !Extras.UpdatesAllowed(source,true,false))
            throw new InvalidDataException("Offline update policy");
        source.pauseKey=source.toggleKey;
        foreach(var bad in new[]{"{}",SettingsFile.Write(source)})
        {
            try { SettingsFile.Read(bad,new Settings()); }
            catch(InvalidDataException) { continue; }
            throw new InvalidDataException("Invalid settings accepted");
        }
    }
}
