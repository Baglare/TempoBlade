using System;

/// <summary>
/// Yanki (StrikeEcho) icin saf kurallar: kacinci saldirinin yankilanacagi ve yankinin zamani. Mühürlü elitin Yankı Korosu
/// mührü (her 3. saldiri 0,5 sn sonra) ve 3F'de Heroine'in yedinci formu (vurus + 0,3 sn sonra yankisi) ayni kurali kullanir.
/// Adalet: yankinin gecikmesi adil uyari tabanindan kisa olamaz (yanki asil vurusun yerinde, gorunur isaretle gelir).
/// </summary>
public sealed class StrikeEchoCadence
{
    private int every;
    private int count;

    /// <param name="every">Her kacinci saldiri yankilanir (1 = her saldiri; 0 ya da eksi = hic).</param>
    public StrikeEchoCadence(int every)
    {
        this.every = every;
    }

    public int Every => every;
    /// <summary>Son yankidan beri sayilan saldiri.</summary>
    public int Count => count;

    /// <summary>Bir saldiri tamamlandi: bu saldiri yankilanacak mi.</summary>
    public bool Next()
    {
        if (every <= 0) return false;
        count++;
        if (count < every) return false;
        count = 0;
        return true;
    }

    public void Reset() => count = 0;

    /// <summary>Yankinin gecikmesi: istenen sure, ama adil uyari tabanindan kisa degil.</summary>
    public static float FairDelay(float requested, float minWindup)
    {
        return Math.Max(requested, Math.Max(0.05f, minWindup));
    }

    /// <summary>Yay icinde mi (yanki dilimi): merkezden uzaklik erisim+pay icinde ve aci yarim yayin icinde.</summary>
    public static bool InsideSector(float ox, float oy, float aimX, float aimY, float reach, float arcDegrees, float px, float py, float slack)
    {
        float dx = px - ox, dy = py - oy;
        float d = (float)Math.Sqrt(dx * dx + dy * dy);
        if (d > reach + slack) return false;
        if (arcDegrees >= 359f || d < 1e-4f) return true;
        float al = (float)Math.Sqrt(aimX * aimX + aimY * aimY);
        if (al < 1e-4f) return true;
        float cos = (dx * aimX + dy * aimY) / (d * al);
        float half = arcDegrees * 0.5f * (float)(Math.PI / 180.0);
        // Yakin mesafede govde payi: merkezin dibindeki oyuncu yayin kenarinda da sayilir.
        if (d <= slack) return true;
        return cos >= Math.Cos(half) - 1e-4f;
    }
}
