using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss kimligi (Docs/design/boss-saldirilari.md): fazlara gore agirlikli hamle listesi ve repliklar.
/// EnemySO.bossProfile ile baglanir. Profil yoksa EnemyBoss eski davranisini birebir surdurur.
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
    [Tooltip("Insan golgesi: oyuncu yakinda saldirinca yana Adim atma olasiligi.")]
    [Range(0f, 1f)] public float mirrorSidestepChance = 0.35f;
}

/// <summary>Hamle kutuphanesi. Her hamle EnemyBoss.Moves.cs icinde bir rutin.</summary>
public enum BossMoveType
{
    MeleeCombo,     // eski 3'lu kombo (son vurus kizil)
    SprintDash,     // eski uzun atilma
    BulletRing,     // eski 360 derece mermi halkasi
    ProjectileFan,  // oyuncuya dogru mermi yelpazesi
    GroundSlam,     // kendi cevresine kizil alan vurusu
    LeapSlam,       // oyuncunun (ya da kacis yonunun) uzerine sicrayip alan vurusu
    Summon,         // yardimci dusman cagirma
    GuardStance,    // gard: on taraftan gelen vuruslari bloklar, vurulursa karsilik verir
    DelayedStrike,  // gecikmeli vurus: uyari biter, duraksar, yeniden uyarip vurur (erken parry'ye karsi)
    ChainStrike,    // hizli kilic zinciri (son vurus kizil)
    BloodStance,    // Iblis golgesi: Kanli Kabul durusu (yari hasar alir, sonraki vurus guclenir)
    ShadowDash,     // Iblis golgesi: oyuncunun icinden gecen, temasla vuran atilma
    EchoCombo       // Ayna: oyuncunun kaydedilmis en guclu kombosunu geri oynatir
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

    public static BossMoveEntry Make(BossMoveType type, float weight, float minRange = 0f, float maxRange = 99f)
    {
        return new BossMoveEntry { type = type, weight = weight, minRange = minRange, maxRange = maxRange };
    }
}
