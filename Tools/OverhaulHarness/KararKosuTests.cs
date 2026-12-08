using System;
using System.Collections.Generic;
using System.Text;

// Onaylanan tasarim kararlari, kosu hatti (Docs/design/kaynak-kod-inceleme-acik-kararlar-2026-12-08.md), K25:
// karsilasma varyasyonlari kosuya ozgu, yeniden uretilebilir tohum kullanir. RunManager (MonoBehaviour) tohumu tutar;
// burada kullandigi saf kapilar sinanir (EncounterDensity.RoomSeed / MixRunSeed / NewRunSeed). Oda ve boss sirasinin
// degismedigi Unity'de -tbKosu ile denetlenir. (K18, K09, K10/K31: Tools/OmurgaHarness/KararKosuTests.cs.)
public static partial class Program
{
    // Bir kosunun yogunluk zarlari (oda adi + sira + kosu tohumu): nadir kalabalik, duello, duellocu secimi.
    private static string KararKosuPlanIzi(string[] rooms, int runSeed, EncounterDensityRules density, DuelEncounterRules duel)
    {
        List<bool> capable = new List<bool> { true, true, true, true };
        List<bool> none = new List<bool> { false, false, false, false };
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < rooms.Length; i++)
        {
            int seed = EncounterDensity.RoomSeed(rooms[i], i, runSeed);
            bool crowd = EncounterDensity.IsCrowd(density, DensityEncounter.Normal, seed, true, 12);
            bool isDuel = EncounterDensity.IsDuel(duel, DensityEncounter.Normal, seed, 0, false, i, true, false, false);
            sb.Append(crowd ? 'K' : '-').Append(isDuel ? "D" + EncounterDensity.PickDuelist(capable, capable, none, seed) : "-").Append(' ');
        }
        return sb.ToString();
    }

    private static void KararKosuKarsilasmaTohumu()
    {
        string[] rooms = { "Room_01", "Room_02", "Room_03", "Room_04", "Room_Elite_Ortak", "Room_05", "Room_MiniBoss", "Room_06",
            "Room_07", "Room_Boss_Ilk", "Room_Boss", "Route_Human_01", "Route_Human_02", "Route_Human_03", "Route_Human_04",
            "Route_Human_Elite", "Room_Boss_Komutan" };
        EncounterDensityRules density = new EncounterDensityRules();
        DuelEncounterRules duel = new DuelEncounterRules();

        // Sabit tohum (otomasyon, yalitim): K25 oncesindeki oda + sira tohumunun aynisi.
        bool legacy = true;
        for (int i = 0; i < rooms.Length; i++)
            legacy &= EncounterDensity.RoomSeed(rooms[i], i, EncounterDensity.FixedRunSeed) == (EncounterDensity.StableHash(rooms[i]) ^ (i * 7919));
        Check("sabit tohum: oda plani tohumu eski oda + sira tohumuyla ayni", legacy);
        Eq("sabit tohum karistirilinca 0 kalir", 0, EncounterDensity.MixRunSeed(EncounterDensity.FixedRunSeed));

        // Ayni tohum + ayni oda + ayni sira = ayni plan.
        const int seedA = 20261208;
        Eq("ayni tohum ayni oda tohumu", EncounterDensity.RoomSeed("Room_03", 2, seedA), EncounterDensity.RoomSeed("Room_03", 2, seedA));
        Eq("ayni tohum ayni kosu plani", KararKosuPlanIzi(rooms, seedA, density, duel), KararKosuPlanIzi(rooms, seedA, density, duel));
        Check("sira degisince oda tohumu degisir", EncounterDensity.RoomSeed("Room_03", 2, seedA) != EncounterDensity.RoomSeed("Room_03", 3, seedA));
        Check("oda degisince oda tohumu degisir", EncounterDensity.RoomSeed("Room_03", 2, seedA) != EncounterDensity.RoomSeed("Room_04", 2, seedA));

        // Farkli kosular farkli kurulabilir: tohumlarin cogu sabit plandan ve birbirinden ayrisir.
        string fixedPlan = KararKosuPlanIzi(rooms, EncounterDensity.FixedRunSeed, density, duel);
        HashSet<string> plans = new HashSet<string>();
        int differs = 0;
        for (int s = 1; s <= 200; s++)
        {
            string p = KararKosuPlanIzi(rooms, s, density, duel);
            plans.Add(p);
            if (p != fixedPlan) differs++;
        }
        Check("farkli tohumlar sabit plandan ayrisir", differs >= 150, differs + "/200");
        Check("farkli tohumlar birbirinden ayrisir", plans.Count >= 100, plans.Count + " farkli plan / 200 tohum");

        // Her oda her tohumda ayni oda tohumunu almaz (kosu tohumu gercekten her odaya islenir).
        bool everyRoomMoves = true;
        for (int i = 0; i < rooms.Length; i++)
            everyRoomMoves &= EncounterDensity.RoomSeed(rooms[i], i, 1) != EncounterDensity.RoomSeed(rooms[i], i, 2);
        Check("kosu tohumu her odanin tohumunu degistirir", everyRoomMoves);

        // Olasiliklar degismedi: ardisik kosu tohumlarinda ayni odanin zarlari kuralin olasiligina yakin dagilir.
        int crowdHits = 0, duelHits = 0;
        const int runs = 8000;
        for (int s = 1; s <= runs; s++)
        {
            int seed = EncounterDensity.RoomSeed("Room_03", 2, s);
            if (EncounterDensity.IsCrowd(density, DensityEncounter.Normal, seed, true, 12)) crowdHits++;
            if (EncounterDensity.IsDuel(duel, DensityEncounter.Normal, seed, 0, false, 2, true, false, false)) duelHits++;
        }
        float crowdRate = crowdHits / (float)runs, duelRate = duelHits / (float)runs;
        Check("nadir kalabalik orani kuraldaki olasilik (" + density.crowdChanceV3 + ") civarinda", Math.Abs(crowdRate - density.crowdChanceV3) < 0.02f, crowdRate.ToString("F3"));
        Check("duello orani kuraldaki olasilik (" + duel.chance + ") civarinda", Math.Abs(duelRate - duel.chance) < 0.015f, duelRate.ToString("F3"));

        // Karistirma bire bir: farkli kosu tohumlari ayni karisima dusmez.
        HashSet<int> mixed = new HashSet<int>();
        for (int s = -5000; s <= 5000; s++) mixed.Add(EncounterDensity.MixRunSeed(s));
        Eq("karistirma cakismasiz (10001 tohum)", 10001, mixed.Count);

        // Kosu tohumunun secimi: otomasyon / yalitim sabit; gercek kosu uretileni alir ve sabit tohuma dusmez.
        Eq("otomasyon: sabit tohum", EncounterDensity.FixedRunSeed, EncounterDensity.NewRunSeed(true, 987654));
        Eq("gercek kosu: uretilen tohum", 987654, EncounterDensity.NewRunSeed(false, 987654));
        Eq("gercek kosu: negatif tohum da gecerli", -42, EncounterDensity.NewRunSeed(false, -42));
        Check("gercek kosu sabit tohuma dusmez", EncounterDensity.NewRunSeed(false, EncounterDensity.FixedRunSeed) != EncounterDensity.FixedRunSeed);
    }
}
