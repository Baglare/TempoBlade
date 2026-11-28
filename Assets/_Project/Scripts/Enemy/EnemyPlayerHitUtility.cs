using UnityEngine;

public struct EnemyPlayerHitResult
{
    public bool isPlayer;
    public bool parried;
    public bool dodged;
    public bool damaged;
    /// <summary>
    /// Darbe takas penceresinde bekliyor (ertelenmis): damaged HENUZ false. Gercekten uygulanirsa cagiranin
    /// onDeferredLanded geri cagrisi damaged = true sonucla gelir; carpisilirsa hic gelmez.
    /// </summary>
    public bool pending;
    public PlayerController playerController;
}

public static class EnemyPlayerHitUtility
{
    /// <param name="unparryable">Agir (kizil uyarili) saldiri: parry'lenemez; yalnizca kacilir ya da carpisilir.</param>
    /// <param name="threatId">Saldirinin tehdit kimligi; 0 ise saldiranin guncel tehdidi (yoksa yeni) kullanilir.</param>
    /// <param name="onDeferredLanded">Takas icin ertelenen darbe sonradan gercekten uygulaninca (damaged = true) bir kez.</param>
    public static EnemyPlayerHitResult ApplyMeleeHit(EnemyBase attacker, Collider2D hit, Vector2 strikeOrigin, float damage,
        bool unparryable = false, int threatId = 0, System.Action<EnemyPlayerHitResult> onDeferredLanded = null)
    {
        EnemyPlayerHitResult result = new EnemyPlayerHitResult();
        if (hit == null || !hit.CompareTag("Player"))
            return result;
        // Olum animasyonundaki dusman vuramaz (geride kalan savurus/temas yuzunden "yok yere" hasar olmasin).
        if (attacker != null && attacker.IsDying)
            return result;
        result.isPlayer = true;

        // Tek savunma sonucu: butun kararlar ayni tehdit kimligini cozer (ilk gecerli savunma kazanir).
        int id = ThreatBridge.ResolveMeleeId(attacker, threatId, unparryable);

        // Tehdit zaten savunulduysa (ayni saldiri parry'lendi, kacinildi, carpisildi) hasar yok, ikinci odul yok.
        ThreatRecord record = CombatCore.Threats.Get(id);
        if (record != null && record.Defended && record.outcome != ThreatOutcome.BloodAccepted)
        {
            result.parried = record.outcome == ThreatOutcome.Parried || record.outcome == ThreatOutcome.PerfectParried
                || record.outcome == ThreatOutcome.Clashed;
            result.dodged = !result.parried;
            return result;
        }

        // Az once kilic carpismasi yasanan dusmanin vurusu hasar vermez (carpisma = kimse hasar almaz).
        if (BladeClash.IsProtectedFrom(attacker))
            return result;

        // Carpisma durusu (zincir) acikken gelen vurus da carpisilir; pencere biraz uzar.
        BladeClash.ClashCheck chain = BladeClash.TryChainClash(attacker, hit.gameObject, id);
        if (chain == BladeClash.ClashCheck.Clashed)
        {
            result.parried = true; // cagiranlar icin "saldiri durduruldu" (savurus biter, tepki akislari calisir)
            return result;
        }

        // Takas: oyuncunun bu dusmana yonelmis vurusu savruluyor ya da bir an sonra cikacak -> hasar yerine carpisma.
        if (chain == BladeClash.ClashCheck.None)
        {
            BladeClash.ClashCheck trade = BladeClash.TryTradeClash(attacker, hit.gameObject, id);
            if (trade == BladeClash.ClashCheck.Clashed)
            {
                result.parried = true;
                return result;
            }
        }
        GameObject attackerObject = attacker != null ? attacker.gameObject : null;

        ParrySystem parry = hit.GetComponent<ParrySystem>();
        if (!unparryable && parry != null && parry.TryBlockMelee(strikeOrigin, attackerObject, id))
        {
            result.parried = true;
            return result;
        }

        PlayerController playerController = hit.GetComponent<PlayerController>();
        result.playerController = playerController;
        if (ThreatBridge.TryDodge(playerController, id, false, attacker))
        {
            result.dodged = true;
            return result;
        }

        ApplyResolvedHit(ref result, hit.gameObject, id, damage, attacker, onDeferredLanded);
        return result;
    }

    // Hasar: hemen uygulanirsa damaged; takas icin ertelenirse pending ve isabet tepkisi geri cagriya kalir.
    private static void ApplyResolvedHit(ref EnemyPlayerHitResult result, GameObject player, int id, float damage, EnemyBase attacker,
        System.Action<EnemyPlayerHitResult> onDeferredLanded)
    {
        PlayerController pc = result.playerController;
        System.Action<bool> cb = null;
        if (onDeferredLanded != null)
            cb = landed =>
            {
                // Olen dusman vurusunun tepkisini (sendeleme, isabet bayragi) sonradan uygulamaz.
                if (!landed || attacker == null || attacker.IsDying) return;
                onDeferredLanded(new EnemyPlayerHitResult { isPlayer = true, damaged = true, playerController = pc });
            };
        bool accepted = ThreatBridge.ApplyHit(player, id, damage, attacker, cb, out bool deferredHit);
        result.pending = accepted && deferredHit;
        result.damaged = accepted && !deferredHit;
    }

    /// <summary>
    /// Bicaksiz alan/govde vurusu (patlama, ses dalgasi, gozu donmus carpma): parry'lenmez ve carpisilmaz, yalniz kacilir.
    /// Yine tehdit kimligi tasir: kacinma olgusu, hata olgusu ve tek-tehdit-tek-hasar kurali calisir.
    /// threatId 0 ise saldiranin guncel (yoksa yeni, parry'lenemez) tehdidi kullanilir.
    /// </summary>
    public static EnemyPlayerHitResult ApplyAreaHit(EnemyBase attacker, Collider2D hit, float damage, int threatId = 0,
        System.Action<EnemyPlayerHitResult> onDeferredLanded = null)
    {
        EnemyPlayerHitResult result = new EnemyPlayerHitResult();
        if (hit == null || !hit.CompareTag("Player"))
            return result;
        if (attacker != null && attacker.IsDying)
            return result;
        result.isPlayer = true;

        // Saldiri/temas kimligi verildiyse o (dolduysa tek yedek); kimligi olmayan eski cagiran sinirli yedege duser.
        int id = attacker != null
            ? attacker.ThreatForAttack(threatId, true)
            : (threatId > 0 && CombatCore.Threats.IsLive(threatId) ? threatId : 0);
        ThreatRecord record = CombatCore.Threats.Get(id);
        if (record != null && record.IsOpen)
        {
            record.info.parryable = false;
            record.info.clashable = false;
        }
        if (record != null && record.Defended && record.outcome != ThreatOutcome.BloodAccepted)
        {
            result.dodged = true;
            return result;
        }

        PlayerController playerController = hit.GetComponent<PlayerController>();
        result.playerController = playerController;
        if (ThreatBridge.TryDodge(playerController, id, false, attacker))
        {
            result.dodged = true;
            return result;
        }

        ApplyResolvedHit(ref result, hit.gameObject, id, damage, attacker, onDeferredLanded);
        return result;
    }
}
