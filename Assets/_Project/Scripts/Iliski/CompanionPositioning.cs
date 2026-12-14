using System;

/// <summary>Saf 2B nokta (oyun duzlemi XY); Unity'siz harness ayni kurali okusun diye.</summary>
public struct CompanionPoint
{
    public float x, y;
    public CompanionPoint(float x, float y) { this.x = x; this.y = y; }
    public float Length => (float)Math.Sqrt(x * x + y * y);
    public static CompanionPoint operator +(CompanionPoint a, CompanionPoint b) => new CompanionPoint(a.x + b.x, a.y + b.y);
    public static CompanionPoint operator -(CompanionPoint a, CompanionPoint b) => new CompanionPoint(a.x - b.x, a.y - b.y);
    public static CompanionPoint operator *(CompanionPoint a, float k) => new CompanionPoint(a.x * k, a.y * k);
    public static float Distance(CompanionPoint a, CompanionPoint b) => (a - b).Length;

    public CompanionPoint Normalized(CompanionPoint fallback)
    {
        float l = Length;
        return l > 1e-4f ? new CompanionPoint(x / l, y / l) : fallback;
    }

    public CompanionPoint Rotated(float degrees)
    {
        double r = degrees * Math.PI / 180.0;
        float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
        return new CompanionPoint(x * c - y * s, x * s + y * c);
    }
}

/// <summary>
/// M19 (S04 B, kullanici karari 2026-12-13): yoldaslarin rol bazli konumlanmasi. Eskiden uc yoldas da oyuncuya sabit bir
/// ofsetle her kare yapisiyordu (Elyra +1,8/+1,6; Ozan -1,6/+1,2; Lilith -1,4/-0,9): oyuncu ne yaparsa ayni sekli ayni
/// mesafede tekrar eden, dusmana bakmayan "kisa cember" hareketi. Simdi her rol savasin geometrisine gore bir YER secer:
///  - Elyra (arka hat bicakci): oyuncunun ARKASINDA, odaktaki dusman-oyuncu ekseninden yana kayik bir atis yeri; odaga
///    en cok atis menzilinin gerisinde (oyuncu onu siper eder, bicak hatti oyuncunun govdesinden gecmez).
///  - Lilith (bitirici): odaktaki dusmanin YANINDA, oyuncunun karsi kanadinda (kiskac); acilan dusmana bir adimda gider.
///  - Ozan (hafif destek): oyuncuyla tehdidin agirlik merkezi arasinda DEGIL, oyuncunun gerisinde, yanda; sarki mesafesi.
/// Kipirtiyi kesen iki kural: yer en erken RepostInterval'da bir ve en az RepostMinShift farkla degisir (oyuncunun her
/// adimini kopyalamaz); varis hizi mesafeyle azalir ve olu bolgede durur (hedefte titremez). Odak yoksa eski dinlenme
/// ofsetleri kullanilir (rolun kimligi ayni). Yerin yurunebilirligi calisma katmaninda denetlenir (CompanionAgent).
/// Sayilar gorunum/konum ayaridir; hasar, menzil, bekleme ve odul degismez.
/// </summary>
public static class CompanionPositioning
{
    public const float ElyraBackDistance = 2.6f;
    public const float ElyraSideDegrees = 35f;
    /// <summary>Bicak menzili 11; atis yeri odaga en cok bu kadar (pay).</summary>
    public const float ElyraMaxToFocus = 9f;
    public const float LilithFlankDistance = 1.8f;
    public const float LilithFlankDegrees = 75f;
    /// <summary>Lilith'in bitirme icin dusmanin yanina vardigi nokta (eskiden sabit -0,9/+0,2).</summary>
    public const float LilithStrikeDistance = 0.9f;
    public const float OzanShelterDistance = 2.0f;
    public const float OzanSideDegrees = 55f;
    public const float RepostInterval = 0.6f;
    public const float RepostMinShift = 0.9f;
    /// <summary>Istenen yer bu kadar kayarsa (oyuncu atildi, odak degisti) aralik beklenmez.</summary>
    public const float RepostUrgentShift = 3.5f;
    public const float ArriveDeadZone = 0.25f;
    public const float ArriveGain = 3f;

    /// <summary>Odak yokken dinlenme ofseti (eski sabit ofsetler: rolun yeri tanidik kalir).</summary>
    public static CompanionPoint IdleOffset(CompanionRole role)
    {
        switch (role)
        {
            case CompanionRole.Bitirici: return new CompanionPoint(-1.4f, -0.9f);
            case CompanionRole.HafifDestek: return new CompanionPoint(-1.6f, 1.2f);
            default: return new CompanionPoint(1.8f, 1.6f);
        }
    }

    public static float MaxSpeed(CompanionRole role)
    {
        switch (role)
        {
            case CompanionRole.Bitirici: return 6.5f;
            case CompanionRole.HafifDestek: return 4.6f;
            default: return 5.2f;
        }
    }

    /// <summary>
    /// Kanat: yoldas eksenin hangi yanindaysa o yan (+1 / -1); yer degisirken oyuncunun ya da dusmanin icinden gecmesin.
    /// Eksen: from -> to; tam eksen ustunde +1.
    /// </summary>
    public static int SideOf(CompanionPoint from, CompanionPoint to, CompanionPoint me)
    {
        CompanionPoint a = to - from, b = me - from;
        float cross = a.x * b.y - a.y * b.x;
        return cross < 0f ? -1 : 1;
    }

    /// <summary>
    /// Rolun istedigi yer. hasFocus: odak (Elyra/Lilith: hedef dusman, Ozan: tehdidin agirlik merkezi). side: +1/-1 kanat.
    /// </summary>
    public static CompanionPoint Post(CompanionRole role, CompanionPoint player, bool hasFocus, CompanionPoint focus, int side)
    {
        if (!hasFocus) return player + IdleOffset(role);
        float s = side < 0 ? -1f : 1f;
        switch (role)
        {
            case CompanionRole.Bitirici:
            {
                CompanionPoint axis = (focus - player).Normalized(new CompanionPoint(1f, 0f));
                return focus + axis.Rotated(s * LilithFlankDegrees) * LilithFlankDistance;
            }
            case CompanionRole.HafifDestek:
            {
                CompanionPoint back = (player - focus).Normalized(new CompanionPoint(-1f, 0f));
                return player + back.Rotated(s * OzanSideDegrees) * OzanShelterDistance;
            }
            default:
            {
                CompanionPoint back = (player - focus).Normalized(new CompanionPoint(-1f, 0f));
                CompanionPoint post = player + back.Rotated(s * ElyraSideDegrees) * ElyraBackDistance;
                CompanionPoint fromFocus = post - focus;
                if (fromFocus.Length > ElyraMaxToFocus) post = focus + fromFocus.Normalized(back) * ElyraMaxToFocus;
                return post;
            }
        }
    }

    /// <summary>Lilith'in bitirme icin vardigi nokta: dusmanin oyuncuya gore kanadi (sabit ofset yerine).</summary>
    public static CompanionPoint StrikeSpot(CompanionPoint enemy, CompanionPoint player, int side)
    {
        CompanionPoint axis = (enemy - player).Normalized(new CompanionPoint(1f, 0f));
        return enemy + axis.Rotated((side < 0 ? -1f : 1f) * LilithFlankDegrees) * LilithStrikeDistance;
    }

    /// <summary>Yeni yer kabul edilir mi (kipirti kesici). hasPost false ise her zaman.</summary>
    public static bool ShouldRepost(bool hasPost, float now, float postedAt, CompanionPoint current, CompanionPoint wanted)
    {
        if (!hasPost) return true;
        float shift = CompanionPoint.Distance(current, wanted);
        if (shift >= RepostUrgentShift) return true;
        return now - postedAt >= RepostInterval && shift >= RepostMinShift;
    }

    /// <summary>Varis hizi: olu bolgede 0, yaklastikca yavaslar, rolun azami hiziyla sinirli.</summary>
    public static float ArriveSpeed(float distance, float maxSpeed)
    {
        if (distance <= ArriveDeadZone) return 0f;
        return Math.Min(maxSpeed, (distance - ArriveDeadZone) * ArriveGain + 0.8f);
    }
}
