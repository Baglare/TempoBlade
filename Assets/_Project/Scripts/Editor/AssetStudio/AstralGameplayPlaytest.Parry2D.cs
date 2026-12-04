using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Dalga 2 hat 2D (-tbParry2D): baglamsal savunma animasyonu oyunda. Piyade ve Duellocu gercek saldirir; oyuncu her
/// uyarida darbe anindan biraz once Parry'ye basar. Tutan her Parry / Kusursuz Parry icin surucunun sectigi hareket
/// saf eslesmeyle ayni olmali, klip dilimin AstralV2 setinden gelmeli, karsilama bolumu kural suresine sigmali.
/// Kural sayilari (ActionRules) senaryo boyunca degismez. Yalniz izole kopya ve batchmode (AstralGameplayPlaytest).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly List<(float at, EnemyBase source, bool heavy)> p2Pending = new List<(float, EnemyBase, bool)>();
    private static readonly List<CombatFact> p2Facts = new List<CombatFact>();
    /// <summary>Olgu anindaki saldiri yonu (surucu de o anda okur). Bir kare sonra okumak, zincirde dusmanin
    /// sonraki hamlesine gecmesiyle yanlis "beklenen" uretiyordu.</summary>
    private static readonly List<DefenseMotionClass> p2Motions = new List<DefenseMotionClass>();

    private static void P2OnFact(CombatFact f)
    {
        if (!f.IsPrimary) return;
        if (f.kind != CombatFactKind.Parry && f.kind != CombatFactKind.PerfectParry) return;
        p2Facts.Add(f);
        var subject = f.subject as EnemyBase;
        p2Motions.Add(subject != null ? HeroAnimatorDriver.MotionClass(subject.CurrentAttackMotion) : DefenseMotionClass.Other);
    }

    private static void P2OnTelegraph(EnemyAttackInfo i)
    {
        // Parry penceresi basistan sonra 0,18 sn; darbeden 0,09 sn once basilir (Kusursuz da olabilir).
        p2Pending.Add((Time.time + i.secondsUntilHit - 0.09f, i.source, i.heavy));
    }

    private static Dictionary<string, string> P2Rules()
    {
        var d = new Dictionary<string, string>();
        ActionRules r = CombatCore.Actions != null ? CombatCore.Actions.Rules : null;
        if (r == null) return d;
        foreach (FieldInfo f in typeof(ActionRules).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            d[f.Name] = System.Convert.ToString(f.GetValue(r), CultureInfo.InvariantCulture);
        return d;
    }

    private static IEnumerator Parry2DScenario()
    {
        report["schema"] = "tb.parry2d/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        yield return StartRoom("Room_01.asset", null);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        yield return F8();
        yield return Seconds(1.0);
        Check("yeniGorunumAcik", Look() != null && Look().Open);

        PlayerCombat p = Player();
        HeroAnimatorDriver driver = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        HeroWeaponSocket socket = Object.FindAnyObjectByType<HeroWeaponSocket>();
        CombatAnimationLibrarySO lib = CombatAnimationLibrarySO.Instance;
        Check("surucuVar", driver != null);
        // Karar B, 1. sart: klip yalniz gorsel; kok hareketi oynanis govdesine gecmez.
        Animator heroAnim = driver != null ? driver.GetComponentInChildren<Animator>(true) : null;
        Check("kokHareketiKapali", heroAnim != null && !heroAnim.applyRootMotion, heroAnim != null ? heroAnim.applyRootMotion.ToString() : "animator yok");
        Check("dilimKutuphanesi", lib != null && lib == CombatAnimationLibrarySO.SliceOverride, lib != null ? lib.name : "yok");
        WeaponType wt = p.currentWeapon != null ? p.currentWeapon.weaponType : WeaponType.Unknown;
        CombatAnimationSetSO set = lib != null ? lib.HeroSet(wt) : null;
        int defenses = set != null && set.defenses != null ? set.defenses.Count : 0;
        Check("setteSavunmaKlipleri", defenses >= DefenseAnimationMatch.Moves.Length, wt + ": " + defenses);
        Dictionary<string, string> rulesBefore = P2Rules();
        Check("kuralOkundu", rulesBefore.Count > 0, rulesBefore.Count);

        var rows = new List<object>();
        report["savunmalar"] = rows;
        var moves = new HashSet<string>();
        int matched = 0, mismatched = 0, notV2 = 0, overLimit = 0, generic = 0;
        p2Facts.Clear();
        p2Motions.Clear();
        p2Pending.Clear();
        CombatCore.AddFactListener(P2OnFact);

        string[] prefabs = { "Enemy_Melee", "Enemy_Duelist" };
        foreach (string name in prefabs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + name + ".prefab");
            Check("prefab:" + name, prefab != null);
            if (prefab == null) continue;
            Vector3 me = p.transform.position;
            GameObject go = Object.Instantiate(prefab, me + new Vector3(1.3f, 0.2f, 0f), Quaternion.identity);
            EnemyBase enemy = go.GetComponent<EnemyBase>();
            enemy.OnAttackTelegraphedDetailed += P2OnTelegraph;
            int shots = 0;
            for (double until = EditorApplication.timeSinceStartup + 40.0; EditorApplication.timeSinceStartup < until && enemy != null && !enemy.IsDying;)
            {
                AstralSliceInputRig.PointAtGameplay(enemy.transform.position);
                for (int i = p2Pending.Count - 1; i >= 0; i--)
                {
                    if (Time.time < p2Pending[i].at) continue;
                    if (!p2Pending[i].heavy) AstralSliceInputRig.ClickRight(2);
                    p2Pending.RemoveAt(i);
                }
                yield return null;
                if (p2Facts.Count == 0) continue;
                CombatFact f = p2Facts[0];
                DefenseMotionClass factMotion = p2Motions[0];
                p2Facts.RemoveAt(0);
                p2Motions.RemoveAt(0);
                yield return null; // surucu olguyu ayni karede isledi; bir kare sonra oku
                ThreatRecord r = f.threatId != 0 ? CombatCore.Threats.Get(f.threatId) : null;
                var ctx = new DefenseAnimContext
                {
                    kind = f.kind == CombatFactKind.PerfectParry ? DefenseAnimKind.PerfectParry : DefenseAnimKind.Parry,
                    weight = r == null ? DefenseWeightClass.Any : r.info.weight == ThreatWeight.Light ? DefenseWeightClass.Light : DefenseWeightClass.Heavy,
                    attackId = r != null ? r.info.attackKey : enemy.CurrentAttackId,
                    motion = factMotion,
                    enemyType = name.Substring(6),
                };
                if (r != null && r.info.isProjectile) ctx.kind = DefenseAnimKind.Deflect; // mermi saptirma: kurali yok, genel klip
                DefenseAnimationRule rule = lib != null ? DefenseAnimationMatch.Resolve(lib.DefenseRules, ctx) : null;
                string expected = rule != null ? rule.move : string.Empty;
                string got = driver != null ? driver.LastDefenseMove : "(surucu yok)";
                DefenseAnimationEntry entry = set != null && !string.IsNullOrEmpty(got) ? set.FindDefense(got, socket != null ? socket.CurrentAnimationKey : null) : null;
                string clipPath = entry != null && entry.clip != null ? AssetDatabase.GetAssetPath(entry.clip) : "";
                float active = entry != null && entry.clip != null ? entry.clip.length * (entry.activeEnd01 - driver.LastDefenseStart) / Mathf.Max(0.01f, driver.LastDefenseSpeed) : 0f;
                if (expected == got) matched++; else mismatched++;
                if (string.IsNullOrEmpty(expected)) generic++;
                if (!string.IsNullOrEmpty(got))
                {
                    moves.Add(got);
                    if (!clipPath.Contains("/AstralV2/") || entry.clip.name.IndexOf(got, System.StringComparison.Ordinal) < 0) notV2++;
                    if (active > driver.LastDefenseLimit + 1e-3f) overLimit++;
                }
                rows.Add(name + " " + f.kind + " " + ctx.attackId + " " + ctx.motion + "/" + ctx.weight + " -> beklenen '" + expected + "', surucu '" + got
                         + "', klip " + (entry != null && entry.clip != null ? entry.clip.name : "-") + ", hiz " + (driver != null ? driver.LastDefenseSpeed.ToString("F2") : "-")
                         + ", baslangic " + (driver != null ? driver.LastDefenseStart.ToString("F2") : "-") + ", karsilama " + active.ToString("F3") + "/" + (driver != null ? driver.LastDefenseLimit.ToString("F3") : "-") + " sn");
                if (!string.IsNullOrEmpty(got) && shots < 2)
                {
                    yield return GameSeconds(0.05f);
                    Shot("parry2d_" + name.Substring(6) + "_" + got + "_" + shots);
                    shots++;
                }
                if (moves.Count >= 3 && shots >= 2) break;
            }
            if (enemy != null)
            {
                enemy.OnAttackTelegraphedDetailed -= P2OnTelegraph;
                if (!enemy.IsDying) enemy.TakeDamage(100000f);
            }
            p2Pending.Clear();
            yield return Seconds(1.0);
        }
        CombatCore.RemoveFactListener(P2OnFact);

        Check("savunmaTuttu", rows.Count > 0, rows.Count);
        Check("baglamsalHareketSecildi", moves.Count > 0, string.Join(",", moves));
        Check("surucuSafEslesmeyleAyni", rows.Count > 0 && mismatched == 0, matched + " ayni, " + mismatched + " farkli");
        Check("klipDilimAstralV2", notV2 == 0, notV2);
        Check("karsilamaKuralSuresineSigar", overLimit == 0, overLimit);
        report["eslesmeYokGenelKlip"] = generic;

        Dictionary<string, string> rulesAfter = P2Rules();
        bool same = rulesAfter.Count == rulesBefore.Count;
        foreach (var kv in rulesBefore) same &= rulesAfter.TryGetValue(kv.Key, out string v) && v == kv.Value;
        Check("kuralSayilariDegismedi", same, rulesAfter.Count);

        // Iblis Eli (Dogum Pencesi): silah verisi, dukkan (1 altin) ve kendi V2 klip seti.
        const string demonId = "demonhand_dogum_pencesi";
        var demon = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetStudioBridge.WeaponSOFolderV2 + "/Weapon_Gen_" + demonId + ".asset");
        Check("iblisEli:veri", demon != null && demon.weaponType == WeaponType.DemonHand, demon != null ? demon.weaponType.ToString() : "yok");
        if (demon != null)
        {
            var db = AssetDatabase.LoadAssetAtPath<WeaponDatabase>("Assets/_Project/WeaponDatabase.asset");
            ShopStockSO stock = ShopStockSO.Load();
            Check("iblisEli:veritabaninda", db != null && db.GetWeaponByName(demon.weaponName) == demon);
            Check("iblisEli:dukkanda1Altin", stock != null && stock.weapons.Contains(demon) && demon.price == 1, demon.price);
        }
        CombatAnimationSetSO demonSet = lib != null ? lib.HeroSet(WeaponType.DemonHand) : null;
        int stances = 0;
        foreach (StanceKind k in new[] { StanceKind.Idle, StanceKind.Run, StanceKind.Parry })
        {
            var st = demonSet != null ? demonSet.FindStance(k) : null;
            if (st != null && st.clip != null && AssetDatabase.GetAssetPath(st.clip).Contains("/AstralV2/") && st.clip.name.Contains("DemonHand")) stances++;
        }
        Check("iblisEli:durusKlipleri", stances == 3, stances + "/3");
        int attacks = 0;
        foreach (AttackMotion m in new[] { AttackMotion.SlashRightToLeft, AttackMotion.SlashLeftToRight, AttackMotion.Slam })
        {
            var a = demonSet != null ? demonSet.FindAttack(m, null, -1) : null;
            if (a != null && a.clip != null && a.clip.name.Contains("DemonHand")) attacks++;
        }
        Check("iblisEli:saldiriKlipleri", attacks == 3, attacks + "/3");
        int demonDefenses = 0;
        foreach (string mv in DefenseAnimationMatch.Moves)
        {
            DefenseAnimationEntry d = demonSet != null ? demonSet.FindDefense(mv, null) : null;
            if (d != null && d.clip != null && d.clip.name.Contains("DemonHand")) demonDefenses++;
        }
        Check("iblisEli:karsilamaKlipleri", demonDefenses == DefenseAnimationMatch.Moves.Length, demonDefenses + "/" + DefenseAnimationMatch.Moves.Length);
        Check("senaryoBitti", true);
    }
}
