using UnityEngine;

/// <summary>Bir carpismanin iki taraf icin cozulmus animasyon sonucu.</summary>
public struct ClashOutcome
{
    public ClashReaction playerReaction;
    public ClashReaction enemyReaction;
    public AnimationClip playerClip;
    public AnimationClip enemyClip;
    public float intensity;
    public AttackMotion playerMotion;
    public AttackMotion enemyMotion;
    /// <summary>Hangi kuraldan geldigi (hata ayiklama): kural notu ya da "yon:..." etiketi.</summary>
    public string source;
}

/// <summary>
/// Kilic carpismasi koreografisi: kahramanin silahi + hareketi ile dusmanin saldirisina bakip
/// iki tarafin hangi tepkiyi verecegini secer. Oynanisa dokunmaz (BladeClash sonucu degismez);
/// HeroAnimatorDriver ve EnemyAnimatorDriver ayni carpismada ayni sonucu almak icin bunu cagirir.
///
/// Sira: 1) CombatAnimationLibrarySO.clashRules icindeki en ozel kural, 2) asagidaki yon mantigi.
/// Yon mantigi iki dovuscunun birbirine baktigini varsayar: birinin sagi otekinin soludur.
/// </summary>
public static class ClashChoreography
{
    public static ClashOutcome Resolve(GameObject player, EnemyBase enemy)
    {
        var combat = player != null ? player.GetComponent<PlayerCombat>() : null;
        WeaponType weapon = combat != null && combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown;
        AttackMotion pm = combat != null ? combat.CurrentAttackMotion : AttackMotion.SlashRightToLeft;
        AttackMotion em = enemy != null ? enemy.CurrentAttackMotion : AttackMotion.SlashRightToLeft;
        string key = EnemyKey(enemy);
        string attackId = enemy != null ? enemy.CurrentAttackId : string.Empty;
        return Resolve(weapon, pm, key, em, attackId);
    }

    /// <summary>
    /// V3 P5: sonuc bandiyla koreografi. Kutuphane kurali yoksa yon mantigi bantla ayrisir: ezici zaferde kahraman darbeyi
    /// surdurur ve rakip agir sarsilir, zaferde rakip geri savrulur, dengelide iki taraf yon mantigiyla seker, yenilgide
    /// kahramanin bicagi yukari firlar ve rakip darbeyi surdurur, ezici yenilgide kahraman agir sarsilir. Siddet bantla olceklenir.
    /// </summary>
    public static ClashOutcome Resolve(GameObject player, EnemyBase enemy, ClashBand band)
    {
        ClashOutcome o = Resolve(player, enemy);
        return ApplyBand(o, band);
    }

    /// <summary>Bandin tepki secimi (saf; kural klibi varsa kural tepkisi korunur, yalniz siddet olceklenir).</summary>
    public static ClashOutcome ApplyBand(ClashOutcome o, ClashBand band)
    {
        bool ruled = o.playerClip != null || o.enemyClip != null;
        float scale = 1f;
        switch (band)
        {
            case ClashBand.Overwhelm:
                if (!ruled) { o.playerReaction = ClashReaction.FollowThrough; o.enemyReaction = ClashReaction.Stagger; }
                scale = 1.3f;
                break;
            case ClashBand.Won:
                if (!ruled) o.enemyReaction = ClashReaction.RecoilBack;
                scale = 1.1f;
                break;
            case ClashBand.Lost:
                if (!ruled) { o.playerReaction = ClashReaction.BladeUp; o.enemyReaction = ClashReaction.FollowThrough; }
                scale = 1f;
                break;
            case ClashBand.Crushed:
                if (!ruled) { o.playerReaction = ClashReaction.Stagger; o.enemyReaction = ClashReaction.FollowThrough; }
                scale = 1.35f;
                break;
        }
        o.intensity = Mathf.Clamp01((o.intensity > 0f ? o.intensity : 0.7f) * scale);
        return o;
    }

    public static ClashOutcome Resolve(WeaponType weapon, AttackMotion playerMotion, string enemyKey, AttackMotion enemyMotion, string enemyAttackId)
    {
        var outcome = Directional(weapon, playerMotion, enemyMotion);
        outcome.playerMotion = playerMotion;
        outcome.enemyMotion = enemyMotion;

        var library = CombatAnimationLibrarySO.Instance;
        var rule = library != null ? library.FindRule(weapon, playerMotion, enemyKey, enemyMotion, enemyAttackId) : null;
        if (rule != null)
        {
            outcome.playerReaction = rule.playerReaction;
            outcome.enemyReaction = rule.enemyReaction;
            outcome.playerClip = rule.playerClip;
            outcome.enemyClip = rule.enemyClip;
            outcome.intensity = rule.intensity;
            outcome.source = string.IsNullOrEmpty(rule.note) ? "kural" : rule.note;
        }
        return outcome;
    }

    /// <summary>Animasyon seti anahtari: dusmanin EnemySO asset adi (yoksa nesne adi).</summary>
    public static string EnemyKey(EnemyBase enemy)
    {
        if (enemy == null) return string.Empty;
        if (enemy.enemyData != null) return enemy.enemyData.name;
        return enemy.name.Replace("(Clone)", string.Empty).Trim();
    }

    private static ClashReaction Side(int sign) => sign > 0 ? ClashReaction.RecoilRight : ClashReaction.RecoilLeft;

    /// <summary>Kural yokken: hareketlerin yonune gore tepki.</summary>
    private static ClashOutcome Directional(WeaponType weapon, AttackMotion pm, AttackMotion em)
    {
        var o = new ClashOutcome { intensity = WeaponIntensity(weapon), playerReaction = ClashReaction.RecoilBack, enemyReaction = ClashReaction.RecoilBack, source = "yon:genel" };
        int pl = AttackMotionUtility.LateralSign(pm); // kahramanin kendi yanina gore
        int el = AttackMotionUtility.LateralSign(em); // dusmanin kendi yanina gore
        bool enemyCrushing = em == AttackMotion.Slam || em == AttackMotion.Bash || em == AttackMotion.Lunge;

        if (enemyCrushing)
        {
            // Agir ezme/govde darbesi: kahraman sarsilir, dusmanin silahi/govdesi yukari seker.
            o.playerReaction = ClashReaction.Stagger;
            o.enemyReaction = ClashReaction.BladeUp;
            o.intensity *= 1.25f;
            o.source = "yon:ezme";
        }
        else if (pl != 0 && el != 0)
        {
            if (pl == el)
            {
                // Ikisi de kendi ayni yanina savuruyor: dunyada bicaklar karsi yonlerden gelip kafa kafaya carpar.
                // Ikisi de geldigi yone (savurusun tersine) seker.
                o.playerReaction = Side(-pl);
                o.enemyReaction = Side(-el);
                o.source = "yon:kafa-kafaya";
            }
            else
            {
                // Dunyada ayni yone gidiyorlar: kahramanin bicagi dusman bicagini yakalayip surukler.
                o.playerReaction = ClashReaction.FollowThrough;
                o.enemyReaction = Side(el);
                o.intensity *= 1.15f;
                o.source = "yon:surukleme";
            }
        }
        else if (pm == AttackMotion.Overhead && el != 0)
        {
            // Yukaridan inen vurus yatay bicagi asagi bastirir.
            o.playerReaction = ClashReaction.FollowThrough;
            o.enemyReaction = ClashReaction.BladeDown;
            o.source = "yon:bastirma";
        }
        else if (pl != 0 && em == AttackMotion.Overhead)
        {
            // Yatay vurus inen bicagi yana savurur; kahraman darbeyi emer.
            o.playerReaction = ClashReaction.RecoilBack;
            o.enemyReaction = Side(-pl); // kahramanin gidis yonu dusmanin ters yanidir
            o.source = "yon:yana-savurma";
        }
        else if (pm == AttackMotion.Overhead && em == AttackMotion.Overhead)
        {
            o.playerReaction = ClashReaction.Bind;
            o.enemyReaction = ClashReaction.Bind;
            o.source = "yon:kilit";
        }
        else if (pm == AttackMotion.Rising)
        {
            o.playerReaction = ClashReaction.FollowThrough;
            o.enemyReaction = ClashReaction.BladeUp;
            o.source = "yon:yukari-firlatma";
        }
        else if (em == AttackMotion.Thrust)
        {
            // Saplama yana itilir.
            o.playerReaction = ClashReaction.FollowThrough;
            o.enemyReaction = pl != 0 ? Side(-pl) : ClashReaction.BladeDown;
            o.source = "yon:saplama-savma";
        }
        else if (pm == AttackMotion.Thrust)
        {
            // Kahramanin saplamasi savrulur.
            o.playerReaction = el != 0 ? Side(-el) : ClashReaction.BladeUp;
            o.enemyReaction = ClashReaction.RecoilBack;
            o.source = "yon:saplama-savruldu";
        }
        else if (pm == AttackMotion.Spin)
        {
            o.playerReaction = ClashReaction.FollowThrough;
            o.enemyReaction = ClashReaction.Stagger;
            o.source = "yon:donus";
        }

        return o;
    }

    /// <summary>Silah agirligi tepkinin buyuklugunu degistirir (hafif silah az, agir silah cok savurur).</summary>
    /// <summary>Silah agirligi tablosu (carpisma gucu de bunu kullanir: BladeClash / ClashMath.PlayerPower).</summary>
    public static float WeaponWeight(WeaponType weapon) => WeaponIntensity(weapon);

    private static float WeaponIntensity(WeaponType weapon) => weapon switch
    {
        WeaponType.Greatsword or WeaponType.WarHammer => 1.35f,
        WeaponType.Scythe => 1.25f,
        WeaponType.DemonHand => 1.2f,
        WeaponType.Spear => 1.05f,
        WeaponType.DualBlades or WeaponType.DualSwords => 0.85f,
        WeaponType.Katana => 0.95f,
        _ => 1f
    };

    /// <summary>Prosedurel poz: once kutuphane, yoksa kod varsayilani.</summary>
    public static ReactionPose PoseFor(ClashReaction reaction)
    {
        var library = CombatAnimationLibrarySO.Instance;
        var pose = library != null ? library.FindPose(reaction) : null;
        return pose ?? DefaultPose(reaction);
    }

    /// <summary>Kod varsayilani pozlar. Karakter uzayi: X sag, Y yukari, Z ileri; X ekseninde + one egilme, Y ekseninde + saga donme.</summary>
    public static ReactionPose DefaultPose(ClashReaction reaction)
    {
        switch (reaction)
        {
            case ClashReaction.RecoilLeft:
                return new ReactionPose { reaction = reaction, spine = new Vector3(-4f, -20f, 5f), chest = new Vector3(-3f, -14f, 0f), head = new Vector3(0f, 12f, 0f),
                    weaponArm = new Vector3(-10f, -48f, 12f), weaponForearm = new Vector3(0f, -22f, 0f), rootOffset = new Vector3(-0.07f, 0f, -0.08f) };
            case ClashReaction.RecoilRight:
                return new ReactionPose { reaction = reaction, spine = new Vector3(-4f, 20f, -5f), chest = new Vector3(-3f, 14f, 0f), head = new Vector3(0f, -12f, 0f),
                    weaponArm = new Vector3(-10f, 52f, -12f), weaponForearm = new Vector3(0f, 20f, 0f), rootOffset = new Vector3(0.07f, 0f, -0.08f) };
            case ClashReaction.BladeDown:
                return new ReactionPose { reaction = reaction, spine = new Vector3(18f, 0f, 0f), chest = new Vector3(10f, 0f, 0f), head = new Vector3(-10f, 0f, 0f),
                    weaponArm = new Vector3(48f, 0f, 0f), weaponForearm = new Vector3(18f, 0f, 0f), rootOffset = new Vector3(0f, -0.09f, 0.02f), hold = 0.12f };
            case ClashReaction.BladeUp:
                return new ReactionPose { reaction = reaction, spine = new Vector3(-12f, 0f, 0f), chest = new Vector3(-10f, 0f, 0f), head = new Vector3(-6f, 0f, 0f),
                    weaponArm = new Vector3(-78f, 10f, 0f), weaponForearm = new Vector3(-20f, 0f, 0f), offArm = new Vector3(-12f, -10f, 0f), rootOffset = new Vector3(0f, 0.03f, -0.1f) };
            case ClashReaction.Bind:
                return new ReactionPose { reaction = reaction, spine = new Vector3(10f, 0f, 0f), chest = new Vector3(8f, 0f, 0f), head = new Vector3(-6f, 0f, 0f),
                    weaponArm = new Vector3(-22f, -18f, 0f), weaponForearm = new Vector3(-24f, 0f, 0f), offArm = new Vector3(-20f, 14f, 0f),
                    rootOffset = new Vector3(0f, -0.03f, 0.1f), attack = 0.06f, hold = 0.2f, release = 0.22f };
            case ClashReaction.FollowThrough:
                return new ReactionPose { reaction = reaction, spine = new Vector3(12f, 0f, 0f), chest = new Vector3(6f, 0f, 0f),
                    weaponArm = new Vector3(14f, 0f, 0f), rootOffset = new Vector3(0f, -0.02f, 0.14f), attack = 0.04f, hold = 0.06f, release = 0.2f };
            case ClashReaction.Stagger:
                return new ReactionPose { reaction = reaction, spine = new Vector3(-20f, 8f, 6f), chest = new Vector3(-14f, 0f, 0f), head = new Vector3(-12f, 0f, 0f),
                    weaponArm = new Vector3(-40f, 34f, 0f), offArm = new Vector3(-28f, -30f, 0f), rootOffset = new Vector3(0f, -0.05f, -0.2f), attack = 0.05f, hold = 0.16f, release = 0.4f };
            case ClashReaction.None:
                return null;
            default: // RecoilBack
                return new ReactionPose { reaction = ClashReaction.RecoilBack, spine = new Vector3(-14f, 0f, 0f), chest = new Vector3(-9f, 0f, 0f), head = new Vector3(6f, 0f, 0f),
                    weaponArm = new Vector3(-36f, 14f, 0f), weaponForearm = new Vector3(-12f, 0f, 0f), rootOffset = new Vector3(0f, 0f, -0.12f) };
        }
    }
}
