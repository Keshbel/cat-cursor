using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Win32;

static partial class Extras
{
    static string T(string ru, string en) => Lang.Now.code == "ru" ? ru : en;
    const int MaxStyle = 4 * 1024 * 1024;
    const string StyleFilter = "Cat Cursor (*.catcursor)|*.catcursor";
    static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = MaxStyle, RecursionLimit = 12 };

    // Export only what is visible. Flatten the picture to remove metadata, extra frames and local paths.
    static byte[] Png(Image image)
    {
        double scale = Math.Min(1, 768.0 / Math.Max(image.Width, image.Height));
        using var bitmap = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
        using (var g = Graphics.FromImage(bitmap))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, 0, 0, bitmap.Width, bitmap.Height);
        }
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    static string Pack(Style s)
    {
        var data = s.ToJson();
        data.Remove("id"); data.Remove("imageFile");
        data.Add("format", "CatCursor/1");
        if (s.animal == Animal.picture && !string.IsNullOrEmpty(s.imageFile))
        {
            if (Path.GetFileName(s.imageFile) != s.imageFile) throw new InvalidDataException();
            using var image = Image.FromFile(Path.Combine(Store.Folder, s.imageFile));
            data.Add("png", Convert.ToBase64String(Png(image)));
        }
        return Json().Serialize(data);
    }

    static Style Unpack(string text)
    {
        var data = Json().DeserializeObject(text) as Dictionary<string, object>;
        if (data == null || !data.TryGetValue("format", out var f) || !Equals(f, "CatCursor/1") ||
            !data.ContainsKey("animal") || !data.ContainsKey("name") || data.ContainsKey("imageFile") ||
            data.ContainsKey("id") || data.Count > 40) throw new InvalidDataException();
        foreach (var item in data)
        {
            if (item.Key == "png") continue;
            if (item.Value is string v)
            {
                if (v.Length > 128 || v.Any(char.IsControl)) throw new InvalidDataException();
            }
            else if (!(item.Value is int || item.Value is decimal || item.Value is double || item.Value is bool))
                throw new InvalidDataException();
        }
        var s = Style.FromJson(data); // fresh ID even when importing a built-in character
        foreach (string color in new[] { s.fur, s.fur2, s.eye, s.pupil, s.outline, s.inner, s.accent, s.accessoryColor, s.Secondary })
            if (!Regex.IsMatch(color, @"\A[0-9a-fA-F]{6}\z")) throw new InvalidDataException();
        if (string.IsNullOrWhiteSpace(s.name) || s.outlineWidth < 0 || s.outlineWidth > 2 ||
            s.pupilSize < .1 || s.pupilSize > 1 || s.eyeSize < .3 || s.eyeSize > 2 ||
            new[] { s.head, s.chub, s.ears, s.tail, s.fluff }.Any(v => v < .2 || v > 3))
            throw new InvalidDataException();
        if (data.TryGetValue("png", out var encoded))
        {
            if (s.animal != Animal.picture || !(encoded is string b64)) throw new InvalidDataException();
            byte[] raw = Convert.FromBase64String(b64);
            int Dimension(int i) => System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(raw, i));
            if (raw.Length < 33 || !raw.Take(8).SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }) ||
                Encoding.ASCII.GetString(raw, 12, 4) != "IHDR" || Dimension(16) < 1 || Dimension(16) > 768 ||
                Dimension(20) < 1 || Dimension(20) > 768) throw new InvalidDataException();
            using var stream = new MemoryStream(raw);
            using var img = Image.FromStream(stream, false, true);
            if (img.Width != Dimension(16) || img.Height != Dimension(20)) throw new InvalidDataException();
            byte[] pixels = Png(img);
            s.imageFile = s.id + ".png";
            using var dest = new FileStream(Path.Combine(Store.Folder, s.imageFile), FileMode.CreateNew);
            dest.Write(pixels, 0, pixels.Length);
        }
        return s;
    }

    public static void Import(Window owner, Model model)
    {
        var dialog = new OpenFileDialog { Filter = StyleFilter, Title = T("Импорт персонажа", "Import character") };
        if (dialog.ShowDialog(owner) != true) return;
        try
        {
            using var file = File.OpenRead(dialog.FileName);
            if (file.Length > MaxStyle) throw new InvalidDataException();
            using var reader = new StreamReader(file, new UTF8Encoding(false, true));
            model.Add(Unpack(reader.ReadToEnd()));
        }
        catch (Exception)
        {
            MessageBox.Show(owner, T("Не удалось открыть персонажа. Проверьте файл .catcursor и доступ к папке настроек.",
                "Could not import this character. Check the .catcursor file and access to your settings folder."), "Cat Cursor");
        }
    }

    public static void Export(Window owner, Model model)
    {
        var style = model.Current;
        var dialog = new SaveFileDialog { Filter = StyleFilter, DefaultExt = ".catcursor", FileName = "Cat-Cursor.catcursor",
            Title = T("Экспорт персонажа", "Export character") };
        if (dialog.ShowDialog(owner) != true) return;
        try
        {
            if (!dialog.FileName.EndsWith(".catcursor", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            string package = Pack(style);
            File.WriteAllText(dialog.FileName, package, new UTF8Encoding(false));
        }
        catch (Exception)
        {
            MessageBox.Show(owner, T("Не удалось сохранить файл .catcursor. Проверьте картинку и папку назначения.",
                "Could not save the .catcursor file. Check the picture and destination folder."), "Cat Cursor");
        }
    }

    public static void Verify()
    {
        if (Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null) throw new InvalidOperationException();
        foreach (var original in Style.Builtins)
        {
            var copy = Unpack(Pack(original));
            if (copy.id == original.id || copy.IsBuiltin) throw new InvalidDataException();
            copy.id = original.id;
            if (original.Key != copy.Key) throw new InvalidDataException("Character round trip: " + original.id);
        }
        var winter = Outfit.All[3].Create(Style.Builtins.First(s => s.animal == Animal.bear));
        var saved = Unpack(Pack(winter));
        if (saved.Secondary != winter.Secondary || saved.accent != winter.accent || saved.hero != winter.hero)
            throw new InvalidDataException("Seasonal colours did not survive sharing");
        var pic = new Style { animal = Animal.picture, imageFile = Guid.NewGuid() + ".png" };
        using (var bmp = new Bitmap(16, 8))
        {
            bmp.SetPixel(3, 5, Color.Red);
            bmp.Save(Path.Combine(Store.Folder, pic.imageFile), ImageFormat.Png);
        }
        var imported = Unpack(Pack(pic));
        using (var bmp = new Bitmap(Path.Combine(Store.Folder, imported.imageFile)))
            if (pic.imageFile == imported.imageFile || bmp.GetPixel(3, 5).R != 255) throw new InvalidDataException("Image round trip");
        foreach (var field in new[] { "\"imageFile\":\"../outside.png\"", "\"id\":\"midnight\"", "\"png\":\"AAAA\"" })
        {
            try { Unpack("{" + field + "," + Pack(pic).Substring(1).Replace("\"png\":", "\"unused\":")); }
            catch (InvalidDataException) { continue; }
            throw new InvalidDataException("Unsafe style accepted");
        }
        bool rejected = false;
        try { Unpack(Pack(new Style { powerSecondary = "#12zz" })); }
        catch (InvalidDataException) { rejected = true; }
        if (!rejected) throw new InvalidDataException("Invalid secondary colour accepted");
        VerifyUpdates();
    }
}
