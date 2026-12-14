# UI varlık sözleşmesi (UI-02 · P1–P4 ve P19)

Tarih: 2026-12-14 · Dal: `feature/combat-v3` · Kararlar: UI-K01, UI-K02, UI-K13 ([kararlar](ui-uretim-kararlari-2026-12-14.md)), üretim listesi [UI-01 §4.3](ui-uygulama-analizi-ve-yol-haritasi.md).

Bu belge Astra'nın ürettiği UI görsellerinin oyuna **kod değişikliği olmadan** girebilmesi için teknik sözleşmedir. Görsel üretim Astra'nındır; bu belge yalnız dosya biçimini, yerini ve Unity ayarlarını tanımlar. Görsel kabul kullanıcıya aittir.

## 1. Hibrit model: shader ne yapar, Astra ne verir

| Katman | Kim | Ne |
|---|---|---|
| Geometri ve iskelet | Kod (`TempoBlade/UI/Frame` shader'ı) | Kesik köşeli çerçeve, kenar kalınlığı, iç çizgi, dolgu gradyanı, dış ışıma, enerji akışı, odak çizgisi, astral kırılma, displacement, kromatik kenar, devre dışı soldurma |
| Ressamca süs | Astra (P1) | Köşe filigranı, kanatlı tepe, elmas uçlar, yıldız, kristal, ayraç |
| Malzeme dokusu | Astra (P2) | Obsidyen, dövme metal, taş, parşömen, kırılma maskesi (shader `_DetailTex` olarak çarpar) |
| Kalp ve Can barı | Astra (P3, P4) | Kalp siluetleri ve bar parçaları; atım ışığı ve doluluk kodla |
| Tempo kılıcı premium katmanları | Astra (P19, aday) | Yeni sprite/materyal/damar/enerji katmanları; onaya kadar mevcut kılıç değişmez |

Shader iskeleti görsel kabulde steril bulunursa `TempoFrame.UseNineSliceFallback` tek anahtarıyla bütün çerçeveler 9-slice yoluna geçer (galeri `N` tuşu). Bu durumda Astra'dan ek olarak §6'daki 9-slice çerçeve paftası istenir.

## 2. Klasörler ve ad kuralı

| Aşama | Yer | Not |
|---|---|---|
| Aday (onaysız) | `ArtSource/UI/<Pxx>/adaylar/<slot>__v<NN>.png` | `Assets` dışında; Unity görmez, oyuna girmez. 2026-12-14 ilk pilot paketi yerel ve git dışı `Docs/UIReferences/Production/Pilot_P1-P4/` altındadır |
| Kaynak (katmanlı, isteğe bağlı) | `ArtSource/UI/<Pxx>/kaynak/` | PSD/KRA vb. |
| Onaylı oyun varlığı | `Assets/_Project/Resources/UI/Kit/<slot>.png` | Dosya adı = yuva adı; uzantı `.png` |
| P19 onaylı Tempo katmanları | `Assets/_Project/Resources/UI/TempoMeterV2/<katman>.png` | Mevcut `Resources/UI/TempoMeter/` **dokunulmaz** |

Ad kuralı: `ui_p<pafta>_<parça>[_<ton|form>][_<boyut|durum>]`, küçük harf, ASCII, alt çizgi. Yuva adları kodda sabittir (`Scripts/UI/Kit/UIArtSlots.cs`); listede olmayan dosya kullanılmaz. Onaylı dosya yerine konduğunda yer tutucu kendiliğinden devreden çıkar (`UIArtSlots.IsPlaceholder` false olur).

## 3. Ortak teknik kurallar

- **Çözünürlük:** tasarım birimi 1920×1080 (CanvasScaler, eşleşme 0.5). Kaynak, ekrandaki en büyük boyutun **2 katı** çizilir (1440p ve 4K'da yumuşamaz). Kenar uzunlukları 4'ün katı.
- **Alfa:** düz (straight, ön çarpımsız) alfa, PNG-32 sRGB. Parçanın çevresinde en az **8 px tam şeffaf** pay (mip ve bilinear taşmasını önler). Yarı saydam hale/ışıma çizilmez: ışımayı shader verir. Gölge pişirilmez.
- **Renk:** P1 ve P4 parçaları iki biçimde kabul edilir: (a) renkli son hâl (ton başına ayrı dosya, §4'teki listeler), (b) **gri tonlu tint sürümü** (`_tint` son eki; kod rengi çarpar). Önerilen: süsler renkli, dokular gri.
- **Pivot:** merkez (0.5, 0.5). Köşe parçaları sol üst köşe yönelimiyle çizilir; diğer üç köşe kodda aynalanır.
- **Çizgi kalınlığı:** 1080p'de en ince çizgi 2 px (kaynakta 4 px). Daha incesi titrer.
- **Metin yok:** görselin içine yazı, rakam ya da harf konmaz (Türkçe metin ve yerelleştirme TMP'dedir).
- **Palet:** Art Bible §6 ve `TempoUITheme` semantik renkleri: altın `#C9A24A/#F0CF7A`, fildişi `#EDE6D6`, mor `#8B5CF6/#A78BFA`, camgöbeği `#22D3EE`, kan `#9E1B24/#E23A3A`, obsidyen `#0D0B11`. Parlak kırmızı yalnız kritik/İblis.

## 4. Paftalar

### P1 Süs kiti (`ui_p1_*`)

| Yuva | Ekranda (1080p) | Kaynak | Not |
|---|---|---|---|
| `ui_p1_corner_violet` · `_silver` · `_gold` · `_crimson` | 34×34 (Kompakt 22×22) | 128×128 | Sol üst köşe yönelimi; dikenli mor = Ana, gümüş = Alt, ince altın = Başarı/Anlatı, kırmızı = Kritik |
| `ui_p1_crest_violet` · `_gold` · `_crimson` | 76×38 (Ana/Kritik), 44×22 (diğer) | 256×128 | Kanatlı tepe, üst kenar ortası; en/boy 2:1, alt kenarı çerçeve çizgisine oturur |
| `ui_p1_diamond_gold` · `_violet` · `_crimson` | 14×14 | 64×64 | Seçili kart/düğme yan elmasları, faz elmasları |
| `ui_p1_star_gold` | 54×54 | 128×128 | Anlatı yıldızı, rezonans merkezi |
| `ui_p1_crystal_violet` | 40×64 | 96×144 | Astral kristal süsü |
| `ui_p1_divider_gold` | 600×16 (uzar) | 1024×32 | **9-slice:** sol 96, sağ 96 px sabit, orta uzar |

### P2 Dokular (`ui_p2_*`)

| Yuva | Kaynak | Not |
|---|---|---|
| `ui_p2_obsidian` | 1024×1024 | Ana panel gövdesi; gri tonlu, **dikişsiz döşenir** |
| `ui_p2_metal` | 512×512 | Düğme, bar gövdesi |
| `ui_p2_stone` | 1024×1024 | Alt panel |
| `ui_p2_parchment` | 1024×1024 | Anlatı paneli, TempoPedia |
| `ui_p2_fracture_mask` | 1024×1024 | Siyah zemin, beyaz çatlak; shader çatlak maskesi olarak okur |

Doku ortalaması %50 gri civarında olmalı (shader detay gücü 0.15–0.35 arası çarpar); kontrastı yüksek doku yazıyı bozar.

### P3 Kalp ailesi (`ui_p3_*`)

| Yuva | Kaynak | Not |
|---|---|---|
| `ui_p3_heart_karma_hud` · `_human_hud` · `_demon_hud` | 256×256 | HUD madalyonu (ekranda 58 px A, 80 px B). Karma = sol siyah / sağ kızıl çift kalp; İnsan = siyah, gümüş kontur; İblis = kızıl, damarlı |
| `ui_p3_heart_karma_large` · `_human_large` · `_demon_large` | 1024×1024 | Nabız Odası ve anlatı (UI-03+) |
| `ui_p3_heart_sealed_overlay` | 1024×1024 | Mühür zinciri kaplaması (kalbin üstüne, aynı tuval) |
| `ui_p3_heart_sleep_overlay` | 1024×1024 | Uyku hâli kaplaması |

Kalp tuvalin %80'ini kaplar, merkezde durur. Atım ışığı, düşük can kırmızı nabzı ve form değişimi patlaması kodladır; kalbe ışıma çizilmez.

### P4 Can barı (`ui_p4_*`)

| Yuva | Ekranda | Kaynak | Not |
|---|---|---|---|
| `ui_p4_bar_socket_<form>` | madalyon arkası | 256×256 | Kalbin oturduğu yuva |
| `ui_p4_bar_body_<form>` | 300×14 (A) · 360×18 (B), uzar | 1024×64 | **9-slice:** sol 48, sağ 48 px sabit |
| `ui_p4_bar_cap_<form>` | 24×24 | 64×64 | Sağ uç |
| `ui_p4_bar_fill_veins` | dolgu içi | 1024×32 | Gri tonlu damar deseni, yatay döşenir |

`<form>`: `karma`, `human`, `demon`. Dolgu rengi, hasar izi ve flaş kodladır.

### P19 Tempo kılıcı premium adayları (onaya bağlı)

Mevcut kılıç göstergesinin ana fikri, mekanikleri, mavi dolumu, kademe noktaları ve form kimliği korunur; görselleri nihai sayılmaz. Astra **aday** hazırlar; kullanıcı onaylamadan mevcut `Resources/UI/TempoMeter/*` dosyaları değiştirilmez ya da silinmez.

- Tuval: mevcut sayaçla **aynı** 1360×440 (tasarım 680×220, 2×). Katmanlar üst üste hizalı tam tuval PNG'lerdir; sayaçtaki bölge koordinatları değişmez (dolum şeridi tasarımda x 212, genişlik 410).
- Aday adı: `ArtSource/UI/P19/adaylar/tempo_<katman>__v<NN>.png`. Katman önerileri: `base`, `guard`, `medal_ring`, `veins`, `energy` (döngüsel akış maskesi), `fill_<form>_t<kademe>` (820×84).
- Onay sonrası yer: `Resources/UI/TempoMeterV2/`. Kod girişi hazırdır: `ITempoMeterLayer` (`Scripts/UI/Hud/TempoMeterLayers.cs`) katmanı sayaca `RegisterLayer` ile ekler, her kare `TempoMeterState` (dolum, hedef, alacak, bütçe, taşkın, kademe, etkin kademe, form, zaman) alır. Eski katmanlar `LegacyLayersVisible` ile gizlenebilir; silinmez. Yeni materyal gerekiyorsa shader adı `TempoBuild.ShaderKeeps`'e eklenir.
- Tempo kademe eşikleri ve renk mantığı `TempoManager`'dan gelir; görsel katman eşik tanımlamaz.

## 5. Unity içe aktarma ayarları

Bu projede yeni PNG'ler otomatik **Multiple** dilimlenir; kod bu yüzden `Texture2D` yükleyip `Sprite.Create` yapar (9-slice sınırları koddaki tablodan). Ayarlar:

| Ayar | P1, P3, P4, P19 | P2 dokular |
|---|---|---|
| Texture Type | Sprite (2D and UI) ya da Default | Default |
| Sprite Mode | Single (Multiple da çalışır; dilim kullanılmaz) | — |
| sRGB | Açık | Açık (`ui_p2_fracture_mask`: kapalı, doğrusal veri) |
| Alpha Source / Is Transparency | Input Texture Alpha / açık | Kapalı (alfa yok) |
| Generate Mip Maps | Kapalı | Kapalı |
| Wrap Mode | Clamp | **Repeat** |
| Filter | Bilinear | Bilinear |
| Max Size | Kaynağa eşit (2048 sınırı) | 1024 |
| Compression | High Quality (BC7) | Normal (BC7/DXT5) |
| Read/Write | Kapalı | Kapalı |
| Pixels Per Unit | 100 | — |

9-slice sınırları (kaynak px, sol/alt/sağ/üst): `ui_p4_bar_body_*` 48/0/48/0, `ui_p1_divider_gold` 96/0/96/0. Sınır değişirse `UIArtSlots.borders` tablosu da güncellenir.

## 6. 9-slice yedeği için ek pafta (yalnız shader reddedilirse)

`ui_p5_frame_<stil>_<ton>.png`: 256×256, kenar sınırı 64 px her yönde, köşe süsü içine çizilmiş, gövde düz (doku shader'sız yolda ayrı katman). Stiller: `main`, `sub`, `narrative`, `compact`, `critical`, `button`. Bu pafta yalnız görsel kabulde shader iskeleti reddedilirse istenir.

## 7. Kabul durumları

| Durum | Anlamı |
|---|---|
| Yer tutucu | Kodla çizilen düz geometri; galeride `GEÇİCİ` etiketli. Nihai kabul sayılmaz |
| Aday | `ArtSource/UI/<Pxx>/adaylar/` altında; oyuna girmez |
| Onaylı | Kullanıcı galeri karşılaştırmasında kabul etti; `Resources/UI/Kit/` altına yuva adıyla kopyalanır |
| Reddedildi | Aday klasöründe `__red` son ekiyle kalır, oyuna girmez |

Onaylı varlık girişi: dosyayı yuva adıyla koy → Unity'de §5 ayarlarını uygula → `TempoBlade/UI/Bileşen Galerisi` ile durumları kontrol et → commit.
