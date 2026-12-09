using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

// K22 (Docs/design/kaynak-kod-inceleme-kalan-k-plani-2026-12-09.md "K22 — Kayit kimligi"): kalici silah kimligi ve
// v3 -> v4 kayit gocu. Eski kayitlar JSON metni olarak verilir.
// Not: JsonUtility bu harness'te calistirilamaz (yerel cagri). Yerine System.Text.Json alanlarla (IncludeFields) kullanilir:
// eksik anahtar kurucu degerini korur, bilinmeyen anahtar yok sayilir (JsonUtility ile ayni davranis). Gercek JsonUtility
// gidis-donusu Unity'deki kayit gocu oyun denemesinde (AstralGameplayPlaytest) dogrulanir.
public static partial class Program
{
    private static readonly JsonSerializerOptions K22JsonOptions = new JsonSerializerOptions
    {
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private static SaveData K22Parse(string json) { return JsonSerializer.Deserialize<SaveData>(json, K22JsonOptions); }
    private static string K22Write(SaveData d) { return JsonSerializer.Serialize(d, K22JsonOptions); }
    private static string K22Hash(string s) { return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))); }

    /// <summary>SaveManager.Load yolu: okunan kayit butunluk adimindan (ilerleme blogu, eski seviye esitlemesi) sonra tasinir.</summary>
    private static SaveData K22Load(string json, out List<string> notices)
    {
        SaveData d = K22Parse(json);
        d.EnsureProgressionState();
        WeaponProgressionService.SyncLegacyWeaponState(d, false);
        notices = SaveMigrations.Apply(d);
        return d;
    }

    // Gercekci v3 kaydi (JsonUtility'nin yazdigi alan adlari): +15 Mitik Yetim Celik (Yemin + eski uzmanlasma), Efsanevi Igne
    // (Yemin), Dikilitas kusanili, iki ebeveyn silahi (Annenin Kilici Alinan ve Verilen ayri satir; Babanin Boynuzu Verilen),
    // dukkan stogu ve gunluk alimlar, Bestekar bestesi, TempoPedia silah bayraklari ve okunan satir.
    private const string K22V3Json = @"{
  ""saveVersion"": 3,
  ""totalGold"": 1840,
  ""totalRunsPlayed"": 42,
  ""bestRoomReached"": 17,
  ""unlockedWeapons"": [""Starting Weapon"", ""Combo Dagger"", ""Dikilitaş"", ""Annenin Kilici (Alinan)"", ""Annenin Kilici (Verilen)"", ""Babanin Boynuzu (Verilen)"", ""Fay Hattı""],
  ""equippedWeaponName"": ""Dikilitaş"",
  ""weaponUpgrades"": [
    { ""weaponName"": ""Starting Weapon"", ""upgradeLevel"": 15 },
    { ""weaponName"": ""Combo Dagger"", ""upgradeLevel"": 11 },
    { ""weaponName"": ""Dikilitaş"", ""upgradeLevel"": 7 },
    { ""weaponName"": ""Annenin Kilici (Alinan)"", ""upgradeLevel"": 4 },
    { ""weaponName"": ""Annenin Kilici (Verilen)"", ""upgradeLevel"": 9 },
    { ""weaponName"": ""Babanin Boynuzu (Verilen)"", ""upgradeLevel"": 2 }
  ],
  ""weaponSpecializations"": [ { ""weaponName"": ""Starting Weapon"", ""specializationChoiceId"": ""keskin_kenar"" } ],
  ""persistentResourceWallet"": { ""entries"": [ { ""resourceType"": 0, ""amount"": 1840 } ] },
  ""weaponProgressionState"": { ""entries"": [
    { ""weaponName"": ""Starting Weapon"", ""highestUpgradeLevel"": 15, ""highestMilestoneLevel"": 15, ""failureCount"": 9, ""rarity"": ""Mitik"", ""oathId"": ""sword_oath_parry"", ""legacyOathId"": ""keskin_kenar"" },
    { ""weaponName"": ""Combo Dagger"", ""highestUpgradeLevel"": 11, ""highestMilestoneLevel"": 10, ""failureCount"": 4, ""rarity"": ""Efsanevi"", ""oathId"": ""dagger_oath_dash"", ""legacyOathId"": """" },
    { ""weaponName"": ""Dikilitaş"", ""highestUpgradeLevel"": 8, ""highestMilestoneLevel"": 6, ""failureCount"": 3, ""rarity"": ""Destansi"", ""oathId"": """", ""legacyOathId"": """" },
    { ""weaponName"": ""Annenin Kilici (Verilen)"", ""highestUpgradeLevel"": 9, ""highestMilestoneLevel"": 8, ""failureCount"": 1, ""rarity"": ""Efsanevi"", ""oathId"": """", ""legacyOathId"": """" }
  ] },
  ""heroForm"": ""Human"",
  ""saveSeed"": 918273,
  ""dayIndex"": 41,
  ""shopStockDay"": 41,
  ""shopPurchasedSlots"": [""d1:2"", ""s0:1""],
  ""inventory"": { ""entries"": [ { ""itemId"": ""ham_demir"", ""count"": 12 }, { ""itemId"": ""tavlama_tasi"", ""count"": 3 } ] },
  ""composer"": { ""alternates"": [""kalip_a:H,L,H""], ""suites"": [""Sword|sokul,karsilik,duraksama""] },
  ""pedia"": { ""schema"": 1, ""counts"": [ { ""id"": ""parry"", ""count"": 20 } ],
               ""flags"": [""weapon:Starting Weapon"", ""weapon:Combo Dagger"", ""weapon:Dikilitaş"", ""seen:Enemy_Melee"", ""form:Human""],
               ""readLines"": [""silah:Combo Dagger#0""] }
}";

    // Gercekci v2 kaydi: tarihi alias ("Test Weapon" -> Dikilitas) ve eski ozel yuva.
    private const string K22V2Json = @"{
  ""saveVersion"": 2,
  ""totalGold"": 321,
  ""unlockedWeapons"": [""Starting Weapon"", ""Test Weapon"", ""Combo Dagger""],
  ""equippedWeaponName"": ""Test Weapon"",
  ""weaponUpgrades"": [ { ""weaponName"": ""Test Weapon"", ""upgradeLevel"": 12 }, { ""weaponName"": ""Combo Dagger"", ""upgradeLevel"": 2 } ],
  ""weaponProgressionState"": { ""entries"": [
    { ""weaponName"": ""Test Weapon"", ""highestUpgradeLevel"": 12, ""highestMilestoneLevel"": 12, ""failureCount"": 6, ""rarity"": ""Mitik"", ""oathId"": ""gs_oath_clash"", ""legacyOathId"": """" }
  ] },
  ""saveSeed"": 4242,
  ""shopPurchasedSlots"": [""d0:1"", ""s0:1"", ""s1:2""]
}";

    /// <summary>Silah basina butun ilerleme (kimlikle okunur; gocten once eski adlar da ayni kimlige cozulur).</summary>
    private static string K22Digest(SaveData d, IEnumerable<string> extraKeys = null)
    {
        var sb = new StringBuilder();
        IEnumerable<string> keys = WeaponIds.All;
        if (extraKeys != null) keys = keys.Concat(extraKeys);
        foreach (string id in keys)
        {
            WeaponProgressionEntry e = d.weaponProgressionState.FindEntry(id);
            sb.Append(id).Append(':').Append(d.OwnsWeapon(id) ? "own" : "-").Append(",+").Append(d.GetWeaponLevel(id))
              .Append(",spec=").Append(d.GetWeaponSpecializationChoice(id));
            if (e != null)
                sb.Append(",r=").Append(e.rarity).Append(",o=").Append(e.oathId).Append(",lo=").Append(e.legacyOathId)
                  .Append(",f=").Append(e.failureCount).Append(",m=").Append(e.highestMilestoneLevel).Append(",h=").Append(e.highestUpgradeLevel);
            sb.Append('\n');
        }
        sb.Append("eq=").Append(WeaponKeyResolver.Resolve(d.equippedWeaponName));
        sb.Append(";gold=").Append(d.totalGold).Append(";runs=").Append(d.totalRunsPlayed).Append(";day=").Append(d.dayIndex).Append(',').Append(d.shopStockDay);
        sb.Append(";slots=").Append(string.Join(",", d.shopPurchasedSlots));
        sb.Append(";inv=").Append(string.Join(",", d.inventory.entries.Select(x => x.itemId + "=" + x.count)));
        sb.Append(";suites=").Append(string.Join(",", d.composer.suites)).Append(";alt=").Append(string.Join(",", d.composer.alternates));
        sb.Append(";flags=").Append(string.Join(",", d.pedia.flags.Select(f => f != null && f.StartsWith("weapon:") ? "weapon:" + WeaponKeyResolver.Resolve(f.Substring(7)) : f)));
        sb.Append(";read=").Append(string.Join(",", d.pedia.readLines)).Append(";form=").Append(d.heroForm).Append(";seed=").Append(d.saveSeed);
        return sb.ToString();
    }

    // ───────────────────────── K22-1 ─────────────────────────
    private static void KararK22Kimlikler()
    {
        Eq("16 kimlik", 16, WeaponIds.All.Length);
        Eq("kimlikler benzersiz", 16, WeaponIds.All.Distinct().Count());
        Check("kimlik bicimi w_[a-z_] ve sabit tabloda", WeaponIds.All.All(id => id.StartsWith("w_") && id.All(ch => ch == '_' || (ch >= 'a' && ch <= 'z'))
            && WeaponKeyResolver.IsKnownId(id) && WeaponKeyResolver.Resolve(id) == id));

        // Silah assetlerindeki weaponName degerleri (2026-12-09 tabani) ve tarihi alias.
        var expect = new (string name, string id)[]
        {
            ("Starting Weapon", WeaponIds.YetimCelik), ("Combo Dagger", WeaponIds.Igne), ("Fay Hattı", WeaponIds.FayHatti),
            ("Kırık Akor", WeaponIds.KirikAkor), ("İkiz Kıymık", WeaponIds.IkizKiymik), ("Dikilitaş", WeaponIds.Dikilitas),
            ("Test Weapon", WeaponIds.Dikilitas), ("Son Çınlama", WeaponIds.SonCinlama), ("Önden Giden", WeaponIds.OndenGiden),
            ("Kalan İplik", WeaponIds.KalanIplik), ("Çöken Yıldız", WeaponIds.CokenYildiz), ("Birbirini Arayan", WeaponIds.BirbiriniArayan),
            ("Doğum Pençesi", WeaponIds.DogumPencesi), ("Annenin Kilici (Alinan)", WeaponIds.AnneninKiliciAlinan),
            ("Annenin Kilici (Verilen)", WeaponIds.AnneninKiliciVerilen), ("Babanin Boynuzu (Alinan)", WeaponIds.BabaninBoynuzuAlinan),
            ("Babanin Boynuzu (Verilen)", WeaponIds.BabaninBoynuzuVerilen),
        };
        foreach (var (name, id) in expect) Eq("alias '" + name + "'", id, WeaponKeyResolver.Resolve(name));
        Check("eski ad v3 sabitleriyle ayni", WeaponKeyResolver.Resolve(SaveMigrations.RetiredGreatsword) == WeaponIds.Dikilitas
            && WeaponKeyResolver.Resolve(SaveMigrations.ReplacementGreatsword) == WeaponIds.Dikilitas);
        Check("her kimligin en az bir eski adi var", WeaponIds.All.All(id => WeaponKeyResolver.AliasesOf(id).Count >= 1));
        Check("ebeveyn Alinan/Verilen ayri kimlik", WeaponIds.AnneninKiliciAlinan != WeaponIds.AnneninKiliciVerilen
            && !WeaponKeyResolver.SameWeapon("Annenin Kilici (Alinan)", "Annenin Kilici (Verilen)")
            && !WeaponKeyResolver.SameWeapon("Babanin Boynuzu (Alinan)", "Babanin Boynuzu (Verilen)"));

        // Gorunen ad anahtar degildir (Alinan/Verilen ayni gorunen adi tasir: anahtar olsaydi iki silah birlesirdi).
        Check("gorunen ad cozulmez: Yetim Celik, Igne, Annenin Kilici", !WeaponKeyResolver.TryResolve("Yetim Çelik", out _)
            && !WeaponKeyResolver.TryResolve("İğne", out _) && !WeaponKeyResolver.TryResolve("Annenin Kılıcı", out _));
        Eq("bilinmeyen anahtar oldugu gibi", "Olmayan Silah", WeaponKeyResolver.Resolve("Olmayan Silah"));
        Check("bos/null anahtar bos ve hicbir seyle eslesmez", WeaponKeyResolver.Resolve(null) == "" && WeaponKeyResolver.Resolve("") == ""
            && !WeaponKeyResolver.SameWeapon(null, null) && !WeaponKeyResolver.SameWeapon("", ""));
        Check("buyuk/kucuk harf ayri (tahmin yok)", !WeaponKeyResolver.TryResolve("starting weapon", out _));

        // Calisma aninda yeni silah: ic ad kimligine baglanir; sabit tablo ezilemez.
        Check("yeni silah kaydi", WeaponKeyResolver.Register("w_k22_deneme_yeni", "K22 Deneme Yeni") && WeaponKeyResolver.Resolve("K22 Deneme Yeni") == "w_k22_deneme_yeni"
            && WeaponKeyResolver.KeyOf("w_k22_deneme_yeni", "K22 Deneme Yeni") == "w_k22_deneme_yeni");
        Check("sabit alias baska kimlige baglanamaz", !WeaponKeyResolver.Register("w_k22_sahte", "Combo Dagger") && WeaponKeyResolver.Resolve("Combo Dagger") == WeaponIds.Igne);
        Check("kimliksiz silah ic adla cozulur", WeaponKeyResolver.KeyOf("", "Combo Dagger") == WeaponIds.Igne && WeaponKeyResolver.KeyOf(null, "Olcu Kilici K22") == "Olcu Kilici K22");
        Check("yeni kayit varsayilani kimlikle", new SaveData().unlockedWeapons.SequenceEqual(new[] { WeaponIds.YetimCelik })
            && new SaveData().equippedWeaponName == WeaponIds.YetimCelik);
    }

    // ───────────────────────── K22-2 ─────────────────────────
    private static void KararK22GercekciGoc()
    {
        // Gocten onceki hal SaveManager'in butunluk adimindan sonraki haldir (eski seviye satirlari ilerleme satirina esitlenir).
        SaveData before = K22Parse(K22V3Json);
        before.EnsureProgressionState();
        WeaponProgressionService.SyncLegacyWeaponState(before, false);
        string digestBefore = K22Digest(before);

        SaveData d = K22Load(K22V3Json, out List<string> notices);
        Eq("v3 -> v4", 4, d.saveVersion);
        Eq("guncel surum 4", 4, SaveMigrations.CurrentVersion);
        Eq("cakismasiz kayitta oyuncu bildirimi yok", 0, notices.Count);
        Eq("her silahin ilerlemesi korunur (kimlikle okunan ozet ayni)", digestBefore, K22Digest(d));
        Eq("sahiplik kimlikle ve ayni sirada", string.Join(",", new[] { WeaponIds.YetimCelik, WeaponIds.Igne, WeaponIds.Dikilitas,
            WeaponIds.AnneninKiliciAlinan, WeaponIds.AnneninKiliciVerilen, WeaponIds.BabaninBoynuzuVerilen, WeaponIds.FayHatti }), string.Join(",", d.unlockedWeapons));
        Eq("kusanilan kimlikle", WeaponIds.Dikilitas, d.equippedWeaponName);
        Check("silah anahtarli butun alanlar kimlik", d.unlockedWeapons.All(WeaponKeyResolver.IsKnownId) && WeaponKeyResolver.IsKnownId(d.equippedWeaponName)
            && d.weaponUpgrades.All(e => WeaponKeyResolver.IsKnownId(e.weaponName)) && d.weaponSpecializations.All(e => WeaponKeyResolver.IsKnownId(e.weaponName))
            && d.weaponProgressionState.entries.All(e => WeaponKeyResolver.IsKnownId(e.weaponName))
            && d.pedia.flags.Where(f => f.StartsWith("weapon:")).All(f => WeaponKeyResolver.IsKnownId(f.Substring(7))));

        Eq("+15 korunur (kimlikle)", 15, d.GetWeaponLevel(WeaponIds.YetimCelik));
        Eq("+15 eski adla da okunur", 15, d.GetWeaponLevel("Starting Weapon"));
        WeaponProgressionEntry yc = d.weaponProgressionState.FindEntry(WeaponIds.YetimCelik);
        Check("Mitik, Yemin, eski uzmanlasma, sayaclar", yc != null && yc.weaponName == WeaponIds.YetimCelik && yc.rarity == "Mitik"
            && yc.oathId == "sword_oath_parry" && yc.legacyOathId == "keskin_kenar" && yc.failureCount == 9 && yc.highestMilestoneLevel == 15 && yc.highestUpgradeLevel == 15);
        Eq("uzmanlasma secimi korunur", "keskin_kenar", d.GetWeaponSpecializationChoice(WeaponIds.YetimCelik));
        WeaponProgressionEntry ig = d.weaponProgressionState.FindEntry("Combo Dagger");
        Check("Igne Efsanevi + Yemin", ig != null && ig.weaponName == WeaponIds.Igne && ig.rarity == "Efsanevi" && ig.oathId == "dagger_oath_dash" && d.GetWeaponLevel(WeaponIds.Igne) == 11);
        Check("Yemini olmayan silaha Yemin uydurulmaz", d.weaponProgressionState.FindEntry(WeaponIds.Dikilitas).oathId == ""
            && d.weaponProgressionState.FindEntry(WeaponIds.AnneninKiliciVerilen).oathId == "");

        // Ebeveyn: Alinan ve Verilen ayri satir, birlesmez.
        Check("Annenin Kilici Alinan +4, Verilen +9 ayri", d.GetWeaponLevel(WeaponIds.AnneninKiliciAlinan) == 4 && d.GetWeaponLevel(WeaponIds.AnneninKiliciVerilen) == 9
            && d.OwnsWeapon(WeaponIds.AnneninKiliciAlinan) && d.OwnsWeapon(WeaponIds.AnneninKiliciVerilen));
        Check("Babanin Boynuzu yalniz Verilen", d.OwnsWeapon(WeaponIds.BabaninBoynuzuVerilen) && !d.OwnsWeapon(WeaponIds.BabaninBoynuzuAlinan)
            && d.GetWeaponLevel(WeaponIds.BabaninBoynuzuVerilen) == 2);
        // Eski seviye satiri olup ilerleme satiri olmayan silaha (SyncLegacyWeaponState) satir kimlikle acilir, kopya olmaz.
        Check("ilerleme satirlari tekil ve kimlikli", d.weaponProgressionState.entries.Select(e => e.weaponName).Distinct().Count() == d.weaponProgressionState.entries.Count
            && d.weaponProgressionState.entries.All(e => WeaponKeyResolver.IsKnownId(e.weaponName)));

        // Silah disi alanlar: dukkan, gun, envanter, Bestekar, defter.
        Check("dukkan stogu ve gunluk alimlar ayni", d.shopPurchasedSlots.SequenceEqual(new[] { "d1:2", "s0:1" }) && d.shopStockDay == 41 && d.dayIndex == 41);
        Check("Bestekar bestesi (silah turu anahtari) ayni", d.composer.suites.SequenceEqual(new[] { "Sword|sokul,karsilik,duraksama" }) && d.composer.alternates.Count == 1);
        Check("defter silah bayraklari kimlikle, digerleri ayni", d.pedia.flags.SequenceEqual(new[] { "weapon:" + WeaponIds.YetimCelik, "weapon:" + WeaponIds.Igne,
            "weapon:" + WeaponIds.Dikilitas, "seen:Enemy_Melee", "form:Human" }));
        Check("defter okunan satiri (sayfa kimligi ic ad) degismez", d.pedia.readLines.SequenceEqual(new[] { "silah:Combo Dagger#0" }));
        Check("cuzdan ve altin ayni", d.totalGold == 1840 && d.persistentResourceWallet.GetAmount(ProgressionResourceType.Gold) == 1840);
        Check("goc izi: kaynak surum 3, cakisma yok, taninmayan yok", d.weaponKeyMigration.migratedFromVersion == 3
            && d.weaponKeyMigration.archivedUpgrades.Count == 0 && d.weaponKeyMigration.archivedProgression.Count == 0 && d.weaponKeyMigration.unknownKeys.Count == 0
            && d.weaponKeyMigration.report.Count == 1);

        // v2: tarihi alias ("Test Weapon") iki adimda (v3 Dikilitas, v4 kimlik) tasinir.
        SaveData v2 = K22Load(K22V2Json, out List<string> n2);
        WeaponProgressionEntry gs = v2.weaponProgressionState.FindEntry(WeaponIds.Dikilitas);
        Check("v2 -> v4 tek yuklemede", v2.saveVersion == 4 && n2.Count == 1 && n2[0].Contains("Dikilitaş"));
        Check("Test Weapon: sahiplik, kusanma, +12 Mitik, Yemin, sayac", v2.unlockedWeapons.SequenceEqual(new[] { WeaponIds.YetimCelik, WeaponIds.Dikilitas, WeaponIds.Igne })
            && v2.equippedWeaponName == WeaponIds.Dikilitas && v2.GetWeaponLevel(WeaponIds.Dikilitas) == 12 && gs != null && gs.weaponName == WeaponIds.Dikilitas
            && gs.rarity == "Mitik" && gs.oathId == "gs_oath_clash" && gs.failureCount == 6);
        Check("v2 eski ozel yuva kaymasi korunur", v2.shopPurchasedSlots.SequenceEqual(new[] { "d0:1", "s0:2" }));
        Check("eski adlar hicbir yerde kalmaz", !K22Write(v2).Contains("Test Weapon") && !K22Write(v2).Contains("Dikilitaş\""));
    }

    // ───────────────────────── K22-3 ─────────────────────────
    private static void KararK22TekrarVeGidisDonus()
    {
        SaveData d = K22Load(K22V3Json, out _);
        string json1 = K22Write(d), hash1 = K22Hash(json1);

        Check("ikinci Apply bos ve kayit ayni (JSON)", SaveMigrations.Apply(d).Count == 0 && K22Write(d) == json1);
        WeaponKeyMigration.Migrate(d); // adim dogrudan ikinci kez: idempotent
        Eq("goc adimi tekrar: hash ayni", hash1, K22Hash(K22Write(d)));

        SaveData reloaded = K22Load(json1, out List<string> n);
        string json2 = K22Write(reloaded);
        Check("yeniden yukleme: gecis istemez, bildirim yok", n.Count == 0 && reloaded.saveVersion == 4);
        Eq("gidis-donus hash", hash1, K22Hash(json2));
        Eq("gidis-donus ozet", K22Digest(d), K22Digest(reloaded));

        SaveData again = K22Load(K22V3Json, out _);
        Eq("ayni eski kayit iki kez: ayni sonuc (belirlenimci)", hash1, K22Hash(K22Write(again)));
        Check("eski ve yeni hash farkli (goc gercekten yazdi)", K22Hash(K22Write(K22Parse(K22V3Json))) != hash1);

        // Yedek: SaveManager goc oncesi save.v3.bak.json alir (SaveFileIO.Backup; mevcut yedek ezilmez). Gecici klasorde.
        string dir = Path.Combine(Path.GetTempPath(), "k22-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string save = Path.Combine(dir, "save.json"), bak = Path.Combine(dir, "save.v3.bak.json");
            File.WriteAllText(save, K22V3Json);
            bool first = SaveFileIO.Backup(save, bak);
            SaveFileIO.WriteAtomic(save, json1);
            bool second = SaveFileIO.Backup(save, bak);
            Check("goc oncesi yedek eski kaydin birebir kopyasi, ikinci yedek ezmez", first && !second && File.ReadAllText(bak) == K22V3Json
                && File.ReadAllText(save) == json1);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ───────────────────────── K22-4 ─────────────────────────
    private static void KararK22GorunenAd()
    {
        SaveData d = K22Load(K22V3Json, out _);
        // Silah assetinde displayNameTr "Dikilitaş" -> "Gök Taşı" olsa da anahtar (weaponId, weaponName) degismez.
        string keyBefore = WeaponKeyResolver.KeyOf(WeaponIds.Dikilitas, "Dikilitaş");
        Check("gorunen ad anahtara girmez", keyBefore == WeaponIds.Dikilitas && !WeaponKeyResolver.TryResolve("Gök Taşı", out _));
        Check("gorunen ad degisse de seviye ve nadirlik bulunur", d.GetWeaponLevel(keyBefore) == 7
            && d.weaponProgressionState.FindEntry(keyBefore).rarity == "Destansi" && d.OwnsWeapon(keyBefore));
        // Ic ad (weaponName) da degisse: kimlik ayni oldukca kayit bulunur; yeni ic ad kimlige baglanir (eski cagiranlar icin).
        string renamed = WeaponKeyResolver.KeyOf(WeaponIds.Dikilitas, "Dikilitas K22 Yeni Ic Ad");
        Check("ic ad degisimi: kimlikle bulunur", renamed == WeaponIds.Dikilitas && d.GetWeaponLevel(renamed) == 7);
        Check("ic ad degisimi: yeni adla soran eski cagiran da bulur", d.GetWeaponLevel("Dikilitas K22 Yeni Ic Ad") == 7);
        // Yazma yollari yeni satiri kimlikle acar; eski adla yazilsa da ayni satiri gunceller.
        d.SetWeaponLevel("Kırık Akor", 3);
        d.SetWeaponLevel(WeaponIds.KirikAkor, 4);
        Check("eski adla yazma kimlikli tek satir", d.weaponUpgrades.Count(e => WeaponKeyResolver.SameWeapon(e.weaponName, WeaponIds.KirikAkor)) == 1
            && d.weaponUpgrades.Single(e => e.weaponName == WeaponIds.KirikAkor).upgradeLevel == 4);
        WeaponProgressionEntry pe = d.weaponProgressionState.GetOrCreateEntry("Kalan İplik");
        Check("yeni ilerleme satiri kimlikle", pe.weaponName == WeaponIds.KalanIplik && d.weaponProgressionState.GetOrCreateEntry(WeaponIds.KalanIplik) == pe);
    }

    // ───────────────────────── K22-5 ─────────────────────────
    private static void KararK22CakismaVeBilinmeyen()
    {
        // Ayni silaha dusen iki eski satir (elle birlestirilmis ya da yarim kalmis kayit) + taninmayan silah (mod/ileri icerik).
        const string json = @"{
  ""saveVersion"": 3,
  ""unlockedWeapons"": [""Combo Dagger"", ""w_igne"", ""Dikilitaş"", ""Test Weapon"", ""Olmayan Silah""],
  ""equippedWeaponName"": ""Olmayan Silah"",
  ""weaponUpgrades"": [
    { ""weaponName"": ""Test Weapon"", ""upgradeLevel"": 5 },
    { ""weaponName"": ""Dikilitaş"", ""upgradeLevel"": 9 },
    { ""weaponName"": ""Olmayan Silah"", ""upgradeLevel"": 6 },
    { ""weaponName"": ""Combo Dagger"", ""upgradeLevel"": 8 },
    { ""weaponName"": ""w_igne"", ""upgradeLevel"": 8 }
  ],
  ""weaponSpecializations"": [ { ""weaponName"": ""Test Weapon"", ""specializationChoiceId"": ""eski_secim"" } ],
  ""weaponProgressionState"": { ""entries"": [
    { ""weaponName"": ""Test Weapon"", ""highestUpgradeLevel"": 5, ""highestMilestoneLevel"": 5, ""failureCount"": 7, ""rarity"": ""Destansi"", ""oathId"": ""gs_oath_eski"", ""legacyOathId"": ""eski_secim"" },
    { ""weaponName"": ""Dikilitaş"", ""highestUpgradeLevel"": 9, ""highestMilestoneLevel"": 8, ""failureCount"": 2, ""rarity"": ""Efsanevi"", ""oathId"": """", ""legacyOathId"": """" },
    { ""weaponName"": ""Combo Dagger"", ""highestUpgradeLevel"": 8, ""highestMilestoneLevel"": 8, ""failureCount"": 1, ""rarity"": ""Destansi"", ""oathId"": ""dagger_oath_dash"", ""legacyOathId"": """" },
    { ""weaponName"": ""w_igne"", ""highestUpgradeLevel"": 8, ""highestMilestoneLevel"": 7, ""failureCount"": 3, ""rarity"": ""Destansi"", ""oathId"": ""dagger_oath_cadence"", ""legacyOathId"": """" },
    { ""weaponName"": ""Olmayan Silah"", ""highestUpgradeLevel"": 6, ""rarity"": ""Destansi"", ""oathId"": ""bilinmeyen_yemin"" }
  ] },
  ""pedia"": { ""flags"": [""weapon:Combo Dagger"", ""weapon:w_igne"", ""weapon:Olmayan Silah""] }
}";
        SaveData d = K22Load(json, out List<string> notices);
        WeaponKeyMigrationState st = d.weaponKeyMigration;

        // Kural: en ileri kayit butun olarak kazanir (etkin nadirlik, sonra seviye). Dikilitas: Efsanevi +9 > Destansi +5.
        WeaponProgressionEntry gs = d.weaponProgressionState.FindEntry(WeaponIds.Dikilitas);
        Check("cakisma: en ileri kayit butun kalir (+9 Efsanevi, sayac 2)", d.GetWeaponLevel(WeaponIds.Dikilitas) == 9 && gs.rarity == "Efsanevi"
            && gs.failureCount == 2 && gs.highestMilestoneLevel == 8 && gs.weaponName == WeaponIds.Dikilitas);
        Check("cakisma: korunanin bos Yemini ayni silahin kaybeden satirindan tamamlanir (uydurulmaz)", gs.oathId == "gs_oath_eski" && gs.legacyOathId == "eski_secim");
        Eq("cakisma: tek uzmanlasma satiri tasinir", "eski_secim", d.GetWeaponSpecializationChoice(WeaponIds.Dikilitas));
        Check("cakisma: kaybeden satirlar silinmez, kenarda birebir", st.archivedUpgrades.Any(e => e.weaponName == "Test Weapon" && e.upgradeLevel == 5)
            && st.archivedProgression.Any(e => e.weaponName == "Test Weapon" && e.failureCount == 7 && e.rarity == "Destansi" && e.oathId == "gs_oath_eski"));

        // Esit ilerleme: zaten kimlikle yazilmis satir kazanir; farkli Yemin varsa korunanin Yemini gecerli, oteki arsivde.
        WeaponProgressionEntry ig = d.weaponProgressionState.FindEntry(WeaponIds.Igne);
        Check("esitlikte kimlikli satir kazanir, Yemini korunur", ig.weaponName == WeaponIds.Igne && ig.oathId == "dagger_oath_cadence" && ig.failureCount == 3
            && d.GetWeaponLevel(WeaponIds.Igne) == 8);
        Check("farkli Yeminli kaybeden arsivde, rapor satiri var", st.archivedProgression.Any(e => e.weaponName == "Combo Dagger" && e.oathId == "dagger_oath_dash")
            && st.report.Any(r => r.Contains("yemin 'dagger_oath_dash'")));
        Check("okuma yollari arsivi gormez (tekil satirlar)", d.weaponUpgrades.Count == 3 && d.weaponProgressionState.entries.Count == 3);
        Check("sahiplik kume: ayni silahin iki adi tek kimlik, rapor", d.unlockedWeapons.SequenceEqual(new[] { WeaponIds.Igne, WeaponIds.Dikilitas, "Olmayan Silah" })
            && st.report.Count(r => r.StartsWith("sahiplik")) == 2);
        Eq("cakisma bildirimi (tek)", 1, notices.Count);

        // Taninmayan anahtar yerinde ve dokunulmadan.
        WeaponProgressionEntry un = d.weaponProgressionState.FindEntry("Olmayan Silah");
        Check("taninmayan: seviye, ilerleme, Yemin, kusanma yerinde", d.GetWeaponLevel("Olmayan Silah") == 6 && un != null && un.weaponName == "Olmayan Silah"
            && un.oathId == "bilinmeyen_yemin" && d.equippedWeaponName == "Olmayan Silah" && d.pedia.flags.Contains("weapon:Olmayan Silah"));
        Check("taninmayan: listelenir ve raporlanir (bir kez)", st.unknownKeys.SequenceEqual(new[] { "Olmayan Silah" })
            && st.report.Count(r => r.Contains("taninmayan anahtar 'Olmayan Silah'")) == 1);
        Check("defter: ayni silahin iki bayragi tek", d.pedia.flags.SequenceEqual(new[] { "weapon:" + WeaponIds.Igne, "weapon:Olmayan Silah" }));

        // Tekrar: ne yeni rapor ne yeni arsiv.
        string snap = K22Write(d);
        WeaponKeyMigration.Migrate(d);
        Check("cakismali kayitta da goc tekrar calisinca ayni", K22Write(d) == snap);
        string snap2 = K22Write(K22Load(snap, out List<string> n2));
        Check("cakismali kayit gidis-donus ayni, bildirim tekrarlanmaz", snap2 == snap && n2.Count == 0);
    }

    // ───────────────────────── K22-6 ─────────────────────────
    private static void KararK22IleriSurum()
    {
        // v5 (bu build'den yeni) kayit: kimlikler ve bu build'in bilmedigi alan. Gecis yapilmaz, kayda dokunulmaz.
        const string future = @"{
  ""saveVersion"": 5,
  ""unlockedWeapons"": [""w_yetim_celik"", ""w_gelecek_silah"", ""Combo Dagger""],
  ""equippedWeaponName"": ""w_gelecek_silah"",
  ""weaponUpgrades"": [ { ""weaponName"": ""w_gelecek_silah"", ""upgradeLevel"": 3 } ],
  ""gelecekAlani"": { ""x"": 1 }
}";
        SaveData f = K22Parse(future);
        f.EnsureProgressionState();
        string before = K22Write(f);
        Check("ileri surum taninir, gecis istemez", SaveMigrations.IsFromFuture(f) && !SaveMigrations.NeedsMigration(f));
        Check("ileri surum: Apply dokunmaz (eski ad bile cevrilmez)", SaveMigrations.Apply(f).Count == 0 && K22Write(f) == before && f.saveVersion == 5
            && f.unlockedWeapons.Contains("Combo Dagger"));
        Check("ileri surum: okumalar yine calisir", f.OwnsWeapon(WeaponIds.Igne) && f.GetWeaponLevel("w_gelecek_silah") == 3);
        Check("v4 ileri sayilmaz, v5 sayilir", !SaveMigrations.IsFromFuture(new SaveData { saveVersion = 4 }) && SaveMigrations.IsFromFuture(new SaveData { saveVersion = 5 }));

        // Surum zinciri adim adim: v2 -> v3 (adlar) -> v4 (kimlik).
        SaveData chain = K22Parse(K22V2Json);
        chain.EnsureProgressionState();
        SaveMigrations.ApplyUpTo(chain, 3);
        Check("ApplyUpTo 3: ad tasindi, kimlik yok", chain.saveVersion == 3 && chain.equippedWeaponName == "Dikilitaş");
        SaveMigrations.Apply(chain);
        Check("sonra Apply: v4 kimlik", chain.saveVersion == 4 && chain.equippedWeaponName == WeaponIds.Dikilitas);

        SaveData fresh = new SaveData();
        SaveMigrations.InitializeNewSave(fresh);
        Check("yeni kayit v4 ve kimlikli, gecis istemez", fresh.saveVersion == 4 && fresh.unlockedWeapons.SequenceEqual(new[] { WeaponIds.YetimCelik })
            && fresh.equippedWeaponName == WeaponIds.YetimCelik && !SaveMigrations.NeedsMigration(fresh) && fresh.weaponKeyMigration.migratedFromVersion == 0);
        SaveData tooOld = K22Parse(@"{ ""saveVersion"": 1, ""unlockedWeapons"": [""Combo Dagger""] }");
        Check("cok eski (v1) kayit tasinmaz, adlara dokunulmaz", SaveMigrations.IsTooOld(tooOld) && SaveMigrations.Apply(tooOld).Count == 0
            && tooOld.unlockedWeapons.SequenceEqual(new[] { "Combo Dagger" }));
    }
}
