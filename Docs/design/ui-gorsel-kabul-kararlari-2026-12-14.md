# TempoBlade — UI-02 görsel kararları ve üretim devamı

**Tarih:** 2026-12-14 · **Dal:** feature/combat-v3 · **Teknik teslim:** 54ffaee747494b6a2f09c6c4f339f2e950fa84d1

Kaynaklar: [UI-02 teslimi](ui-02-teslim-raporu.md), [varlık sözleşmesi](ui-asset-sozlesmesi.md), [UI üretim kararları](ui-uretim-kararlari-2026-12-14.md), yerel Astra pilotu `Docs/UIReferences/Production/Pilot_P1-P4/`.

Kullanıcı G01–G08 önerilerini kabul etti; G05 için üç P19 yönünün birleştirilmesi yerine üçünün de forma bağlı kullanılmasını önerdi. Aşağıdaki form eşlemesi sanat yönetimi önerisidir; nihai oyun içi kabul bekler. Adayların statik görsel değerlendirmesi uygulama veya manuel kabul değildir.

| ID | Karar |
|---|---|
| G01 | Cinzel başlık ve Inter gövde. Türkçe glifler ve OFL lisansı korunur. |
| G02 | HUD ölçeği A — Denge. Gerçek oyunda kontrol edilir. |
| G03 | Hibrit shader iskeleti + ressamca dekor/doku. Normal ışıma başlangıçta yaklaşık %40–60 azaltılır, gerçek ekran görüntüsüyle ayarlanır; güçlü ışık olay/seçim durumuna ayrılır. 9-slice yedeği korunur. |
| G04 | P1–P4 sanat dili kabul; kompakt köşeler 22 px'de sade ve okunur olmalı. Siyah İnsan kalbi koyu zeminde gümüş konturla ayrışmalı. |
| G05 | Üç P19 kılıç yönü ayrı ayrı korunur; forma bağlı görünüm. Önerilen eşleme: Karma A Restorasyon, İnsan B Astral ihtişam, İblis C Yaşayan kılıç. Ortak gösterge koordinatları, silüet dili, mavi dolum, kademe konumu, gerçek veri ve mekanik davranış korunur. Eski sprite'lar silinmez. |
| G06 | T4 Sessiz Tutulma sanat yönü; gerçek doluluk ve taşkın miktarı okunur kalır, görsel yeni eşik/kurallar tanımlamaz. |
| G07 | Boss barı aynı premium materyal diliyle iyileştirilir; gerçek HP, faz elmasları ve görünürlük kuralları değişmez. Ek yuva/ölçü gerekirse Claude sözleşmeye yazar, Astra üretir. |
| G08 | Astra P1–P4 eksik yuvaları tamamlar; mevcut 16 aday tekrar üretilmez (yalnız kusurlu olan revize edilir). |

## Sıradaki paket

1. Astra: mevcut 40 aday, katmanlar ve sözleşmeyi kullan; P1–P4 eksik yuvalarını ve gerekli kompakt varyantları tamamla, P19 üç forma eşlenen katmanları üretime hazırla. Önceden hazırlanmış işi gereksiz tekrar etme. Adayları Assets dışında tut. Gemini/Flow erişimi doğrulanmadı; desteklenen abonelik hakları veya mevcut ücretsiz araçlar öncelikli. Ücretli çağrı yalnız açık bütçe onayıyla.
2. Claude: Cinzel/Inter ve A ölçeği, shader estetik ayarı, gerçek varlıklar için import ve P19 form seçimi adaptörü, boss barı görsel yuvaları. Adaylar görsel kabulden sonra alınır; aynı anda iki ajanın Unity dosyalarına yazması yok. Önceki tempo görselleri geri dönüş yolu olarak korunur.
3. Tek kısa galeri/oyun içi karşılaştırma; manuel kabul ve gerekiyorsa sınırlı revizyon. UI-03'e kendiliğinden geçilmez. Test hedefi 5 dk, üst sınırı 10 dk, tam harness/uzun Play/build yok; tekrar yakalama ancak somut hata varsa. K/M açık kayıtları ve kullanıcı yerel değişiklikleri korunur; main merge yok.

Bu belge karar kaydıdır; görsel varlıkların Unity'ye entegre edildiği veya runtime kabulün tamamlandığı anlamına gelmez.
