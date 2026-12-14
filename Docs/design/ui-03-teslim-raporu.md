# UI-03 teslim raporu: ana oyun ekranlarının premium uygulaması

Tarih: 2026-12-14 · Dal: `feature/combat-v3` (`67514ed5` üstüne) · Merge yok · UI-04'e geçilmedi.

Kaynaklar:
- `ui-faz-1-3-butunlesik-sartname-2026-12-12.md`
- `ui-uretim-kararlari-2026-12-14.md`
- `ui-gorsel-kabul-kararlari-2026-12-14.md`
- `ui-02b-teslim-raporu.md`
- `ui-asset-sozlesmesi.md`
- S01–S41 (`m-k-*.md`)
- Konsept arşivi `Docs/UIReferences/TempoBlade_Final_Orijinal.zip`

Varlık eşlemeleri ayrı belgededir: `ui-03-varlik-eslemeleri.md`.

**Durum etiketleri:**
- **Tamam:** kod hazır, derleniyor, saf testi veya yakalaması var.
- **Kısmi:** bir bölüm eksik; ne olduğu satırında yazılı.
- **Açık:** yapılmadı.

Oyun içi görsel kabul hiçbir ekranda yapılmadı. Otomatik kontroller elle kabul yerine geçmez.

## 1. UI-02B cilası

| Madde | Durum | Not |
|---|---|---|
| Metal/obsidyen baskın, hover/basılı daha az mor | Tamam | `TempoFrame` parıltı ve kenar değerleri ile `TempoSelectableVisual` hover ve basılı tonu düşürüldü. |
| HUD ölçeği A korunur; Can barı ~%20 kalın, kalp madalyonu biraz büyük | Tamam | Preset A: kalp 64, bar 17. Kalp/madalyon oranı 0,86 (harness'te denetleniyor). |
| 5:4'te HUD ile boss barı üst üste binmesi | Tamam | Çakışma gerçekti. `BossBarRules.FitScale` ve `BossHealthBar.LeftReserve` ile bar küçülüyor ve sol HUD'a değmiyor (harness: 5:4 ve 16:9). |
| Kilitli kartta ikon çakışması | Tamam | Kilit glifi ikonun köşesine taşındı (`SetLockGlyph`). |
| Tooltip alt bilgi boşluğu | Tamam | `TooltipService` |
| Hikâye ve kalıcı kararlarda ayrı onay düğmesi, çift tık onay sayılmaz | Tamam | `FormChoiceUI` ve `StoryPanelUI`: seçim yalnız aday işaretler, onay ayrı düğmededir ("Onayla · İnsan", "Onayla · geri alınamaz"). `TempoModal` StoryDecision kipi de ayrı düğme kullanır. Harness'teki iki kalıcı karar çağrısı `ConfirmChoice` yoluna taşındı. |
| P19 forma bağlı Tempo HUD | Korundu | Değişiklik yok. |

## 2. Ayarlar ve Hub duraklatma

**Ayarlar:** Tamam (yakalama 09 ve 10).
- 4 sekme: Görüntü, Ses, Oynanış, Kontroller.
- Sol listenin kaydırması bağımsızdır. Sağda bağlamsal açıklama ve önizleme paneli (metin, klavye, seviye, kırılma) vardır. Alttaki işlem şeridi sabittir.
- "Astral Efekt Yoğunluğu" etiketi eklendi; ayar anahtarı değişmedi (`NeonEffects`).
- Yeni ayar **Azaltılmış hareket** eklendi:
  - anahtarı `TempoBlade.ReducedMotion`, varsayılanı kapalı; eski kayıtlarda anahtar yoksa kapalı okunur;
  - `UITween` geçişlerini anında bitirir;
  - `FractureBudget` kırılma etkilerini kısar;
  - HUD nabız parlamalarını durdurur.
- Kontroller sekmesindeki tuş adları ve klavye haritası gerçek Input System bağlamalarından okunur. Gamepad bağlaması gösterilmez, çünkü desteklenmiyor (`SettingsControlRules`).
- Yalnız gerçekten var olan ayarlar listelenir. HEAD ile karşılaştırıldığında hiçbir ayar referansı düşmedi.

**Hub duraklatma:** Tamam (yakalama 11). Konsept 3.4-02 ile karşılaştırma:
- sol kart "OYUN DURAKLATILDI / NEFES AL.";
- Form ve Can satırları; koşudaki duraklatmada ek olarak Oda ve Tempo;
- dört düğme;
- "Ana Menü" kritik onay ister: koşuda "Koşuyu bırak?", Hub'da "Ana menüye dön?".

Savaş duraklatmasındaki armağan ve Olgunluk bölümleri UI-04 kapsamındadır; yapılmadı.

## 3. Ana savaş HUD'u

Durum: Kısmi. Mesaj kaynaklarının çoğu UI-04/05 kapsamındadır; ayrıntı aşağıda.

**Konsept 03'ten uygulananlar:**
- **Nabız halkaları:** sol altta gerçek halkalar, İnsan ve İblis ayrı. P8 jeton ikonları kullanılır; ikon yoksa metin glifi çıkar.
- **Ölçü kalıpları:** alt ortada üç ayrı kart.
- **Eylem ikonları:** gerçek eylem ikonları (P7).
  - Es nota olarak gösterilmez; müzikteki es işaretiyle gösterilir ve dinlenme penceresi açıkken nabız atar.
  - Vurgu, `OnAccent` olayında kendiliğinden parlar ve P7 Vurgu ikonunu gösterir.
- **Silah yeteneği:** yalnız açıldıysa görünür. Gerçek bekleme süresi `WeaponKitController.AbilityCooldownTotal` alanından okunur (salt okunur ek). Tuş adı ve "N sn / Hazır" yazısı da gösterilir.
- **Yoldaş çağırma:** bağlamsal alan sol ortadadır (`CompanionField` kartı kit çerçevesine taşındı).
- **Mesaj önceliği:** Uyarı > Ödül > Öğretici (`HudMessageQueue`).
  - Kesilen mesaj kalan süresiyle geri döner. Aynı kimlik yığılmaz. Bu davranışlar harness'te denetleniyor.
  - **Sınır:** bugün gerçek kaynak yalnız Mühür seviye atlaması (Ödül). Uyarı ve öğretici kaynakları (SealBoon, TrainingArea) UI-04/05 kapsamındadır. API hazırdır (`OlcuNabizHUD.PostMessage`), sahte mesaj üretilmez.

Kullanılmayan beceri, sahte değer ya da ek gösterge yoktur. Eski "son notalar" şeridi ve metin kalıp satırları kaldırıldı.

## 4. Altı Mühür ve Perk Ağacı

Durum: Tamam; görsel kabul açık.
- **Seçici kartları:** kırık taş Sub çerçeve, İnsan/İblis tonları.
- **Mühür simgesi:** P12 mühür ikonu kullanılır; yoksa prosedürel amblem.
- **Kart satırı:** "Seviye L / 25 · ◆ N Beceri Puanı".
- **Değişmeyen işlevler:** yakınlaştırma, kaydırma, sığdırma, arama, filtre, favori, durumlar, 174 prosedürel perk glifi ve K24 çift tıkla anında alım.

**S10 planlama kipi** isteğe bağlıdır; normal alım aynen sürer.
- Taslak üzerinde **Z** geri alır (en çok 64 adım).
- **O** ya da "Planı onayla" düğmesi onay penceresini açar. Pencere alım sırasını, maliyetleri, engelleri ve toplamı listeler.
- Onay `SkillTreeRules.UnlockBatch` ile yapılır ve ya hepsi alınır ya hiçbiri:
  - sırasıyla parmak izi denetimi, simülasyon ve klon üzerinde deneme yapılır;
  - ardından anlık görüntüyle gerçek uygulama gelir; herhangi bir hatada durum geri yüklenir;
  - pencere açıldıktan sonra durum değiştiyse sonuç `Changed` olur ve hiçbir puan harcanmaz;
  - geçersiz plan kısmi alım üretmez.
- Bu davranışlar harness'te denetleniyor.

## 5. Dükkân

Durum: Kısmi.
- Malzeme ve silahlar tek ekran ailesindedir (`AtelierKit` premium kabuk). Gerçek kategoriler (Bugün, Özel, Silah rafı), stok, fiyat ve miktar seçici var.
- Satırlarda P5 ikonları gösterilir. Sıra: önce `ItemSO.icon`, sonra P5 dosyası, sonra baş harf.
- Alımdan ve satıştan sonraki kese bakiyesi önceden yazılır.
- Başarıda yeşil mesaj ve kırılma geri bildirimi, yetersiz altında kızıl mesaj ("N altın eksik") çıkar.
- Silah karşılaştırması mevcut radar ve sayısal farklarla yapılır (`WeaponIdentityBox.ShowCompare`, eldeki silaha karşı).
- S34/S35 edinme ve fiyat kararlarına dokunulmadı. Üç yeni silah için fiyat uydurulmadı.

**Eksikler:**
- "Seçili" ile "kuşanılmış" ayrımı yalnız karşılaştırma etiketlerinde var; ayrı bir rozet eklenmedi.
- Sağ ayrıntı paneli ve sabit al düğmesi mevcut atölye düzenindedir; konseptle birebir karşılaştırma yapılmadı.

## 6. Demirci: Döv / Uyandır / Yemin

Durum: Tamam; oyun içinde denenmedi.
- **Önizleme ve değerler:** gerçek silah önizlemesi (kırık hat çizimi). Başlıkta mevcut ve hedef seviye yazar ("Seviye +L → hedef +T / +tavan").
- **Şans ve kaynaklar:** gerçek başarı şansı (taban % ile taş %), taş seçici, kaynak, bedel ve tavan gösterilir.
- **Başarısızlık sonucu:** +9 seviye kaybı ve nadirlik tabanı kuralı başarısızlık metninde yazar (`FailureText`).
- **Önizlemeler hiçbir şey tüketmez:** yalnız deneme hesaplanır; tüketim `Strike()` içindeki gerçek işlemdedir.
- **Sonuç animasyonu:** başarı ve başarısızlık farklıdır ve gerçek `result.succeeded` değerine bağlıdır.
  - Başarıda Rezonans kırılması (Olay seviyesi) oynar.
  - Başarısızlıkta Kristal Kırılma (Etkileşim seviyesi) oynar.
  - Mevcut kayma animasyonu da korunur.
- **Yemin durumları:** etkin (altın), aday (mor, seçilebilir) ve kilitli (Efsanevi altında; görünür ama seçilemez). P10 ikonları, yoksa baş harf gösterilir.

## 7. Envanter (İstatistik paneli → "Envanter")

Durum: Kısmi. Açılış tuşu ve modal davranışı değişmedi; üç sekmesi var.
- **Silahlar:** sahibi olunan silah rafı, kuşanılan ile aday hayalet, radar ve sayısal farklar (`WeaponIdentityBox`), kuşanma düğmesi. Elde kılıç ve aday hayalet önizlemesi vardır.
- **Heybe:**
  - P5 ikonlu satırlar; gerçek kategori, kullanım yeri ve adet; sınırsız kapasite;
  - arama Türkçe harf katlamalıdır (I/ı/İ/i, ş, ğ, ü, ö, ç);
  - sıralama: Kategori, Ad, Adet, Nadirlik (`InventoryListRules`, harness'te denetleniyor);
  - ayrıntı panelinde büyük ikon, nadirlik, adet, tüccar fiyatı ve açıklama.
- **İstatistikler:** eski beden haritası yerine tablo.
  - Savaş değerleri: Can, Tempo, altın, çarpan, hasar, menzil ve aralık; aday farkları da gösterilir.
  - Savaş kimliği: form, silah, yemin, silah yeteneği ve açık Ölçü kalıbı sayısı.
  - Altı Mühür seviyesi.

**Eksik:** "canlı Edge" önizlemesi, yani kahramanın 3D modelinin panelde çizilmesi, yapılmadı. Silahlar sekmesi mevcut prosedürel figürü ve kılıç boyu çizimini kullanıyor. Bunun için bir RenderTexture kahraman sahnesi gerekir; ayrı bir iş olarak bekliyor.

## 8. Varlıklar

Ayrıntı: `ui-03-varlik-eslemeleri.md`.
- Hazır gelen 87 ikon SHA-256 doğrulamasıyla `Resources/UI/Icons/` altına alındı: P5 24, P7 6, P8 11, P10 40, P12 6.
- Her ikonun `.meta` dosyası, içe aktarma sözleşmesine göre Sprite Single, mip yok, Clamp ayarlarıyla yazıldı. `UIKitTextureImport` artık bu klasörü de kapsıyor.
- P19 çentik alternatifi aktarılmadı; özgün dosya duruyor, karar kullanıcıda.
- Yeni ücretli üretim yapılmadı.

## 9. Testler (toplam ~6 dk)

| Kontrol | Sonuç |
|---|---|
| `bash Tools/compile-check.sh` (iki derleme birimi) | 0 hata (son hâl) |
| `bash Tools/UIHarness/run.sh` | 113 geçti / 0 kaldı (UI-03 için 24 yeni denetim) |
| İzole Unity, tek galeri yakalaması (`UIGalleryMenu.CaptureGalleryBatch`) | 12 PNG temiz, Cinzel statik; Ayarlar, Kontroller ve Duraklatma sayfaları dahil |

**Yakalamadan sonra yapılan ve yakalanmayan değişiklikler:**
- Kontroller önizlemesinde fare simgesi çerçeveye sığdırıldı (tuş birimi 26'dan 22'ye indi).
- Galeri gezinme çubuğu 11 sayfaya çıkarıldı.
- İkonlar ve Vurgu ikonu eklendi.
- Yemin durumları eklendi.
- Envanter sekmeleri eklendi.

Bunlar yalnız derlemeyle doğrulandı.

**Çalıştırılmayanlar:**
- Play Mode
- tam harness'ler (Overhaul, Omurga)
- uzun oynanış testi
- performans
- build

Dükkân, Demirci, Envanter, Perk Ağacı ve savaş HUD'u galeriye bağlı olmadığından görsel olarak yakalanmadı.

## 10. Kabul ortamı ve elle kabul listesi

**Güvenli ortam:** `TempoBlade/UI/Bileşen Galerisi` menüsü.
- Yeni sahne açar ve kaydetmez.
- Sayfa 9 Ayarlar/Görüntü, sayfa 0 Kontroller, "-" tuşu Hub duraklatma.
- Önizlemeler gerçek ayar değerlerini okur ama yazmaz.
- R tuşu azaltılmış hareketi açıp kapatır.

Oyun ekranları için Hub'da Play gerekir. Gerçek kaydı korumak için önce `Documents/TempoBlade/save.json` dosyasının kopyasını alın; test bu kaydı değiştirebilir.

**Elle bakılacaklar:**
1. Ayarlar: dört sekme; azaltılmış hareket açıkken menü geçişleri anında olmalı; kontrolleri yeniden atama.
2. Hub ve koşuda Esc: duraklatma kartı; Ana Menü onayı.
3. Savaş HUD'u:
   - Nabız halkalarında P8 ikonlarının okunurluğu;
   - Ölçü kartlarında P7 ikonları;
   - Es nabzı ve Vurgu parlaması;
   - silah yeteneği bekleme süresi;
   - yoldaş kartı;
   - Mühür seviye atlama mesajı;
   - 5:4'te boss barı.
4. Altı Mühür: P12 taş kartları. Plan kipinde (P tuşu) birkaç perk planla, Z ile geri al, O ile onayla. Onay penceresi açıkken başka bir yoldan puan harca: plan "değişti" demeli ve hiçbir şey harcamamalı.
5. Dükkân: P5 ikonları; alım sonrası bakiye; altın yetmezken uyarı.
6. Demirci:
   - başarı ve başarısızlık geri bildiriminin farkı;
   - +9 seviye kaybı metni;
   - Efsanevi altı silahta kilitli yeminler;
   - etkin ve aday yemin.
7. Envanter: üç sekme; Heybe araması ("işık", "IŞIK"); sıralama; ayrıntı paneli; İstatistikler tablosu.
8. Hikâye ve form seçimi: aynı seçeneğe çift tıklamak onay saymamalı.

## 11. Bilinçli olarak yapılmayanlar

- Savaş duraklatmasının armağan ve Olgunluk bölümleri: UI-04.
- Uyarı ve öğretici mesaj kaynakları: UI-04/05.
- Envanterde canlı 3D Edge önizlemesi.
- P6 silah ikonları ve P19 çentik değişimi.
- Demirci taş satırına P5 ikonu.
- Oyun mekaniği, ekonomi ve denge değişmedi. Tek mekanik ek, onaylanmış S10 toplu plan onayıdır.
- Eski ekranlar karşılıkları hazır olmadan kaldırılmadı. Kaldırılanlar yalnız yerini yenisi alan HUD şeridi ve beden haritasıdır.
