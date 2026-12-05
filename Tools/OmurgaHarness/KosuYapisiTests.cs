using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// 2A Kosu yapisi: RunLayout kalibi, boss sayisi, sure tahmini, elit carpani ve oda verisinin kaliba uymasi
// (RouteChapter.asset ve oda varliklari Unity acilmadan YAML'dan okunur).
public static partial class Program
{
    // ───────────────────────── 27 ─────────────────────────
    private static void KosuKalibi()
    {
        var common = RunLayout.Common;
        Eq("ortak bolum 11 oda", 11, common.Length);
        Eq("ortak: 7 savas", 7, RunLayout.Count(common, RunRoomKind.Combat));
        Eq("ortak: 1 elit (B)", 1, RunLayout.Count(common, RunRoomKind.Elite));
        Eq("ortak: 1 mini boss (A sonu)", RunRoomKind.MiniBoss, common[3]);
        Eq("ortak: ilk buyuk boss B sonu", RunRoomKind.Boss, common[7]);
        Eq("ortak: Buyuk Seytan C sonu", RunRoomKind.Boss, common[10]);
        Eq("rota 6 oda (+ebeveyn)", 6, RunLayout.Route.Length);
        Eq("rota I sonu rota bossu", RunRoomKind.Boss, RunLayout.Route[2]);
        Eq("rota II sonu elit", RunRoomKind.Elite, RunLayout.Route[5]);
        // Kullanici karari: son boss'a kadar 4-5 boss (mini boss haric).
        Eq("birak: son bossa kadar 4 boss", 4, RunLayout.BossesBeforeFinal(false));
        Eq("oldur: son bossa kadar 5 boss", 5, RunLayout.BossesBeforeFinal(true));
        Eq("tam kosu (birak) 19 oda", 19, RunLayout.FullRun(false).Count);
        Eq("tam kosu (oldur) 20 oda", 20, RunLayout.FullRun(true).Count);
        // KindOf: EncounterType sirasi.
        Eq("KindOf normal", RunRoomKind.Combat, RunLayout.KindOf(0, false));
        Eq("KindOf elit", RunRoomKind.Elite, RunLayout.KindOf(1, false));
        Eq("KindOf mini boss (boss odasi isaretli de olsa)", RunRoomKind.MiniBoss, RunLayout.KindOf(2, true));
        Eq("KindOf eski boss odasi (tur 0, isBossRoom)", RunRoomKind.Boss, RunLayout.KindOf(0, true));
        // Check karsi ornegi: sira farki yakalanir.
        var wrong = new List<RunRoomKind>(common);
        wrong[3] = RunRoomKind.Boss;
        Check("Check kalip farkini bulur", RunLayout.Check(wrong, common, "x").Count == 1);
        Check("Check uzunluk farkini bulur", RunLayout.Check(new List<RunRoomKind>(), common, "x").Count == 1);
        Check("Check uyan kalip bos", RunLayout.Check(common, common, "x").Count == 0);
    }

    // ───────────────────────── 28 ─────────────────────────
    private static void KosuSuresi()
    {
        RunLayout.Estimate(RunLayout.FullRun(false), false, out float vMin, out float vMax);
        RunLayout.Estimate(RunLayout.FullRun(true), false, out float vkMin, out float vkMax);
        RunLayout.Estimate(RunLayout.FullRun(false), true, out float nMin, out float nMax);
        RunLayout.Estimate(RunLayout.FullRun(true), true, out float nkMin, out float nkMax);
        Console.WriteLine($"     usta: birak {vMin:F1}-{vMax:F1} dk, oldur {vkMin:F1}-{vkMax:F1} dk; " +
                          $"ilk oynayis: birak {nMin:F1}-{nMax:F1}, oldur {nkMin:F1}-{nkMax:F1}");
        // Elle hesap (kosu-yapisi.md): birak, usta alt sinir = Hub 1 + 11x0,9 + 2x1,2 + 1,0 + 5x1,5 + 18x0,15 = 24,5.
        Check("usta alt sinir elle hesapla ayni", Near(vMin, 24.5f, 0.01f), vMin.ToString("F2"));
        // Hedefle kesisim: alt uc hedef bandinin icinde; ust uc bandi asar (belgede acik konu, 3E).
        Check("usta tahmini 20-30 bandiyla kesisir", vMin <= RunLayout.TargetVeteranMax && vMax >= RunLayout.TargetVeteranMin);
        Check("ilk oynayis tahmini 40-70 bandiyla kesisir", nMin <= RunLayout.TargetNewMax && nkMax >= RunLayout.TargetNewMin);
        Check("ilk oynayis alt ucu 40 dk'nin ustunde", nMin >= RunLayout.TargetNewMin, nMin.ToString("F1"));
        Check("oldur dali her zaman daha uzun", vkMin > vMin && nkMax > nMax);
    }

    // ───────────────────────── 29 ─────────────────────────
    private static void ElitCarpani()
    {
        // denge-1-tur.md bant tablosu: elit standardin x1,8'i. Calisma aninda profil x sinif carpani (V3 elit).
        // EnemyClassTuning bagimlilik zinciri genis (OverhaulHarness'te derlenir); burada V3 dizisi kaynaktan okunur.
        string tuning = File.ReadAllText(Path.Combine(Kok(), "Assets", "_Project", "Scripts", "Enemy", "Brain", "EncounterDensity.cs"));
        Match v3 = Regex.Match(tuning, @"healthMultiplierV3 = \{ ([0-9.]+)f, ([0-9.]+)f");
        Check("EnemyClassTuning.healthMultiplierV3 okundu", v3.Success);
        float sinif = v3.Success ? float.Parse(v3.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : 1.15f;
        Eq("V3 elit sinif can carpani 1,15", true, Near(sinif, 1.15f));
        string dir = Path.Combine(Kok(), "Assets", "_Project", "ScriptableObjects", "Enemies", "Elite");
        string[] files = Directory.GetFiles(dir, "Elite_*_Default.asset");
        Eq("11 elit profili", 11, files.Length);
        foreach (string f in files)
        {
            float hp = float.Parse(Regex.Match(File.ReadAllText(f), @"\n  healthMultiplier: ([0-9.]+)").Groups[1].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            float toplam = hp * sinif;
            Check("elit x1,8 (+-0,1): " + Path.GetFileNameWithoutExtension(f), toplam >= 1.7f && toplam <= 1.9f, toplam.ToString("F3"));
        }
    }

    // ───────────────────────── 30 ─────────────────────────
    private static void KosuVerisi()
    {
        string p = Path.Combine(Kok(), "Assets", "_Project");
        Dictionary<string, string> rooms = Directory.GetFiles(Path.Combine(p, "ScriptableObjects", "Rooms"), "*.asset.meta", SearchOption.AllDirectories)
            .ToDictionary(m => Regex.Match(File.ReadAllText(m), @"guid: ([0-9a-f]{32})").Groups[1].Value, m => m.Substring(0, m.Length - 5));
        string chapter = File.ReadAllText(Path.Combine(p, "Resources", "RouteChapter.asset")).Replace("\r\n", "\n");

        List<string> Liste(string pattern)
        {
            Match m = Regex.Match(chapter, pattern + @"\n((?:\s+- \{fileID: \d+, guid: [0-9a-f]{32}, type: 2\}\n)+)");
            return m.Success ? Regex.Matches(m.Groups[1].Value, @"guid: ([0-9a-f]{32})").Select(x => x.Groups[1].Value).ToList() : new List<string>();
        }
        RunRoomKind Tur(string guid)
        {
            string t = File.ReadAllText(rooms[guid]);
            int enc = int.Parse(Regex.Match(t, @"\n  encounterType: (\d)").Groups[1].Value);
            bool boss = Regex.Match(t, @"\n  isBossRoom: (\d)").Groups[1].Value == "1";
            return RunLayout.KindOf(enc, boss);
        }
        string Ilk(string pattern) => Regex.Match(chapter, pattern + @" \{fileID: \d+, guid: ([0-9a-f]{32})").Groups[1].Value;

        List<string> common = Liste(@"\n  commonRooms:");
        Check("ortak bolum odalari var", common.Count > 0 && common.All(rooms.ContainsKey), common.Count.ToString());
        if (common.Count == 0 || !common.All(rooms.ContainsKey)) return;
        List<string> diff = RunLayout.Check(common.Select(Tur).ToList(), RunLayout.Common, "ortak");
        Check("ortak bolum kaliba uyar", diff.Count == 0, string.Join(" | ", diff));
        Eq("ortak bolumun sonu form secimi odasi", Ilk(@"\n  formChoiceBossRoom:"), common[common.Count - 1]);
        Check("ortak bolumde test odasi yok", common.All(g => Path.GetFileName(rooms[g]).IndexOf("Test", StringComparison.OrdinalIgnoreCase) < 0));

        foreach (string rota in new[] { "human", "demon" })
        {
            Match blok = Regex.Match(chapter, @"\n  " + rota + @":\n((?:    .*\n)+)");
            string b = "\n" + blok.Groups[1].Value;
            List<string> r = Regex.Match(b, @"\n    rooms:\n((?:    - .*\n)+)").Groups[1].Value
                .Split('\n').Where(x => x.Contains("guid:")).Select(x => Regex.Match(x, @"guid: ([0-9a-f]{32})").Groups[1].Value).ToList();
            Check(rota + ": rota odalari var", r.Count > 0 && r.All(rooms.ContainsKey));
            if (!r.All(rooms.ContainsKey)) continue;
            List<string> d = RunLayout.Check(r.Select(Tur).ToList(), RunLayout.Route, rota);
            Check(rota + ": rota kaliba uyar", d.Count == 0, string.Join(" | ", d));
            string parent = Regex.Match(b, @"\n    parentBossRoom: \{fileID: \d+, guid: ([0-9a-f]{32})").Groups[1].Value;
            Check(rota + ": ebeveyn bossu boss odasi", rooms.ContainsKey(parent) && Tur(parent) == RunRoomKind.Boss);
        }

        // Yer tutucu boss'lar: veride "(yer tutucu)" yazar ve boss bandinda (40-60 kilic vurusu ~ 23 can/vurus; mini boss 25-35).
        string yt = Path.Combine(p, "ScriptableObjects", "Enemies", "YerTutucu");
        string[] ytf = Directory.GetFiles(yt, "*.asset");
        Eq("3 yer tutucu boss (mini boss Ors Parcasi oldu, Hat 3A)", 3, ytf.Length);
        foreach (string f in ytf)
        {
            string t = File.ReadAllText(f);
            string ad = Regex.Unescape(Regex.Match(t, "\n  enemyName: \"(.*)\"").Groups[1].Value);
            float can = float.Parse(Regex.Match(t, @"\n  maxHealth: ([0-9.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            float hasar = float.Parse(Regex.Match(t, @"\n  damage: ([0-9.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            bool mini = Regex.Match(t, @"\n  combatClass: (\d)").Groups[1].Value == "2";
            float vurus = can / 23.3f;
            // Hat 3F: senaryosu baglanan boss (profilde v3Script != 0) artik yer tutucu degildir; gercek adini tasir.
            string prof = Regex.Match(t, @"\n  bossProfile: \{fileID: \d+, guid: ([0-9a-f]{32})").Groups[1].Value;
            bool scripted = HasBossScript(p, prof);
            Check("yer tutucu adi: " + ad, scripted ? !ad.Contains("yer tutucu") : ad.EndsWith("(yer tutucu)"));
            Check("vurus bandi: " + ad, mini ? vurus >= 25f && vurus <= 35f : vurus >= 40f && vurus <= 60f, vurus.ToString("F1"));
            Check("hasar 15-30: " + ad, hasar >= 15f && hasar <= 30f, hasar.ToString());
        }
    }

    private static bool HasBossScript(string assets, string guid)
    {
        if (string.IsNullOrEmpty(guid)) return false;
        foreach (string m in Directory.GetFiles(Path.Combine(assets, "ScriptableObjects", "Bosses"), "*.asset.meta"))
        {
            if (!File.ReadAllText(m).Contains("guid: " + guid)) continue;
            Match v = Regex.Match(File.ReadAllText(m.Substring(0, m.Length - 5)), @"\n  v3Script: (\d+)");
            return v.Success && v.Groups[1].Value != "0";
        }
        return false;
    }

    private static string Kok()
    {
        // out/ -> OmurgaHarness/ -> Tools/ -> kok
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
    }
}
