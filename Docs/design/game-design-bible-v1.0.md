# TempoBlade — Game Design Bible

**Sürüm:** 1.0  
**Tarih:** 28 Kasım 2026  
**Durum:** On bir tasarım görüşmesinin karar kaydı; uygulama ve dengeleme öncesi.  
**Kapsam:** Dövüş, silahlar, kalıcı ilerleme, ekonomi, hikâye ile mekanik entegrasyonu, Hub, NPC'ler, run yapısı, Skill Tree ve dükkân.

> **Tasarım cümlesi:** Dövüş bir ritim, build bir beat. TempoBlade bir ritim oyunu değil; oyuncunun kendi dövüş temposunu yarattığı bir aksiyon roguelite oyunudur.

## Belge nasıl okunmalı?

- **Karar:** Tasarım görüşmelerinde kabul edilen kural veya yön. Uygulanmış olduğu anlamına gelmez.
- **Çalışma tasarımı:** Kabul edilen yönün somutlaştırılması; sayılar, örnekler ve ayrıntılar dengeleme sırasında değişebilir.
- **Açık konu:** Henüz kesin karar verilmeyen veya prototiple doğrulanması gereken mesele.

Bu belge, `silah-esya-nabiz.md` (28.11.2026) adlı ilk öneriyi ve onu izleyen 11 aşamalı görüşmeyi birleştirir. Sonraki kullanıcı kararları ilk önerinin çelişen hükümlerinin yerine geçer. Mevcut Skill Tree ekran görüntüsü görsel yeniden tasarımın girdisidir. Repo ve çalışan oyun ayrıca incelenmemiştir. Bu belge bir kod durum raporu, eksiksiz hikâye senaryosu veya nihai uygulama yol haritası değildir.

## İçindekiler

1. [Ölçü ve Kombo Sistemi](#1-ölçü-ve-kombo-sistemi)
2. [Silahların Kimliği](#2-silahların-kimliği)
3. [Silah Geliştirme ve Nadirlik](#3-silah-geliştirme-ve-nadirlik)
4. [Eşya Ekonomisi](#4-eşya-ekonomisi)
5. [Nabız ve Build Sistemi](#5-nabız-ve-build-sistemi)
6. [İnsan ve İblis Entegrasyonu](#6-insan-ve-iblis-entegrasyonu)
7. [Hikâye ve Hub İlerlemesi](#7-hikâye-ve-hub-ilerlemesi)
8. [İmza ve İleri Seviye Mekanikler](#8-imza-ve-ileri-seviye-mekanikler)
9. [NPC'ler](#9-npcler)
10. [Runların Lineerliği ve Rastgeleliği](#10-runların-lineerliği-ve-rastgeleliği)
11. [Skill Tree ve Dükkân](#11-skill-tree-ve-dükkân)
12. [Sistemlerin Birlikte Çalışması](#12-sistemlerin-birlikte-çalışması)
13. [Mevcut Durum ve Değişiklik Özeti](#13-mevcut-durum-ve-değişiklik-özeti)
14. [Açık Kararlar ve Doğrulama](#14-açık-kararlar-ve-doğrulama)

---

## 0. Oyun kimliği ve tasarım ilkeleri

TempoBlade'in merkezinde hızlı, okunabilir ve öğrenilebilir yakın dövüş; Vuruş, Dash, Parry, Clash ve tempo yönetiminin birleşimi; yarı insan yarı iblis bir kahramanın hikâyesi ve runlar boyunca süren kalıcı gelişimi bulunur.

| İlke | Tasarıma etkisi |
|---|---|
| Ritim hissi, ritim oyunu değil | Müziğin vuruşlarına tuş basmak zorunlu değildir. Oyuncu kendi saldırı ve savunma ritmini oluşturur. |
| Kolay giriş, derin ustalık | Oyuncu her alt sistemi takip etmeden dövüşebilir; bilinçli kullanım daha fazla kontrol ve verim sağlar. |
| Silahın kimliği sayılardan önce gelir | Silah seçimi bir dövüş tarzı seçimi olmalıdır. Nadirlik yeni davranışlar, seviyeler güç artışı getirir. |
| Teşvik, dayatma değil | Ganimet sistemi oynayışı ödüllendirir, tek bir öldürme biçimine mahkûm etmez. |
| Kalıcı ilerleme anlamlıdır | Ölüm bütün gelişimi silmez; bir sonraki run için yeni seçenekler ve hikâye fırsatları doğurabilir. |
| Yaşayan Hub | Oyuncunun ilerlemesi mekâna, NPC'lere, ilişkilere ve açılan işlevlere yansır. |
| Kontrollü rastgelelik | Hikâyenin omurgası korunurken oda dizilimi ve içerikleri runlar arasında değişir. |
| İnsan ve İblis birer felsefedir | Formlar farklı mekanik uzmanlıklar sunar; birinin seçilmesi diğer dövüş tarzlarını bütünüyle yasaklamaz. |

### Temel oynanış döngüsü

**Hub'da hazırlık → run'a çıkış → oda seçimleri ve dövüş → ganimet, keşif ve boss karşılaşmaları → ölüm veya run tamamlanması → Hub'a dönüş ve yeni gün → silah/skill/Nabız geliştirme, NPC etkileşimleri → yeni run.**

Kalıcı ilerleme ile run'a özgü geçici etkiler ayrı tutulur. Ana sistemler oyuncuya aşamalı öğretilir; bütün mekanikler ilk run'da yüklenmez.

---

## 1. Ölçü ve Kombo Sistemi

### 1.1. Ana Ezgi ve Ölçü

**Karar:** Mevcut normal saldırı zincirleri (`comboSteps`, Ana Ezgi) korunur. Oyuncu normal saldırılarını art arda yaparak silahının doğal saldırı animasyonlarını gerçekleştirir. Ölçü bunun üzerine kurulan, farklı dövüş eylemlerini birleştiren otomatik özel kombo sistemidir.

| Nota | Eylem | Kayıt anı |
|---|---|---|
| V | Vuruş | Saldırı başladığında; isabet şartı yoktur. |
| A | Atılma (Dash) | Atılma başladığında. |
| S | Savuşturma (Parry) | Başarılı Parry gerçekleştiğinde. |
| Ç | Çarpışma (Clash) | Başarılı silah çarpışmasında. |
| – | Es | Saldırı animasyonu sonrasında tanımlı bekleme aralığında. |

Bir **Kalıp**, eylem notalarından oluşan silah kombosudur. Tamamlandığında son saldırı özel animasyona ve etkiye sahip **Vurgu** saldırısına dönüşür.

### 1.2. Kurallar

- Kalıp uzunluğu ve zamanlama pencereleri silaha göre değişir; evrensel 2–4 nota ve 1,1 saniye sınırı uygulanmaz.
- Eşleşme otomatik gerçekleşir; oyuncunun ek kombo tuşu kullanması gerekmez.
- Aynı anda birden fazla kalıp eşleşirse daha uzun kalıp önceliklidir. Örneğin `V V A V`, `A V`'den önce değerlendirilir.
- Normal koşullarda Vurgu sonrasında nota hafızası sıfırlanır. Mitik güçler kontrollü istisnalar oluşturabilir.
- Yalnızca tek Es kullanılabilir; ardışık iki Es kalıbı kabul edilmez. Es aralığı silahın saldırı temposuna ve animasyonunun bitişine uygun tanımlanır.
- Türün ortak kalıpları ve silaha özgü kalıplar birlikte bulunabilir. Her özel kombonun kendine özgü saldırı animasyonu olmalıdır.
- Özel kombolar yalnız hasar çarpanı değil; gard kırma, alan kontrolü, menzil, denge hasarı ve tempo gibi durumsal avantajlar da sunabilir.

### 1.3. Kalıp örnekleri (nihai içerik değil)

| Kalıp | Notalar | Amaç |
|---|---|---|
| Sokul | A V | Dash sonrası menzil kapatan saldırı |
| Karşılık | S V | Parry sonrasında güçlü karşı saldırı |
| Sabırlı İğne | V – V | Hançerle bilinçli beklemeyi ödüllendirme |
| Zırh Söken | V V A V | Hançerle gard ve denge kırma |
| Çelik Cevap | Ç V | Clash sonrasında geniş alan saldırısı |

İlk belgedeki `– – V` kalıbı tek Es kararıyla geçersizdir. Tırpanın `V A V A` örneği de son saldırının V olması yönündeki başlangıç kuralına ters düşer; özel saldırı sayılan Dash istisnası mı yoksa yeni kalıp mı kullanılacağı açık konudur. Örnekteki isim, hasar, menzil ve seviye kilitleri yeniden dengelenecektir.

### 1.4. Arayüz

Küçük bir nota şeridi son eylemleri ve tamamlanmak üzere olan kalıpları gösterir. Silah başına Kalıp Defteri açık ve kilitli komboları açıklar. HUD, oyuncunun gözünü düşmanlardan ayırmasını gerektirmemelidir. Kalıp sayısı, kısa komboların sürekli tetiklenmesi ve isabet etmeyen saldırılarla kombo hazırlama davranışı prototipte değerlendirilir. İlk belgedeki silah başına en çok beş kalıp önerisi kesin sınır değildir.

---

## 2. Silahların Kimliği

### 2.1. İlk içerik kapsamı

**Karar:** Sekiz temel türün her birinden başlangıç geliştirme kapsamına bir silah girer. Bu, sekiz silahın da ilk run'da oyuncuya verilmesi anlamına gelmez.

| Tür | Önerilen oynanış kimliği | Aday silah (örnek) |
|---|---|---|
| Kılıç | Dengeli, düzenli saldırılar | Yetim Çelik (başlangıç adayı) |
| Çift Hançer | Hız, hareketlilik, kısa menzil | İğne / Kombo Hançeri |
| Katana | Hassas zamanlama, Clash ve karşılık | Diyapazon |
| Büyük Kılıç | Ağır vuruşlar, bekleme ve güç | Kızıl Yük |
| Tırpan | Alan kontrolü, hareket hâlinde saldırı | Orak Gölge |
| Mızrak | Menzil ve mesafe kontrolü | Henüz belirlenmedi |
| Savaş Çekici | Denge ve zırh kırma | Henüz belirlenmedi |
| Çift Kılıç | Kesintisiz saldırı zincirleri | Henüz belirlenmedi |

Ebeveyn bosslarından elde edilebilecek Annenin Kılıcı / Babanın Boynuzu ilk belgedeki hikâye silahı adaylarıdır; ayrı bir tür veya kesin ödül olarak tanımlanmış değildir.

### 2.2. Tür ve bireysel silah ayrımı

- Aynı türden silahların dahi normal saldırı animasyonları kendilerine özgü olur.
- Türler ortak kombo kalıplarına sahip olabilir; bireysel silahların ayrıca özel kalıpları, pasifleri, tempo davranışları, Yeminleri, aktif yetenekleri ve Mitik güçleri bulunur.
- Her silah kendine özgü bir aktif yetenek taşır; yetenek edinim anında değil, gelişim sürecinde açılır (bkz. bölüm 3).
- Oyuncu aynı anda tek silah taşır. Hub'da ve run içindeki belirli güvenli noktalarda silah değiştirebilir. Örneğin Dinlenme Odası bu işlevi sunabilir.

### 2.3. Silah edinimi

Her silah için ayrı edinme şartı belirlenebilir; tek bir evrensel düşme/edinme yolu yoktur. Örnekler: başlangıç silahı, elit ganimeti, belirli günlerde dükkâna gelen silah, nadir/gizli oda ödülü, NPC görevi, rota veya boss ödülü. Örneğin dört günde bir satışa çıkan silah özel bir stok kuralına sahip olabilir. Bunlar silaha özel tasarımda kesinleşir. Kaçırılan günlük fırsatlar ileride geri gelebilir.

**Üretim notu:** Sekiz farklı silahın özgün animasyonları ve gelişim katmanları yüksek içerik maliyeti taşır. Tür kapsamını azaltmadan, üretim paketleri sıraya konabilir; bu bir uygulama planı konusudur.

---

## 3. Silah Geliştirme ve Nadirlik

### 3.1. İki ilerleme hattı

**Seviye** silahın sayısal gücünü geliştirir; **Uyandırma** nadirlik kademesini yükselterek yeni davranışlar açar. Silahın nadirliği gelişimle artabilir. Eski +3/+6/+10 kilometre taşları kaldırılır; yeni kademe sistemi bunların yerini alır.

**Karar:** Maksimum silah seviyesi +15, nadirlik sayısı beştir. Aşağıdaki ara tavanlar son görüşmede kabul edilen çalışma dağılımıdır; ekonomi testleri sırasında değiştirilebilir.

| Nadirlik | Katman | Seviye tavanı | Kazanım |
|---|---|---:|---|
| Normal | Çelik | +2 | Temel silah ve kombolar |
| Nadir | Akort | +5 | Bireysel kimlik pasifi, yeni kalıplar |
| Destansı | Ses | +8 | T2/T3 gibi tempo kademelerine bağlı davranış |
| Efsanevi | Yemin | +11 | Silaha özgü Yemin seçimi; çoğu aktif yeteneğin açılması |
| Mitik | Açlık | +15 | Silaha özgü koşullu, kural bozan güç |

Nadirlik özellikleri birikerek korunur. Nadirlik artışı önceki katmanları silmez. Seviye artışının hangi sayısal özellikleri geliştireceği silah tasarımına göre belirlenebilir. Eski +10 uzmanlaşma sisteminin nasıl taşınacağı repo analizinde ayrıca incelenmelidir.

### 3.2. Yemin

Her silahın tasarlanmış, sınırlı bir Yemin seçeneği kümesi bulunur. Oyuncu Efsanevi kademede bu seçeneklerden birini seçer; daha sonra bedel karşılığında değiştirebilir. Örneğin hançer Dash veya Cadence odaklı bir Yemin sunabilir. Yemin ilgili skill ekseni ile silahın mekanikleri arasında etkileşim kurar; başka skill eksenlerini kullanmayı yasaklamaz.

Tam Yemin sayısı, değiştirme bedeli ve perk etkileşimleri yeni Skill Tree içeriği netleşince belirlenir. İlk belgedeki +1 perk rütbesi ve Dash bekleme süresi sıfırlama yalnızca örnektir.

### 3.3. Aktif silah yeteneği

Her silah bir aktif yetenek taşır. Açılma kademesi silaha göre değişebilir; çoğunlukla Efsanevi kademede, bazı silahlarda daha erken ya da daha geç açılır. Temel yaklaşım silahı edindiği anda oyuncuya bütün özellikleri vermemektir. Aktif yetenek tuşu, animasyonları, maliyeti ve bekleme süresi henüz belirlenmemiştir.

### 3.4. Mitik Açlık

Mitik özellik belirli bir dövüş şartına bağlıdır: farklı kombolar kullanmak, başarılı Parry, yüksek tempo, denge kırma veya birden çok hedefe vurma gibi. Şart karşılanınca silaha özel kural bozan güç çalışır (ör. Vurgu sonrası nota hafızası sıfırlanmayabilir).

**Karar:** Şart karşılanmadığında yalnızca Mitik özel güç devre dışı kalır. Silah nadirlik, seviye veya önceki katmanlarını kaybetmez. Mitik güç ustalığı ödüllendirir, oyuncuyu temel gücünden mahrum etmez.

### 3.5. Demirci ve başarısızlık

Hem normal seviye yükseltme hem Uyandırma, ekstra malzemeler kullanılarak %100 başarıya ulaştırılabilir. Gerekli malzeme tabanı ve ilave malzemelerin katkısı arayüzde açıkça gösterilir. Temel başarı yüzdeleri nihai değildir.

| İşlem | Başarısızlık kuralı |
|---|---|
| Erken seviye yükseltme | Yalnızca malzeme kaybı |
| Geç seviye yükseltme | Malzeme ve seviye kaybı |
| Uyandırma | Malzeme kaybı; nadirlik düşmez. Tek seferlik benzersiz anahtar korunur. |

Çalışma dağılımı: +1–+8 hedefli yükseltmelerde malzeme; +9–+15 hedefli yükseltmelerde malzeme ve bir seviye kaybı. Kesin geçiş seviyesi dengelemede doğrulanır.

Kabul edilen üç koruma:

1. Silah tamamen yok olmaz.
2. Silah nadirlik kaybetmez.
3. Silah mevcut nadirliğinin başlangıç seviyesi altına düşmez (örn. Mitik bir silah +11 altına düşmez; ara tavan dağılımı değişirse bu taban da değişir).

**Açık konu:** Uyandırma için nadirlik tavanına ulaşma koşulu çalışma tasarımının parçasıdır. Her tarifin malzeme miktarı, başarı oranı, nadirlik bazında benzersiz eşya şartları ve güvenli yolun maliyeti ekonomi tasarımında kesinleştirilecektir.

---

## 4. Eşya Ekonomisi

### 4.1. Kategoriler

| Kategori | İşlev |
|---|---|
| Genel geliştirme malzemeleri | Birden fazla türde silahın seviyesini yükseltme |
| Silah türü malzemeleri | Belirli bir türü geliştirme ve Uyandırma |
| Özel malzemeler | İleri geliştirme, Uyandırma, şans desteği |
| Benzersiz eşyalar | Kalıcı sistem, oda veya mekanik kilidi açma |
| Plaklar | Nabız jetonları açma |
| Tüketilebilir eşyalar | Run içinde yalnızca oda geçişlerinde kullanılan geçici etkiler |
| Görev eşyaları | NPC görevleri, gizli içerikler ve hikâye |

Eşyalar beş nadirlik kademesini kullanır: Normal, Nadir, Destansı, Efsanevi, Mitik. Eşya nadirliği silah Uyandırması gibi yükseltilmez. Benzersizlik ayrı bir özelliktir: kayıt başına bir kez elde edilen eşya ile yüksek nadirlikte ama tekrar kazanılabilir eşya aynı şey değildir.

### 4.2. Ganimet tablosu (Loot Table)

**Karar:** İlk belgedeki öldürme biçiminin hangi eşyanın düşeceğini kesin belirlediği Kesim modeli kaldırılır. Her düşmanın kendi ganimet tablosu vardır. Silah ve dövüş davranışları uygun eşyaların ağırlığını değiştirir, eşyayı zorunlu kılmaz; tabloda bulunmayan bir eşya eklenmez.

Örnek (kullanıcı tarafından verilen model): Warrior'un tek eşya düşürme olasılığı %3 ise:

| Sonuç | Normal dağılım | Hançerle öldürme örneği |
|---|---:|---:|
| Hançer malzemesi | %1 | %2 |
| İkinci malzeme | %1 | %0,5 |
| Üçüncü malzeme | %1 | %0,5 |
| Hiç eşya düşmemesi | %97 | %97 |

Bu örnekte toplam düşme ihtimali sabittir, yalnızca düşen eşyanın koşullu dağılımı değişir. Dash, Parry, Clash, Vurgu, yüksek tempo ve infaz gibi davranışlar da ağırlıklara katkı yapabilir. Bir düşmandan düşebilecek eşya sayısı düşmana göre farklı olabilir. Birden çok ödül için çekiliş yöntemi, davranış ağırlıklarının birleşimi ve üst sınırları ayrıca tanımlanmalıdır. İlk belgedeki %25/%100 öz düşürme oranları kesin kural değildir.

### 4.3. Malzeme kaynakları ve isim örnekleri

Genel malzemeler yeni silaha geçişi kolaylaştırır. Türe özel malzemeler ilgili silahı kullanmayı teşvik eder. Alternatif kaynaklar ve bedelli veya kayıplı dönüştürme (örn. 3:1) mümkündür; doğrudan hedef malzemeyi kazanmak değerini korur.

İsim örnekleri: Ham Demir (genel); Kıvılcım Çeliği (kılıç), Gölge Lifi (hançer), Yankı Camı (katana), Kızıl Cevher (büyük kılıç), Ruh İpliği (tırpan), Delici Kristal (mızrak), Yoğunlaştırılmış Demir (çekiç), İkiz Öz (çift kılıç). Bunlar kesin eşya kataloğu değildir.

### 4.4. Envanter ve ölüm

- Envanter kapasitesi sınırsızdır; oyuncu malzemeleri yer açmak için atmaya zorlanmaz.
- Kalıcı geliştirme malzemelerinin tamamı ölüm sonrasında korunur.
- Benzersiz sistem açma eşyaları kalıcı anahtardır; kullanımda tüketilmez.
- Run'a özgü tüketilebilir etkiler geçicidir ve tüketilebilirler yalnızca oda geçişinde kullanılabilir. Önceki görüşmedeki çalışma yaklaşımı run'a özgü tüketilebilirlerin ölümle kaybedilmesidir; Hub'dan satın alınan kullanılmamış tüketilebilirler ile görev eşyalarının özel durumları ayrıca tanımlanacaktır.
- Kullanılmayan eşyalar dükkâna satılabilir (benzersiz, görev ve diğer satılamaz kategoriler için kurallar henüz belirlenmemiştir).

---

## 5. Nabız ve Build Sistemi

**Karar:** Nabız tasarımı kabul edilmiştir; nihai oyunda yer alması oynanış prototipine bağlıdır. Sistem sırayla tetiklenen, oyuncu tarafından düzenlenebilen kalıcı build halkasıdır.

### 5.1. Halka davranışı

- Halka 3–8 yuvadan oluşabilir. Oyuncu, açılmış kapasitenin üst sınırı içinde uzunluğu seçer; genişleme zorunlu değildir.
- Her yuvada bir Vuruş jetonu veya boş (Es) bulunur. Boş yuva özel bonus vermez.
- Aynı jeton aynı halkada en fazla bir kez yer alabilir.
- İblis halkası, isabet eden saldırı başına bir adım ilerler. Çok hedefli veya çok vuruşlu tek saldırı birden fazla adım üretmez. Boşa giden saldırı ilerletmez.
- Güçlü jetonlar için adım bazlı dinlenme ve gerçek zamanlı bekleme süreleri kullanılabilir. Hızlı silahlar sırf saldırı sıklığı nedeniyle kontrolsüz avantaj kazanmamalıdır.
- Halka oda geçişinde kaldığı yerden devam eder. Yalnızca Hub'daki Nabız Odası'nda düzenlenebilir.
- Oyuncu halkayı bilinçli takip etmeden de normal jeton etkilerinden yararlanabilir; ustalık, hangi etkinin ne zaman geleceğini kullanabilmesindedir.

Örnek: `Kıvılcım → Es → Yarık → Patlama` diziliminde birinci, üçüncü ve dördüncü başarılı saldırıda ilgili etkiler oluşur; ikinci boş geçer. Sonraki başarılı saldırı ilk yuvaya döner.

### 5.2. Jetonlar

Plaklar, yeni jetonları açan kalıcı kazanımlardır; elitlerden, dükkândan veya özel odalardan elde edilebilir. Jetonlar beş nadirlik kademesine sahiptir. Nadirlik yalnız büyüklüğü değil farklı işlevleri temsil edebilir. Jetonların ayrıca seviye yükseltmesi olup olmayacağı prototipten sonra kararlaştırılır; en fazla üç seviyelik model yalnızca adaydır.

| Örnek jeton | Temel etki |
|---|---|
| Kıvılcım | Tempo kazanımı |
| Yarık | Denge hasarı |
| Patlama | Alan hasarı |
| Kanatma | Zamanla hasar |
| Yankı | Gecikmeli ek saldırı |
| Açlık | Can kazanımı (Mitik Açlık katmanından farklı kavram) |

İlk belgedeki +4 tempo, ×2,5 denge hasarı, 1,6 birim alan, %30 kanama, %40 yankı, 2 can gibi değerler prototip örnekleridir; nihai dengeleme değildir. Özel jetonlar (örn. Diriliş, Kızıl Döngü) de yalnız adaydır.

### 5.3. Çakışma

Bir Vurgu, dolu ve tetiklenebilir Nabız yuvasına denk geldiğinde **Çakışma** oluşabilir. Çakışma her jetonda sabit ×1,5 değildir; etki jetona özgüdür. Örneğin Kıvılcım daha fazla tempo, Patlama daha geniş alan, Yankı ilave saldırı verebilir. Ek etkiler kendi kendilerini sonsuz kez tetiklememelidir. İnsan Kalbi ile Çakışmanın tam koşulu ayrıca tasarlanacaktır.

### 5.4. Okunurluk ve ses

Sıradaki jeton belirgin, diğerleri ikincil olmalıdır. Nota şeridi ile Nabız göstergesinin uyumu test edilir. Jetonlara kısa ve ayırt edilebilir sesler eklenmesi ilk belgeden gelen tasarım yönüdür; müzikle zorunlu senkronizasyon yoktur. HUD, düşman uyarılarını ve temel dövüş bilgilerini bastırmamalıdır.

---

## 6. İnsan ve İblis Entegrasyonu

### 6.1. İki kalp ve hikâye

Kahraman başlangıçta yarı insan, yarı iblistir. Her iki kalp de hikâyesel olarak mevcuttur; mekanik erişim sırayla açılır. İlk açılan kalp ve açılma zaman aralığı henüz belli değildir.

**Karar verilen ilerleme:**

1. Başlangıç: iki kalp mevcut, güçleri aşamalı kullanılabilir hâle gelir.
2. Form seçimi: seçilen formun kalbi baskınlaşır, reddedilen kalp mühürlenir.
3. Mühürlenen kalbin edinilmiş jetonları ve ilerlemesi silinmez; yalnız kullanım kapanır.
4. Ebeveyn bossu sonrasında reddedilen kalp yeniden açılır. Seçilen form baskın kalmayı sürdürür.

### 6.2. İşlevsel farklılıklar

| Özellik | İnsan Kalbi | İblis Kalbi |
|---|---|---|
| İlerleme tetikleyicisi | Başarılı Parry, başarılı Clash, gerçek tehlikeden Dash ile kaçınma | İsabet eden saldırı (saldırı başına bir adım) |
| Uzmanlaşma yönü | Savunma, hassasiyet, kontrol, tempo koruma | Saldırı, baskı, tempo kazanımı, ek vuruşlar |
| Örnek jetonlar | Nefes, Duruş, Okuma, Soğukkanlılık | Kıvılcım, Patlama, Kanatma, Yankı |

Boş alanda Dash, başarısız Parry ve normal yürüyüş İnsan Kalbini ilerletmez. Mevcut hareket/dövüş takip sisteminden yararlanılarak gerçek tehlikeden kaçış doğrulanabilir; teknik uygulanabilirlik repo incelemesine bağlıdır.

Kalplerin ortak jetonları ve kalbe özgü jetonları bulunur. Seçilen form özel jetonlar ve mekanik avantajlar sunar; halka uzunluğunu zorunlu artırmaz. Bir form seçimi diğer dövüş tarzlarının kullanılmasını engellememelidir. İki halka aynı anda kullanılabilir olduğunda farklı uzunluk ve farklı olay tetikleyicileriyle ilerleyebilir.

### 6.3. Skill Tree bağlantısı

Mevcut deneysel İnsan ve İblis skill ağaçları korunup yeniden tasarlanır. Dört temel eksenin yanında form uzmanlaşması olarak çalışır. Kalpler, skill ağaçları ve form güçleri aynı etkiyi gereksiz yere çoğaltmamalıdır. Tam açılma şartları, baskınlık bonusları ve reddedilen formun ağaç erişimi açık konudur.

---

## 7. Hikâye ve Hub İlerlemesi

### 7.1. Yaşayan Hub

**Karar:** Hub fiziksel ve işlevsel olarak gelişir. Yapılar bosslar, görevler, keşifler ve özel eşyalarla açılabilir; açılmış yapılar sonradan yeni işlevler kazanabilir. Başlangıçta bütün mekânlar tamamlanmış olmak zorunda değildir. Yeni NPC'ler, dekorasyon, aydınlatma ve çalışan yapılar ilerlemeyi görünür kılar.

Sistemlere ilgili fiziksel yapıya veya NPC'ye gidilerek erişilir. Tek bir genel menü veya sonradan açılan hızlı erişim bu aşamada kabul edilmemiştir. Hub kompakt ve tekrar ziyaretlerde zahmetsiz olmalıdır.

### 7.2. Kabul edilen yedi yapı

| Yapı | Temel işlevler |
|---|---|
| Demirci | Seviye yükseltme, Uyandırma, Yemin değiştirme, malzeme dönüştürme, ekstra malzemeyle başarı desteği |
| Nabız Odası | Plak/jeton açma, halka düzenleme, kalpleri yönetme ve etkileri deneme |
| Cephanelik | Silah koleksiyonu, silah seçme, karşılaştırma, bilinen edinim ipuçları |
| Eğitim Alanı | Kukla, silah ve kombo testleri, tempo/hasar geri bildirimi, düşman saldırısı simülasyonu, İmza oluşturma |
| Arşiv | Düşman bilgileri, keşfedilen ganimetler, hikâye kayıtları, boss ve run istatistikleri |
| Dükkân | Silah, malzeme, Plak, tüketilebilir ve özel eşya ticareti, günlere bağlı stok |
| Sefer Kapısı | Run başlatma, rota/bölge ile ilgili erişilebilir seçenekler ve sefer bilgisi |

İşlevler tasarım görüşmesinde önerilen kapsamı gösterir; hangi işlevin ne zaman açıldığı ve run başında doğrudan bölge seçiminin sınırları henüz belirlenmemiştir. İlk önerideki Sessiz Oda bağımsız sekizinci Hub yapısı olarak kabul edilmemiştir; İmza işlevi Eğitim Alanı'na taşınmıştır.

### 7.3. Eşikler ve benzersiz anahtarlar

İlk belgede bossların benzersiz eşya vererek mekanik açması öngörülüyordu. Aşağıdaki eşleşmeler aday başlangıç noktalarıdır; yeni zamanlamalarla uyumlandırılmalıdır.

| Aday anahtar | Aday kaynak | İşlev / güncel durum |
|---|---|---|
| Örs Parçası | İlk mini boss | Uyandırma Örsü adayı |
| Büyük Şeytan'ın Boynuzu | Ortak bölüm bossu | Nabız Odası adayı |
| Ebeveynin Mührü | Ebeveyn bossu | Reddedilen kalbin yeniden açılması; İmza da bu boss sonrasında kullanılabilir olur. |
| Ayna Kırığı | Ayna Boss | Önceki İmza/Mitik açma görevi artık geçerli değil; yeni kullanım henüz belirlenmedi. |

Benzersiz sistem anahtarları kalıcı saklanır. Yeni işlevlerin açılması yalnızca boss ganimetlerine bağlı olmak zorunda değildir.

### 7.4. Form ve gün etkisi

İnsan/İblis formu Hub'ın atmosferini, görsellerini, diyaloglarını, özel görevlerini ve hikâye içeriğini etkiler. Temel hizmetler hiçbir formda bütünüyle kaybolmamalıdır. Gün döngüsü NPC davranışlarını, stokları ve ziyaretçileri etkiler (bkz. bölüm 10).

---

## 8. İmza ve İleri Seviye Mekanikler

### 8.1. İmza

İmza, oyuncunun kendi belirlediği özel kombo kalıbıdır. **Ebeveyn bossu sonrasında** açılır. Her silahın tek İmza yuvası bulunur. Oyuncu Eğitim Alanı'nda silaha uygun hareket dizisini, bitirici etkiyi ve İmza adını belirler; burada dener ve değiştirebilir.

- İmza uzunluğu silaha uygun kurallara tabidir.
- Mevcut bir kalıbın aynısını kaydetmeme kuralı çalışma tasarımına dahildir.
- Bitirici animasyonu sıfırdan üretilmez; silaha ait tasarlanmış animasyon ve etkiler arasından seçim yapılır.
- Güç, hareket çeşitliliği ile gerçekleştirme zorluğuna bağlıdır. Başarılı Parry ve Clash gibi durumsal eylemler sıradan tekrarlardan daha zor olabilir.
- Örnek etkiler: denge kırma, alan hasarı, kanatma, tempo kazanımı, güçlü tekli saldırı.
- Normal otomatik Kalıp tetikleme kuralları ile birlikte çalışır; mevcut silah kombolarını değersizleştirmemelidir.

Tam güç hesabı, kalıp doğrulama algoritması, eşleşme önceliği ve kullanılabilir bitirici havuzları açık konulardır.

### 8.2. Ayna Boss

Ayna Boss, yalnız İmza kombolarını değil genel dövüş alışkanlıklarını da öğrenir. Hafıza runlar arasında saklanır. Yakın geçmiş davranışlarına daha çok ağırlık verme, oyuncu tarz değiştirdiğinde eski verilere saplanmama yönündeki önerilen çalışma kuralıdır.

| Davranış | Aday adaptasyon |
|---|---|
| Sürekli Dash | Gecikmeli saldırı tercihleri |
| Sürekli Parry | Aldatıcı, farklı zamanlamalı saldırılar |
| Aynı kalıbın tekrarı | Kalıba karşı uygun karşı hamle |
| Sürekli uzakta durma | Mesafe kapatan saldırılar |
| Kesintisiz saldırı | Karşı saldırı fırsatları |

Mevcut Savaş Okuyucu ve `CombatTelemetryHub` gibi davranış takibi bileşenlerinin kullanılması değerlendirilir. Boss oyuncunun anlık girdisini okuyarak hile yapmamalı; gözlenen geçmiş davranışlardan saldırı tercihleri üretmelidir. Adaptasyon sınırları, karşı hamlelerin okunurluğu, saklanan veriler ve hafıza zamanlaması test edilmelidir.

### 8.3. Geç oyun sıralaması

Kesin ilişkiler: **Ebeveyn bossu → İmza erişimi ve reddedilen kalbin açılması**; **Mitik Uyandırma → son bosstan önce erişilebilir olmalı**. Böylece oyuncu hikâyenin zirvesinde geliştirdiği güçleri kullanabilir. İmza, Mitik Uyandırma ve Ayna Boss'a erişimin kesin eşikleri hikâye/run planında netleştirilecektir. İlk belgedeki Ayna Boss sonrası İmza ve Mitik açma sırası kaldırılır.

---

## 9. NPC'ler

### 9.1. Amaç ve kapsam

Hub yalnızca hizmet menülerinden ibaret kalmaz. NPC'lerin kendilerine özgü kişilikleri, amaçları, mekanik işlevleri ve ilişkileri bulunabilir. Hades/Hades II, olaylara tepki veren konuşmalar ve yaşayan Hub açısından tasarım referansıdır; aynı ölçekte senaryo veya diyalog hacmi hedeflenmez.

### 9.2. Olay tabanlı diyaloglar

NPC'ler oyun olaylarına göre yeni konuşmalar sunar: ilk ölüm, aynı bossa yenilgiler, yeni/mitik silah kazanımı, form seçimi, yeni NPC'nin gelişi, yoldaşın yaralanması veya ebeveyn bossunun yenilmesi gibi.

**Karar:** Yeni konuşma göstergesi bulunur. Çalışma görsel dili:

| Gösterge | Anlam |
|---|---|
| Altın | Önemli hikâye, görev veya ilişki diyaloğu |
| Mavi | Yeni gündelik konuşma ya da olay tepkisi |
| Gösterge yok | Yeni konu yok; NPC'nin normal hizmetleri kullanılabilir |

Özel konuşmalar bir kez sunulur; gündelik konuşmalar seyrek tekrar eder. Her yeni run'da her NPC için zorunlu yeni diyalog yoktur. Yeni konu bulunmadığında kısa bir selam veya doğrudan hizmet erişimi yeterlidir. Olay önceliği, tekrar engelleme ve birden çok bekleyen konuşmanın sıralanması ayrı diyalog tasarımı gerektirir.

### 9.3. Aday NPC rolleri

| Rol | Muhtemel işlev |
|---|---|
| Demirci | Silah geliştirme ve Uyandırma |
| Tüccar | Ticaret ve özel stok |
| Arşivci | Düşman, run ve hikâye kayıtları |
| Nabız Muhafızı | Kalpler ve Nabız |
| Kılıç Ustası | Eğitim ve İmza |
| İnsan ve İblis karakterler | Kişisel görevler, diyaloglar, isteğe bağlı yakınlık; ayrıca kendilerine özgü işlevler |
| Savaş Yoldaşı | Run odasında destek |
| Gezgin | Belirli günlerde ziyaret ve özel karşılaşmalar |
| Gizemli NPC | Gizli görevler ve ödüller |

Bu roller kesin karakter listesi değildir; bir karakter birden fazla işlevi taşıyabilir. İnsan ve İblis kız karakterleri kullanıcı tarafından verilen örneklerdir, kesin romantizm kadrosu olarak kabul edilmez.

### 9.4. İlişkiler ve romantizm

Gizli bir ilişki sistemi kullanılır; oyuncuya doğrudan sayısal ilişki puanı gösterilmez. Diyalog seçimleri, verilen sözler, kişisel görevler, form seçimi, hikâye kararları ve savaşta NPC'yi koruma gibi olaylar ilişkiyi etkileyebilir. Yabancı → tanıdık → güven → yakınlık → bağlılık dizisi örnek ilerleme modelidir; kesin kademe sayısı değildir.

Romantizm bazı NPC'lerle mümkündür ve tamamen isteğe bağlıdır. NPC'nin form seçimine tepkisi otomatik olarak insan/iblis olmasına değil, kişiliğine ve ilişki geçmişine bağlı olmalıdır. NPC'ler kendi aralarında da arkadaşlık, çatışma ve birbirleri hakkında diyaloglara sahip olabilir.

### 9.5. Savaş yoldaşları

- Uygun NPC, isteğe bağlı olarak belirli bir savaş odasına çağrılabilir; bütün run boyunca zorunlu eşlik etmez.
- NPC'nin rolü tank/muhafız, suikastçı, büyücü veya şifacı gibi farklı destek biçimleri sunabilir.
- Yoldaşın hayatta kalması ilişki gelişimine katkıda bulunabilir.
- Savaşta yenilirse kalıcı ölüm yerine geçici yaralanma, bir süre savaşa katılamama ve ilişkisel sonuçlar oluşur. Önemli senaryo olaylarındaki kalıcı kayıplar varsa ayrı tasarım kararı gerekir.
- Çağırma şartları, kullanım sayısı, süre, hasar, hedefleme, iyileşme günleri ve koruma ödülleri henüz tanımlanmamıştır.

### 9.6. Keşif ve gündelik yaşam

NPC'ler keşif, görev ve hikâye kararlarıyla Hub'a katılır. Özel odada tanışma, ikinci karşılaşma veya görevin tamamlanması gibi çok aşamalı örnekler mümkündür. Günlere göre konum, aktivite ve NPC'ler arası etkileşimler değişebilir. Temel hizmetleri sağlayan NPC'lerin davranışları oyuncunun gerekli işlemleri sürekli kaçırmasına neden olmamalıdır.

---

## 10. Runların Lineerliği ve Rastgeleliği

### 10.1. Yapı

**Karar:** Hikâye açısından lineer, oda akışı açısından dallanmış ve kontrollü rastgele runlar. Serbest dolaşımlı açık labirent haritası veya tamamen seçimden yoksun tek koridor değil.

Örnek akış:

```text
Hub → Bölge A girişi → oda → 1–3 çıkıştan seçim → oda(lar) → Bölge A bossu
                                                           ↓
           Bölge B girişi → farklı oda havuzu → seçimler → Bölge B bossu → …
```

Her bölgenin kendine özgü atmosferi, düşman havuzu, çevresel tehlikeleri ve özel karşılaşmaları olabilir. Bölge sonu bossu hikâyeye bağlı sabit veya bölgeye göre uygun boss havuzundan rastgele seçilebilir. Ana hikâyenin zorunlu karşılaşmaları bütünüyle şansa bırakılmaz. Bölge sayısı, sırası ve tekrar oynanış şartları henüz kesinleşmemiştir.

### 10.2. Kabul edilen oda türleri

| Oda | Tasarım amacı |
|---|---|
| Savaş | Standart düşman karşılaşması, farklı engel ve düşman dizilimleri |
| Labirent | Dar geçitler, görüş ve konumlanma; Duelist/Warden ağırlıklı örnekler |
| Tuzak | Hareketli ve zemin tehlikeleri, Dash zamanlaması ve konum kontrolü |
| Elit | Daha zor düşmanlar ve değerli ganimet |
| Karşılaşma | NPC, görev, diyalog, özel olay veya seçim |
| Gizli | Nadir silah, özel eşya veya keşif |
| Dinlenme | Hazırlık, aday iyileşme ve silah değiştirme işlevi |
| Risk ve Ödül | Bedel veya tehlike karşılığında özel/geçici kazanım |
| Boss | Bölge veya hikâye bossu |

Nadir run tüccarları Karşılaşma Odası veya uygun başka bir oda varyantı olarak bulunabilir. Ayrı onuncu oda türü zorunlu değildir. Her odanın bir amacı olmalı; sadece boş arena ve farklı düşman sayılarından ibaret olmamalıdır.

### 10.3. Üretim ve oda geçişleri

Elle tasarlanmış oda şablonları, kontrollü rastgele varyasyonlarla birleştirilir. Duvar ve engeller, tuzak yerleşimi, düşman tür/sayı/doğma noktaları, ödüller ve çıkışlar değişebilir. Geçilebilirlik ve dövüş dengesi korunur; rastgele yerleşim çıkışı kapatmamalıdır.

- Her oda 1–3 sonraki çıkış sunabilir; içerik veya ödül türüne ilişkin ipucu gösterilir, bütün içerik önceden açıklanmaz.
- Oda temizlenmeden çıkılabilmesi oda türüne bağlıdır.
- Önceki odalara geri dönüş mümkün değildir.
- Tüketilebilirler oda geçişi sırasında kullanılabilir; silah değişimi yalnız tanımlı güvenli noktalarda gerçekleşir; Nabız düzenleme Hub'a özgüdür.

### 10.4. Nadir odalar

Nadir olaylar rastgele ortaya çıkabilir; gizli şans koruması uygun fakat sonuçsuz karşılaşmaların ardından çıkma ihtimalini artırır. Keşiften sonra sayaç sıfırlanabilir veya içerik değişebilir. Örneğin %2 taban olasılıklı bir oda NPC ile tanışma ve özel silah keşfini bir araya getirebilir. %2, artış miktarı veya garanti eşiği kesin değer değildir.

### 10.5. Gün döngüsü

Her ölüm veya run tamamlanmasıyla bir yeni oyun günü ilerler. Bu gerçek zamanlı saat döngüsü değildir. Gün; tüccar stoklarını, özel ziyaretçileri, NPC aktivitelerini, yoldaş yaralanmalarının iyileşmesini ve özel fırsatları etkileyebilir. Kaçırılan günlük fırsatlar daha sonra tekrar ortaya çıkabilir.

Bilerek hızlı ölümle gün atlamayı teşvik etmemek hedeflenir. Bu hedef günün ölümde ilerlemesi kararıyla çatışmadan çözülmelidir; erken ölüm, run terk etme, tekrar stok üretme ve ödül istismarına dair kurallar henüz belirlenmemiştir.

---

## 11. Skill Tree ve Dükkân

### 11.1. Skill Tree: mekanik yeniden tasarım

> **Güncelleme (2026-11-28):** Bu alt bölümdeki "dört temel eksen korunur" kararı ve eksen tablosu geçersizdir. Yerine [skill-tree-ve-combat-overhaul-v1.1.md](skill-tree-ve-combat-overhaul-v1.1.md) geçerlidir: altı ağaç (Dash, Parry, Cadence, Overdrive, İnsan, İblis), ağaç başına 29 perk ve üç uzmanlaşma, seviye 25.

Mevcut dört temel skill ekseni korunur; perk'ler büyük ölçüde yeniden tasarlanır. Davranışa bağlı XP kazanımı sürer: ilgili dövüş eylemleri ilgili ağacı geliştirir. Ağaç içi dallar ve sınırlı ustalık seçimleri farklı build'ler yaratır; bütün oyuncuların aynı nihai build'e dönüşmesi hedeflenmez.

| Eksen | Kimlik |
|---|---|
| Dash | Hareket, kaçış, konumlanma, art görüntüler, mesafe kontrolü |
| Parry | Hassas savunma, karşı saldırılar, Clash ve düşman kontrolü |
| Overdrive | Yüksek tempo kademeleri, saldırganlık, yüksek riskli güçler |
| Cadence | Saldırı zincirleri, Ölçü, Vurgu ve İmza ustalığı |

Mevcut deneysel İnsan ve İblis ağaçları yeniden tasarlanır. Yeni ağaçlar sıfırdan yoktan eklenmiş gibi ele alınmaz. Form uzmanlaşmaları dört temel ağacın yanında çalışır (bkz. bölüm 6).

### 11.2. Perk sınıfları ve uzmanlaşma

| Sınıf | Amaç |
|---|---|
| Küçük perk | Sayısal veya yardımcı iyileştirme |
| Büyük perk | Akılda kalıcı yeni davranış veya mekanik |
| Ustalık perk'i | Build'in oynanışını belirgin şekilde değiştiren güç |

Örnek Dash perk'leri: Hafif Adımlar (bekleme süresi), Hayalet (başarılı kaçışta art görüntü), İkinci Adım (kusursuz kaçış sonrası ücretsiz Dash), Yarık Geçişi (hareketle saldırı), Ölümün Ardından (kusursuz kaçıştan sonraki saldırıyı dönüştürme). Hayalet ve Akıncı gibi uzmanlaşmalar örnek dal tasarımlarıdır; kesin perk kataloğu değildir.

Çalışma modeli: temel dal perk'leri birlikte alınabilir, ustalık seçeneklerinin etkinliği sınırlıdır (örn. iki daldan yalnız bir ustalık). Skill puanları Hub'da bedel karşılığında yeniden dağıtılabilir. XP eşikleri, rank sayısı, puan kazanma oranı, form erişimi ve kaç ustalık seçilebildiği açık konudur.

### 11.3. Görsel arayüz ve deneyim

**Karar:** Klasik takımyıldızı görünümü zorunlu değildir ve hedef stil olarak kabul edilmemiştir. Skill Tree, TempoBlade'in kendi sanat diliyle uyumlu İnsan–İblis veya ana oyun teması üzerinden tasarlanır. Tematik düğümler ve bağlantı çizgileri kullanılabilir; düğümlerin geometrisi ve ağacın nihai kompozisyonu görsel tasarımda belirlenir.

Mevcut ekran görüntüsündeki temel sorunlar: uzaktan küçük ve okunaksız kare düğümler, zayıf görsel hiyerarşi, düz bağlantılar, kullanılmayan alan ve aynı anda çok fazla bilgi gösterilmesi.

Yeni arayüzde:

- Küçük/büyük/ustalık perk'leri görsel boyut ve önemle ayrılır; özgün perk ikonları veya illüstrasyonları kullanılır.
- Yakınlaştırma, uzaklaştırma, fareyle sürükleme ve arama bulunur.
- Seçilen perk için anlaşılır etki, ön koşul, maliyet ve öğrenilme durumu gösterilir; mümkünse kısa animasyonlu ön izleme eklenir.
- Bağlantılar ve seçilebilir/öğrenilmiş/kilitli perk durumları okunaklıdır. Bir build'e hangi davranışın eklendiği anlaşılmalıdır.

### 11.4. Dükkân: stat satışı kaldırılır

Altın karşılığında doğrudan kalıcı maksimum can, hasar, tempo kazancı ve benzeri stat artışı satışları tamamen kaldırılır. Silah satışı korunur; dükkân yeni fırsatlar ve kaynaklar sağlar. Kalıcı güçlenme silah, Skill Tree ve Nabız gibi tasarlanmış sistemler üzerinden gerçekleşir.

Dükkân; silah, genel/türe özel malzeme, Nabız Plağı, tüketilebilir eşya, özel geliştirme destek malzemesi, görev eşyası ve keşif ipucu sunabilir. Her ürünün satılabilirliği ayrı belirlenir.

| Stok katmanı | Davranış |
|---|---|
| Temel stok | Her gün erişilebilir genel ürünler |
| Günlük stok | Yeni oyun gününde değişen rastgele ürünler |
| Özel stok | Belirli gün ve koşullara bağlı ürünler veya silahlar |

Oyuncu eşya satabilir. Tüccarla ilişki fiyatları ve özel teklifleri etkiler. Dükkân hikâye ve NPC ilişkileriyle genişleyebilir. Run içerisinde nadir tüccar karşılaşmaları mümkündür. Altın kazanımı, fiyatlar, yeniden satış kârını engelleme, stok yenileme ve özel tekliflerin geri gelme kuralları ekonomi tasarımında belirlenecektir.

---

## 12. Sistemlerin Birlikte Çalışması

### 12.1. Başlıca bağlantılar

| Kaynak sistem | Etkilenen sistem | Bağlantı |
|---|---|---|
| Dövüş olayları | Ölçü | V/A/S/Ç/Es eylem akışı, Vurgu tetikleme |
| Dövüş olayları | Skill Tree | Davranışa bağlı XP |
| Başarılı saldırılar / savunma | Nabız | Kalbe göre halka ilerlemesi |
| Vurgu + Nabız | Çakışma | Jetona özgü ek etki |
| Silah ve dövüş davranışları | Ganimet | Düşmanın tablosundaki ağırlık değişimleri |
| Ganimet / dükkân | Demirci | Geliştirme, Uyandırma ve başarı desteği |
| Plak / Eşik | Nabız Odası | Jeton ve kapasite erişimi |
| Silah gelişimi | Skill Tree | Yemin etkileşimleri |
| Form seçimi | Kalpler, ağaçlar, Hub, NPC | Baskınlık, mühür, özel içerik ve ilişkiler |
| Ebeveyn bossu | İmza, ikinci kalp | İki mekanik erişimi |
| Dövüş geçmişi | Ayna Boss | Runlar arasında korunan adaptasyon |
| Run sonucu | Gün döngüsü | Stok, NPC konumları, iyileşme, fırsatlar |
| Oda ve keşif | NPC, silah, ganimet | Yeni kalıcı içerikler |
| NPC ilişkileri | Ticaret ve destek | Fiyat, özel teklif, savaş yoldaşı ve diyalog |

### 12.2. Tasarım sınırları

- Saldırı başlangıcı bir Ölçü notası olabilir, ancak tek başına Nabız ilerletmez; başarılı isabet gerekir. İnsan Kalbi de başarısız savunmadan ilerlemez.
- Kalıcı stat satışlarının kaldırılması, silah seviyeleri ve küçük perk'lerde sayısal geliştirme olmayacağı anlamına gelmez.
- Nabız ve skill etkileri, Yeminler, aktif yetenekler, Mitik güçler ve Vurgu birbirini sınırsız tetiklememelidir.
- Silah değiştirme, run'da önceki odaya geri dönme hakkı vermez; Nabız düzenleme yetkisi de sağlamaz.
- Günlük stok ve NPC konumlarının rastgeleliği ana hikâyeyi veya zorunlu hizmeti kilitlememelidir.

---

## 13. Mevcut Durum ve Değişiklik Özeti

### 13.1. İlk belgede bildirilen prototip (doğrulanmamış repo durumu)

28.11.2026 tarihli `silah-esya-nabiz.md` belgesine göre:

| Bileşen | Bildirilen durum |
|---|---|
| `Scripts/Combat/Olcu/` | Sokul (A V), Karşılık (S V); hançerde Sabırlı İğne (V – V), Zırh Söken (V V A V). Seviye kilidi prototipte kapalı. |
| `Scripts/Progression/Nabiz/` | Tek halka, Kıvılcım/Es/Yarık/Patlama varsayılan dizilimi, altı açık jeton |
| `UI/OlcuNabizHUD.cs` | Alt orta prototip HUD |
| `TempoBlade/Nabiz/Halka Duzenleyici (prototip)` | Play sırasında halka düzenleme |
| `SaveData.pulseRing` | Eklemeli kayıt alanı; eski kayıtların etkilenmediği ilk belgede bildirilmiş |

Nadirlik, eşya ve Eşik kodunun bu prototip kapsamında bulunmadığı ilk belgede belirtiliyor. Mevcut deneysel İnsan/İblis ağaçlarının bulunduğu kullanıcı tarafından ayrıca doğrulanmıştır. Buradaki isimler repo denetimi yapılmadan bugünkü kodun eksiksiz envanteri olarak değerlendirilmemelidir.

### 13.2. Tasarım düzeyinde değişiklik yönleri

| Korunacak / temel alınacak | Değiştirilecek / genişletilecek | Kaldırılacak veya geçersizleşen |
|---|---|---|
| Ana Ezgi (`comboSteps`), temel dövüş fiilleri, tempo | Ölçü, silah animasyonları ve kalıpları | Evrensel kombo süresi ve zorunlu uzunluk |
| `WeaponSO` ve Demirci yaklaşımı | +15 seviyeler, beş nadirlik, Yemin, aktif yetenek, Mitik Açlık | Eski +3/+6/+10 kilometre taşları |
| Kaynak cüzdanı / run bankası yaklaşımı | Envanter, ağırlıklı ganimet, kalıcı malzeme koruması | Öldürme biçimine göre kesin öz seçimi |
| Dört eksen ve davranış XP'si | Perk içeriği, UI, form uzmanlaşmaları | Doğrudan kalıcı stat satışı |
| Form seçimi, deneysel İnsan/İblis ağaçları | İki kalp, mühür ve yeniden açılma | Seçilen formun halkayı zorunlu uzatması |
| Savaş Okuyucu, `CombatTelemetryHub` | İnsan Kalbi doğrulama ve Ayna Boss hafızası adayları | — |
| Silah satış işlevi | Günlük stoklar, NPC ilişkisi, eşya ticareti | İmza/Mitik erişimini Ayna Boss sonrasına bırakma |
| Mevcut tek Nabız prototipi | Çift kalp, jetonlar, Çakışma ve Hub arayüzü | Evrensel ×1,5 Çakışma kuralı |

Kayıt uyumluluğu ayrıca tasarlanmalıdır. İlk belgenin eklemeli `SaveData` yaklaşımı yararlı bir başlangıç olsa da +10'dan +15'e geçiş, eski kilometre taşları, önceden satın alınmış statlar ve değişen skill puanlarının göçü yalnız boş listeler ekleyerek çözülemez.

---

## 14. Açık Kararlar ve Doğrulama

Bu bölüm kesinleşen kararların yerine yeni hükümler koymaz. Uygulama yol haritasından önce yapılacak tasarım denetimi için başlangıç listesidir.

| Konu | Açık soru / risk |
|---|---|
| Ölçü | Silaha özgü zamanlama, maksimum kalıp uzunluğu/sayısı, Es'in teknik ölçümü, eşit uzunluklu eşleşme ve Dash ile biten özel kalıplar |
| Animasyonlar | Sekiz tür ve ileride aynı türdeki özgün silahların animasyon bütçesi, Vurgu ve İmza bitiricileri |
| Silah edinimi | Her silahın kesin kazanma koşulu, başlangıç nadirliği ve yinelenen edinim davranışı |
| Seviye ve nadirlik | Ara tavanların dengesi, oranlar ve maliyetler, başarısızlık geçiş eşiği, eski +10 uzmanlaşması |
| Yemin/aktif/Açlık | Silah başına seçenekler, skill etkileşimi, kontrol tuşu, koşullar ve geçici etkinleşme/dinlenme kuralları |
| Ganimet | Çoklu ödül çekilişi, davranış penceresi, çakışan ağırlıklar, taban oranlar ve üst sınırlar |
| Envanter | Kullanılmamış satın alınan tüketilebilirler, görev eşyaları, altın ve diğer run kaynaklarının ölümde davranışı; satılabilirlik |
| Nabız | Prototipte eğlence ve okunurluk; jeton yükseltmesi, soğuma sırasında yuva davranışı, halka başlangıcı/run sıfırlaması, kapasite eşikleri |
| Çift Kalp | İlk açılan kalp, iki kalbin birlikte açıldığı zaman, ortak/özel jetonlar, İnsan Kalbi Çakışması ve gerçek kaçış tespiti |
| Form ve ağaçlar | Baskın formun tam avantajları, mühürlü form ağacının erişimi, yeniden açılma sonrası perk durumu |
| Hikâye | Bölge/boss sırası, mevcut hikâye ile eşiklerin uyumu, İmza ve Mitik'in kaynakları, Ayna Kırığı'nın yeni rolü |
| Hub | Yapıların ilk durumu, işlev açılma sırası, fiziksel plan, Sefer Kapısı'nın rota seçenekleri |
| İmza | Zorluk hesabı, kalıp geçerliliği, bitirici havuzu ve normal Kalıplarla öncelik |
| Ayna Boss | Öğrenme penceresi, kalıcı hafıza şeması, karşı önlemler ve adalet sınırları |
| NPC | Kadro, isimler, karakter hikâyeleri, olay/konuşma önceliği, ilişki eşikleri, yoldaş çağırma ve yaralanma kuralları |
| Run | Bölge sayısı, oda sayısı, şablon ve varyasyon havuzu, boss rastgeleliği, nadir oda şans koruması, temizleme şartları |
| Gün | Bilerek erken ölüm, run terk etme, tekrar fırsat ve stok kuralları |
| Skill Tree | Perk kataloğu, XP/puan eğrileri, dallar ve ustalık sınırları, UI sanat yönü, stat satışından kaldırılan ilerlemenin dengesi |
| Dükkân | Ürün havuzları, fiyatlar, satış oranları, ilişki etkisi ve stok istismarı |
| Kayıt | Sürümleme ve eski kayıtların güvenli taşınması; kazanılmış içeriğin kaybolmaması |

### İlk prototipte cevaplanması gerekenler

1. **Ölçü:** Kalıplar doğal dövüş içinde ortaya çıkıyor mu? Otomatik Vurgu oyuncu kontrolünü bozuyor mu? Es bekleyişi anlamlı mı? Uzun kalıplar kısa olanlar tarafından gölgeleniyor mu?
2. **Nabız:** Tek halka takip edilebilir mi? Takip etmeden fayda sağlıyor mu? Çakışma hissediliyor mu? Hızlı/yavaş silahlar arasında ciddi tetikleme farkı oluşuyor mu? Ek isabetler zincirleme tetikleniyor mu?
3. **İki kalp:** İkinci halka derinlik mi getiriyor, gereksiz takip yükü mü? Başarısız savunma veya tehlikesiz Dash bonus üretiyor mu?
4. **Öğrenme:** Yeni özellikler aşamalı sunulduğunda oyuncu bir sonraki açılan sistemi anlayabiliyor mu? HUD düşman uyarılarını gölgeliyor mu?

### Bundan sonraki teslimatlar

- **Tasarım denetimi:** Sistemler arası çelişkilerin, bağımlılıkların ve henüz alınmamış kararların ayrıntılı analizi.
- **Repo analizi:** Mevcut bileşenlerin gerçekten hangi durumda olduğu, korunacak/değiştirilecek/kaldırılacak kod, asset ve kayıt biçimleri.
- **Implementation Roadmap:** Prototip doğrulama kapıları, uygulama paketleri, bağımlılıklar, kabul kriterleri ve üretim sırası. Bu Bible tek başına bütün özellikleri aynı anda geliştirme talimatı değildir.
- **İçerik belgeleri:** Silah kataloğu, perk kataloğu, jeton/eşya katalogları, NPC kadrosu, bölge/oda/boss tasarımları ve sanat yönü.

---

## Terim sözlüğü

| Terim | Tanım |
|---|---|
| Ana Ezgi | Silahın normal saldırı zinciri |
| Ölçü | Dövüş eylemlerini nota dizisi olarak değerlendiren kombo sistemi |
| Kalıp | Özel kombo için tanımlanan nota dizisi |
| Vurgu | Kalıp tamamlandığında gerçekleşen özel saldırı |
| Es | Ölçü'de tek bilinçli bekleme; Nabız'da boş yuva (bağlamları farklıdır) |
| Uyandırma | Silahın nadirliğini yükseltme |
| Akort / Ses / Yemin / Açlık | Sırasıyla kimlik pasifi, tempo davranışı, skill bağı ve Mitik koşullu güç katmanları |
| Nabız | Olaylarla sırayla ilerleyen jeton halkası |
| Plak | Nabız jetonu açan eşya |
| Çakışma | Uygun Vurgu ile jeton etkisinin birleşmesi (Clash'ten farklıdır) |
| İmza | Oyuncunun silahına kaydettiği özel kombo |
| Eşik | Bir mekanik veya Hub işlevine erişim kilidi |
| Run | Hub'dan çıkışla başlayan ve ölüm/tamamlanma ile biten sefer |
| Oyun günü | Run sonucuyla ilerleyen Hub ve stok sayacı |

**Son not:** TempoBlade'in tasarım başarısı mekanik sayısına değil, bu mekaniklerin birbirini ne kadar iyi beslediğine ve oyuncunun dövüşten aldığı hazza bağlıdır. Bu nedenle özellikle Nabız ve adaptasyon gibi yüksek riskli sistemlerin prototip sonuçları nihai kapsamı belirlemede esas alınmalıdır.
