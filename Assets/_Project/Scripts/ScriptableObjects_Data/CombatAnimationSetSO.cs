using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Kilic carpismasinda (ve benzeri kesilmelerde) bir tarafin verdigi tepki.</summary>
public enum ClashReaction
{
    None = 0,
    /// <summary>Bicak geldigi yone geri seker; govde geriye yaslanir.</summary>
    RecoilBack = 1,
    /// <summary>Bicak karakterin soluna savrulur, govde sola doner.</summary>
    RecoilLeft = 2,
    /// <summary>Bicak karakterin sagina savrulur, govde saga doner.</summary>
    RecoilRight = 3,
    /// <summary>Bicak asagi bastirilir, govde one egilir.</summary>
    BladeDown = 4,
    /// <summary>Bicak yukari firlar, gogus acilir.</summary>
    BladeUp = 5,
    /// <summary>Bicaklar kilitlenir; one yuklenip iter.</summary>
    Bind = 6,
    /// <summary>Darbeyi ustun gelerek surdurur (vurusun devami, kisa one hamle).</summary>
    FollowThrough = 7,
    /// <summary>Agir darbeyle sarsilip geri savrulur.</summary>
    Stagger = 8
}

/// <summary>Durus katmani klibinin isi (tb.stance/1 "kind").</summary>
public enum StanceKind
{
    /// <summary>Bekleme dongusu.</summary>
    Idle = 0,
    /// <summary>Kosu dongusu (strideSpeed ile hiza esitlenir).</summary>
    Run = 1,
    Parry = 2,
    Dash = 3,
    Hit = 4,
    /// <summary>Gard / savunma durusu.</summary>
    Guard = 5,
    /// <summary>Agir sendeleme.</summary>
    Stagger = 6,
    /// <summary>Sprint dongusu; kosuyla ayni evrede karisir (tb.stance/1 "sprint", strideSpeed zorunlu).</summary>
    Sprint = 7,
    /// <summary>Hizli sprint dongusu; sprintle ayni evrede karisir (tb.stance/1 "sprintFast", strideSpeed zorunlu).</summary>
    SprintFast = 8,
    /// <summary>Yuruyus dongusu; kosuyla temas pencerelerinden eslenir (tb.stance/1 "walk", strideSpeed zorunlu).</summary>
    Walk = 9,
    /// <summary>Yuruyusle kosu arasi genisse hizli yuruyus (tb.stance/1 "walkFast", strideSpeed zorunlu).</summary>
    WalkFast = 10
}

/// <summary>Bir silah turunun ya da dusmanin durus katmani klibi (yalniz dilim setlerinde dolu).</summary>
[Serializable]
public class StanceAnimationEntry
{
    public StanceKind kind = StanceKind.Idle;
    [Tooltip("Yalnizca bu bireysel silah icin (animasyon anahtari). Bos = turun hepsi.")]
    public string weaponKey = "";
    public AnimationClip clip;
    [Tooltip("Klibin hizina ek carpan.")]
    public float speed = 1f;
    [Tooltip("Kosu: klibin normal hizda kaydigi zemin hizi (m/sn, manifestteki strideSpeed). Ayak kaymasini bu onler.")]
    public float strideSpeed = 4f;
    [Tooltip("Adim donguleri: sol ayagin temas penceresi (0-1, basis ve kalkis; manifestteki contacts / frameCount). Bos (0,0) = yok.")]
    public Vector2 contactLeft;
    [Tooltip("Adim donguleri: sag ayagin temas penceresi (0-1). Dongu basindan gecen pencerede basis > kalkis.")]
    public Vector2 contactRight;
}

/// <summary>
/// Baglamsal savunma klibi (yol haritasi 2D): Parry / Kusursuz Parry / saptirma / Kanli Kabul tuttugu an oynar. Anahtar
/// DefenseAnimationMatch hareket adidir ("Parry_RTL"); hangi baglamin hangi hareketi alacagi kutuphanenin kurallarindadir.
/// </summary>
[Serializable]
public class DefenseAnimationEntry
{
    [Tooltip("Hareket adi (Parry_RTL, Parry_LTR, Parry_Thrust, Parry_Overhead, Parry_Heavy, BloodAccept_Slam).")]
    public string move = "";
    [Tooltip("Yalnizca bu bireysel silah icin (animasyon anahtari). Bos = turun hepsi.")]
    public string weaponKey = "";
    public AnimationClip clip;
    [Tooltip("Klibin hizina ek carpan (kural suresine sigmazsa surucu ayrica hizlandirir).")]
    public float speed = 1f;
    [Tooltip("Karsilama bolumunun bittigi an (0-1): bu ana kadar olan kisim kural suresine sigar, sonrasi durusa donus.")]
    [Range(0.05f, 1f)] public float activeEnd01 = 0.6f;
    [Tooltip("Temas (anahtar) pozunun ani (0-1). Kusursuz Parry'de karsilama kural suresine sigmazsa klip buradan baslar.")]
    [Range(0f, 1f)] public float keyPose01 = 0f;
}

/// <summary>Bir saldiri hareketinin klibi.</summary>
[Serializable]
public class AttackAnimationEntry
{
    public AttackMotion motion = AttackMotion.SlashRightToLeft;
    [Tooltip("Yalnizca bu kimlikli saldiri icin (dusman: 'cleave', 'stab'...). Bos = bu hareketin hepsi.")]
    public string attackId = "";
    [Tooltip("Yalnizca bu kombo adimi icin (0 tabanli). -1 = hepsi.")]
    public int comboStep = -1;
    public AnimationClip clip;
    [Tooltip("Klibin hizina ek carpan.")]
    public float speed = 1f;
    [Tooltip("Klipte darbenin geldigi an (0-1). Saldiri suresi buna gore hizalanir.")]
    [Range(0.05f, 0.95f)] public float impactNormalized = 0.45f;
}

/// <summary>Bir carpisma/kesilme tepkisinin klibi (yoksa prosedurel poz kullanilir).</summary>
[Serializable]
public class ReactionAnimationEntry
{
    public ClashReaction reaction = ClashReaction.RecoilBack;
    public AnimationClip clip;
    public float speed = 1f;
    [Tooltip("Klip varken prosedurel pozun ne kadari eklensin (0 = hic).")]
    [Range(0f, 1f)] public float proceduralBlend = 0.35f;
}

/// <summary>
/// Bir silah turunun (kahraman) ya da bir dusman tipinin dovus animasyon seti.
/// Klipler Humanoid olmalidir; ayni set farkli Humanoid modellerde calisir.
/// Eksik hareketler icin en yakin hareketin klibi, o da yoksa Animator Controller'daki
/// genel saldiri durumu kullanilir; yani set bos olsa da oyun calisir.
/// </summary>
[CreateAssetMenu(fileName = "CombatAnimationSet", menuName = "TempoBlade/Animasyon/Dovus Animasyon Seti")]
public class CombatAnimationSetSO : ScriptableObject
{
    [Tooltip("Aciklama (yalnizca editor icin).")]
    public string label;
    public List<AttackAnimationEntry> attacks = new List<AttackAnimationEntry>();
    public List<ReactionAnimationEntry> reactions = new List<ReactionAnimationEntry>();
    [Tooltip("Durus katmani klipleri (bekleme, kosu, Parry, atilma, darbe...). Yalniz dilimin kendi setlerinde doldurulur; ortak setlerde bostur.")]
    public List<StanceAnimationEntry> stances = new List<StanceAnimationEntry>();
    [Tooltip("Baglamsal savunma klipleri (2D). Bos = her savunmada genel Parry klibi.")]
    public List<DefenseAnimationEntry> defenses = new List<DefenseAnimationEntry>();

    /// <summary>Savunma hareketinin klibi: once bireysel silah anahtari, sonra turun geneli. Yoksa null (genel Parry).</summary>
    public DefenseAnimationEntry FindDefense(string move, string weaponKey = null)
    {
        DefenseAnimationEntry generic = null;
        if (defenses == null || string.IsNullOrEmpty(move)) return null;
        for (int i = 0; i < defenses.Count; i++)
        {
            var e = defenses[i];
            if (e == null || e.clip == null || !string.Equals(e.move, move, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrEmpty(e.weaponKey)) { if (generic == null) generic = e; }
            else if (string.Equals(e.weaponKey, weaponKey, StringComparison.OrdinalIgnoreCase)) return e;
        }
        return generic;
    }

    /// <summary>Durus klibi: once bireysel silah anahtari, sonra turun genel klibi. Yoksa null (mevcut davranis).</summary>
    public StanceAnimationEntry FindStance(StanceKind kind, string weaponKey = null)
    {
        StanceAnimationEntry generic = null;
        if (stances == null) return null;
        for (int i = 0; i < stances.Count; i++)
        {
            var e = stances[i];
            if (e == null || e.clip == null || e.kind != kind) continue;
            if (string.IsNullOrEmpty(e.weaponKey)) { if (generic == null) generic = e; }
            else if (string.Equals(e.weaponKey, weaponKey, StringComparison.OrdinalIgnoreCase)) return e;
        }
        return generic;
    }

    /// <summary>
    /// En iyi eslesen saldiri klibi. Oncelik: ayni hareket + kimlik + kombo adimi &gt; ayni hareket &gt; yakin hareket.
    /// Ayni puanda birden cok klip varsa <paramref name="variant"/> ile sirayla secilir.
    /// </summary>
    public AttackAnimationEntry FindAttack(AttackMotion motion, string attackId, int comboStep, int variant = 0)
    {
        AttackAnimationEntry best = null;
        int bestScore = int.MinValue, ties = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            int seen = 0;
            for (int i = 0; i < attacks.Count; i++)
            {
                var e = attacks[i];
                if (e == null || e.clip == null) continue;
                int score = Score(e, motion, attackId, comboStep);
                if (score == int.MinValue) continue;
                if (pass == 0)
                {
                    if (score > bestScore) { bestScore = score; ties = 1; }
                    else if (score == bestScore) ties++;
                }
                else if (score == bestScore)
                {
                    if (seen == Mathf.Abs(variant) % Mathf.Max(1, ties)) return e;
                    seen++;
                    best = e;
                }
            }
        }
        return best;
    }

    private static int Score(AttackAnimationEntry e, AttackMotion motion, string attackId, int comboStep)
    {
        int score;
        if (e.motion == motion) score = 100;
        else
        {
            int near = Nearness(e.motion, motion);
            if (near <= 0) return int.MinValue;
            score = near;
        }

        if (!string.IsNullOrEmpty(e.attackId))
        {
            if (!string.Equals(e.attackId, attackId, StringComparison.OrdinalIgnoreCase)) return int.MinValue;
            score += 50;
        }

        if (e.comboStep >= 0)
        {
            if (e.comboStep != comboStep) return int.MinValue;
            score += 20;
        }

        return score;
    }

    /// <summary>Klibi olmayan hareket icin hangi hareketin klibi ne kadar uygun (0 = uygun degil).</summary>
    private static int Nearness(AttackMotion have, AttackMotion want)
    {
        switch (want)
        {
            case AttackMotion.Slam:
            case AttackMotion.Overhead:
                if (have == AttackMotion.Overhead || have == AttackMotion.Slam) return 60;
                return AttackMotionUtility.IsHorizontal(have) ? 10 : 0;
            case AttackMotion.Rising:
                if (have == AttackMotion.SlashLeftToRight) return 50;
                return have == AttackMotion.SlashRightToLeft ? 30 : 0;
            case AttackMotion.Thrust:
            case AttackMotion.Lunge:
                if (have == AttackMotion.Thrust || have == AttackMotion.Lunge) return 60;
                return have == AttackMotion.SlashRightToLeft ? 20 : (have == AttackMotion.SlashLeftToRight ? 10 : 0);
            case AttackMotion.Spin:
                return AttackMotionUtility.IsHorizontal(have) ? 40 : 0;
            case AttackMotion.Bash:
                return have == AttackMotion.SlashLeftToRight ? 30 : (have == AttackMotion.SlashRightToLeft ? 20 : 0);
            case AttackMotion.Cast:
            case AttackMotion.Shot:
                if (have == AttackMotion.Cast || have == AttackMotion.Shot) return 60;
                return have == AttackMotion.Thrust ? 30 : (have == AttackMotion.SlashRightToLeft ? 10 : 0);
            case AttackMotion.SlashRightToLeft:
            case AttackMotion.SlashLeftToRight:
                return AttackMotionUtility.IsHorizontal(have) ? 40 : (have == AttackMotion.Overhead ? 10 : 0);
            default:
                return AttackMotionUtility.IsHorizontal(have) ? 10 : 0;
        }
    }

    public ReactionAnimationEntry FindReaction(ClashReaction reaction)
    {
        for (int i = 0; i < reactions.Count; i++)
            if (reactions[i] != null && reactions[i].reaction == reaction && reactions[i].clip != null)
                return reactions[i];
        return null;
    }
}
