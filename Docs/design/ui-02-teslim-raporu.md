# UI-02 teslim raporu: ortak UI altyapısı ve HUD pilotu

Tarih: 2026-12-14 · Dal: `feature/combat-v3` · Kararlar: [UI-K01…K14](ui-uretim-kararlari-2026-12-14.md) · Plan: [UI-01 §7](ui-uygulama-analizi-ve-yol-haritasi.md)

Bu paket mevcut uGUI + TMP yapısının üstüne ortak bir UI çekirdeği, altı paftalık bileşen ailesi, Can ve boss HUD pilotu ve Unity içinde açılabilen bir galeri ekler. Mevcut ekranlar taşınmadı (UI-03+); çalışan hiçbir UI kaldırılmadı. Oyun mekaniği, ekonomi, denge, kayıt ve nihai karakter/silah/çevre varlıkları değişmedi. Görsel kabul kullanıcınındır; galerideki süs ve dokular **yer tutucudur**.

## 1. Ne geldi

### Ortak mimari (`Scripts/UI/Kit/`)

| Parça | Görev |
|---|---|
| `UIKitRules.cs` (saf) | Token'lar (1920×1080, eşleşme 0.5, tip ölçeği, boşluk, süreler), `TurkishCase` (i→İ, ı→I), `TweenGeneration`, `CommitGuard` (iki aşamalı karar), `FractureBudget`, `TooltipGate`, `TermLinkRules`, `ToastQueue` |
| `TempoUITheme` (genişletildi) | Semantik renkler (altın, fildişi, obsidyen, kan, uyarı, devre dışı, form enerjileri); `FontRole.Title/Text`; başlık fontu adayı seçimi; Türkçe karakter setiyle dinamik TMP atlası |
| `TempoCanvasFactory` | Tek tuval kurulumu (ölçekleyici, raycaster, Input System EventSystem, tema dışlama), yerleşim yardımcıları |
| `UILayers` (`Hud/HudCoreRules.cs`) | Sıralama katmanları tablosu (HUD 15 … Modal 400, Toast 450, Tooltip 480, Geçiş 999) |
| `TempoScreen` | Ekran yaşam döngüsü: `ModalUIManager`, `EscapeRouter` (Kapat/Engelle/Yok), `GamePause.Hold/Release`, seçim kaydet/geri yükle, güvenli kapanış (tween iptali, abonelik çözümü) |
| `UIScope` | Olay aboneliği ve temizlik tek yerde; kapanışta ters sırayla çözülür |
| `UITween` | Sahip+kanal başına nesil: yeni istek eskisini iptal eder, tamamlanma callback'i bir kez ve yalnız güncel nesilde çalışır; ölçeksiz zaman; `_TempoUITime` shader zamanı |
| `EscapeRouter.PushBlocking` | Esc'yi tüketen ama kapatmayan katman (hikâye kararı) |
| `TempoSelectableVisual` | Normal, Hover, Klavye odağı, Seçili, Basılı, Devre dışı, Kilitli; hover ve odak ayrı görünür; kilit simge + metinle |
| `TooltipService` | Tek tooltip, 300 ms, fare ve odak aynı yol, zincir yok, savaşta yalnız duraklatmada; `TempoTermLinks` TMP `<link="term:…">` → TempoPedia Mekanikler (keşfedilmemiş terim spoiler vermez) |
| `TempoModal` | Standart, Kritik (varsayılan odak Vazgeç), Maliyet, Engel, Hikâye kararı (aday → ayrı onay, Esc tüketilir, callback tek sefer) |
| `TempoWidgets` | Düğme, sekme grubu, kart + rozet, ikon yer tutucusu, segment/elmas/halka/çizgi ilerleme, bildirim |
| `UIFractureDirector` | Kırılma seviyeleri I–IV, aile, eğri (başlangıç/gelişme/zirve/sönüm), aynı anda en fazla 3, savaşta tavan II, azaltılmış hareket, ayar = Astral Efekt Yoğunluğu (`TempoSettings.NeonEffects`, anahtar korunur) |
| `TempoFrame` + `TempoBlade/UI/Frame` shader | SDF iskelet (kesik köşe, kenar, iç çizgi, gradyan, ışıma, enerji akışı, odak çizgisi, kırılma, displacement, kromatik kenar, soldurma) + Astra süs/doku yuvaları; `UseNineSliceFallback` tek anahtarla 9-slice |
| `UIArtSlots` / `UIPlaceholderArt` / `UIGlyphs` | Astra yuvaları (sözleşmedeki adlar), belirgin yer tutucular, mikro ikonlar |

Gamepad: bütün bileşenler `Selectable` + `EventSystem` gezinmesiyle çalışır, odak durumu ayrı çizilir, ilk odak ve geri dönüş seçimi `TempoScreen`'de; tam gamepad desteği (UI-K14) yapılmadı.

### HUD çekirdeği (`Scripts/UI/Hud/`)

- **Can ayrı bileşen** (`HeartHealthView`): kalp madalyonu + bar, tek HP havuzu (`PlayerCombat.OnHealthChanged`), Karma siyah/kızıl çift kalp, İnsan siyah, İblis kızıl (`HeroFormState.OnFormChanged`, değişimde kristal kırılması), hasar izi, iyileşme/hasar parlaması, düşük canda nabız.
- **Kılıç Tempo göstergesi korundu** (`TempoBladeMeterUI`): sprite, dolum, kademe, form davranışı değişmedi. Eklenenler yalnız ek API: ölçek, eski can şeridini gizleme (sprite silinmez), parlamayı kalbe yönlendirme, P19 katman girişi (`ITempoMeterLayer`, `TempoMeterState`), eski katmanları gizleme anahtarı, galeri önizlemesi.
- **İki gerçek ölçek** (UI-K02): A · Denge (Tempo 0.60, kalp 58 px ≈ madalyonun %78'i), B · Can önde (Tempo 0.52, kalp 80 px). Seçim: `TempoBlade/UI/HUD Ölçeği` (yalnız EditorPrefs; build A).
- **Boss barı** (`BossHealthBar`): gerçek `EnemyBoss` canı, faz elmasları (`PhaseIndex/PhaseCount`), `OnPhaseBegan` ile faz geçişi duyurusu ve olay kırılması; normal savaşta, giriş senaryosunda ve boss ölünce görünmez.
- Kurulum `HudCoreInstaller` ile çalışma anında; sahne, prefab ve kayıt değişmez.

### Galeri

`TempoBlade/UI/Bileşen Galerisi`: değişmiş sahneleri kaydetmeyi sorar, kayıtsız geçici sahne açar ve Play'e girer. Üretim sahnelerine, prefab'lara ve oyun kaydına yazmaz. Tuşlar: `1–7` sayfa, `F` başlık fontu adayı, `N` 9-slice karşılaştırması, `R` azaltılmış hareket. Sayfalar: Paneller (6 aile, 3 ton, shader ↔ 9-slice, font adayları), Düğmeler (5 tür × 7 durum, sekme, kart, canlı odak/kilit + tooltip), Bilgi (terim bağlantısı, açık/kapalı terim, 6 bildirim, 4 ilerleme), Modal (5 tür + canlı kritik onay), Kırılma (I–IV, 6 aile, eğri), HUD (A/B ölçek, 3 form, düşük can, boss barı, normal savaşta bar yok, faz elmasları), Oranlar (16:9, 21:9, 16:10, 5:4).

Görüntüler `Docs/design/ui-02-galeri/` (izole kopyada batchmode yakalama: `UIGalleryMenu.CaptureGalleryBatch`). Karşılaştırmalar: `karsilastirma-shader-9slice.jpg`, `karsilastirma-baslik-fontu.jpg`, `karsilastirma-can-tempo-olcek.jpg`. Konsept ↔ uygulama yan yana görüntüleri konsept içerdiği için yerel `Docs/UIReferences/karsilastirma/` altındadır (git dışı, UI-K12).

### Belgeler

- [Varlık sözleşmesi](ui-asset-sozlesmesi.md) (P1–P4, P19, içe aktarma, 9-slice, kabul durumları)
- [Font lisansları](ui-font-lisanslari.md) (Cinzel, Grenze Gotisch, Inter; OFL 1.1, Türkçe glif denetimi)
- Art Bible §11'e UI-K01/K03/K13 güncellemesi
- `.gitignore`: `Docs/UIReferences/`

## 2. Eksik Astra varlıkları (hepsi şu an yer tutucu)

| Pafta | Yuvalar | Adet |
|---|---|---|
| P1 Süs kiti | köşe ×4 ton, tepe ×3, elmas ×3, yıldız, kristal, ayraç | 13 |
| P2 Dokular | obsidyen, metal, taş, parşömen, kırılma maskesi | 5 |
| P3 Kalp | HUD ×3, büyük ×3, mühür ve uyku kaplaması | 8 |
| P4 Can barı | yuva ×3, gövde ×3 (9-slice), uç ×3, damar dolgusu | 10 |
| P13 Mikro ikon (isteğe bağlı) | kilit, onay, çarpı, uyarı, oklar, elmas, halka, bilgi | 9 |
| P19 Tempo kılıcı premium adayları | onaya bağlı; mevcut varlıklar korunur | aday |
| P5 9-slice çerçeve | yalnız shader iskeleti reddedilirse | 6 stil |

Paralel görsel pilot (yerel, git dışı): `Docs/UIReferences/Production/Pilot_P1-P4/` (Katalog.html). Pilotun 16 dosyası yuva adlarıyla eşleşiyor; onaydan sonra `Resources/UI/Kit/` altına kopyalanınca galeri ve HUD yer tutucu yerine onları gösterir. Adaylar bu pakette Unity'ye alınmadı.

## 3. Doğrulama

| Kontrol | Sonuç | Süre |
|---|---|---|
| `bash Tools/compile-check.sh` (Assembly-CSharp + Editor) | 0 hata / 0 hata | ~1 dk |
| `bash Tools/UIHarness/run.sh` (yeni, yalnız UI-02 saf kuralları) | 67 geçti, 0 kaldı | ~2 sn |
| İzole Unity batchmode galeri yakalaması (iki tur) | derleme, shader ve istisna hatası yok; 10 görüntü | ~5 dk/tur |

Yakalama ilk turda bir hata gösterdi ve düzeltildi: oyun dışı kurulan çerçeveler ölçü yenilemesine kayıtlı değildi; sprite'sız `Filled` dolum şeritleri `fillAmount`'u yok sayıyordu (Can/boss barının boş kısmı dolu görünüyordu). Kırılma çatlakları ~50 px kenar bandıyla sınırlandı (metin ve içerik temiz kalır).

**Çalıştırılmadı (kullanıcı kısıtı):** tam Omurga/Overhaul harness, uzun Play Mode, performans, soak, tam build.

## 4. Açık manuel kabuller

1. **Shader iskeleti mi 9-slice mi** (UI-K13): galeri `N` ve `karsilastirma-shader-9slice.jpg`.
2. **Başlık fontu**: Cinzel / Grenze Gotisch (`F`). Seçilmeyen aday sonra kaldırılır.
3. **Can–Tempo ölçeği**: A / B (`TempoBlade/UI/HUD Ölçeği`, ardından gerçek bir koşu).
4. **Play'de canlı HUD**: hasar/iyileşme, form değişiminde kalp, düşük can nabzı, boss girişinde barın gecikmeli gelişi, faz geçişi, boss ölümünde kaybolma, normal odalarda bar yok.
5. **Klavye gezinmesi**: galeride Tab/ok ile odak, kritik modalde varsayılan Vazgeç, hikâye kararında çift tıkın onayı atlayamaması, Esc davranışı.
6. **Kırılma yoğunluğu**: Ayarlar'daki efekt yoğunluğu ile galeride I–IV; azaltılmış hareket (`R`).
7. Astra P1–P4 ilk paftaları gelince sözleşmeye göre yerleştirip aynı galeride karşılaştırma.

## 5. Bilinçli olarak yapılmayanlar

- UI-03 ve sonraki ekran paketleri başlamadı; mevcut ekranlar eski bileşenlerle çalışmaya devam eder. `ResponsiveSplitLayout`, `ButtonJuice` ve kopya `EnsureEventSystem` blokları karşılıkları ekranlara taşınırken (UI-03) kaldırılacak.
- Ayar etiketinin "Astral Efekt Yoğunluğu" olarak değişmesi (UI-K10) Ayarlar ekranı paketine bırakıldı; veri anahtarı zaten korunuyor.
- Statik SDF font varlıkları üretilmedi; dinamik atlas Türkçe setle önceden dolduruluyor. Font seçiminden sonra statik varlık önerilir.
- Kılıç sayacının görselleri değişmedi (P19 onayı bekleniyor).
