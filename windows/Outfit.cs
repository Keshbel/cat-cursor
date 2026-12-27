using System;
using System.Linq;

// Each outfit becomes an editable style. Keep the chosen animal's build,
// markings and coat so a favourite companion stays recognisable.
sealed class Outfit
{
    readonly string ru, en, fabric, eyes, primary, secondary;
    readonly Accessory wear;
    readonly Power power;
    public string Name => Lang.Now.code == "ru" ? ru : en;
    Outfit(string ru, string en, Accessory wear, string fabric, string eyes, Power power, string primary, string secondary)
    {
        this.ru = ru; this.en = en; this.wear = wear; this.fabric = fabric;
        this.eyes = eyes; this.power = power; this.primary = primary; this.secondary = secondary;
    }

    public static readonly Outfit[] All = {
        new("Весна", "Spring", Accessory.bow, "ED719D", "C4F49A", Power.stars, "F070A8", "96DA64"),
        new("Лето", "Summer", Accessory.collar, "10BCAF", "FFDD63", Power.lightning, "00D4D4", "FFB12C"),
        new("Осень", "Autumn", Accessory.bow, "B24528", "FFC161", Power.fire, "FA9638", "BF3536"),
        new("Зима", "Winter", Accessory.cape, "3879BA", "AFEDFF", Power.ice, "57BCFF", "DBFAFF"),
        new("Хэллоуин", "Halloween", Accessory.cape, "65309D", "FF9A2B", Power.shadow, "A456E9", "F98620"),
        new("Новый год", "New Year", Accessory.santa, "DC3544", "73F0CF", Power.stars, "FFBF30", "20D5AB")
    };

    public Style Create(Style original)
    {
        var s = original.Copy();
        s.id = Guid.NewGuid().ToString().ToUpperInvariant();
        s.name = Name + " · " + Style.AnimalLabels[(int)s.animal];
        s.accessory = wear; s.accessoryColor = fabric; s.eye = eyes;
        s.hero = power; s.accent = primary; s.powerSecondary = secondary;
        return s;
    }
}

static class LooksTest
{
    public static void Verify()
    {
        var powers = new Powers();
        foreach (var original in Style.Builtins.Where(s => s.animal != Animal.picture))
        {
            string key = original.Key;
            if (original.Secondary != original.accessoryColor) throw new InvalidOperationException("Legacy palette");
            foreach (var outfit in Outfit.All)
            {
                var s = outfit.Create(original);
                if (s.IsBuiltin || s.animal != original.animal || original.Key != key || Style.FromJson(s.ToJson()).Key != s.Key)
                    throw new InvalidOperationException("Seasonal style: " + outfit.Name);
                var secondary = s.Secondary;
                s.accessoryColor = "222222";
                if (s.Secondary != secondary) throw new InvalidOperationException("Power changed with accessory");
                powers.Clear();
                powers.Step(.016, s, default, 1, Act.bothPaws, Act.bothPaws, default);
                if (powers.Empty) throw new InvalidOperationException("Missing festive burst");
            }
        }
    }
}
