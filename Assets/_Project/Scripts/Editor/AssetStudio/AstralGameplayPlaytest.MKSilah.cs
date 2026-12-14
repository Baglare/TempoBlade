using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// M/K silah hatti (-tbMKSilah; M18, K20, K49). Yalniz izole kopya ve batchmode.
///  1) Her silah: gercek girdiyle (sol fare, serbest basis) kombo boyunca saldiri; adim, erisim, yay, bildirilen darbe,
///     gercek ilk isabet, klip, hiz, gorsel darbe ve sapmalar (egitim kuklasi). Agir silahlarda kombo ilerler mi (M18).
///  2) S11 Dikilitas Boyun Egmez: zincir acikken ardisik saldiri araligi kisalir; zincir 1 ve Efsanevi'de degismez.
///  3) S12 Fay Hatti: T2+ her uygun agir isabet artci; acilis vurusu, hafif vurus ve dusuk kademe dogurmaz; gercek girdi.
///  4) S13/S19 Ikiz Gecis: gercek yer degistirme, dokunulmazlik yalniz gecis suresince; kendi kacinmasi Kiymik vermez.
///  5) S14 Coken Yildiz: gardin yuttugu agir isabet ve aktif blok Sarsinti dogurur; dusuk kademe ve hafif vurus dogurmaz.
/// Mekanik saat degistirilmez; bu yalniz olcum ve denetimdir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private sealed class MksAttack
    {
        public PlayerAttackFeedbackData data;
        public float startAt;
        public float hitAt = -1f;
        public string clip = "-";
        public float speed;
        public float visual = -1f;
    }

    private static Dictionary<AnimationClip, AttackAnimationEntry> mksEntries;

    private static Dictionary<AnimationClip, AttackAnimationEntry> MksEntries()
    {
        if (mksEntries != null) return mksEntries;
        mksEntries = new Dictionary<AnimationClip, AttackAnimationEntry>();
        foreach (string guid in AssetDatabase.FindAssets("t:CombatAnimationSetSO"))
        {
            var set = AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (set == null || set.attacks == null) continue;
            foreach (AttackAnimationEntry e in set.attacks)
                if (e != null && e.clip != null && !mksEntries.ContainsKey(e.clip)) mksEntries[e.clip] = e;
        }
        return mksEntries;
    }

    private static Vector2 MksAim(PlayerCombat pc)
    {
        Vector2 a = pc.CurrentAimDirection;
        return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
    }

    /// <summary>
    /// Gercek girdiyle "count" saldiri (count &lt;= 0: kombo uzunlugu + 1, 3..5): her saldiri baslayana kadar sol fareye kisa
    /// araliklarla basilir (oyuncu gibi serbest basis; sonraki saldiri yasal anda girer). Olcumler "into" listesine eklenir.
    /// tempoTier &gt;= 0 ise her saldiridan once Tempo o kademeye kurulur.
    /// </summary>
    private static IEnumerator MksAttacks(PlayerCombat pc, Vector2 aim, int count, List<MksAttack> into, int tempoTier)
    {
        HeroAnimatorDriver driver = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        var entries = MksEntries();
        var byId = new Dictionary<int, MksAttack>();
        MksAttack last = null;
        Action<PlayerAttackFeedbackData> onStart = d =>
        {
            var a = new MksAttack { data = d, startAt = Time.time };
            byId[d.attackId] = a;
            into.Add(a);
            last = a;
        };
        Action<PlayerAttackHitFeedbackData> onHit = d =>
        {
            if (byId.TryGetValue(d.attackId, out MksAttack a) && a.hitAt < 0f) a.hitAt = Time.time;
        };
        pc.OnAttackStarted += onStart;
        pc.OnAttackHit += onHit;
        try
        {
            int done = 0;
            while (true)
            {
                int want = count > 0 ? count : (done > 0 && last != null ? Mathf.Clamp(last.data.comboLength + 1, 3, 5) : 5);
                if (done >= want) break;
                done++;
                if (tempoTier >= 0) KitCTempo(tempoTier);
                int before = into.Count;
                float guard = Time.time + 3f;
                while (into.Count == before && Time.time < guard)
                {
                    AstralSliceInputRig.PointAtGameplay((Vector2)pc.transform.position + aim * 3f);
                    // Tick once Flush, sonra adim calisir: ClickLeft(1) hic basilmaz (sonraki karede frame < frame+1 yanlis).
                    // Temas gibi 3 kare: iki Flush basili, sonra birakilir; yeni basis icin 4 kare beklenir. Erken basis
                    // girdi tamponuna (0,18 sn) duser, saldiri yasal anda baslar.
                    AstralSliceInputRig.ClickLeft(3);
                    for (int f = 0; f < 4; f++) yield return null;
                }
                if (into.Count == before) break;
                MksAttack cur = last;
                yield return null;
                yield return null;
                if (cur != null && driver != null && driver.clipPlayer != null)
                {
                    AnimationClip clip = driver.clipPlayer.CurrentClip;
                    cur.speed = driver.clipPlayer.CurrentClipSpeed;
                    cur.clip = clip != null ? clip.name : "yedek (Controller)";
                    if (clip != null && entries.TryGetValue(clip, out AttackAnimationEntry e) && cur.speed > 0.01f)
                        cur.visual = clip.length * e.impactNormalized / cur.speed;
                }
            }
            yield return GameSeconds(0.6f);
        }
        finally
        {
            pc.OnAttackStarted -= onStart;
            pc.OnAttackHit -= onHit;
            AstralSliceInputRig.ReleaseAll();
        }
    }

    private static IEnumerator MKSilahScenario()
    {
        report["schema"] = "tb.mk-silah/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        PlayerCombat pc = Player();
        if (pc == null || RoomManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        yield return StartRoom("Room_01.asset", null);
        yield return F8();
        yield return Seconds(0.5);
        pc = Player();
        AstralSliceInputRig.Pair(pc.gameObject);
        yield return KitClear();
        report["dilimKutuphanesi"] = AstralSlice.Active;

        // ───────────── 1) Silah basina erisim, adim zamanlari, temas - gorsel (egitim kuklasi) ─────────────
        var rows = new List<object>();
        report["silahlar"] = rows;
        var devVisual = new List<float>();
        float worstVisual = -1f;
        string worstVisualRow = "-";
        var devDeclared = new List<float>();
        Vector2 home = pc.transform.position;
        foreach (string weaponId in WeaponIds.All)
        {
            yield return KitClear();
            pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
            KitEquip(pc, weaponId, WeaponRarity.Normal);
            yield return GameSeconds(1.2f); // onceki silahin kombo penceresi kapansin
            Vector2 aim = MksAim(pc);
            KitTarget((Vector2)pc.transform.position + aim * 1.3f, "Enemy_Dummy");
            yield return Seconds(0.3);
            var attacks = new List<MksAttack>();
            // Kombonun tamami ve bir tur basi: kombo uzunlugu + 1 saldiri (3..5), tek akista.
            yield return MksAttacks(pc, aim, 0, attacks, 0);
            int len = attacks.Count > 0 ? Mathf.Max(1, attacks[0].data.comboLength) : 3;
            var steps = new List<int>();
            for (int i = 0; i < attacks.Count; i++)
            {
                MksAttack a = attacks[i];
                PlayerAttackFeedbackData d = a.data;
                float real = a.hitAt >= 0f ? a.hitAt - a.startAt : -1f;
                float interval = i > 0 ? a.startAt - attacks[i - 1].startAt : -1f;
                steps.Add(d.comboStep);
                if (a.visual >= 0f && real >= 0f)
                {
                    devVisual.Add(a.visual - real);
                    if (Mathf.Abs(a.visual - real) > worstVisual)
                    {
                        worstVisual = Mathf.Abs(a.visual - real);
                        worstVisualRow = weaponId + " adim " + d.comboStep + " (" + d.stepType + ", " + d.motion + "), klip " + a.clip
                            + ", hiz " + a.speed.ToString("F2") + ", gorsel " + a.visual.ToString("F3") + " - gercek " + real.ToString("F3");
                    }
                }
                if (real >= 0f && d.impactTime > 0.01f) devDeclared.Add(d.impactTime - real);
                rows.Add(new Dictionary<string, object>
                {
                    ["silah"] = weaponId, ["tur"] = d.weaponType.ToString(), ["adim"] = d.comboStep, ["adimSayisi"] = d.comboLength,
                    ["adimTuru"] = d.stepType.ToString(), ["hareket"] = d.motion.ToString(), ["erisim"] = d.range.ToString("F2"),
                    ["yay"] = d.arcAngle.ToString("F0"), ["sure"] = d.duration.ToString("F3"), ["oncekindenAralik"] = interval.ToString("F3"),
                    ["bildirilenDarbe"] = d.impactTime.ToString("F3"), ["gercekIsabet"] = real.ToString("F3"), ["klip"] = a.clip,
                    ["hiz"] = a.speed.ToString("F2"), ["gorselDarbe"] = a.visual.ToString("F3"),
                    ["gorselEksiGercek"] = a.visual >= 0f && real >= 0f ? (a.visual - real).ToString("F3") : "-",
                    ["bildirilenEksiGercek"] = real >= 0f ? (d.impactTime - real).ToString("F3") : "-"
                });
            }
            int maxStep = steps.Count > 0 ? steps.Max() : -1;
            Check("mksilah:kombo:" + weaponId, attacks.Count >= len && maxStep == len - 1,
                "adimlar " + string.Join(",", steps) + " / " + len + ", klipler " + string.Join(",", attacks.Select(x => x.clip)));
            yield return GameSeconds(0.4f);
        }
        string Stat(List<float> l)
        {
            if (l.Count == 0) return "ornek yok";
            var abs = l.Select(Mathf.Abs).OrderBy(x => x).ToList();
            return "n=" + l.Count + ", ortalama " + l.Average().ToString("F3") + " sn, |p50| " + abs[abs.Count / 2].ToString("F3")
                + ", en buyuk " + abs[abs.Count - 1].ToString("F3");
        }
        Check("mksilah:olcum:gorselEksiGercek", true, Stat(devVisual));
        report["gorselEnBuyukSapma"] = worstVisualRow;
        Check("mksilah:olcum:bildirilenEksiGercek", devDeclared.Count > 0 && devDeclared.Select(Mathf.Abs).Average() <= 0.04f, Stat(devDeclared));

        // ───────────── 2) S11 Dikilitas Boyun Egmez: toparlanma avantaji ─────────────
        yield return KitClear();
        pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
        Vector2 aimD = MksAim(pc);
        EnemyBase dummy = KitTarget((Vector2)pc.transform.position + aimD * 1.3f, "Enemy_Dummy");
        yield return Seconds(0.3);
        KitEquip(pc, WeaponIds.Dikilitas, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.ClashWon, dummy); KitCFact(CombatFactKind.ClashWon, dummy);
        DikilitasKit dk = DikilitasKit.TestActive;
        float legendMult = dk != null ? dk.AttackRecoveryMultiplier(Time.time, false) : -1f;
        KitEquip(pc, WeaponIds.Dikilitas, WeaponRarity.Mitik);
        dk = DikilitasKit.TestActive;
        KitCFact(CombatFactKind.ClashLost, dummy);
        KitCFact(CombatFactKind.ClashWon, dummy);
        float oneMult = dk != null ? dk.AttackRecoveryMultiplier(Time.time, false) : -1f;
        Check("mksilah:S11:zincir1VeEfsanevideYok", Mathf.Approximately(legendMult, 1f) && Mathf.Approximately(oneMult, 1f),
            "Efsanevi " + legendMult.ToString("F2") + ", zincir1 " + oneMult.ToString("F2"));

        IEnumerator Pair(List<MksAttack> into)
        {
            yield return GameSeconds(1.6f); // kombo bastan (pencere kapandi), ayni adim cifti olculsun
            pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
            yield return MksAttacks(pc, aimD, 2, into, 0);
        }
        KitCFact(CombatFactKind.ClashWon, dummy);
        bool open = dk != null && dk.TestMythicActive;
        var on = new List<MksAttack>();
        yield return Pair(on);
        bool stillOpen = dk != null && dk.TestMythicActive;
        KitCFact(CombatFactKind.ClashLost, dummy);
        var off = new List<MksAttack>();
        yield return Pair(off);
        float gapOn = on.Count >= 2 ? on[1].startAt - on[0].startAt : -1f;
        float gapOff = off.Count >= 2 ? off[1].startAt - off[0].startAt : -1f;
        report["s11"] = new Dictionary<string, object>
        {
            ["aralikZincirAcik"] = gapOn.ToString("F3"), ["aralikZincirKapali"] = gapOff.ToString("F3"),
            ["carpan"] = WeaponKitCatalog.Get(WeaponKitCatalog.Dikilitas).Require("mythic_recovery_mult"),
            ["adimlar"] = string.Join(",", on.Concat(off).Select(x => x.data.comboStep))
        };
        Check("mksilah:S11:zincirAcikkenSonrakiSaldiriErken", open && stillOpen && gapOn > 0f && gapOff > 0f && gapOn < gapOff - 0.05f,
            "acik " + open + "/" + stillOpen + ", aralik " + gapOn.ToString("F3") + " < " + gapOff.ToString("F3"));

        // ───────────── 3) S12 Fay Hatti: her uygun agir isabet artci ─────────────
        yield return KitClear();
        pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
        Vector2 aimF = MksAim(pc);
        EnemyBase fa = KitTarget((Vector2)pc.transform.position + aimF * 1.6f);
        yield return Seconds(0.3);
        float dmg = pc.GetEffectiveDamage();
        int atk = 900000;
        // Sentetik isabetler kitin "saldiri basina bir" kilidini canli saldiri kokunden (CurrentAttackRoot) okur. Onceki
        // gercek saldirinin seridi hala suruyorsa butun sentetik isabetler AYNI koku paylasir ve ikinci artci kilitlenir
        // (senaryo sizintisi, kural hatasi degil): serit bitene kadar bekle.
        yield return Until(() => pc.CurrentAttackRoot == 0, 3);
        Check("mksilah:S12:onceSeritBos", pc.CurrentAttackRoot == 0, pc.CurrentAttackRoot);
        FayHattiKit fk = FhFresh(pc, WeaponRarity.Destansi);
        KitCTempo(2);
        fk.HandleAttackHit(FhHit(pc, fa, ++atk, dmg, heavy: true));
        int opening = fk.ArtciCount;
        fk.HandleAttackHit(FhHit(pc, fa, ++atk, dmg, heavy: true));
        fk.HandleAttackHit(FhHit(pc, fa, ++atk, dmg, heavy: true));
        int twoHeavy = fk.ArtciCount;
        fk.HandleAttackHit(FhHit(pc, fa, ++atk, dmg));
        int afterLight = fk.ArtciCount;
        KitCTempo(1);
        fk.HandleAttackHit(FhHit(pc, fa, ++atk, dmg, heavy: true));
        int lowTier = fk.ArtciCount;
        Check("mksilah:S12:acilisVurusuArtciYok", opening == 0, opening);
        Check("mksilah:S12:herUygunAgirIsabetArtci", twoHeavy == 2, twoHeavy);
        Check("mksilah:S12:hafifVeDusukKademeArtciYok", afterLight == 2 && lowTier == 2, afterLight + " / " + lowTier);

        // Gercek girdi: Destansi T2, iki tam kombo (iki agir bitiris) kuklada.
        yield return KitClear();
        pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
        fk = FhFresh(pc, WeaponRarity.Destansi);
        yield return GameSeconds(1.2f);
        KitTarget((Vector2)pc.transform.position + aimF * 1.3f, "Enemy_Dummy");
        yield return Seconds(0.3);
        var fay = new List<MksAttack>();
        yield return MksAttacks(pc, aimF, 6, fay, 2);
        int heavyStarts = fay.Count(x => x.data.comboStep == x.data.comboLength - 1 && x.hitAt >= 0f);
        Check("mksilah:S12:gercekGirdiHerAgirBitirisArtci", fk != null && heavyStarts >= 2 && fk.ArtciCount >= heavyStarts,
            "agir isabetli bitiris " + heavyStarts + ", artci " + (fk != null ? fk.ArtciCount : -1) + ", adimlar " + string.Join(",", fay.Select(x => x.data.comboStep)));
        KitCTempo(0);

        // ───────────── 4) S13/S19 Ikiz Gecis ─────────────
        yield return KitClear();
        pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
        KitEquip(pc, WeaponIds.Igne, WeaponRarity.Normal);
        KitEquip(pc, WeaponIds.IkizKiymik, WeaponRarity.Efsanevi);
        var ik = KitCtl(pc).ActiveKit as IkizKiymikKit;
        PlayerController mover = pc.GetComponent<PlayerController>();
        Vector2 aimI = MksAim(pc);
        EnemyBase it = KitTarget((Vector2)pc.transform.position + aimI * 1.6f);
        yield return Seconds(0.3);
        Vector2 from = pc.transform.position;
        bool invulnBefore = mover.IsInvulnerable;
        int chargesBefore = ik != null ? ik.RulesState.Charges : -1;
        bool used = KitCtl(pc).TryAbilityForTest();
        var path = new List<Vector2>();
        bool allInvuln = true;
        bool selfDodgeIgnored = true;
        float travelStart = Time.time;
        bool published = false;
        while (mover.IsRelocating && Time.time - travelStart < 1f)
        {
            path.Add(pc.transform.position);
            allInvuln &= mover.IsInvulnerable;
            if (!published)
            {
                // Gecis sirasinda gelen "kacinma" (dokunulmazlikla savusan tehdit) Kiymik hakki vermemeli.
                KitBFact(CombatFactKind.Dodge, it);
                published = true;
                selfDodgeIgnored = ik != null && ik.RulesState.Charges == chargesBefore;
            }
            yield return new WaitForFixedUpdate();
        }
        float travel = Time.time - travelStart;
        yield return null;
        bool invulnAfter = mover.IsInvulnerable;
        Vector2 to = pc.transform.position;
        Check("mksilah:S13:gercekYerDegistirme", used && path.Count >= 2 && Vector2.Distance(from, to) > 1f,
            "ornek " + path.Count + ", yol " + Vector2.Distance(from, to).ToString("F2") + " m, sure " + travel.ToString("F3"));
        Check("mksilah:S19:dokunulmazlikYalnizGecis", !invulnBefore && allInvuln && !invulnAfter,
            "once " + invulnBefore + ", gecis " + allInvuln + ", sonra " + invulnAfter);
        Check("mksilah:S19:kendiKacinmasiKiymikVermez", published && selfDodgeIgnored, chargesBefore);
        yield return GameSeconds(0.4f);
        Check("mksilah:S13:varistaKesik", ik != null && ik.LastAbilityVictims >= 1 && ik.AbilitySecondCuts >= 1,
            ik != null ? ik.LastAbilityVictims + " / " + ik.AbilitySecondCuts : "kit yok");

        // ───────────── 5) S14 Coken Yildiz: garda inen agir vurus ─────────────
        yield return KitClear();
        pc.transform.position = new Vector3(home.x, home.y, pc.transform.position.z);
        KitEquip(pc, WeaponIds.CokenYildiz, WeaponRarity.Destansi);
        CokenYildizKit ck = KitCtl(pc).ActiveKit as CokenYildizKit;
        Vector2 aimC = MksAim(pc);
        Vector2 far = (Vector2)pc.transform.position + aimC * 6f;
        EnemyBase center = KitTarget(far);
        EnemyBase near = KitTarget(far + new Vector2(0f, 1.2f));
        yield return Seconds(0.3);
        PlayerAttackHitFeedbackData GuardHit(int id, bool heavy) => new PlayerAttackHitFeedbackData
        {
            attacker = pc.gameObject, enemy = center, hitPoint = center.transform.position, direction = aimC, healthDamage = 0f,
            attackMultiplier = heavy ? 1.25f : 1f, totalCounterMultiplier = 1f, isHeavyHit = heavy, attackId = id,
            damageMultiplier = heavy ? 1.25f : 1f, guardAbsorbed = true, targetClass = center.CombatClass
        };
        int cid = 910000;
        yield return Until(() => pc.CurrentAttackRoot == 0, 3);
        if (ck != null) ck.TestResetCounters();
        KitCTempo(2);
        float nearHp = near != null ? near.CurrentHealth : 0f;
        ck?.HandleAttackHit(GuardHit(++cid, true));
        int guardCount = ck != null ? ck.TestSarsintiGuardCount : -1;
        float basis = ck != null ? ck.TestLastSarsintiBasis : -1f;
        bool nearHurt = near != null && near.CurrentHealth < nearHp;
        Check("mksilah:S14:gardinYuttuguAgirIsabetSarsinti", guardCount == 1 && basis > 0f && nearHurt,
            "sarsinti " + guardCount + ", taban " + basis.ToString("F1") + ", cevre can " + nearHp.ToString("F1") + " -> " + (near != null ? near.CurrentHealth.ToString("F1") : "-"));
        ck?.HandleAttackHit(GuardHit(++cid, false));
        KitCTempo(0);
        ck?.HandleAttackHit(GuardHit(++cid, true));
        Check("mksilah:S14:hafifVeDusukKademeSarsintiYok", ck != null && ck.TestSarsintiGuardCount == 1, ck != null ? ck.TestSarsintiGuardCount : -1);

        // Aktif blok: canli agir saldiri sirasinda AttackBlocked olgusu (blok isabet olayi uretmez).
        KitCTempo(2);
        yield return GameSeconds(1.8f);
        int beforeBlock = ck != null ? ck.TestSarsintiGuardCount : -1;
        long blockedRoot = 0;
        float g = Time.time + 1.5f;
        while (blockedRoot == 0 && Time.time < g)
        {
            AstralSliceInputRig.PointAtGameplay((Vector2)pc.transform.position + aimC * 3f);
            AstralSliceInputRig.ClickLeft(3);
            for (int f = 0; f < 4 && blockedRoot == 0; f++)
            {
                yield return null;
                blockedRoot = pc.CurrentAttackRoot;
            }
        }
        AstralSliceInputRig.ReleaseAll();
        if (blockedRoot != 0)
            CombatCore.Publish(CombatFactKind.AttackBlocked, blockedRoot, 0f, 0, ThreatBridge.EntityId(center), ThreatBridge.QualityOf(center), center);
        Check("mksilah:S14:aktifBlokSarsinti", blockedRoot != 0 && ck != null && ck.TestSarsintiGuardCount == beforeBlock + 1,
            "kok " + blockedRoot + ", sarsinti " + beforeBlock + " -> " + (ck != null ? ck.TestSarsintiGuardCount : -1));
        KitCTempo(0);
        yield return GameSeconds(1.5f);
        yield return KitClear();
        Check("senaryoBitti", true);
    }
}
