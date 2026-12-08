using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi alan hayaleti (asama 6, prototip 6; kullanici: "Hepsini yap"): alan darbesinde hayalet darbenin SONRASIDIR.
///  - Krater: dairesi olan alan tehdidinin (Kamikaze fitili, Kararsiz Cekirdek, boss sicramasi ve yer vurusu, Berserker
///    inisi) inecegi yerde zemin onceden kirik/yanik gorunur; gercek sekil ve buyuklukte.
///  - Kendi hayaletin: krater bulundugun yeri kapsiyorsa olduğun yerde yere yigilmis mor bir sen belirir (tahmin degil,
///    "burada durursan"). Cikinca kaybolur.
///  - Gedik (saldiri, T2+): darbe inerken kraterin icinden savurursan darbe sana islemez; kraterde kilic yonunde bosluk
///    acilir. Krater basina tek deneme (savurusu surekli tekrarlamak ise yaramaz).
///  - Merkez (Dash): darbe aninda Dash'le kraterin ortasindaysan darbeye "binersin": hasar yok, siradaki savurusun
///    cevrende kucuk bir alan dalgasi olur. Dalga ikincil hasardir (K08): gard ve denge kirmaz, saldiri kesmez, olgu ve
///    odul uretmez; kaynagi oyuncudur.
///  - Yutma (Kanli Kabul): gorulen alan darbesini Kanli Kabul penceresiyle karsilarsan hasarin yarisi Tempo'ya doner.
///  - Muhur (T3): boss sicramasinin inis noktasi oldugu yere civilenir (krater seni izlemez).
///  - Bosluk izleri: boss mermi halkasi ve yelpazesinde mermiler degil, aralarindaki guvenli bosluklar mor cizgi olur.
/// Can: gedik, merkez, yutma alan saldirisi basina bir kez okuma sayilir. Duz yurüyup kacmak can vermez.
/// Deger ve sureler denemedir.
/// </summary>
public partial class OnseziSystem
{
    public static readonly Color CraterColor = new Color(0.62f, 0.45f, 0.98f, 1f);
    public static readonly Color SelfGhostColor = new Color(0.5f, 0.32f, 0.85f, 1f);
    /// <summary>Gedik: savurusun darbe ani ile alan darbesi arasindaki en buyuk fark (sn) ve gereken en dusuk kademe.</summary>
    public const float CutWindow = 0.15f;
    public const int CutMinTier = 2;
    /// <summary>Gedigin kraterde actigi bosluk (derece).</summary>
    public const float CutGapDegrees = 70f;
    /// <summary>Merkez: kraterin bu orani (en az CenterMin m) icinde, Dash suruyor ya da DashGrace sn once bitti.</summary>
    public const float CenterFraction = 0.35f;
    public const float CenterMin = 0.6f;
    public const float DashGrace = 0.3f;
    /// <summary>Merkez kontrolunun darbeden ne kadar once yapildigi (sn).</summary>
    public const float CenterLead = 0.1f;
    /// <summary>Merkez dalgasi: yaricap (m), hasar = oyuncu temel vurusu x carpan, gecerlilik suresi (sn).</summary>
    public const float WaveRadius = 2.4f;
    public const float WaveFactor = 1.5f;
    public const float WaveSeconds = 4f;
    /// <summary>Yutma: hasarin Tempo'ya donen orani.</summary>
    public const float AbsorbShare = 0.5f;
    /// <summary>Bosluk izi uzunlugu (m).</summary>
    public const float GapLength = 9f;

    public static int Craters { get; private set; }
    public static int SelfGhosts { get; private set; }
    public static int Cuts { get; private set; }
    public static int CutTries { get; private set; }
    public static int CenterRides { get; private set; }
    public static int Waves { get; private set; }
    public static int Absorbs { get; private set; }
    public static int GapGhosts { get; private set; }
    public static int AreaReads { get; private set; }
    public static bool SelfGhostShown => selfGhost != null;
    public static int CraterCount => craters.Count;
    public static bool WaveReady => waveCharge > 0f && Time.time <= waveUntil;

    private sealed class AreaInfo
    {
        public Vector2 center;
        public float radius, hitAt;
        public EnemyBrain owner;
        public bool centerChecked, tried, cut, converged;
        public Vector2 cutDir;
    }

    private static readonly Dictionary<int, AreaInfo> areas = new Dictionary<int, AreaInfo>();
    private static readonly Dictionary<int, Crater> craters = new Dictionary<int, Crater>();
    private static readonly Dictionary<EnemyBrain, Vector2> areaOwners = new Dictionary<EnemyBrain, Vector2>();
    private static readonly HashSet<int> areaRewarded = new HashSet<int>();
    private static readonly Dictionary<EnemyBoss, GapGhost> gapGhosts = new Dictionary<EnemyBoss, GapGhost>();
    private static readonly List<ThreatRecord> openThreats = new List<ThreatRecord>();
    private static readonly List<int> areaDrop = new List<int>();
    private static readonly List<EnemyBoss> gapDrop = new List<EnemyBoss>();
    private static readonly HashSet<EnemyBoss> gapSeen = new HashSet<EnemyBoss>();
    private static readonly List<Vector2> volleyDirs = new List<Vector2>();
    // Hazirlikta zamani tutan gedik adaylari (alan tehdidi kimlikleri); darbe taahhutte kesilir (K04).
    private static readonly List<int> pendingCuts = new List<int>();
    private static Ghost selfGhost;
    private static Vector2 selfGhostAt;
    private static float selfGhostBakedAt;
    private static float lastDashTime = -10f;
    private static float waveCharge, waveUntil;

    /// <summary>Yalniz test: Merkez dalgasini kraterin ortasinda Dash yapmadan yukler (sonraki taahhutlu savurus birakir).</summary>
    public static void ChargeWaveForTest(float damage)
    {
        waveCharge = Mathf.Max(0f, damage);
        waveUntil = Time.time + WaveSeconds;
    }

    private static void ResetArea()
    {
        Craters = SelfGhosts = Cuts = CutTries = CenterRides = Waves = Absorbs = GapGhosts = AreaReads = 0;
        areas.Clear();
        craters.Clear();
        areaOwners.Clear();
        areaRewarded.Clear();
        gapGhosts.Clear();
        gapSeen.Clear();
        selfGhost = null;
        lastDashTime = -10f;
        waveCharge = 0f;
        waveUntil = 0f;
    }

    /// <summary>Oda / sahne degisti: alan okuma odulu kayitlari atilir (kraterler kendi suresiyle duser).</summary>
    private static void ClearAreaHistory()
    {
        areaRewarded.Clear();
    }

    /// <summary>Tehdit defterinden silinmis alan tehditlerinin odul kaydi atilir (K03): o tehdit artik okunamaz.</summary>
    private static void PruneAreaHistory()
    {
        OnseziReadRules.ForgetClosedThreats(areaRewarded, CombatCore.Threats, idScratch);
    }

    /// <summary>Dusmanin suren hamlesi alan dairesi ya da mermi halkasi/yelpazesi mi (yakin dovus hayaleti almaz).</summary>
    private static bool IsAreaOrVolley(EnemyBase e)
    {
        ThreatRecord r = e.CurrentThreatId != 0 ? CombatCore.Threats.Get(e.CurrentThreatId) : null;
        if (r != null && r.IsOpen && r.areaCircle) return true;
        return e is EnemyBoss boss && boss.TryForeseeVolley(volleyDirs, out _, out _);
    }

    private static EnemyBrain OwnerOf(int ownerId)
    {
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
            if (enemies[i] is EnemyBrain b && b != null && ThreatBridge.EntityId(b) == ownerId) return b;
        return null;
    }

    private void UpdateArea(int tier)
    {
        if (hooked != null && hooked.currentState == PlayerController.PlayerState.Dodging) lastDashTime = Time.time;
        if (waveCharge > 0f && Time.time > waveUntil) waveCharge = 0f;
        areaOwners.Clear();
        float now = Time.time;
        if (tier > 0)
        {
            float window = WindowFor(tier);
            openThreats.Clear();
            CombatCore.Threats.CollectOpen(openThreats);
            foreach (ThreatRecord r in openThreats)
            {
                if (r == null || !r.IsOpen || !r.areaCircle || r.areaRadius <= 0.05f) continue;
                float left = r.hitAt - now;
                if (left <= 0f || left > window) continue;
                if (!areas.TryGetValue(r.id, out AreaInfo info))
                {
                    info = new AreaInfo { owner = OwnerOf(r.info.ownerId) };
                    areas[r.id] = info;
                    Craters++;
                    Glimpse();
                    OnseziSound.Play(OnseziSound.Kind.EchoArea, 0.35f);
                }
                info.center = new Vector2(r.areaCenterX, r.areaCenterY);
                info.radius = r.areaRadius;
                info.hitAt = r.hitAt;
            }
        }

        Vector2 p = hooked != null ? (Vector2)hooked.transform.position : new Vector2(9999f, 9999f);
        bool inside = false;
        areaDrop.Clear();
        foreach (KeyValuePair<int, AreaInfo> pair in areas)
        {
            AreaInfo a = pair.Value;
            float left = a.hitAt - now;
            if (tier == 0 || left < -0.15f || a.owner != null && a.owner.IsDying && left > 0.05f) { areaDrop.Add(pair.Key); continue; }
            bool playerIn = Vector2.Distance(p, a.center) <= a.radius;
            if (playerIn && left > 0f && !a.cut) inside = true;
            if (a.owner != null && left > 0f) areaOwners[a.owner] = a.center;
            if (!a.converged && left <= 0f)
            {
                a.converged = true;
                if (!a.cut) { Converges++; OnseziSound.Play(OnseziSound.Kind.Converge, 0.35f); }
            }
            if (!a.centerChecked && left <= CenterLead)
            {
                a.centerChecked = true;
                TryCenter(pair.Key, a, p, playerIn);
            }
            if (!craters.TryGetValue(pair.Key, out Crater c)) craters[pair.Key] = c = Crater.Make(pair.Key);
            bool sealedLook = a.owner != null && a.owner.IsSealed;
            c.Show(a.center, a.radius, Mathf.Clamp01(left / Mathf.Max(0.01f, Window[Mathf.Max(1, tier)])), a.cut, a.cutDir, sealedLook);
        }
        foreach (int id in areaDrop)
        {
            areas.Remove(id);
            if (craters.TryGetValue(id, out Crater c)) { c.Destroy(); craters.Remove(id); }
        }

        UpdateSelfGhost(inside, p);
        UpdateGaps(tier);
    }

    private void UpdateSelfGhost(bool inside, Vector2 p)
    {
        if (!inside || hooked == null)
        {
            if (selfGhost != null) { selfGhost.Destroy(); selfGhost = null; }
            return;
        }
        if (selfGhost != null && (Vector2.Distance(selfGhostAt, p) > 0.4f || Time.time - selfGhostBakedAt > 0.25f))
        {
            selfGhost.Destroy();
            selfGhost = null;
        }
        if (selfGhost == null)
        {
            selfGhost = Ghost.MakeSelf(hooked);
            selfGhostAt = p;
            selfGhostBakedAt = Time.time;
            SelfGhosts++;
        }
        selfGhost.Show(0.4f, SelfGhostColor);
    }

    /// <summary>Darbe aninda kraterin ortasinda Dash: hasar yok, siradaki savurus alan dalgasi.</summary>
    private static void TryCenter(int id, AreaInfo a, Vector2 p, bool playerIn)
    {
        if (!playerIn || a.cut) return;
        if (Vector2.Distance(p, a.center) > Mathf.Max(CenterMin, a.radius * CenterFraction)) return;
        if (Time.time - lastDashTime > DashGrace) return;
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r == null || !r.IsOpen) return;
        CombatCore.Threats.Defend(id, ThreatOutcome.Dodged, CombatCore.Now);
        CenterRides++;
        PlayerCombat combat = Object.FindAnyObjectByType<PlayerCombat>();
        waveCharge = Mathf.Max(8f, combat != null ? combat.GetFormBaseHitDamage() * WaveFactor : 12f);
        waveUntil = Time.time + WaveSeconds;
        RewardArea(id);
        PopupAt(p, "MERKEZ");
        OnseziSound.Play(OnseziSound.Kind.Center);
    }

    /// <summary>
    /// Savurus hazirligi: gedik denemesi. Krater basina tek deneme hakki burada harcanir (iptal edilen savurus geri vermez:
    /// basla-iptal-yeniden dene ile zaman yoklanamaz); zamani tutan krater aday olur, darbe taahhutte kesilir (CommitAreaSwing).
    /// </summary>
    private static void CollectAreaCuts(PlayerAttackFeedbackData data)
    {
        if (Tier < CutMinTier) return;
        Vector2 p = data.origin;
        float impact = Time.time + Mathf.Max(0f, data.impactTime);
        foreach (KeyValuePair<int, AreaInfo> pair in areas)
        {
            AreaInfo a = pair.Value;
            if (a.tried || a.cut || a.hitAt <= Time.time || Vector2.Distance(p, a.center) > a.radius) continue;
            a.tried = true; // tek deneme
            CutTries++;
            if (Mathf.Abs(impact - a.hitAt) > CutWindow) continue;
            pendingCuts.Add(pair.Key);
        }
    }

    /// <summary>
    /// Savurus taahhut edildi: merkez dalgasi (hazirsa) cikar ve aday kraterlerin darbesi kesilir (gedik). Taahhutten once
    /// iptal edilen savurus buraya hic gelmez: dalga yuku harcanmaz, alan tehdidi savunulmus sayilmaz, can verilmez.
    /// </summary>
    private static void CommitAreaSwing(PlayerAttackFeedbackData data)
    {
        // Etki taahhut anindaki yerde (Hazirlikta sinirli yurume olabilir); saldiran yoksa hazirlik anindaki yer.
        Vector2 p = data.attacker != null ? (Vector2)data.attacker.transform.position : (Vector2)data.origin;
        if (WaveReady)
        {
            float dmg = waveCharge;
            waveCharge = 0f;
            Waves++;
            // K08 (kullanici karari C): dalga oyuncunun kilic darbesi degil, savurusla birakilan alan etkisidir: ikincil yol.
            // Miktar ayni; denge baskisi birincil yolun ortuk payi kadar surer ama dalga dengeyi kiramaz, gard sayacina
            // islemez, saldiriyi kesmez, kirilma olgusu (XP, Savunma Butcesi ilerlemesi) ve dusman tepkisi uretmez. Kaynak
            // oyuncudur: yalniz dalgayla olen dusman da oyuncunun dokundugu dusman sayilir (ganimet sahipligi, K34).
            GameObject source = data.attacker != null ? data.attacker
                : (instance != null && instance.hookedCombat != null ? instance.hookedCombat.gameObject : null);
            float balance = EffectDamagePolicy.SecondaryBalance(dmg);
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (i >= enemies.Count) continue; // olen dusman listeden duser
                EnemyBase e = enemies[i];
                if (e != null && !e.IsDying && Vector2.Distance(e.transform.position, p) <= WaveRadius)
                    e.TakeSecondaryDamage(dmg, balance, source);
            }
            PopupAt(p, "DALGA");
        }
        for (int i = 0; i < pendingCuts.Count; i++)
        {
            int id = pendingCuts[i];
            if (!areas.TryGetValue(id, out AreaInfo a) || a.cut) continue;
            ThreatRecord r = CombatCore.Threats.Get(id);
            if (r == null || !r.IsOpen) continue; // darbe taahhutten once indi ya da tehdit kapandi
            CombatCore.Threats.Defend(id, ThreatOutcome.Dodged, CombatCore.Now);
            a.cut = true;
            a.cutDir = data.direction.sqrMagnitude > 0.0001f ? data.direction.normalized : Vector2.right;
            Cuts++;
            RewardArea(id);
            PopupAt(p, "GEDİK");
            OnseziSound.Play(OnseziSound.Kind.Cut);
        }
    }

    /// <summary>ThreatBridge.ApplyHit: gorulen alan darbesi Kanli Kabul penceresine geldiyse yarisi Tempo'ya doner.</summary>
    public static float AbsorbArea(GameObject playerObject, int threatId, float damage)
    {
        if (damage <= 0f || threatId == 0 || areas.Count == 0 || !RulesActive || Tier == 0 || !areas.ContainsKey(threatId)) return damage;
        HeroFormController form = playerObject.GetComponent<HeroFormController>();
        if (form == null || !form.IsBloodAcceptActive) return damage;
        float take = damage * AbsorbShare;
        if (TempoManager.Instance != null) TempoManager.Instance.AddTempo(take, TempoChangeCause.Gain);
        Absorbs++;
        RewardArea(threatId);
        PopupAt(playerObject.transform.position, "YUTMA");
        OnseziSound.Play(OnseziSound.Kind.Guard);
        return damage - take;
    }

    private static void RewardArea(int id)
    {
        if (!areaRewarded.Add(id)) return;
        AreaReads++;
        GrantRead();
    }

    private static void PopupAt(Vector2 at, string text)
    {
        CombatCallout.ShowDynamic(CalloutCatalog.OnseziPrefix, (Vector3)at + Vector3.up * 1.6f, text, new Color(0.66f, 0.55f, 0.98f));
    }

    private static void UpdateGaps(int tier)
    {
        gapSeen.Clear();
        if (tier > 0)
        {
            float window = WindowFor(tier);
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (!(enemies[i] is EnemyBoss boss) || boss == null || boss.IsDying) continue;
                if (!boss.TryForeseeVolley(volleyDirs, out Vector2 origin, out float left) || left <= 0f || left > window || volleyDirs.Count < 2) continue;
                gapSeen.Add(boss);
                if (!gapGhosts.TryGetValue(boss, out GapGhost g))
                {
                    g = new GapGhost(boss.name);
                    gapGhosts[boss] = g;
                    GapGhosts++;
                    Glimpse();
                    OnseziSound.Play(OnseziSound.Kind.EchoShot, 0.3f);
                }
                g.Show(origin, volleyDirs, Mathf.Clamp01(left / Mathf.Max(0.01f, window)));
            }
        }
        gapDrop.Clear();
        foreach (KeyValuePair<EnemyBoss, GapGhost> pair in gapGhosts)
            if (pair.Key == null || !gapSeen.Contains(pair.Key)) gapDrop.Add(pair.Key);
        foreach (EnemyBoss b in gapDrop) { gapGhosts[b].Destroy(); gapGhosts.Remove(b); }
    }

    private static Vector3 Ground(Vector2 p, float lift = 0.03f)
    {
        Vector3 w = Ghost.World(p);
        return IsoStage.ActiveCamera != null ? w + Iso3DSettings.Tilt * Vector3.up * lift : w;
    }

    /// <summary>Gelecegin kirik zemini: kenari kirpik disk, merkezden catlaklar; gedikte kilic yonunde bosluk.</summary>
    private sealed class Crater
    {
        private const int Segments = 40;
        private GameObject root;
        private Mesh mesh;
        private MeshRenderer fill;
        private readonly List<LineRenderer> cracks = new List<LineRenderer>();
        private readonly float[] jag = new float[Segments];
        private readonly float[] crackAngles = new float[5];
        private Vector2 lastCenter = new Vector2(float.NaN, 0f);
        private float lastRadius;
        private bool lastCut;
        private MaterialPropertyBlock block;
        private readonly Vector3[] verts = new Vector3[Segments * 2 + 1];
        private readonly List<int> tris = new List<int>();

        public static Crater Make(int seed)
        {
            var c = new Crater { block = new MaterialPropertyBlock() };
            c.root = new GameObject("OnseziCrater_" + seed);
            c.root.transform.SetParent(VisualRoot(), false);
            var rng = new System.Random(seed);
            for (int i = 0; i < Segments; i++) c.jag[i] = 0.9f + (float)rng.NextDouble() * 0.16f;
            for (int i = 0; i < c.crackAngles.Length; i++) c.crackAngles[i] = (i + (float)rng.NextDouble() * 0.6f) * 360f / c.crackAngles.Length;
            c.mesh = new Mesh { name = "OnseziCrater" };
            c.root.AddComponent<MeshFilter>().sharedMesh = c.mesh;
            c.fill = c.root.AddComponent<MeshRenderer>();
            c.fill.sharedMaterial = GhostMaterial();
            c.fill.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.fill.receiveShadows = false;
            for (int i = 0; i < c.crackAngles.Length; i++)
            {
                var go = new GameObject("Crack");
                go.transform.SetParent(c.root.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = GhostMaterial();
                lr.useWorldSpace = true;
                lr.positionCount = 4;
                lr.startWidth = 0.07f;
                lr.endWidth = 0.015f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                c.cracks.Add(lr);
            }
            return c;
        }

        private static bool InGap(float deg, bool cut, float cutDeg) =>
            cut && Mathf.Abs(Mathf.DeltaAngle(deg, cutDeg)) <= CutGapDegrees * 0.5f;

        public void Show(Vector2 center, float radius, float left01, bool cut, Vector2 cutDir, bool sealedLook)
        {
            float cutDeg = Mathf.Atan2(cutDir.y, cutDir.x) * Mathf.Rad2Deg;
            if ((center - lastCenter).sqrMagnitude > 0.0025f || Mathf.Abs(radius - lastRadius) > 0.01f || cut != lastCut)
            {
                lastCenter = center; lastRadius = radius; lastCut = cut;
                verts[0] = Ground(center);
                for (int i = 0; i < Segments; i++)
                {
                    float a = 360f / Segments * i * Mathf.Deg2Rad;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    verts[1 + i] = Ground(center + d * radius * jag[i]);
                    verts[1 + Segments + i] = Ground(center + d * radius * jag[i] * 0.82f);
                }
                tris.Clear();
                for (int i = 0; i < Segments; i++)
                {
                    int j = (i + 1) % Segments;
                    float mid = 360f / Segments * (i + 0.5f);
                    if (InGap(mid, cut, cutDeg)) continue;
                    // ic disk (soluk) + dis halka (koyu kenar): ayni malzeme, iki ucgen grubu
                    tris.Add(0); tris.Add(1 + Segments + i); tris.Add(1 + Segments + j);
                    tris.Add(1 + Segments + i); tris.Add(1 + i); tris.Add(1 + j);
                    tris.Add(1 + Segments + i); tris.Add(1 + j); tris.Add(1 + Segments + j);
                }
                mesh.Clear();
                mesh.vertices = verts;
                var colors = new Color[verts.Length];
                for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1f, 1f, 1f, i == 0 ? 0.35f : i <= Segments ? 1f : 0.45f);
                mesh.colors = colors;
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                for (int k = 0; k < cracks.Count; k++)
                {
                    float a0 = crackAngles[k];
                    bool hidden = InGap(a0, cut, cutDeg);
                    cracks[k].enabled = !hidden;
                    if (hidden) continue;
                    for (int s = 0; s < 4; s++)
                    {
                        float t = (s + 1) / 4f;
                        float a = (a0 + (s % 2 == 0 ? 7f : -7f)) * Mathf.Deg2Rad;
                        cracks[k].SetPosition(s, Ground(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.92f * t, 0.035f));
                    }
                }
            }
            Color c = sealedLook ? SealColor : cut ? new Color(0.55f, 0.95f, 1f, 1f) : CraterColor;
            c.a = Mathf.Lerp(0.55f, 0.2f, left01);
            block.SetColor("_Color", c);
            fill.SetPropertyBlock(block);
            Color line = c;
            line.a = Mathf.Min(1f, c.a * 1.5f);
            foreach (LineRenderer lr in cracks) { lr.startColor = line; lr.endColor = new Color(line.r, line.g, line.b, line.a * 0.4f); }
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
            if (mesh != null) Object.Destroy(mesh);
        }
    }

    /// <summary>Mermi halkasi/yelpazesi: ardisik mermi yonlerinin tam ortasinda (guvenli bosluk) mor izler.</summary>
    private sealed class GapGhost
    {
        private readonly GameObject root;
        private readonly List<LineRenderer> lines = new List<LineRenderer>();

        public GapGhost(string owner) { root = new GameObject("OnseziGaps_" + owner); root.transform.SetParent(VisualRoot(), false); }

        public void Show(Vector2 origin, List<Vector2> dirs, float left01)
        {
            bool ring = dirs.Count > 2 && IsRing(dirs);
            int gaps = ring ? dirs.Count : dirs.Count - 1;
            while (lines.Count < gaps)
            {
                var go = new GameObject("Gap");
                go.transform.SetParent(root.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = GhostMaterial();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = 0.05f;
                lr.endWidth = 0.22f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lines.Add(lr);
            }
            Color c = ShotGhostColor;
            c.a = Mathf.Lerp(0.75f, 0.3f, left01);
            for (int i = 0; i < lines.Count; i++)
            {
                lines[i].enabled = i < gaps;
                if (i >= gaps) continue;
                Vector2 a = dirs[i], b = dirs[(i + 1) % dirs.Count];
                Vector2 mid = (a + b).sqrMagnitude > 0.0001f ? (a + b).normalized : new Vector2(-a.y, a.x);
                lines[i].SetPosition(0, Ground(origin + mid * 0.8f, 0.05f));
                lines[i].SetPosition(1, Ground(origin + mid * GapLength, 0.05f));
                lines[i].startColor = new Color(c.r, c.g, c.b, c.a * 0.3f);
                lines[i].endColor = c;
            }
        }

        // Halka: yonler tam cevreyi esit adimla kaplar (yelpaze bir yay).
        private static bool IsRing(List<Vector2> dirs)
        {
            float step = 360f / dirs.Count;
            return Mathf.Abs(Vector2.SignedAngle(dirs[dirs.Count - 1], dirs[0]) - step) < 1f;
        }

        public void Destroy() { if (root != null) Object.Destroy(root); }
    }
}
