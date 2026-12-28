using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

static partial class Extras
{
    internal const string Current = "v1.4.0-win.10";
    const string Repo = "Keshbel/cat-cursor";
    const string Archive = "Cat-Cursor-Windows.zip";
    static CancellationTokenSource checking;
    public static void CancelUpdate() => checking?.Cancel();

    static Version VersionOf(string tag)
    {
        if (tag == null || !Regex.IsMatch(tag, @"\Av[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}-win\.[0-9]{1,6}\z"))
            throw new InvalidDataException("Release tag");
        return Version.Parse(tag.Substring(1).Replace("-win.", "."));
    }

    static byte[] Download(string url, int limit, CancellationToken token)
    {
        var uri = new Uri(url);
        for (int i = 0; i < 4; i++)
        {
            token.ThrowIfCancellationRequested();
            if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo != "" ||
                (uri.Host != "api.github.com" && uri.Host != "github.com" &&
                 uri.Host != "release-assets.githubusercontent.com" && uri.Host != "objects.githubusercontent.com"))
                throw new InvalidDataException("Unexpected release host");
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "CatCursor/" + Current;
            request.KeepAlive = false;
            if (uri.Host != "api.github.com" || uri.AbsolutePath.Contains("/releases/assets/"))
                request.Accept = "application/octet-stream";
            request.AllowAutoRedirect = false;
            request.Timeout = 20000; request.ReadWriteTimeout = 15000;
            using var abort = token.Register(request.Abort);
            token.ThrowIfCancellationRequested();
            using var response = (HttpWebResponse)request.GetResponse();
            if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
            {
                uri = new Uri(uri, response.Headers["Location"]);
                continue;
            }
            if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > limit) throw new InvalidDataException();
            using var body = response.GetResponseStream();
            using var buffer = new MemoryStream();
            var bytes = new byte[32768];
            int n;
            while ((n = body.Read(bytes, 0, bytes.Length)) > 0)
            {
                if (buffer.Length + n > limit) throw new InvalidDataException("File too large");
                buffer.Write(bytes, 0, n);
            }
            return buffer.ToArray();
        }
        throw new InvalidDataException("Redirect limit");
    }

    static string Hash(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    static void Validate(byte[] zip, string manifest)
    {
        var expected = Hash(zip) + "  " + Archive;
        if (!manifest.Split('\n').Any(line => line.TrimEnd() == expected))
            throw new InvalidDataException("SHA-256");
        using var reader = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        if (reader.Entries.Count(x => x.FullName == "Cat Cursor.exe") != 1 ||
            reader.Entries.Any(x => (x.FullName != "Cat Cursor.exe" && x.FullName != "README.txt") ||
                x.Length > 32 * 1024 * 1024)) throw new InvalidDataException("Unexpected ZIP contents");
    }

    static Dictionary<string,object> Latest(CancellationToken token)
    {
        byte[] raw = Download("https://api.github.com/repos/" + Repo + "/releases/latest", 512 * 1024, token);
        var item = Json().DeserializeObject(Encoding.UTF8.GetString(raw)) as Dictionary<string,object>;
        return item;
    }

    static byte[] Fetch(Dictionary<string,object> release, CancellationToken token)
    {
        string tag = (string)release["tag_name"];
        if (VersionOf(tag) <= VersionOf(Current)) throw new InvalidDataException("Old release");
        return ReadBundle(release,token);
    }

    static byte[] ReadBundle(Dictionary<string,object> release, CancellationToken token)
    {
        string api = "https://api.github.com/repos/" + Repo + "/releases/";
        var assets = ((object[])release["assets"]).Cast<Dictionary<string,object>>().ToArray();
        byte[] Asset(string name, int limit)
        {
            var asset = assets.Single(a=>Equals(a["name"],name));
            long id = Convert.ToInt64(asset["id"]);
            if (id <= 0) throw new InvalidDataException("Asset ID");
            string url = api + "assets/" + id;
            byte[] data;
            try { data = Download(url,limit,token); }
            catch (WebException e) when (e.Status == WebExceptionStatus.Timeout)
            {
                data = Download(url,limit,token);
            }
            if (data.Length != Convert.ToInt64(asset["size"])) throw new InvalidDataException("Incomplete download");
            return data;
        }
        byte[] zip = Asset(Archive,16 * 1024 * 1024);
        string sums = Encoding.UTF8.GetString(Asset("SHA256SUMS.txt",4096));
        Validate(zip, sums);
        return zip;
    }

    public static void AutoUpdate(Model model) => Check(model, true);
    public static void Update(Window owner, Model model) => Check(model, false);

    internal static bool UpdatesAllowed(Settings s,bool automatic,bool paused) =>
        !s.offline && (!automatic || s.autoUpdate && s.enabled && !paused);

    static async void Check(Model model, bool automatic)
    {
        if (!UpdatesAllowed(model.set,automatic,model.Snoozing) || Environment.GetEnvironmentVariable("CATCURSOR_DIR") != null) return;
        if (checking != null)
        {
            if (!automatic) MessageBox.Show(T("Проверка уже идёт.", "Checking for updates…"), "Cat Cursor");
            return;
        }
        // Entry, cancellation and completion are serialized by the UI dispatcher.
        using var source = checking = new CancellationTokenSource();
        var token = source.Token;
        string output = null;
        try
        {
            var app = Application.Current;
            var release = await Task.Run(() => Latest(token),token);
            string tag = (string)release["tag_name"];
            if (app == null || app.Dispatcher.HasShutdownStarted) return;
            await app.Dispatcher.InvokeAsync(() => {
                token.ThrowIfCancellationRequested();
                if (VersionOf(tag) <= VersionOf(Current))
                {
                    if (!automatic) MessageBox.Show(T("Установлена актуальная версия ", "Up to date · ") + Current, "Cat Cursor");
                    return;
                }
                string body = T("Скачать обновление с GitHub? Установка вручную. Сборка без цифровой подписи.",
                    "Download this unsigned update from GitHub for manual installation?") + "\n\n" + Repo + "\n" + Current + " → " + tag;
                if (MessageBox.Show(body, "Cat Cursor", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.No) != MessageBoxResult.Yes) return;
                var picker = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP (*.zip)|*.zip", DefaultExt = ".zip",
                    FileName = "Cat-Cursor-Windows-" + tag + ".zip" };
                if (picker.ShowDialog() == true) output = picker.FileName;
            });
            if (output == null) return;
            if (!output.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("ZIP");
            var bytes = await Task.Run(() => Fetch(release,token),token);
            token.ThrowIfCancellationRequested();
            File.WriteAllBytes(output, bytes);
            MessageBox.Show(T("SHA-256 проверен. Закройте Cat Cursor через трей, распакуйте архив поверх предыдущей версии и запустите Cat Cursor.exe.\n",
                "SHA-256 verified. Quit Cat Cursor from the tray, extract over the old version and open Cat Cursor.exe.\n") + output, "Cat Cursor");
        }
        catch (Exception e)
        {
            if (token.IsCancellationRequested) return;
            if (!automatic || output != null)
            {
                const string link = "https://github.com/" + Repo + "/releases/latest";
                var question = T("Не удалось проверить или скачать обновление. Скопировать ссылку на релиз?",
                    "Could not check or download the update. Copy the release link?");
                if (MessageBox.Show(question + "\n\n" + e.Message + "\n" + link, "Cat Cursor",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    try { Clipboard.SetText(link); }
                    catch (System.Runtime.InteropServices.ExternalException) { MessageBox.Show(link, "Cat Cursor"); }
                }
            }
        }
        finally { checking = null; }
    }

    static void VerifyUpdates()
    {
        if (VersionOf("v1.4.0-win.10") <= VersionOf("v1.4.0-win.3") || VersionOf("v1.4.0-win.2") >= VersionOf(Current))
            throw new InvalidDataException("Update version order");
        using var zip = new MemoryStream();
        using (var writer = new ZipArchive(zip, ZipArchiveMode.Create, true)) writer.CreateEntry("Cat Cursor.exe");
        var data = zip.ToArray();
        Validate(data, Hash(data) + "  " + Archive);
        try { Validate(data, new string('0',64) + "  " + Archive); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Wrong checksum accepted");
    }
}
