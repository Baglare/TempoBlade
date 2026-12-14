using UnityEngine;

/// <summary>Boss profilinin senaryo turu (Hat 3F). None: eski davranis birebir.</summary>
public enum BossScriptKind
{
    None = 0,
    SecondKeeper = 1,   // Saniye Bekcisi: ritim + donan alan
    Commander = 2,      // Kralin Komutani: emir zinciri
    Knight = 3,         // Heroine'in Sovalyesi: cember
    Heroine = 4,        // ebeveyn: kacis koridoru, Dokuz Ay
    DemonKing = 5,      // ebeveyn: donmus halk, Bes Yuk
}

/// <summary>
/// Hat 3F: boss'a takilan senaryo katmani. EnemyBoss yalniz birkac kanca cagirir (EnemyBoss.Script.cs); butun yeni davranis
/// alt siniflardadir (Enemy/Bosses). Senaryo yoksa boss eski yoldan birebir calisir.
/// Kancalar: beyin karesi (TickBrain), zorunlu hamle (ForcedMoveId), hazirlik olcegi (WindupScale; adil taban alt sinir
/// olarak kalir, yalniz uzatir), can hasari kapisi (GateHealthDamage), faz girisi ve olum.
/// </summary>
public abstract class BossScript : MonoBehaviour
{
    protected EnemyBoss Boss { get; private set; }

    public void Bind(EnemyBoss boss)
    {
        Boss = boss;
        OnBound();
    }

    protected virtual void OnBound() { }

    /// <summary>Boss Start'tan sonra bir kez (can ve fazlar hazir).</summary>
    public virtual void OnBossStarted() { }

    /// <summary>Beyin karesi. true: bu kare olagan karar/hareket calismaz (senaryo tutuyor).</summary>
    public virtual bool TickBrain(float now) => false;

    /// <summary>
    /// M/K (K13): true iken olagan konumlanma yurumez (boss yerinde durur, karar olagan). Sovalye disaridaki oyuncuya
    /// secilmis hamlesini atis noktasindan atar ("disarida yerinde"); bekleme suresinde oyuncuya yurumesi hatti kapatiyordu.
    /// </summary>
    public virtual bool HoldsPosition => false;

    /// <summary>Zorunlu hamle (bos = olagan secim). windup &gt; 0 ise hamlenin uyarisi bu (adil taban yine uygulanir).</summary>
    public virtual string ForcedMoveId(float now, out float windup)
    {
        windup = 0f;
        return null;
    }

    /// <summary>Hazirlik carpani (&gt;= 1: ritim yalniz uzatir; uyari asla kisalmaz).</summary>
    public virtual float WindupScale(AttackDefinition move, float fairWindup) => 1f;

    /// <summary>Uygulanacak can hasari (can kilidi, Pencere).</summary>
    public virtual float GateHealthDamage(float damage, EnemyDamageResult result) => damage;

    /// <summary>Faz girisi (faz gecisinin basinda; arena degisimi, saniye ani). Donus: gecisin ek suresi (sn).</summary>
    public virtual float OnPhaseEntered(int phaseIndex) => 0f;

    /// <summary>Faz repligi gosterilsin mi (senaryo kendi cumlesini soyluyorsa false).</summary>
    public virtual bool ShowsPhaseLine(int phaseIndex) => true;

    /// <summary>Oyuncu boss'un bir hamlesini Parry'ledi (tepki cozuldu). broke: gard/denge kirildi.</summary>
    public virtual void OnParried(bool perfect, bool broke) { }

    /// <summary>Boss'un gardi kirildi.</summary>
    public virtual void OnGuardBroken() { }

    /// <summary>Olum (Die basinda). Olum repligini senaryo soyluyorsa true doner.</summary>
    public virtual bool OnBossDying() => false;

    /// <summary>Yoldas bu boss'u hedef alabilir mi / boss yoldasi hedef alir mi (3C okur; yazi-masasi-2.md 2.4).</summary>
    public virtual bool TargetsCompanions => true;

    /// <summary>Senaryoyu profil turune gore kurar (yoksa null).</summary>
    public static BossScript Attach(EnemyBoss boss, BossScriptKind kind)
    {
        if (boss == null) return null;
        BossScript s = null;
        switch (kind)
        {
            case BossScriptKind.SecondKeeper: s = boss.gameObject.AddComponent<SecondKeeperScript>(); break;
            case BossScriptKind.Commander: s = boss.gameObject.AddComponent<CommanderScript>(); break;
            case BossScriptKind.Knight: s = boss.gameObject.AddComponent<KnightScript>(); break;
            case BossScriptKind.Heroine: s = boss.gameObject.AddComponent<HeroineScript>(); break;
            case BossScriptKind.DemonKing: s = boss.gameObject.AddComponent<DemonKingScript>(); break;
            default: break;
        }
        if (s != null) s.Bind(boss);
        return s;
    }
}
