using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss kimligi (Docs/design/boss-saldirilari.md): fazlara gore agirlikli hamle listesi ve repliklar.
/// EnemySO.bossProfile ile baglanir. Profil yoksa EnemyBoss eski hamle listesiyle (kombo, atilma, mermi halkasi) savasir.
/// Hamle turu (BossMoveType) saf kalmasi icin EnemyMoveLibrary.cs icindedir; girdiler karar motorunda AttackDefinition olur.
/// Ayna boss (isMirror) hamle agirliklarini Savas Okuyucu raporuna gore degistirir ve obur formun fiillerini kullanir.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Boss Profile", order = 114)]
public class BossProfileSO : ScriptableObject
{
    [Header("Kimlik")]
    public string displayName = "Boss";
    [Tooltip("Dovus basinda ekranda gorunen replik.")]
    [TextArea(1, 3)] public string introLine = "";
    [TextArea(1, 3)] public string phase2Line = "";
    [TextArea(1, 3)] public string deathLine = "";

    [Header("Fazlar")]
    [Range(0.05f, 0.95f)] public float phase2HealthThreshold = 0.5f;
    [Tooltip("2. fazda oyuncudan uzak durmaya calissin mi (eski mermi fazi gibi).")]
    public bool phase2KeepsDistance = false;
    [Tooltip("2. fazda hamleler arasi bekleme carpani.")]
    public float phase2CooldownMultiplier = 0.8f;
    public List<BossMoveEntry> phase1Moves = new List<BossMoveEntry>();
    public List<BossMoveEntry> phase2Moves = new List<BossMoveEntry>();

    [Header("Ayna boss")]
    [Tooltip("Oyuncunun savas bicimine gore uyum saglar (Savas Okuyucu).")]
    public bool isMirror = false;
    [Tooltip("Bu golgenin temsil ettigi form (oyuncunun reddettigi yari).")]
    public TempoBladeForm mirrorForm = TempoBladeForm.None;
    [Tooltip("Karsi taktik agirliginin hamle secimine etkisi (0 = yok).")]
    public float mirrorAdaptStrength = 2f;
    [Tooltip("V2 Insan golgesi Adim olasiligi. V3 okumaz (v3SlipThreshold); asset uyumlulugu icin durur.")]
    [Range(0f, 1f)] public float mirrorSidestepChance = 0.35f;

    // ── V3 P8 (istege bagli; bos/Auto birakilirsa eski alti asset degismeden calisir) ──
    [Header("V3 (istege bagli)")]
    [Tooltip("Savunma kimligi (okuma esikleri: CombatCoreRules.boss). Auto: profil iceriginden (Insan golgesi teknik, Iblis golgesi vahsi, gard durusu disiplinli, digerleri fiziksel).")]
    public BossIdentity v3Identity = BossIdentity.Auto;
    [Tooltip("Faz listesi (bos: phase1Moves/phase2Moves iki fazli eski yol; 2. faz can esiginde ya da gard kirilma sayisinda). Tek faz da gecerli.")]
    public List<BossPhaseEntry> v3Phases = new List<BossPhaseEntry>();
    [Tooltip("Insan golgesi gorunur siyrilma okuma esigi (0..1; dusuk = erken siyrilir). Negatif: kimlik varsayilani " +
             "(CombatCoreRules.boss.mirrorSlipThreshold). Yeni alan: eski asset'te yok, kod varsayilani gecerli.")]
    public float v3SlipThreshold = -1f;

    /// <summary>Gecerli V3 faz listesi var mi.</summary>
    public bool HasV3Phases => v3Phases != null && v3Phases.Count > 0;

    // ── Hat 3F (istege bagli; None birakilirsa boss eski yoldan calisir) ──
    [Header("Hat 3F senaryo (istege bagli)")]
    [Tooltip("Boss senaryosu (Enemy/Bosses): ritim, emir, cember, ebeveyn fazlari. None = eski davranis.")]
    public BossScriptKind v3Script = BossScriptKind.None;
    [Tooltip("Senaryo cumleleri (anahtar -> metin). Bos/eksik anahtar: senaryonun kod taslagi kullanilir.")]
    public List<BossLine> v3Lines = new List<BossLine>();

    /// <summary>Anahtarli senaryo cumlesi; yoksa taslak.</summary>
    public string Line(string key, string fallback)
    {
        if (v3Lines != null)
            foreach (BossLine l in v3Lines)
                if (l != null && l.key == key && !string.IsNullOrEmpty(l.text)) return l.text;
        return fallback;
    }
}

/// <summary>Hat 3F senaryo cumlesi (saniye ani, form, yuk, emir...).</summary>
[Serializable]
public class BossLine
{
    public string key = "";
    [TextArea(1, 3)] public string text = "";
}

/// <summary>
/// V3 P8 faz (tasarim 6.4 "fazlar davranis ve mekanik degisimidir; can esigi zorunlu tek tetikleyici degil"). Ilk fazin
/// tetigi okunmaz. Ornek: Disiplin -> Hukumranlik (gard 3 kez kirilinca) -> Son Direnis (can %25; acik pencere x1.4).
/// </summary>
[Serializable]
public class BossPhaseEntry
{
    public string name = "Faz";
    [Tooltip("Bu faza gecis tetigi (healthBelow ayrica her zaman gecerli).")]
    public BossPhaseTrigger trigger = BossPhaseTrigger.HealthOnly;
    [Tooltip("Tetik degeri: kirilma / yenilen destekci sayisi, sn, okunabilirlik (0..1).")]
    public float value = 0f;
    [Tooltip("Can bu oranin altina inince (0 = yok). Can esige sabitlenir.")]
    [Range(0f, 0.95f)] public float healthBelow = 0f;
    public List<BossMoveEntry> moves = new List<BossMoveEntry>();
    [Tooltip("Hamleler arasi bekleme carpani.")]
    public float cooldownMultiplier = 1f;
    public bool keepsDistance = false;
    [Tooltip("Saldiri sonrasi acik pencere carpani (Son Direnis: daha riskli guclu hamle, daha buyuk karsilik firsati).")]
    public float openWindowScale = 1f;
    [TextArea(1, 3)] public string line = "";
    [Tooltip("Hat 3F: bu faza girerken arena bu sahneye doner (AstralArenaBuilder prefab adi, ör. boss_kacis_koridoru). Bos = ayni arena.")]
    public string arena = "";

    public BossPhaseSpec ToSpec()
    {
        return new BossPhaseSpec
        {
            trigger = trigger, value = value, healthBelow = healthBelow,
            cooldownMultiplier = cooldownMultiplier > 0f ? cooldownMultiplier : 1f, keepsDistance = keepsDistance,
            openWindowScale = openWindowScale > 0f ? openWindowScale : 1f
        };
    }
}

[Serializable]
public class BossMoveEntry
{
    public BossMoveType type = BossMoveType.MeleeCombo;
    [Min(0f)] public float weight = 1f;
    [Tooltip("Bu hamle icin oyuncuya en yakin / en uzak mesafe.")]
    public float minRange = 0f;
    public float maxRange = 99f;
    [Tooltip("Hamle bittikten sonra bossun bekleme suresi.")]
    public float recovery = 0.6f;
    [Tooltip("Ayni hamlenin tekrar secilebilmesi icin en az sure.")]
    public float moveCooldown = 0f;

    [Header("Parametreler (hamleye gore)")]
    public float windup = 0.6f;
    public int count = 3;
    public float radius = 2.5f;
    public float damageMultiplier = 1f;
    public float duration = 1.2f;
    [Tooltip("Summon icin cagrilacak dusman.")]
    public EnemySO summon;
    [Tooltip("Son vurus/alan saldirisi kizil (parry'lenemez) mi.")]
    public bool heavy = false;
    [Tooltip("V3 dallanan zincir tablosu (kombo/zincir; bos = kod varsayilani BossChainRules). Satirlar sirayla: ilk tutan kosul adimi secer.")]
    public List<BossChainBranch> v3Branches = new List<BossChainBranch>();

    /// <summary>Karar motoru icin saf kopya (EnemyMoveLibrary.BossMoves).</summary>
    public EnemyMoveLibrary.BossMoveSpec ToSpec()
    {
        return new EnemyMoveLibrary.BossMoveSpec
        {
            type = type, weight = weight, minRange = minRange, maxRange = maxRange, recovery = recovery, moveCooldown = moveCooldown,
            windup = windup, count = count, radius = radius, damageMultiplier = damageMultiplier, duration = duration, heavy = heavy,
            branches = v3Branches != null && v3Branches.Count > 0 ? v3Branches.ToArray() : null
        };
    }

    public static BossMoveEntry Make(BossMoveType type, float weight, float minRange = 0f, float maxRange = 99f)
    {
        return new BossMoveEntry { type = type, weight = weight, minRange = minRange, maxRange = maxRange };
    }
}
