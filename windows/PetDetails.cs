using System;
using System.Linq;
using System.Windows.Controls;

partial class Preferences
{
    public string petName="", friendOne="", friendTwo="";
    public bool petBed, petWelcome;
    public volatile string[] favouriteToys = new string[6], favouriteTreats = new string[6];

    internal static readonly string[] ToyIds = {"","yarn","mouse","feather","fish","any","none"};
    internal static readonly string[] TreatIds = {"","honey","cookie","fish","carrot"};

    static string ReadPet(string[] values, Animal animal)
        => values != null && (uint)animal < values.Length ? values[(int)animal] ?? "" : "";
    internal Plaything ToyFor(Animal animal)
    {
        string pick = ReadPet(favouriteToys,animal);
        return Toys.Read(pick.Length == 0 ? toy : pick);
    }
    internal string TreatFor(Animal animal)
    {
        string pick = ReadPet(favouriteTreats,animal);
        return pick.Length != 0 ? pick : animal == Animal.bear ? "honey" : "cookie";
    }
    static string[] Clean(string[] source,string[] allowed)
    {
        var result = new string[6];
        for(int i=0;i<result.Length;i++){
            string value=ReadPet(source,(Animal)i);
            result[i]=Array.IndexOf(allowed,value)>=0 ? value : "";
        }
        return result;
    }
    internal void SetFavourite(Animal species,bool food,string id)
    {
        var values=Clean(food ? favouriteTreats : favouriteToys,food ? TreatIds : ToyIds);
        values[(int)species]=id;
        if(food) favouriteTreats=values; else favouriteToys=values;
    }
    internal void NormalizePets()
    {
        petName=new string((petName??"").Where(c=>!char.IsControl(c)).Take(18).ToArray()).Trim();
        if(petName.Length>0 && char.IsHighSurrogate(petName[petName.Length-1])) petName=petName.Substring(0,petName.Length-1);
        if(!global::Style.Builtins.Any(x=>x.id==friendOne)) friendOne="";
        if(!global::Style.Builtins.Any(x=>x.id==friendTwo)) friendTwo="";
        favouriteToys=Clean(favouriteToys,ToyIds);
        favouriteTreats=Clean(favouriteTreats,TreatIds);
    }
}

sealed partial class Studio
{
    void PetDetails()
    {
        var c=model.set;
        ComboBox Pick(string label,string[] labels,int active,Action<int> change)
        {
            var box=new ComboBox{ItemsSource=labels,SelectedIndex=Math.Max(0,active)};
            box.SelectionChanged+=(sender,args)=>{if(box.SelectedIndex>=0) change(box.SelectedIndex);};
            Row(label,box);
            return box;
        }
        var name=new TextBox{MaxLength=18,Text=c.petName};
        name.TextChanged+=(sender,args)=>{c.petName=name.Text;model.SaveSoon();};
        Row(T("Имя питомца","Pet name"),name);
        Check(T("Лежанка у панели задач","Bed by the taskbar"),()=>c.petBed,v=>{c.petBed=v;model.SaveSoon();});
        Check(T("Встречать после 5 минут отсутствия","Greet me after 5 minutes away"),()=>c.petWelcome,v=>{c.petWelcome=v;model.SaveSoon();});
        Note(T("Имя видно у лежанки и при встрече.","The name appears by the bed and during greetings."));
        Head(T("Любимые вещи","Favorites"));
        var species=model.Current.animal;
        var animals=(Animal[])Enum.GetValues(typeof(Animal));
        bool syncing=false;
        ComboBox toys=null,treats=null;
        int Current(string[] ids,string[] values)=>Array.IndexOf(ids,values[(int)species]??"");
        Pick(T("Вид питомца","Species"),animals.Select(a=>L("animal."+a)).ToArray(),(int)species,i=>{
            species=animals[i];syncing=true;
            toys.SelectedIndex=Current(Preferences.ToyIds,c.favouriteToys);
            treats.SelectedIndex=Current(Preferences.TreatIds,c.favouriteTreats);
            syncing=false;
        });
        toys=Pick(T("Игрушка","Toy"),Preferences.ToyIds.Select(id=>id==""?T("Общая настройка","Global choice"):L("toy."+id)).ToArray(),
            Current(Preferences.ToyIds,c.favouriteToys),i=>{if(!syncing){c.SetFavourite(species,false,Preferences.ToyIds[i]);model.SaveSoon();}});
        treats=Pick(T("Угощение","Treat"),new[]{T("По умолчанию","Default"),T("Мёд","Honey"),T("Печенье","Cookie"),T("Рыбка","Fish"),T("Морковь","Carrot")},
            Current(Preferences.TreatIds,c.favouriteTreats),i=>{if(!syncing){c.SetFavourite(species,true,Preferences.TreatIds[i]);model.SaveSoon();}});
        Head(T("Компания","Companions"));
        var looks=new[]{T("Автоматически","Automatic")}.Concat(global::Style.Builtins.Select(s=>s.Title)).ToArray();
        ComboBox Friend(int slot,string id)=>Pick(slot==0?T("Первый друг","First friend"):T("Второй друг","Second friend"),
            looks,Array.FindIndex(global::Style.Builtins,s=>s.id==id)+1,i=>{
                string chosen=i==0?"":global::Style.Builtins[i-1].id;
                if(slot==0)c.friendOne=chosen;else c.friendTwo=chosen;
                model.SaveSoon();
            });
        ComboBox first=null,second=null;
        Pick(T("Сколько друзей","Number of friends"),new[]{"0","1","2"},c.friends,i=>{
            c.friends=i;first.IsEnabled=i>0;second.IsEnabled=i>1;model.SaveSoon();
        });
        first=Friend(0,c.friendOne);second=Friend(1,c.friendTwo);
        first.IsEnabled=c.friends>0;second.IsEnabled=c.friends>1;
        Note(T("Бросьте игрушку из трея и перетащите её к другу или отдыхающему питомцу. Правая кнопка убирает игрушку.",
            "Toss a toy from the tray and drag it to a friend or a resting pet. Right-click the toy to put it away."));
        SampleButton();
    }
}

static class PetDetailsTest
{
    internal static void Verify()
    {
        var c=new Preferences{petName="  Мишка  ",friendOne="bear",friendTwo="invalid",favouriteTreats=null};
        c.NormalizePets();
        if(c.petName!="Мишка" || Friends.Look(0,global::Style.Builtins[0],c).animal!=Animal.bear || c.friendTwo!="" ||
            c.TreatFor(Animal.bear)!="honey" || c.TreatFor(Animal.cat)!="cookie")throw new InvalidOperationException("Pet defaults");
        c.SetFavourite(Animal.bear,false,"mouse");
        c.SetFavourite(Animal.bear,true,"fish");
        var copy=new Preferences();
        c.CopyTo(copy);
        c.SetFavourite(Animal.bear,false,"none");
        if(copy.ToyFor(Animal.bear)!=Plaything.mouse || copy.ToyFor(Animal.cat)!=Plaything.yarn ||
            copy.TreatFor(Animal.bear)!="fish" || c.ToyFor(Animal.bear)!=Plaything.none)throw new InvalidOperationException("Pet profile");
        var drop=new Friends.DropTarget(-60,865,1.5,new Native.RECT{l=-1280,b=900});
        drop.Offer(0,-500,-596,.5);
        if(drop.slot!=-1)throw new InvalidOperationException("Toy out of reach");
        drop.Offer(1,-60,-596,.5);
        drop.Offer(2,-40,-596,.5);
        if(drop.slot!=2 || drop.y>873 || drop.x>=0)throw new InvalidOperationException("Toy handoff");
        using var bitmap=new System.Drawing.Bitmap(128,96);
        using var g=System.Drawing.Graphics.FromImage(bitmap);
        foreach(var food in Preferences.TreatIds.Skip(1))
        {
            g.Clear(System.Drawing.Color.Transparent);
            new IdleShowcase{Feeding=true,Treat=food}.DrawHoney(g,new V2(64,40));
            if(bitmap.GetPixel(64,44).A==0)throw new InvalidOperationException("Missing treat: "+food);
        }
        PetHome.Draw(g,64,96,1);
        if(bitmap.GetPixel(64,89).A==0)throw new InvalidOperationException("Missing bed");
        var hello=new Welcome();
        hello.Observe(299999);hello.Observe(0);
        if(hello.remaining>0)throw new InvalidOperationException("Early welcome");
        hello.Observe(300000);hello.Observe(25);
        if(hello.remaining<=0)throw new InvalidOperationException("Missing welcome");
        hello.Reset();hello.Observe(0);
        if(hello.remaining>0)throw new InvalidOperationException("Stale welcome");
    }
}
