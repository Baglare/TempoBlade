#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Asset Lab VFX / SFX tetikleri. Iki kip, panelde etiketlenir:
/// - TEK BAŞINA: oyunun kullandigi ayni statik giris noktasi dogrudan cagrilir (FeelBurst, HitSpray, AstralSealBreak,
///   AstralBreakWave; ses icin AudioManager.Play: yonlendirme, katman ve bastirma dahil). Konum oyun duzlemindedir.
/// - BAĞLI (gerçek oyun olayı): secilen birincil CombatFact (HitLanded, Parry...) gercek oyunda yayimlandiginda secilen
///   efekt / ses olgunun konusunun konumunda ek olarak calar. Olgu yayimlanmaz, oynanisa yazilmaz; yalniz dinlenir.
///   Lab sahnesinde savas olmadigi icin bagli kip yalniz gercek odada (test oturumu) tetiklenir.
/// Hicbir efekt kalici varlik yazmaz; olusan nesneler sahne nesnesidir ve kendi omurlerinde kaybolur.
/// </summary>
public static class DevLabEffects
{
    public sealed class Vfx
    {
        public string id, title, entry, note;
        public Func<Vector2, Transform, float, string> fire;
    }

    public static readonly List<Vfx> All = new List<Vfx>
    {
        new Vfx
        {
            id = "feel.death", title = "Ölüm patlaması", entry = "FeelBurst.Death",
            note = "Eski / dilim dışı düşman ölümü (EnemyBase ölüm yolu). Kıymık, halka, parlama; hedef verilirse enerji oyuncuya uçar.",
            fire = (at, follow, k) => { FeelBurst.Death(at, DevGui.Violet, DevGui.Cyan, Mathf.Lerp(1f, 2.2f, k), follow); return "oynatıldı"; }
        },
        new Vfx
        {
            id = "feel.hurt", title = "Hasar patlaması", entry = "FeelBurst.Hurt",
            note = "Oyuncu hasar aldığında (dilim kapalıyken).",
            fire = (at, follow, k) => { FeelBurst.Hurt(at, DevGui.Red, k); return "oynatıldı"; }
        },
        new Vfx
        {
            id = "feel.heal", title = "İyileşme parıltısı", entry = "FeelBurst.Heal",
            note = "İyileşme anı; izlenecek nesne gerekir (labda model, oyunda olgunun konusu).",
            fire = (at, follow, k) =>
            {
                if (follow == null) return "oynatılmadı: izlenecek nesne yok";
                FeelBurst.Heal(follow, DevGui.Cyan, k);
                return "oynatıldı";
            }
        },
        new Vfx
        {
            id = "spray.player", title = "Vuruş kıvılcımı (oyuncu)", entry = "HitSpray.EmitOnPlayer",
            note = "Paylaşılan parçacık sistemi, Visual3D katmanında. Düşman sürümü (EmitOnEnemy) gerçek düşman ister: bağlı kipte kullan.",
            fire = (at, follow, k) =>
            {
                if (!HitSpray.Enabled) return "oynatılmadı: HitSpray.Enabled kapalı";
                HitSpray.EmitOnPlayer(at, Vector2.right, k);
                return "oynatıldı";
            }
        },
        new Vfx
        {
            id = "seal.death", title = "Mühür kırılması (dilim ölümü)", entry = "AstralSealBreak.TryDeath",
            note = "Yalnız dilim görünümü açık ve AstralVfxDirector hazırken; değilse oyun da FeelBurst.Death'e düşer.",
            fire = (at, follow, k) => AstralSealBreak.TryDeath(at, Mathf.Lerp(1f, 2.2f, k), EnemyFaction.Demon, follow)
                ? "oynatıldı"
                : "oynatılmadı: dilim görünümü kapalı (AstralSlice.Active=" + AstralSlice.Active + ") ya da AstralVfxDirector hazır değil"
        },
        new Vfx
        {
            id = "seal.hurt", title = "Dilim hasar şoku", entry = "AstralSealBreak.TryHurt",
            note = "Yalnız dilim açıkken (oyuncu hasarı).",
            fire = (at, follow, k) => AstralSealBreak.TryHurt(at, k, Vector2.right)
                ? "oynatıldı"
                : "oynatılmadı: dilim görünümü kapalı (AstralSlice.Active=" + AstralSlice.Active + ") ya da AstralVfxDirector hazır değil"
        },
        new Vfx
        {
            id = "breakwave", title = "T3 kırılma dalgası", entry = "AstralBreakWave.Trigger",
            note = "Ekran geçişi; yalnız dilim açıkken ve renderer'da AstralScreenFeature varken çizilir.",
            fire = (at, follow, k) =>
            {
                int before = AstralBreakWave.Triggered;
                AstralBreakWave.Trigger(new Vector3(at.x, at.y, Iso3DSettings.DepthForY(at.y)));
                return AstralBreakWave.Triggered > before ? "tetiklendi (çizim AstralScreenFeature'a bağlı)" : "oynatılmadı: dilim görünümü kapalı ya da tutulma (Eclipse) açık";
            }
        },
    };

    // ───────────── bagli kip ─────────────

    public static readonly CombatFactKind[] BindableKinds =
    {
        CombatFactKind.HitLanded, CombatFactKind.Kill, CombatFactKind.Parry, CombatFactKind.PerfectParry,
        CombatFactKind.Dodge, CombatFactKind.ClashWon, CombatFactKind.GuardBroken,
    };

    public static bool BoundEnabled;
    public static CombatFactKind BoundKind = CombatFactKind.HitLanded;
    public static int BoundVfx = -1;
    public static AudioEventId BoundSfx = AudioEventId.None;
    public static float Strength = 0.6f;
    public static int BoundFires { get; private set; }
    public static string LastBound { get; private set; } = "";
    private static bool listening;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        BoundEnabled = false;
        BoundKind = CombatFactKind.HitLanded;
        BoundVfx = -1;
        BoundSfx = AudioEventId.None;
        BoundFires = 0;
        LastBound = "";
        listening = false;
        sfxInfo.Clear();
    }

    public static bool SetBound(bool on, out string reason)
    {
        if (on && !DevSession.Mutable(out reason)) return false;
        reason = "";
        BoundEnabled = on;
        if (on && !listening) { CombatCore.AddFactListener(OnFact); listening = true; }
        return true;
    }

    private static void OnFact(CombatFact f)
    {
        if (!BoundEnabled || !DevSession.IsTest || !f.IsPrimary || f.kind != BoundKind) return;
        Transform t = f.subject is Component c && c != null ? c.transform : f.subject is GameObject g && g != null ? g.transform : null;
        if (t == null)
        {
            PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            t = pc != null ? pc.transform : null;
        }
        Vector2 at = t != null ? (Vector2)t.position : Vector2.zero;
        string res = "";
        if (BoundVfx >= 0 && BoundVfx < All.Count) res += All[BoundVfx].entry + ": " + All[BoundVfx].fire(at, t, Strength);
        if (BoundSfx != AudioEventId.None) res += (res.Length > 0 ? " · " : "") + BoundSfx + ": " + (AudioManager.Play(BoundSfx, null, (Vector3)at) ? "çalındı" : "çalınmadı");
        BoundFires++;
        LastBound = f.kind + " @" + Time.time.ToString("0.00") + " → " + res;
    }

    // ───────────── ses ─────────────

    private static readonly Dictionary<AudioEventId, string> sfxInfo = new Dictionary<AudioEventId, string>();
    private static AudioEventId[] sfxIds;

    public static AudioEventId[] SfxIds
    {
        get
        {
            if (sfxIds == null)
            {
                var list = new List<AudioEventId>();
                foreach (AudioEventId id in Enum.GetValues(typeof(AudioEventId))) if (id != AudioEventId.None && !list.Contains(id)) list.Add(id);
                sfxIds = list.ToArray();
            }
            return sfxIds;
        }
    }

    public static AudioCueCatalogSO Catalog
    {
        get
        {
            AudioManager m = AudioManager.Instance;
            if (m != null && m.catalog != null) return m.catalog;
            return Resources.Load<AudioCueCatalogSO>("Audio/DefaultAudioCueCatalog");
        }
    }

    /// <summary>Olay icin kaynak: katalogdaki gercek klip (oncelikli) ya da ProceduralSfx yedegi. Secimde hesaplanir.</summary>
    public static string SfxInfo(AudioEventId id)
    {
        if (sfxInfo.TryGetValue(id, out string s)) return s;
        AudioCueDefinition cue = null;
        AudioCueCatalogSO cat = Catalog;
        if (cat != null && cat.cues != null) foreach (AudioCueDefinition c in cat.cues) if (c != null && c.eventId == id) { cue = c; break; }
        bool proc = ProceduralSfx.TryGet(id, out AudioClip pc, out _, out _, out _) && pc != null;
        if (cue != null && cue.HasClip) s = "katalog klibi: " + cue.clips.Length + " adet (öncelikli)" + (proc ? "; prosedürel yedek de var" : "");
        else if (proc) s = "katalogda klip yok → prosedürel yedek (ProceduralSfx)";
        else s = "kaynak yok: ne katalog klibi ne prosedürel yedek (çalınmaz)";
        if (cue != null) s += " · ses " + cue.volume.ToString("0.##") + ", perde " + cue.pitch.ToString("0.##") + ", bekleme " + cue.cooldown.ToString("0.##") + " sn";
        sfxInfo[id] = s;
        return s;
    }

    public static string PlaySfx(AudioEventId id, Vector3? at)
    {
        return AudioManager.Play(id, null, at)
            ? "çalındı (AudioManager.Play: oyunun kullandığı kapı, katman ve yönlendirme dahil)"
            : "çalınmadı: kaynak yok, bekleme süresi dolmadı, ses düzeyi 0 ya da ses sınırı dolu";
    }
}
#endif
