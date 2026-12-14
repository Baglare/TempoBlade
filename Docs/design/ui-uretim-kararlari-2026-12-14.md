# TempoBlade — UI üretim kararları ve ilk üretim paketi

**Tarih:** 2026-12-14 · **Dal:** `feature/combat-v3` · **UI-01:** `150eef1e62f6f446187f0d5360a55be10578cb57`
**Statü:** Kullanıcı UI-01 değerlendirmesindeki 14 öneriyi onayladı; Claude ve Astra için ayrı, uyumlu görevler hazırlanacak. Uygulama veya görsel kabul kanıtı değildir.

Kaynaklar: [UI-01](ui-uygulama-analizi-ve-yol-haritasi.md), [Faz 1–3 şartnamesi](ui-faz-1-3-butunlesik-sartname-2026-12-12.md), [S34–S41](m-k-uretime-devir-kararlari-2026-12-14.md). UI karar kodları UI-K01…UI-K14, teknik K01–K63 ile karıştırılmaz.

| Karar | Onaylı yön |
|---|---|
| UI-K01 | Savaş HUD'undaki özgün Tempo kılıcı, dolum, kademe, forma bağlı görünüm ve davranış korunur. Ayrı Hub Tempo paneli talebi yok. Can ayrı gösterge olur. |
| UI-K02 | Can ve Tempo için iki gerçek ekran ölçeği karşılaştırılır; nihai oran görsel kabulde seçilir. Karma siyah/kızıl çift kalp motifi, İnsan siyah, İblis kızıl; tümünde tek HP havuzu. |
| UI-K03 | Gotik karakterli serif başlık + Inter gövde; Türkçe glif ve ticari kullanım lisansı doğrulanır. Art Bible'ın eski tipografi kararı UI için bu yönle güncellenir; kesin serif font seçimi pilotta. |
| UI-K04 | Astra premium portre ve anlatı illüstrasyonlarını üretir; canlı karakter önizlemesi 3B. Menü katmanları/nihai kimlik için model bağımlılıkları korunur. |
| UI-K05 | Özgün yeni dükkân tüccarı, karakter üretim aşamasına devredilir; bu turda kanon/model oluşturulmaz. |
| UI-K06 | Envanter istatistiklerinde yeni tablo + canlı Edge önizlemesi; eski beden haritası hedef görünüm değildir. |
| UI-K07 | TempoPedia karakter/düşman/boss/silah özel görselleri; mekanik için ikon ve diyagram. Keşif ve spoiler kuralları korunur. |
| UI-K08 | Developer Mode IMGUI korunur, konseptlere uygun görsel düzen; teknik mantık ve yalıtım korunur. |
| UI-K09 | Diyalog ilişki puanı/barı kaldırılır, yalnız izinli ilişki kademesi gösterilir. İlişki mekaniği değişmez. |
| UI-K10 | Ayar etiketi: Astral Efekt Yoğunluğu; mevcut veri anahtarı korunur. |
| UI-K11 | S10 isteğe bağlı planlama modu UI-03 Perk Ağacı paketine dahil; onay öncesi harcama yok, mevcut anında alım ve çift tıklama korunur. |
| UI-K12 | Docs/UIReferences/ yerel referans arşivi .gitignore kapsamına alınır. ZIP ve çıkarılmış referanslar commit edilmez. |
| UI-K13 | Astra pafta bazlı kontrollü görsel üretim, önce P1–P4; hibrit shader iskelet + ressamca dekor/doku. İlk pilot görsel kabulden önce seri üretim yok; gerekirse 9-slice. |
| UI-K14 | Gamepad'e uygun mimari; tam gamepad desteği erteli. |

## Üretim sağlayıcısı ve harcama sınırı

Kullanıcı mevcut Google AI Pro aboneliği üzerinden Nano Banana 3 kullanımına öncelik verilmesini istedi; kota biterse veya kalite yetersizse yerel OpenAI Image Studio alternatif olabilir. Abonelikli Gemini/Flow erişimi ve Gemini Developer API ayrı değerlendirilir. Astra yalnız yetkili, desteklenen arayüzleri kullanır; erişim yoksa kullanıcıya hazır prompt verir. Ücretli API çağrısı öncesinde mevcut harcama ve tahmin sunulur, kullanıcıdan açık tutar onayı alınır. Kota/erişim kısıtlarını aşma, hesap/anahtar paylaşımı veya otomatik ücretli fallback yok. Flow resmi kılavuz: https://support.google.com/flow/answer/16729550 ; API fiyatları: https://ai.google.dev/gemini-api/docs/pricing/ .

## İlk paket ve sınırlar

Claude: mevcut runtime uGUI/TMP, ortak tema ve yaşam döngüsü, bileşen galerisi, ayrı Can ve boss barı pilotu. Astra: P1 süs, P2 doku, P3 anatomik kalp ailesi, P4 Can barı parçalarının referans temelli pilotları. İlk ortak sözleşmede ölçüler, alfa, 9-slice, sprite pivots, dosya adı ve kabul durumları belirtilir. Adaylar Unity Assets dışında tutulur; onaylanan gerçek parçaları Claude entegre eder. İlk pilot onayından önce tüm paftaları seri üretme, bütün ekranları yeniden yazma veya yeni oyun mekaniği başlatma.

16 kalıcı silah kimliği (12 normal + 4 ebeveyn varyantı) mevcut referans; UI-01 P6'da S30 üç silah tekrar sayılmış, 19 kesin ikon sayısı değildir. Varyant paylaşımı ve gerçek benzersiz model gereksinimi sonra doğrulanır. UI-02 dışında S10, tüccar, nihai karakter/çevre/silah modelleri, portre/anlatı seri üretimi, ekonomi, manuel M/K kabul, Developer Mode tam görsel düzeni kalır.

Otomatik test hedefi 5 dk, kesin üst sınır 10 dk toplam; kısa hedefli derleme ve saf kontroller. Tam harness, uzun Play/soak, performans taraması ve build yok. Çalıştırılmamış testler PASS değildir. Kullanıcı yerel değişiklikleri korunur, main'e merge yok. Bu belge yeni UI uygulamasını kendi kendine başlatmaz.
