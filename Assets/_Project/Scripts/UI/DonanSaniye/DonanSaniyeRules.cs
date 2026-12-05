using System;
using System.Collections.Generic;

// Dalga 3, Hat 3B: "donan saniye" baglamsal egitimi. Saf kurallar (Unity cagrisi yok; Tools/OmurgaHarness ile denenir).
// Belge: Docs/design/donan-saniye.md. Yeni bir tehdit ilk kez uyarisini verdiginde dunya kisa bir an durur, Ebe tehdidin
// isaretinin cevresine murekkeple bir halka cizer ve tek satirlik notunu yazar; not ayni anda defterdeki sayfaya da yazilir.
// Yeni oyun kurali yok: an yalniz mevcut uyariyi gosterir; zaman durdugu icin uyarinin adil suresinden bir sey eksilmez.

/// <summary>Bir anin tanimi: hangi tehdit, hangi cumle, hangi defter sayfasi ve "Dene".</summary>
public sealed class DonanSaniyeAn
{
    public string id;
    /// <summary>Kartin basligi (kisa ad: "Er", "Kizil Uyari").</summary>
    public string title;
    /// <summary>Tek satirlik not (kart ve defterdeki kenar notu ayni cumledir).</summary>
    public string line;
    /// <summary>Tehdidin sahibi bu tur olmali (EnemySO varlik adi); bos = her tur.</summary>
    public string enemyKey;
    /// <summary>Tehdit Parry'lenmez olmali (kizil) / Parry'lenir olmali (kart "Parry'le" diyorsa).</summary>
    public bool needUnparryable, needParryable;
    /// <summary>Tehdit mermi olmali / olmamali.</summary>
    public bool needProjectile, forbidProjectile;
    /// <summary>Alan tehdidi (patlama, yer vurusu) olmali / olmamali.</summary>
    public bool needArea, forbidArea;
    /// <summary>Sahibi Muhurlu elit olmali.</summary>
    public bool needSealed;
    /// <summary>Notun yazildigi defter sayfasi (TempoPediaCatalog kimligi).</summary>
    public string pageId;
    /// <summary>Sayfadaki "Dene" alistirmasi (bos = yok; Muhurlu elit Hub'da canlandirilamaz).</summary>
    public string trialId;

    /// <summary>Ayni tehdide birden cok an uyarsa ozel olan kazanir (Muhurlu elitin kizil darbesi kizil anini almaz).</summary>
    public int Specificity => (needSealed ? 4 : 0) + (string.IsNullOrEmpty(enemyKey) ? 0 : 2) + (needUnparryable || needParryable ? 1 : 0);
}

/// <summary>Tehdidin anin gordugu hali (Unity tarafi ThreatLedger kaydindan doldurur).</summary>
public struct DonanSaniyeTehdit
{
    public string ownerKey;
    public bool parryable;
    public bool projectile;
    public bool area;
    public bool sealedElite;
    /// <summary>Uyari ne kadar suredir acik (oyun saniyesi).</summary>
    public float age;
    /// <summary>Darbeye kalan sure (oyun saniyesi).</summary>
    public float timeToHit;
}

/// <summary>Sayilar (deneme degerleri; belge 4. bolum).</summary>
public struct DonanSaniyeAyar
{
    /// <summary>Butun oyun boyunca en cok an.</summary>
    public int maxMoments;
    /// <summary>Anlar yalniz bu kadar kosu bitene kadar (SaveData.totalRunsPlayed &lt; maxRuns): "ilk kosular".</summary>
    public int maxRuns;
    /// <summary>Bir kosuda en cok an.</summary>
    public int perRunCap;
    /// <summary>Iki an arasinda en az bu kadar gercek saniye (ayni odada ust uste durmasin).</summary>
    public float minGapSeconds;
    /// <summary>Bu turden bu kadar oldurmus oyuncu (eski kayit) o tehdidi biliyor sayilir; an gosterilmez.</summary>
    public int knownKills;
    /// <summary>Uyari en az bu kadar acik olmali (isaret ekranda gorunsun).</summary>
    public float minAge;
    /// <summary>Darbeye en az bu kadar kalmali (zaman donunce oyuncunun tepki payi olsun).</summary>
    public float minTimeLeft;
    /// <summary>An kendiliginden bu kadar gercek saniye surer.</summary>
    public float holdSeconds;
    /// <summary>Atlama bu kadar gercek saniyeden sonra kabul edilir (basili tus ani yutmasin).</summary>
    public float skipAfter;

    public static DonanSaniyeAyar Default => new DonanSaniyeAyar
    {
        maxMoments = 10, maxRuns = 5, perRunCap = 4, minGapSeconds = 25f, knownKills = 8,
        minAge = 0.12f, minTimeLeft = 0.18f, holdSeconds = 2.8f, skipAfter = 0.35f
    };
}

public static class DonanSaniyeRules
{
    /// <summary>Gosterilen anin bayragi (yeniden gostermeyi engeller; "Yeniden goster" bunu siler).</summary>
    public static string ShownFlag(string id) => "an.gosterildi:" + id;
    /// <summary>Bilinen tehdit (eski kayit): an gosterilmeden gecildi; sayilmaz, defter satiri yazilmaz.</summary>
    public static string KnownFlag(string id) => "an.bilinen:" + id;
    /// <summary>Defterdeki kenar notunun sayaci (PediaGate.Moment). Silinmez: yazilan satir defterde kalir.</summary>
    public static string LineKey(string id) => "an:" + id;
    /// <summary>Gosterilen an sayisi (tavan).</summary>
    public const string ShownCount = "an.sayac";
    /// <summary>"Ilk kosular" bu kosu sayisindan sayilir ("Yeniden goster" o anki kosu sayisini yazar).</summary>
    public const string RunBase = "an.kosu.taban";

    /// <summary>Anlarin sayildigi kosu sayisi: oynanan kosular eksi son "Yeniden goster" anindaki sayi.</summary>
    public static int RunsCounted(TempoPediaSaveState s, int runsPlayed) => Math.Max(0, runsPlayed - (s != null ? s.Count(RunBase) : 0));

    public const string Er = "er";
    public const string Atilgan = "atilgan";
    public const string Buyucu = "buyucu";
    public const string Kor = "kor";
    public const string Kizil = "kizil";
    public const string Nisanci = "nisanci";
    public const string Suikastci = "suikastci";
    public const string Ors = "ors";
    public const string Muhafiz = "muhafiz";
    public const string Muhurlu = "muhurlu";

    /// <summary>
    /// Anlar, ilk kosunun akisindaki ilk karsilasma sirasiyla (kosu-yapisi.md oda listesi; belge 3. bolum).
    /// Kartlar Turkce, kisa: once ne gordugun, sonra ne yapacagin.
    /// </summary>
    public static readonly DonanSaniyeAn[] Anlar =
    {
        new DonanSaniyeAn { id = Er, title = "Er", enemyKey = "Enemy_Melee", needParryable = true,
            line = "Kılıç kalkıyor. İndiği an Parry: açılan o olur, sen değil.",
            pageId = "dusman.Enemy_Melee", trialId = "temel.parry" },
        new DonanSaniyeAn { id = Atilgan, title = "Atılgan", enemyKey = "Enemy_Dasher", needParryable = true,
            line = "Mermi yolda. Değdiği an Parry: geri döner, sahibini bulur.",
            pageId = "dusman.Enemy_Dasher", trialId = "an.saptirma" },
        new DonanSaniyeAn { id = Buyucu, title = "Büyücü", enemyKey = "Enemy_Caster",
            line = "Çember dolunca büyü kopar. Gardı yok: dolmadan üstüne yürü.",
            pageId = "dusman.Enemy_Caster", trialId = "an.buyu" },
        new DonanSaniyeAn { id = Kor, title = "Kor", enemyKey = "Enemy_Kamikaze", needArea = true,
            line = "Kırmızı halka onun fitili. Halkanın dışına Dash at.",
            pageId = "dusman.Enemy_Kamikaze", trialId = "an.alan" },
        new DonanSaniyeAn { id = Kizil, title = "Kızıl Uyarı", needUnparryable = true, forbidArea = true, forbidProjectile = true,
            line = "Kızıl gelen Parry'lenmez. Yolundan Dash ile çık.",
            pageId = "mekanik.kizil", trialId = "an.kizil" },
        new DonanSaniyeAn { id = Nisanci, title = "Nişancı", enemyKey = "Enemy_Deadeye", needParryable = true,
            line = "Yerdeki çizgi merminin yolu. Çizgiden çık ya da Parry'le geri yolla.",
            pageId = "dusman.Enemy_Deadeye", trialId = "an.nisan" },
        new DonanSaniyeAn { id = Suikastci, title = "Suikastçı", enemyKey = "Enemy_Assassin", needParryable = true,
            line = "Görünmeyen göründü: atılmak üzere. Siluete dön, Parry'le.",
            pageId = "dusman.Enemy_Assassin", trialId = "an.suikast" },
        new DonanSaniyeAn { id = Ors, title = "Örs Parçası", enemyKey = "Enemy_OrsParcasi", needUnparryable = true,
            line = "Son ışık kızıl yandı: zincirin son darbesi Parry'lenmez. Dash ile çık.",
            pageId = "dusman.Enemy_OrsParcasi", trialId = "an.kizil" },
        new DonanSaniyeAn { id = Muhafiz, title = "Muhafız", enemyKey = "Enemy_Warden",
            line = "Kalkan önden geleni yutar. Yanına dolan: yandan denge çabuk kırılır.",
            pageId = "dusman.Enemy_Warden", trialId = "an.kalkan" },
        new DonanSaniyeAn { id = Muhurlu, title = "Mühürlü Elit", needSealed = true,
            line = "Başındaki mühür senin son armağanın. O güç şimdi onun elinde.",
            pageId = "dusman.muhurlu" },
    };

    public static DonanSaniyeAn Get(string id)
    {
        foreach (DonanSaniyeAn a in Anlar)
            if (a.id == id) return a;
        return null;
    }

    /// <summary>Tehdit bu ana uyuyor mu (isaret ekranda, tepki payi var mi ayrica: Ready).</summary>
    public static bool Matches(DonanSaniyeAn a, DonanSaniyeTehdit t)
    {
        if (a == null) return false;
        if (!string.IsNullOrEmpty(a.enemyKey) && a.enemyKey != t.ownerKey) return false;
        if (a.needUnparryable && t.parryable) return false;
        if (a.needParryable && !t.parryable) return false;
        if (a.needProjectile && !t.projectile) return false;
        if (a.forbidProjectile && t.projectile) return false;
        if (a.needArea && !t.area) return false;
        if (a.forbidArea && t.area) return false;
        if (a.needSealed && !t.sealedElite) return false;
        return true;
    }

    /// <summary>Uyari ekranda okunur ve darbeye tepki payi kaldi mi.</summary>
    public static bool Ready(DonanSaniyeTehdit t, DonanSaniyeAyar ayar)
    {
        return t.age >= ayar.minAge && t.timeToHit >= ayar.minTimeLeft;
    }

    /// <summary>Bu an artik gosterilmez mi (gosterildi ya da bilinen sayildi).</summary>
    public static bool Done(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return a == null || (s != null && (s.HasFlag(ShownFlag(a.id)) || s.HasFlag(KnownFlag(a.id))));
    }

    /// <summary>Eski kayit: bu turden yeterince olduren oyuncu tehdidi zaten biliyor.</summary>
    public static bool Known(DonanSaniyeAn a, TempoPediaSaveState s, DonanSaniyeAyar ayar)
    {
        if (a == null || s == null || string.IsNullOrEmpty(a.enemyKey) || ayar.knownKills <= 0) return false;
        return s.Count(PediaRules.KillKey(a.enemyKey)) >= ayar.knownKills;
    }

    /// <summary>
    /// Su an yeni bir an baslayabilir mi (tehditten bagimsiz kosullar): ayar acik, ilk kosular, toplam ve kosu tavani,
    /// son andan beri en az minGapSeconds.
    /// </summary>
    public static bool Eligible(bool enabled, TempoPediaSaveState s, DonanSaniyeAyar ayar, int runsPlayed, int shownThisRun,
        float secondsSinceLast)
    {
        if (!enabled || s == null) return false;
        if (RunsCounted(s, runsPlayed) >= Math.Max(1, ayar.maxRuns)) return false;
        if (s.Count(ShownCount) >= Math.Max(0, ayar.maxMoments)) return false;
        if (shownThisRun >= Math.Max(0, ayar.perRunCap)) return false;
        return secondsSinceLast < 0f || secondsSinceLast >= ayar.minGapSeconds;
    }

    /// <summary>
    /// Tehdide uyan, henuz gosterilmemis en ozel an (esitse listedeki sira). Bilinen tehdit (eski kayit) null doner;
    /// cagiran onu MarkKnown ile kapatir (KnownMatch).
    /// </summary>
    public static DonanSaniyeAn Pick(IList<DonanSaniyeAn> anlar, DonanSaniyeTehdit t, TempoPediaSaveState s, DonanSaniyeAyar ayar)
    {
        DonanSaniyeAn best = null;
        if (anlar == null) return null;
        foreach (DonanSaniyeAn a in anlar)
        {
            if (!Matches(a, t)) continue;
            if (best == null || a.Specificity > best.Specificity) best = a;
        }
        // En ozel an zaten gosterildiyse daha genel olana dusulmez: Muhurlu elitin kizil darbesi, Muhurlu ani bittikten
        // sonra da kizil anini tetiklemez (uyan tek an en ozel olandir; tehdit onun konusudur).
        if (best == null || Done(best, s) || Known(best, s, ayar)) return null;
        return best;
    }

    /// <summary>Tehdide uyan en ozel an bilinen (eski kayit) ve henuz kapanmamissa onu dondurur.</summary>
    public static DonanSaniyeAn KnownMatch(IList<DonanSaniyeAn> anlar, DonanSaniyeTehdit t, TempoPediaSaveState s, DonanSaniyeAyar ayar)
    {
        DonanSaniyeAn best = null;
        if (anlar == null) return null;
        foreach (DonanSaniyeAn a in anlar)
            if (Matches(a, t) && (best == null || a.Specificity > best.Specificity)) best = a;
        return best != null && !Done(best, s) && Known(best, s, ayar) ? best : null;
    }

    /// <summary>Gosterilen ani yazar: bayrak, tavan sayaci, defterdeki kenar notu. Ikinci cagri bir sey degistirmez.</summary>
    public static bool MarkShown(TempoPediaSaveState s, DonanSaniyeAn a)
    {
        if (s == null || a == null || !s.SetFlag(ShownFlag(a.id))) return false;
        s.Add(ShownCount);
        s.Raise(LineKey(a.id), 1);
        return true;
    }

    /// <summary>Bilinen tehdit: an kapanir, tavana sayilmaz; defter satiri yine yazilir (oyuncu onu biliyor).</summary>
    public static bool MarkKnown(TempoPediaSaveState s, DonanSaniyeAn a)
    {
        if (s == null || a == null || Done(a, s)) return false;
        s.SetFlag(KnownFlag(a.id));
        s.Raise(LineKey(a.id), 1);
        return true;
    }

    /// <summary>
    /// "Yeniden goster" (Ayarlar): gosterilen ve bilinen bayraklari ile tavan sayaci silinir, "ilk kosular" yeniden baslar
    /// (taban o anki kosu sayisi olur). Defterdeki kenar notlari kalir (yazilmis satir silinmez). Silinen an sayisini dondurur.
    /// </summary>
    public static int ResetShown(TempoPediaSaveState s, int runsPlayed)
    {
        if (s == null) return 0;
        s.Ensure();
        int n = s.flags.RemoveAll(f => f != null && (f.StartsWith("an.gosterildi:", StringComparison.Ordinal)
                                                     || f.StartsWith("an.bilinen:", StringComparison.Ordinal)));
        s.counts.RemoveAll(c => c != null && (c.id == ShownCount || c.id == RunBase));
        if (runsPlayed > 0) s.Add(RunBase, runsPlayed);
        return n;
    }

    /// <summary>
    /// Kartin ekrandaki yeri (ekran oraninda 0..1, y yukari). Saldiran dusman cogu zaman oyuncunun dibindedir: kart
    /// ikisini de ortmemeli. Sirayla denenir: tehdidin oyuncudan uzak yani, ikilinin alti, ustu, oyuncunun otesi.
    /// Ekrana sigan ve iki kutudan birine binmeyen ilk yer secilir; hicbiri olmazsa ilki ekrana kirpilir.
    /// Oyuncu bilinmiyorsa (px, py) tehdidin kendisi verilir; o zaman kart ekranin genis yanina acilir.
    /// </summary>
    public static void CardAnchor(float tx, float ty, float px, float py, float cardW, float cardH, float boxW, float boxH,
        float gap, out float x01, out float y01)
    {
        float hw = cardW * 0.5f, hh = cardH * 0.5f, gapY = gap * 1.78f;
        float mx = cardW * 0.5f + 0.02f, my = cardH * 0.5f + 0.03f;
        float side = Math.Abs(tx - px) > 0.01f ? Math.Sign(tx - px) : (tx < 0.5f ? 1f : -1f);
        float midX = (tx + px) * 0.5f;
        float[] cx =
        {
            tx + side * (boxW + gap + hw),
            midX,
            midX,
            side > 0f ? Math.Min(tx, px) - boxW - gap - hw : Math.Max(tx, px) + boxW + gap + hw,
        };
        float[] cy =
        {
            ty + 0.04f,
            Math.Min(ty, py) - boxH - gapY - hh,
            Math.Max(ty, py) + boxH + gapY + hh,
            (ty + py) * 0.5f + 0.04f,
        };
        for (int i = 0; i < cx.Length; i++)
        {
            float x = Math.Max(mx, Math.Min(1f - mx, cx[i])), y = Math.Max(my, Math.Min(1f - my, cy[i]));
            if (Covers(x, y, hw, hh, tx, ty, boxW, boxH) || Covers(x, y, hw, hh, px, py, boxW, boxH)) continue;
            x01 = x;
            y01 = y;
            return;
        }
        x01 = Math.Max(mx, Math.Min(1f - mx, cx[0]));
        y01 = Math.Max(my, Math.Min(1f - my, cy[0]));
    }

    private static bool Covers(float x, float y, float hw, float hh, float bx, float by, float bw, float bh)
    {
        return Math.Abs(x - bx) < hw + bw && Math.Abs(y - by) < hh + bh;
    }
}
