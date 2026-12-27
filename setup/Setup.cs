using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

static class Setup
{
    const string Name = "Cat Cursor";
    static string T(string ru,string en) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru"?ru:en;

    // This offline package has no updater service or download step.
    static string Install(string folder)
    {
        Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, Name+".exe");
        string temp = Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("companion"))
            using(var dest=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                src.CopyTo(dest);
            if(AssemblyName.GetAssemblyName(temp).Name != Name) throw new InvalidDataException();
            if(File.Exists(target))
            {
                if(AssemblyName.GetAssemblyName(target).Name != Name) throw new InvalidDataException(target);
                File.Replace(temp,target,target+".previous");
            }
            else File.Move(temp,target);
            return target;
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool test=args.Length==1 && args[0]=="--test";
        try
        {
            if(test)
            {
                string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
                string path=Install(dir);
                Install(dir);
                if(!File.Exists(path+".previous") || new FileInfo(path).Length!=new FileInfo(path+".previous").Length) return 2;
                File.Delete(path+".previous");File.Delete(path);Directory.Delete(dir);
                return 0;
            }
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",Name);
            string prompt=T("Установить или обновить Cat Cursor для текущего пользователя? Настройки и автозагрузка сохранятся.",
                "Install or update Cat Cursor for this user? Settings and startup preferences will be preserved.");
            if(MessageBox.Show(prompt+"\n\n"+folder,Name,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return 0;
            if(Mutex.TryOpenExisting(@"Local\CatCursor.App",out var running))
            {
                running.Dispose();
                MessageBox.Show(T("Закройте Cat Cursor через трей и повторите установку.","Quit Cat Cursor from the tray and run setup again."),Name);
                return 1;
            }
            var exe=Install(folder);
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Name+".lnk"));
            link.TargetPath=exe;
            link.WorkingDirectory=folder;
            link.Save();
            MessageBox.Show(T("Готово. Запустите Cat Cursor из меню «Пуск».","Done. Open Cat Cursor from Start."),Name);
            return 0;
        }
        catch(Exception e)
        {
            if(!test)MessageBox.Show(e.Message,Name,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 3;
        }
    }
}
