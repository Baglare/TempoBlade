using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// DENEME, varsayilan KAPALI (SliceState.smoothVisuals). Fizik 50 Hz'dir ve govdeler ara degerlenmez; bu bilesen yalniz
/// GORSEL koku (Iso3DVisual) son iki fizik adiminin arasinda cizer. Rigidbody2D, collider, nisan, isabet ve yapay zeka konumu
/// okunur, yazilmaz. Bedeli: gorsel, oynanis konumunun en cok bir fizik adimi gerisindedir (olculur).
/// Iso3DVisual konumunu her kare yeniden yazdigi icin kayma birikmez, bilesen kapaninca iz kalmaz.
/// Sifirlanir: Dash, isinlanma ya da buyuk adim, itilme/hasar, Clash, olum ve dusmanda Observe/Position disindaki durumlar.
/// </summary>
[DefaultExecutionOrder(440)] // Iso3DVisual'dan sonra, SliceClashSpacing'den (450) ve iskeletten (500) once
[DisallowMultipleComponent]
public class SliceVisualSmoothing : MonoBehaviour
{
    /// <summary>Tek fizik adiminda bundan buyuk yer degistirme isinlanma ya da atilmadir (m; 0,02 sn'de 17,5 m/sn).</summary>
    private const float MaxStep = 0.35f;
    private const float HurtHold = 0.35f, ClashHold = 0.8f;

    private sealed class Track
    {
        public Iso3DVisual visual;
        public Transform target;
        public EnemyBase enemy;
        public Vector2 previous, current;
        public float health, heldUntil;
        public int steps; // sifirlamadan sonra gorulen adim: iki adim olmadan ara deger yok
    }

    private readonly Dictionary<Transform, Track> tracks = new Dictionary<Transform, Track>();
    private readonly List<Transform> gone = new List<Transform>();
    private readonly WaitForFixedUpdate afterStep = new WaitForFixedUpdate();
    private PlayerCombat player;
    private PlayerController controller;
    private bool dashing;

    /// <summary>Olcum: bu karede gorsel ile oynanis konumu arasindaki uzaklik (oyun duzlemi, m); izlenmiyorsa 0.</summary>
    public float OffsetOf(Transform target) => offsets.TryGetValue(target, out float v) ? v : 0f;

    private readonly Dictionary<Transform, float> offsets = new Dictionary<Transform, float>();

    private void OnEnable()
    {
        BladeClash.OnClashResolved += HandleClash;
        StartCoroutine(AfterPhysics());
    }

    private void OnDisable()
    {
        BladeClash.OnClashResolved -= HandleClash;
        Bind(null);
        StopAllCoroutines();
        Clear();
    }

    private void Clear()
    {
        tracks.Clear();
        offsets.Clear();
    }

    private void HandleClash(GameObject hero, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (hero != null) Hold(hero.transform, ClashHold);
        if (enemy != null) Hold(enemy.transform, ClashHold);
    }

    private void Hold(Transform target, float seconds)
    {
        if (!tracks.TryGetValue(target, out Track t)) return;
        t.heldUntil = Mathf.Max(t.heldUntil, Time.time + seconds);
        t.steps = 0;
    }

    private void Bind(PlayerCombat next)
    {
        if (player == next) return;
        if (controller != null)
        {
            controller.OnDodgeStarted -= DashStarted;
            controller.OnDodgeEnded -= DashEnded;
        }
        player = next;
        controller = next != null ? next.GetComponent<PlayerController>() : null;
        dashing = false;
        if (controller == null) return;
        controller.OnDodgeStarted += DashStarted;
        controller.OnDodgeEnded += DashEnded;
    }

    private void DashStarted(Vector2 direction) => dashing = true;

    private void DashEnded()
    {
        dashing = false;
        if (player != null) Hold(player.transform, 0.05f);
    }

    private static bool Wanted => AstralSlice.Active && SliceState.smoothVisuals;

    // Fizik adimindan SONRA: kaydedilen konum o adimin sonucudur.
    private IEnumerator AfterPhysics()
    {
        while (true)
        {
            yield return afterStep;
            if (!Wanted) continue;
            foreach (Track t in tracks.Values)
            {
                if (t.target == null) continue;
                Vector2 now = t.target.position;
                t.previous = t.steps == 0 ? now : t.current;
                t.current = now;
                t.steps = (now - t.previous).magnitude > MaxStep ? 0 : t.steps + 1;
            }
        }
    }

    private void LateUpdate()
    {
        offsets.Clear();
        if (!Wanted)
        {
            if (tracks.Count > 0) tracks.Clear();
            Bind(null);
            return;
        }
        SliceRoot root = SliceRoot.Instance;
        Bind(root != null ? root.Player : null);
        if (player != null) Track3D(player.transform, null, player.currentHealth, player.IsDead || dashing);
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null) continue;
            EnemyBrain brain = e as EnemyBrain;
            bool calm = brain != null && (brain.BrainState == EnemyBrainState.Observe || brain.BrainState == EnemyBrainState.Position);
            Track3D(e.transform, e, e.CurrentHealth, e.IsDying || !calm);
        }
        gone.Clear();
        foreach (Transform key in tracks.Keys)
            if (key == null) gone.Add(key);
        for (int i = 0; i < gone.Count; i++) tracks.Remove(gone[i]);
    }

    private void Track3D(Transform target, EnemyBase enemy, float health, bool blocked)
    {
        if (!tracks.TryGetValue(target, out Track t))
        {
            Iso3DVisual visual = target.GetComponentInChildren<Iso3DVisual>(true);
            if (visual == null) return;
            tracks[target] = t = new Track { visual = visual, target = target, enemy = enemy, health = health };
        }
        if (health < t.health - 0.001f) t.heldUntil = Mathf.Max(t.heldUntil, Time.time + HurtHold);
        t.health = health;
        Vector2 now = target.position;
        // Fizik adimi disinda yazilan konum (isinlanma, Transform'a dogrudan yazma): ara deger yok.
        bool written = t.steps > 0 && (now - t.current).sqrMagnitude > 1e-6f;
        if (blocked || written || Time.time < t.heldUntil)
        {
            t.steps = 0;
            return;
        }
        if (t.steps < 2 || t.visual == null || !t.visual.isActiveAndEnabled) return;

        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Mathf.Max(1e-4f, Time.fixedDeltaTime));
        Vector2 offset = Vector2.Lerp(t.previous, t.current, alpha) - t.current;
        Vector3 p = t.visual.transform.position;
        float y = p.y + offset.y;
        t.visual.transform.position = new Vector3(p.x + offset.x, y, p.z + Iso3DSettings.DepthForY(y) - Iso3DSettings.DepthForY(p.y));
        offsets[target] = offset.magnitude;
    }
}
