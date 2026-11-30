using System;
using UnityEngine;

/// <summary>
/// Dusman yakin dovus savurusu: dusman icin bir BladeSweep kurar ve oyuncuya temasi
/// EnemyPlayerHitUtility.ApplyMeleeHit ile cozer (parry, dash dokunulmazligi, hasar eski yolla ayni).
///
/// Savurus prosedurel yaydir (BeginArc); yonu EnemyBase.CurrentAttackMotion'dan gelir. Ileride
/// bladeBase/bladeTip atanip ayni BladeSweep BeginTracked ile de kullanilabilir.
/// Bilesen calisma aninda eklenir (GetOrAdd); prefab degisikligi gerekmez.
/// </summary>
[DisallowMultipleComponent]
public class EnemyBladeSwing : MonoBehaviour
{
    [Tooltip("Bicagin kalinligi (yaricap, oyun birimi).")]
    public float bladeRadius = 0.14f;
    [Tooltip("Bicagin dusmana en yakin noktasi.")]
    public float innerRadius = 0.25f;
    [Tooltip("Savurus izini Game penceresinde ciz.")]
    public bool showTrail = true;
    public Color trailInnerColor = new Color(0.94f, 0.27f, 0.27f, 0.35f);
    public Color trailOuterColor = new Color(1f, 0.55f, 0.55f, 0.9f);
    public bool logHits;

    private EnemyBase enemy;
    private BladeSweep sweep;
    private bool clockwise;

    public bool IsSwinging => sweep != null && sweep.IsActive;
    /// <summary>Son savurusun tehdit kimligi (kilic carpismasi ve parry bunu cozer); yoksa 0.</summary>
    public int ThreatId { get; private set; }
    public BladeSweep Sweep => EnsureSweep();

    public static EnemyBladeSwing GetOrAdd(EnemyBase owner)
    {
        if (owner == null) return null;
        var swing = owner.GetComponent<EnemyBladeSwing>();
        if (swing == null) swing = owner.gameObject.AddComponent<EnemyBladeSwing>();
        swing.enemy = owner;
        return swing;
    }

    /// <summary>
    /// Nisan yonunde, nisanin iki yanina esit acilan bir yay savurur. Oyuncuya en fazla bir kez temas eder.
    /// Parry edilirse savurus hemen biter. Ardisik savuruslar yonu degistirir (sag-sol).
    /// </summary>
    public void Swing(Vector2 aim, float reach, float arcDegrees, float seconds, float damage,
        Action<EnemyPlayerHitResult> onPlayerResult = null, bool unparryable = false)
    {
        var s = EnsureSweep();
        // Yay yonu uyarilan hareketle ayni olsun (animasyon ve carpisma eslesmesi tutarli kalsin).
        clockwise = enemy != null ? AttackMotionUtility.ClockwiseFor(enemy.CurrentAttackMotion, !clockwise) : !clockwise;
        bool playerResolved = false;
        // Tehdit kimligi: uyaridan gelen acik tehdit, yoksa (uyarisiz saldiri) savurus aninda yenisi.
        int threatId = enemy != null ? enemy.AcquireThreatForSwing(unparryable, damage) : 0;
        ThreatId = threatId;
        // Uyarisiz savurusun alani savurustan gelir (uyarili olanin alani uyaridadir; ustune yazilmaz).
        ThreatRecord threatRecord = CombatCore.Threats.Get(threatId);
        if (threatRecord != null && threatRecord.areaReach <= 0f)
            ThreatBridge.SetArea(threatId, aim, reach, arcDegrees);
        // Temas BeginArc icinde de cozulebilir: bayraklar savurus baslamadan yazilir.
        s.threatId = threatId;
        s.unparryable = unparryable;

        s.BeginArc(aim, innerRadius, reach, arcDegrees, seconds, clockwise, (col, point) =>
        {
            if (playerResolved || col == null || !col.CompareTag("Player")) return;
            playerResolved = true;

            Vector2 origin = enemy != null ? (Vector2)enemy.transform.position : (Vector2)transform.position;
            // Takas icin ertelenen darbe: "isabet" tepkisi (sendeleme, lastStrikeLanded) yalniz darbe gercekten uygulaninca
            // ikinci bir sonucla (damaged = true) gelir; ilk sonuc pending tasir.
            // V3: yonlu savunma bicagin oyuncuya degdigi noktadan karar verir (saldirganin merkezinden degil).
            EnemyPlayerHitResult result = EnemyPlayerHitUtility.ApplyMeleeHitAt(enemy, col, origin, true, point, damage, unparryable,
                threatId, onPlayerResult != null ? (System.Action<EnemyPlayerHitResult>)(landed => onPlayerResult(landed)) : null);
            if (logHits)
                Debug.Log($"EnemyBladeSwing ({name}): oyuncu temasi parry={result.parried} dodge={result.dodged} hasar={result.damaged}", this);

            onPlayerResult?.Invoke(result);
            if (result.parried) s.End();
        }, null);
        s.unparryable = unparryable;
    }

    /// <summary>
    /// Eski anlik daire vurusunun (merkez, yaricap) yerine gecen savurus: dusmandan daire merkezine dogru,
    /// daireyi menzil olarak kapsayan bir yay. Merkez dusmanin ustundeyse nisan yonu fallbackAim olur.
    /// </summary>
    public void SwingAtCircle(Vector2 center, float radius, Vector2 fallbackAim, float arcDegrees, float seconds,
        float damage, Action<EnemyPlayerHitResult> onPlayerResult = null, bool unparryable = false)
    {
        Vector2 toCenter = center - (Vector2)transform.position;
        Vector2 aim = toCenter.sqrMagnitude > 0.01f ? toCenter : fallbackAim;
        Swing(aim, toCenter.magnitude + Mathf.Max(0.05f, radius), arcDegrees, seconds, damage, onPlayerResult, unparryable);
    }

    /// <summary>Coroutine icinde savurus bitene kadar bekler.</summary>
    public System.Collections.IEnumerator WaitUntilDone()
    {
        while (IsSwinging) yield return null;
    }

    /// <summary>Calisan savurusu keser (sersemleme, olum).</summary>
    public void Cancel()
    {
        if (sweep != null) sweep.End();
    }

    private BladeSweep EnsureSweep()
    {
        if (sweep != null) return sweep;
        if (enemy == null) enemy = GetComponent<EnemyBase>();

        var child = new GameObject("EnemyBladeSweep");
        child.transform.SetParent(transform, false);
        sweep = child.AddComponent<BladeSweep>();
        sweep.owner = gameObject;
        sweep.bladeRadius = bladeRadius;
        sweep.hitTriggers = true;
        sweep.showInGame = showTrail;
        sweep.trailInnerColor = trailInnerColor;
        sweep.trailOuterColor = trailOuterColor;
        sweep.trailTime = 0.22f;
        return sweep;
    }

    private void OnDisable() => Cancel();
}
