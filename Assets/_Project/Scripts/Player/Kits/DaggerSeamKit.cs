using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Igne kiti ("dagger_seam"): dusmanlari birbirine diken hancer.
/// Dikis (Nadir) / Ses (Destansi) / Yemin + Sok (Efsanevi) / Mekik (Mitik). Butun ek hasar ikincil hasardir.
/// </summary>
public sealed class DaggerSeamKit : WeaponKitBehaviour
{
    private sealed class SeamNode
    {
        public EnemyBase enemy;
        public bool isGround;
        public Vector2 ground;

        public Vector2 Position => isGround ? ground : (enemy != null ? (Vector2)enemy.transform.position : ground);
        public bool Alive => isGround || (enemy != null && !enemy.IsDying && enemy.IsAlive);
    }

    private sealed class Seam
    {
        public readonly List<SeamNode> nodes = new List<SeamNode>(3);
        public float expireTime;
        public float mirrored;     // bu dikisten yansiyan toplam hasar (Sok icin)
        public float crossReady;   // atilma kesisi icin dikis basina bekleme
        public SeamVisual visual;
        public int EnemyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < nodes.Count; i++) if (!nodes[i].isGround) n++;
                return n;
            }
        }
    }

    private struct HitRecord
    {
        public EnemyBase enemy;
        public int attackId;
        public float time;
        public Vector2 playerPos;
    }

    private readonly List<Seam> seams = new List<Seam>();
    private readonly List<HitRecord> history = new List<HitRecord>();
    private readonly Vector2[] pointBuffer = new Vector2[3];
    private readonly Vec2f[] geoBuffer = new Vec2f[3];
    private string shownKey = "\u0001";
    private int shownIntKey = -1;

    public override string KitId => WeaponKitDefaults.DaggerKitId;
    public override string AbilityName => "Sök";
    public override float DefaultAbilityCooldown => WeaponKitDefaults.DaggerAbilityCooldown;

    private AudioSource Audio => host != null ? host.KitAudio : null;

    protected override void OnInitialized()
    {
        RefreshStatus(true);
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) ClearSeams();
        RefreshStatus(true);
    }

    // ================================================================ vurus: yansitma + dikis
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.enemy.IsDying) return;
        float now = Time.time;
        Vector2 ppos = PlayerPos;

        TryStitch(d, now, ppos);

        Seam s = FindSeam(d.enemy);
        if (s != null)
        {
            s.expireTime = now + P("seam_duration", 4f);
            Mirror(s, d);
        }

        RecordHit(d, now, ppos);
    }

    private void RecordHit(PlayerAttackHitFeedbackData d, float now, Vector2 ppos)
    {
        float window = P("seam_link_window", 1.5f);
        for (int i = history.Count - 1; i >= 0; i--)
        {
            HitRecord h = history[i];
            if (now - h.time > window || h.enemy == null) { history.RemoveAt(i); continue; }
            if (h.enemy == d.enemy && h.attackId == d.attackId) return; // ayni saldirinin ayni dusmana sonraki vuruslari
        }
        if (history.Count >= 12) history.RemoveAt(0);
        history.Add(new HitRecord { enemy = d.enemy, attackId = d.attackId, time = now, playerPos = ppos });
    }

    private void TryStitch(PlayerAttackHitFeedbackData d, float now, Vector2 ppos)
    {
        float window = P("seam_link_window", 1.5f);

        // 1) farkli saldirilarla vurulan iki FARKLI dusman
        for (int i = history.Count - 1; i >= 0; i--)
        {
            HitRecord h = history[i];
            if (now - h.time > window || h.attackId == d.attackId) continue;
            if (h.enemy == null || h.enemy == d.enemy || h.enemy.IsDying) continue;
            StitchEnemies(h.enemy, d.enemy, now);
            return;
        }

        // 2) tek hedef: ayni dusman, farkli saldiri, ters yonlerden -> yer dugumu
        if (FindSeam(d.enemy) != null) return;
        float minAngle = P("single_angle", 110f);
        Vector2 e = d.enemy.transform.position;
        for (int i = history.Count - 1; i >= 0; i--)
        {
            HitRecord h = history[i];
            if (now - h.time > window || h.attackId == d.attackId || h.enemy != d.enemy) continue;
            Vector2 a1 = e - h.playerPos;
            Vector2 a2 = e - ppos;
            if (SeamGeometry.AngleBetweenDeg(new Vec2f(a1.x, a1.y), new Vec2f(a2.x, a2.y)) < minAngle) continue;

            var seam = NewSeam(now);
            seam.nodes.Add(new SeamNode { isGround = true, ground = h.playerPos });
            seam.nodes.Add(new SeamNode { enemy = d.enemy });
            OnSeamCreated(seam);
            return;
        }
    }

    private void StitchEnemies(EnemyBase a, EnemyBase b, float now)
    {
        Seam sa = FindSeam(a);
        Seam sb = FindSeam(b);
        int max = Mathf.Max(2, Mathf.RoundToInt(P("seam_max_nodes", 3f)));
        float life = P("seam_duration", 4f);

        if (sa == null && sb == null)
        {
            var seam = NewSeam(now);
            seam.nodes.Add(new SeamNode { enemy = a });
            seam.nodes.Add(new SeamNode { enemy = b });
            OnSeamCreated(seam);
        }
        else if (sa != null && sb == null)
        {
            sa.expireTime = now + life;
            if (sa.nodes.Count < max) { sa.nodes.Add(new SeamNode { enemy = b }); OnSeamGrew(sa); }
        }
        else if (sb != null && sa == null)
        {
            sb.expireTime = now + life;
            if (sb.nodes.Count < max) { sb.nodes.Add(new SeamNode { enemy = a }); OnSeamGrew(sb); }
        }
        else
        {
            sa.expireTime = now + life;
            sb.expireTime = now + life;
        }
    }

    private Seam NewSeam(float now)
    {
        var seam = new Seam { expireTime = now + P("seam_duration", 4f), crossReady = 0f };
        seam.visual = SeamVisual.Create(fxRoot);
        seams.Add(seam);
        return seam;
    }

    private void OnSeamCreated(Seam seam)
    {
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "DİKİŞ", KitFx.Cyan, 6f);
        KitFx.PlayNote(Audio, 14, 0.3f);
        RefreshStatus(false);
    }

    private void OnSeamGrew(Seam seam)
    {
        KitFx.PlayNote(Audio, 17, 0.3f);
        RefreshStatus(false);
    }

    private Seam FindSeam(EnemyBase enemy)
    {
        for (int i = 0; i < seams.Count; i++)
            for (int j = 0; j < seams[i].nodes.Count; j++)
                if (!seams[i].nodes[j].isGround && seams[i].nodes[j].enemy == enemy) return seams[i];
        return null;
    }

    private void Mirror(Seam seam, PlayerAttackHitFeedbackData d)
    {
        bool teyel = layers.yemin && layers.oathId == WeaponKitDefaults.DaggerOathCadence && d.isAccent;
        float share;
        if (teyel) share = P("oath_teyel_mirror", 0.5f);
        else if (layers.ses && TierIndex >= P("ses_min_tier", 2f)) share = P("ses_mirror", 0.4f);
        else share = P("akort_mirror", 0.25f);

        float damage = d.healthDamage * share;
        float stability = teyel ? d.healthDamage * P("oath_teyel_stability", 1f) : 0f;
        if (damage <= 0f && stability <= 0f) return;

        for (int i = 0; i < seam.nodes.Count; i++)
        {
            SeamNode n = seam.nodes[i];
            if (n.isGround || n.enemy == d.enemy || !n.Alive) continue;
            n.enemy.TakeSecondaryDamage(damage, stability, PlayerObject);
            seam.mirrored += damage;
        }
    }

    // ================================================================ atilma: dikisi kesmek
    public override void HandleDodgeEnded()
    {
        if (!layers.akort || seams.Count == 0 || movement == null) return;
        float now = Time.time;
        Vector2 a = movement.DodgeStartPos;
        Vector2 b = PlayerPos;
        var pa = new Vec2f(a.x, a.y);
        var pb = new Vec2f(b.x, b.y);

        for (int i = 0; i < seams.Count; i++)
        {
            Seam s = seams[i];
            if (now < s.crossReady) continue;
            bool crossed = false;
            for (int j = 0; j + 1 < s.nodes.Count && !crossed; j++)
            {
                Vector2 p = s.nodes[j].Position;
                Vector2 q = s.nodes[j + 1].Position;
                crossed = SeamGeometry.SegmentsIntersect(pa, pb, new Vec2f(p.x, p.y), new Vec2f(q.x, q.y));
            }
            if (!crossed) continue;

            s.crossReady = now + P("seam_cross_cooldown", 1f);
            ApplyCross(s);
        }
    }

    private void ApplyCross(Seam s)
    {
        // Mekik hasari ve dugum konumlari tek kare icinde hesaplanir; once hasar, sonra sikistirma.
        if (layers.mythic && s.nodes.Count >= 3)
        {
            float damage = combat.GetFormBaseHitDamage() * P("mythic_damage", 0.8f);
            for (int i = 0; i < s.nodes.Count; i++)
            {
                SeamNode n = s.nodes[i];
                if (n.isGround || !n.Alive) continue;
                n.enemy.TakeSecondaryDamage(damage, 0f, PlayerObject);
            }
            if (tracker != null) tracker.PushExternalNote(ComboNote.Vurus);
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, "MEKİK", KitFx.Violet, 7f);
            KitFx.PlayNote(Audio, 19, 0.35f);
        }

        if (layers.yemin && layers.oathId == WeaponKitDefaults.DaggerOathDash && movement != null)
        {
            movement.ResetDodgeCooldown();
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "MAKAS", KitFx.Cyan, 6f);
        }

        if (layers.ses && TierIndex >= P("ses_tighten_tier", 3f))
            Tighten(s);
    }

    private void Tighten(Seam s)
    {
        int count = Mathf.Min(s.nodes.Count, geoBuffer.Length);
        for (int i = 0; i < count; i++)
        {
            Vector2 p = s.nodes[i].Position;
            geoBuffer[i] = new Vec2f(p.x, p.y);
        }
        Vec2f c = SeamGeometry.Centroid(geoBuffer, count);
        float pull = P("ses_tighten_pull", 1f);
        float stun = P("ses_tighten_stun", 0.35f);

        for (int i = 0; i < count; i++)
        {
            SeamNode n = s.nodes[i];
            if (n.isGround || !n.Alive) continue;
            // Boss'lar carpismada oldugu gibi itilmez/sersemletilmez (BladeClash boss'u disarida birakir).
            if (n.enemy is EnemyBoss) continue;

            Vec2f from = geoBuffer[i];
            Vec2f to = SeamGeometry.MoveToward(from, c, pull);
            Vector2 offset = KitFx.ClampToWalls(new Vector2(from.x, from.y), new Vector2(to.x - from.x, to.y - from.y));
            if (offset.sqrMagnitude > 0.0004f) ClashSlide.Push(n.enemy.transform, offset, 0.16f);
            n.enemy.Stun(stun);
        }
        KitFx.PlayNote(Audio, 24, 0.3f);
        KitFx.Text(new Vector3(c.x, c.y + 0.9f, 0f), "SIKI DİKİŞ", KitFx.Violet, 6f);
    }

    // ================================================================ Sok
    public override bool TryActivateAbility(float now)
    {
        if (seams.Count == 0)
        {
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Dikiş yok", KitFx.Cyan, 5f);
            return false; // bekleme baslamaz
        }

        float share = P("ability_rip_share", 0.5f);
        float tempoPer = P("ability_tempo_per_node", 4f);
        float tempo = 0f;

        var copy = new List<Seam>(seams);
        for (int i = 0; i < copy.Count; i++)
        {
            Seam s = copy[i];
            float damage = s.mirrored * share;
            for (int j = 0; j < s.nodes.Count; j++)
            {
                SeamNode n = s.nodes[j];
                if (n.isGround || !n.Alive) continue;
                if (damage > 0f) n.enemy.TakeSecondaryDamage(damage, 0f, PlayerObject);
                tempo += tempoPer;
            }
            EndSeam(s);
        }

        if (tempo > 0f && TempoManager.Instance != null) TempoManager.Instance.AddTempo(tempo);
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.6f, "SÖK!", KitFx.Violet, 8f);
        KitFx.PlayNote(Audio, 26, 0.35f);
        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera(2f, 0.15f);
        RefreshStatus(false);
        return true;
    }

    // ================================================================ yasam dongusu
    public override void Tick(float now)
    {
        bool changed = false;
        for (int i = seams.Count - 1; i >= 0; i--)
        {
            Seam s = seams[i];
            for (int j = s.nodes.Count - 1; j >= 0; j--)
                if (!s.nodes[j].Alive) s.nodes.RemoveAt(j);

            if (s.nodes.Count < 2 || s.EnemyCount < 1 || now >= s.expireTime)
            {
                EndSeam(s);
                changed = true;
                continue;
            }

            int n = Mathf.Min(s.nodes.Count, pointBuffer.Length);
            for (int j = 0; j < n; j++) pointBuffer[j] = s.nodes[j].Position;
            float life = Mathf.Clamp01((s.expireTime - now) / Mathf.Max(0.01f, P("seam_duration", 4f)));
            if (s.visual != null) s.visual.Refresh(pointBuffer, n, life);
        }
        RefreshStatus(changed);
    }

    private void EndSeam(Seam s)
    {
        if (s.visual != null) Object.Destroy(s.visual.gameObject);
        s.visual = null;
        seams.Remove(s);
    }

    private void ClearSeams()
    {
        for (int i = seams.Count - 1; i >= 0; i--) EndSeam(seams[i]);
        history.Clear();
    }

    private void RefreshStatus(bool force)
    {
        int key = seams.Count * 10 + (seams.Count == 1 ? seams[0].nodes.Count : 0) + (layers.akort ? 100 : 0);
        if (!force && key == shownIntKey) return;
        shownIntKey = key;
        string text = string.Empty;
        if (layers.akort)
        {
            if (seams.Count == 1) text = "Dikiş " + seams[0].nodes.Count + " düğüm";
            else if (seams.Count > 1) text = "Dikiş ×" + seams.Count;
            else text = "Dikiş";
        }
        if (force || text != shownKey)
        {
            shownKey = text;
            SetStatus(text);
        }
    }

    public override void Dispose()
    {
        ClearSeams();
    }
}
