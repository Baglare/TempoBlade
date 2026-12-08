using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi menzilli hayaleti (asama 6, prototip 5): menzilli saldirida hayalet dusman degil, MERMIDIR. Tek mermili atis
/// hazirliginda (EnemyBrain.TryForeseeShot) gelecegin mermisi atistan once namludan cikip nisan yolunda gercek hiziyla
/// ucar: gercek merminin kademe penceresi kadar onundedir. Arkasinda soluk bir iz cizgisi kalir.
///  - Dash: atis yolunun uzerindeyken aticiya dogru atilan Dash yol boyunca aticinin dibine kadar uzar (govdelerden
///    gecer, en cok normal Dash'in PhaseStretchMax kati).
///  - Saldiri: hayalet mermiye kilic savurmak "onceden saptirir": gercek mermi namludan cikar cikmaz aticiya geri doner.
///    Aticinin kendisine vurmak yakin dovusteki gibi keser.
///  - Parry / Kanli Kabul: gorulen atisin mermisinde kusursuz pencere eki ve okuma (ShotReadSeconds icinde).
///  - Kehanet: muhur aticinin nisanini dondurur; adim atip yoldan cikilir.
/// Her atis en cok bir kez can verir. Yelpaze/halka atislari ve alan saldirilari henuz yok.
/// </summary>
public partial class OnseziSystem
{
    public static readonly Color ShotGhostColor = new Color(0.72f, 0.6f, 1f, 1f);
    /// <summary>Atis yolunun genisligi (yolun uzerinde sayilma), m.</summary>
    public const float RideLaneWidth = 1.0f;
    /// <summary>Atistan sonra merminin okunabildigi sure (Parry / Kanli Kabul).</summary>
    public const float ShotReadSeconds = 2f;
    /// <summary>Hayalet mermiye savurusun ulasma payi (m) ve aci payi (derece).</summary>
    public const float SwingReachPad = 0.6f;
    public const float SwingArcPad = 20f;

    public static int ShotGhosts { get; private set; }
    public static int Rides { get; private set; }
    public static int PreDeflectMarks { get; private set; }
    public static int PreDeflects { get; private set; }
    public static int ShotReads { get; private set; }
    public static int ForeseenCount => foreseen.Count;
    public static bool Foresees(EnemyBrain b) => b != null && foreseen.Contains(b);

    private static readonly HashSet<EnemyBrain> foreseen = new HashSet<EnemyBrain>();
    private static readonly Dictionary<EnemyBrain, ShotGhost> shotGhosts = new Dictionary<EnemyBrain, ShotGhost>();
    private static readonly Dictionary<EnemyBrain, float> shotSeenAt = new Dictionary<EnemyBrain, float>();
    private static readonly Dictionary<EnemyBrain, float> shotAt = new Dictionary<EnemyBrain, float>();
    private static readonly Dictionary<EnemyBrain, float> shotRewarded = new Dictionary<EnemyBrain, float>();
    // Onceden saptirma isareti: deger isaretlenen ATISIN planlanan anidir (shotAt). Tek mermili hazirlik tehdit acmadigi
    // icin mermi cikana kadar atisin kimligi "atici + planlanan an"dir; isaret yalniz o atisin mermisinde tuketilir (K01).
    private static readonly Dictionary<EnemyBrain, float> preDeflect = new Dictionary<EnemyBrain, float>();
    private static readonly List<EnemyBrain> shotDrop = new List<EnemyBrain>();

    /// <summary>Gorulen atisin namludan cikan mermisi: atisin planlanan ani ve merminin tehdit kimligi.</summary>
    private struct BoundShot
    {
        public float at;
        public int threatId;
    }
    // Aticinin son gorulen atisinin mermisi (cikinca baglanir) ve gorulen atislarin ucan mermilerinin tehdit kimlikleri (K02).
    private static readonly Dictionary<EnemyBrain, BoundShot> shotBound = new Dictionary<EnemyBrain, BoundShot>();
    private static readonly HashSet<int> foreseenShotThreats = new HashSet<int>();
    // Gorulen atisi planlanan andan once iptal olan aticilar: o atis mermi cikarmadi, kimligi baglanamayan mermi ona sayilmaz.
    private static readonly HashSet<EnemyBrain> shotCancelled = new HashSet<EnemyBrain>();

    /// <summary>Hazirlikta kilicin icinde kalan hayalet mermi: isaret adayi (taahhutte uygulanir, K04).</summary>
    private struct ShotCandidate
    {
        public EnemyBrain brain;
        public float shotAt;
        /// <summary>Atis, savurus taahhut edilmeden cikti: mermi burada bekler, taahhutte geri doner (yok olduysa donmez).</summary>
        public bool wasLaunched;
        public Projectile launched;
    }
    private static readonly List<ShotCandidate> pendingMarks = new List<ShotCandidate>();
    // Oyuncunun taahhut edilmemis savurusu (K04): kok, hazirlik anindaki savurus verisi ve adaylar.
    private static OnseziSwingGate swingGate;
    private static PlayerAttackFeedbackData pendingSwing;

    private static void ResetRanged()
    {
        ShotGhosts = 0;
        Rides = 0;
        PreDeflectMarks = 0;
        PreDeflects = 0;
        ShotReads = 0;
        foreseen.Clear();
        shotGhosts.Clear();
        shotSeenAt.Clear();
        shotAt.Clear();
        shotRewarded.Clear();
        preDeflect.Clear();
        shotBound.Clear();
        foreseenShotThreats.Clear();
        shotCancelled.Clear();
        ClearPendingSwing();
    }

    /// <summary>Oda / sahne degisti: atis okuma gecmisi ve isaretler atilir (sayaclar ve hayalet gorselleri kalir).</summary>
    private static void ClearRangedHistory()
    {
        shotSeenAt.Clear();
        shotAt.Clear();
        shotRewarded.Clear();
        preDeflect.Clear();
        shotBound.Clear();
        foreseenShotThreats.Clear();
        shotCancelled.Clear();
    }

    /// <summary>
    /// Atis gecmisinin temizligi (K03): aticisi yok olan ya da son gorulmesi okuma penceresini (ShotReadSeconds) gecmis
    /// kayitlar ve tehdit defterinden silinmis mermi kimlikleri. Isaretler kendi yasam dongusunde (PruneMarks) duser.
    /// </summary>
    private static void PruneRangedHistory(float now)
    {
        shotDrop.Clear();
        foreach (KeyValuePair<EnemyBrain, float> pair in shotSeenAt)
            if (pair.Key == null || now - pair.Value > ShotReadSeconds + HistorySlackSeconds) shotDrop.Add(pair.Key);
        foreach (EnemyBrain b in shotDrop)
        {
            shotSeenAt.Remove(b);
            shotAt.Remove(b);
            shotRewarded.Remove(b);
            shotBound.Remove(b);
            shotCancelled.Remove(b);
        }
        shotDrop.Clear();
        OnseziReadRules.ForgetClosedThreats(foreseenShotThreats, CombatCore.Threats, idScratch);
    }

    /// <summary>
    /// Isaretin yasam dongusu (K01): isaretlenen atis iptal olduysa (hazirlik planlanan andan once bitti), atici baska bir
    /// atisa gectiyse, oldu / yok olduysa ya da mermi payi dolduysa isaret duser. Boylece iptal edilen atisin isareti
    /// sonraki atisi ne bloke eder ne de ona tasinir. Kademe ve pencereden bagimsizdir (Onsezi kapansa da calisir).
    /// </summary>
    private static void PruneMarks()
    {
        if (preDeflect.Count == 0) return;
        float now = Time.time;
        shotDrop.Clear();
        foreach (KeyValuePair<EnemyBrain, float> pair in preDeflect)
        {
            EnemyBrain b = pair.Key;
            if (b == null || b.IsDying) { shotDrop.Add(b); continue; }
            bool preparing = b.TryForeseeShot(out _, out _, out _, out float left);
            if (!OnseziReadRules.ShotMarkAlive(pair.Value, preparing, now + left, now)) shotDrop.Add(b);
        }
        foreach (EnemyBrain b in shotDrop) preDeflect.Remove(b);
        shotDrop.Clear();
    }

    /// <summary>Gorulen atislari bulur, hayalet mermileri yurutur; gorunmeyenleri kaldirir.</summary>
    private static void UpdateRanged(int tier)
    {
        PruneMarks();
        foreseen.Clear();
        if (tier > 0)
        {
            float window = WindowFor(tier);
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (!(enemies[i] is EnemyBrain b) || b == null || b.IsDying) continue;
                if (!b.TryForeseeShot(out Vector2 origin, out Vector2 dir, out float speed, out float left)) continue;
                if (left <= 0f || left > window || dir.sqrMagnitude < 0.0001f) continue;
                foreseen.Add(b);
                shotCancelled.Remove(b); // gorulen hazirlik suruyor (ya da yeni atis goruldu)
                shotSeenAt[b] = Time.time;
                shotAt[b] = Time.time + left;
                if (!shotGhosts.TryGetValue(b, out ShotGhost g))
                {
                    g = ShotGhost.Make(b.name);
                    shotGhosts[b] = g;
                    ShotGhosts++;
                    Glimpse();
                    OnseziSound.Play(OnseziSound.Kind.EchoShot, 0.28f);
                }
                g.Show(origin, dir.normalized, speed, window, left);
            }
        }
        // Gorulen atis planlanan andan once bittiyse (iptal, sersemleme, baska hamle) mermi cikarmaz: isaretle (K02 yedegi).
        float nowTime = Time.time;
        foreach (KeyValuePair<EnemyBrain, float> pair in shotAt)
        {
            EnemyBrain shooter = pair.Key;
            if (shooter == null || foreseen.Contains(shooter) || nowTime >= pair.Value - OnseziReadRules.SameShotSeconds) continue;
            bool preparing = shooter.TryForeseeShot(out _, out _, out _, out float untilShot);
            if (!OnseziReadRules.ShotMarkAlive(pair.Value, preparing, nowTime + untilShot, nowTime)) shotCancelled.Add(shooter);
        }
        shotDrop.Clear();
        foreach (KeyValuePair<EnemyBrain, ShotGhost> pair in shotGhosts)
            if (pair.Key == null || !foreseen.Contains(pair.Key)) shotDrop.Add(pair.Key);
        foreach (EnemyBrain b in shotDrop)
        {
            shotGhosts[b].Destroy();
            shotGhosts.Remove(b);
        }
    }

    /// <summary>Hayalet merminin su anki yeri (oyun duzleminde); yoksa false.</summary>
    public static bool TryGetShotGhost(EnemyBrain b, out Vector2 position)
    {
        position = default;
        if (b == null || !shotGhosts.TryGetValue(b, out ShotGhost g)) return false;
        position = g.Position;
        return true;
    }

    private static bool ShotSeenRecently(EnemyBrain b, float seconds) =>
        b != null && (foreseen.Contains(b) || shotSeenAt.TryGetValue(b, out float at) && Time.time - at <= seconds);

    /// <summary>Mermi tehdidi, sahibinin az once gorulen atisinin mermisi mi (kusursuz pencere eki icin).</summary>
    private static bool ShotForeseenBy(int ownerId, int threatId)
    {
        foreach (KeyValuePair<EnemyBrain, float> pair in shotSeenAt)
            if (pair.Key != null && Time.time - pair.Value <= ShotReadSeconds && ThreatBridge.EntityId(pair.Key) == ownerId)
                return IsForeseenShotThreat(pair.Key, threatId);
        return false;
    }

    /// <summary>
    /// Tehdit, aticinin gorulen atisinin mermisi mi (K02). Mermi namludan cikarken kimligi atisa baglanir (OnShotLaunched);
    /// baglanan kimlik kesindir. Aticinin yakin dovus tehdidi ya da gorulen atisin mermisi OLMAYAN baska mermisi sayilmaz.
    /// Kimlik baglanamadiysa (kimliksiz olgu, Projectile.Launch disindan cikan mermi) eski sahip + zaman eslesmesi surer.
    /// </summary>
    private static bool IsForeseenShotThreat(EnemyBrain b, int threatId)
    {
        if (threatId == 0) return true;
        if (foreseenShotThreats.Contains(threatId)) return true;
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (rec != null && !rec.info.isProjectile) return false;
        float at = shotAt.TryGetValue(b, out float s) ? s : Time.time;
        bool hasBinding = shotBound.TryGetValue(b, out BoundShot bound) && OnseziReadRules.SameShot(bound.at, at);
        if (!hasBinding && shotCancelled.Contains(b)) return false; // gorulen atis iptal oldu: bu mermi ondan cikmis olamaz
        return OnseziReadRules.ProjectileIsForeseenShot(false, hasBinding, at, Time.time);
    }

    /// <summary>Atis basina bir kez okuma ve can; ilk okuma true doner. Atisin kimligi: atici + planlanan atis ani.</summary>
    private static bool RewardShot(EnemyBrain b)
    {
        float at = shotAt.TryGetValue(b, out float s) ? s : Time.time;
        if (shotRewarded.TryGetValue(b, out float last) && OnseziReadRules.SameShot(last, at)) return false;
        shotRewarded[b] = at;
        // Atisin mermisi coktan ciktiysa ayni odul mermi kimligine de yazilir (mermi savunmasi ikinci kez odul vermez).
        if (shotBound.TryGetValue(b, out BoundShot bound) && OnseziReadRules.SameShot(bound.at, at)) rewardedThreats.Add(bound.threatId);
        ShotReads++;
        GrantRead();
        return true;
    }

    /// <summary>Gorulen atisin mermisinin savunmasi: mermi kimligi basina bir kez (yeni bir atis gorulmus olsa da karismaz).</summary>
    private static bool RewardShotThreat(EnemyBrain b, int threatId)
    {
        if (!rewardedThreats.Add(threatId)) return false;
        // Odul kaydi atis kimligine de yazilir, ama yalniz bu mermi aticinin GUNCEL atisinin mermisiyse: havadaki eski mermi
        // savunulurken bu arada gorulup odullendirilmis yeni atisin kaydi ezilmez (o atis ikinci kez odul almasin).
        if (shotBound.TryGetValue(b, out BoundShot bound) && bound.threatId == threatId
            && shotAt.TryGetValue(b, out float current) && OnseziReadRules.SameShot(bound.at, current))
            shotRewarded[b] = bound.at;
        ShotReads++;
        GrantRead();
        return true;
    }

    /// <summary>Atici ile ilgili olgu: atisi gorulen aticiya vurus keser; gorulen merminin savunmasi okumadir.</summary>
    private static bool OnShotFact(CombatFact f)
    {
        if (!(f.subject is EnemyBrain b) || b == null || !shotSeenAt.ContainsKey(b)) return false;
        switch (f.kind)
        {
            case CombatFactKind.HitLanded:
                if (!ShotSeenRecently(b, RecentSeconds) || !RewardShot(b)) return false;
                Interrupts++;
                if (!b.IsDying) b.Stun(ReadHitStun);
                // K08: okuma vurusunun ek hasari oyuncunun birincil darbesinin ayni hedefteki buyutmesidir
                // (EffectDamageId.OnseziOkumaVurusu): birincil yolda kalir. Yakin dovus ikizi OnseziSystem.OnFact'te.
                if (!b.IsDying && f.magnitude > 0f) b.TakeDamage(f.magnitude * ReadHitBonus);
                Popup(b, "ÖNSEZİ");
                OnseziSound.Play(OnseziSound.Kind.Strike);
                break;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
                if (!ShotSeenRecently(b, ShotReadSeconds)) return false;
                // K02: savunulan tehdit gorulen atisin mermisi olmali (aticinin yakin dovus saldirisi ya da baska mermisi
                // atis okumasi degildir; yakin dovus hayaleti varsa OnFact'in devami degerlendirir).
                if (!IsForeseenShotThreat(b, f.threatId)) return false;
                bool firstRead = f.threatId != 0 && foreseenShotThreats.Contains(f.threatId) ? RewardShotThreat(b, f.threatId) : RewardShot(b);
                if (firstRead) { DefenseReads++; Popup(b, "ÖNSEZİ"); OnseziSound.Play(OnseziSound.Kind.Guard); }
                break;
            default:
                return false;
        }
        if (shotGhosts.TryGetValue(b, out ShotGhost g)) g.MarkRead();
        return true;
    }

    /// <summary>Dash atis yolunun uzerinden aticiya dogruysa yol boyunca aticinin dibine uzar.</summary>
    private void TryRide(Vector2 dir)
    {
        if (hooked == null || foreseen.Count == 0 || dir.sqrMagnitude < 0.0001f) return;
        Vector2 p = hooked.transform.position;
        Vector2 d = dir.normalized;
        EnemyBrain best = null;
        Vector2 bestGoal = default;
        float bestAlong = float.MaxValue;
        foreach (EnemyBrain b in foreseen)
        {
            if (b == null || !b.TryForeseeShot(out Vector2 o, out Vector2 aim, out _, out _)) continue;
            aim = aim.normalized;
            Vector2 rel = p - o;
            float along = Vector2.Dot(rel, aim);
            if (along < 1.0f) continue;                                    // aticinin onunde degil ya da dibinde
            if (Mathf.Abs(rel.x * aim.y - rel.y * aim.x) > RideLaneWidth) continue; // yolun uzerinde degil
            if (Vector2.Dot(d, -aim) < 0.5f) continue;                     // aticiya dogru degil
            if (along < bestAlong)
            {
                bestAlong = along;
                best = b;
                bestGoal = (Vector2)b.transform.position + aim * 1.1f;
            }
        }
        if (best == null || !hooked.PhaseDashTo(bestGoal, true)) return;
        Rides++;
        if (shotGhosts.TryGetValue(best, out ShotGhost g)) g.MarkRead();
        if (RewardShot(best)) Popup(best, "ÖNSEZİ");
        OnseziSound.Play(OnseziSound.Kind.Dash);
    }

    /// <summary>
    /// Oyuncu savurdu (PlayerCombat.OnAttackStarted, HAZIRLIK ani; saldiri taahhutten once Dash/Parry ile iptal edilebilir).
    /// Burada yalniz adaylar toplanir: kilicin icindeki hayalet mermiler ve zamani tutan kraterler. Mekanik sonuc (onceden
    /// saptirma isareti, Gedik, Merkez dalgasi, okuma cani) ayni kokte AttackStarted olgusu gelince (taahhut) uygulanir;
    /// AttackCancelled gelirse hic uygulanmaz (K04; OnFact). Taahhutlu adimda olgu ayni cagrida gelir.
    /// </summary>
    private void OnPlayerSwing(PlayerAttackFeedbackData data)
    {
        ClearPendingSwing(); // taahhut edilmeden yerini yenisine birakan savurusun adaylari uygulanmaz
        if (!RulesActive || Tier == 0) return;
        long root = hookedCombat != null ? hookedCombat.CurrentAttackRoot : 0;
        swingGate.Arm(root);
        pendingSwing = data;
        CollectAreaCuts(data);
        CollectShotMarks(data);
        // Koku olmayan savurus (beklenmez) taahhut olgusuyla eslesemez: eski davranis, hemen.
        if (root == 0) { swingGate.Clear(); CommitSwing(); }
    }

    /// <summary>Hazirlik: hayalet mermisi kilicin icinde kalan atislar isaret adayi olur (savurusa basilan andaki yer).</summary>
    private static void CollectShotMarks(PlayerAttackFeedbackData data)
    {
        if (foreseen.Count == 0) return;
        Vector2 from = data.origin;
        Vector2 aim = data.direction.sqrMagnitude > 0.0001f ? data.direction.normalized : Vector2.right;
        foreach (EnemyBrain b in foreseen)
        {
            if (b == null || !shotGhosts.TryGetValue(b, out ShotGhost g)) continue;
            float at = shotAt.TryGetValue(b, out float s) ? s : Time.time;
            if (preDeflect.TryGetValue(b, out float marked) && OnseziReadRules.SameShot(marked, at)) continue; // bu atis zaten isaretli
            Vector2 rel = g.Position - from;
            if (rel.magnitude > data.range + SwingReachPad) continue;
            if (rel.sqrMagnitude > 0.0001f && Vector2.Angle(rel, aim) > data.arcAngle * 0.5f + SwingArcPad) continue;
            pendingMarks.Add(new ShotCandidate { brain = b, shotAt = at });
        }
    }

    /// <summary>Taahhut: savurusun Onsezi sonuclari bir kez uygulanir (Merkez dalgasi, Gedik, onceden saptirma).</summary>
    private static void CommitSwing()
    {
        if (RulesActive && Tier > 0)
        {
            CommitAreaSwing(pendingSwing);
            CommitShotMarks();
        }
        ClearPendingSwing();
    }

    private static void ClearPendingSwing()
    {
        swingGate.Clear();
        pendingMarks.Clear();
        pendingCuts.Clear();
        pendingSwing = default(PlayerAttackFeedbackData);
    }

    /// <summary>Taahhut: aday atislar isaretlenir. Atis bu arada iptal olduysa ya da atici baska atisa gectiyse isaret yok.</summary>
    private static void CommitShotMarks()
    {
        float now = Time.time;
        for (int i = 0; i < pendingMarks.Count; i++)
        {
            ShotCandidate c = pendingMarks[i];
            EnemyBrain b = c.brain;
            if (c.wasLaunched)
            {
                // Atis hazirlik ile taahhut arasinda cikti: mermi hala ucan dusman mermisiyse simdi geri doner. Atici bu
                // arada olduyse de (ornegin ayni taahhutteki Merkez dalgasiyla) mermi ucuyor: donus aticinin sagligina bakmaz.
                if (c.launched == null || !c.launched.IsHostile) continue;
                if (b != null) MarkShotRead(b);
                DeflectShot(c.launched);
                continue;
            }
            if (b == null || b.IsDying) continue;
            bool preparing = b.TryForeseeShot(out _, out _, out _, out float left);
            if (!OnseziReadRules.ShotMarkAlive(c.shotAt, preparing, now + left, now)) continue;
            preDeflect[b] = c.shotAt;
            MarkShotRead(b);
        }
    }

    /// <summary>Isaretin okuma sonucu: sayac, hayaletin rengi, can (atis basina bir kez) ve ses.</summary>
    private static void MarkShotRead(EnemyBrain b)
    {
        PreDeflectMarks++;
        if (shotGhosts.TryGetValue(b, out ShotGhost g)) g.MarkRead();
        if (RewardShot(b)) Popup(b, "ÖNSEZİ");
        OnseziSound.Play(OnseziSound.Kind.Reverse);
    }

    private static void DeflectShot(Projectile projectile)
    {
        PlayerController pc = instance != null && instance.hooked != null ? instance.hooked : Object.FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        projectile.Deflect(DeflectContext.Default(pc.gameObject));
        if (projectile.IsDeflected) PreDeflects++;
    }

    /// <summary>
    /// Projectile.Launch (mermi tehdit kimligini aldiktan sonra): mermi, aticinin gorulen atisinin mermisiyse kimligi o
    /// atisa baglanir (K02); atis onceden saptirilmissa mermi hemen geri doner. Isaret yalniz isaretlenen atisin mermisinde
    /// tuketilir: planlanan ani tutmayan mermi (iptal edilen atistan sonraki atis, baska hamle) isareti dusurur ama donmez (K01).
    /// </summary>
    public static void OnShotLaunched(Projectile projectile)
    {
        if (projectile == null || projectile.owner == null) return;
        if (preDeflect.Count == 0 && shotAt.Count == 0 && pendingMarks.Count == 0) return;
        EnemyBrain b = projectile.owner.GetComponentInParent<EnemyBrain>();
        if (b == null) return;
        float now = Time.time;
        if (projectile.ThreatId != 0 && shotAt.TryGetValue(b, out float at) && OnseziReadRules.LaunchIsShot(at, now))
        {
            shotBound[b] = new BoundShot { at = at, threatId = projectile.ThreatId };
            foreseenShotThreats.Add(projectile.ThreatId);
            // Atis mermisi cikmadan odullendirildiyse (yol, isaret, aticiya vurus) mermisinin savunmasi ikinci odul vermez.
            if (shotRewarded.TryGetValue(b, out float rewardedAt) && OnseziReadRules.SameShot(rewardedAt, at)) rewardedThreats.Add(projectile.ThreatId);
        }
        // K04: bu atisi isaretleyecek savurus henuz taahhut edilmedi: mermi adayda bekler (CommitShotMarks).
        for (int i = 0; i < pendingMarks.Count; i++)
        {
            ShotCandidate c = pendingMarks[i];
            if (c.brain != b || c.wasLaunched || !OnseziReadRules.LaunchIsShot(c.shotAt, now)) continue;
            c.wasLaunched = true;
            c.launched = projectile;
            pendingMarks[i] = c;
        }
        if (!preDeflect.TryGetValue(b, out float markedShotAt)) return;
        preDeflect.Remove(b);
        if (!OnseziReadRules.LaunchIsShot(markedShotAt, now)) return; // isaret baska (iptal edilen) atisa aitti
        DeflectShot(projectile);
    }

    /// <summary>Gelecegin mermisi: yari saydam mor top ve namludan topa soluk iz.</summary>
    private sealed class ShotGhost
    {
        private GameObject root;
        private Transform ball;
        private Renderer ballRenderer;
        private LineRenderer trail;
        private MaterialPropertyBlock block;
        private bool read, sealedLook;
        public Vector2 Position { get; private set; }

        public static ShotGhost Make(string owner)
        {
            var g = new ShotGhost { block = new MaterialPropertyBlock() };
            g.root = new GameObject("OnseziShotGhost_" + owner);
            g.root.transform.SetParent(VisualRoot(), false);
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(b.GetComponent<Collider>());
            b.name = "Ball";
            b.transform.SetParent(g.root.transform, false);
            b.transform.localScale = Vector3.one * 0.32f;
            g.ball = b.transform;
            g.ballRenderer = b.GetComponent<Renderer>();
            g.ballRenderer.sharedMaterial = GhostMaterial();
            g.ballRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.ballRenderer.receiveShadows = false;
            g.trail = g.root.AddComponent<LineRenderer>();
            g.trail.sharedMaterial = GhostMaterial();
            g.trail.positionCount = 2;
            g.trail.startWidth = 0.03f;
            g.trail.endWidth = 0.09f;
            g.trail.useWorldSpace = true;
            g.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private static Vector3 Lift(Vector2 p)
        {
            Vector3 w = Ghost.World(p);
            return IsoStage.ActiveCamera != null ? w + Iso3DSettings.Tilt * Vector3.up * 0.9f : w;
        }

        /// <summary>Gercek merminin window sn sonra olacagi yer: atisa left sn kala namludan (window - left) x hiz ileride.</summary>
        public void Show(Vector2 origin, Vector2 dir, float speed, float window, float left)
        {
            float travel = Mathf.Min(speed * Mathf.Max(0f, window - left), 16f);
            Position = origin + dir * travel;
            ball.position = Lift(Position);
            trail.SetPosition(0, Lift(origin));
            trail.SetPosition(1, ball.position);
            Color c = sealedLook ? SealColor : read ? new Color(0.55f, 0.95f, 1f, 1f) : ShotGhostColor;
            float near = 1f - Mathf.Clamp01(left / Mathf.Max(0.01f, window));
            c.a = Mathf.Lerp(0.3f, 0.7f, near);
            block.SetColor("_Color", c);
            ballRenderer.SetPropertyBlock(block);
            Color line = c;
            line.a *= 0.45f;
            trail.startColor = line;
            trail.endColor = c;
        }

        public void MarkRead() => read = true;
        public void MarkSealed() => sealedLook = true;

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
