/// <summary>
/// Ses olaylari. Sayi degerleri katalog varliginda (Resources/Audio/DefaultAudioCueCatalog), EliteProfileSO.eliteAudioEvent
/// ve MiniBossEncounterSO.phaseChangeAudio alanlarinda tamsayi olarak saklanir: degerleri DEGISTIRME, yeni olaya yeni deger
/// ver. 2026-12-04: hic calinmayan olaylar (PlayerHit, Mechanic*, UI*) kaldirildi; degerleri bos kaldi.
/// 100+ katman olaylaridir: tek basina cagrilmaz, AudioRouting bir olayin ustune ekler.
/// </summary>
public enum AudioEventId
{
    None = 0,

    PlayerAttack = 1,
    PlayerWhiff = 3,
    PlayerDash = 4,
    PlayerParryStart = 5,
    PlayerParry = 6,
    PlayerPerfectParry = 7,
    PlayerDeflect = 8,
    PlayerParryFail = 9,
    PlayerCounter = 10,
    PlayerDamageTaken = 11,
    PlayerDeath = 12,
    PlayerFinisher = 13,
    PlayerHeal = 14,

    EnemyHurt = 15,
    EnemyDeath = 16,
    EnemyStun = 17,
    EnemyAttack = 18,
    EnemyBossPhaseTransition = 19,
    EnemyBossBulletBurst = 20,

    ProjectileLaunch = 21,
    ProjectileDeflect = 22,
    ProjectileHit = 23,

    /// <summary>Kilic kilica carpisma (BladeClash). Eskiden Parry sesini caliyordu; Parry'nin kimligi karismasin diye ayri.</summary>
    Clash = 40,
    /// <summary>Dusmanin oyuncuyu Parry'lemesi (EnemyBrain). Eskiden oyuncunun Parry sesini caliyordu.</summary>
    EnemyParry = 41,
    /// <summary>Dusmanin oyuncuyu Kusursuz Parry'lemesi: oyuncu icin ceza, kendi Kusursuz sesinin tersi (bogularak duser).</summary>
    EnemyPerfectParry = 42,
    /// <summary>"Odaklanmis Parry" hazir: son 0,45 sn'de saldiri, Dash, sendeleme yok; Parry hizli (ParryFocusCue).</summary>
    PlayerParryFocused = 43,

    // ---- katmanlar (AudioRouting) ----
    /// <summary>Kusursuz Parry: tiz, kuru "cat".</summary>
    LayerParryCrack = 100,
    /// <summary>Kusursuz Parry: parlak, kisa cinlama kuyrugu.</summary>
    LayerParryRing = 101,
    /// <summary>Normal Parry: bogucuk "tok".</summary>
    LayerParryThud = 102,
    /// <summary>Saptirma: yukari kayan metalik "ping".</summary>
    LayerDeflectPing = 103,
    /// <summary>Odaklanmis durumda baslayan Parry'nin hizli savurusu.</summary>
    LayerParryFocusedStart = 104,
}

/// <summary>Ses grubu: her grubun oyuncu ayari (TempoSettings.GroupVolume) ve kendi ses sinirlari vardir.</summary>
public enum AudioGroup
{
    /// <summary>Oyuncunun kendi savas sesleri (saldiri, Parry, Dash, hasar).</summary>
    Player = 0,
    /// <summary>Dusman sesleri.</summary>
    Enemy = 1,
    /// <summary>Mermiler, alan mekanikleri, ortam.</summary>
    World = 2,
    /// <summary>Arayuz (TempoPedia, menuler; 2B ile dolacak).</summary>
    Ui = 3,
    /// <summary>Muzik (MusicManager; ayari TempoSettings.MusicVolume). Vurus melodisi notalari Player grubundadir.</summary>
    Music = 4,
}
