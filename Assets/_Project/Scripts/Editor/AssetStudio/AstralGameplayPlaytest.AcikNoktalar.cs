using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Son teslimden kalan kabul noktalari (-tbMuhur sonunda): Ors Donusu duvar hasarinin itilemeyen govdede verilmemesi,
/// super zirhli taahhut sirasinda Ors Donusu olcumu, olumle ayni karede sahne degisiminde dolayli oldurme odulu.
/// Sahne yeniden yuklendigi icin senaryonun EN SON adimidir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static EnemyBase AnSpawnAs(Vector2 at, string prefab, EnemyCombatClass cls)
    {
        EnemyBase e = SpawnDummy(at, prefab);
        if (e == null || e.enemyData == null) return e;
        EnemySO copy = Object.Instantiate(e.enemyData); // varliga dokunmadan sinif degistirilir
        copy.combatClass = cls;
        e.enemyData = copy;
        return e;
    }

    private static IEnumerator AcikNoktaChecks(PlayerCombat pc)
    {
        var probe = new KillProbe(pc.gameObject);
        try
        {
            SealBoonRun.ResetRun();
            Grant(BoonId.OrsDonusu);

            // 1) Itilemeyen govde: duvar yokken "duvar" hasari almaz (Boss zaten almiyordu; MiniBoss aliyordu).
            foreach (EnemyCombatClass cls in new[] { EnemyCombatClass.MiniBoss, EnemyCombatClass.Boss, EnemyCombatClass.Normal })
            {
                yield return KoClear();
                // Normal: karsilastirma (duvarli); itilir, yolu kesilir, hasar alir.
                EnemyBase e = AnSpawnAs((Vector2)pc.transform.position + new Vector2(1.3f, 0f), "Enemy_Melee", cls);
                yield return Seconds(0.3);
                if (e == null) { Check("kOrs:itilemeyen:" + cls, false, "dusman yok"); continue; }
                e.Stun(5f);
                GameObject wall = null;
                if (cls == EnemyCombatClass.Normal)
                {
                    wall = new GameObject("anDuvar");
                    wall.transform.position = (Vector2)e.transform.position + new Vector2(0.85f, 0f);
                    wall.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 4f);
                    Physics2D.SyncTransforms();
                }
                int id = ThreatBridge.EntityId(e);
                Vector2 from = e.transform.position;
                float hp0 = e.CurrentHealth;
                CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, e);
                yield return GameSeconds(0.7f);
                float moved = e != null ? Vector2.Distance(from, e.transform.position) : -1f;
                float hp1 = e != null ? e.CurrentHealth : -1f;
                string info = "sinif " + (e != null ? e.CombatClass.ToString() : "-") + ", ilerleme " + moved.ToString("F2") + " m, ikincil hasar "
                    + probe.Secondary(id) + ", can " + hp0.ToString("F0") + " -> " + hp1.ToString("F0");
                if (cls == EnemyCombatClass.Normal)
                    Check("kOrs:itilenDuvardaHasarAlir", e != null && e.CombatClass == EnemyCombatClass.Normal && probe.Secondary(id) == 1 && hp1 < hp0, info);
                else
                    Check("kOrs:itilemeyenDuvarHasariAlmaz:" + cls, e != null && e.CombatClass == cls && moved < 0.2f
                        && probe.Secondary(id) == 0 && Mathf.Abs(hp1 - hp0) < 0.01f, info);
                if (wall != null) Object.Destroy(wall);
            }

            // 2) Olcum: super zirhli taahhut sirasinda Ors Donusu (duvarli). Itme ve duvar hasari uygulanir; 0,4 sn
            // sersemletme 0,9 sn alti oldugu icin reddedilir (taahhut surer). Kosul olusmazsa "olculemedi" yazilir.
            yield return KoClear();
            EnemyBase b = SpawnDummy((Vector2)pc.transform.position + new Vector2(1.7f, 0f), "Enemy_Berserker");
            EnemyBrain brain = b != null ? b.GetComponent<EnemyBrain>() : null;
            bool measured = false, conforms = false;
            string armorInfo = "dusman ya da beyin yok";
            if (b != null && brain != null)
            {
                var wall = new GameObject("anDuvar2");
                wall.transform.position = (Vector2)b.transform.position + new Vector2(1.1f, 0f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 6f);
                Physics2D.SyncTransforms();
                float max = pc.maxHealth;
                double end = UnityEditor.EditorApplication.timeSinceStartup + 20;
                bool committed = false;
                while (UnityEditor.EditorApplication.timeSinceStartup < end && b != null && !b.IsDying)
                {
                    pc.currentHealth = max; // olcum boyunca oyuncu olmesin
                    if (brain.BrainState == EnemyBrainState.Commit && brain.ActiveMove != null && brain.ActiveMove.superArmor) { committed = true; break; }
                    yield return null;
                }
                if (committed && b != null)
                {
                    int id = ThreatBridge.EntityId(b);
                    string move = brain.CurrentMoveId;
                    Vector2 from = b.transform.position;
                    float hp0 = b.CurrentHealth;
                    int sec0 = probe.Secondary(id);
                    CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, b);
                    // Kural (EnemyBrain.AcceptStun): kisa sersemletme YALNIZ zirhli taahhut surerken reddedilir. Duvar denetimi
                    // itisten 0,28 sn sonra yapilir; o ana kadar hamle bitmisse (toparlanma) sersemletme kurala uygundur.
                    bool stunnedEver = false, stunnedWhileArmored = false, armoredPrev = true;
                    string stateAtStun = "-";
                    float until = Time.time + 0.7f;
                    while (Time.time < until && b != null && !b.IsDying)
                    {
                        pc.currentHealth = max;
                        if (b.IsStunned && !stunnedEver)
                        {
                            stunnedEver = true;
                            stunnedWhileArmored = armoredPrev;
                            stateAtStun = armoredPrev ? "zirhli taahhut" : "taahhut bitmis";
                        }
                        armoredPrev = brain.BrainState == EnemyBrainState.Commit && brain.ActiveMove != null && brain.ActiveMove.superArmor;
                        yield return null;
                    }
                    measured = b != null;
                    if (measured)
                    {
                        float moved = Vector2.Distance(from, b.transform.position);
                        int sec = probe.Secondary(id) - sec0;
                        bool blocked = EffectDamagePolicy.OrsWallApplies(moved, false);
                        // Kural: yol kesildiyse tam bir ikincil hasar; kesilmediyse hasar yok. Sersemletme zirhli taahhutte reddedilir.
                        conforms = (blocked ? sec == 1 && b.CurrentHealth < hp0 : sec == 0) && !stunnedWhileArmored;
                        armorInfo = "hamle " + move + ", ilerleme " + moved.ToString("F2") + " m, yol kesildi " + blocked + ", ikincil hasar " + sec
                            + ", can " + hp0.ToString("F0") + " -> " + b.CurrentHealth.ToString("F0") + ", sersemledi " + stunnedEver + " (" + stateAtStun + ")";
                    }
                }
                else armorInfo = "20 sn icinde super zirhli taahhut olusmadi (durum " + (brain != null ? brain.BrainState.ToString() : "-") + ")";
                Object.Destroy(wall);
            }
            Check("kOrs:superZirhliTaahhutOlculdu", measured, armorInfo);
            Check("kOrs:superZirhliTaahhutKuralaUyar", measured && conforms, armorInfo);

            // 3) Olumle ayni karede sahne degisimi: oyuncuya ait dolayli olum, sahne yuklenmeden once (ayni karenin sonunda)
            // bir kez odenir; yeni sahnede ikinci kez odenmez, bekleyen kayit kalmaz.
            // (a) olumden bir kare sonra yukleme: kare sonu odemesi araya girer, odul tam bir kez verilir.
            // (b) olumle ayni cagri icinde yukleme (araya LateUpdate girmeden): odul ya bir kez verilir ya da duser;
            //     hicbir durumda iki kez verilmez ve yeni sahnede gec odeme olmaz. Sonuc olcum olarak yazilir.
            for (int variant = 0; variant < 2; variant++)
            {
                pc = Player();
                yield return KoClear();
                SealBoonRun.ResetRun();
                EnemyBase d = SpawnDummy((Vector2)pc.transform.position + new Vector2(2f, 0f), "Enemy_Melee");
                yield return Seconds(0.3);
                string name = variant == 0 ? "kOldurme:olumdenSonrakiKaredeSahneDegisimi" : "kOldurme:olumleAyniKaredeSahneDegisimi";
                if (d == null) { Check(name, false, "dusman yok"); continue; }
                d.Stun(5f);
                for (int i = 0; i < 40 && d.IsAlive && d.CurrentHealth > 2f; i++) d.TakeSecondaryDamage(d.CurrentHealth - 1f, 0f, null);
                int id = ThreatBridge.EntityId(d);
                int indirect = 0;
                Action<CombatFact> count = f => { if (f.kind == CombatFactKind.IndirectKill && f.enemyId == id) indirect++; };
                CombatCore.AddFactListener(count);
                int pub0 = IndirectKillCredit.Published;
                d.TakeSecondaryDamage(1000f, 0f, pc.gameObject, DamageOwner.Player);
                bool diedNow = d == null || d.IsDying;
                if (variant == 0) { yield return null; yield return null; }
                int atCall = indirect;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                yield return null;
                yield return null;
                yield return Until(() => Player() != null && RoomManager.Instance != null, 30);
                for (int i = 0; i < 90; i++) yield return null;
                CombatCore.RemoveFactListener(count);
                int published = IndirectKillCredit.Published - pub0;
                bool ok = diedNow && indirect == 1 && published == 1; // iki varyantta da tam bir kez (ayni cagrida: yeni sahnede odenir)
                Check(name, ok, "oldu " + diedNow + ", dolayli oldurme olgusu: yuklemeden once " + atCall + ", sonunda " + indirect + "; yayimlanan " + published
                    + ", sahneyi asan kayit " + IndirectKillCredit.CarriedAcrossScene + " (" + IndirectKillCredit.LastSceneDecision + ")");
            }
        }
        finally
        {
            probe.Dispose();
        }
        SealBoonRun.ResetRun();
    }
}
