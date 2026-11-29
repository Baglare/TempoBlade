using UnityEngine;

/// <summary>
/// Yetenek kisayollari (belge 5.4: perk basina ayri tus yok). Iki ek tus: Tempo Yetenegi (varsayilan R) ve Form Yetenegi (F).
/// Oyuncuda tek; PlayerCombat.Start calisma aninda ekler (WeaponKitController kalibi, prefab degisikligi yok).
///  Tempo: Hazne tam + Ikinci Zirve (O18) varsa onu, yoksa Geri Besleme (O16) varsa elle aktarimi dener.
///  Form: dokunus = Kan Adagi (I06); 0.4 sn basili tutma = Kizil Ahit (I10). Ahit yoksa dokunus basista hemen calisir.
///  Edge ikinci dalga (ayni agacin uzmanlasmalari birlikte secilemez; tus etkin uzmanlasmaya gore dagitilir):
///   Tempo: Taskin -> dokunus Kontrollu Tahliye (O09), basili tutma Dorduncu Esik (O10).
///   Form: Yutucu -> dokunus Sindirim (I16), basili tutma Tanrilarin Sofrasi (I18); Baskalasim -> dokunus Ilkel Iblis (I26).
/// Hicbir perk sahipligi yoksa tus sessizce hicbir sey yapmaz. Perk sahipliyken basarisiz olursa kisa bir ipucu yazilir.
/// </summary>
[DisallowMultipleComponent]
public class PerkAbilityKeys : MonoBehaviour
{
    private const float HoldSeconds = 0.4f;
    private const float HintCooldown = 0.6f;

    private PlayerCombat combat;
    private readonly TapHoldTracker formKey = new TapHoldTracker();
    private float nextHintTime;

    public static PerkAbilityKeys EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var c = player.GetComponent<PerkAbilityKeys>();
        return c != null ? c : player.AddComponent<PerkAbilityKeys>();
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
    }

    private void OnDisable()
    {
        formKey.Reset();
        tempoKey.Reset();
    }

    /// <summary>PlayerActionDriver.Gate ile ayni dis kosullar + beceri agaci paneli.</summary>
    private bool CanAct()
    {
        if (combat == null || combat.IsDead || combat.IsFinisherExecuting) return false;
        if (ModalUIManager.HasOpenModal || SkillTreePanel.IsOpenNow) return false;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay) return false;
        return true;
    }

    private void Update()
    {
        if (!CanAct())
        {
            formKey.Reset(); // panel/olum sirasinda yarim kalan basis sonradan ates etmesin
            tempoKey.Reset();
            return;
        }

        // Ayni agacin uzmanlasmalari birlikte secilemez: tus etkin uzmanlasmaya gore dagitilir.
        if (PerkHooks.IsActive("O09") || PerkHooks.IsActive("O10")) UseOverflow();
        else
        {
            tempoKey.Reset();
            if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PerkTempo)) UseTempo();
        }

        if (PerkHooks.IsActive("I16") || PerkHooks.IsActive("I18")) UseDevourer();
        else if (PerkHooks.IsActive("I26")) UseMetamorph();
        else UseForm();
    }

    // ───────────────────────── Taskin (O09 / O10) ─────────────────────────

    private readonly TapHoldTracker tempoKey = new TapHoldTracker();

    /// <summary>Dokunus: Kontrollu Tahliye (O09). Basili tutma: Dorduncu Esik (O10, tam taskin + T3). O10 yoksa dokunus hemen.</summary>
    private void UseOverflow()
    {
        var key = TempoKeybinds.ExtraKey.PerkTempo;
        bool pressed = TempoKeybinds.WasPressed(key);
        bool o09 = PerkHooks.IsActive("O09");
        if (!PerkHooks.IsActive("O10"))
        {
            tempoKey.Reset();
            if (pressed && o09) Vent();
            return;
        }
        HudPress p = tempoKey.Step(pressed, TempoKeybinds.IsHeld(key), TempoKeybinds.WasReleased(key), Time.unscaledTime, HoldSeconds);
        if (p == HudPress.Tap) { if (o09) Vent(); }
        else if (p == HudPress.Hold)
        {
            if (EdgeOverflowPerk.TryEnterTier4()) return;
            if (EdgeOverflowPerk.Tier4Active) Hint("Dördüncü Eşik sürüyor");
            else if (EdgeOverflowPerk.Tier4Locked) Hint("Eşik soğuyor");
            else if (EdgeOverflowPerk.Overflow01 < 0.999f) Hint("Taşkın dolu değil");
            else Hint("Zirve (T3) gerekli");
        }
    }

    private void Vent()
    {
        if (EdgeOverflowPerk.TryVent()) return;
        if (EdgeOverflowPerk.Tier4Active) Hint("Dördüncü Eşik sürüyor");
        else Hint("Tahliye bekliyor");
    }

    // ───────────────────────── Yutucu (I16 / I18) ve Baskalasim (I26) ─────────────────────────

    /// <summary>Dokunus: Sindirim (I16, en eski oz). Basili tutma: Tanrilarin Sofrasi (I18, iki farkli oz). I18 yoksa dokunus hemen.</summary>
    private void UseDevourer()
    {
        var key = TempoKeybinds.ExtraKey.PerkForm;
        bool pressed = TempoKeybinds.WasPressed(key);
        bool i16 = PerkHooks.IsActive("I16");
        if (!PerkHooks.IsActive("I18"))
        {
            formKey.Reset();
            if (pressed && i16) Digest();
            return;
        }
        HudPress p = formKey.Step(pressed, TempoKeybinds.IsHeld(key), TempoKeybinds.WasReleased(key), Time.unscaledTime, HoldSeconds);
        if (p == HudPress.Tap) { if (i16) Digest(); }
        else if (p == HudPress.Hold)
        {
            if (EdgeDevourerPerk.TryFeast()) return;
            if (EdgeDevourerPerk.FeastActive) Hint("Melez sürüyor");
            else if (!EdgeDevourerPerk.CanMerge) Hint("İki farklı öz gerekli");
            else Hint("Sofra bekliyor");
        }
    }

    private void Digest()
    {
        if (EdgeDevourerPerk.TryDigest()) return;
        Hint(EdgeDevourerPerk.EssenceCount == 0 ? "Öz yok" : "Sindirim bekliyor");
    }

    /// <summary>Dokunus: Ilkel Iblis (I26, tam donusum enerjisi).</summary>
    private void UseMetamorph()
    {
        formKey.Reset();
        if (!TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PerkForm)) return;
        if (EdgeMetamorphPerk.TryPrime()) return;
        if (EdgeMetamorphPerk.PrimeActive) Hint("İlkel İblis sürüyor");
        else if (EdgeMetamorphPerk.Energy01 < 0.999f) Hint("Dönüşüm dolu değil");
        else Hint("Beden soğuyor");
    }

    // ───────────────────────── Tempo yetenegi ─────────────────────────

    private void UseTempo()
    {
        bool o16 = PerkHooks.IsActive("O16");
        bool o18 = PerkHooks.IsActive("O18");
        if (!o16 && !o18) return; // sahip degil: sessiz

        if (o18 && EdgeReservePerk.Reserve01 >= 0.999f && !EdgeReservePerk.SecondPeakActive && EdgeReservePerk.TryManualSecondPeak())
            return;
        if (o16 && EdgeReservePerk.TryManualRelease())
            return;

        if (EdgeReservePerk.SecondPeakActive) Hint("İkinci Zirve sürüyor");
        else if (EdgeReservePerk.Reserve01 <= 0.001f) Hint("Hazne boş");
        else Hint("Hazne bekliyor");
    }

    // ───────────────────────── Form yetenegi ─────────────────────────

    private void UseForm()
    {
        var key = TempoKeybinds.ExtraKey.PerkForm;
        bool pressed = TempoKeybinds.WasPressed(key);
        bool i06 = PerkHooks.IsActive("I06");
        bool i10 = PerkHooks.IsActive("I10");

        if (!i10)
        {
            formKey.Reset();
            if (pressed && i06) Sacrifice();
            return;
        }

        HudPress p = formKey.Step(pressed, TempoKeybinds.IsHeld(key), TempoKeybinds.WasReleased(key), Time.unscaledTime, HoldSeconds);
        if (p == HudPress.Tap) { if (i06) Sacrifice(); }
        else if (p == HudPress.Hold) Pact();
    }

    private void Sacrifice()
    {
        if (EdgeBloodRitePerk.TrySacrifice()) return;
        if (EdgeBloodRitePerk.SealCount >= PerkRegistry.I06MaxSeals) Hint("Mühürler dolu");
        else Hint("Adak bekliyor");
    }

    private void Pact()
    {
        if (EdgeBloodRitePerk.TryPact()) return;
        if (EdgeBloodRitePerk.PactActive) Hint("Ahit sürüyor");
        else if (EdgeBloodRitePerk.SealCount <= 0) Hint("Mühür yok");
        else Hint("Ahit bekliyor");
    }

    private void Hint(string text)
    {
        float now = Time.unscaledTime;
        if (now < nextHintTime || DamagePopupManager.Instance == null) return;
        nextHintTime = now + HintCooldown;
        DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.4f, text, TempoUITheme.TextMuted, 4.5f);
    }
}
