using System.Collections.Generic;

// TempoPedia sayfalari (saf veri). Metinler mevcut kurallari anlatir, yeni kural getirmez; davranis cumleleri dusman
// siniflarinin kod ozetlerinden (Enemy/*.cs) ve tasarim belgelerinden alindi. Hikaye satirlari "Dogdugun saniye" diline
// uyar ve yazi masasinda degistirilebilir taslaktir (Docs/design/tempopedia.md).
// Silah sayfalari calisma aninda WeaponDatabase'den kurulur (TempoPediaBook); burada yalniz Silah Kimligi sayfasi var.
public static class TempoPediaCatalog
{
    // ---------------------------------------------------------------- alistirmalar (Temel Savas izi; 3B genisletir)
    public const string TrialParry = "temel.parry";
    public const string TrialDash = "temel.dash";
    public const string TrialPerfect = "temel.kusursuz";

    public static readonly PediaTrial[] Trials =
    {
        new PediaTrial { id = TrialParry, track = TrackBasic, title = "Parry", goal = "Yankının 3 darbesini Parry'le.",
            counter = PediaRules.KeyParry, alsoCounts = new[] { PediaRules.KeyPerfectParry }, target = 3, echoEnemy = "Enemy_Melee" },
        new PediaTrial { id = TrialDash, track = TrackBasic, title = "Dash", goal = "Yankının 2 darbesinden Dash ile kaç.",
            counter = PediaRules.KeyDodge, alsoCounts = new[] { PediaRules.KeyLastMomentDodge }, target = 2, requires = TrialParry,
            echoEnemy = "Enemy_Melee" },
        new PediaTrial { id = TrialPerfect, track = TrackBasic, title = "Kusursuz Parry",
            goal = "Bir darbeyi Kusursuz Parry'le (pencereyi darbenin inişinde aç).",
            counter = PediaRules.KeyPerfectParry, target = 1, requires = TrialDash, echoEnemy = "Enemy_Melee" },

        // 3B "donan saniye": her anin sayfasi kendi alistirmasini tasir (sira yok; sayfa acilinca acik). Docs/design/donan-saniye.md
        new PediaTrial { id = TrialDeflect, track = TrackMoment, title = "Saptırma", goal = "Atılgan yankısının 2 mermisini Parry'le geri yolla.",
            counter = PediaRules.KeyDeflect, target = 2, echoEnemy = "Enemy_Dasher" },
        new PediaTrial { id = TrialSpell, track = TrackMoment, title = "Çember", goal = "Büyücü yankısının 2 büyüsünü Parry'le geri yolla.",
            counter = PediaRules.KeyDeflect, target = 2, echoEnemy = "Enemy_Caster" },
        new PediaTrial { id = TrialArea, track = TrackMoment, title = "Halkadan Çık", goal = "Kor yankısının 2 patlamasından Dash ile çık.",
            counter = PediaRules.KeyDodgeArea, target = 2, echoEnemy = "Enemy_Kamikaze" },
        new PediaTrial { id = TrialRed, track = TrackMoment, title = "Kızıldan Çık", goal = "Düellocu yankısının 2 kızıl darbesinden Dash ile çık.",
            counter = PediaRules.KeyDodgeRed, target = 2, echoEnemy = "Enemy_Duelist" },
        new PediaTrial { id = TrialLine, track = TrackMoment, title = "Çizgiden Çık", goal = "Nişancı yankısının 2 atışından kaç ya da geri yolla.",
            counter = PediaRules.KeyDodge, alsoCounts = new[] { PediaRules.KeyLastMomentDodge, PediaRules.KeyDeflect }, target = 2,
            echoEnemy = "Enemy_Deadeye" },
        new PediaTrial { id = TrialShadow, track = TrackMoment, title = "Siluete Dön", goal = "Suikastçı yankısının 2 atılmasını Parry'le.",
            counter = PediaRules.KeyParry, alsoCounts = new[] { PediaRules.KeyPerfectParry }, target = 2, echoEnemy = "Enemy_Assassin" },
        new PediaTrial { id = TrialShield, track = TrackMoment, title = "Yandan Kır",
            goal = "Muhafız yankısının dengesini kır: yanından ya da arkasından vur.",
            counter = PediaRules.KeyBalanceBreak, target = 1, echoEnemy = "Enemy_Warden" },
    };

    public const string TrackBasic = "Temel Savaş";
    public const string TrackMoment = "Donan Saniye";
    public const string TrialDeflect = "an.saptirma";
    public const string TrialSpell = "an.buyu";
    public const string TrialArea = "an.alan";
    public const string TrialRed = "an.kizil";
    public const string TrialLine = "an.nisan";
    public const string TrialShadow = "an.suikast";
    public const string TrialShield = "an.kalkan";

    public static PediaTrial Trial(string id)
    {
        foreach (PediaTrial t in Trials)
            if (t.id == id) return t;
        return null;
    }

    // ---------------------------------------------------------------- sayfalar
    private static List<PediaPage> pages;

    public static IList<PediaPage> Pages => pages ?? (pages = Build());

    public static PediaPage Get(string id)
    {
        foreach (PediaPage p in Pages)
            if (p.id == id) return p;
        return null;
    }

    public static PediaPage ForEnemy(string enemyKey)
    {
        if (string.IsNullOrEmpty(enemyKey)) return null;
        foreach (PediaPage p in Pages)
            if (p.enemyKey == enemyKey) return p;
        return null;
    }

    private static List<PediaPage> Build()
    {
        var all = new List<PediaPage>();
        Enemies(all);
        Bosses(all);
        Mechanics(all);
        Weapons(all);
        Keepers(all);
        SealedElites(all);
        World(all);
        Moments(all);
        return all;
    }

    /// <summary>
    /// 3B: her donan saniye anı, sayfasına Ebe'nin kenar notunu yazar (an gösterilince açılır, öncesinde görünmez) ve
    /// sayfaya kendi "Dene" alıştırmasını bağlar (sayfanın alıştırması yoksa).
    /// </summary>
    private static void Moments(List<PediaPage> all)
    {
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar)
        {
            PediaPage p = all.Find(x => x.id == a.pageId);
            if (p == null) continue;
            p.lines.Add(new PediaLine { gate = PediaGate.Moment, counter = DonanSaniyeRules.LineKey(a.id), voice = PediaVoice.Kenar,
                text = "Donan saniye: " + a.line });
            if (string.IsNullOrEmpty(p.trialId) && !string.IsNullOrEmpty(a.trialId)) p.trialId = a.trialId;
        }
        // Mekanik sayfaları da ilgili alıştırmayı gösterir (Saptırma sayfasının mermili yankısı 2B'den kalan işti).
        Get(all, "mekanik.saptirma").trialId = TrialDeflect;
    }

    private static PediaPage Get(List<PediaPage> all, string id) => all.Find(x => x.id == id);

    // Kisa kurucular -------------------------------------------------------------------------------
    private static PediaPage Page(List<PediaPage> all, string id, PediaCategory cat, string title, string subtitle, string openFlag)
    {
        var p = new PediaPage { id = id, category = cat, title = title, subtitle = subtitle, openFlag = openFlag };
        all.Add(p);
        return p;
    }

    private static PediaPage Enemy(List<PediaPage> all, string key, string title, string subtitle, PediaCategory cat = PediaCategory.Dusmanlar)
    {
        PediaPage p = Page(all, "dusman." + key, cat, title, subtitle, PediaRules.SeenFlag(key));
        p.enemyKey = key;
        return p;
    }

    private static PediaPage Open(this PediaPage p, string text)
    {
        p.lines.Add(new PediaLine { gate = PediaGate.Open, text = text });
        return p;
    }

    private static PediaPage Tier(this PediaPage p, int tier, string text)
    {
        p.lines.Add(new PediaLine { gate = PediaGate.KillTier, tier = tier, text = text, voice = tier >= 3 ? PediaVoice.Hikaye : PediaVoice.Kayit });
        return p;
    }

    private static PediaPage Count(this PediaPage p, string counter, int threshold, string text, PediaVoice voice = PediaVoice.Kayit)
    {
        p.lines.Add(new PediaLine { gate = PediaGate.Counter, counter = counter, threshold = threshold, text = text, voice = voice });
        return p;
    }

    private static PediaPage Death(this PediaPage p, int index, string text)
    {
        p.lines.Add(new PediaLine { gate = PediaGate.Death, deathIndex = index, text = text, voice = PediaVoice.Kenar });
        return p;
    }

    private static PediaPage Story(this PediaPage p, string text)
    {
        p.lines.Add(new PediaLine { gate = PediaGate.Open, text = text, voice = PediaVoice.Hikaye });
        return p;
    }

    // Dusmanlar ------------------------------------------------------------------------------------
    private static void Enemies(List<PediaPage> all)
    {
        Enemy(all, "Enemy_Melee", "Er", "Saniyeye yürüyen asker")
            .Open("Kılıcı yatay, adımı düz. Kesiği geniş açılır ve tek gelir.")
            .Tier(1, "Seni nasıl okur: uzaklaştığını görünce saplamayla atılır. Geri çekilmek onu çağırır.")
            .Tier(2, "Zaafı: yatay kesiği Parry'le. Eğitimlisi geri kesikle devam eder; ikinci darbeyi bekle. Elit Er üç darbeyi zincirler, üçüncüsü kızıldır ve Parry'lenmez: Dash ile çık.")
            .Tier(3, "Şimdiki zamanın askerleri. Onlar için sen yirmi yıl önce kaybolmuş bir bebeksin; kılıçlarını sana değil, bir söylentiye kaldırıyorlar.")
            .Death(1, "Seni bir Er'in saplamasından tuttum. Kaçarken arkanı ona dönme; saplama geri adım atana gelir.")
            .Death(2, "Yine Er. Zincirin son darbesini kızıl gördüysen Parry'yi bırak, yana Dash at.");

        Enemy(all, "Enemy_Duelist", "Düellocu", "Beklemeyi bilen kılıç")
            .Open("Kılıcını önde tutar. Gardı kalkıkken önünden gelen darbe canını az düşürür.")
            .Tier(1, "Seni nasıl okur: görünür saldırına karşılık verir; tuşuna değil, savuruşuna bakar. Gecikmeli kesiği erken Parry'yi cezalandırmak içindir.")
            .Tier(2, "Zaafı: gardı bir sayaçtır, vurdukça erir; bitince bir süre açık kalır. Ağır vuruş ve kazanılan çarpışma gardı hızlı eritir. Saplamaya yana kaçış, ağır inişe çarpışma: ağır iniş Parry'lenmez.")
            .Count(PediaRules.KeyPerfectParry, 10, "Kusursuz Parry'yi bilen biri için gecikmeli kesik bir sınavdır: pencereyi kılıcın kalkışında değil, inişinde aç.")
            .Tier(3, "Düellocular saniyeyi bir töre gibi anlatır: \"Bir nefes bekleyen kazanır.\" O nefesi ilk kimin beklediğini bilen yok. Ben biliyorum.")
            .Death(1, "Seni bir Düellocunun karşılığından tuttum. Kalkık gardına arka arkaya vurursan cevabı gelir.")
            .Death(2, "Gecikmeli kesiği erken Parry'ledin. Kılıcın inişini bekle.");

        Enemy(all, "Enemy_Assassin", "Suikastçı", "Görmediğin yerdeki")
            .Open("Görünmez dolaşır. Atılmadan hemen önce bir an siluet olur ve ses çıkarır.")
            .Tier(1, "Seni nasıl okur: etrafındaki en geniş boşluğa yerleşir. Hep kaçıyorsan ya da aynı komboyu tekrarlıyorsan yandan saplar.")
            .Tier(2, "Zaafı: gardı yoktur. Saplamasını Parry'lersen gizliliği bozulur ve bir süre görünür kalır; Kusursuz Parry atılmasını yarıda keser. Iskaladıktan sonraki toparlanması açıktır.")
            .Tier(3, "Suikastçıların arasında o gece duraksayan biri vardı. Ötekiler o duraksamayı bir hata diye anlatır. Ben bir kalp vuruşu diye yazdım.")
            .Death(1, "Seni bir Suikastçıdan tuttum. Siluet ve ses birlikte gelir; ikisini duyunca Parry'ye hazır ol.")
            .Death(2, "Sırtını duvara verirsen boşluk tek yöne kalır. Suikastçı oraya yerleşir.");

        Enemy(all, "Enemy_Dasher", "Atılgan", "Mesafede koşan")
            .Open("Yan yan dolaşır, kısa uyarıyla atış yapar. Yaklaşınca geri çekilir.")
            .Tier(1, "Seni nasıl okur: saldırını hazırlarken görürse yana atılır. Kendi atışının ortasında kaçamaz.")
            .Tier(2, "Zaafı: nişanı yalnız hazırlığın başında seni izler, sonra donar. Uyarı başlayınca bir adım yana çık. Mermisini Saptırırsan geri döner.")
            .Tier(3, "Atılganlar saniyenin kenarında koşan habercilerdir. Taşıdıkları haber yirmi yıldır aynı: \"Bebek bulunmadı.\"")
            .Death(1, "Seni Atılganın mermisinden tuttum. Nişan donduktan sonra yana bir adım yeter.")
            .Death(2, "Onu kovalarken yoruldun; o kaçmaya devam etti. Önce yolunu kes.");

        Enemy(all, "Enemy_Deadeye", "Nişancı", "Yere çizgi düşüren")
            .Open("Uzak durur. Atışından önce yere bir nişan çizgisi düşer.")
            .Tier(1, "Seni nasıl okur: yaklaşırsan geri atılır ve hemen ardından bir kontrol atışı yapar.")
            .Tier(2, "Zaafı: çizgi hazırlığın son kısmında donar; ondan sonra çizginin dışına çıkmak yeter. Mermiyi Saptırırsan geri döner. Elitin çizgisine basma: ikinci atışı çağırır.")
            .Tier(3, "Nişancılar yıldızın çatladığı gece gökyüzünü gözlüyordu. Çizgilerini hâlâ o çatlağa göre çekerler.")
            .Death(1, "Seni bir Nişancının çizgisinden tuttum. Çizgi donunca yana çık; Dash bile gerekmez.")
            .Death(2, "Ona koşarken kontrol atışını unuttun.");

        Enemy(all, "Enemy_Caster", "Büyücü", "Çemberi büyüyen")
            .Open("Elinde bir çember büyür; büyü çember dolunca gelir. Gardı yoktur.")
            .Tier(1, "Seni nasıl okur: uzaklaşırsan daha ağır, daha yavaş hazırlanan aşırı yüklü büyüye geçer. Tempo yükseldikçe gideceğin yere nişan alır.")
            .Tier(2, "Zaafı: hazırlığı uzundur. Çember büyürken üstüne git. Büyüyü Saptırırsan geri döner.")
            .Tier(3, "Büyücüler saniyeyi ölçmeye çalışır. Ölçemediklerini yazdıkları kitaplar benim defterimden kalın, ama yanlış.")
            .Death(1, "Seni bir Büyücünün aşırı yüklü büyüsünden tuttum. Ondan uzaklaşmak onu güçlendirir.")
            .Death(2, "Gideceğin yere nişan aldı. Düz bir çizgide kaçma.");

        Enemy(all, "Enemy_Kamikaze", "Kor", "Yanında yanan")
            .Open("Sana koşar ve yanında patlar. Kırmızı çember onun fitilidir.")
            .Tier(1, "Seni nasıl okur: Tempo yükselince yoldaşının öbür yanından seni sıkıştırır.")
            .Tier(2, "Zaafı: fitilin ilk yarısında sersemletirsen söner. Geç kaldıysan çemberden Dash ile çık; Kusursuz Parry patlamayı söndürür. Yan yana Korlar zincirleme yanar.")
            .Tier(3, "Korların, çatlayan yıldızın kıvılcımlarından doğduğu söylenir. Kendilerini yakmaları geri dönme isteğindendir.")
            .Death(1, "Seni bir Kor'un patlamasından tuttum. Çember büyürken içinde kalma.")
            .Death(2, "İki Kor yan yanaysa biri ötekini tutuşturur.");

        Enemy(all, "Enemy_Trapper", "Tuzakçı", "Yer seçen")
            .Open("Dövüşmekten çok yer seçer. Bıraktığı tuzak kendi uyarısıyla tetiklenir.")
            .Tier(1, "Seni nasıl okur: uzaklaştıkça yoluna tuzak bırakır. Bir yerde durmak onun işini kolaylaştırır.")
            .Tier(2, "Zaafı: tuzak kurmak saldırı değildir; o sırada açıktır. Hareket et ve Dash'ten hemen sonra nereye bastığına bak. Elitin iki tuzağı arasındaki ışına girme.")
            .Tier(3, "Tuzakçılar saniyenin çevresine çit örer. Kimseyi içeri almamak için mi, dışarı çıkarmamak için mi, kendileri de bilmez.")
            .Death(1, "Seni bir Tuzakçının ağından tuttum. Kaçtığın yön onun kurduğu yöndü.")
            .Death(2, "Dash bittiğinde ayağın tuzaktaydı.");

        Enemy(all, "Enemy_Resonator", "Rezonatör", "Ritmi hızlandıran")
            .Open("Kendisi az dövüşür; yoldaşlarının arasında durup onları hızlandırır. Gardı yoktur.")
            .Tier(1, "Seni nasıl okur: yaklaşırsan geri çekilir, uzaklaşırsan yerine Tempo Statik alanı bırakır.")
            .Tier(2, "Zaafı: önceliğin o olsun. Ses Patlaması Parry'lenmez ve çarpışılmaz: Dash ile kaç. Hızlanan yoldaşın uyarısı kısalmaz; yalnız daha sık gelir.")
            .Count(PediaRules.KeyOnsezi, 10, "Önsezi okuması: Rezonatör'ün hızlandırdığı yoldaşın saldırısı da önce hayalet olarak görünür.")
            .Tier(3, "Rezonatörler saniyenin içinde bir kalp sesi duyduklarını söyler. İki kalp duyduğunu söyleyen olmadı.")
            .Death(1, "Seni Rezonatör'ün patlamasından tuttum. Ona yapıştıysan patlama gelir; Dash ile çık.")
            .Death(2, "Önce Rezonatör. Hızlanan yoldaşlar onun eseri.");

        Enemy(all, "Enemy_Warden", "Muhafız", "Kalkanı önde")
            .Open("Kalkanı önünde, bir yoldaşının önünde durur. Önden gelen darbenin çoğunu kalkan alır.")
            .Tier(1, "Seni nasıl okur: menzile gireni ağır bir ceza vuruşuyla karşılar. Aynı ritimde vurursan kalkanıyla iter.")
            .Tier(2, "Zaafı: yavaş döner. Yanına, en iyisi arkasına geç: arkadan vuruş tam hasar ve fazla denge hasarı verir. Ceza vuruşu Parry'lenmez ama çarpışılır. Kalkan darbesini Parry'lersen duruşunu kaybeder.")
            .Tier(3, "Muhafızlar o gece kapıyı tutan Silahtar'ın yeminini taşır. Silahtar'ın kendisi hâlâ o kapının önünde, donmuş.")
            .Death(1, "Seni bir Muhafızın ceza vuruşundan tuttum. Onun önünde durma.")
            .Death(2, "Koruyacak kimsesi kalmayınca gözü döner. O hücum tek yöne gider; yana çekil.");

        Enemy(all, "Enemy_WardenLinker", "Bağlayıcı", "Bağ kuran")
            .Open("Bir yoldaşına bağ kurar ya da Muhafız çağırır. Kendisi saldırmaz.")
            .Tier(1, "Seni nasıl okur: bağlı yoldaşının arkasına, senden uzak yana siper alır.")
            .Tier(2, "Zaafı: bağ ve çağrı hazırlığının yarısından önce vurulursa kesilir. Tempo yüksekken bağlı yoldaşa inen ağır darbe bağ kuranı da sendeletir.")
            .Tier(3, "Bağlayıcılar her şeyin birbirine bağlı olduğuna inanır. O gece doğumun olduğu odada bir bağ koptu; onu hâlâ ararlar.")
            .Death(1, "Seni Bağlayıcının çağırdığı Muhafızdan tuttum. Çağrıyı yarıda kes.")
            .Death(2, "Bağlı düşmana vurduğun darbe bölünür. Önce bağı kopar.");

        Enemy(all, "Enemy_Berserker", "Zemberek", "Üç darbede durmayan")
            .Open("Üç darbeyle gelir ve üçünde de durmaz. Kısa sendelemeler zincirini kesmez.")
            .Tier(1, "Seni nasıl okur: uzaklaşırsan atılır. Sıçrayıp ezmenin dairesi uyarı anında yere kilitlenir.")
            .Tier(2, "Zaafı: üçüncü darbe ağırdır ve Parry'lenmez; çarpış ya da kaç. Ardından büyük bir açıklık bırakır: o an senindir. Gard ve denge kırılması zincirini keser.")
            .Tier(3, "Zemberekler o gece çatlayan yıldızın sesiyle kuruldu ve hâlâ boşalmadı. Sırtındaki anahtar hızlanıyorsa geliyordur; durduysa boşalmıştır.")
            .Death(1, "Seni bir Zemberek'in üçüncü darbesinden tuttum. Üçüncüyü Parry'lemeye çalışma.")
            .Death(2, "İniş dairesi kilitlenmişti; sen hâlâ içindeydin.");

        Enemy(all, "Enemy_Colossus", "Kıyıcı", "Yavaş ve ağır")
            .Open("Büyük, yavaş, ağır. Kısa sendelemeler ona işlemez; yalnız denge kırılması onu durdurur.")
            .Tier(1, "Seni nasıl okur: yer vuruşu bir alanı kaplar, süpürmesi önündeki her şeyi alır.")
            .Tier(2, "Zaafı: yavaş döner. Yanına, en iyisi arkasına geç: arkadan gelen vuruş dengesini çok daha hızlı kırar. Süpürmesi Parry'lenmez ve çarpışmada çok güçlüdür.")
            .Tier(3, "Kıyıcılar saniyenin dışında büyüdü. Onlar için yirmi yıl bir nefestir; hâlâ o geceye doğru yürüyorlar.")
            .Death(1, "Seni bir Kıyıcının süpürmesinden tuttum. Önünde durma, yanına yürü.")
            .Death(2, "Yer vuruşu bir alandır. Dash ile dışına çık.");
    }

    // Bosslar: sayfa ilk karsilasmada, satirlar yenildikce (1 / 3 / 5) acilir --------------------------
    private static PediaPage Defeats(this PediaPage p, int n, string text, PediaVoice voice = PediaVoice.Kayit)
    {
        return p.Count(PediaRules.KillKey(p.enemyKey), n, text, voice);
    }

    private static void Bosses(List<PediaPage> all)
    {
        Enemy(all, "Enemy_Boss", "Büyük Şeytan", "Ham güç", PediaCategory.Bosslar)
            .Open("\"Ya seni ben yaparım ya da sen beni.\" Seni form seçimine götüren kapı.")
            .Defeats(1, "İki evresi var. İlki kombo, atılma ve kızıl yer vuruşu; Kor çağırır. İkincisinde uzak durur: mermi halkası, yelpaze, sıçrayıp ezme.")
            .Defeats(3, "Zaafı: saldırısından sonra açıktır ve o an savunmaz. Mermilerini Saptırabilirsin. Çağırdığı Korları fitil yanmadan sersemlet.")
            .Defeats(5, "O gece saniyenin kapısına ilk o geldi. Bebeği kimin alacağını değil, bebeğin ne olacağını sordu. Cevabı hâlâ sende arıyor.", PediaVoice.Hikaye)
            .Death(1, "Seni Büyük Şeytan'ın önünde tuttum. Kızıl yer vuruşu Parry'lenmez; kızılı görünce Dash.")
            .Death(2, "İkinci evrede uzaklaşır. Mermiler gelirken Saptır; kaçmak tek yol değil.");

        Enemy(all, "Enemy_BossEcho", "Büyük Şeytan'ın Yankısı", "Bir anı: kısa ve hızlı", PediaCategory.Bosslar)
            .Open("Büyük Şeytan'ın hızlı bir anısı. Aynı hamleler, daha kısa aralarla.")
            .Defeats(1, "Kombo, atılma ve yer vuruşu; ikinci evrede mermi halkası ve yelpaze. Bekleme süreleri asıl Şeytan'dan kısadır.")
            .Defeats(3, "Yankı daha sık saldırır ama uyarıları kısalmaz. Acele etme; her uyarının sonunu bekle.")
            .Death(1, "Seni Yankı'dan tuttum. Hızlı olması acele etmeni gerektirmez.");

        // Hat 3A: Ortak A'nin mini bossu (yazi-masasi-2 3.1).
        Enemy(all, "Enemy_OrsParcasi", "Örs Parçası", "Vurduğunu sayan", PediaCategory.Bosslar)
            .Open("Kızıl Örs'ün çatlayıp düşmüş bir parçası. Kendi ritmi yok: ona indirdiğin her darbeyi sayar ve geri verir.")
            .Defeats(1, "Kombon bitince ya da bir saniye vurmazsan, ona kaç kez vurduysan o kadar çekiç darbesi gelir; senin vurduğun ritimle. Göğsündeki kalp, gelecek ritmi önceden çalar.")
            .Defeats(3, "Hepsini Kusursuz Parry'lersen sendeler ve sonraki kombonun ilk iki vuruşunu saymaz. Kısa ve ölçülü vur: kısa zincir okunur. İkinci evrede sona kızıl bir darbe ekler; onu Dash'le.")
            .Defeats(5, "Kalp atar ama kendi sesi yoktur. Yıldızın kalbinden kopan her parça, duyduğu ilk ritmi taklit eder. Senin ritmin.", PediaVoice.Hikaye)
            .Death(1, "Seni Örs'ün önünde tuttum. Altı vuruş altı darbe demek. Az vur, ritmini duy.")
            .Death(2, "Sondaki kızıl darbe Parry'lenmez. Işıkların yanında kızıl olanı gördüysen kaçmaya hazırlan.");

        Enemy(all, "Enemy_DemonKing", "Demon King", "Halkını koruyan hükümdar", PediaCategory.Bosslar)
            .Open("\"Halkım için. Senin için bile.\" Babanın sesi kalın ve yorgun.")
            .Defeats(1, "Gardı vardır; kombo, kızıl yer vuruşu ve gecikmeli vuruşla gelir, Suikastçı ve Büyücü çağırır. İkinci evrede yakına gelir: dörtlü zincir, sıçrayıp ezme.")
            .Defeats(3, "Zaafı: gecikmeli vuruşu erken Parry'yi cezalandırır; inişini bekle. Çağırdığı Suikastçılar gizlilikten çıkarken ses verir.")
            .Defeats(5, "O gece emri o verdi, ama son anda duraksayan onun emrini taşıyan eldi. Bunu bildiğini sanmıyorum.", PediaVoice.Hikaye)
            .Death(1, "Seni babanın önünde tuttum. Dörtlü zincirin son darbesine kadar sabret.")
            .Death(2, "Çağrıları dövüşü kalabalıklaştırır. Önce çağrılanı bitir.");

        Enemy(all, "Enemy_Heroine", "Heroine", "Eski kahraman: hızlı ve okuyan", PediaCategory.Bosslar)
            .Open("\"Seni kimsenin silahı olma diye kaçırdım.\" Annenin kılıcı hâlâ hızlı.")
            .Defeats(1, "Beşli zincir, gard, gecikmeli vuruş ve atılma. İkinci evrede altılı zincir, sıçrama ve Düellocu ile Nişancı muhafızları gelir.")
            .Defeats(3, "Zaafı: uzun zincirlerinin sonunda açıklık bırakır. Zinciri sayarak savun; son darbeden sonra vur.")
            .Defeats(5, "Seni benim elimden aldı ve koşmaya başladı. Saniye ona yirmi yıl verdi; o yirmi yılı seni saklamaya harcadı.", PediaVoice.Hikaye)
            .Death(1, "Seni annenin önünde tuttum. Altılı zincir altı darbedir; beşte vurma.")
            .Death(2, "Muhafızları seni ondan ayırır. Nişancının çizgisini unutma.");

        Enemy(all, "Enemy_ShadowDemon", "Reddedilen Yarı: İblis", "Ayna: senin vazgeçtiğin", PediaCategory.Bosslar)
            .Open("İnsan yolunu seçtin; bu, geride bıraktığın yarın. İblis fiilleriyle dövüşür.")
            .Defeats(1, "Zincir, gölge atılması, Kanlı Kabul, sıçrama ve gecikmeli vuruş. Senin savaş tarzını okur ve ona karşı taktik seçer.")
            .Death(1, "Seni kendi yarının önünde tuttum. Sana en çok yaptığını yapacak; alışkanlığını değiştir.");

        Enemy(all, "Enemy_ShadowHuman", "Reddedilen Yarı: İnsan", "Ayna: senin vazgeçtiğin", PediaCategory.Bosslar)
            .Open("İblis yolunu seçtin; bu, geride bıraktığın yarın. İnsan fiilleriyle dövüşür.")
            .Defeats(1, "Gard ve karşı vuruş, gecikmeli vuruş, zincir, atılma. Yakında saldırırsan kısa, dokunulmaz bir yan Adım atar.")
            .Death(1, "Seni kendi yarının önünde tuttum. Adım'ından sonra hemen vurma; bir an bekle.");
    }

    // Mekanikler: hep acik; derin satirlar sayaclarla --------------------------------------------------
    private static void Mechanics(List<PediaPage> all)
    {
        Page(all, "mekanik.tempo", PediaCategory.Mekanikler, "Tempo", "İki kalbin aynı ritme oturması", null)
            .Open("Tempo 0 ile 100 arasındadır. 40'ta birinci, 70'te ikinci, 90'da üçüncü kademeye çıkarsın (T1, T2, T3).")
            .Open("Kademe yükseldikçe hasarın ve hızın artar. Hasar alınca Tempo düşer; uzun süre savaşmazsan da yavaş yavaş iner.")
            .Count(PediaRules.KeyTierT3, 1, "T3'e çıktın. Bu kademede infaz açılır ve Önsezi en uzun haliyle görünür.")
            .Story("Doğduğun gece iki kalbin farklı ritimde attı. Tempo, onların bir an için aynı ritme oturmasıdır.");

        Page(all, "mekanik.onsezi", PediaCategory.Mekanikler, "Önsezi", "Bir sonraki saniyeyi görmek", null)
            .Open("Tempo T1 ve üstündeyken yakın dövüş saldırısının yeri önceden görünür: düşmanın mor, yarı saydam bir hayaleti saldırı yönüne konur.")
            .Open("Hayalet, kademen yükseldikçe daha erken belirir (T1 0,3 sn, T2 0,5 sn, T3 0,8 sn). Saldırının zamanı, alanı ve hasarı değişmez; yalnız görünür.")
            .Count(PediaRules.KeyOnsezi, 5, "Hayaleti görünen düşmana vurmak saldırısını keser; hayaletin izine doğru atılan Dash seni düşmanın arkasına taşır.")
            .Count(PediaRules.KeyOnsezi, 15, "Hayaleti görünen saldırıda Kusursuz Parry penceresi biraz uzar. T3'te zincirin sonraki hamlesi de soluk bir hayalet olarak görünür ve onu mühürleyebilirsin.")
            .Story("Doğduğun saniye senin içinde hâlâ duruyor. Önsezi o saniyenin sana bıraktığı tek armağan.");

        Page(all, "mekanik.parry", PediaCategory.Mekanikler, "Parry", "Darbeyi kılıcınla karşılamak", null)
            .Open("Darbe gelirken savuşturma tuşu kısa bir pencere açar. Pencere doğru yöne bakarken açıksa darbe karşılanır ve sana Tempo ile karşılık gücü kalır.")
            .Open("Kızıl uyarılı saldırılar Parry'lenmez. Onlardan Dash ile kaçılır ya da çarpışılır.")
            .Count(PediaRules.KeyParry, 10, "Boşa açılan pencere bedelsiz değildir: bir an savunmasız kalırsın. Pencereyi darbeye göre aç, düşmanın kalkışına göre değil.")
            .Count(PediaRules.KeyParry, 40, "Darbeyi karşıladığın an düşman toparlanırken açıktır. Parry'den hemen sonraki vuruş karşılık gücünü taşır.")
            .TrialOf(TrialParry);

        Page(all, "mekanik.kusursuz", PediaCategory.Mekanikler, "Kusursuz Parry", "Pencerenin ilk anı", null)
            .Open("Pencereyi darbenin inişine en yakın anda açarsan Kusursuz Parry olur: düşman sendeler, bıçağında beyaz bir kırık çizgi belirir.")
            .Count(PediaRules.KeyPerfectParry, 5, "Kusursuz Parry bazı zincirleri yarıda keser, Kor'un patlamasını söndürür ve Suikastçının atılmasını kırar.")
            .Count(PediaRules.KeyPerfectParry, 25, "Odaklı Parry: son anda saldırmadıysan, Dash atmadıysan ve sendelemiyorsan pencere daha hızlı açılır. Kısa, yüksek bir \"tin\" sesi bunu haber verir.")
            .TrialOf(TrialPerfect);

        Page(all, "mekanik.saptirma", PediaCategory.Mekanikler, "Saptırma", "Mermiyi geri yollamak", null)
            .Open("Merminin geldiği anda açılan Parry onu Saptırır: mermi döner ve önündeki düşmana çarpar.")
            .Count(PediaRules.KeyDeflect, 5, "Büyücü, Atılgan, Nişancı ve boss mermileri Saptırılabilir. Geri dönen mermi yolundaki düşmana çarpar.");

        Page(all, "mekanik.dash", PediaCategory.Mekanikler, "Dash", "Darbeden çıkmak", null)
            .Open("Dash kısa bir atılmadır; atılma sırasında darbe sana işlemez. Kızıl, Parry'lenmeyen saldırılardan çıkmanın yolu budur.")
            .Count(PediaRules.KeyDodge, 10, "Darbeye en yakın anda atılan Dash son an kaçınmadır. Saldıranın toparlanması kısa bir süre açık kalır.")
            .Count(PediaRules.KeyLastMomentDodge, 10, "Alan saldırılarından (yer vuruşu, patlama, Ses Patlaması) Dash ile çıkılır; Parry ve çarpışma onlara işlemez.")
            .TrialOf(TrialDash);

        Page(all, "mekanik.carpisma", PediaCategory.Mekanikler, "Çarpışma", "Kılıç kılıca", null)
            .Open("Saldırın düşmanın saldırısıyla aynı anda inerse kılıçlar çarpışır. Kazanan karşısındakini geri iter; ezici kazanan gardını da kırar.")
            .Open("Çarpışmada silahının ağırlığı ve savuruşunun türü önemlidir: silah sayfasındaki Clash ekseni bunu gösterir.")
            .Count(PediaRules.KeyClash, 10, "Parry'lenmeyen ağır darbelerin çoğu çarpışılabilir: Düellocunun ağır inişi, Muhafızın ceza vuruşu, Zemberek'in üçüncü darbesi.");

        Page(all, "mekanik.gard", PediaCategory.Mekanikler, "Gard ve Denge", "Üç ayrı kaynak", null)
            .Open("Düşmanların canı, gardı ve dengesi ayrı kaynaklardır. Gard önden gelen darbeyi azaltır; bitince bir süre açık kalır.")
            .Open("Denge ağır darbelerle düşer; kırılınca düşman sendeler. Gard ve denge birlikte kırılırsa çifte kırılma olur: uzun bir açıklık.")
            .Count(PediaRules.KeyDoubleBreak, 3, "Arkadan ve yandan gelen vuruşlar bazı düşmanların dengesini çok daha hızlı kırar: Muhafız ve Kıyıcı en belirgin olanlar.");

        Page(all, "mekanik.kizil", PediaCategory.Mekanikler, "Kızıl Uyarı", "Parry'lenmeyen", null)
            .Open("Savaş alanında parlak kızıl yalnız kritik tehdittir: Parry'lenmeyen saldırının uyarısı.")
            .Open("Hiçbir şey bir uyarının süresini kısaltamaz. Hızlanan düşman daha sık gelir, ama her uyarısı tam süredir.");

        Page(all, "mekanik.formlar", PediaCategory.Mekanikler, "Formlar", "Kırık Boynuz ve Kana Teslim", null)
            .Open("Büyük Şeytan yenilince bir kez seçersin. Seçmeden önce iki tarafın araçlarını da kullanırsın.")
            .Open("Kırık Boynuz (İnsan): ritimli üçlü kombo, Adım (uzun dokunulmazlıklı kısa Dash), geniş Parry penceresi; Kusursuz Parry kendiliğinden karşı vurur.")
            .Open("Kana Teslim (İblis): sonu olmayan zincir kombo, düşmanların içinden geçen Gölge Atılması. Parry yerine Kanlı Kabul: darbeyi bile bile yersin, hasarın bir kısmı Tempo'ya ve sonraki vuruşa döner.")
            .Count(PediaRules.KeyBloodAccept, 10, "Kanlı Kabul de doğru yöne bakmayı ister. Kızıl, alan ve mermi darbeleri kabul edilemez.")
            .Story("İki kalpten birini seçmek ötekini öldürmek değildir. O yarı seni rotanın sonunda bekler.");
    }

    private static PediaPage OpenAt(this PediaPage p, string counter, int value)
    {
        p.openCounter = counter;
        p.openAt = value;
        return p;
    }

    private static PediaPage TrialOf(this PediaPage p, string trialId)
    {
        p.trialId = trialId;
        return p;
    }

    // Silahlar: Silah Kimligi aciklamasi; her silahin kendi sayfasi calisma aninda (WeaponDatabase) eklenir --------
    public const string WeaponIdentityPage = "silah.kimlik";

    private static void Weapons(List<PediaPage> all)
    {
        Page(all, WeaponIdentityPage, PediaCategory.Silahlar, "Silah Kimliği", "Altı eksen", null)
            .Open("Her silahın altı eksenli bir çizelgesi vardır. Değerler silahın kendi verisinden hesaplanır; dövdükçe çizelge de büyür.")
            .Open("Hız: saniyede kaç darbe indirdiğin ve ilk darbenin ne kadar erken geldiği.")
            .Open("Erişim: kılıcının ne kadar uzağa uzandığı.")
            .Open("Clash: kılıç kılıca geldiğinde silahının ağırlığı.")
            .Open("Gard baskısı: tek darbenin düşman gardını ne kadar erittiği.")
            .Open("Alan kontrolü: bir savuruşun taradığı yay; kalabalığa karşı değeri.")
            .Open("Akıcılık: kombo penceresi, ritim ve ıskaladığında ne kadar açık kaldığın.")
            .Open("Çizelgede silahın en zayıf ekseninden kızıl bir çatlak çıkar: silahın nereden kırıldığını gösterir. Ölçü, başlangıç kılıcıdır.");
    }

    // Muhurdarlar: armagani ilk alininca acilir; armagan listesi calisma aninda SealBoonCatalog'dan ----------
    private static void Keepers(List<PediaPage> all)
    {
        Page(all, "muhur.genel", PediaCategory.Muhurdarlar, "Mühürdarlar", "Yıldızın dört kırık organı", null)
            .Open("Oda kapılarında Mühürdarların işaretlerini görürsün. Bir Mühürdar'ın kapısından geçmek ondan bir armağan almaktır; armağan koşu bitince söner.")
            .Open("Oda bittiğinde Tempo kademen kapıların ne kadar uzaktan okunacağını belirler: T1 Mühürdar'ı, T2 armağanı, T3 nadirliği gösterir.")
            .Story("Yıldız çatladığında dört parçası saniyenin çevresine düştü. Her biri saniyenin kendi istediği yöne çözülmesini ister. Armağan vermeleri bu yüzden.");

        string[] lore =
        {
            "Yıldızın saati. Saniyeyi o durdurdu; şimdi onu kendi temposunda çözmek istiyor.",
            "Yıldızın kalbi. İki kalbinin ritmini kıskanır; ağırlık ve darbe ister.",
            "Yıldızın sesi. Yaptığın her şeyi bir kez daha söyler, çünkü o gece ilk sesi duyan oydu.",
            "Yıldızın çekimi. Her şeyi kendine, yani saniyenin ortasına çekmek ister.",
        };
        string[] names = { "Çatlak Saat", "Kızıl Örs", "Yankı Korosu", "Dipsiz Kuyu" };
        string[] themes = { "Zamanı ve Tempo'yu büker.", "Ağırlık, gard kırma, sarsıntı.", "Yaptığın şey tekrar eder.", "Çekim ve alan." };
        for (int k = 0; k < 4; k++)
        {
            PediaPage p = Page(all, "muhur." + k, PediaCategory.Muhurdarlar, names[k], themes[k], PediaRules.KeeperFlag(k))
                .Open(themes[k] + " Aldığın armağanları aşağıda görürsün.")
                .Story(lore[k]);
            p.keeper = k;
        }
    }

    // Mühürlü elit (3A): ilk muhurlu elit gorulunce acilir; Muhurdar satirlari o muhru tasiyan elit gorulunce --------
    private static void SealedElites(List<PediaPage> all)
    {
        Page(all, "dusman.muhurlu", PediaCategory.Dusmanlar, "Mühürlü Elit", "Armağanın bedeli", PediaRules.SealedEliteFlag)
            .Open("Başının üstünde bir Mühürdar'ın işaretini taşıyan elit. Mühür, en son aldığın armağanın Mühürdar'ınındır ve onun gücünü sana karşı kullanır.")
            .Count(PediaRules.SealedSeenKey(0), 1, "Kum saati (Çatlak Saat): hazırlıkları 0,2 saniye kısalır. Uyarı yine adil sınırın altına inmez; erken davran.")
            .Count(PediaRules.SealedSeenKey(1), 1, "Örs (Kızıl Örs): gardına 1,4 kat baskı yapar ve darbesi daha sert sarsar. Gardla karşılamak yerine Parry ya da Dash.")
            .Count(PediaRules.SealedSeenKey(2), 1, "Üç halka (Yankı Korosu): her üçüncü saldırısı yarım saniye sonra aynı yerde mor bir yankıyla tekrar eder. Vuruştan sonra yerinde kalma.")
            .Count(PediaRules.SealedSeenKey(3), 1, "İç içe daire (Dipsiz Kuyu): saldırıya hazırlanırken seni hafifçe kendine çeker. Dash çekimi keser.")
            .Count(PediaRules.SealedEliteKills, 3, "Mühür, koşuda aldığın son armağana göre değişir. Hangi mührü göreceğini kapıyı seçerken sen belirlersin.")
            .Story("Mühürdarlar armağanlarını karşılıksız vermez. Verdikleri her güç, saniyenin başka bir köşesinde birinin elinde sana döner.");
    }

    // Dunya ve NPC'ler -----------------------------------------------------------------------------
    private static void World(List<PediaPage> all)
    {
        Page(all, "dunya.saniye", PediaCategory.Dunya, "Duran Saniye", "Burası", null)
            .Open("Doğduğun saniye dünyadan koptu ve donup kaldı. Hub o saniyedir; parçalar havada asılı.")
            .Count(PediaRules.KeyRuns, 5, "Her gün parçalar merkezden biraz uzaklaşır. Saniye seni her seferinde biraz daha zor geri çekiyor.", PediaVoice.Hikaye);

        Page(all, "dunya.ebe", PediaCategory.Dunya, "Ebe", "Bu defterin sahibi", null)
            .Open("O gece seni ilk tutan el benimdi. İki kalbinin ilk vuruşunu duyan tek kişi benim.")
            .Open("Bu defter o saniyenin kaydıdır. Gördüğün her düşman, öğrendiğin her şey buraya yazılır; sen yaşadıkça yazılır.")
            .Count(PediaRules.KeyDeaths, 1, "Yine doğdun. Ben yine tuttum.", PediaVoice.Hikaye);

        Page(all, "dunya.dogus", PediaCategory.Dunya, "Yeniden Doğuş", "Ölüm burada bir son değil", null).OpenAt(PediaRules.KeyDeaths, 1)
            .Count(PediaRules.KeyDeaths, 1, "Ölünce yıldız seni doğduğun saniyeye geri çeker. Koşudan kalan altın ve eşya seninle gelir; koşunun armağanları söner.")
            .Count(PediaRules.KeyDeaths, 3, "Seni öldüren düşmanın sayfasına bir kenar notu düşerim. Notlar sınırlıdır; ölüm öğretir, ama ödül değildir.", PediaVoice.Kenar)
            .Count(PediaRules.KeyDeaths, 10, "Kaç kez doğduğunu sayıyorum. Sen saymıyorsun; iyi.", PediaVoice.Hikaye);

        Page(all, "dunya.yildiz", PediaCategory.Dunya, "Yıldız", "Dünyanın nabzını tutan", null)
            .Open("Doğduğun gece iki kalbin farklı ritimde attı ve dünyanın nabzını tutan yıldız çatladı.")
            .Story("Çatlak kapanırsa saniye de kapanır. Ne olacağını iki kalbin hangi ritme oturduğu belirler.");
    }
}
