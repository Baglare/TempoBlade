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
    /// <summary>Uyari en az bu kadar acik olmali (isaret ekranda gorunsun).</summary>
    public float minAge;
    /// <summary>Darbeye en az bu kadar kalmali (zaman donunce oyuncunun tepki payi olsun).</summary>
    public float minTimeLeft;
    /// <summary>Otomatik ilerlemede (K59; Ayarlar) an kendiliginden bu kadar gercek saniye surer. Elle ilerlemede sure yok.</summary>
    public float holdSeconds;
    /// <summary>
    /// Devam girdisi korumasi (gercek saniye): an acildiktan (ya da dovusten tasan son yeni basistan) sonra bu kadar
    /// sessizlik olmadan basis sayilmaz; metni tamamlayan basisla kapatan basis arasinda da en az bu kadar olmali.
    /// </summary>
    public float skipAfter;
    /// <summary>Not bu kadar gercek saniye sonra yazilmaya baslar ve bu kadar surede harf harf yazilir.</summary>
    public float typeStart;
    public float typeSeconds;

    public static DonanSaniyeAyar Default => new DonanSaniyeAyar
    {
        maxMoments = 10, maxRuns = 5, perRunCap = 4, minGapSeconds = 25f,
        minAge = 0.12f, minTimeLeft = 0.18f, holdSeconds = 2.8f, skipAfter = 0.35f, typeStart = 0.3f, typeSeconds = 0.55f
    };
}

/// <summary>Bir karede anin ilerleme karari (K59).</summary>
public enum DonanSaniyeAdim
{
    Yok = 0,
    /// <summary>Not yazilirken gelen ilk bilincli girdi: yazi tamamlanir, an surer.</summary>
    MetniTamamla = 1,
    /// <summary>Yazi tamamken gelen ayri bilincli girdi: an kapanir.</summary>
    Kapat = 2,
    /// <summary>Yalniz otomatik ilerleme: okuma suresi doldu, an kendiliginden kapanir.</summary>
    SureDoldu = 3,
}

/// <summary>
/// K59 (kullanici karari 2026-12-08): anin ilerlemesi. Varsayilan ELLE: an sure dolunca kapanmaz; not yazilirken ilk
/// bilincli devam girdisi yaziyi tamamlar, sonraki AYRI bilincli girdi kapatir. Otomatik ilerleme istege baglidir
/// (Ayarlar): ayni girdi kurali gecerlidir, ayrica okuma suresi (holdSeconds) dolunca an kendiliginden kapanir.
/// "Bilincli" girdi: YENI bir basis (basili tutulan tus saymaz; cagiran tus bazinda basis kenari verir) ve dovusten tasan
/// basislarin devami degil: an acildiktan sonra skipAfter kadar hic yeni basis olmamissa an "silahlanir"; o zamana kadar
/// gelen her basis (saldiri tusuna art arda basan oyuncu) sayilmaz ve sessizligi yeniden baslatir. Saf: Unity cagrisi yok.
/// </summary>
public sealed class DonanSaniyeAkis
{
    /// <summary>Dovusten tasan basislar bitti: bundan sonraki yeni basis bilincli sayilir.</summary>
    public bool Armed { get; private set; }
    /// <summary>Oyuncu yaziyi girdiyle tamamladi (yazi suresi beklenmez).</summary>
    public bool TextForced { get; private set; }
    private float lastEdge;
    private float lastAccepted = -1f;

    public void Reset()
    {
        Armed = false;
        TextForced = false;
        lastEdge = 0f;
        lastAccepted = -1f;
    }

    /// <summary>Not su an tamamen yazili mi (kendi suresinde ya da girdiyle).</summary>
    public bool TextComplete(float t, DonanSaniyeAyar ayar) => TextForced || DonanSaniyeRules.TypeProgress(t, ayar) >= 1f;

    /// <param name="t">An baslayali gecen gercek saniye.</param>
    /// <param name="pressed">Bu karede YENI basilan bir devam girdisi var mi (basili tutulan tus false).</param>
    /// <param name="auto">Otomatik ilerleme acik mi.</param>
    public DonanSaniyeAdim Step(float t, bool pressed, bool auto, DonanSaniyeAyar ayar)
    {
        float guard = Math.Max(0f, ayar.skipAfter);
        if (!Armed && t - lastEdge >= guard) Armed = true;
        if (pressed)
        {
            if (!Armed) lastEdge = t; // dovusten tasan basis: sayilmaz, sessizlik yeniden baslar
            else if (lastAccepted < 0f || t - lastAccepted >= guard)
            {
                if (TextComplete(t, ayar)) return DonanSaniyeAdim.Kapat;
                TextForced = true;
                lastAccepted = t;
                return DonanSaniyeAdim.MetniTamamla;
            }
        }
        return auto && t >= DonanSaniyeRules.AutoHold(ayar) ? DonanSaniyeAdim.SureDoldu : DonanSaniyeAdim.Yok;
    }
}

/// <summary>
/// K60: "ogrenildi" esikleri, an basina: o anin tehdidine karsi dovuste verilen dogru karsilik sayisi (hangi olgunun
/// sayildigi anin kendi "Dene" alistirmasindan gelir: DonanSaniyeRules.SuccessCounts). KULLANICI ONAYI BEKLIYOR: karar
/// (2026-12-08) kesin sayilari secmedi. Buradaki degerler guvenli oneridir: ayni mekanigin "Dene" hedefiyle ayni sayi.
/// Tek yer burasidir; 0 = bu anin basari olgusu yok (ogrenildi sayilamaz).
/// </summary>
public static class DonanSaniyeOgrenmeEsik
{
    public const int Er = 3;        // Er'in darbesini Parry / Kusursuz Parry
    public const int Atilgan = 2;   // Atilganin mermisini saptirip isabet ettirme
    public const int Buyucu = 2;    // Buyucunun buyusunu saptirip isabet ettirme
    public const int Kor = 2;       // Kor'un patlamasindan Dash ile cikma
    public const int Kizil = 2;     // Parry'lenmez yakin darbeden Dash
    public const int Nisanci = 2;   // Nisancinin atisindan kacma ya da saptirma
    public const int Suikastci = 2; // Suikastcinin atilmasini Parry
    public const int Ors = 2;       // Ors'un kizil darbesinden Dash
    public const int Muhafiz = 1;   // Muhafizin dengesini kirma
    public const int Muhurlu = 0;   // bilgi ani: basari olgusu yok

    public static int Of(string id)
    {
        switch (id)
        {
            case DonanSaniyeRules.Er: return Er;
            case DonanSaniyeRules.Atilgan: return Atilgan;
            case DonanSaniyeRules.Buyucu: return Buyucu;
            case DonanSaniyeRules.Kor: return Kor;
            case DonanSaniyeRules.Kizil: return Kizil;
            case DonanSaniyeRules.Nisanci: return Nisanci;
            case DonanSaniyeRules.Suikastci: return Suikastci;
            case DonanSaniyeRules.Ors: return Ors;
            case DonanSaniyeRules.Muhafiz: return Muhafiz;
            default: return 0;
        }
    }
}

public static class DonanSaniyeRules
{
    /// <summary>Gosterilen anin bayragi (yeniden gostermeyi engeller; "Yeniden goster" bunu siler).</summary>
    public static string ShownFlag(string id) => "an.gosterildi:" + id;
    /// <summary>
    /// An gosterilmeden kapandi; tavana sayilmaz, defter notu sessizce yazilir. Bugun yalniz ogrenilmis tehdit icin yazilir
    /// (K60: LearnedCloses). Eski kayitta ayni bayrak "turden 8 oldurme" ile yazilmisti: o kayitlarda an kapali KALIR
    /// (surpriz donma yok) ama ne "gosterildi" ne "ogrenildi" okunur; basari sayaci yoksa basari uydurulmaz.
    /// </summary>
    public static string KnownFlag(string id) => "an.bilinen:" + id;
    /// <summary>K60 "karsilasildi": bu anin tehdidi oyuncuya karsi gercekten cozuldu (savunuldu ya da isabet etti).</summary>
    public static string EncounterFlag(string id) => "an.karsilasildi:" + id;
    /// <summary>K60 "ogrenildi" sayaci: bu anin tehdidine karsi dovuste verilen dogru karsilik (DonanSaniyeOgrenmeEsik).</summary>
    public static string SuccessKey(string id) => "an.basari:" + id;
    /// <summary>
    /// Oyuncu "Yeniden goster" dedi: ogrenilmis tehdidin ani da yeniden gosterilir (ogrenme ani sessizce kapatmaz).
    /// "Ogrenildi" bilgisi silinmez; yalniz otomatik kapatma durur.
    /// </summary>
    public const string ReteachFlag = "an.yeniden";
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

    /// <summary>Bu an artik kendiliginden gosterilmez mi (gosterildi ya da gosterilmeden kapandi).</summary>
    public static bool Done(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return a == null || (s != null && (s.HasFlag(ShownFlag(a.id)) || s.HasFlag(KnownFlag(a.id))));
    }

    // ---------------------------------------------------------------- K60: karsilasildi / gosterildi / ogrenildi

    /// <summary>Sayfasi bu olan an (her sayfada en cok bir an vardir); yoksa null.</summary>
    public static DonanSaniyeAn ForPage(string pageId)
    {
        if (string.IsNullOrEmpty(pageId)) return null;
        foreach (DonanSaniyeAn a in Anlar)
            if (a.pageId == pageId) return a;
        return null;
    }

    /// <summary>
    /// "Karsilasildi": oyuncu bu tehdidi gordu. Kanit: tehdidin cozulmesi (EncounterFlag), anin gosterilmesi ya da
    /// gosterilmeden kapanmasi, turun defterde gorulmus ya da oldurulmus olmasi (eski kayit dahil; oldurme yalniz bunu
    /// kanitlar), Muhurlu elit icin ilk muhurlu elitin gorulmesi. Ogrenmeyi GOSTERMEZ.
    /// </summary>
    public static bool Encountered(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        if (a == null || s == null) return false;
        if (s.HasFlag(EncounterFlag(a.id)) || s.HasFlag(ShownFlag(a.id)) || s.HasFlag(KnownFlag(a.id))) return true;
        if (a.needSealed) return s.HasFlag(PediaRules.SealedEliteFlag);
        return !string.IsNullOrEmpty(a.enemyKey)
               && (s.HasFlag(PediaRules.SeenFlag(a.enemyKey)) || s.Count(PediaRules.KillKey(a.enemyKey)) > 0);
    }

    /// <summary>"Gosterildi": an dovuste oyuncunun onunde oynadi (atlanmis olsa da). Ogrenmeyi GOSTERMEZ.</summary>
    public static bool Shown(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return a != null && s != null && s.HasFlag(ShownFlag(a.id));
    }

    /// <summary>Bu anin tehdidine karsi dovuste verilen dogru karsilik sayisi.</summary>
    public static int Successes(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return a != null && s != null ? s.Count(SuccessKey(a.id)) : 0;
    }

    /// <summary>Anin "ogrenildi" esigi; basari olgusu tanimli degilse (Dene'siz an) 0.</summary>
    public static int LearnThreshold(DonanSaniyeAn a)
    {
        if (a == null || TempoPediaCatalog.Trial(a.trialId) == null) return 0;
        return Math.Max(0, DonanSaniyeOgrenmeEsik.Of(a.id));
    }

    /// <summary>
    /// "Ogrenildi": oyuncu bu tehdide karsi dogru karsiligi dovuste esik kadar verdi. Oldurme sayisi, anin gosterilmesi
    /// ya da "Dene"nin bitirilmesi tek basina ogrenildi URETMEZ.
    /// </summary>
    public static bool Learned(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        int need = LearnThreshold(a);
        return need > 0 && Successes(a, s) >= need;
    }

    /// <summary>
    /// Sayac anahtari (PediaRules.Key*) bu anin dogru karsiligi mi: anin kendi "Dene" alistirmasinin saydigi olgular
    /// (tek tanim; Er: Parry/Kusursuz, Kor: alandan Dash, Kizil ve Ors: kizildan Dash, Muhafiz: denge kirma...).
    /// </summary>
    public static bool SuccessCounts(DonanSaniyeAn a, string key)
    {
        return a != null && !string.IsNullOrEmpty(key) && PediaRules.TrialCounts(TempoPediaCatalog.Trial(a.trialId), key);
    }

    /// <summary>
    /// Gosterilmemis an ogrenme yuzunden sessizce kapanir mi: tehdit ogrenilmis ve oyuncu "Yeniden goster" dememis.
    /// (Eski "turden 8 oldurme" kuralinin yerine: oldurmek dogru savunmayi ogrenmek degildir.)
    /// </summary>
    public static bool LearnedCloses(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return Learned(a, s) && !s.HasFlag(ReteachFlag);
    }

    /// <summary>Tehdit bilgisi olmayan olgu (denge kirma gibi) yalniz tehdit sekli sarti olmayan, turu belli ana islenir.</summary>
    private static bool MatchesOwnerOnly(DonanSaniyeAn a, DonanSaniyeTehdit t)
    {
        return a != null && !string.IsNullOrEmpty(a.enemyKey) && a.enemyKey == t.ownerKey && !a.needUnparryable
               && !a.needParryable && !a.needProjectile && !a.needArea && !a.needSealed;
    }

    /// <summary>
    /// Dovuste cozulen gercek bir olgunun anlara islenmesi (TempoPediaBook cagirir; ilerlemeye sayilan gercek dusman,
    /// kukla ve yanki degil). Tehdide uyan HER an "karsilasildi" olur; olgunun sayac anahtari (key / key2: ayni olgunun
    /// ikinci okunusu, ornegin dodge + dodge.red) anin dogru karsiligiysa basari sayaci BIR artar. autoClosed: otomatik
    /// egitim bu oyuncu icin artik calismiyor (tavanlar doldu ya da ayar kapali): o zaman sonradan karsilasilan tehdidin
    /// notu deftere yazilir (istege bagli yardim: sayfa ve "Dene"); an gosterilmis sayilmaz, tavana sayilmaz.
    /// Dondurur: kayitta bir sey degisti mi.
    /// </summary>
    public static bool NoteFact(TempoPediaSaveState s, IList<DonanSaniyeAn> anlar, DonanSaniyeTehdit t, bool hasThreat,
        string key, string key2, bool autoClosed)
    {
        if (s == null || anlar == null || string.IsNullOrEmpty(t.ownerKey)) return false;
        bool changed = false;
        foreach (DonanSaniyeAn a in anlar)
        {
            if (!(hasThreat ? Matches(a, t) : MatchesOwnerOnly(a, t))) continue;
            changed |= s.SetFlag(EncounterFlag(a.id));
            if (SuccessCounts(a, key) || SuccessCounts(a, key2))
            {
                s.Add(SuccessKey(a.id));
                changed = true;
            }
            if (autoClosed && s.Count(LineKey(a.id)) < 1)
            {
                s.Raise(LineKey(a.id), 1);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Defter sayfasinda uc durum satiri gorunur mu: not yazildiysa, an gosterildiyse ya da tehdit ogrenildiyse.</summary>
    public static bool StatusVisible(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        return a != null && s != null && (s.Count(LineKey(a.id)) >= 1 || Shown(a, s) || Learned(a, s));
    }

    /// <summary>Defter sayfasindaki durum satiri: uc bilgi ayri okunur (oyuncuya gorunen metin).</summary>
    public static string StatusLine(DonanSaniyeAn a, TempoPediaSaveState s)
    {
        if (a == null) return string.Empty;
        string text = "Donan saniye: " + (Encountered(a, s) ? "karşılaşıldı" : "karşılaşılmadı")
                      + " · " + (Shown(a, s) ? "gösterildi" : "gösterilmedi");
        int need = LearnThreshold(a);
        if (need <= 0) return text;
        return text + " · " + (Learned(a, s) ? "öğrenildi" : "öğrenilmedi")
               + "  (dövüşte doğru karşılık " + Math.Min(Successes(a, s), need) + " / " + need + ")";
    }

    // ---------------------------------------------------------------- K59: yazi ve otomatik sure

    /// <summary>Notun yazilan orani 0..1 (harf harf; ayni sayilar: 0,3 sn sonra baslar, 0,55 sn surer).</summary>
    public static float TypeProgress(float t, DonanSaniyeAyar ayar)
    {
        if (ayar.typeSeconds <= 0f) return t >= ayar.typeStart ? 1f : 0f;
        return Math.Max(0f, Math.Min(1f, (t - ayar.typeStart) / ayar.typeSeconds));
    }

    /// <summary>Otomatik ilerlemede anin suresi (gercek saniye): mevcut kural, en az 0,6.</summary>
    public static float AutoHold(DonanSaniyeAyar ayar) => Math.Max(0.6f, ayar.holdSeconds);

    /// <summary>
    /// Otomatik egitim bu oyuncu icin bitti mi (kalici tavanlar): "ilk kosular" gecti ya da toplam an tavani doldu.
    /// Kosu tavani ve iki an arasi sure gecicidir, buraya girmez.
    /// </summary>
    public static bool AutoExhausted(TempoPediaSaveState s, DonanSaniyeAyar ayar, int runsPlayed)
    {
        if (s == null) return false;
        return RunsCounted(s, runsPlayed) >= Math.Max(1, ayar.maxRuns) || s.Count(ShownCount) >= Math.Max(0, ayar.maxMoments);
    }

    /// <summary>
    /// Su an yeni bir an baslayabilir mi (tehditten bagimsiz kosullar): ayar acik, ilk kosular, toplam ve kosu tavani,
    /// son andan beri en az minGapSeconds.
    /// </summary>
    public static bool Eligible(bool enabled, TempoPediaSaveState s, DonanSaniyeAyar ayar, int runsPlayed, int shownThisRun,
        float secondsSinceLast)
    {
        if (!enabled || s == null) return false;
        if (AutoExhausted(s, ayar, runsPlayed)) return false;
        if (shownThisRun >= Math.Max(0, ayar.perRunCap)) return false;
        return secondsSinceLast < 0f || secondsSinceLast >= ayar.minGapSeconds;
    }

    /// <summary>
    /// Tehdide uyan, henuz gosterilmemis en ozel an (esitse listedeki sira). Ogrenilmis tehdit (K60) null doner;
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
        if (best == null || Done(best, s) || LearnedCloses(best, s)) return null;
        return best;
    }

    /// <summary>Tehdide uyan en ozel an ogrenilmis (K60) ve henuz kapanmamissa onu dondurur.</summary>
    public static DonanSaniyeAn KnownMatch(IList<DonanSaniyeAn> anlar, DonanSaniyeTehdit t, TempoPediaSaveState s, DonanSaniyeAyar ayar)
    {
        DonanSaniyeAn best = null;
        if (anlar == null) return null;
        foreach (DonanSaniyeAn a in anlar)
            if (Matches(a, t) && (best == null || a.Specificity > best.Specificity)) best = a;
        return best != null && !Done(best, s) && LearnedCloses(best, s) ? best : null;
    }

    /// <summary>Gosterilen ani yazar: bayrak, tavan sayaci, defterdeki kenar notu. Ikinci cagri bir sey degistirmez.</summary>
    public static bool MarkShown(TempoPediaSaveState s, DonanSaniyeAn a)
    {
        if (s == null || a == null || !s.SetFlag(ShownFlag(a.id))) return false;
        s.Add(ShownCount);
        s.Raise(LineKey(a.id), 1);
        return true;
    }

    /// <summary>Ogrenilmis tehdit: an gosterilmeden kapanir, tavana sayilmaz; defter satiri yine yazilir.</summary>
    public static bool MarkKnown(TempoPediaSaveState s, DonanSaniyeAn a)
    {
        if (s == null || a == null || Done(a, s)) return false;
        s.SetFlag(KnownFlag(a.id));
        s.Raise(LineKey(a.id), 1);
        return true;
    }

    /// <summary>
    /// "Yeniden goster" (Ayarlar): gosterilen ve gosterilmeden kapanan bayraklari ile tavan sayaci silinir, "ilk kosular"
    /// yeniden baslar (taban o anki kosu sayisi olur). Defterdeki kenar notlari, "karsilasildi" bilgisi ve basari sayaclari
    /// kalir (yasanmis sey silinmez); ogrenilmis tehdidin ani da yeniden gosterilsin diye ReteachFlag yazilir.
    /// Silinen an sayisini dondurur.
    /// </summary>
    public static int ResetShown(TempoPediaSaveState s, int runsPlayed)
    {
        if (s == null) return 0;
        s.Ensure();
        int n = s.flags.RemoveAll(f => f != null && (f.StartsWith("an.gosterildi:", StringComparison.Ordinal)
                                                     || f.StartsWith("an.bilinen:", StringComparison.Ordinal)));
        s.counts.RemoveAll(c => c != null && (c.id == ShownCount || c.id == RunBase));
        if (runsPlayed > 0) s.Add(RunBase, runsPlayed);
        s.SetFlag(ReteachFlag);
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
