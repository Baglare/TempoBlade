using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K23 (-tbTekrar): rastgelelik kaynaklarinin yeniden oynatma olcumu. Ayni kosu uc odayla bes kez kurulur: iki kez ayni
/// tohumla, bir kez baska tohumla, iki kez tohumsuz (taban). Her geciste karsilasma bilesimi (dusman turu, elit),
/// dogus konumlari, kapi teklifleri (Muhurdar) ve ganimet ozetinin imzasi alinir ve karsilastirilir.
/// Kabul: ayni tohum ayni bilesimi ve ayni kapi tekliflerini verir. Konum ve ganimet OLCULUR ve raporlanir (kare suresine
/// bagli gorsel rastgelelik ayni UnityEngine.Random akisini tuketebildigi icin konum garantisi verilmez).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private sealed class TekrarSig
    {
        public readonly List<string> composition = new List<string>(), positions = new List<string>(), doors = new List<string>(), picks = new List<string>();
        public string loot = "", log = "";
    }

    private static string TkName(EnemyBase e) => e.name.Replace("(Clone)", "").Trim() + (e.IsElite ? "*" : "");

    private static IEnumerator TekrarPass(int? seed, string label, TekrarSig sig)
    {
        RunManager run = RunManager.Instance;
        RunManager.EncounterSeedPin = seed;
        RunRng.ReplaySeed = seed;
        RunReplayLog.Clear();
        run.ResetRunData();
        string[] rooms = { "Room_01.asset", "Room_02.asset", "Room_03.asset" };
        for (int i = 0; i < rooms.Length; i++)
        {
            foreach (EnemyBase old in Living()) old.TakeDamage(100000f);
            yield return Seconds(0.3);
            // Test akisinda kosu uc odadir: son odanin temizligi kosuyu bitirir (zafer ekrani). Sayac son odaya vardirilmaz.
            run.roomsCleared = i % 2;
            if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(100f, true); // T3 gorusu: kapi teklifi tam okunur
            yield return StartRoom(rooms[i], null);
            Player().currentHealth = Player().maxHealth;
            sig.positions.Add(rooms[i] + ":" + string.Join(";", Living().OrderBy(e => e.name).ThenBy(e => e.transform.position.x).ThenBy(e => e.transform.position.y)
                .Select(e => TkName(e) + "@" + e.transform.position.x.ToString("F1") + "," + e.transform.position.y.ToString("F1"))));
            // Butun dalgalar: temizlenene kadar dogan her dusman bir kez sayilir.
            var seen = new HashSet<EnemyBase>();
            var names = new List<string>();
            double until = EditorApplication.timeSinceStartup + 60.0;
            while (!RoomClear() && EditorApplication.timeSinceStartup < until)
            {
                foreach (EnemyBase e in Living()) if (seen.Add(e)) names.Add(TkName(e));
                foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
                Player().currentHealth = Player().maxHealth;
                yield return Seconds(0.2);
            }
            names.Sort(StringComparer.Ordinal);
            sig.composition.Add(rooms[i] + ":" + names.Count + ":" + string.Join(",", names));
            sig.picks.Add(rooms[i] + ":" + string.Join(",", RoomRng.Picks));
            yield return Seconds(1.0);
            NoPause("tekrar:" + label + ":" + i);
            sig.doors.Add(rooms[i] + ":" + string.Join("|", SealBoonRun.Doors.OrderBy(d => d.Key != null ? d.Key.name : "")
                .Select(d => (d.Key != null ? d.Key.name : "?") + "=" + d.Value.offer + "/" + SealBoonView.FarText(d.Value))));
        }
        sig.loot = string.Join(" | ", RunLootSummary.GetLines());
        sig.log = RunReplayLog.Lines.Count + " satir; " + (RunReplayLog.Lines.Count > 0 ? RunReplayLog.Lines[0] : "-");
        report["tekrar:" + label] = new Dictionary<string, object>
        {
            ["tohum"] = seed.HasValue ? (object)seed.Value : "yok",
            ["bilesim"] = sig.composition.Cast<object>().ToList(), ["konum"] = sig.positions.Cast<object>().ToList(),
            ["kapi"] = sig.doors.Cast<object>().ToList(), ["ganimet"] = sig.loot, ["kayit"] = sig.log
        };
    }

    private static string TkSame(List<string> a, List<string> b)
    {
        int same = 0;
        for (int i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] == b[i]) same++;
        return same + "/" + Math.Max(a.Count, b.Count) + " oda ayni";
    }

    private static IEnumerator TekrarScenario()
    {
        report["schema"] = "tb.tekrar/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null && RunManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null || RunManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        yield return F8();
        yield return Seconds(0.5);
        AstralSliceInputRig.Pair(Player().gameObject);

        var a1 = new TekrarSig(); var a2 = new TekrarSig(); var b = new TekrarSig(); var n1 = new TekrarSig(); var n2 = new TekrarSig();
        yield return TekrarPass(481516, "A1", a1);
        yield return TekrarPass(481516, "A2", a2);
        yield return TekrarPass(2342, "B", b);
        yield return TekrarPass(null, "tohumsuz1", n1);
        yield return TekrarPass(null, "tohumsuz2", n2);
        RunManager.EncounterSeedPin = null;
        RunRng.ReplaySeed = null;

        Check("k23:ayniTohumAyniKarsilasma", a1.composition.Count == 3 && a1.composition.SequenceEqual(a2.composition), TkSame(a1.composition, a2.composition));
        Check("k23:ayniTohumAyniKapiTeklifi", a1.doors.Count == 3 && a1.doors.SequenceEqual(a2.doors), TkSame(a1.doors, a2.doors) + " :: " + string.Join(" // ", a1.doors));
        Check("k23:kosuKaydiYazildi", a1.log.Contains("karsilasmaTohumu=481516") && a1.log.Contains("tekrarTohumu=481516") && a1.log.Contains("silah=")
            && a1.log.Contains("form=") && a1.log.Contains("build="), a1.log);
        // Olcum (kabul kosulu degil): rapora deger olarak yazilir.
        // Dogus noktasi SECIMI (tohumlu oda akisindan cekilen sira). Anlik konum ayri olculur: dusmanlar dogar dogmaz yurudugu
        // icin ornek alinan kare konumlari kosudan kosuya oynar; secim ise ayni tohumda ayni olmalidir.
        Check("k23:ayniTohumAyniDogusSecimi", a1.picks.Count == 3 && a1.picks.SequenceEqual(a2.picks) && a1.picks.Any(p => p.Contains(",")),
            TkSame(a1.picks, a2.picks) + " :: " + string.Join(" // ", a1.picks));
        Check("k23:olcum:farkliTohumDogusSecimi", true, TkSame(a1.picks, b.picks));
        Check("k23:olcum:ayniTohumKonum", true, TkSame(a1.positions, a2.positions));
        Check("k23:olcum:ayniTohumGanimet", true, (a1.loot == a2.loot ? "ayni" : "farkli") + " :: " + a1.loot + " <> " + a2.loot);
        Check("k23:olcum:farkliTohum", true, "bilesim " + TkSame(a1.composition, b.composition) + ", kapi " + TkSame(a1.doors, b.doors) + ", konum " + TkSame(a1.positions, b.positions));
        Check("k23:olcum:tohumsuzTaban", true, "bilesim " + TkSame(n1.composition, n2.composition) + ", kapi " + TkSame(n1.doors, n2.doors) + ", konum " + TkSame(n1.positions, n2.positions)
            + ", ganimet " + (n1.loot == n2.loot ? "ayni" : "farkli"));
        Check("senaryoBitti", true);
    }
}
