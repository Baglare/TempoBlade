# UI-02B teslim raporu: premium görsel entegrasyon ve cila

Tarih: 2026-12-14 · Dal: `feature/combat-v3` (main'e merge yok) · Kararlar: [G01–G08](ui-gorsel-kabul-kararlari-2026-12-14.md) · Sözleşme: [ui-asset-sozlesmesi.md](ui-asset-sozlesmesi.md) · Önceki: [UI-02 raporu](ui-02-teslim-raporu.md)

Astra'nın P1–P4 ve P19 teslimi oyuna girdi, tasarım sistemi G01–G08 yönünde cilalandı, Tempo HUD'u forma bağlı yeni görünüme geçti. Oyun mekaniği, ekonomi, denge, kayıt, Tempo eşikleri ve boss kuralları değişmedi. Yeni görsel üretilmedi, ücretli API kullanılmadı. **Görsel kabul kullanıcınındır; bu rapordaki galeri görüntüleri otomatik kabul değildir.** UI-03'e başlanmadı.

## 1. Entegre edilen varlıklar

Kaynak: yerel `Docs/UIReferences/Production/Pilot_P1-P4/TempoBlade-UI-P1-P4-P19.zip` (git dışı, silinmedi). 65 dosyanın SHA-256 değeri `Entegrasyon.json` ile tek tek eşleşti. Import ayarları her dosyanın `.meta`'sında sözleşme §5'e göre; yeni dosyalar için `UIKitTextureImport` aynı ayarları kendisi uygular.

| Grup | Yer | Dosyalar | Bağlandığı yer |
|---|---|---|---|
| P1 süs (13) | `Resources/UI/Kit/` | `ui_p1_corner_violet/silver/gold/crimson`, `ui_p1_crest_violet/gold/crimson`, `ui_p1_diamond_gold/violet/crimson`, `ui_p1_star_gold`, `ui_p1_crystal_violet`, `ui_p1_divider_gold` (9-slice 96/0/96/0) | `TempoFrame` köşe/tepe/alt elmas, kart ve düğme seçim elmasları, boss faz elmasları, ayraç |
| P1 kompakt köşe (4) | `Resources/UI/Kit/` | `ui_p1_corner_<violet/silver/gold/crimson>_compact` | `FrameStyle.Compact`; ton → köşe (Default altın, Karma mor, İnsan gümüş, İblis kızıl) |
| P2 doku (5) | `Resources/UI/Kit/` | `ui_p2_obsidian`, `ui_p2_metal`, `ui_p2_stone`, `ui_p2_parchment`, `ui_p2_fracture_mask` (doğrusal) | Shader `_DetailTex` gövde dokusu; `_MetalTex` kenar metali; `_CrackTex` çatlak maskesi |
| P3 kalp (8) | `Resources/UI/Kit/` | `ui_p3_heart_<karma/human/demon>_hud` ve `_large`, `ui_p3_heart_sealed_overlay`, `ui_p3_heart_sleep_overlay` | `HeartHealthView` madalyonu ve Mühür/Uyku kaplaması; `_large` UI-03+ (Nabız Odası) için hazır |
| P4 Can barı (10) | `Resources/UI/Kit/` | `ui_p4_bar_socket/body/cap_<form>` (body 9-slice 48/0/48/0), `ui_p4_bar_fill_veins` (Read/Write) | Forma göre yuva, gövde, uç; damar dokusu kızıl ton haritasıyla dolgu |
| Boss süsü (1) | `Resources/UI/Kit/` | `boss_ornament` (1680×240) | `BossHealthBar` çerçevesi, dolum kanalı (43, 47, 754×14) |
| P19 Tempo (24) | `Resources/UI/TempoMeterV2/` | ortak `tempo_base`, `tempo_fill_blue`, `tempo_veins`, `tempo_energy`, `tempo_corona_mask`, `tempo_eclipse_mask`, `tempo_point`, `tempo_light_mask`, `tempo_notch`, `tempo_overflow_mask`, `tempo_overflow_frame`, `tempo_stump` (B) ve yöne özel `tempo_<a|b|c>_frame/wing/crest/inlay` | `TempoMeterV2Layer` |

Toplam: P1–P4 standart 36 (13 + 5 + 8 + 10) + kompakt 4 + boss süsü 1 = 41 dosya `Kit/`, 24 dosya `TempoMeterV2/`. Bütün yer tutucular devreden çıktı (`UIArtSlots.IsPlaceholder` false). Eski `Resources/UI/TempoMeter/` 17 sprite'ına dokunulmadı.

## 2. Görsel iyileştirmeler

**Tasarım sistemi (G01–G04)**
- Başlık Cinzel, gövde Inter (G01). Grenze Gotisch ve lisans dosyası kaldırıldı; aday seçimi ve galeri `F` tuşu gitti. Cinzel için statik TMP varlığı üretildi: `Resources/Fonts/SDF/Cinzel SDF.asset` (1024² atlas, 128 glif). Türkçe büyük ve küçük harflerin tümü atlasta. Eksik tek karakter `₺`, çünkü Cinzel'de yok. Lisans kaydı: [ui-font-lisanslari.md](ui-font-lisanslari.md).
- HUD ölçeği varsayılan A · Denge (G02). B yalnız galeride karşılaştırma için duruyor.
- Hibrit shader korundu (G04).
  - **Işıma:** normal çerçeve ışıması yaklaşık %50 kısıldı: Ana 0.4, Alt 0.05, Kompakt 0.15, Düğme 0.08. Başarı (0.9), Kritik (0.7) ve seçim güçlü kaldı.
  - **Malzeme:** kenar 3 px'e çıktı. Kenara `ui_p2_metal` dokusu ve eğim ışığı işlendi; metal ve gravür artık okunuyor. Ana panelin iç Voronoi iplikleri kaldırıldı, içerik zemini sakin.
  - **Çatlaklar:** Astra'nın kırılma maskesinden ince ve doğal çizgiler. Kenar bandında kalıyorlar, ışımaları 0.12'ye indi. Maske yoksa daha ince Voronoi yedeği çalışıyor.
  - **9-slice yedeği:** `UseNineSliceFallback` anahtarı ve galeri `N` tuşuyla duruyor.
- **Köşe süsü hatası düzeldi:** aynalanan köşeler yanlış pivot yüzünden çerçevenin dışına taşıyordu. Artık köşe süsü yerinde dönüyor; dört köşe çerçeveye oturuyor.

**P19 forma bağlı Tempo HUD (G05–G06)**
- **Formlar:** Karma = A Restorasyon (mor), İnsan = B Astral İhtişam (gümüş, fildişi), İblis = C Yaşayan Kılıç (kızıl). Kaynak `ITempoMeterLayer` / `TempoMeterState`; mekanik kod değişmedi.
- **Kademeler T0–T4:**
  - Corona tonu formdan gelir. Dolum parlaklığı ve damar yoğunluğu kademeyle artar.
  - İnsan: T0–T1 kırık boynuz, T2'de tepe, **T3'te gümüş kanat madalyondan açılır** (pilot; ease-out, 0.55→1 ölçek).
  - Karma: T2'de boynuz, T3'te kanat ve kakma. İblis: tepe hep var, T1'de kanat, T2'de damar kakması.
- **T4 Sessiz Tutulma:**
  - Madalyon kararır, kırık altın hale yavaşça döner, corona söner.
  - Taşkın ayrı katmanda kendi kırpma maskesiyle çizilir ve atar. Gerçek mavi dolum okunur kalır.
  - Rakam altın 3'tür; T4 ayrı bir rakam uydurmaz.
- **Taşlar ve çentikler:**
  - Kademe taşları gerçek TempoManager eşiklerinde (40/70/90). İnsan çerçevesinde pişmiş taş yuvaları `PiecewiseImage` ile bu eşiklere yeniden haritalanır.
  - 12 savunma çentiği bütçeyi gösterir; bütçe ≤ %25 olunca kızıla döner.
  - Alacak boşluğu ve ödeme parlaması eski katmandan görünür kalır, çünkü bunlar mekanik geri bildirimi.
- **Form değişimi:**
  - Her parça kendi saydamlığını 0.22 s'de sabit hızla değiştirir. Eski aile söner, yenisi belirir; katman kopyalanmaz, animasyon üst üste binmez. Corona form değişiminde bir kez parlar.
  - Azaltılmış harekette tüm geçişler anlık; enerji akışı ve hale dönüşü durur.
- **Eski görünüme dönüş:** editör menüsü `TempoBlade/UI/Tempo HUD/Eski (güvenli geri dönüş)` (EditorPrefs; build yeni görünümle çıkar). Galeride `L` tuşu aynı sayaçta eski ve yeni arasında geçer.

**Can ve boss HUD (G07–G08)**
- **Kalp:** üç form için Astra'nın kalbi, forma göre yuva, gövde ve uç. Tek HP havuzu korundu.
  - **İnsan kalbi koyu zeminde:** arkada #0C0A10 disk, önde gümüş yuva konturu. Galeride ayrışıyor; oyun içinde kontrol edilmeli.
- **Can barı:**
  - Dolgu Astra'nın gri damar dokusu, kızıl ton haritasıyla (#1F060F → #E66559).
  - Hasar izi açık kızıl. İyileşmede kısa fildişi parlama hedef değere kadar uzanır.
  - Düşük canda dolgu ve yuva kalp atışıyla kızıl atar.
- **Boss barı:**
  - Altın kanatlı `boss_ornament`, Astra'nın dolumu, koyu alt kanal.
  - Faz elmasları P1 sprite'ları: etkin kızıl ve büyük, geçilmiş altın, bekleyen soluk mor.
  - Gerçek boss HP, faz sayısı, `OnPhaseBegan` duyurusu ve görünürlük kuralları (`BossBarRules.Visible`) değişmedi.

## 3. Kısa test sonuçları

Toplam test süresi yaklaşık 7 dakika: derleme 2 dk, iki yakalama turu yaklaşık 4 dk, harness birkaç saniye.

| Kontrol | Sonuç |
|---|---|
| `bash Tools/compile-check.sh` (Assembly-CSharp + Editor) | **0 hata** |
| `bash Tools/UIHarness/run.sh` | **89/89 geçti**. 22'si yeni: P19 görünürlük tablosu, B çerçeve eşik haritası ve bozuk eşik yedeği, taş, çentik ve taşkın kuralları, rakam, geçiş hızı, kanat açılımı, Can ton haritası durakları |
| İzole Unity galeri yakalaması, tur 1 (`-tbCinzel` ile) | Derleme, shader ve istisna hatası yok. Cinzel statik varlığı üretildi. **Hata bulundu:** aynalanan köşe süsleri çerçeve dışına taşıyordu |
| Yakalama, tur 2 (düzeltme sonrası) | 9 sayfa, 40 sn, hata yok; köşeler yerinde |

**Çalıştırılmayan kontroller:**
- Play Mode'da gerçek oyuncu ve TempoManager ile canlı HUD.
- Galeri canlı tuşları; yakalama edit modunda donmuş zamanla yapıldı.
- Gerçek boss savaşı.
- 1440p/4K ve ultrawide oyun içi görünüm.
- Windows build. Yeni shader yok, `Keep_UIFrame` UI-02'den beri listede.
- Performans ölçümü.
- Gamepad.

## 4. Galeriye erişim

- Unity'de: **`TempoBlade/UI/Bileşen Galerisi`**. Kayıtsız geçici sahne açar ve Play'e geçer. Gerçek kayda, sahnelere ve prefab'lara yazmaz; form kayıttan okunmaz.
- Sayfalar `1–8`: Paneller (kompakt köşeler, tipografi), Düğmeler, Bilgi, Modal, Kırılma (yoğunluk I–IV), Can · Boss, Oranlar, **Tempo P19**. `N` 9-slice yedeği, `R` azaltılmış hareket.
- **6 Can · Boss canlı tuşları:** `D` hasar, `H` iyileşme (A bloğu), `P` boss faz geçişi, `B` boss hasarı.
- **8 Tempo:**
  - Üstte 3 form × T0–T4 tablosu (T1 alacak, T3 düşük bütçe ve %30 taşkın, T4 %70 taşkın).
  - Altta canlı sayaç tuşları: `Q`/`E` form geçişi, `↑`/`↓` kademe (T4 dahil), `←`/`→` Tempo, `T` taşkın, `A` alacak, `D`/`H` hasar/iyileşme, `L` eski↔yeni.
  - Sağda aynı veriyle eski ve yeni sayaç yan yana.
  - Kademe ve doluluk galeride bağımsız seçilir; oyunda kademeyi TempoManager belirler.
- Görüntüler: [`Docs/design/ui-02b-galeri/`](ui-02b-galeri/) (01-Paneller, 01-Paneller-9slice, 02–08).
- Tempo görünümü menüsü: `TempoBlade/UI/Tempo HUD/Yeni (P19 · forma bağlı)` ve `Eski (güvenli geri dönüş)`.
- Cinzel varlığını yeniden üretmek için: `TempoBlade/UI/Cinzel Statik TMP Üret` (onay ister).

## 5. Oyun içi manuel kabul listesi

Play'de Hub → Gameplay, HUD ölçeği A:

1. **Kademe akışı:** T0'dan T3'e Tempo doldur. Taşlar 40/70/90'da yanıyor mu? Dolum ve taşlar örtüşüyor mu?
2. **İnsan T3:** gümüş kanat madalyondan açılıyor mu? Göze batıyor mu, savaşı örtüyor mu?
3. **Form değişimi:** Karma → İnsan → İblis. Eski parçalar iz bırakmadan sönüyor mu? Hızlı art arda değişimde titreme veya üst üste binme var mı?
4. **Taşkın ve T4:** T4'te madalyon kararıyor, kırık hale dönüyor mu? Taşkın kutusu ayrı okunuyor mu? Mavi dolum hâlâ okunur mu?
5. **Savunma ve alacak:** çentikler parry/dash bütçesiyle doğru azalıyor mu, ≤%25'te kızıl mı? Alacak boşluğu ve ödeme parlaması görünüyor mu?
6. **Can:**
   - Hasarda iz ve flaş, iyileşmede parlama okunuyor mu? Düşük can nabzı rahatsız edici mi?
   - Üç formda kalp ve bar doğru mu? İnsan kalbi karanlık arenada seçiliyor mu?
7. **Boss:** süs ve faz elmasları okunuyor mu? Faz geçişinde duyuru bir kez mi çıkıyor? Normal savaşta bar gizli mi?
8. **Paneller:** duraklatma ve ayarlar ekranında ışıma yeterince sakin mi? Metal ve çatlak okunuyor mu?
9. **Astral Efekt Yoğunluğu 0** (Ayarlar): panel kırılmaları kıpırdamıyor mu? Azaltılmış hareketin Tempo davranışı yalnız galeride (`R`) denenebilir; oyunda henüz ayar anahtarı yok (bkz. §6).
10. **Eski görünüm yedeği:** `Eski (güvenli geri dönüş)` menüsüyle eski 17 sprite'lık kılıç sorunsuz dönüyor mu?

## 6. Bilinen sınırlar ve kalanlar

- A ve C çerçevelerinde taş yuvası pişmiş değil; taşlar ayrı sprite olarak gerçek eşiğe konuyor. B'nin parçalı yeniden haritalaması pişmiş yuvalar arasındaki süslemeyi hafifçe esnetir. Gözle kontrol edilmeli.
- Kilitli kart satırında kilit simgesi ikon yer tutucusunun (baş harf) üstüne biniyor. Bu UI-02'den kalma; ikonlar UI-03+ işi.
- `UIFractureDirector.ReducedMotion` henüz bir oyun ayarına bağlı değil (UI-02'den beri yalnız galeri anahtarı). Ayar ekranına eklemek ayar ve kayıt değişikliği olduğu için bu göreve alınmadı; oyunda Tempo geçişleri her zaman 0.22 s.
- Mevcut ekranlar (menü, duraklatma, ayarlar, TempoPedia) yeni kite taşınmadı. Bu UI-03 kapsamında ve kullanıcının açık yetkisini bekliyor.
- `ui_p3_heart_*_large` ve `ui_p1_crystal_violet` varlıkları yerinde ama yalnız galeride kullanılıyor; oyundaki asıl yerleri UI-03'te.

## 7. Değişen dosyalar

- **Yeni kod:**
  - `UI/Hud/TempoMeterV2Layer.cs`, `UI/Hud/TempoMeterV2Rules.cs` (saf)
  - `UI/Kit/PiecewiseImage.cs`
  - `Editor/UI/UIKitTextureImport.cs`, `Editor/UI/CinzelFontAssetBuilder.cs`
- **Değişen kod:**
  - `TempoBladeMeterUI` (yalnız ek önizleme ve eşik alanları), `TempoMeterLayers`
  - `HeartHealthView`, `BossHealthBar`, `HudCoreInstaller`, `HudCoreRules`
  - `TempoFrame`, `TempoUIFrame.shader`, `UIArtSlots`, `UIGlyphs`, `TempoUITheme`
  - `UIComponentGallery`, `UIGalleryMenu`
  - `Tools/UIHarness`
- **Varlıklar:** `Resources/UI/Kit/` (41), `Resources/UI/TempoMeterV2/` (24), `Resources/Fonts/SDF/Cinzel SDF.asset`. Grenze dosyaları silindi.
- **Belgeler:** bu rapor, `ui-asset-sozlesmesi.md`, `ui-font-lisanslari.md`, `ui-02b-galeri/`.
