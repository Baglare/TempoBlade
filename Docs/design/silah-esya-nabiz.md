# Silah, eşya, kombo ve kalıcı ilerleme: Ölçü ve Çift Nabız

> **Not (2026-11-28):** Bu belgenin yerini [game-design-bible-v1.0.md](game-design-bible-v1.0.md) aldı. Çelişen yerlerde Bible geçerlidir (Kesim modeli, +3/+6/+10 kilometre taşları, evrensel ×1,5 Çakışma, Sessiz Oda ve Ayna sonrası İmza/Mitik sırası kalktı). Uygulanan hâli: [omurga-dalgasi.md](omurga-dalgasi.md).

Güncelleme: 2026-11-28. Durum: **tasarım önerisi** (asistan). Kullanıcı onayı bekliyor; yalnız Kombo Hançeri için küçük bir prototip kodlandı (bölüm 6). Sayılar başlangıç değeridir.

Bu belgedeki fikirler bilinçli olarak riskli tutuldu. Her bölümün sonunda neyin tutmayabileceği yazıyor.

## 0. Tek cümlelik fikir

Oyunun adı TempoBlade: dövüş bir **ritim**, build bir **beat**. Kombolar tuş dizisi değil, oyuncunun bütün fiilleriyle çaldığı kısa ölçülerdir; kalıcı ilerleme sabit pasifler değil, oyuncunun dizdiği ve vuruşlarıyla döndürdüğü bir döngüdür.

Mevcut yapılar korunur ve üstüne kurulur: `WeaponSO` (+10 yükseltme, 3/6/10 kilometre taşı, 10'da uzmanlaşma), kaynak cüzdanı, 4 skill ekseni, form seçimi, `CombatTelemetryHub`, Savaş Okuyucu.

## 1. Ölçü (kombo düzeni)

### Kural
Oyuncunun son eylemleri bir nota akışıdır:

| Nota | Fiil | Ne zaman yazılır |
|---|---|---|
| **V** | Vuruş | Saldırı başladığında |
| **A** | Atılma | Kaçış başladığında |
| **S** | Savuşturma | Parry tuttuğunda |
| **Ç** | Çarpışma | Kılıç kılıca değdiğinde |
| **–** | Es | Bilinçli bekleme (0.45–1.1 sn arası boşluk) |

- Her silahın **Kalıp**ları vardır: 2–4 nota, son nota hep V.
- Saldırı başlarken akışın sonu bir kalıpla eşleşirse o saldırı **Vurgu** olur: daha güçlü ve özel bir vuruş.
- 1.1 saniyeden uzun boşluk akışı siler. Vurgu çıkınca akış sıfırlanır.
- Mevcut `comboSteps` zinciri "Ana Ezgi" olarak kalır; kalıplar onun üstüne biner.

### Neden böyle
- Dövüşün dört fiili (vur, atıl, savuştur, çarpış) zaten var ama birbirine yalnız perk'lerle bağlı. Kalıplar bu bağı oyuncunun elinde bir dile çevirir.
- S ve Ç notaları düşmana bağlıdır: kombo, ezberlenen bir tuş dizisi olmaktan çıkar, düşmanın saldırısıyla birlikte çalınır.
- Es notası tempoya saygıdır: hızlı basmak her zaman en iyi yol olmaz.

### Örnek kalıplar

| Silah | Kalıp | Notalar | Vurgu |
|---|---|---|---|
| Hepsi | Sokul | A V | Saplama, hasar ×1.4, menzil +0.4 |
| Hepsi | Karşılık | S V | Hasar ×1.6, denge hasarı ×2 |
| Kombo Hançeri | Sabırlı İğne | V – V | Yukarıdan vuruş, hasar ×1.7 |
| Kombo Hançeri (5. seviye) | Zırh Söken | V V A V | İçinden atılıp saplama: hasar ×1.8, denge ×4, gardı kırar, +6 tempo |
| Kılıç (öneri) | Çelik Cevap | Ç V | Çarpışmanın ardından geniş savuruş, çevredeki herkese |
| Büyük kılıç (öneri) | Ağır Nefes | – – V | İki es beklenen tek vuruş: hasar ×2.6, yere serer |
| Tırpan (öneri) | Hasat | V A V A | Atıla atıla dönen iki savuruş, her biri alan |

### Göstergeler
- Kılıç sayacının yanında **nota şeridi**: son notalar ve tamamlanmak üzere olan kalıplar.
- Silah başına **Kalıp Defteri** (karakter panelinde): açık ve kilitli kalıplar.

### Sonraki adım: İmza
Her silahta bir **İmza yuvası**: oyuncu Hub'daki Sessiz Oda'da kendi 4 notalık kalıbını kuklada çalarak kaydeder. Vurgunun gücü çeşitlilikten gelir (dört farklı fiil en güçlüsü). Ayna boss, Savaş Okuyucu üzerinden imzayı tanır: çok kullanılan imza ona karşı zayıflar. Alışkanlık güçtür, alışkanlık zaaftır.

### Risk
- Dört şeyi aynı anda izlemek (tempo, düşman uyarısı, nota şeridi, halka) fazla gelebilir. Önlem: şerit küçük, kalıplar az (silah başına en çok 5).
- "A V" gibi kısa kalıplar her atılmada tetiklenip sıradanlaşabilir. Gerekirse kısa kalıplara bekleme süresi konur.

## 2. Silah değeri ve geliştirme

### Değer büyür, düşmez
Değer rastgele düşen bir renk değildir; aynı silahın üstünde büyür. Her kademe sayı değil **yeni bir katman** açar ve seviye tavanını belirler.

| Değer | Katman | Bir cümleyle | Seviye tavanı |
|---|---|---|---|
| Normal · **Çelik** | Ana ezgi + 1 kalıp | Silah çalışır | +2 |
| Nadir · **Akort** | +1 kalıp, kimlik pasifi | Silahın bir huyu olur | +4 |
| Destansı · **Ses** | Tempo sesi | Silah T2 ve T3'te başka davranır | +6 |
| Efsanevi · **Yemin** | Eksen bağı + silah fiili | Silah bir skill eksenine yemin eder | +8 |
| Mitik · **Açlık** | İstek ve kural bozan güç | Silah senden bir şey ister | +10 |

- **Seviye** (+1..+10): mevcut başarı oranlı Demirci sistemi. Sayıları ve kalıp kilitlerini verir.
- **Uyandırma**: değeri bir kademe yükseltir. Demirci'de, türe özel özlerle (bölüm 3) yapılır. Efsanevi ve Mitik birer benzersiz eşya ister.
- Seviye tavanı değere bağlı olduğu için iki sistem birbirini çeker: +2'de duran oyuncu uyandırmak zorunda kalır.

### Katmanlar ne demek

**Akort (kimlik pasifi).** Örnek: Kombo Hançeri "Üçleme": üst üste üçüncü isabet her zaman kritik sayılır (mevcut üçlü saldırı kimliği pasif olur).

**Ses (tempo sesi).** Silah tempo kademesiyle biçim değiştirir. Örnek: hançer T2'de her Vurgu'da bir art görüntü saplaması bırakır; T3'te Ana Ezgi'nin son vuruşu iki kez iner.

**Yemin (eksen bağı).** Silah Cadence, Dash, Overdrive ya da Parry eksenlerinden birine bağlanır ve o eksenin perk'lerini dönüştürür. Kullanıcının örneği buraya oturur: Dash'e yeminli bir silah, Dash perk'lerini bir rütbe yüksek sayar ve A içeren her kalıptan sonra kaçış bekleme süresini sıfırlar. Bu katman ayrıca **silah fiili** verir: saldırıyı basılı tutunca çıkan, silaha özel aktif hareket.

**Açlık (Mitik).** Silah bir istek koyar: "T2'nin altına düşme", "8 saniyede bir çarpış", "üst üste aynı kalıbı çalma". İstek karşılandıkça silah tok kalır ve bir kuralı bozar (örnek: hançerde Vurgu akışı sıfırlamaz, kalıplar iç içe geçer). Aç kalırsa bedel öder: kalıplar karışır, tempo kazancı düşer. Mitik silah en güçlü silah değil, en talepkâr silahtır.

### Silah önerileri (her biri bir fiile yaslanır)

| Silah | Tür | Kimlik |
|---|---|---|
| Yetim Çelik (başlangıç) | Kılıç | Dengeli; sistemi öğretir. Yemini Cadence |
| İğne (Kombo Hançeri) | Çift bıçak | Hızlı, kısa, zırh söker. Yemini Dash |
| **Diyapazon** | Katana | Akort çatalı biçimli kılıç: her çarpışma titreşim biriktirir, sonraki Vurgu titreşimi boşaltır. Yemini Parry |
| Kızıl Yük | Büyük kılıç | Yavaş; es notalarını ödüllendirir, T3'te zincirlenir. Yemini Overdrive |
| Orak Gölge | Tırpan | Atılırken biçer; A notası vuruş sayılır |
| Annenin Kılıcı / Babanın Boynuzu | Hikâye silahları | Ebeveyn bossundan; rotaya göre biri. Doğuştan Efsanevi |

### Risk
- Beş katman × silah sayısı çok içerik demek. Önlem: önce üç silah, katman başına tek özellik.
- Açlık cezası oyuncuyu silahtan soğutabilir. Önlem: ceza güç kaybı değil, kimlik kaybı (kural bozan güç kapanır, silah Efsanevi gibi davranır).

## 3. Eşyalar

### Kesim: ne ekersen onu biçersin
Öz rastgele düşmez; **öldürme biçimine** göre düşer. Oyuncunun envanteri oynayışının kaydıdır.

| Öldürme biçimi | Öz | Ne işe yarar |
|---|---|---|
| Bir Vurgu ile | Ölçü Kıymığı | Kalıp açma, kombo silahları |
| Çarpışmanın ardından karşı vuruşla | Kıvılcım Çeliği | Kılıç ve katana türü |
| Parry karşılığıyla (riposte) | Yankı Camı | Parry'ye yeminli silahlar |
| Atılma saldırısıyla ya da arkadan | Gölge Lifi | Hançer ve tırpan türü |
| T3'teyken | Kızıl Öz | Overdrive silahları, Mitik uyanış |
| İnfazla | İnfaz Mührü | Bitirici yükseltmeleri |
| Düz vuruşla | Ham Demir | Mevcut silah malzemesi (seviye) |

- Elit ve mini boss her zaman öz düşürür; normal düşman dörtte bir.
- Öldürme anında küçük bir ikon ve ad çıkar; kesik ölümünün (dövüş dalgasında eklenen ölüm efekti) rengi özün rengini alır.
- Kullanıcının örneği: "Dagger türü eşyaları yükselten eşya" = Gölge Lifi. Hançeri uyandırmak isteyen oyuncu atılarak ve arkadan öldürmeyi öğrenmek zorunda kalır; eşya sistemi oyunu öğretir.

### Benzersizler ve Eşikler
Kayıt başına bir kez, bosslardan düşer. Her biri Hub'da mühürlü bir yapının, bir **Eşik**'in kilidini açar.

| Benzersiz | Kimden | Açtığı Eşik |
|---|---|---|
| Büyük Şeytan'ın Boynuzu | Ortak bölüm bossu (ilk öldürme) | **Nabız Odası**: kalıcı ilerleme (bölüm 4) |
| Örs Parçası | İlk mini boss | **Uyandırma Örsü**: Demirci'de değer yükseltme |
| Ebeveynin Mührü | Rota ebeveyn bossu | **İkinci Kalp**: reddedilen kanın halkası |
| Ayna Kırığı | Son boss (reddedilen yarı) | **Sessiz Oda**: imza kalıbı kaydı ve Mitik uyanış |

### Plaklar
Kalıcı Nabız vuruşlarının (bölüm 4) kilidini açan eşyalar. Elitlerden, dükkândan ve rota odalarından gelir. Kullanıcının örneği: "kalıcı şeylere sahip yeni şeylerin kilidini açan eşya".

### Kayıt
`SaveData`'ya yalnız eklemeli alanlar: envanter (kimlik + adet), bulunan benzersizler, açılan Eşikler. Eski kayıt boş listelerle açılır. Run içinde toplanan özler mevcut run bankası mantığıyla Hub'a dönünce yatar.

### Risk
- Belirli bir öldürme biçimini kasmak sıkıcı olabilir. Önlem: uyandırma başına az öz (3–5), ve her özün iki kaynağı.
- Öz türü çok olursa cüzdan kalabalıklaşır. Altı öz üst sınır.

## 4. Çift Nabız (kalıcı ilerleme)

### Kural
- Oyuncunun bir **halka**sı vardır: 3–8 adım. Her adıma bir **Vuruş** jetonu konur ya da boş (Es) bırakılır.
- İsabet eden her saldırı halkayı **bir adım** ilerletir ve o adımdaki jeton o vuruşa uygulanır.
- Yani build bir döngüdür: "dördüncü vuruşum patlar, altıncısı can verir". Oyuncu onu ezberler ve çalar.

### Kısıt zamandır, bütçe değil
Puan ya da kapasite sayısı yok. Halka uzadıkça çeşit artar ama her jeton daha seyrek gelir. Kısa halka aynı iki jetonu sık çalar; uzun halka zengin ama seyrek. Güçlü jetonların **dinlenme**si vardır (örnek: Patlama en az 4 adımda bir tetiklenir), bu yüzden en kısa halka her zaman en iyisi olmaz.

### İlk jetonlar

| Jeton | Etki (o vuruşa) |
|---|---|
| Kıvılcım | +4 tempo |
| Yarık | Hasarın 2.5 katı denge hasarı |
| Patlama | 1.6 birim içindeki diğer düşmanlara hasarın yarısı |
| Kanatma | Hasarın %30'u 1.5 saniyede |
| Yankı | Vuruş 0.25 sn sonra %40 güçle tekrar eder |
| Açlık | 2 can |

### Ölçü ile çakışma
Bir Vurgu, halkanın dolu bir adımına denk gelirse **Çakışma**: jetonun etkisi ×1.5. İyi oyuncu kalıbını ve halkasını aynı vuruşta buluşturacak şekilde sayar. İki sistem tek bir beceride birleşir: saymak.

### İki kalp
Kahraman yarı insan yarı iblis; iki kalbi var.
- **İblis kalbi** isabetle atar (yukarıdaki halka).
- **İnsan kalbi** savunma fiilleriyle atar: tutan her parry ve her atılma onu bir adım ilerletir. Jetonları korumaya dönüktür: Nefes (can), Duruş (parry penceresi genişler), Okuma (sonraki düşman uyarısı uzar), Soğukkanlılık (sonraki tempo kaybı silinir).
- İki halka farklı uzunlukta olur (örnek: 3 ve 4). Birlikte dönerken 12 farklı an üretir: polyritim.
- Seçilen form kendi kalbini bir adım uzatır. İkinci kalp bir Eşik ile açılır.

### Ses
Her jetonun kısa bir tınısı vardır. Vuruşlar zaten gam çıkarıyor (dövüş dalgasında eklendi); jetonlar bu gamın üstüne vurmalı katmanı ekler. Oyuncunun build'i kulakla tanınır hâle gelir.

### Gösterge
Nota şeridiyle tek bir küçük gösterge: sıradaki adım büyük ve parlak. Düzenleme Hub'daki Nabız Odası'nda.

### Kazanım yolu
- Jetonlar Plak eşyalarıyla açılır.
- Halka uzunluğu Eşiklerle artar (3 → 4 → 6 → 8).
- Mevcut altın yükseltmeleri (can, hasar, tempo kazancı) ve skill ağacı yerinde kalır; Nabız onların yerine geçmez, yanına gelir.

### Risk
- En büyük risk okunurluk: "bonus rastgele geliyor" hissi. Halkayı isabet ilerlettiği için oyuncu sayabilir; yine de göstergenin iyi olması şart.
- 4 eksenin çarpanlarıyla birleşince denge kaçabilir. Önlem: jetonlar çarpan değil olay verir (ek vuruş, can, tempo); hasar çarpanı veren jeton yok.
- Çoklu vuruş (hançerin 5'li adımı) halkayı hızlı döndürür; kural saldırı başına bir adım.
- Tutmazsa geri çekilmesi kolay: sistem `PlayerCombat` olaylarını dinleyen iki bileşenden ibaret.

## 5. Uygulama sırası (öneri)

1. Prototipi oyna (bölüm 6); Ölçü ve tek halka his olarak tutuyor mu.
2. Tutuyorsa: Kalıp Defteri, kalıpların `WeaponSO` asset'lerine taşınması, seviye kilitleri.
3. Eşya altyapısı (envanter kaydı, Kesim, öz ikonları), Demirci'de Uyandırma.
4. Değer katmanları: önce Akort ve Ses, sonra Yemin, en son Açlık.
5. Eşikler ve Hub yapıları, Nabız Odası arayüzü, ikinci kalp.
6. İmza ve ayna boss bağlantısı.

## 6. Prototip (2026-11-28)

Yalnız his denemesi; değer, eşya ve Eşik kodu yok.

- Ölçü: `Scripts/Combat/Olcu/`. Bütün silahlarda Sokul (A V) ve Karşılık (S V); Kombo Hançeri'nde ayrıca Sabırlı İğne (V – V) ve Zırh Söken (V V A V). Seviye kilidi prototipte kapalı.
- Nabız: `Scripts/Progression/Nabiz/`. Tek halka, varsayılan dizilim Kıvılcım, Es, Yarık, Patlama. Altı jeton açık.
- Gösterge: `UI/OlcuNabizHUD.cs`, ekranın alt ortasında.
- Düzenleme: Play sırasında `TempoBlade/Nabiz/Halka Duzenleyici (prototip)`.
- Kayıt: `SaveData.pulseRing` (eklemeli; eski kayıt etkilenmez).

Bakılacaklar: kalıplar elde doğal çıkıyor mu, Es notası hissediliyor mu, halkayı saymak keyifli mi yoksa yük mü, Çakışma yakalanınca "oha" dedirtiyor mu.
