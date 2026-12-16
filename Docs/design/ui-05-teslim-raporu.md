# UI-05: Hikâye ekranları, uygulama ve entegrasyon

Tarih: 2026-12-16 · Dal: `feature/combat-v3` · Başlangıç: `7f0f2af5`

**Durum: on ekran ailesi oyunda, denetimler geçti. Ayaz eğitimindeki görünürlük kusuru ayrı düzeltmeyle kapandı: [ui-05-ayaz-duzeltme-raporu.md](ui-05-ayaz-duzeltme-raporu.md).** Kullanıcı, Ayaz eğitimi dışındaki UI-05 ekranlarını görsel olarak kabul etti.

## 1. Ekranlar

| Ekran | Yapılan |
|---|---|
| Ana Menü | Karma, İnsan ve İblis temaları. Tema kayıttaki forma göre seçilir; kayıt yalnız okunur, bozuk ya da eksikse Karma açılır. Klavye, fare ve tek seçili satır. |
| KİM OLACAKSIN? | İlk basış yalnız aday seçer. "Onayla · İNSAN / İBLİS" ayrı düğmedir. Vazgeç ve Esc adayı düşürür; ekran seçim yapılmadan kapanmaz. |
| Diyaloglar | Gündelik, Gümüş (Anı), Altın (Dönüm noktası) ve Romantik tek panelde; Savaş İçi balonu konuşanın adını yazar. Metinler gerçek diyalog dosyalarından gelir. Romantik kararda ayrı Onayla vardır. |
| Saniye Anı | P43 odası, konuşan adı ve otomatik altyazı. Mevcut süre ve akış aynı. |
| Pencere | Canlı savaşın üstünde rozet, kenar ışığı ve altyazı. Duraklatma, düğme ve modal yok. |
| İkinci Büyük Karar | Aday, ayrı onay ve Vazgeç. İlk ebeveyn Pencere'de öldürüldüyse ekran açılmaz. |
| Reddedilen Yarı | ZAMAN DURDU, tek Devam. Boss can çubuğu görünmez. |
| Dört final | Her sonun kendi levhası. Yalnız "Son" düğmesiyle kapanır. |
| Ayaz eğitimi | Sekiz form, temiz seri ve "Öğrenilen n / 8" ayrı gösterilir. |
| Ölçü ve Vurgu | Yapılan eylem, sıradaki eylem, gerçek tetiklenme ve kalıbın verisindeki değerler. |

Eski menü süslemesi, form ekranı, hikâye paneli ve diyalog paneli çizimi yenisiyle değişti; yanında eski yol bırakılmadı. Hikâye, mekanik, ekonomi, denge ve kayıt şeması değişmedi.

## 2. Varlıklar

28 renkli PNG ve 10 maske `Assets/_Project/Resources/UI/ScreenArt/P40`–`P46` altında. Paketteki 25 mevcut varlık bağlantısı doğrulandı. Denetim: `py -3 Tools/AssetStudio/ui05_import.py --check`.

## 3. Doğrulama

| Kontrol | Süre | Sonuç |
|---|---|---|
| İki derleme birimi | | 0 hata |
| Varlık denetimi, UIHarness | | Geçti, 139/139 |
| UI-05, 1. koşu (tam akış) | 230 sn | 160/170 |
| UI-05, 2. koşu (tek düzeltme turu, değişen ekranlar) | 67 sn | **109/109** |
| UI-04 regresyonu | 95 sn | **115/115** |
| UI-03 regresyonu, yanlış bayrakla | 116 sn | 108/109 |
| UI-03 regresyonu, doğru komutla | 90 sn | **109/109** |

**Süre:** Unity koşuları toplam 9 dk 59 sn. 5 dakikalık hedef aşıldı, 10 dakikalık sınırın hemen altında kalındı. Çalışma zamanı hatası yok.

**Önceki 224 denetim korundu** (115 + 109). UI-04'ten açık kalan kapı ölçümü `kapi:yerVeTetikAyni:yan` 1. koşuda geçti.

**1. koşudaki 10 hata:**
- **Diyalog (6):** test profilinde sıradaki tanışma sahnesi denenen sahnenin önüne geçiyordu. Senaryo düzeltildi, 2. koşuda geçti.
- **Menü (1):** senaryo, kendi yaptığı form değişikliğini de kayıt değişikliği sayıyordu. Ölçüm ayrıldı, geçti.
- **Karar ve iki final (3):** senaryo başlığı özgün harfleriyle arıyordu, ekranda ise büyük harfle yazılıyor. Başlık denetimi 2. koşuda önizleme ekranlarında geçti. Gerçek rota yeni karşılaştırmayla **yeniden koşulmadı**; 1. koşunun karelerinde başlıklar doğru, aynı ekranların diğer adımları da geçti.

**UI-03'teki tek hata** komuttan geldi: `-tbDonanSaniye` bayrağı bu kabulde kullanılmaz. Bayrakla, Donan Saniye anı boss odasında zamanı durdurdu. Kod değişmeden doğru komutla 109/109 alındı.

**Özellikle denetlenenler:**
- **Bir kez uygulanma:** form, romantik karar, ikinci karar, Devam ve Son düğmelerine art arda iki kez basıldı; sonuç bir kez işlendi.
- **Kayıt:** menü açılışı bellekteki kaydı ve diskteki dosyayı değiştirmedi. Koşunun sonunda gerçek kayıt klasörünün parmak izi aynıydı.
- **Modal ve Esc:** Esc karar ekranlarını kapatmadı, duraklatma menüsünü açmadı; ekranlar kapanınca kilit kalmadı.
- **Pencere:** oyuncu yürüdü, hafif vuruş etkisiz kaldı, ağır vuruş "alındı", beklemek "verildi" sonucunu yazdı.
- **Atlama kuralı:** Heroine Pencere'de öldürülünce ikinci karar açılmadı.
- **Finaller:** son boss yaşarken açılmadı, beklemeyle ve Esc ile kapanmadı, koşu bir kez sayıldı.

**Düzeltme turunda giderilenler:** form ekranında Edge'in kesik duran kenarı, "DEMON KİNG" ve "HEROİNE" yazımı, Ayaz cümlesinin Nabız ve Ölçü şeridine binmesi, eğitimde Ölçü kartının temiz seriye binmesi, balonun konumu, küçük kalan Ölçü kartı.

## 4. 26 kompozisyonun Unity karşılıkları

Hepsi gerçek Unity karesi, montaj yok; 1600×900. Doğal oyunla değil senaryo yardımıyla kurulanlar:

| Kare | Nasıl kuruldu |
|---|---|
| 01–03 Menü | Form test oturumunda ayarlandı. |
| 04–06 KİM OLACAKSIN? | Gerçek büyük boss sonrası akış, doğrudan çağrıldı. |
| 07–11 Diyaloglar | İlişki kademesi ve bekleyen sahne test kaydında ayarlandı. Sahne canlı Hub'dır; örneklerdeki sinematik arka plan bilerek kullanılmadı. |
| 12 Savaş içi | Elyra doğrudan çağrıldı, cümleyi kendisi söyledi. |
| 13, 15 Saniye Anı | Boss odasına atlandı, boss faza hasarla indirildi; an kendiliğinden açıldı. |
| 14, 16 Pencere | Önceki savunma zinciri atlandı, Pencere doğrudan açıldı. Süresi ve sonucu oyunundur. |
| 17, 18, 19, 20 | **Önizleme.** 17 ve 18'in gerçek akıştaki ilk koşu kareleri de galeride (`…_gercek_ilk_kosu`); 17'de düzeltmeden önceki "KİNG" yazımı görünür. |
| 21, 24 finaller | **Önizleme.** |
| 22, 23 finaller | Gerçek sonuç: kararlar oyunda verildi, son boss yenildi. Odalara atlandı, düşmanlar test hasarıyla düştü. |
| 25 Ayaz | Üç form önceden öğrenilmiş sayıldı, dört Parry olgusu elle verildi. |
| 26 Ölçü | Kalıbın notaları elle verildi; Vurgu gerçek tetikleyiciden geçti. |

## 5. Onaylı kompozisyondan bilinçli farklar

- Anlatı yazısı Inter italik. Örneklerdeki Georgia projede yok.
- İkinci kararda metin kutusu biraz yukarıda; onaylı düzende yeri olmayan Onayla ve Vazgeç satırı alta eklendi.
- Pencere altyazısı ve Ayaz cümlesi, canlı Nabız ve Ölçü göstergesinin üstünde durur.
- Ölçü kartı savaşı kapatmasın diye %74 boyutta.
- Vurgu değerleri kalıbın temel değerleridir; perk etkisi karta yansımaz.

## 6. Kalan kusurlar

> 1 ve 2 numaralı kusurlar 2026-12-16 düzeltmesinde giderildi: [ui-05-ayaz-duzeltme-raporu.md](ui-05-ayaz-duzeltme-raporu.md).

1. **Ayaz eğitiminde üst panel sahneyi örtüyor (25).** Kamera Hub'ın üst sınırına dayandığında Ayaz, Yankı ve Ayaz'ın balonu panelin arkasında kalıyor. Oyuncu rakibini göremeyebilir. Tek düzeltme turu kullanıldığı için bırakıldı. Önerim: paneli küçültmek ve balonu eğitim sırasında panelin altına almak.
2. "Eğitimi bırak" yazısı açık zeminde zor okunuyor (25).
3. Diyalog panelinin altında Nabız ve Ölçü göstergesi silik biçimde seçiliyor (07–11).
4. Heroine odasında boss adı, arkadaki beyaz ışığın üstünde zor okunuyor (14). Boss göstergesi UI-05'te değişmedi.

## 7. Doğrulanamayan durumlar

- "Kimsenin çocuğu" ve "Varis" sonlarına gerçek rotadan ulaşılması; İblis rotasında ikinci kararın ve ZAMAN DURDU'nun gerçek akıştaki hâli.
- Düzeltme turundan sonra iki boss rotasının baştan sona tekrarı.
- Pencere'nin savunma zinciri oynanarak açılması.
- Diske gerçek kayıt yazımı (test oturumu kaydı bellekte tutar).
- 16:9 dışındaki oranlar, gamepad, Windows build, uzun koşu, performans ve bellek.

## 8. Dosyalar

- Galeri: `Docs/design/ui-05-galeri/` (31 kare)
- Karşılaştırma: `Docs/UIReferences/karsilastirma/ui05/` (26 ikili, git dışı)
- Kabul: `-tbGameplayLook -tbUI05 -tbDonanSaniye`; kısa tur için `-tbUI05Duzeltme` eklenir (`AstralGameplayPlaytest.UI05.cs`)
