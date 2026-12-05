using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: senaryo kancalari (BossScript, Enemy/Bosses). Profilin v3Script alani bos (None) ise hicbiri calismaz ve boss eski
/// yoldan birebir davranir. Senaryonun boss'a erisimi yalniz buradaki dar yuzeyden gecer (can, faz, replik, hamle durumu,
/// ucan mermiler, senaryolu ara).
/// </summary>
public partial class EnemyBoss
{
    private BossScript script;

    /// <summary>Takili senaryo (yoksa null).</summary>
    public BossScript Script => script;

    private void AttachScript()
    {
        if (script != null || profile == null || profile.v3Script == BossScriptKind.None) return;
        script = BossScript.Attach(this, profile.v3Script);
    }

    protected override float WindupScale(AttackDefinition move)
    {
        if (script == null) return 1f;
        float fair = AttackDefinition.FairWindupSeconds(move, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup);
        return Mathf.Max(1f, script.WindupScale(move, fair));
    }

    // ── Senaryonun okudugu ve surdugu yuzey ──

    public BossProfileSO Profile { get { EnsureProfile(); return profile; } }
    public int PhaseIndex => phaseIndex;
    public int PhaseCount => phases.Count;
    public bool IsDead => dead;
    public float BossMaxHealth => maxHealth;
    public float BossHealth => currentHealth;
    public float BossHealth01 => maxHealth > 0f ? currentHealth / maxHealth : 1f;
    /// <summary>Bas hamleden sonra zorunlu adimlar (zincir, kombo, yanki) suruyor mu.</summary>
    public bool InMoveSequence => sequence.Count > 0 || chainFamily != null;
    /// <summary>Boss serbest mi (hamle, toparlanma, sersemlik yok).</summary>
    public bool IsFree => !dead && (BrainState == EnemyBrainState.Observe || BrainState == EnemyBrainState.Position) && !InMoveSequence;
    public EnemyBrainState BrainStateNow => BrainState;
    /// <summary>Hamle su an kullanilabilir mi (cagirma yeri/siniri, mermi prefabi).</summary>
    public bool CanUseMoveNow(string id)
    {
        AttackDefinition m = FindMove(id);
        return m != null && CanUseMove(m, Time.time);
    }

    protected override void OnParryReactionResolved(bool perfect, EnemyParryReactionPlan plan, bool broke)
    {
        if (script != null && !dead) script.OnParried(perfect, broke);
    }

    /// <summary>Suren hamle (yoksa null).</summary>
    public AttackDefinition MoveNow => CurrentMove;
    public IReadOnlyList<BossProjectile> LiveBolts
    {
        get
        {
            liveBolts.RemoveAll(b => b == null);
            return liveBolts;
        }
    }
    public Transform Player => PlayerTransform;
    public Rigidbody2D Body => rb != null ? rb : (rb = GetComponent<Rigidbody2D>());

    /// <summary>Boss repligi (giris/asama/olum ile ayni kanal).</summary>
    public void SayLine(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        LastSaidLine = line;
        Say(line);
    }

    /// <summary>Senaryonun son soyledigi cumle (test okur).</summary>
    public string LastSaidLine { get; private set; }

    /// <summary>Kisa hamle haberi.</summary>
    public void TellText(string text)
    {
        if (!string.IsNullOrEmpty(text)) Tell(text);
    }

    /// <summary>Senaryolu ara: bu sure boyunca hasar ve karar yok (giris/faz gecisiyle ayni kural).</summary>
    public void HoldScripted(float seconds)
    {
        if (dead) return;
        scriptedUntil = Mathf.Max(scriptedUntil, Time.time + Mathf.Max(0f, seconds));
        phaseStartedAt = Mathf.Max(phaseStartedAt, scriptedUntil);
        Motor.Halt();
    }

    /// <summary>Senaryolu ara hemen biter (saniye ani sonrasi dovus surer).</summary>
    public void ReleaseScripted()
    {
        scriptedUntil = Time.time;
    }

    /// <summary>Cani dogrudan ayarlar (oyun ici olay degil: faz 1'siz obur ebeveyn, Pencere). Olum yolu degildir.</summary>
    public void SetHealth(float value)
    {
        if (dead) return;
        currentHealth = Mathf.Clamp(value, 1f, maxHealth);
    }

    /// <summary>Faz 1'i atlar (obur ebeveyn): can faz esigine iner, ikinci fazin listesi kurulur. Gecis arasi yok.</summary>
    public bool SkipToPhase(int index)
    {
        if (dead || index <= phaseIndex || index >= phases.Count) return false;
        while (phaseIndex < index)
        {
            phaseIndex++;
            BossPhaseSpec spec = CurrentPhase;
            if (spec.healthBelow > 0f) currentHealth = Mathf.Min(currentHealth, maxHealth * spec.healthBelow);
        }
        phaseGuardBreaks = 0;
        phaseDoubleBreaks = 0;
        phaseSummonsDefeated = 0;
        ClearSequence();
        ResetProfileMoveState();
        RebuildMoves();
        return true;
    }

    /// <summary>Suren hamleyi tek temizlik yolundan keser.</summary>
    public void CutMove()
    {
        if (dead) return;
        InterruptMove(0.05f);
        ClearSequence();
        ResetProfileMoveState();
    }

    /// <summary>Boss'u bir noktaya koyar (capa sicramasi, arena degisimi).</summary>
    public void PlaceAt(Vector2 at)
    {
        Rigidbody2D body = Body;
        if (body != null)
        {
            body.position = at;
            body.linearVelocity = Vector2.zero;
        }
        transform.position = at;
    }

    /// <summary>
    /// Senaryo mermisi (Bekci'nin donan alani): boss'un mermi prefabiyla, bagimsiz tehdit kaydiyla atilir ve ucan mermiler
    /// listesine girer (faz gecisi/olumde soner).
    /// </summary>
    public BossProjectile FireBolt(Vector2 origin, Vector2 dir)
    {
        if (projectilePrefab == null || dir.sqrMagnitude < 0.0001f) return null;
        dir.Normalize();
        GameObject proj = Instantiate(projectilePrefab, origin, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        LaunchBolt(proj, dir, 0);
        return proj != null ? proj.GetComponent<BossProjectile>() : null;
    }

    /// <summary>
    /// Senaryo yankisi (Heroine'in 7. ay yankisi): 3A'nin ortak yanki yardimcisiyla (StrikeEcho) kurulur; kendi tehdit kimligi,
    /// adil uyari tabani ve yerde dolan hayaleti vardir. Alan yolundan (yalniz kacinma), hamle hasariyla. Hamle verilmezse
    /// gecerli hamle. Tehdit kimligini doner (0 = kurulamadi).
    /// </summary>
    public int ScheduleScriptEcho(Vector2 center, float radius, string moveId, float delay, Color color)
    {
        if (dead) return 0;
        AttackDefinition m = FindMove(moveId) ?? CurrentMove;
        if (m == null) return 0;
        return StrikeEcho.Schedule(this, new StrikeEcho.EchoStrike
        {
            shape = StrikeEcho.Shape.Circle, origin = center, reach = radius, damage = MoveDamage(m),
            parryable = false, motion = (AttackMotion)m.motionIndex, color = color,
        }, delay);
    }

    /// <summary>Hamle tanimi (gecerli fazin listesinde; yoksa null).</summary>
    public AttackDefinition MoveById(string id) => FindMove(id);

    /// <summary>Hamlenin adil uyari tabani (hamle verisi + CombatRules), ritim/senaryo carpani olmadan.</summary>
    public float FairWindupBase(AttackDefinition move) =>
        AttackDefinition.FairWindupSeconds(move, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup);

    /// <summary>Senaryonun belirledigi olum (Pencere'de olum, cekilme): normal olum yolundan, oda akisi degismez.</summary>
    public void KillByScript()
    {
        if (dead) return;
        currentHealth = 0f;
        Die();
    }
}
