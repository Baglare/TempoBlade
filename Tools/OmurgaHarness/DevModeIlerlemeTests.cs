using System;

// Developer Mode Ilerleme saf kurallari (DevMode/Progression/DevProgressionRules.cs): Demirci sabit zari ve onizlemesi,
// olculen kosu ekonomisi. Kisa: her kural icin ayirt edici durumlar.
public static partial class Program
{
    private static void DevModeDemirciZari()
    {
        Check("basari zari 0", DevSmithDice.RollFor(true, 0.4f, out float r1, out _) && r1 == 0f);
        Check("basarisizlik zari sansin ustunde", DevSmithDice.RollFor(false, 0.4f, out float r2, out _) && r2 >= 0.4f && r2 < 1f);
        Check("%100'de basarisizlik imkansiz", !DevSmithDice.RollFor(false, 1f, out _, out string why) && why.Length > 0);
        Check("%0'da basari imkansiz", !DevSmithDice.RollFor(true, 0f, out _, out _));
        Check("zar kirpmasi Execute ile ayni", Near(DevSmithDice.Clamp(1f), 0.9999999f, 1e-7f) && DevSmithDice.Clamp(-1f) == 0f);
        var pv = DevSmithDice.Preview(WeaponNextAction.LevelUp, 9, WeaponRarity.Efsanevi, 0.7f);
        Check("onizleme iki sonuc, toplam 1", pv.Count == 2 && Near(pv[0].chance + pv[1].chance, 1f));
        Check("hedef +10 basarisizlik bir seviye dusurur (taban +8)",
            pv[1].outcome == WeaponAttemptOutcome.FailedLevelDropped && pv[1].level == 8 && pv[0].level == 10);
        Eq("%100 onizlemede tek sonuc", 1, DevSmithDice.Preview(WeaponNextAction.LevelUp, 0, WeaponRarity.Normal, 1f).Count);
        DevSmithOutcome aw = DevSmithDice.ResolveAwaken(5, WeaponRarity.Normal, 0f, 0.9f);
        Check("uyandirma basarisi bir nadirlik", aw.outcome == WeaponAttemptOutcome.Success && aw.rarity == WeaponRarity.Nadir);
    }

    private static void DevModeOlculenEkonomi()
    {
        var l = new DevEconomyLedger(2);
        l.BeginRoom(0, "oda1", false, new[] { 0, 0 }, 0);
        l.Sample(new[] { 30, 1 }, 2);
        l.BeginRoom(1, "boss", true, new[] { 50, 1 }, 2);
        l.Sample(new[] { 150, 1 }, 3);
        Eq("oda 1 altin (sonraki oda basina kadar)", 50, l.Rooms[0].gained[0]);
        Eq("oda 2 altin", 100, l.Rooms[1].gained[0]);
        Eq("oda 1 esya", 2, l.Rooms[0].items);
        Check("ortalama boss dahil/haric", Near(l.Average(0, true), 75f) && Near(l.Average(0, false), 50f));
        l.BeginRoom(0, "oda1", false, new[] { 0, 0 }, 0);
        Check("banka sifirlaninca yeni kosu", l.Rooms.Count == 1 && l.Total(0) == 0 && l.RunCount == 2);
    }
}
