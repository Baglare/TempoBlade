using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Odaya cagrilan yoldas (3C, iliski-sistemi §5-§6, yazi-masasi-2 §2). Bir oda surer, sonraki odaya gecmez.
/// Roller: Elyra arka hattan bicak atar (oyuncunun son vurdugu dusmana; seviye 2 delici), Lilith sersemlemis ya da gardi kirik
/// dusmani bitirir (seviye 2 daha sik), Ozan sarkisiyla Tempo dususunu kisa kisa durdurur (seviye 2 daha sik).
/// Imzalar (seviye 5): Elyra "Odunc" (mermili hazirlanan dusmana kendi atisini geri doner, 20 sn), Lilith "Duraksama"
/// (bitirmeden once 0,6 sn durur; o anda senin vurusun gelirse birlikte bitirirsiniz: senin payin icin bir Execution olgusu),
/// Ozan "Son nota" (kademe dusmek uzereyken kosu basina bir kez 3 sn).
/// Konum (M19, S04): rol bazli yer secimi CompanionPositioning'de (Elyra oyuncunun gerisinde atis yeri, Lilith dusmanin
/// kanadinda kiskac, Ozan oyuncunun gerisinde yanda); yer araliklarla degisir, varis yumusaktir, duvara yer secilmez.
/// Odul (K34, M/K S09): yoldasin oldurmesi IndirectKill (yoldas destekli) olur; oyuncunun yapmadigi eylem olgusu yok.
/// Hasar (catisma modeli): oyuncuya yonelen bir tehdidin alani yoldasi da kapsiyorsa, oyuncu savunmazsa darbe yoldasa da iner.
/// Oyuncu yoldas alanin icindeyken Parry/Clash ile savunursa koruma anidir. Dost atesi yok. Can biterse duser, olmez,
/// odadan cekilir (kaldirma yok, kullanici karari 2026-12-05).
/// Savas gucu iliskiden gelmez: yalniz yoldas seviyesinden.
/// </summary>
public class CompanionAgent : MonoBehaviour, ICompanionTarget
{
    private class Track
    {
        public ThreatRecord record;
        public EnemyBase owner;
        public bool companionInside;
        public bool playerInside;
    }

    public string id = "";
    public CompanionRole role;
    public int level = 1;

    private float health, maxHealth;
    private bool standing = true;
    private float joinedAt;
    private float holdUntil;
    private float actionReadyAt;
    private float signatureReadyAt;
    private float lastBarkAt = -100f;
    private string lastBark;
    private Transform player;
    private PlayerCombat playerCombat;
    private NpcBody.Parts body;
    private CompanionField field;

    private readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
    private readonly List<ThreatRecord> open = new List<ThreatRecord>();
    private readonly Dictionary<int, EnemyBase> enemiesById = new Dictionary<int, EnemyBase>();

    // Lilith: Duraksama penceresi
    private EnemyBase pauseTarget;
    private float pauseUntil;
    private bool pauseJoined;

    public EnemyBase LastTarget { get; private set; }
    public EnemyBase LastStriker { get; private set; }
    public string CompanionId => id;
    public bool Targetable => standing && this != null && isActiveAndEnabled;
    public bool Standing => standing;
    public Vector2 Position => transform.position;
    public float Health => health;
    public float MaxHealth => maxHealth;
    public float Health01 => maxHealth > 0f ? health / maxHealth : 0f;
    public int Level => level;
    public float SecondsInRoom => standing ? Time.time - joinedAt : 0f;
    /// <summary>Son koruma aninin zamani ve o anda yoldas kritik candaydi mi (fedakar olum icin).</summary>
    public float LastGuardTime { get; private set; } = -10000f;
    public bool CriticalAtLastGuard { get; private set; }
    public int Finishes { get; private set; }
    public int KnivesThrown { get; private set; }
    public int SongPulses { get; private set; }
    /// <summary>Katki olcumu (M19): darbe sayisi, indirilen can, kendi darbesiyle olen dusman, birlikte bitirme olgusu.</summary>
    public int Strikes { get; private set; }
    public float DamageDealt { get; private set; }
    public int Kills { get; private set; }
    public int JointExecutions { get; private set; }

    public static CompanionAgent Spawn(string id, CompanionField field, Vector3 near)
    {
        IliskiSaveState all = IliskiService.Data;
        var go = new GameObject("Yoldas_" + id);
        go.transform.position = near;
        var a = go.AddComponent<CompanionAgent>();
        a.id = id;
        a.field = field;
        a.role = CompanionRules.RoleOf(id);
        a.level = all != null ? CompanionRules.Level(all.Get(id)) : 1;
        a.maxHealth = 80f + 15f * (a.level - 1);
        a.health = a.maxHealth;
        a.joinedAt = Time.time;
        a.body = NpcBody.Build(go.transform, id, false);
        a.body.model.SetBase("CombatIdle", true);
        CompanionRoster.Join(a);
        a.Bark("cagri", true);
        return a;
    }

    private void OnDestroy() { CompanionRoster.Leave(this); }

    // ---------------------------------------------------------------- ICompanionTarget

    public bool ReceiveEnemyHit(EnemyBase attacker, float damage, bool directedAtCompanion)
    {
        if (!standing || damage <= 0f) return false;
        return TakeHit(attacker, damage, false);
    }

    public void Hold(float seconds) { holdUntil = Mathf.Max(holdUntil, Time.time + Mathf.Max(0f, seconds)); }

    // ---------------------------------------------------------------- dongu

    private void Update()
    {
        if (!standing) return;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
            playerCombat = p.GetComponent<PlayerCombat>();
        }
        RefreshEnemies();
        ScanThreats();
        if (!standing) return;
        Move();
        Animate();
        if (Time.time < holdUntil) return;
        switch (role)
        {
            case CompanionRole.ArkadanHasar: ElyraTick(); break;
            case CompanionRole.Bitirici: LilithTick(); break;
            case CompanionRole.HafifDestek: OzanTick(); break;
        }
    }

    private void RefreshEnemies()
    {
        enemiesById.Clear();
        RoomManager rm = RoomManager.Instance;
        if (rm == null) return;
        foreach (GameObject go in rm.activeEnemies)
        {
            if (go == null) continue;
            EnemyBase e = go.GetComponent<EnemyBase>();
            if (e != null && !e.IsDying) enemiesById[ThreatBridge.EntityId(e)] = e;
        }
    }

    private IEnumerable<EnemyBase> Enemies() => enemiesById.Values;

    // M19 (S04): rol bazli yer (CompanionPositioning). Yer araliklarla ve esikle degisir; varis yumusak.
    private Vector2 post;
    private bool hasPost;
    private float postedAt;
    private int side = 1;
    /// <summary>Olcum: yer degistirme sayisi ve son odak (test ve Developer Mode okur).</summary>
    public int Reposts { get; private set; }
    public EnemyBase Focus { get; private set; }
    public Vector2 Post => post;

    private static CompanionPoint P(Vector2 v) => new CompanionPoint(v.x, v.y);
    private static Vector2 V(CompanionPoint p) => new Vector2(p.x, p.y);

    /// <summary>Rolun odagi: Elyra/Lilith hedef dusman, Ozan icin tehdidin agirlik merkezi (yoksa null / false).</summary>
    private bool FocusPoint(Vector2 p, out Vector2 focus)
    {
        focus = p;
        Focus = null;
        switch (role)
        {
            case CompanionRole.Bitirici:
            {
                EnemyBase f = Alive(LastTarget) ? LastTarget : field != null && Alive(field.PlayerLastHit) ? field.PlayerLastHit : Nearest(p, 7f);
                if (f == null) return false;
                Focus = f;
                focus = f.transform.position;
                return true;
            }
            case CompanionRole.HafifDestek:
            {
                Vector2 sum = Vector2.zero;
                int n = 0;
                foreach (EnemyBase e in Enemies())
                {
                    if (e == null || e.IsDying || ((Vector2)e.transform.position - p).sqrMagnitude > 64f) continue;
                    sum += (Vector2)e.transform.position;
                    n++;
                }
                if (n == 0) return false;
                focus = sum / n;
                return true;
            }
            default:
            {
                // Yer, oyuncunun vurdugu dusmana gore secilir (menzil disindaysa atis yeri onu menzile alir).
                EnemyBase f = field != null && Alive(field.PlayerLastHit) ? field.PlayerLastHit : Nearest(p, 9f);
                if (f == null) return false;
                Focus = f;
                focus = f.transform.position;
                return true;
            }
        }
    }

    private bool Alive(EnemyBase e) => e != null && !e.IsDying && enemiesById.ContainsValue(e);

    private void Move()
    {
        if (player == null) return;
        if (Time.time < pauseUntil) return; // Duraksama: kipirdamaz
        Vector2 p = player.position;
        Vector2 cur = transform.position;
        bool hasFocus = FocusPoint(p, out Vector2 focus);
        if (hasFocus)
        {
            // Kanat: Lilith dusmanin, digerleri oyuncunun ekseninde bulundugu yanda kalir (icinden gecmez).
            side = role == CompanionRole.Bitirici ? CompanionPositioning.SideOf(P(p), P(focus), P(cur))
                                                   : CompanionPositioning.SideOf(P(focus), P(p), P(cur));
        }
        Vector2 want = V(CompanionPositioning.Post(role, P(p), hasFocus, P(focus), side));
        if (!Walkable(want))
        {
            // Yer duvarda: obur kanat, o da olmazsa dinlenme yeri; hicbiri yoksa eski yer kalir.
            Vector2 other = V(CompanionPositioning.Post(role, P(p), hasFocus, P(focus), -side));
            Vector2 idle = V(CompanionPositioning.Post(role, P(p), false, P(focus), side));
            want = Walkable(other) ? other : Walkable(idle) ? idle : (hasPost ? post : cur);
        }
        if (CompanionPositioning.ShouldRepost(hasPost, Time.time, postedAt, P(post), P(want)))
        {
            if (hasPost) Reposts++;
            post = want;
            postedAt = Time.time;
            hasPost = true;
        }
        float speed = CompanionPositioning.ArriveSpeed(Vector2.Distance(cur, post), CompanionPositioning.MaxSpeed(role));
        Vector2 next = Vector2.MoveTowards(cur, post, speed * Time.deltaTime);
        transform.position = new Vector3(next.x, next.y, 0f);
        moved = next - cur;
    }

    /// <summary>Yer sabit engelde (duvar, dekor) degil; dusman ve oyuncu govdeleri engel sayilmaz (yer onlarin yaninda).</summary>
    private static bool Walkable(Vector2 at) => EnemyLineOfSightUtility.IsClearOfFixedObstacles(at, 0.3f);

    private Vector2 moved;

    /// <summary>Govde: kosarken hareket yonune, dururken hedefe (yoksa oyuncunun baktigi yere) doner; kosu/savas durusu.</summary>
    private void Animate()
    {
        if (body == null || body.model == null) return;
        NpcModel m = body.model;
        float speed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
        bool running = speed > 1.2f; // varis yavaslamasi (CompanionPositioning.ArriveSpeed) kosu/durus arasinda titremesin
        m.SetBase(running ? "Run" : "CombatIdle");
        if (running) m.Face(moved);
        else
        {
            EnemyBase look = LastTarget != null && !LastTarget.IsDying ? LastTarget : Nearest(transform.position, 9f);
            if (look != null) m.Face(look.transform.position - transform.position);
        }
        moved = Vector2.zero;
    }

    /// <summary>
    /// Tek seferlik hareket (Act/Pause), hedefe donerek. eventNow: olay (vurus) kural geregi simdi olur, klip olay aninin
    /// hemen oncesinden baslar. Donus: olay anina kalan sure (yalniz gorunum beklemesi; Elyra'nin bicagi elden o anda cikar).
    /// </summary>
    private float ActAt(EnemyBase target, string state = "Act", bool eventNow = false)
    {
        if (body == null || body.model == null) return 0f;
        if (target != null) body.model.Face(target.transform.position - transform.position, true);
        float ev = state == "Act" ? body.model.actEvent : 0f;
        float start = eventNow ? Mathf.Max(0f, ev - 0.08f) : 0f;
        return body.model.PlayOnce(state, start) ? Mathf.Max(0f, ev - start) : 0f;
    }

    // ---------------------------------------------------------------- tehditler (catisma modeli)

    private void ScanThreats()
    {
        ThreatLedger ledger = CombatCore.Threats;
        if (ledger == null || player == null) return;
        open.Clear();
        ledger.CollectOpen(open);
        Vector2 me = transform.position, pl = player.position;
        foreach (ThreatRecord r in open)
        {
            if (!tracks.TryGetValue(r.id, out Track t))
            {
                t = new Track { record = r };
                enemiesById.TryGetValue(r.info.ownerId, out t.owner);
                tracks[r.id] = t;
            }
            if (!r.activeStarted && !r.areaCircle && r.areaReach <= 0f) continue;
            Vector2 origin = t.owner != null ? (Vector2)t.owner.transform.position : me;
            // Olay anindaki durum: her karede yazilir, cozulunce son yazilan kullanilir.
            t.companionInside = ThreatLedger.InsideArea(r, origin.x, origin.y, me.x, me.y, 0.25f);
            t.playerInside = ThreatLedger.InsideArea(r, origin.x, origin.y, pl.x, pl.y, 0.25f);
        }
        List<int> done = null;
        foreach (KeyValuePair<int, Track> kv in tracks)
        {
            ThreatRecord r = kv.Value.record;
            if (r.IsOpen) continue;
            (done ??= new List<int>()).Add(kv.Key);
            Resolve(kv.Value);
            if (!standing) break;
        }
        if (done != null) foreach (int k in done) tracks.Remove(k);
    }

    private void Resolve(Track t)
    {
        if (!t.companionInside || t.record.info.isProjectile) return;
        switch (t.record.outcome)
        {
            case ThreatOutcome.Parried:
            case ThreatOutcome.PerfectParried:
            case ThreatOutcome.Clashed:
                GuardMoment(t.owner);
                break;
            case ThreatOutcome.Hit:
            case ThreatOutcome.Dodged:
            case ThreatOutcome.LastMomentDodged:
            case ThreatOutcome.Expired:
            case ThreatOutcome.Guarded:
            case ThreatOutcome.BloodAccepted:
                float dmg = t.record.damage;
                if (dmg <= 0f && t.owner != null && t.owner.EnemyData != null) dmg = t.owner.EnemyData.damage;
                // Oyuncu da alandaydi ve darbe ona inmedi: yoldas oyuncuya yonelen darbeyi ustlendi.
                bool forPlayer = t.playerInside && t.record.outcome != ThreatOutcome.Hit;
                TakeHit(t.owner, dmg, forPlayer);
                break;
        }
    }

    private void GuardMoment(EnemyBase attacker)
    {
        bool critical = Health01 < CompanionRules.CriticalHealth01;
        LastGuardTime = Time.time;
        CriticalAtLastGuard = critical;
        CompanionRoster.RaiseGuard(this, attacker, true);
        if (field != null) field.OnGuardMoment(this, attacker, critical);
        Bark("koruma", true);
    }

    /// <summary>Darbe yoldasa iner. Dustuyse true.</summary>
    public bool TakeHit(EnemyBase attacker, float damage, bool forPlayer)
    {
        if (!standing || damage <= 0f) return false;
        if (attacker != null) LastStriker = attacker;
        health -= damage;
        StartCoroutine(Flash());
        if (health > 0f) return false;
        health = 0f;
        standing = false;
        Bark("dustu", true);
        CompanionRoster.RaiseDowned(this, forPlayer);
        if (field != null) field.OnCompanionDown(this, forPlayer);
        StartCoroutine(Withdraw());
        return true;
    }

    private IEnumerator Flash()
    {
        if (body == null || body.model == null) yield break;
        body.model.SetTint(new Color(1f, 0.45f, 0.42f));
        yield return new WaitForSeconds(0.12f);
        if (body != null && body.model != null) body.model.SetTint(standing ? Color.white : new Color(0.62f, 0.62f, 0.66f));
    }

    /// <summary>Dusen yoldas yere coker ve odadan cekilir (kaldirma yok).</summary>
    private IEnumerator Withdraw()
    {
        if (body != null && body.model != null)
        {
            body.model.EndOnce();
            body.model.SetBase("Down");
        }
        yield return new WaitForSeconds(1.6f);
        CompanionRoster.Leave(this);
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- Elyra

    private void ElyraTick()
    {
        // Imza "Odunc": mermili hazirlanan dusmana kendi atisini geri doner.
        if (level >= CompanionRules.MaxLevel && Time.time >= signatureReadyAt)
            foreach (ThreatRecord r in open)
            {
                if (!r.IsOpen || !r.info.isProjectile || !enemiesById.TryGetValue(r.info.ownerId, out EnemyBase shooter)) continue;
                signatureReadyAt = Time.time + CompanionRules.ElyraBorrowCooldown;
                StartCoroutine(Knife(shooter, KnifeDamage() * 3f, true));
                Bark("odunc", true);
                return;
            }
        if (Time.time < actionReadyAt) return;
        EnemyBase target = ElyraTarget();
        if (target == null) target = Nearest(transform.position, ElyraRange);
        if (target == null) return;
        actionReadyAt = Time.time + 1.5f;
        StartCoroutine(Knife(target, KnifeDamage(), false));
        // Seviye 2: delici atis (hedefin arkasindaki ikinci dusman yarim hasar alir).
        if (level >= 2)
        {
            EnemyBase second = Nearest(target.transform.position, 2.2f, target);
            float release = body != null && body.model != null ? body.model.actEvent : 0f;
            if (second != null) StartCoroutine(Knife(second, KnifeDamage() * 0.5f, false, release + 0.08f));
        }
    }

    private float KnifeDamage() => 5f + 1.5f * level;

    /// <summary>Elyra'nin bicak menzili (eski Nearest(…, 11f) ile ayni).</summary>
    public const float ElyraRange = 11f;

    /// <summary>
    /// Elyra oyuncunun son vurdugu dusmana atar; ama yalniz menzili icindeyse. Eskiden menzil yalniz yedek secimde
    /// sorulurdu: oyuncu odanin obur ucundaki dusmana vurdugunda bicak 11 birimden uzaga da gidiyordu (ucus suresi sabit).
    /// </summary>
    private EnemyBase ElyraTarget()
    {
        EnemyBase t = field != null ? field.PlayerLastHit : null;
        if (!Alive(t)) return null;
        return ((Vector2)(t.transform.position - transform.position)).sqrMagnitude <= ElyraRange * ElyraRange ? t : null;
    }

    private IEnumerator Knife(EnemyBase target, float damage, bool guardBreak, float delay = 0f)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (target == null) yield break;
        // Atis: el geriye gider, birakma aninda bicak cikar (klibin olay ani).
        float release = delay > 0f ? 0f : ActAt(target);
        if (release > 0f) yield return new WaitForSeconds(release);
        if (target == null) yield break;
        KnivesThrown++;
        Transform k = NpcModel.MakeThrownBlade().transform;
        Vector3 from = transform.position + Vector3.up * 0.6f;
        float t = 0f;
        while (t < 0.18f && target != null)
        {
            t += Time.deltaTime;
            Vector3 to = target.transform.position;
            Vector3 g = Vector3.Lerp(from, to, t / 0.18f);
            k.position = new Vector3(g.x, g.y, Iso3DSettings.DepthForY(g.y)) + new Vector3(0f, 0.8f, 0f);
            Vector3 fly = new Vector3(to.x - from.x, to.y - from.y, Iso3DSettings.DepthForY(to.y) - Iso3DSettings.DepthForY(from.y));
            if (fly.sqrMagnitude > 0.0001f) k.rotation = Quaternion.LookRotation(fly) * Quaternion.Euler(0f, 0f, t * 2400f);
            yield return null;
        }
        Destroy(k.gameObject);
        if (target == null || target.IsDying) yield break;
        bool threatening = PlayerThreatenedBy(target);
        Strike(target, damage, false, guardBreak);
        if (threatening && (target.IsDying || target.IsStunned) && field != null) field.OnCompanionSaved(this, target);
    }

    // ---------------------------------------------------------------- Lilith

    private void LilithTick()
    {
        if (pauseTarget != null)
        {
            if (Time.time < pauseUntil && !pauseJoined) return;
            EnemyBase t = pauseTarget;
            bool joined = pauseJoined;
            pauseTarget = null;
            if (t != null && !t.IsDying) Finish(t, joined);
            return;
        }
        if (Time.time < actionReadyAt) return;
        EnemyBase best = null;
        float bestD = 7f * 7f;
        foreach (EnemyBase e in Enemies())
        {
            if (e == null || e.IsDying) continue;
            bool open = e.IsStunned || (e.Defense != null && e.Defense.IsGuardBroken);
            if (!open) continue;
            float d = ((Vector2)(e.transform.position - transform.position)).sqrMagnitude;
            if (d < bestD) { bestD = d; best = e; }
        }
        if (best == null) return;
        actionReadyAt = Time.time + (level >= 2 ? 2.5f : 4f);
        LastTarget = best;
        // Dusmanin oyuncuya gore kanadina varir (kiskac); duvardaysa obur kanat, o da olmazsa eski sabit nokta.
        Vector2 bp = best.transform.position;
        Vector2 pp = player != null ? (Vector2)player.position : bp + Vector2.left;
        int s = CompanionPositioning.SideOf(P(pp), P(bp), P(transform.position));
        Vector2 spot = V(CompanionPositioning.StrikeSpot(P(bp), P(pp), s));
        if (!Walkable(spot)) spot = V(CompanionPositioning.StrikeSpot(P(bp), P(pp), -s));
        if (!Walkable(spot)) spot = bp + new Vector2(-0.9f, 0.2f);
        transform.position = new Vector3(spot.x, spot.y, 0f);
        post = spot; postedAt = Time.time; hasPost = true; // varis yeri bitirme noktasi: geri cekilmesin
        // Imza "Duraksama": oyuncu yakinsa bir an durur; o anda oyuncunun vurusu gelirse birlikte bitirirler.
        if (level >= CompanionRules.MaxLevel && player != null
            && Vector2.Distance(player.position, best.transform.position) <= CompanionRules.LilithPauseRadius)
        {
            pauseTarget = best;
            pauseUntil = Time.time + CompanionRules.LilithPauseSeconds;
            pauseJoined = false;
            ActAt(best, "Pause");
            Bark("duraksama", true);
            return;
        }
        Finish(best, false);
    }

    /// <summary>Oyuncu bir dusmana vurdu (CompanionField bildirir): Duraksama penceresindeyse birlikte bitirme.</summary>
    public void OnPlayerHit(EnemyBase e)
    {
        if (pauseTarget != null && e == pauseTarget && Time.time < pauseUntil) pauseJoined = true;
    }

    private void Finish(EnemyBase e, bool joint)
    {
        ActAt(e, "Act", true);
        bool boss = e.GetComponent<EnemyBoss>() != null || e.CombatClass == EnemyCombatClass.Boss || e.CombatClass == EnemyCombatClass.MiniBoss;
        float dmg = boss ? e.MaxHealth * 0.08f : e.CurrentHealth + 1f;
        float hp0 = e.CurrentHealth;
        Strike(e, dmg, true, false);
        // Bitirme boss disinda olumculdur. "Can + 1" hasar indirimini (kalkik gard, zirh, destek) hesaba katmiyordu: Play
        // (M/K -tbMKYoldas) 100 canli sersem Enemy_Melee 101 hasarla olmedi, bitirme sayildi, olum/odul yok. Kalan can, ayni
        // darbenin olculen indirim oraniyla tek ek darbede tamamlanir (bagisik hedefte, oran ~0, ek darbe yok).
        if (!boss && e != null && !e.IsDying && e.CurrentHealth > 0f)
        {
            float ratio = dmg > 0f ? (hp0 - e.CurrentHealth) / dmg : 0f;
            if (ratio > 0.05f) Strike(e, (e.CurrentHealth + 1f) / ratio, true, false);
        }
        Finishes++;
        if (field != null) field.OnFinisher(this, e, joint);
        if (joint)
        {
            // Birlikte bitirme: oyuncunun Duraksama penceresindeki vurusu bitirmenin OYUNCU payidir; onun icin TEK Execution
            // olgusu. Eskiden iki olgu yayimlaniyordu (yorum: "iki kat Tempo"; V3'te Execution Tempo vermez): ikincisi
            // Lilith'in kendi infazini oyuncunun eylemi gibi yaziyordu (cift Infaz XP'si, iki kez Infaz armagani). M/K S09:
            // yoldasin yaptigi eylem oyuncuya sahte eylem odulu olmaz. Lilith'in oldurmesi ayrica IndirectKill (yoldas
            // destekli) olarak odullenir.
            int enemyId = ThreatBridge.EntityId(e);
            ThreatQuality q = ThreatBridge.QualityOf(e);
            CombatCore.Publish(CombatFactKind.Execution, CombatCore.Facts.NewRoot(), dmg, 0, enemyId, q, e);
            JointExecutions++;
        }
        Bark("bitti", joint);
    }

    // ---------------------------------------------------------------- Ozan

    private void OzanTick()
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return;
        // Imza "Son nota": kademe dusmek uzereyken kosu basina bir kez 3 sn.
        if (level >= CompanionRules.MaxLevel && !IliskiService.Run.lastNoteUsed && tm.CurrentTier != TempoManager.TempoTier.T0
            && tm.tempo - TierStart(tm) < 2f)
        {
            IliskiService.Run.lastNoteUsed = true;
            tm.FreezeDecay(CompanionRules.OzanLastNoteSeconds);
            Bark("son-nota", true);
            return;
        }
        if (Time.time < actionReadyAt) return;
        actionReadyAt = Time.time + (level >= 2 ? 3f : 4f);
        tm.FreezeDecay(level >= 2 ? 1.2f : 0.9f);
        SongPulses++;
        ActAt(null);
        if (body != null && body.marker != null) StartCoroutine(Note());
    }

    private static float TierStart(TempoManager tm)
    {
        switch (tm.CurrentTier)
        {
            case TempoManager.TempoTier.T1: return tm.tier1Start;
            case TempoManager.TempoTier.T2: return tm.tier2Start;
            case TempoManager.TempoTier.T3: return tm.tier3Start;
            default: return 0f;
        }
    }

    private IEnumerator Note()
    {
        body.marker.gameObject.SetActive(true);
        NpcBody.Tint(body.markerRenderer, new Color(0.5f, 1f, 0.6f));
        float t = 0f;
        while (t < 0.6f && body != null && body.marker != null)
        {
            t += Time.deltaTime;
            body.marker.localPosition = new Vector3(0f, 2.1f + t, 0f);
            yield return null;
        }
        if (body != null && body.marker != null) body.marker.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- ortak

    private void Strike(EnemyBase e, float damage, bool finisher, bool guardBreak)
    {
        if (e == null || e.IsDying || damage <= 0f) return;
        LastTarget = e;
        if (field != null) field.NoteCompanionHit(e);
        float hp0 = e.CurrentHealth;
        Strikes++;
        e.TakeDamage(new EnemyDamagePayload
        {
            healthDamage = damage,
            damageSource = EnemyDamageSource.Skill,
            hitDirection = ((Vector2)(e.transform.position - transform.position)).normalized,
            instigator = gameObject,
            isFinisher = finisher,
            isSecondary = true,
            breaksGuard = guardBreak
        });
        // Katki (M19 geri bildirim ve olcum): yoldasin indirdigi can ve kendi darbesiyle olen dusman.
        DamageDealt += Mathf.Max(0f, hp0 - Mathf.Max(0f, e.CurrentHealth));
        if (e.IsDying) Kills++;
    }

    private bool PlayerThreatenedBy(EnemyBase e)
    {
        int owner = ThreatBridge.EntityId(e);
        foreach (KeyValuePair<int, Track> kv in tracks)
            if (kv.Value.record.IsOpen && kv.Value.record.info.ownerId == owner && kv.Value.playerInside) return true;
        return false;
    }

    private EnemyBase Nearest(Vector2 from, float range, EnemyBase except = null)
    {
        EnemyBase best = null;
        float bestD = range * range;
        foreach (EnemyBase e in Enemies())
        {
            if (e == null || e == except || e.IsDying) continue;
            float d = ((Vector2)e.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    /// <summary>Savas satiri (veri: Resources/Iliski/&lt;id&gt;.txt [savas olay=x]). Onemli olaylar sinirdan muaf.</summary>
    public void Bark(string battleEvent, bool important)
    {
        if (!important && Time.time - lastBarkAt < 3f) return;
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        string line = DialoguePicker.PickBattle(IliskiService.Book(id), all.Get(id), all, battleEvent, Random.Range(0, 9999), lastBark);
        if (string.IsNullOrEmpty(line)) return;
        lastBark = line;
        lastBarkAt = Time.time;
        IliskiBubble.Show(transform, line, 2.2f, NpcBody.BodyColor(id) * 0.5f + Color.white * 0.5f);
        if (field != null) field.NoteBark(id, battleEvent, line);
    }
}
