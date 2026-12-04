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

    // ---- 2C: Tempo kademeleri ("bicak sarkisi"; CombatFact TierUp/TierDown/TierCrash dinlenir, AudioManager) ----
    /// <summary>T1'e yukselis (gercek kazancla): tek nota.</summary>
    TempoTierUp1 = 44,
    /// <summary>T2'ye yukselis: besli.</summary>
    TempoTierUp2 = 45,
    /// <summary>T3'e yukselis: tam akor + catlak + alcak dusus.</summary>
    TempoTierUp3 = 46,
    /// <summary>Hasarla kademe kaybi (TierDown/TierCrash): sarki soner, asagi kayar. Dogal dusus sessizdir.</summary>
    TempoTierDown = 47,

    // ---- 2C: Astral arena nesneleri (AstralArenaProps) ----
    /// <summary>Civiye vuruldu, levha uyarisi basladi: tas catirtisi, zincir gerilmesi.</summary>
    ArenaSlabCrack = 50,
    /// <summary>Levha yere carpti: agir tas.</summary>
    ArenaSlabImpact = 51,
    /// <summary>Kristale vurus; perde vurus sayisiyla yukselir.</summary>
    ArenaCrystalHit = 52,
    /// <summary>Kristal kirildi.</summary>
    ArenaCrystalShatter = 53,
    /// <summary>Dusman yariga dustu: asagi kayan ugultu.</summary>
    ArenaRiftFall = 54,

    // ---- Hat 3F: boss senaryolari ----
    /// <summary>Saniye Bekcisi'nin ibresi: kuru, tahta-metal saat tiki (ritmin duyulan yuzu). Perde degisimi tik/tak verir.</summary>
    BossClockTick = 60,
    /// <summary>Saniye ani / donan alan: zamanin durdugu an, asagi cekilen cam ugultusu.</summary>
    BossSecondFreeze = 61,
    /// <summary>Dovus icinde yarik acildi (Bes Yuk): tas catlagi + derin bosluk.</summary>
    BossRiftOpen = 62,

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
    /// <summary>Vurus: bicagin kesigi (EnemyHurt govdesi "et"tir).</summary>
    LayerHitCut = 105,
    /// <summary>Vurus: kisa, kisik metal tiki.</summary>
    LayerHitMetal = 106,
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
