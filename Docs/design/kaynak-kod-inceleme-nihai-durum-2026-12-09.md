# Kaynak kod incelemesi: K01–K63 nihai durum (2026-12-09)

Bütünleşik K turunun kapanış belgesi. Plan: `kaynak-kod-inceleme-kalan-k-plani-2026-12-09.md`. Önceki turların
ayrıntısı `kaynak-kod-inceleme-cozum-durumu-2026-12-08.md` belgesinde durur; burada her K numarasının son hâli, bu
turun ölçümleri, yeni bulgular ve kullanıcıda kalan kararlar vardır. Dal `feature/combat-v3`, taban `195c4da8`.
**Merge yapılmadı. M01–M23 kapsam dışıdır ve kayıtları aynen durur.**

Sütunlar:

- **Kod**: değişiklik depoda. "—" kod gerektirmedi.
- **Harness**: Unity'siz saf mantık testi (`Tools/OmurgaHarness`, `Tools/OverhaulHarness`).
- **Unity**: izole Unity kopyasında batchmode Play Mode senaryosu (`AstralGameplayPlaytest`).
- **Ölçüm**: sayısal rapor var (bu belgede ya da bağlı dosyada).
- **Manuel**: insan gözüyle kabul. **Hiçbir madde için yapılmadı**; "ister" yazanlar kullanıcıyı bekler.
- **Açık / erteleme**: bilinçli erteleme, onay bekleyen yorum ya da kalan sınır.

## 1. K01–K63 durum tablosu

| K | Konu | Kod | Harness | Unity | Ölçüm | Manuel | Açık / erteleme |
|---|---|---|---|---|---|---|---|
| K01 | Önceden saptırma işareti atışa bağlı | Var | Var | `-tbOnsezi` | — | Gerekmez | — |
| K02 | Okuma, tehdit ve mermi kimliğiyle eşleşir | Var | Var | `-tbOnsezi` | — | Gerekmez | — |
| K03 | Önsezi geçmişi budanır | Var | Var | `-tbOnsezi` | — | Gerekmez | — |
| K04 | Hazırlıkta değil taahhütte uygulanan etkiler | Var | Var | `-tbMuhur` | — | İster | Gerçek tuş zamanlamasıyla iptal elle denenmedi |
| K05 | Önsezi ayarı yalnız görüntü tercihi | Var | Var | `-tbOnsezi` | — | İster | Hayalet kapalıyken ödülün hissi |
| K06 | Değişmeyen armağan davranışı yeniden yaratılmaz | Var | Var | `-tbMuhur` | — | Gerekmez | — |
| K07 | Tekrar verilen armağan yükselmez | Var | Var | `-tbMuhur` | — | Gerekmez | — |
| K08 | Ek hasar etkilerinin sınıflandırılması; Örs duvarı; dolaylı öldürme ödülü | Var | Var | `-tbMuhur`, `-tbOrsMuhur` | Var | İster | 0,4 sn sersemletme öneridir. Bu turda: duvar hasarı yalnız gerçekten itilen ve yolu kesilen düşmana; ölümle aynı çağrıda sahne değişiminde ödül bir kez ödenir. O04 (dolaylı ölümde öldürme Tempo'su) **onaylanmadı, kapalı** |
| K09 | İleri sürüm kaydı korunur | Var | Var | — | — | Gerekmez | — |
| K10 | Koşu sonunda tek kayıt | Var | Var | `-tbKosu` | — | Gerekmez | — |
| K11 | Koşuyu askıya alıp devam etme | — | — | — | — | — | **Bilinçli erteleme**: yeni özellik, hata değil. Mevcut kayıt davranışına dokunulmadı |
| K12 | Sistemler arası etkileşim matrisi | Var (ölçüm senaryosu) | — | `-tbKombinasyon` | Var | İster | 92 kombinasyon tarandı; perk, Ölçü/Nabız, yoldaş ve boss matrise girmedi (bölüm 5.1) |
| K13 | Boss fazı, saldırı ve baskı ölçümü | Var (ölçüm senaryosu) | — | `-tbOlcum` | Var | İster | Pasif oyuncu ölçümü; insan oynanışı ve temizleme süresi ölçülmedi. Boss yeniden tasarımı M05'te |
| K14 | Düşman rolü, konum ve karşılaşma ölçümü | Var (ölçüm senaryosu) | — | `-tbOlcum` | Var | İster | Aynı sınır. Düşman yeniden tasarımı M03'te |
| K15 | Büyük sınıfların sorumluluk envanteri | — | — | — | Var (`k15-sinif-sorumluluk-envanteri-2026-12-09.md`) | — | **Kapsam kararı**: envanter çıkarıldı, geniş refactoring yapılmadı |
| K16 | Riskli kombinasyon ve istismar taraması | Var (ölçüm senaryosu) | Var (kit kuralları) | `-tbKombinasyon`, `-tbKitler` | Var | İster | Kanıtlı sonsuz zincir bulunmadı; en yüksek ikincil/birincil oran 2,59 (yapay üst sınır yükünde) |
| K17 | İnsan çakışması taahhütte uygulanır | Var | Var | `-tbKosu` | — | Gerekmez | — |
| K18 | Nabız yönü oda geçişinde korunur | Var | Var | `-tbKosu` | — | İster | — |
| K19 | İptal edilen vurguda Bestekâr hakları geri alınır | Var | Var | — | — | Gerekmez | — |
| K20 | Bütün silahlar için kit | Var | Var | `-tbKitler` (473 denetim) | Var | İster | 12 yeni kit, 14 mekanik kimlik. **Bütün sayılar ve adlar ilk değerdir**; ebeveyn kitleri danışman taslağıdır (bölüm 3) |
| K21 | Analiz sıfırlama kalıcı | Var | Var | — | — | Gerekmez | — |
| K22 | Kalıcı silah kimliği ve kayıt göçü | Var | Var | `-tbIliski`, `-tbKosu` | — | İster | 16 kimlik, SaveData v4 göçü yedekli ve tekrar çalıştırılabilir (bölüm 4) |
| K23 | Tohumla yeniden oynatma | Var | Var | `-tbTekrar` | Var | Gerekmez | Bileşim, kapı teklifi ve doğuş noktası seçimi tohumla aynı. Fizik ve anlık konum garantisi yok; elit, kapı ve yükseltme zarlarının bir kısmı hâlâ koşu tohumuna bağlı değil |
| K24 | Skill Tree'de çift tıkla satın alma | Var | Var | `-tbMenus` | — | İster | 0,35 sn |
| K25 | Koşuya özgü karşılaşma tohumu | Var | Var | `-tbKosu`, `-tbTekrar` | Var | İster | — |
| K26 | Ödül oda temizlenince | Var | Var | `-tbMuhur` | — | İster | Bu turda: Altın kapısı açıklaması gidilecek odanın altınını gösterir (eski "+0") |
| K27 | İkiz mühür etiketi | Var | Var | `-tbMuhur` | — | Gerekmez | — |
| K28 | Mühür kapısının yeri rastgele | Var | Var | `-tbMuhur` | — | İster | — |
| K29 | Uyandırma taş sayısı | Var | Var | — | — | Gerekmez | — |
| K30 | Ekonomi erişim eğrisi | Var (`Tools/EkonomiOlcum`) | — | — | Var (`k30-k33-ekonomi-olcumu-2026-12-09.md`) | İster | Simülasyon, insan oynanışı değil. Oranlar değiştirilmedi |
| K31 | Ölüm sırası: önce ödül, sonra oda | Var | Var | `-tbKosu` | — | Gerekmez | — |
| K32 | "Ulaşılan oda" bir fazla yazılmaz | Var | Var | — | — | Gerekmez | Eski kayıtlara göç yok (karar) |
| K33 | Malzeme, XP ve fırsat ölçümü | Var (`Tools/EkonomiOlcum`) | — | — | Var | İster | Bu turda: Dikilitaş yükseltme tablosu ortak tabloya çekildi (bölüm 6) |
| K34 | Öldürmenin sahibi | Var | Var | `-tbMuhur`, `-tbIliski` | — | İster | Yoldaşın tam öldürme ödülü onay bekliyor |
| K35 | Elyra'nın mahallesi görev odası | Var | Var | `-tbIliski` | — | İster | Ortak bölümün 5. odası yuvası ve ortam dekoru ilk uygulamadır; nihai sanat kabulü açık |
| K36 | Esc ile kapanan sahne görülmüş sayılır | Var | Var | `-tbIliski` | — | Gerekmez | — |
| K37 | Seçilemeyen romantik seçenek gizli | Var | Var | `-tbIliski` | — | Gerekmez | — |
| K38 | Ebe yorgunluk penceresi 10 gün | Var | Var | — | — | Gerekmez | — |
| K39 | Ozan kırgınlığı koruma anında affedilir | Var | Var | `-tbIliski` | — | Gerekmez | — |
| K40 | Birlikte öldürme kararı olgudan sonra | Var | Var | `-tbIliski` | — | Gerekmez | — |
| K41 | Kademe kapısı anısı budanmaz | Var | Var | — | — | Gerekmez | Eski kayıt onarımı yok (karar) |
| K42 | Romantik ayrılık sayacı ayrı | Var | Var | `-tbIliski` | — | İster | — |
| K43 | Ozan son boss odasında olmalı; ilk geçerli son kalıcı | Var | Var | `-tbIliski` | — | İster | — |
| K44 | Smoke testi kayıt sandbox'ında | Var | Var | build + smoke | — | Gerekmez | — |
| K45 | Smoke başarı koşulu adım adım | Var | Var | build + smoke | — | Gerekmez | — |
| K46 | Uyarı halkaları tek malzeme | Var | — | `-tbOdalar` | — | Gerekmez | — |
| K47 | `AstralLook` ölü kayıtları atar | Var | — | `-tbOdalar` | — | Gerekmez | — |
| K48 | Kalabalık sahnede CPU, animasyon, kemik takibi | Var (`-tbPerf` sondası) | — | test build'inde ölçüm | Var | İster | Bölüm 5.5. Yalnız bu makine; optimizasyon yapılmadı |
| K49 | Mekanik – görsel temas sapması | Var (ölçüm senaryosu) | — | `-tbTemas` | Var | İster | Bölüm 5.4. Mekanik saat değiştirilmedi; dört saldırı alt hız sınırına takılıyor |
| K50 | Soğuk açılış, oda geçişi, RAM / VRAM | Var (`-tbPerf` sondası) | — | test build'inde ölçüm | Var | İster | Bölüm 5.5 |
| K51 | Smoke yalnız test build'inde | Var | Var | iki build | — | Gerekmez | — |
| K52 | Yayın adayı denetimi | Var (uygulama kimliği) | — | yayın build'i açılışı | Var | İster | Bölüm 7. M13 manuel kabulü açık |
| K53 | Varlık kaynağı ve lisans envanteri | Var (temizlik) | — | eksik referans denetimi | Var (`k53-varlik-kaynak-envanteri-2026-12-09.md`) | İster | Ticari lisansı olmayan üç paket kaldırıldı. BGM, Parry sesi, Mixamo, MPFB ve kalan ödül ikonları NOT_VERIFIED |
| K54 | "Sıfırla" yalnız açık sekme | Var | Var | `-tbMenus` | — | Gerekmez | — |
| K55 | Sıfırlamada açık varsayılanlar | Var | Var | `-tbMenus` | — | İster | Gerçek pencere kipi değişimi elle |
| K56 | Çakışan tuş ataması reddedilir | Var | Var | `-tbMenus` | — | İster | Etkileşimli atama elle |
| K57 | Ters Nabız'da doğru jeton | Var | Var | `-tbKosu` | — | İster | — |
| K58 | Savaşın Yankıları anlık görüntüden okur | Var | Var | `-tbKosu` | — | Gerekmez | — |
| K59 | Bilgi anında elle ilerleme | Var | Var | `-tbDonanSaniye` | — | İster | 0,35 sn |
| K60 | Karşılaşıldı / gösterildi / öğrenildi | Var | Var | `-tbDonanSaniye`, `-tbPedia` | — | İster | Eşikler ilk değer |
| K61 | `sealSeen` sınırda temizlenir | Var | Var | `-tbPedia` | — | Gerekmez | — |
| K62 | Son hasar bağlamı sınırda temizlenir | Var | Var | `-tbPedia` | — | Gerekmez | — |
| K63 | Alıştırma yalnız kendi yankısını sayar | Var | Var | `-tbPedia` | — | Gerekmez | — |

## 2. Doğrulama

Son durum (commit `8e9ed371` ve sonrası yalnız ölçüm sondası değişikliği):

| Denetim | Sonuç |
|---|---|
| Derleme (`Tools/compile-check.sh`) | İki derleme birimi 0 hata |
| `Tools/OmurgaHarness` | PASS 2579, FAIL 0 |
| `Tools/OverhaulHarness` | PASS 7056, FAIL 0 |
| İzole Unity, Play Mode (18 senaryo) | Hepsi geçti: koşu 173, mühür 88, odalar 223, ilişki 219, önsezi 54, oyun 71, donan saniye 74, Örs mühür 52, bosslar 130, menüler 133, hub 72, pedia 66, kitler 473, aşama 8c 44, tekrar 40, ölçüm 69, kombinasyon 6, temas 6 denetim; istisna 0 |
| Eksik referans denetimi | 68 prefab, 863 varlık, 3 sahne, 19 099 bileşen, 37 177 referans: kırık 0, kayıp betik 0 |
| Test build'i (`-tbTestBuild`) + smoke | Build başarılı; smoke `ok=True`, hata 0, kayıt yalıtımı açık |
| Yayın build'i | Build başarılı; 75 sn açık kaldı, istisna 0, `-tbSmoke` yok sayıldı (rapor dosyası oluşmadı) |
| Gerçek kullanıcı kaydı | Bütün koşulardan önce ve sonra parmak izi aynı |

Dürüstlük notları:

- İlişki senaryosu tam kümenin ilk geçişinde bir denetimde (`elyraBicak`) kaldı. Senaryo değiştirildi (rakipler geç
  doğabildiği için menzil dışındaki rakip Elyra'nın yanına alınır, ölçülen mesafe değere yazılır) ve iki ayrı koşuda
  geçti. **Kök neden kanıtlanmadı**: geçen iki koşuda da rakipler zaten menzildeydi, düzeltmenin yolu hiç çalışmadı.
  İlk kalışın nedeni bilinmiyor; oyun kodunda değişiklik yapılmadı.
- Tam küme kullanıcı isteğiyle bir kez duraklatıldı; kombinasyon ve temas senaryoları ile build zinciri ayrı koşuda
  tamamlandı (koşu önekleri `kt8`, `kt10`, `kt11`).
- Bütün Unity koşuları izole kopyada, batchmode'da; build'ler ayrı Win32 masaüstünde çalıştı. Etkin masaüstüne
  dokunulmadı. Manuel (insan gözüyle) kabul yapılmadı.

## 3. K20: silah kitleri

Mimari kullanıcının seçtiği C yoludur: ortak taban (`WeaponKitCatalog`, `WeaponKitDef`, `WeaponKitBehaviour`,
`WeaponKitController`) ve her silah için bir davranış sınıfı ile saf bir kural sınıfı (`Player/Kits/`,
`Player/Kits/Rules/`, `Player/Kits/Defs/`). Bilinmeyen kit kimliği kılıç kitine düşmez; uyarı yazılır ve kit kurulmaz.
Kit ek hasarı ikincil hasardır: isabet, öldürme, gard kırma ya da savunma olgusu yayımlamaz, kendi başına Tempo ve XP
vermez. Yetim Çelik (Kanon) ve İğne (Sök) kitleri değiştirilmedi.

**Başlangıç değerleri**: 283 parametre, gerekçeleriyle `k20-silah-kiti-baslangic-degerleri-2026-12-09.md` belgesinde
(kit tanım dosyalarından üretilir). Değerlerin dayanağı mevcut iki kitin bütçesidir (örnek: karşılık penceresi 1,2 sn =
Yetim Çelik Parry Yemini penceresi). **Hiçbiri nihai denge kabulü değildir.**

| Silah | Akort | Ses | Aktif (bekleme) | Açlık | Yeminler |
|---|---|---|---|---|---|
| Annenin Kılıcı (taslak) | Sakınan El | Astral Karşılık | Koruyan Yay (12 sn) | Sürdürülen Yemin | Kalkan Yemini (Parry), Ninni (Cadence), Siper (Dash) |
| Babanın Boynuzu (taslak) | Baskı | Boynuz Darbesi | Kök Salış (13 sn) | Ocak | Kor (Overdrive), Siper (Parry), Ata Ezgisi (Cadence) |
| Birbirini Arayan | Uyum | Düet | Karşılıklı Dans (12 sn) | Sonsuz Düet | Kesintisiz (Cadence), Adım Adım (Dash), Karşı Ezgi (Parry) |
| Çöken Yıldız | Çatlak | Sarsıntı | Yıldız Düşüşü (14 sn) | Enkaz | Çöküş (Overdrive), Kalkan Kıran (Parry), Dövüm (Cadence) |
| Dikilitaş | Hüküm | Sarsılmaz | Gök Yarığı (14 sn) | Boyun Eğmez | Göğüs Geren (Parry), Hükümdar (Overdrive), Ferman (Cadence) |
| Doğum Pençesi | Kanın Çağrısı | Taşan Doğa | Koparış (12 sn) | Doğum Hakkı | İçgüdü (Overdrive), Sıçrayış (Dash), Kanla Karşılık (Demon) |
| Fay Hattı | Fay Baskısı | Artçı | Fay Kırılması (14 sn) | Kırık Zemin | Derin Fay (Overdrive), Ölçülü Kırık (Cadence), Fay Bekçisi (Parry) |
| İkiz Kıymık | Kıymık Payı | Takip | İkiz Geçiş (12 sn) | Kesintisiz Kıymık | Uzun Adım (Dash), Çift Nota (Cadence), Taşkın Kıymık (Overdrive) |
| Kalan İplik | Hasat | Ölüm Çemberi | Kaderin Makası (14 sn) | Kaçınılmaz Son | Gezgin Biçici (Dash), Son Hasat (Cadence), Kara Tırpan (Overdrive) |
| Kırık Akor | Ayrık Ses | Kırık Geçiş | Kırık Beste (13 sn) | Tekrarsız Beste | Uzun Beste (Cadence), Kayan Akor (Dash), Taşkın Akor (Overdrive) |
| Önden Giden | Uç Nokta | Ufuk | Ufku Delen (13 sn) | Dokunulmaz Mesafe | İleri Hat (Dash), Sınır (Parry), Ölçülü Adım (Cadence) |
| Son Çınlama | Kusursuz An | Geciken Çınlama | Tek Çizgi (13 sn) | Zamanın Dışında | Sessizlik (Parry), Son Nota (Cadence), Taşkın Çınlama (Overdrive) |

Kesin adlar ve bekleme süreleri başlangıç değerleri belgesindedir. Uygulayanın yorumları (**onay ister**):

- Yemin adları çakışma yüzünden değişti: "Meydan Okuma" → "Göğüs Geren", "Örs" → "Kalkan Kıran".
- Dikilitaş "Boyun Eğmez": toparlanma kancası olmadığı için "bir ıskayı affeder" olarak yorumlandı.
- Fay Hattı Ses: T2'de her ağır isabet artçı verir (planda "bir sonraki ağır isabet").
- İkiz Geçiş oyuncunun konumunu değiştirir (duvara sıkıştırılır, dokunulmazlık vermez).
- Birbirini Arayan "Kesintisiz" Yemini fiilen +2 adım verir.
- Doğum Pençesi'nin İblis Yemini form öncesinde zayıftır.
- Ebeveyn silahlarının Alınan ve Verilen varyantları aynı kiti ve aynı gücü kullanır.
- Bu turda ikinci inceleme sonrası sıkılaştırılan kurallar: gardın yuttuğu darbe (can hasarı yok) Annenin Kılıcı ve
  Fay Hattı'nda gerçek isabet sayılmaz; Çöken Yıldız'da gard darbesi Sarsıntı'yı **tetiklemeye devam eder** (kit gard
  kırma üzerine kurulu; karar kullanıcıda).

## 4. K22: kalıcı silah kimlikleri

Kayıt silahı görünen addan bağımsız kimlikle tutar (SaveData v4). Göç sürümlüdür, tekrar çalıştırılabilir, önce yedek
alır; bilinmeyen ya da çakışan anahtarı silmez ve birleştirmez, rapora yazar. İleri sürüm kaydı koruması sürer.

| Kimlik (`WeaponIds`) | Eski kayıt anahtarları (alias) |
|---|---|
| `w_yetim_celik` | Starting Weapon |
| `w_igne` | Combo Dagger |
| `w_fay_hatti` | Fay Hattı |
| `w_kirik_akor` | Kırık Akor |
| `w_ikiz_kiymik` | İkiz Kıymık |
| `w_dikilitas` | Dikilitaş, Test Weapon |
| `w_son_cinlama` | Son Çınlama |
| `w_onden_giden` | Önden Giden |
| `w_kalan_iplik` | Kalan İplik |
| `w_coken_yildiz` | Çöken Yıldız |
| `w_birbirini_arayan` | Birbirini Arayan |
| `w_dogum_pencesi` | Doğum Pençesi |
| `w_annenin_kilici_alinan`, `_verilen` | Annenin Kilici (Alinan), Annenin Kilici (Verilen) |
| `w_babanin_boynuzu_alinan`, `_verilen` | Babanin Boynuzu (Alinan), Babanin Boynuzu (Verilen) |

Kimliklerin kesin yazımı `ScriptableObjects_Data/WeaponIds.cs`, alias tablosu `WeaponKeyResolver.cs` içindedir. Kiti
değişen silahta eski Yemin kaydı korunur ama uygulanmaz; sessizce yeni Yemin verilmez.

## 5. Ölçümler

Ham tablolar: `olcum-verileri/k12-k49-olcum-2026-12-09.md` (izole Unity koşularından üretilir).

### 5.1 K12 / K16: silah × Yemin × armağan

Koşul: Mitik nadirlik, Tempo T3, dört eğitim kuklası, altı gerçek saldırı ve bir aktif yetenek; 16 silah, her
Yemin, armağansız ve "bütün Mühürdar armağanları aynı anda" (oyunda oluşmayan yapay üst sınır). 92 kombinasyon.

- Hata 0, isabetsiz kombinasyon 0. Tek karede en çok 8–12 olgu (iki koşu); sonsuz ya da kendini besleyen zincir görülmedi.
- Armağansız: ikincil/birincil oran en çok 0,91; hasar çözümleme 15–73.
- Bütün armağanlarla (son koşu): en yüksek oranlar İğne Cadence 2,59 ve Dash 2,47, Çöken Yıldız Kalkan Kıran 1,84,
  İkiz Kıymık 1,83. Önceki koşuda Doğum Pençesi Kanla Karşılık 1,99 ölçülmüştü; sıralama koşudan koşuya oynuyor.
  Hasar çözümleme sayısı koşuya göre 600–6 161: kaynağı kare başına işleyen alan armağanlarıdır (Ağırlaşma
  ezilmesi, Kütle alanı `dt` ile hasar verir), yani sayı kare sayısıyla büyür; zincir değil.
- Yorum (uygulayan): hızlı ve çok isabetli silahlar armağan yığınından orantısız kazanıyor; bu, her isabette tetiklenen
  armağanların doğal sonucu. Tek başına istismar kanıtı değil; **denge kararı kullanıcıda**.
- Kapsanmayan: perk ağacı, Ölçü/Nabız durumları, yoldaş, boss dirençleri, form. Bütün kombinasyonların tüketildiği
  iddia edilmez.

### 5.2 K13 / K14: oda ve boss baskısı

Koşul: oyuncu hiçbir şey yapmaz (hareket, saldırı, savunma yok), ölmez; normal oda 20 sn, boss odası 30 sn; 22 oda.
Değer "savunmasız hedefe uygulanan baskı"dır.

| Oda | Eylem/dk | İsabet/dk | Hasar/sn | İlk isabet (sn) |
|---|---|---|---|---|
| Room_01 | 116,9 | 84,0 | 16,8 | 1,28 |
| Room_02 | 21,0 | 15,0 | 3,5 | 5,09 |
| Room_03 | 129,0 | 90,0 | 18,4 | 1,79 |
| Room_04 | 54,0 | 42,0 | 8,3 | 0,98 |
| Room_05 | 57,0 | 51,0 | 10,2 | 1,88 |
| Room_06 | 39,0 | 30,0 | 5,8 | 6,15 |
| Room_07 | 42,0 | 33,0 | 6,5 | 4,94 |
| Room_Elite_Ortak | 12,0 | 15,0 | 3,0 | 0,93 |
| Route_Human_01 | 24,0 | 24,0 | 5,9 | 2,27 |
| Route_Human_03 | 66,0 | 45,0 | 9,3 | 2,33 |
| Route_Demon_01 | 69,0 | 48,0 | 9,7 | 4,29 |
| Route_Demon_03 | 89,9 | 63,0 | 19,1 | 2,28 |
| Route_Human_Elite | 0,0 | 0,0 | 0,0 | yok |
| Route_Demon_Elite | 21,0 | 12,0 | 2,4 | 5,81 |
| Room_MiniBoss | 16,0 | 10,0 | 3,1 | 0,55 |
| Room_Boss_Ilk | 32,0 | 28,0 | 9,1 | 4,94 |
| Room_Boss | 48,0 | 36,0 | 12,3 | 2,54 |
| Room_Boss_Komutan | 76,0 | 54,0 | 10,4 | 9,14 |
| Room_Boss_Sovalye | 36,0 | 0,0 | 0,0 | yok |
| Room_Boss_Heroine | 0,0 | 0,0 | 0,0 | yok |
| Room_Boss_DemonKing | 106,0 | 66,0 | 14,6 | 2,41 |
| Room_BossEcho | 38,0 | 40,0 | 12,9 | 0,57 |

**Tek örnek güvenilir değil.** Aynı ölçümün önceki koşusunda Room_02 81 eylem/dk (burada 21), ortak elit 78 (burada
12), insan rotası eliti 27–60 (burada 0) vermişti. Düşmanlar rastgele noktada doğuyor ve 20 saniyelik pencere bu
farkı ortalamıyor. Tablo "hangi oda daha zor" sıralaması olarak okunmamalı; karar için oda başına çok tohumlu
tekrar gerekir (yapılmadı).

İncelenmesi gereken gözlemler (kod değiştirilmedi; boss ve düşman tasarımı M05 / M03 kapsamında):

- **Mini boss** hareketsiz oyuncuya 30 sn'de 8 eylem ve 3,1 hasar/sn uyguluyor (iki koşuda aynı).
- **Şövalye boss'u** 18 eylem yaptı, hareketsiz oyuncuya hiç isabet ettiremedi (iki koşuda aynı).
- **Kahraman (Heroine) boss'u** 30 sn'de hiç eylem başlatmadı (iki koşuda aynı). Senaryo giriş sahnesini ya da bekleme koşulunu
  atlıyor olabilir; gerçek bir hata mı ölçüm sınırı mı olduğu **doğrulanmadı**.
- İnsan rotası eliti son koşuda 20 sn boyunca hiç eylem başlatmadı (önceki koşuda başlatmıştı); nedeni incelenmedi.
- İlk ortak boss'un ölümünden sonra Form seçimi penceresi açılır; ölçüm senaryosu bunu beklenen duraklatma sayar.

### 5.3 K23: tohumla yeniden oynatma

Aynı tohumla iki geçiş (üç oda): karşılaşma bileşimi 3/3, kapı teklifleri 3/3, doğuş noktası seçimi 3/3 aynı.
Farklı tohumda kapı teklifi ve doğuş seçimi 0/3 aynı; bileşim 3/3 aynı (bu odalarda bileşim rastgele değil).
Tohumsuz iki geçişte kapılar farklı. Koşu kimlik satırı günlüğe yazılıyor (build, karşılaşma tohumu, tekrar tohumu,
oda, form, silah, armağan, yalıtım).

Sınırlar: düşmanlar doğar doğmaz yürüdüğü için anlık konum koşudan koşuya oynar (0/3); fizik belirlenimci değildir.
Ganimet imzası boş çıktı (test öldürmeleri ganimet üretmiyor), ganimet tekrarı ölçülemedi. Tohum yokken oyun
`UnityEngine.Random` çağrılarını eskisiyle aynı sırada yapar.

### 5.4 K49: mekanik – görsel temas sapması

16 silah, 84 gerçek saldırı (girdiyle; son koşu). Sapma = klibin darbe karesinin oynatma hızıyla ulaştığı an − oynanışta
gerçekleşen ilk isabet. Pozitif: görsel geç kalıyor.

- Görsel − gerçek isabet: n=84, ortalama +0,037 sn, mutlak p50 0,046 / p95 0,069 / en büyük 0,240 sn.
- Görsel − bildirilen darbe anı: n=84, mutlak p50 0,000 / p95 0,000 / en büyük 0,272 sn. Klip hızı, hız sınırına
  takılmadıkça bildirilen darbe anına tam oturuyor; görselin gerçek isabetten 0,03–0,07 sn geç görünmesi, süpürmenin
  hedefe darbe anından önce değmesindendir (süpürme darbe anını ortalar).
- Hız sınırı: 4 saldırı alt sınıra (0,75) takıldı: İğne ve İkiz Kıymık'ın 3. ve 4. adımları. 3. adımlarda görsel
  darbe 0,24 sn, 4. adımlarda 0,05 sn **erken** geliyor (uzun süreli adım, kısa klip). Üst sınıra (8) takılan yok.
- Klipsiz yedek yol (Controller) 0; klip girdisi bulunamayan 0; son koşuda isabetsiz saldırı 0 (önceki koşuda
  Dikilitaş'ın ilk saldırısı bir kez isabet etmemişti).
- Babanın Boynuzu savaş çekici klibi yerine `Hero_Slash1` oynatıyor (hız 1,79): kendi klibi yok.

Mekanik saat değiştirilmedi. Düzeltme (bitiriş adımlarına daha uzun klip ya da alt sınırın gözden geçirilmesi)
animasyon ve silah dengesi işidir (M18); **karar kullanıcıda**.

### 5.5 K48 / K50: performans

Test build'inde `-tbPerf` sondası; ayrı masaüstü, kayıt yalıtımı açık. Makine: i7-13700H, RTX 4060 Laptop (8 GB),
32 GB RAM, Direct3D 12, kalite "Yüksek", VSync kapalı. **Tek makine; ölçüm sırasında makine başka işlerle de
meşguldü.** Aynı koşulda (1920×1080) dört ardışık koşunun ortancası 11–18 ms arasında oynadı; aşağıdaki sayılar
kesin değer değil, büyüklük mertebesidir.

| Ölçüm (1920×1080, tam ekran pencere) | Değer |
|---|---|
| Süreç başından ilk odaya | 15,3–19,9 sn (otomatik menü geçişleri dahil) |
| Menünün gelmesi / Hub yüklemesi / ilk oda yüklemesi | 3,9–4,1 sn / 0,8–1,2 sn / 0,19–0,28 sn |
| Oda geçişi yüklemesi (5 geçiş) | 0,06–0,15 sn; geçişten sonraki 2 sn'de en uzun kare 47–123 ms |
| Hub kare süresi p50 / p95 | 9,6–14,8 ms / 12,4–19,5 ms |
| Oda, 7 düşman: p50 / p95 / p99 | 10,7–18,3 / 13,4–22,5 / 14,9–25,6 ms |
| 31 düşman (24 kopya) kamera içinde: p50 / p95 / p99 | 12,9–22,9 / 15,7–26,9 / 16,4–31,5 ms |
| 31 düşman kamera dışında: p50 | 10,4–20,6 ms |
| 31 canlı düşman kamera içinde: p50 / p99 | 13,3–18,3 / 16,6–65,7 ms |
| Unity toplam bellek: menü / Hub / beş oda sonra / 31 düşman | 341 / 602–627 / 635–663 / 668–677 MB |
| Ekran kartı toplam bellek kullanımı (bütün sistem) | En çok 2,4–3,4 GB |

- 31 düşmanda 32 Animator etkin, 492 derili çizici; ekran dışında güncellenen derili çizici 0 (kırpma çalışıyor).
  Kopyaların Animator'ı kırpılmıyor (`kopyaAnimatorKirpmali` 0): ekran dışındaki düşman animasyonu hesaplanmaya
  devam eder; kamera dışı koşulun yalnız 2–3 ms hızlı olması bununla uyumlu.
- Beş oda geçişinde bellek 8–36 MB arttı; sızıntı kanıtı sayılmaz, uzun oturum ölçülmedi.
- Her oda geçişinden sonra 47–123 ms'lik tek bir uzun kare var (yükleme takılması).
- **Ölçülemeyenler**: sürece özel VRAM (sürücü bu süreç için değer vermedi), Animator güncelleme süresi ve grafik
  belleği ayrı kalem olarak (profil sayaçları yayın kipinde boş).

Ekran oranları (pencere kipi, sondanın `-tbPerfPencere` seçeneğiyle; oyun açılışta kendi ekran ayarını uyguladığı
için Unity'nin `-screen-width` bayrakları etkisizdir, ilk deneme bu yüzden geçersizdi):

| Pencere | Oran | Hub p50 | 7 düşman p50 / p99 | 31 düşman kamera içinde p50 / p99 |
|---|---|---|---|---|
| 1920×823 | 21:9 | 13,6 ms | 16,8 / 23,8 ms | 15,0 / 22,2 ms |
| 1680×1050 | 16:10 | 15,2 ms | 16,6 / 22,9 ms | 19,8 / 36,5 ms |
| 1280×1024 | 5:4 | 10,6 ms | 14,8 / 22,5 ms | 17,7 / 22,4 ms |

Üç oranda da ölçüm hatasız tamamlandı (menü, Hub, beş oda geçişi, kalabalık). Bu yalnız "çalışıyor ve kare süresi
aynı mertebede" demektir; **yerleşimin (menü, HUD, Skill Tree) bu oranlarda doğru göründüğü denetlenmedi**, manuel
kabul ister. 2560×1080 gibi masaüstünden büyük çözünürlük bu makinede denenemedi.

Optimizasyon yapılmadı (kanıtlı bir darboğaz sınırı aşılmadı; hedef kare hızı kararı kullanıcıda).

### 5.6 K30 / K33: ekonomi

`Tools/EkonomiOlcum` simülasyonu (200 tohum × 25 koşu; `bash Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25`), rapor
`k30-k33-ekonomi-olcumu-2026-12-09.md`, ham veri `olcum-verileri/k30-k33/`. Simülasyon insan oynanışı değildir.
Kanıtlanıp düzeltilenler bölüm 6'da. Rapora yazılıp **değiştirilmeyenler** (kullanıcı kararı ister):

- Öldürme XP'si yalnız Overdrive'a ve yalnız T2 üstünde gidiyor.
- Doğum Pençesi'nin tür malzemesi Ham Demir; kendi ganimet eğilimi yok.
- Düello karşılaşması koşu başına 0,07 kez görülüyor.
- Silah seviyesi ortancası +8'de duruyor (başarısızlıkta düşme +9'dan itibaren).
- Elit, kapı, ganimet ve yükseltme zarlarının bir kısmı koşu tohumuna bağlı değil.

## 6. Bu turun yeni bulguları ve yapılanlar

| Bulgu | Yapılan | Doğrulama |
|---|---|---|
| Modern tiles_Free lisansı ticari kullanımı yasaklıyor; tek etkin bağımlılık kapı kilit simgesi | Paket tamamen kaldırıldı. Kullanıcı kararıyla yerine görsel çizilmedi; `Door.prefab > LockIcon` sprite'ı boş. Lisanssız iki 2D paket, eski ekran görüntüleri ve kullanılmayan prefab da kaldırıldı (205 dosya silme, yaklaşık 3,0 MB) | Eksik referans denetimi: 68 prefab, 863 varlık, 3 sahne, 37 177 referans; kırık 0, kayıp betik 0. Build ve smoke |
| Dikilitaş'ın yükseltme tablosu test kalıntısıydı (maliyet 1, şans %100 / %98) | 16 silahın Unity'nin okuduğu değerleri dökülüp karşılaştırıldı (`WeaponCostAudit`). 15 silah ortak tabloyu kullanıyor (50 … 3 500 altın; %100 … %3). Yalnız Dikilitaş ortak tabloya çekildi. YAML'daki onaltılık dizinin sonundaki fazladan karakter zararsız (Unity 15 değer okuyor) | İzole Unity dökümü |
| Altın kapısı "+0 Altın" yazıyordu | Açıklama, ödülün verileceği (gidilecek) odanın altınını gösterir; tutar hesabı değişmedi | Kapı teklif imzasında "+20 Altın" |
| Ölümle aynı çağrıda sahne değişince dolaylı öldürme ödülü kayboluyordu | Bekleyen ödül aynı koşunun sonraki sahnesine taşınır, yeni oyuncu doğunca **bir kez** ödenir. Koşu sıfırlanınca (`RunManager.ResetRunData`) ve Gameplay dışı sahnede düşer | `-tbMuhur`: iki varyantta da tam bir olgu, tam bir ödeme |
| Yayın uygulama kimliği `com.DefaultCompany.2D-URP` idi | `com.SilkCoatGames.TempoBlade`. Şirket ve ürün adı değişmedi; kayıt yolu `Belgelerim/TempoBlade` ve PlayerPrefs anahtarı aynı kaldı | Kodda kimliği ya da `persistentDataPath`'i okuyan yer yok; gerçek kayıt parmak izi aynı |
| Örs Dönüşü, süper zırhlı taahhüt sırasında | Ölçüldü: itilen ve yolu kesilen düşman ikincil hasarı alır; sersemletme zırhlı taahhütte başlamaz | `-tbMuhur` |
| Kit denetimleri yüke duyarlıydı (Fay Hattı, Annenin Kılıcı) | Annenin Kılıcı'nda neden bulundu (test düzeneği canı başka döngüde dolduruyordu; hasar iptali doğrudan bildirime bağlandı). Fay Hattı'ndaki kalışın nedeni yakalanamadı; tanı çıktısı eklendi | `-tbKitler` iki ardışık koşuda 473/473 |

## 7. K52: yayın adayı denetimi

| Konu | Durum |
|---|---|
| Şirket / ürün adı | SilkCoatGames / TempoBlade (değişmedi) |
| Uygulama kimliği | `com.SilkCoatGames.TempoBlade` (bu turda düzeltildi; eski değer Unity şablonundan kalmaydı) |
| Sürüm | `bundleVersion` 1.0; `BuildInfo` damgası build sırasında yazılıyor. Sürüm numarası kararı kullanıcıda |
| Kayıt yolu | `Belgelerim/TempoBlade/save.json`, değişmedi. Yayın build'i açıldı, gerçek kayıt parmak izi aynı |
| Smoke ve performans sondası | Yalnız `-tbTestBuild` ile derlenen build'de çalışır; yayın build'i `-tbSmoke` bayrağını yok saydı |
| Varsayılan ekran | 1920×1080, tam ekran; oyun kendi ayarını açılışta uygular (`TempoSettings.ApplyDisplay`). Pencere boyutu elle değiştirilemez (`resizableWindow` kapalı), Alt+Enter açık |
| Arayüz ölçekleme | Tuvaller 1920×1080 referans, genişlik/yükseklik eşlemesi 0,5 |
| Yayın build'i açılışı | 75 sn açık kaldı, günlükte istisna yok. Ayrı masaüstünde özel tam ekran alınamadı, Unity çerçevesiz tam ekrana düştü (test ortamına özgü olabilir) |
| Build boyutu | Yaklaşık 1,04 GB (test ve yayın aynı) |
| Arka planda çalışma | `runInBackground` kapalı: pencere odağı kaybedince oyun durur |
| Lisans | K53: ticari lisansı olmayan paketler kaldırıldı; BGM, Parry sesi, Mixamo, MPFB ve kalan ödül ikonlarının kaynağı doğrulanmadı (NOT_VERIFIED) |

Yapılmayanlar: imzalama, mağaza paketi, kurulum programı, başka makinede ya da başka ekran kartında deneme, gerçek
21:9 / 16:10 monitörde tam ekran, uzun oturum. Bunlar M13 manuel kabulünün ve yayın kararının parçasıdır.

## 8. Bağımsız ikinci inceleme (Gemini Neon, salt okunur)

Üç paket gönderildi (kişisel veri içermez): kayıt / oda / ödül kodu, on bir kit ve kural sınıfı, ortak kit tabanı ile Son
Çınlama. Bulgular kodla karşılaştırıldı; yalnız doğrulananlar düzeltildi.

| Bulgu | Karar |
|---|---|
| `WeaponKeyResolver.Register` reddedilen kayıtta iz bırakıyor | Doğru, düzeltildi (önce ret koşulları, sonra yazma) |
| `GetWeaponByKey` tabloda olmayan silahı ilk soruda bulamıyor | Doğru, düzeltildi |
| Tohum kaldırılınca Mühürdar ve ganimet akışı tohumlu kalıyor | Doğru (yalnız test yolunda), düzeltildi |
| Taşıma bekleyişi koşu sınırında sıfırlanmıyor | Doğru, düzeltildi |
| Aynı kayıt iki kez "taşınabilir" | Çift ödeme yok (defter her kaydı bir kez boşaltır); yalnız sayaç. Değişmedi |
| Babanın Boynuzu: ölen rakip baskı biriktiriyor, kök hakkını harcıyor | Doğru, düzeltildi |
| Annenin Kılıcı, Fay Hattı: gardın yuttuğu darbe pencereyi ve baskıyı harcıyor | Doğru, düzeltildi. Çöken Yıldız'da bilinçli bırakıldı |
| Annenin Kılıcı: aynı kök ikinci pencereyi tüketiyor | Doğru, düzeltildi |
| Fay Hattı Parry Yemini: kimliği 0 olan savuşturma başka rakibin fayını besliyor | Doğru, düzeltildi |
| Dikilitaş: süresi dolmuş hüküm yeni hükmü engelliyor | Doğru, düzeltildi |
| Son Çınlama: kök hakkı uygunluktan önce harcanıyor; süresi dolmuş Açlık bir kare sayılıyor | Doğru, düzeltildi |
| Hasarla düşen hazırlık, arada iyileşme olursa düşmüyor | Doğru, düzeltildi (hasar olgusu da düşürür) |
| Kit uyarıları dönüşümlü olarak yeniden yazılıyor; kitsiz silah boş kimlikli veriyle eşleşiyor | Doğru, düzeltildi |
| Doğum Pençesi, Önden Giden: saldırı kimliği iç içe gelirse çift ödeme | Somut yol bulunamadı (oyuncu saldırıları sıralı). Değişmedi |
| Ölü oyuncu yetenek kullanabilir; ölümde kit durumu sıfırlanmaz | Geçersiz: denetleyici `combat.IsAlive` ister; ölüm koşuyu bitirir, kit oyuncuyla yok olur |
| Katman kapanınca bekleyen gecikmeli darbe düşmüyor | Nadirlik yalnız Hub'da değişir; kuşanma değişince düşer. Değişmedi |
| Kural sınıflarında `Tick`'ten önce gelen çağrıda bir karelik süre taşması (dört kit) | Düşük; en çok bir kare. Değişmedi, kayıt altında |

## 9. Kullanıcıda kalan kararlar

1. K20: bütün kit sayıları, adları, Yemin metinleri; bölüm 3'teki yorumlar; ebeveyn kit taslakları.
2. K35: görev odasının yuvası (ortak bölümün 5. odası), ortam dekoru, yeni oyuncu metinleri.
3. K08: 0,4 sn sersemletme; yoldaşın tam öldürme ödülü; `Kill` olgusu olmayan birincil darbelerin ödülü; tek alan
   etkisinde tek öldürme XP'si. **O04 (dolaylı ölümde öldürme Tempo'su) kapalı duruyor.**
4. K12 / K16: armağan yığınında hızlı silahların oranı (bölüm 5.1) denge sorunu sayılacak mı.
5. K13 / K14: mini boss, Şövalye ve Heroine gözlemleri M05'te mi ele alınacak.
6. K49: alt hız sınırına takılan dört adım (İğne, İkiz Kıymık) ve Babanın Boynuzu'nun klibi.
7. K30 / K33: bölüm 5.6'daki beş ekonomi gözlemi.
8. K53: kilitli kapıda simge yok; yeni bir simge istenip istenmediği. BGM, Parry sesi, Mixamo, MPFB ve kalan ödül
   ikonları için kaynak belgesi.
9. K52: sürüm numarası (`bundleVersion` 1.0) ve bölüm 7'deki ekran oranı gözlemleri.
10. Önceki turlardan: K59 ve K24 0,35 sn, K42 göçünde aynı gün kuralı, K05'te açık kalanlar, K60 eşikleri.
11. K11 (koşuyu askıya alma) ertelemesi sürüyor mu.

## 10. Manuel kabul listesi (bu turun ekleri)

Önceki liste `kaynak-kod-inceleme-cozum-durumu-2026-12-08.md`, "Manuel kabulde bakılacaklar" bölümündedir. Ekler:

- K20: her silahta Normal → Mitik katmanların hissi; aktif yeteneğin hazırlığı, iptali (Dash, hasar) ve "rakip yokken
  bekleme harcanmaz" kuralı; Açlık koşulu bozulunca yalnız Mitik gücün kapanması; HUD, Demirci, Dükkân, İstatistik ve
  TempoPedia metinlerinin gerçeği yansıtması; Yemin değiştirme.
- K22: gerçek eski kayıtla açılış (önce yedek alın): silahlar, seviyeler, nadirlik, Yemin, İmza yerinde mi.
- K35: harita parçası diyalogundan görev sonuna; kapının anlaşılırlığı; Elyra yaralıyken kapının çıkmaması; terk edip
  sonraki koşuda yeniden deneme; iki formda.
- K26: Altın kapısındaki tutar, alınan altınla aynı mı.
- K53: kilitli kapının simgesiz görünüşü yeterince okunuyor mu.
- K49: İğne ve İkiz Kıymık bitiriş adımlarında görsel darbe erken mi hissediliyor.
- K52: 21:9, 16:10 ve 5:4 ekranlarda menü, HUD ve Skill Tree yerleşimi; pencere / tam ekran geçişi.
- K23: aynı tohumla iki koşunun aynı kapıları sunması (geliştirici kullanımı; oyuncuya açık arayüz yok).
