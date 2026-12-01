using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hissiyat yoneticisi (Docs/design/hissiyat.md): oyuncu odakli ekran geri bildirimi.
/// - Hasar alma: kirmizi ekran kenari (darbe buyuklugune gore), agir darbede kisa duraklama, dusuk canda nabiz.
/// - Kanli Kabul: normal hasardan ayri renk.
/// - Parry: mukemmel parry'de cyan kenar + kisa yavas cekim; normal parry ve saptirmada hafif kenar.
/// - Riposte ve son anda kacis (Insan): gumus kenar.
/// - Tempo kademesi: yukselince kademe rengi, hasarla dusunce gri kenar.
/// Vurus (oyuncu -> dusman) geri bildirimi CombatFeedbackDirector'da kalir. Kendiliginden olusur, DontDestroyOnLoad;
/// oynanisi degistirmez. Siddetler GameFeelSO'dan, oyuncu ayari "Ekran parlamasi" ile carpilir.
/// </summary>
public class GameFeelDirector : MonoBehaviour
{
    public static GameFeelDirector Instance { get; private set; }

    private Image edge;
    private Image pulse;
    private Color edgeColor;
    private float edgeAlpha;
    private float edgeFadePerSecond;

    private PlayerCombat combat;
    private ParrySystem parry;
    private HeroFormController form;
    private float lastHealth = -1f;
    private float lastHurtTime = -99f;
    private TempoManager tempo;
    private TempoManager.TempoTier lastTier = TempoManager.TempoTier.T0;

    // 2. tur: olum, iyilesme, hasar alma
    private TempoBladeMeterUI meter;
    private float healPending;
    private float boundAt = -99f;
    private float healPendingSince = -1f;
    private readonly System.Collections.Generic.List<float> killTimes = new System.Collections.Generic.List<float>();
    private Image[] glitchBars;
    private float glitchUntil = -1f;
    private float nextGlitchShuffle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("GameFeelDirector");
        DontDestroyOnLoad(go);
        go.AddComponent<GameFeelDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildOverlay();
        SceneManager.sceneLoaded += HandleSceneLoaded;
        HeroFormController.OnFormAction += HandleFormAction;
        EnemyBase.OnAnyEnemyKilled += HandleEnemyKilled;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        HeroFormController.OnFormAction -= HandleFormAction;
        EnemyBase.OnAnyEnemyKilled -= HandleEnemyKilled;
        Unbind();
        Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Unbind();
        edgeAlpha = 0f;
    }

    // ═══════════ Ekran kenari ═══════════

    /// <summary>Ekran kenarinda renkli parlama. Daha guclu bir parlama varsa onu ezmez.</summary>
    public void Flash(Color color, float alpha, float seconds)
    {
        alpha *= GameFeel.FlashMultiplier;
        if (alpha <= 0.001f || seconds <= 0f) return;
        if (alpha < edgeAlpha) return;
        edgeColor = color;
        edgeAlpha = Mathf.Clamp01(alpha);
        edgeFadePerSecond = edgeAlpha / seconds;
    }

    private void Update()
    {
        TryBind();
        FlushHeal();
        UpdateGlitch();

        if (edgeAlpha > 0f)
            edgeAlpha = Mathf.Max(0f, edgeAlpha - edgeFadePerSecond * Time.unscaledDeltaTime);
        Color c = edgeColor;
        c.a = edgeAlpha;
        edge.color = c;
        edge.enabled = edgeAlpha > 0.001f;

        // Dusuk can nabzi
        GameFeelSO feel = GameFeel.Asset;
        float pulseAlpha = 0f;
        if (combat != null && combat.IsAlive && combat.MaxHealth > 0f)
        {
            float hp = combat.CurrentHealth / combat.MaxHealth;
            if (hp < feel.lowHealthPulseBelow)
            {
                float severity = 1f - hp / Mathf.Max(0.01f, feel.lowHealthPulseBelow);
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(3f, 7f, severity));
                pulseAlpha = feel.lowHealthPulseAlpha * Mathf.Lerp(0.5f, 1f, severity) * beat * GameFeel.FlashMultiplier;
            }
        }
        Color pc = feel.hurtColor;
        pc.a = pulseAlpha;
        pulse.color = pc;
        pulse.enabled = pulseAlpha > 0.001f;
    }

    private void BuildOverlay()
    {
        var canvasGo = new GameObject("GameFeelCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140; // HUD'un ustu, modal pencerelerin alti
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        Sprite vignette = BuildVignette();
        pulse = FullScreenImage(canvasGo.transform, "LowHealthPulse", vignette);
        edge = FullScreenImage(canvasGo.transform, "EdgeFlash", vignette);

        // Cyber-glitch bantlari (agir hasar): yatay, rastgele kayan seritler.
        glitchBars = new Image[7];
        for (int i = 0; i < glitchBars.Length; i++)
        {
            var go = new GameObject("GlitchBar", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.enabled = false;
            glitchBars[i] = img;
        }
    }

    private static Image FullScreenImage(Transform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.color = Color.clear;
        img.enabled = false;
        return img;
    }

    /// <summary>Ortasi saydam, kenarlari dolu yumusak bir cerceve dokusu.</summary>
    private static Sprite BuildVignette()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = Mathf.Abs(x / (size - 1f) * 2f - 1f);
            float v = Mathf.Abs(y / (size - 1f) * 2f - 1f);
            float d = Mathf.Max(u, v) * 0.6f + Mathf.Sqrt(u * u + v * v) * 0.4f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, d));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ═══════════ Olaylar ═══════════

    private void TryBind()
    {
        if (tempo == null && TempoManager.Instance != null)
        {
            tempo = TempoManager.Instance;
            tempo.OnTierChanged += HandleTierChanged;
            lastTier = tempo.CurrentTier;
        }

        if (combat != null) return;
        combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null) return;

        parry = combat.GetComponent<ParrySystem>();
        form = combat.GetComponent<HeroFormController>();
        combat.OnHealthChanged += HandleHealthChanged;
        combat.OnAttackHit += HandleAttackHit;
        boundAt = Time.unscaledTime;
        if (parry != null) parry.OnParryResolved += HandleParryResolved;
        lastHealth = combat.CurrentHealth;
    }

    private void Unbind()
    {
        if (combat != null)
        {
            combat.OnHealthChanged -= HandleHealthChanged;
            combat.OnAttackHit -= HandleAttackHit;
        }
        if (parry != null) parry.OnParryResolved -= HandleParryResolved;
        if (tempo != null) tempo.OnTierChanged -= HandleTierChanged;
        combat = null;
        parry = null;
        form = null;
        tempo = null;
    }

    private void HandleHealthChanged(float current, float max)
    {
        float previous = lastHealth;
        lastHealth = current;
        // Oda basinda can kayittan yuklenir: bu degisim hasar/iyilesme sayilmasin.
        if (Time.unscaledTime - boundAt < 0.5f)
            return;
        if (previous >= 0f && current > previous + 0.01f && max > 0f)
        {
            if (healPendingSince < 0f) healPendingSince = Time.unscaledTime;
            healPending += (current - previous) / max;
            return;
        }
        if (previous < 0f || current >= previous - 0.01f || max <= 0f)
            return;

        lastHurtTime = Time.unscaledTime;
        if (form == null && combat != null) form = combat.GetComponent<HeroFormController>();
        if (form != null && form.IsBloodAcceptActive)
        {
            // Kanli Kabul kendi rengiyle gosterilir; V3 yonlu Kabul'de yanlis yonden gelen tam hasar normal yara hissini alir.
            ThreatRecord incoming = combat != null ? CombatCore.Threats.Get(combat.IncomingThreatId) : null;
            if (incoming == null || incoming.outcome == ThreatOutcome.BloodAccepted)
                return;
        }

        GameFeelSO feel = GameFeel.Asset;
        float fraction = Mathf.Clamp01((previous - current) / max);
        // Dilim: uyarilar okunsun diye daha zayif (0,16-0,30); siddet ayni egriyle okunur.
        float severity01 = Mathf.InverseLerp(0.03f, 0.3f, fraction);
        float alpha = AstralSlice.Active
            ? Mathf.Lerp(0.16f, 0.30f, severity01)
            : Mathf.Lerp(feel.hurtFlashMin, feel.hurtFlashMax, severity01);
        Flash(feel.hurtColor, alpha, feel.hurtFlashSeconds);

        float strength01 = Mathf.InverseLerp(0.02f, 0.3f, fraction);
        if (combat != null)
        {
            Vector3 hurtAt = combat.transform.position + Vector3.up * 0.4f;
            if (!AstralSlice.Active || !AstralSealBreak.TryHurt(hurtAt, strength01))
                FeelBurst.Hurt(hurtAt, feel.hurtColor, strength01);
        }
        Meter()?.FlashHealth(feel.hurtColor, 0.45f, feel.hurtMeterShake * Mathf.Lerp(0.4f, 1.5f, strength01));
        if (feel.hurtGlitch && fraction >= feel.hurtGlitchMinFraction && GameFeel.FlashMultiplier > 0.01f)
            glitchUntil = Time.unscaledTime + Mathf.Lerp(0.12f, 0.28f, strength01);

    }

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        GameFeelSO feel = GameFeel.Asset;

        if (data.totalCounterMultiplier > 0.01f || data.isParryCounter)
        {
            Flash(feel.counterHitColor, feel.counterHitFlash, 0.2f);
        }

        if (!data.killed)
            return;


        // Odadaki son dusman: kisa yavas cekim (bir sonraki dalga gelebilir; yine de an hissedilsin).
        var enemies = EnemyBase.ActiveEnemies;
        int alive = 0;
        if (enemies != null)
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].IsDying && enemies[i] != data.enemy)
                    alive++;
        if (alive == 0)
            ImpactDirector.Emphasis(feel.lastEnemySlowScale, feel.lastEnemySlowSeconds, true);
    }

    private TempoBladeMeterUI Meter()
    {
        if (meter == null) meter = FindAnyObjectByType<TempoBladeMeterUI>();
        return meter;
    }

    private void FlushHeal()
    {
        if (healPendingSince < 0f) return;
        GameFeelSO feel = GameFeel.Asset;
        if (Time.unscaledTime - healPendingSince < feel.healGatherSeconds) return;

        float amount = healPending;
        healPending = 0f;
        healPendingSince = -1f;
        if (combat == null || amount <= 0f) return;

        // Dilim: camgobegi Dash/Parry dilidir, yesil palet disidir; iyilesme kemiktir (#DCD6CC). Can cubugu degismez.
        Color worldHeal = AstralSlice.Active ? new Color32(0xDC, 0xD6, 0xCC, 0xFF) : feel.healColor;
        FeelBurst.Heal(combat.transform, worldHeal, Mathf.Clamp01(amount * 4f));
        Meter()?.FlashHealth(feel.healColor, 0.6f, 0f);
        if (amount >= feel.healEdgeMinFraction)
            Flash(worldHeal, feel.healFlash * Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(amount * 4f)), 0.45f);
    }

    private void UpdateGlitch()
    {
        if (glitchBars == null) return;
        bool active = Time.unscaledTime < glitchUntil;
        if (!active)
        {
            foreach (var b in glitchBars) if (b.enabled) b.enabled = false;
            return;
        }
        if (Time.unscaledTime < nextGlitchShuffle) return;
        nextGlitchShuffle = Time.unscaledTime + 0.035f;

        float flash = GameFeel.FlashMultiplier;
        for (int i = 0; i < glitchBars.Length; i++)
        {
            Image b = glitchBars[i];
            bool on = Random.value < 0.7f;
            b.enabled = on;
            if (!on) continue;
            var rt = b.rectTransform;
            float h = Random.Range(4f, 38f);
            rt.sizeDelta = new Vector2(0f, h);
            rt.anchoredPosition = new Vector2(Random.Range(-60f, 60f), Random.Range(-520f, 520f));
            Color c = Random.value < 0.5f ? TempoUITheme.Cyan : TempoUITheme.Crimson;
            c.a = Random.Range(0.12f, 0.4f) * flash;
            b.color = c;
        }
    }

    private void HandleEnemyKilled(EnemyBase enemy)
    {
        if (enemy == null) return;
        GameFeelSO feel = GameFeel.Asset;
        Vector2 at = enemy.transform.position;

        EnemyFaction faction = enemy.enemyData != null ? enemy.enemyData.faction : EnemyFaction.Unassigned;
        Color primary = faction == EnemyFaction.Demon ? TempoUITheme.Crimson
            : faction == EnemyFaction.Human ? TempoUITheme.Cyan
            : TempoUITheme.Violet;
        Color secondary = faction == EnemyFaction.Demon ? TempoUITheme.Violet
            : faction == EnemyFaction.Human ? new Color32(0xC9, 0xCE, 0xD6, 0xFF)
            : TempoUITheme.Cyan;

        EnemyCombatClass cls = enemy.CombatClass;
        float scale = cls == EnemyCombatClass.Boss ? 2.4f : cls == EnemyCombatClass.MiniBoss ? 1.8f : enemy.IsElite ? 1.4f : 1f;

        if (feel.deathBursts)
        {
            Vector2 burstAt = at + Vector2.up * 0.3f;
            Transform energyTarget = feel.deathEnergyWisps && combat != null ? combat.transform : null;
            if (!AstralSlice.Active || !AstralSealBreak.TryDeath(burstAt, scale, faction, energyTarget))
                FeelBurst.Death(burstAt, primary, secondary, scale, energyTarget);
        }

        // Boss: buyuk an
        if (cls == EnemyCombatClass.Boss)
        {
            ImpactDirector.Moment(1f, at, Vector2.zero, ImpactChannels.All, true);
            Flash(primary, 0.7f, 0.9f);
            return;
        }

        // Seri oldurme
        float now = Time.unscaledTime;
        killTimes.Add(now);
        killTimes.RemoveAll(t => now - t > feel.multiKillWindow);
        int streak = killTimes.Count;
        if (streak >= 2 && DamagePopupManager.Instance != null && combat != null)
        {
            string text = streak == 2 ? "ÇİFTE!" : streak == 3 ? "ÜÇLÜ!" : "KATLİAM!";
            Color c = streak >= 4 ? TempoUITheme.Crimson : streak == 3 ? TempoUITheme.Violet : TempoUITheme.Cyan;
            DamagePopupManager.Instance.CreateText(combat.transform.position + Vector3.up * 2.2f, text, c, 6f + streak);
        }
        if (streak >= 3)
        {
            ImpactDirector.Emphasis(feel.multiKillSlowScale, feel.multiKillSlowSeconds);
            // Dilim: kizil yalniz kritik tehdittir (Art Bible 2.1); 4+ seride flas kemik olur.
            Color streakFlash = streak < 4 ? TempoUITheme.Violet : AstralSlice.Active ? SliceBone : TempoUITheme.Crimson;
            Flash(streakFlash, 0.3f, 0.35f);
        }
    }

    private void HandleParryResolved(ParryEventData data)
    {
        GameFeelSO feel = GameFeel.Asset;
        if (data.isRanged)
        {
            Flash(feel.deflectColor, feel.deflectFlash, 0.2f);
            return;
        }

        if (data.isPerfect)
        {
            Flash(feel.perfectParryColor, feel.perfectParryFlash, 0.35f);
        }
        else
        {
            Flash(feel.parryColor, feel.parryFlash, 0.2f);
        }
    }

    private void HandleFormAction(HeroFormAction action)
    {
        GameFeelSO feel = GameFeel.Asset;
        switch (action)
        {
            case HeroFormAction.BloodAbsorbed:
                Flash(feel.bloodAcceptColor, feel.bloodAcceptFlash, 0.4f);
                break;
            case HeroFormAction.Riposte:
                Flash(feel.riposteColor, feel.riposteFlash, 0.3f);
                break;
            case HeroFormAction.NearMiss:
                Flash(feel.nearMissColor, feel.nearMissFlash, 0.45f);
                break;
            case HeroFormAction.BloodBurst:
                Flash(feel.hurtColor, 0.3f, 0.35f);
                break;
        }
    }

    private static readonly Color SliceBone = new Color32(0xDC, 0xD6, 0xCC, 0xFF);

    /// <summary>Dilimin T3 enerji rengi (render-vfx: AstralTempoDriver.broken, yalniz okunur); yoksa ayni #D1B3FF.</summary>
    private static Color SliceTierThree
    {
        get
        {
            AstralTempoDriver driver = AstralTempoDriver.Instance;
            return driver != null ? driver.broken : new Color32(0xD1, 0xB3, 0xFF, 0xFF);
        }
    }

    private void HandleTierChanged(TempoManager.TempoTier tier)
    {
        GameFeelSO feel = GameFeel.Asset;
        if (tier > lastTier)
        {
            int i = Mathf.Clamp((int)tier - 1, 0, feel.tierUpColors.Length - 1);
            if (feel.tierUpColors.Length > 0)
                Flash(AstralSlice.Active && tier >= TempoManager.TempoTier.T3 ? SliceTierThree : feel.tierUpColors[i],
                    feel.tierUpFlash, 0.5f);
        }
        else if (tier < lastTier && Time.unscaledTime - lastHurtTime < 0.3f)
        {
            // Dilim: gri flas, yeni baslamis hasar flasini (en az 0,16) ezmesin.
            Flash(feel.tierDownColor, AstralSlice.Active ? 0.12f : feel.tierDownFlash, 0.5f);
            if (DamagePopupManager.Instance != null && combat != null)
                DamagePopupManager.Instance.CreateText(combat.transform.position + Vector3.up * 1.6f, "TEMPO ↓", TempoUITheme.TextDim, 5f);
        }
        lastTier = tier;
    }
}
