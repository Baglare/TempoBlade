using UnityEngine;

public struct EnemyPlayerHitResult
{
    public bool isPlayer;
    public bool parried;
    public bool dodged;
    /// <summary>V3: tehdit oyuncunun yonlu Gard'i ile karsilandi (ThreatOutcome.Guarded; kismi hasar yoksa hasar yok).</summary>
    public bool guarded;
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
        return ApplyMeleeHitAt(attacker, hit, strikeOrigin, false, Vector2.zero, damage, unparryable, threatId, onDeferredLanded);
    }

    /// <summary>
    /// V3 (P2, tasarim 3.2): bicagin oyuncuya degdigi nokta biliniyorsa (BladeSweep temasi) yonlu savunmalar (Parry, Gard,
    /// Kanli Kabul) saldirganin merkezine degil temasin geldigi yone gore karar verir. Temas noktasi yoksa oyuncu govdesinin
    /// strikeOrigin'e bakan noktasi kullanilir.
    /// </summary>
    public static EnemyPlayerHitResult ApplyMeleeHitAt(EnemyBase attacker, Collider2D hit, Vector2 strikeOrigin, bool hasContact,
        Vector2 contactPoint, float damage, bool unparryable = false, int threatId = 0,
        System.Action<EnemyPlayerHitResult> onDeferredLanded = null)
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
        if (record != null && record.Defended && !record.TakesDamageThroughDefense)
        {
            result.guarded = record.outcome == ThreatOutcome.Guarded;
            result.parried = record.outcome == ThreatOutcome.Parried || record.outcome == ThreatOutcome.PerfectParried
                || record.outcome == ThreatOutcome.Clashed;
            result.dodged = !result.parried && !result.guarded;
            return result;
        }

        // Az once oyuncuyla kilic carpismasi yasayan dusmanin vurusu hasar vermez (yalniz o rakip; genel koruma yok).
        if (BladeClash.IsProtectedFrom(attacker))
            return result;

        // V3 P5: zincir durusu ve takas konisi Clash uretmez (temassiz otomatik Clash yok). Oyuncunun islenmis vurusu bu
        // saldirgana yoneliyorsa darbe ThreatBridge.ApplyHit icinde takas penceresi kadar ertelenir; o arada iki bicak gercekten
        // temas ederse (BladeClash.Resolve) Clash kazanir, etmezse darbe iner.
        GameObject attackerObject = attacker != null ? attacker.gameObject : null;

        // Temasin geldigi yon: bicak temas noktasi, yoksa govdenin vurus merkezine bakan noktasi, en son saldirgan.
        Vector2 approach = ContactApproach(hit, strikeOrigin, hasContact, contactPoint, attacker);
        Vector2 contact = (Vector2)hit.transform.position + approach;

        ParrySystem parry = hit.GetComponent<ParrySystem>();
        if (!unparryable && parry != null && parry.TryBlockMelee(contact, approach, attackerObject, id))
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

        ApplyResolvedHit(ref result, hit.gameObject, id, damage, attacker, onDeferredLanded, approach);
        return result;
    }

    /// <summary>
    /// Oyuncudan temasin geldigi yone birim vektor (V3 tasarim 3.2): temas noktasi (verildiyse; yoksa oyuncu govdesinin
    /// strikeOrigin'e en yakin noktasi) ile bicagin kaynagi (saldirgan, yoksa strikeOrigin) ActionRules.meleeContactWeight01
    /// ile birlesir (DefenseSector.BlendApproach). Temas oyuncunun merkezine dusuyorsa (vurus merkezi govdenin icinde) yalniz
    /// kaynak yonu kullanilir.
    /// </summary>
    public static Vector2 ContactApproach(Collider2D playerHit, Vector2 strikeOrigin, bool hasContact, Vector2 contactPoint,
        EnemyBase attacker)
    {
        Vector2 center = playerHit != null ? (Vector2)playerHit.transform.position : strikeOrigin;
        Vector2 c = Vector2.zero;
        if (hasContact) c = contactPoint - center;
        if (c.sqrMagnitude < 0.0025f && playerHit != null)
            c = playerHit.ClosestPoint(strikeOrigin) - center;
        Vector2 src = attacker != null ? (Vector2)attacker.transform.position - center : Vector2.zero;
        if (src.sqrMagnitude < 0.0025f) src = strikeOrigin - center;
        bool hasC = c.sqrMagnitude >= 0.0025f;
        bool hasS = src.sqrMagnitude >= 0.0025f;
        return DefenseSector.BlendApproach(hasC, c.x, c.y, hasS, src.x, src.y, CombatCore.Actions.Rules.meleeContactWeight01,
            out float ax, out float ay) ? new Vector2(ax, ay) : Vector2.zero;
    }

    // Hasar: hemen uygulanirsa damaged; takas icin ertelenirse pending ve isabet tepkisi geri cagriya kalir.
    private static void ApplyResolvedHit(ref EnemyPlayerHitResult result, GameObject player, int id, float damage, EnemyBase attacker,
        System.Action<EnemyPlayerHitResult> onDeferredLanded, Vector2 approach)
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
        bool accepted = ThreatBridge.ApplyHit(player, id, damage, attacker, approach, cb, out bool deferredHit);
        result.pending = accepted && deferredHit;
        result.damaged = accepted && !deferredHit;
        // V3: ayni temasta yonlu Gard / Perfect Kanli Kabul tehdidi kapattiysa cagiran bunu bilir (savurus kesilmez, tepki yok).
        ThreatRecord record = CombatCore.Threats.Get(id);
        if (record != null && record.outcome == ThreatOutcome.Guarded) result.guarded = true;
        else if (!accepted && record != null && record.outcome == ThreatOutcome.BloodAccepted) result.dodged = true;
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
            // Bicaksiz alan/govde vurusu yalniz kacinilir (V3: gardlanmaz, Kanli Kabul ile kabul edilmez).
            record.info.parryable = false;
            record.info.clashable = false;
            record.info.guardable = false;
            record.info.bloodAcceptable = false;
        }
        if (record != null && record.Defended && !record.TakesDamageThroughDefense)
        {
            result.guarded = record.outcome == ThreatOutcome.Guarded;
            result.dodged = !result.guarded;
            return result;
        }

        PlayerController playerController = hit.GetComponent<PlayerController>();
        result.playerController = playerController;
        if (ThreatBridge.TryDodge(playerController, id, false, attacker))
        {
            result.dodged = true;
            return result;
        }

        ApplyResolvedHit(ref result, hit.gameObject, id, damage, attacker, onDeferredLanded, Vector2.zero);
        return result;
    }
}
