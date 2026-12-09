using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Muhurdarlar (yol haritasi asama 7; kullanici: "Hades mantigi mini bir God Bounty sistemi", "nadirlikle beraber
/// artacak", "Dogrudan full kodla"): kapilardaki muhurleri vuran dort varlik ve armaganlari. Yalniz kosu ici; kalici
/// yetenek agacindan ayridir. Bir armaganin cekirdegi vardir; nadirlik arttikca yanina yeni davranis (damar) eklenir:
/// Siradan = cekirdek, Nadir = +1 damar, Destansi = +2, Efsane = +3. Ikiz muhurler iki Muhurdar'dan armagan isteyen tek
/// parcali armaganlardir. Degerler denemedir.
/// </summary>
public enum Sealkeeper { Saat = 0, Ors = 1, Koro = 2, Kuyu = 3 }

public enum BoonRarity { Siradan = 0, Nadir = 1, Destansi = 2, Efsane = 3 }

public enum BoonId
{
    AsiliAn, GeriSarma, ErkenCan, KumTasmasi,
    AgirAgiz, OrsDonusu, Kivilcim, SertAdim,
    GecikmisSes, IkinciGolge, KoroKalkani, SonSoz,
    Agirlasma, KuyuAgzi, Kutle, Ufuk,
    Dun, AgirKuyu,
}

public sealed class BoonDef
{
    public BoonId id;
    public Sealkeeper keeper;
    /// <summary>Ikiz muhurde ikinci Muhurdar; tek Muhurdar'da keeper ile ayni.</summary>
    public Sealkeeper partner;
    public string name;
    public string core;
    public string[] veins;
    public bool needsOnsezi;
    public bool IsTwin => partner != keeper;
}

public static class SealBoonCatalog
{
    public static readonly string[] KeeperNames = { "Çatlak Saat", "Kızıl Örs", "Yankı Korosu", "Dipsiz Kuyu" };
    public static readonly string[] KeeperThemes =
    {
        "zamanı ve Tempo'yu büker", "ağırlık, gard kırma, sarsıntı", "yaptığın şey tekrar eder", "çekim ve alan",
    };
    public static readonly Color[] KeeperColors =
    {
        new Color(1f, 0.78f, 0.35f), new Color(0.95f, 0.36f, 0.3f), new Color(0.86f, 0.56f, 1f), new Color(0.35f, 0.9f, 0.8f),
    };
    public static readonly string[] RarityNames = { "Sıradan", "Nadir", "Destansı", "Efsane" };
    /// <summary>Ikiz muhurun sinifi (kaynak kod incelemesi K27; kullanici karari 2026-12-08).</summary>
    public const string TwinLabel = "İkiz mühür";

    /// <summary>
    /// Armaganin oyuncuya gosterilen sinifi. Ikiz muhur nadirlik basamaginda degildir (tek parca, damarsiz): teklifte
    /// Destansi, verilince Siradan tutulur; ikisi de oyuncuya gosterilmez, her yerde ayni etiket cikar. Digerleri nadirlik adi.
    /// </summary>
    public static string RarityLabel(BoonDef d, BoonRarity r) => d != null && d.IsTwin ? TwinLabel : RarityNames[(int)r];
    public static readonly Color[] RarityColors =
    {
        new Color(0.85f, 0.85f, 0.85f), new Color(0.45f, 0.8f, 1f), new Color(0.8f, 0.5f, 1f), new Color(1f, 0.72f, 0.28f),
    };

    public static readonly BoonDef[] All =
    {
        // ── Çatlak Saat ──
        B(BoonId.AsiliAn, Sealkeeper.Saat, "Asılı An",
            "Tempo kademen düşecekken 1 sn o kademede asılı kalırsın (her kademede bir kez).",
            "Asılıyken her vuruşun +6 Tempo verir.",
            "Asılı an 1,8 sn sürer.",
            "Asılıyken Önsezi hayaletleri 0,3 sn erken belirir."),
        B(BoonId.GeriSarma, Sealkeeper.Saat, "Geri Sarma",
            "Darbe aldıktan sonra 0,6 sn içinde vurursan o darbenin yarısı can olarak geri gelir.",
            "Geri gelen can kadar Tempo kazanırsın.",
            "Sana vuran düşman 0,8 sn sersemler.",
            "Koşu başına bir kez ölümcül darbe hiç olmamış sayılır."),
        B(BoonId.ErkenCan, Sealkeeper.Saat, "Erken Çan",
            "Önsezi hayaletleri 0,15 sn erken belirir.",
            "Hayaleti görünen düşmana ilk vuruşun %30 fazla hasar verir.",
            "Kehanet mührü T1'den itibaren kullanılabilir.",
            "Mühür Tempo harcamaz.", onsezi: true),
        B(BoonId.KumTasmasi, Sealkeeper.Saat, "Kum Taşması",
            "T3'te taşan Tempo kum olarak birikir (en çok 60); bitirici vuruş kum kadar ek hasar verir ve kumu boşaltır.",
            "Bitirici, kumun yarısı kadar 2,5 m içindeki düşmanlara da vurur.",
            "Bitirici kumu boşaltmaz, yarıya indirir.",
            "Kum dolunca zaman 0,5 sn durur ve kum boşalır."),
        // ── Kızıl Örs ──
        B(BoonId.AgirAgiz, Sealkeeper.Ors, "Ağır Ağız",
            "Kombonun 3. vuruşu gardı kırar.",
            "Kırılan gard en yakın ikinci düşmana da geçer (2,5 m).",
            "Gardı kırılmış düşmana 3 sn boyunca vuruşların %25 fazla hasar verir.",
            "Kombonun 3. vuruşu 0,4 sn sersemletir."),
        B(BoonId.OrsDonusu, Sealkeeper.Ors, "Örs Dönüşü",
            "Perfect Parry'de saldıran düşman 2,5 m geri itilir.",
            "İtilen düşman başka bir düşmana çarparsa ikisi de 0,8 sn sersemler.",
            "İtilen düşman duvara çarparsa temel vuruşunun 1,5 katı hasar alır ve kısa süre sersemler.",
            "Perfect Parry'den sonraki 1 sn gelen ilk darbe yarıya iner."),
        B(BoonId.Kivilcim, Sealkeeper.Ors, "Kıvılcım",
            "Çarpışmayı kazanınca kıvılcım saçılır: 2 m içindeki düşmanlar temel vuruşunun %50'si kadar hasar alır.",
            "Kıvılcım 2 m içindeki düşman mermilerini yok eder.",
            "Her kıvılcım +5 Tempo verir.",
            "4 sn içinde kazanılan her çarpışma kıvılcım hasarını %50 artırır (en çok 3 kat)."),
        B(BoonId.SertAdim, Sealkeeper.Ors, "Sert Adım",
            "Dash bitince yere vurursun: 1,6 m içindeki düşmanlar temel vuruşunun %40'ı kadar hasar alır.",
            "Sarsıntı 1,6 m içindeki düşman mermilerini saptırır.",
            "Sarsıntıya yakalananlar 0,4 sn sersemler.",
            "Dash bitince 0,3 sn gelen hasar yarıya iner."),
        // ── Yankı Korosu ──
        B(BoonId.GecikmisSes, Sealkeeper.Koro, "Gecikmiş Ses",
            "Kombonun ilk vuruşu 0,5 sn sonra aynı düşmanda %40 hasarlı bir yankı olarak tekrar eder.",
            "Yankı hedefin 1,2 m çevresindekilere de vurur.",
            "Sersemlemiş düşmana yankı tam hasar verir.",
            "Her yankı +3 Tempo verir."),
        B(BoonId.IkinciGolge, Sealkeeper.Koro, "İkinci Gölge",
            "Dash'in başladığı yerde 3 sn bir gölgen kalır; sonraki saldırın gölgeden de vurur (%60).",
            "Gölge 4 m içindeki düşmanları 1,5 sn kendine çeker; onu hedef alırlar.",
            "Parry'lediğinde gölgenin 1,5 m çevresindekiler 0,5 sn sersemler.",
            "Aynı anda iki gölgen kalabilir."),
        B(BoonId.KoroKalkani, Sealkeeper.Koro, "Koro Kalkanı",
            "Parry'lediğin her saldırı bir yankı halkası bırakır; halka bir sonraki darbeyi yarıya indirir.",
            "En çok 3 halka birikir.",
            "Halka kırılınca 2 m içine temel vuruşunun %60'ı kadar hasar verir.",
            "Halka varken Tempo kendiliğinden düşmez."),
        B(BoonId.SonSoz, Sealkeeper.Koro, "Son Söz",
            "Öldürdüğün düşman 0,3 sn sonra patlar: 2 m içine temel vuruşunun %60'ı.",
            "Elitler iki kez patlar.",
            "Her patlama +4 Tempo verir.",
            "Patlamada ölen düşman da patlar (en çok 3 zincir)."),
        // ── Dipsiz Kuyu ──
        B(BoonId.Agirlasma, Sealkeeper.Kuyu, "Ağırlaşma",
            "Sersemlemiş düşmanlar 3 m içindeki düşmanları kendilerine çeker.",
            "Merkeze değen düşmanlar ikisi birden saniyede temel vuruşunun %30'u kadar hasar alır.",
            "Çekim, yakındaki düşman mermilerini merkeze doğru büker.",
            "Merkezdeki düşmana vuruşların çekilenlere de %40 hasar verir."),
        B(BoonId.KuyuAgzi, Sealkeeper.Kuyu, "Kuyu Ağzı",
            "Kanlı Kabul ile karşıladığın her saldırı ayağının dibinde 2,5 sn'lik bir kuyu açar; 3 m içindekileri çeker.",
            "Kuyu kapanırken patlar (temel vuruşunun %80'i).",
            "Kuyunun içindeyken Tempo düşmez.",
            "Kuyunun içindeki düşmanlar %30 fazla hasar alır."),
        B(BoonId.Kutle, Sealkeeper.Kuyu, "Kütle",
            "Canın yarının üstündeyken 1,4 m içine giren düşman mermileri senden uzağa kıvrılır.",
            "Her 3 sn'de bir, kıvrılan mermi düşmana geri döner.",
            "Alan 2,2 m olur.",
            "Canın tamken alan içindeki düşmanlar saniyede temel vuruşunun %25'i kadar hasar alır."),
        B(BoonId.Ufuk, Sealkeeper.Kuyu, "Ufuk",
            "Bitirici vuruşla ölen düşmanın yerinde 2 sn'lik bir çekim noktası kalır (3 m).",
            "Nokta kapanırken patlar (temel vuruşunun %80'i).",
            "Patlamada ölen düşman da nokta bırakır.",
            "Noktaya çekilen düşmanlar 0,6 sn sersemler."),
        // ── İkiz mühürler ──
        T(BoonId.Dun, Sealkeeper.Saat, Sealkeeper.Koro, "Dün",
            "Kombonun ilk vuruşu, 1 sn önce durduğun yerden de bir yankı olarak vurur (%50)."),
        T(BoonId.AgirKuyu, Sealkeeper.Ors, Sealkeeper.Kuyu, "Ağır Kuyu",
            "Gardı kırılan düşman 2 sn bir çekim merkezi olur (3 m)."),
    };

    private static readonly Dictionary<BoonId, BoonDef> byId = new Dictionary<BoonId, BoonDef>();

    public static BoonDef Get(BoonId id)
    {
        if (byId.Count == 0) foreach (BoonDef d in All) byId[d.id] = d;
        return byId.TryGetValue(id, out BoonDef def) ? def : null;
    }

    /// <summary>Armaganin bu nadirlikteki butun metni (cekirdek + acik damarlar).</summary>
    public static string Describe(BoonDef d, BoonRarity r)
    {
        var sb = new System.Text.StringBuilder(d.core);
        for (int i = 0; i < d.veins.Length && i < (int)r; i++) sb.Append("\n+ ").Append(d.veins[i]);
        return sb.ToString();
    }

    private static BoonDef B(BoonId id, Sealkeeper k, string name, string core, string v1, string v2, string v3, bool onsezi = false) =>
        new BoonDef { id = id, keeper = k, partner = k, name = name, core = core, veins = new[] { v1, v2, v3 }, needsOnsezi = onsezi };

    private static BoonDef T(BoonId id, Sealkeeper a, Sealkeeper b, string name, string core) =>
        new BoonDef { id = id, keeper = a, partner = b, name = name, core = core, veins = new string[0] };
}

/// <summary>
/// Kapi tekliflerinin saf kurallari (kaynak kod incelemesi; kullanici kararlari 2026-12-08: K05 B, K07 A, K26 A, K28 B).
/// Unity'ye bagli degil, OmurgaHarness sinar; SealBoonRun, SealBoonView ve OnseziSystem bu kurallari uygular.
/// </summary>
public static class SealOfferRules
{
    // ── K05: Onsezi goruntu tercihi ile oyun kurali ayridir ──

    /// <summary>
    /// Onsezi oyun kurali acik mi: Tempo'nun kendiliginden can doldurmamasi ve Muhurdar teklif havuzu buna bakar. Ayarlardaki
    /// Onsezi tercihi bu sonucu degistirmez (parametre olarak bile alinmaz); ayri oyun modu yoktur. Yalniz test anahtari
    /// (OnseziSystem.Override) kurali da kapatabilir: prototip ve olcum senaryolari icin.
    /// </summary>
    public static bool OnseziRules(bool? testOverride) => testOverride ?? true;

    /// <summary>Onsezi goruntusu (yalniz hayalet ve iz cizimi) acik mi: oyuncunun ayari; test anahtari varsa o.</summary>
    public static bool OnseziVisible(bool? testOverride, bool setting) => testOverride ?? setting;

    // ── K07: sahip olunan armagan yeniden teklif edilmez, yeniden verilince yukselmez ──

    /// <summary>Armagan bir Muhurdar'in tekli Muhur havuzunda mi: ikiz degil, sahip olunmuyor, Onsezi isteyen armagan kural acikken.</summary>
    public static bool InSealPool(BoonDef d, bool owned, bool onseziRules) =>
        d != null && !d.IsTwin && !owned && (onseziRules || !d.needsOnsezi);

    /// <summary>
    /// Armagan verme: sahip olunan armaganin yeniden verilmesi hicbir seyi degistirmez (false doner; nadirlik artisinin
    /// yolu Derinlestirme'dir). Yeni armagan istenen nadirlikle girer; ikiz muhur tek parcadir (Siradan tutulur).
    /// </summary>
    public static bool GrantsNew(BoonDef d, bool alreadyOwned, BoonRarity requested, out BoonRarity rarity)
    {
        rarity = d != null && d.IsTwin ? BoonRarity.Siradan : requested;
        return d != null && !alreadyOwned;
    }

    /// <summary>Derinlestirilebilir mi: ikiz muhur tek parca kalir, Efsane tavandir.</summary>
    public static bool CanDeepen(BoonDef d, BoonRarity current) => d != null && !d.IsTwin && current < BoonRarity.Efsane;

    // ── K26: kapida kazanma kosulu ──

    /// <summary>Muhur, Derinlestirme, Altin ve Nefes: kapidan girilen oda temizlenince verilir.</summary>
    public const string EarnOnClear = "Kazanım: sonraki oda temizlenince";
    /// <summary>On-Tempo: kapidan girilen oda baslarken uygulanir.</summary>
    public const string EarnOnEntry = "Kazanım: sonraki odaya girince";

    public static string EarnLine(bool onEntry) => onEntry ? EarnOnEntry : EarnOnClear;

    // ── K28: garantili Muhur kapisinin yeri ──

    /// <summary>
    /// Garantili Muhur teklifinin kapi sirasi: iki ve daha cok kapida esit olasilikla herhangi biri (tek zar), tek kapida
    /// zar atilmadan o kapi.
    /// </summary>
    public static int GuaranteedSlot(int doorCount, System.Random rng) => doorCount >= 2 ? rng.Next(doorCount) : 0;

    /// <summary>
    /// Kapi sirasindaki kapinin aldigi teklifin kurulus sirasi (0 = garantili teklif). Garantili teklif <paramref name="slot"/>
    /// kapisina gider; digerleri kendi aralarindaki sirayi korur.
    /// </summary>
    public static int OfferAt(int position, int slot) => position == slot ? 0 : position < slot ? position + 1 : position;
}

/// <summary>
/// Armagan davranis orneklerini sahiplik tablosuyla esitleyen saf kural (inceleme K06; Unity'ye bagli degil, OmurgaHarness
/// sinar). Kimligi ve nadirligi degismeyen armaganin ornegi korunur: sayaclari, bekleyen etkileri ve bekleme damgalari
/// yasar. Yeni gelen ya da nadirligi degisen armagana taze ornek kurulur; sahiplikten cikan ornek listeden duser.
/// </summary>
public static class SealBoonSync
{
    /// <param name="live">Onceki ornekler; donuste sahiplik sirasiyla yeni liste.</param>
    /// <param name="kept">Donuste yalniz korunan (yeniden kurulmayan) ornekler.</param>
    public static void Reconcile<T>(List<T> live, IEnumerable<KeyValuePair<BoonId, BoonRarity>> owned,
        System.Func<T, BoonId> idOf, System.Func<T, BoonRarity> rarityOf, System.Func<BoonId, BoonRarity, T> create,
        List<T> kept) where T : class
    {
        kept.Clear();
        var next = new List<T>();
        foreach (KeyValuePair<BoonId, BoonRarity> pair in owned)
        {
            T same = null;
            for (int i = 0; i < live.Count; i++)
            {
                T old = live[i];
                if (old != null && idOf(old) == pair.Key && rarityOf(old) == pair.Value) { same = old; break; }
            }
            if (same != null)
            {
                kept.Add(same);
                next.Add(same);
                continue;
            }
            T fresh = create(pair.Key, pair.Value);
            if (fresh != null) next.Add(fresh);
        }
        live.Clear();
        live.AddRange(next);
    }
}
