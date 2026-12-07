using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Astral gorunumun ortak parcasi: silah ve animasyon kataloglari, karakter govdeleri, yumusatilmis savurus renkleri ve
/// kademe perdesi. YALNIZ gorunumdur: kayda, oda akisina, forma, sahneye ve savas mekanigine dokunmaz; kapiyi
/// (AstralSlice) da acip kapatmaz. Dilimde SliceRoot, ana oyunda AstralGameplayLook kullanir.
/// </summary>
public sealed class AstralLook
{
    private readonly CharacterVisualCatalogSO characters;
    private readonly WeaponVisualCatalogSO weaponVisuals;
    private readonly CombatAnimationLibrarySO animations;

    private readonly HashSet<EnemyBase> dressed = new HashSet<EnemyBase>();
    private readonly Dictionary<BladeSweep, (Color inner, Color outer)> softened =
        new Dictionary<BladeSweep, (Color inner, Color outer)>();
    private UnityEngine.UI.Image transitionVeil;
    private bool transitionVeilWas;

    public AstralLook(CharacterVisualCatalogSO characters, WeaponVisualCatalogSO weaponVisuals, CombatAnimationLibrarySO animations)
    {
        this.characters = characters;
        this.weaponVisuals = weaponVisuals;
        this.animations = animations;
    }

    /// <summary>Kataloglari ve durus katmanini verir. Hepsi yalniz AstralSlice.Active iken okunur.</summary>
    public void Open(GameObject host)
    {
        WeaponVisualCatalogSO.SliceOverride = weaponVisuals;
        CombatAnimationLibrarySO.SliceOverride = animations;
        HeroAnimatorDriver.StanceLayerEnabled = animations != null;
        if (host.GetComponent<SliceVisualSmoothing>() == null) host.AddComponent<SliceVisualSmoothing>(); // secenek kapaliyken is yapmaz
    }

    /// <summary>Open'in verdiklerini geri alir (perde haric: sahibi once HideTransitionVeil(false) cagirir).</summary>
    public void Close()
    {
        RestoreSweeps();
        WeaponVisualCatalogSO.SliceOverride = null;
        CombatAnimationLibrarySO.SliceOverride = null;
        HeroAnimatorDriver.StanceLayerEnabled = false;
    }

    public void DressHero(PlayerCombat player)
    {
        if (player != null && characters != null)
            AstralCharacterVisual.Attach(player.GetComponentInChildren<Iso3DVisual>(true), characters.Hero);
    }

    /// <summary>
    /// Yeni govdesi olan dusman turleri onu giyer; digerleri eski modelle kalir (yalniz gorunum). onlyCovered: yeni govdesi
    /// olmayan turlere olcek korumasi ve bakis bileseni de eklenmez (ana oyunda denenmemis turlere hic dokunulmaz).
    /// </summary>
    public void DressEnemies(bool onlyCovered)
    {
        PruneGone();
        if (characters == null) return;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || !dressed.Add(e)) continue;
            CharacterVisualCatalogSO.Entry entry = characters.EnemyFor(e);
            if (onlyCovered && entry == null) continue;
            SliceScaleGuard.Attach(e);
            SliceEnemyFacing.Attach(e);
            AstralCharacterVisual.Attach(e.GetComponentInChildren<Iso3DVisual>(true), entry);
        }
    }

    // Geometri, sure, tarama ve hasar degismez; kapi kapaninca ilk renkler geri konur.
    public void SoftenSweeps()
    {
        if (!AstralSlice.Active)
        {
            RestoreSweeps();
            return;
        }
        PruneGone();
        IReadOnlyList<BladeSweep> sweeps = BladeSweep.ActiveSweeps;
        for (int i = 0; i < sweeps.Count; i++)
        {
            BladeSweep s = sweeps[i];
            if (s == null || softened.ContainsKey(s)) continue;
            softened[s] = (s.trailInnerColor, s.trailOuterColor);
            bool enemy = s.GetComponentInParent<EnemyBase>() != null;
            Color c = enemy ? new Color(0.94f, 0.27f, 0.27f) : new Color(0.133f, 0.827f, 0.933f); // Art Bible 2.1: tehdit / savunma
            s.trailInnerColor = new Color(c.r, c.g, c.b, 0.05f);
            s.trailOuterColor = new Color(c.r, c.g, c.b, 0.28f);
        }
    }

    private const int PruneEveryFrames = 120;
    private static readonly System.Predicate<EnemyBase> EnemyGone = e => e == null;
    private readonly List<BladeSweep> goneSweeps = new List<BladeSweep>();
    private int nextPruneFrame;

    /// <summary>
    /// Yok edilmis (Unity-null) dusman ve savurus kayitlarini birakir: uzun dalgalarda ve boss cagrilarinda koleksiyonlar
    /// olu referans biriktirmesin. Seyrek calisir (karede en cok bir kez, PruneEveryFrames arayla) ve tahsis yapmaz.
    /// Yasayan kayitlara dokunmaz: giydirme ve renk yumusatma yine nesne basina bir kez yapilir.
    /// </summary>
    private void PruneGone()
    {
        int frame = Time.frameCount;
        if (frame < nextPruneFrame) return;
        nextPruneFrame = frame + PruneEveryFrames;
        if (dressed.Count > 0) dressed.RemoveWhere(EnemyGone);
        if (softened.Count == 0) return;
        foreach (KeyValuePair<BladeSweep, (Color inner, Color outer)> pair in softened)
            if (pair.Key == null) goneSweeps.Add(pair.Key);
        for (int i = 0; i < goneSweeps.Count; i++) softened.Remove(goneSweeps[i]);
        goneSweeps.Clear();
    }

    private const int CrowdSize = 6;
    private const float MaxFocusShift = 3.5f;
    private Vector2 focusVelocity;

    /// <summary>Oyuncu kadrajin altina sikismasin: odak en cok oyuncunun biraz altinda durur. LateUpdate'te cagrilir.</summary>
    public void ShiftFocus(PlayerCombat player)
    {
        Camera main = Camera.main;
        float wanted = 0f;
        if (player != null && main != null && AstralSlice.Active)
        {
            float below = EnemyBase.ActiveEnemies.Count >= CrowdSize ? 0.9f : 0.25f;
            wanted = Mathf.Clamp(player.transform.position.y - below - main.transform.position.y, -MaxFocusShift, 0f);
        }
        IsoStage.SliceFocusShift = Vector2.SmoothDamp(IsoStage.SliceFocusShift, new Vector2(0f, wanted),
            ref focusVelocity, 0.35f, Mathf.Infinity, Mathf.Max(0.0001f, Time.unscaledDeltaTime));
    }

    private void RestoreSweeps()
    {
        if (softened.Count == 0) return;
        foreach (KeyValuePair<BladeSweep, (Color inner, Color outer)> pair in softened)
        {
            if (pair.Key == null) continue;
            pair.Key.trailInnerColor = pair.Value.inner;
            pair.Key.trailOuterColor = pair.Value.outer;
        }
        softened.Clear();
    }

    /// <summary>
    /// Kademe yukselisindeki beyaz ve dususundeki kirmizi tam ekran ortu (TempoTransitionFX.flashOverlay) uyarilari kapatir.
    /// Yalniz bu Image cizilmez; bilesen, olaylar ve zamanlama calismaya devam eder. false: eski deger doner.
    /// </summary>
    public void HideTransitionVeil(bool hide)
    {
        if (hide)
        {
            if (transitionVeil != null) return;
            TempoTransitionFX fx = Object.FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include);
            if (fx == null || fx.flashOverlay == null) return;
            transitionVeil = fx.flashOverlay;
            transitionVeilWas = transitionVeil.enabled;
            transitionVeil.enabled = false;
            return;
        }
        if (transitionVeil != null) transitionVeil.enabled = transitionVeilWas;
        transitionVeil = null;
    }

    /// <summary>
    /// Olumde butun cizgiler kapatilir ama EnemyStateFeedback.Update halkayi yeniden acar. Bilesen yalniz gorseldir (durumu
    /// okuyan yok). Olumden sonra gelen bir ShowState cizgiyi "enabled" ile acabilir: bu yuzden forceRenderingOff de yazilir.
    /// Yalniz OLEN dusman; yasayanlarin halkasi ve kapi kapali davranis degismez.
    /// </summary>
    public static void HideDeadRing(EnemyBase dead)
    {
        if (!AstralSlice.Active || dead == null) return;
        EnemyStateFeedback feedback = dead.GetComponent<EnemyStateFeedback>();
        if (feedback == null) return;
        feedback.enabled = false;
        foreach (LineRenderer line in dead.GetComponentsInChildren<LineRenderer>(true))
            if (line.name == "EnemyStateRing" && line.transform.parent == dead.transform) line.forceRenderingOff = true;
    }
}
