using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Yazi tipi secenekleri (kullanici karari: Docs/design/geri-bildirim-dili.md).</summary>
public enum CalloutFontChoice { ChakraMedium = 0, ChakraBold = 1, Inter = 2 }

/// <summary>Bir duyurunun cizim olculeri (DamagePopupManager.SpawnCallout).</summary>
public struct CalloutLook
{
    public float size;
    public float seconds;
    public float rise;
    public float spacing;
    public TMP_FontAsset font;
}

/// <summary>
/// Tek duyuru servisi: bütün savas yazilari buradan gecer. Kurallar (saf, CalloutRules): her anin kayitli sayaci vardir;
/// "Ogrenince sustur" ayarinda ilk 5 gorunus tam yazi, sonraki 15 kucuk isaret, sonra yalniz ses ve goruntu. Ekranda ayni
/// anda en cok iki yazi (oncelige gore), dort isaret. Sayaclar SaveData.callouts'a yazilir (eklemeli alan).
/// Cagiranlar yalniz an kimligi ve konum verir: Show(CalloutCatalog.PerfectParry, konum). Dinamik metin: ShowDynamic.
/// Genisleme (2B TempoPedia/egitim): Shown olayi, Seen, CalloutCatalog.Register, ResetLearned.
/// Cizim DamagePopupManager havuzundadir; o sahnede yoksa (ana menu, Hub) yazi cikmaz.
/// </summary>
public static class CombatCallout
{
    /// <summary>Bir an gosterildi (asamasiyla). Sessiz kalan ya da butceye sigmayan anlar cagrilmaz.</summary>
    public static event Action<string, CalloutStage> Shown;

    /// <summary>Yazi tipi. Varsayilan kullanici secimiyle belirlenir; karsilastirma ekran goruntuleri bunu degistirir.</summary>
    public static CalloutFontChoice FontChoice = CalloutFontChoice.ChakraMedium;

    /// <summary>Boy carpani (karsilastirma ve olası "yazi boyu" ayari icin).</summary>
    public static float SizeScale = 1f;

    private static readonly CalloutBudget texts = new CalloutBudget(CalloutRules.MaxTexts);
    private static readonly CalloutBudget marks = new CalloutBudget(CalloutRules.MaxMarks, 0f);
    private static readonly CalloutMemory memory = new CalloutMemory();
    private static readonly Dictionary<int, DamagePopup> live = new Dictionary<int, DamagePopup>();
    private static readonly Dictionary<DamagePopup, int> handles = new Dictionary<DamagePopup, int>();
    private static int nextHandle = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        texts.Clear();
        marks.Clear();
        live.Clear();
        handles.Clear();
        nextHandle = 1;
        Shown = null;
    }

    // ---------------------------------------------------------------- genel API

    /// <summary>Sabit bir ani gosterir. text: dinamik metin (bos ise katalogdaki), color: katalog rengi yerine.</summary>
    public static bool Show(string id, Vector3 at, string text = null, Color? color = null)
    {
        CalloutSpec spec = CalloutCatalog.Get(id);
        string label = string.IsNullOrEmpty(text) ? spec.text : text;
        if (string.IsNullOrEmpty(label)) return false;

        float now = Time.unscaledTime;
        CalloutStage stage = CalloutRules.StageFor(Mode, spec.kind, Memory.Seen(spec.id));
        if (spec.kind == CalloutKind.Number && !TempoSettings.DamageNumbers) return false;
        if (stage == CalloutStage.Silent) return false;
        if (stage == CalloutStage.Mark && string.IsNullOrEmpty(spec.mark)) return false;

        DamagePopupManager manager = DamagePopupManager.Instance;
        if (manager == null) return false;

        Color tint = color ?? ColorOf(spec.color);
        CalloutBudget budget = stage == CalloutStage.Mark ? marks : CalloutRules.Budgeted(spec.kind) ? texts : null;
        int evict = 0;
        if (budget != null)
        {
            CalloutBudget.Verdict v = budget.Request(stage == CalloutStage.Mark ? 0 : spec.priority, now, out evict);
            if (v == CalloutBudget.Verdict.Reject) return false;
            if (v == CalloutBudget.Verdict.Replace) Evict(budget, evict);
        }

        string shown = stage == CalloutStage.Mark ? spec.mark : label;
        DamagePopup popup = manager.SpawnCallout(at, shown, tint, LookOf(spec.kind, stage), spec.kind == CalloutKind.Number);
        if (popup != null && budget != null)
        {
            int handle = nextHandle++;
            live[handle] = popup;
            handles[popup] = handle;
            budget.Add(handle, stage == CalloutStage.Mark ? 0 : spec.priority, now);
        }

        if (CalloutRules.Learns(spec.kind)) Memory.Count(spec.id, now);
        Shown?.Invoke(spec.id, stage);
        return true;
    }

    /// <summary>Dinamik metinli an: kimlik onek + rakamsiz metindir ("KAN MÜHRÜ 3" ile "KAN MÜHRÜ 4" ayni an).</summary>
    public static bool ShowDynamic(string prefix, Vector3 at, string text, Color? color = null)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return Show(CalloutCatalog.Dynamic(prefix, text), at, text, color);
    }

    /// <summary>Bir sonraki gosterimin asamasi (cizmeden). Ani kendisi cizen (bicaga kazinan yazi) buna bakar.</summary>
    public static CalloutStage StageOf(string id)
    {
        CalloutSpec spec = CalloutCatalog.Get(id);
        if (spec.kind == CalloutKind.Number && !TempoSettings.DamageNumbers) return CalloutStage.Silent;
        return CalloutRules.StageFor(Mode, spec.kind, Memory.Seen(spec.id));
    }

    /// <summary>
    /// Ani kendi cizen yer (ParrySignature.Engrave) icin: sayaci artirir ve Shown'u yayar, havuzdan yazi cikarmaz.
    /// Ekran butcesine girmez (yazi bicagin ustundedir, havada degil).
    /// </summary>
    public static void Record(string id)
    {
        CalloutSpec spec = CalloutCatalog.Get(id);
        CalloutStage stage = StageOf(id);
        if (stage == CalloutStage.Silent) return;
        if (CalloutRules.Learns(spec.kind)) Memory.Count(spec.id, Time.unscaledTime);
        Shown?.Invoke(spec.id, stage);
    }

    /// <summary>Secili yazi tipi (bicaga kazinan yazi da ayni fontu kullanir).</summary>
    public static TMP_FontAsset CurrentFont => Font();

    /// <summary>Oyuncunun bu ani kac kez gordugu (kayitli).</summary>
    public static int Seen(string id) => Memory.Seen(id);

    /// <summary>Ogrenilen yazilari sifirlar (Ayarlar). Kayda yazmak cagiranin isi.</summary>
    public static void ResetLearned() => Memory.ResetAll();

    public static CalloutMode Mode => TempoSettings.CalloutMode;

    /// <summary>Havuz yaziyi geri aldi: butce yuvasi bosalir.</summary>
    public static void Release(DamagePopup popup)
    {
        if (popup == null || !handles.TryGetValue(popup, out int handle)) return;
        handles.Remove(popup);
        live.Remove(handle);
        texts.Remove(handle);
        marks.Remove(handle);
    }

    // ---------------------------------------------------------------- ic

    private static CalloutMemory Memory
    {
        get
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
            if (data != null)
            {
                if (data.callouts == null) data.callouts = new CalloutSaveState();
                memory.Bind(data.callouts);
            }
            return memory;
        }
    }

    private static void Evict(CalloutBudget budget, int handle)
    {
        budget.Remove(handle);
        if (!live.TryGetValue(handle, out DamagePopup popup)) return;
        live.Remove(handle);
        if (popup == null) return;
        handles.Remove(popup);
        popup.Dismiss();
    }

    private static Color ColorOf(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    /// <summary>Tur ve asamaya gore olcu. Boylar dunya birimiyle TMP fontSize (10 ~ 1 birim satir).</summary>
    public static CalloutLook LookOf(CalloutKind kind, CalloutStage stage)
    {
        CalloutLook l = new CalloutLook { font = Font(), spacing = 4f, rise = 0.3f, seconds = 0.8f, size = 2.8f };
        if (stage == CalloutStage.Mark)
        {
            l.size = 2.6f; l.seconds = 0.45f; l.rise = 0.18f; l.spacing = 0f;
        }
        else switch (kind)
        {
            case CalloutKind.Readout: l.size = 2.5f; l.seconds = 0.7f; break;
            case CalloutKind.Announcement: l.size = 4.2f; l.seconds = 1.6f; l.rise = 0.2f; l.spacing = 10f; break;
            case CalloutKind.Dialogue: l.size = 3.2f; l.seconds = 2.8f; l.rise = 0.08f; l.spacing = 1f; break;
            case CalloutKind.Loot: l.size = 2.6f; l.seconds = 1.1f; l.rise = 0.4f; l.spacing = 1f; break;
            case CalloutKind.Marker: l.size = 4f; l.seconds = 0.6f; l.rise = 0.12f; l.spacing = 0f; break;
            case CalloutKind.Number: l.size = 6f; l.font = null; break;
        }
        l.size *= Mathf.Max(0.2f, SizeScale);
        return l;
    }

    private static TMP_FontAsset Font()
    {
        switch (FontChoice)
        {
            case CalloutFontChoice.ChakraBold: return TempoUITheme.GetFont(TempoUITheme.FontRole.Display);
            case CalloutFontChoice.Inter: return TempoUITheme.GetFont(TempoUITheme.FontRole.Body);
            default: return TempoUITheme.GetFont(TempoUITheme.FontRole.Heading);
        }
    }
}
