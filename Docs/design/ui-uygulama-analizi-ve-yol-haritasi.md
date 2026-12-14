# TempoBlade — UI-01: Uygulama analizi ve ortak mimari planı

**14 Aralık 2026 | Dal: `feature/combat-v3` | İncelenen taban: `14e5afe0` (S34–S41 devir kararları)**
**Durum:** Salt okunur analiz. Bu belge uygulama emri, test sonucu, görsel üretim izni veya merge izni değildir. Unity kodu, prefab, sahne, varlık ve kayıt değiştirilmedi; Unity, harness, Play Mode ve build çalıştırılmadı; ücretli API çağrısı yapılmadı.

**Kaynaklar:** `ui-faz-1-3-butunlesik-sartname-2026-12-12.md` (arşivdeki `00_Butunlesik_Sartname.md` ile içerik olarak aynı, yalnız satır sonu farklı), `ui-yeniden-tasarim-gunlugu-2026-12-09.md`, `ui-faz-2-kapanis-ve-uygulama-sartnamesi-2026-12-10.md`, `m-k-teknik-teslim-raporu-2026-12-14.md`, `m-k-teknik-kapanis-raporu-2026-12-14.md`, S01–S41 karar belgeleri (`m-k-butunlesik-calisma-kararlari-2026-12-13.md`, `m-k-son-tasarim-kararlari-2026-12-14.md`, `m-k-uretime-devir-kararlari-2026-12-14.md`), `developer-mode-tasarim-kararlari-2026-12-07.md`, `developer-mode-teslim-raporu-2026-12-14.md`, `Docs/ArtBible/AstralFracture/ART_BIBLE.md` §11 ve yerel `Docs/UIReferences/TempoBlade_Final_Orijinal.zip`.

**Arşivin kullanımı:** ZIP yalnız geçici çalışma klasörüne açıldı. 70 konsept, 3 yardımcı referans ve 14 eski oyun ekranı incelendi. ZIP ve çıkarılan görseller Git'e eklenmedi. `Docs/UIReferences/` izlenmeyen yerel klasör olarak kalıyor (bkz. §6 K-12).

**Kaynak önceliği (şartname §0):** mevcut kod ve aktif SO ile açık kullanıcı kararları > yazılı şartname > konsept görseli. Görsellerdeki sayı, ad, tuş, örnek replik ve ikonlar mekanik veri değildir. Bu belgedeki dosya ve satır bilgileri `14e5afe0` çalışma ağacından okundu. Kullanıcının izlenen dosyalardaki yerel değişiklikleri (AstralSlice animasyon setleri, `SliceWeaponCatalog.asset`, `AstralSlice.unity`, AssetStudio önizlemeleri) incelenmedi ve değiştirilmedi.

---

## 0. Kısa sonuç

1. **Sayılar:** 70 konsept tek tek 70 ekran demek değildir. Bunlar **27 runtime yüzeyine** ve bir **ortak tasarım sistemine** iner. Ortak sistemin kaynağı 3.7'deki altı pafta ve her ekranda tekrar eden parçalardır. Yeni yazılması gereken ekranlar az: oyuncuya dönük UI'nın %80'inden fazlasının bugün çalışan bir karşılığı var. İş çoğunlukla yeniden kabuk giydirme, veri bağlarını genişletme ve birkaç eksik bileşen (boss barı, ayrı Can göstergesi, Esc/odak, tooltip) üretmekten oluşuyor.
2. **Teknoloji değişmemeli.** Mevcut çalışma anında kurulan uGUI + TMP yaklaşımı doğru. Bu yaklaşım prefab sapması yaratmaz, harness'te test edilen saf kural sınıflarıyla iyi ayrışır ve 70 konseptin hepsini karşılar. UI Toolkit'e veya prefab tabanlı UI'ya geçiş gerekçesizdir. Asıl sorun teknoloji değil, **dağınıklık**: iki paralel renk seti (`TempoUITheme`, `AtelierKit`), yaklaşık 170 gömülü renk literali, en az 10 ayrı buton fabrikası, beş kopya CanvasScaler bloğu, dağınık `sortingOrder` sayıları, ortak tween ve odak altyapısının yokluğu.
3. **En büyük teknik eksikler:** boss HP barı, ayrı Can/kalp göstergesi, genel tooltip ve terim bağlantısı, merkezi odak ve klavye gezinmesi, statik TMP font varlıkları (serif başlık fontu projede hiç yok) ve ikonlar. 24/24 eşya ve 16/16 silah ikonu boş. Ayrıca Mühürdar kapı ve armağan arayüzü hâlâ IMGUI'de (`SealBoonView.OnGUI`).
4. **En büyük üretim riski görsel varlıklar.** Riskli bir öneri yapıyorum: **çerçeve ve panelleri resim olarak üretmeyelim.** Tek bir SDF tabanlı UI shader'ı çerçeveyi, köşe kesiğini, damar ışığını ve Glitch & Displacement yoğunluğunu birlikte çizsin. Görsel modelden yalnız süs parçaları, dokular, ikonlar ve anlatı illüstrasyonları alınsın. Ayrıntı ve risk için bkz. §3.4 ve §4.
5. **Kullanıcının Tempo kılıcı** (`TempoBladeMeterUI` ve 17 katmanlı sprite seti) korunur, yalnız konumu ve çevresi değişir. Kullanıcının söylediği "savaş Hub Tempo paneli" kodda ayrı bir sınıf olarak yok. Bunu savaş HUD'undaki aynı kılıç panel olarak yorumladım (karar K-01).
6. **Paket sırası:** önerilen UI-02…UI-07 sırasını koruyorum, ancak iki değişiklik öneriyorum. Kalp/Can göstergesi ve boss barı UI-02'nin son dilimine (HUD çekirdeği) alınmalı: Esc/odak/tooltip altyapısı her ekranın ön koşulu. Ayarlar ise UI-05'ten UI-03'e çekilmeli: yoğunluk ve "azaltılmış hareket" ayarı ortak glitch sisteminin kabul ön koşulu (§5).

---

## 1. Mevcut UI altyapısının durumu

### 1.1 Genel tablo

| Alan | Bugünkü durum (okunan kanıt) |
|---|---|
| Kod hacmi | `Scripts/UI/**`: 63 dosya, yaklaşık 19.400 satır. UI dışı UI işi: `Iliski/Runtime/*` (diyalog, balon, eğitim alanı), `Progression/SealBoons/SealBoonView.cs`, `Hub/*`, `Enemy/Bosses/SecondMoment.cs`, `DevMode/**` (46 dosya, yaklaşık 12.300 satır). |
| Kurulum biçimi | Ağırlıkla **çalışma anında kurulan uGUI** (TMP + Image). Prefab tabanlı tek UI: `ParryIndicatorUI` (`Player.prefab`). Sahnede kalan UI: Gameplay `TempoBladeMeter`, `ComboHUD`, `StatsPanel`, `PauseManager`; Hub `ShopCanvas`, `BlacksmithCanvas`, `StatsPanelCanvas`; MainMenu `TempoMenuStyler`, `TempoMenuBackdrop`, menü düğmeleri. |
| IMGUI | `DevMode/**` (F12), `SealBoonView` (Mühürdar kapı kartı, armağan bildirimi ve listesi: oyuncuya dönük), `OnseziHintView`, `AstralSlice/SlicePanel`, `ElyraMahalleIsareti`. |
| Katmanlar | Her panel kendi `ScreenSpaceOverlay` canvas'ını kurar. `sortingOrder` değerleri dosyalara dağınık: HUD 15, IliskiBubble 120, CompanionField 140, TrainingArea/Trials 150, NpcDialogue/KalıpDefteri 190, NabızOdası/TempoPedia 195, SkillTree 196, DonanSaniye 205, FormChoice 220, StoryPanel 225, SavaşınYankıları 230, HubNotice 500, SceneTransition 999. |
| Tween | DOTween veya LeanTween yok. Animasyon `Update` içinde elle (`Lerp`, `MoveTowards`); yalnız 3 dosyada coroutine var. 23 dosya unscaled zaman kullanıyor (pause altında doğru). |
| Atlas, animator, UI shader | `.spriteatlas` 0; UI animator controller 0; UI'ya özel shader ve `.mat` 0. Dünya ve VFX shader'ları (21) `Resources/Shaders/` altında. |
| Lokalizasyon | Yok; Türkçe sabit string. Kapsam dışı ve şimdilik gerekli değil. |
| Test | Saf UI kuralları harness'te: `HudMath`, `SealLayout`, `PerkGlyphSeed`, `SkillTreeUiText`, `RunReportBuilder`, `WeaponIdentityMath` (Overhaul); `CalloutRules/Catalog`, `DonanSaniyeRules`, `TempoPediaRules/Catalog`, `TempoKeybindRules` (Omurga). Paylaşılan altyapı (`AtelierKit`, `TempoUITheme`, `ModalUIManager`, `EscapeRouter`, `GamePause`, `TempoSettings`) testsiz. |

### 1.2 Ortak altyapı bileşenleri: koru / geliştir / değiştir

| Bileşen | Satır | Güçlü yan | Zayıf yan (somut) | Karar |
|---|---|---|---|---|
| `UI/Theme/TempoUITheme.cs` | 192 | 13 renkli palet, `FontRole {Display, Heading, Body}`, prosedürel `RoundedBox/RoundedFrame/SoftGlow`. 74 dosyada kullanılıyor; eksik font varsayılana düşüyor. | Semantik token yok (Başarı/Uyarı/Tehlike/Devre dışı/Kilitli/İnsan/İblis/Altın odak). Boşluk, yarıçap ve tip ölçeği yok. Fontlar çalışma anında TTF'den **dinamik** TMP atlasına çevriliyor (`CreateFontAsset … 1024²`): ilk kullanımda takılma riski, Türkçe glif ön-ısıtma yok. Serif font yok. | **Geliştir:** tek token kaynağı olur (§3.1). Statik cephe korunur, değerler bir tema varlığından okunur. |
| `UI/Atelier/AtelierKit.cs` | 465 | Shop, Blacksmith ve Stats için ortak kabuk (`BuildShell`), en-boy korumalı sahne, nadirlik renkleri tek yerde, küçük çizim dili (`Node/Ring/Diamond/Line`). | **İkinci palet** (16 renk; `Panel=0x121117` ile `TempoUITheme.Panel=0x0F0F0F` çakışıyor). `Chip/Act` kendi buton fabrikası: `TempoButtonFX` ve `Navigation` bağlanmıyor. Gömülü literaller var. `SetPlayerMovement` UI'dan oyuncu girdisine dokunuyor. | **Geliştir ve daralt:** paleti `TempoUITheme` takma adlarına çevir, buton ve kartları ortak kite taşı, çizim yardımcılarını koru. |
| `UI/Atelier/AtelierStage.cs` | 55 | Sabit tasarım boyutunu en-boy koruyarak ölçekler: konseptlerin "orta sahne" kompozisyonu (demirci halkası, terazi, kalp) için doğru araç. | Tek ölçek kuralı; 21:9'da kenar boşluğunu yönetmiyor. | **Koru**; ultra genişte güvenli çerçeve kuralıyla birlikte kullan (§3.8). |
| `UI/ResponsiveSplitLayout.cs` | 121 | İki panelli yatay/dikey düzen fikri. | **Hiçbir kod, sahne veya prefab tarafından kullanılmıyor** (grep: yalnız kendi dosyası). Her kare `Update` içinde genişlik karşılaştırıyor; yalnız iki panel destekliyor. | **Kaldır.** Yerini §3.8'deki düzen kuralları alır. Proje kuralı: yeni sistem devralınca eski parça tutulmaz. |
| `UI/ModalUIManager.cs` + `ModalUIRuntimeUtility.cs` | 115 + 362 | Tek modal kilidi, `GamePause.Hold`, sahne geçişinde temizlik, sızıntıya dayanıklı; kart, başlık, scroll ve satır fabrikaları. | Yığın veya öncelik yok (ikinci modal sessizce reddedilir). Odak kaydetme ve geri verme yok (yalnız Ayarlar kendi yapıyor). Kapat düğmesi sabit `Crimson`. CanvasScaler bloğu beş dosyada elle kopyalanmış. | **Geliştir:** sözleşme aynı kalır (`TryOpenModal/Release`). Altına odak yığını ve ekran yaşam döngüsü eklenir (§3.10). Fabrikalar ortak kite taşınır. |
| `UI/EscapeRouter.cs` | 53 | Esc'nin tek okuyucusu, yığın semantiği, panel yoksa pause. | Yalnız `Keyboard.current.escapeKey`; UI `Cancel` aksiyonu yok. `FormChoiceUI`, `StoryPanelUI` ve `SavasinYankilariPanel` Esc'ye kayıtlı değil (geri alınamaz kararlar için bilinçli olabilir; tasarımda belirtilmeli). | **Koru ve genişlet:** "iptal edilemez" kaydı eklenir: Esc tüketilir ama işlem yapılmaz, böylece alttaki pause açılmaz. |
| `Managers/GamePause.cs` | 57 | `Time.timeScale`'i tek yerden yazar, Hold/Release sahipliği. | Sesi duraklatmaz (ayarlardaki "arka planda sessiz" ayrı). | **Koru** (CLAUDE.md sözleşmesi). |
| `UI/Theme/TempoMenuStyler.cs` | 431 | Mevcut canvas'ı tarayıp temalıyor, ana menü düzenini kuruyor. | Periyodik yeniden tarama maliyeti; ad ile nesne bulma; Chakra/Inter dili konseptlerle uyuşmuyor. | **Değiştir:** ana menü katmanlı yeni bileşenle kurulur (UI-05). Tarama stili yeni kit yerleşince kaldırılır. |
| `UI/Theme/TempoButtonFX.cs`, `UI/ButtonJuice.cs` | 197 + 85 | Hover ve basma geri bildirimi. | İki ayrı efekt sınıfı; durum makinesi yok (odak/seçili/kilitli eksik). | **Birleştir** → `TempoSelectableVisual` (§3.3). |
| `UI/TempoBladeMeterUI.cs` + `Resources/UI/TempoMeter/*.png` (17) | 611 | **Kullanıcının özgün kılıç Tempo göstergesi.** Katmanlar (madalyon, bıçak dolumu, boynuz, kanat, damar, rün) kademe ve forma göre açılıyor; sprite'lar `Sprite.Create` ile güvenli yükleniyor; olaylara bağlı. | Can, kılıcın alt şeridinde yeşil dolum olarak duruyor; konsept ve kullanıcı kararı ayrı kalp göstergesi istiyor. 12 renk literali var. | **Koru.** Kılıç silueti, dolum mantığı ve kademe damarları değişmez. Can şeridi ayrı `HeartHealthView`'a taşınır (UI-02 HUD dilimi). |
| `UI/OlcuNabizHUD.cs` | 601 | Ölçü kalıpları ve Nabız halkaları gerçek `ComboPatternTracker` / `PulseRingController` verisine bağlı. | Görsel dil eski; kalıp eylem ikonları ve Es işareti konsept düzeyinde değil. | **Geliştir** (UI-03). |
| `UI/SkillTree/*` | 9 dosya, yaklaşık 3.800 | Gerçek düğüm geometrisi (`SealLayout`, saf), prosedürel mühür grafikleri (`SealGraphics`), glif fabrikası (174 perk), arama, filtre, plan, favori, karşılaştırma. | `SkillTreePanel.cs` 1.867 satır; `Navigation.Mode.None` (klavye gezinme kapalı); kendi `EnsureEventSystem` kopyası. | **Koru ve yeniden giydir.** Konseptteki taş mühür yüzeyi `SealGraphics` üzerine doku ve shader olarak eklenir; düğüm geometrisi değişmez (şartname §2.1). |
| `DevMode/**` (IMGUI) | yaklaşık 12.300 | Dokuz kategori işlevsel; `DevScenarios`/`DevScenarioApi` girişleri, yalıtım ve release kilidi doğrulanmış. | Görsel dil konseptin gerisinde; `DevGui` kendi renklerini tutuyor. | **Koru (işlev), yeniden giydir (görünüş)**: §3.12 ve karar K-08. |

### 1.3 Mevcut runtime yüzeyleri

| Kod | Runtime yüzeyi | Dosya(lar) | Sahne / açılış |
|---|---|---|---|
| R01 | Savaş HUD (Tempo, Can, Ölçü, Nabız, yetenek, kombo, kaynak şeridi) | `TempoBladeMeterUI`, `OlcuNabizHUD`, `ComboHUD`, `PerkResourceStrip`, `ParryIndicatorUI`, `CombatCallout`, `DamagePopup` | Gameplay (sahne + runtime) |
| R02 | Boss HP + faz | **Yok.** `EnemyBoss.BossHealth01`, `PhaseIndex`, `OnPhaseBegan(int, float)` var; oyuncu UI'sı yok. | — |
| R03 | Altı Mühür seçici ve Perk Ağacı | `UI/SkillTree/*` | Tab, Hub sunağı; düzenleme yalnız Hub'da |
| R04 | Dükkân | `ShopUI` (505), `WeaponIdentity/*` (radar) | Hub `ShopCanvas` |
| R05 | Demirci (Döv/Uyandır/Yemin) | `BlacksmithUI` (449), `WeaponProgressionService` | Hub `BlacksmithCanvas` |
| R06 | Envanter / İstatistikler | `StatsPanel` (384) | Hub ve Gameplay (`StatsPanelCanvas`) |
| R07 | Mühürdar kapı kartı | `Core/RewardDoor` (dünya) + `SealBoonView` (**IMGUI**) | Gameplay |
| R08 | Armağan kazanım kartı (4 sn) | `SealBoonView` (**IMGUI**) | Gameplay |
| R09 | Duraklatma (savaş/Hub) | `TempoPausePanel` (258), `PauseManager` | Gameplay, Hub |
| R10 | Kalıp Defteri | `KalipDefteriPanel` (559) | K tuşu |
| R11 | TempoPedia | `UI/TempoPedia/*` (yaklaşık 2.250), `Hub/TempoPediaStation` | Hub kürsüsü |
| R12 | Donan Saniye | `UI/DonanSaniye/DonanSaniye.cs` (541) + `DonanSaniyeRules` (saf) | Gameplay |
| R13 | DENE alıştırması | `Hub/TempoPediaTrials.cs` (276) | Hub |
| R14 | Savaşın Yankıları | `UI/RunReport/*` (yaklaşık 1.090) | `GameOverManager` |
| R15 | Nabız Odası | `NabizOdasiPanel` (633) | Hub |
| R16 | Form seçimi | `FormChoiceUI` (215) | Büyük şeytan sonrası |
| R17 | Ana menü | `TempoMenuStyler`, `TempoMenuBackdrop`, `TempoGlitchTitle`, `MainMenuManager`, `HowToPlayPanel` | MainMenu |
| R18 | NPC diyaloğu | `Iliski/Runtime/NpcDialoguePanel.cs` (375), `DialogueBook`, `Resources/Iliski/*.txt` | Hub ve odalar |
| R19 | Savaş içi kısa konuşma | `Iliski/Runtime/IliskiBubble.cs` (117) | Gameplay |
| R20 | Saniye Anı | `Enemy/Bosses/SecondMoment.cs` (181, kendi canvas'ı) | Ebeveyn faz 3 |
| R21 | Pencere | `ParentScript` (`ParentWindowState`, 3,5 sn); UI yalnız HUD ve altyazı | Ebeveyn savaşı |
| R22 | İkinci Büyük Karar | `StoryPanelUI.ShowChoice` (226) + `RouteFlow` | Rota |
| R23 | Reddedilen Yarı girişi | `StoryPanelUI.ShowMessage(route.finalBossIntroTitle, …, "Devam")`, metin `Editor/RouteChapterSetup.cs` → `RouteChapter.asset` | Final boss öncesi |
| R24 | Dört son | `StoryPanelUI.ShowMessage(…, "Son", finish)` | Final sonrası |
| R25 | Ayarlar | `TempoSettingsPanel` (669), `TempoSettings` (437), `TempoKeybinds` (207) + `TempoKeybindRules` | Pause ve menü |
| R26 | Ayaz Eğitim Alanı | `Iliski/Runtime/TrainingArea.cs` (451) | Hub |
| R27 | Developer Mode | `DevMode/**` (IMGUI, F12) | Editör ve development build |

Ayrıca bildirim katmanları var: `CombatCallout` (savaş duyuruları, saf bütçe kuralları), `HubNoticeUI` (kayıt bildirimi kuyruğu), `LootPopup`, `SceneTransitionManager`.

### 1.4 Varlıklar

| Tür | Bugün |
|---|---|
| Font | `Resources/Fonts/ChakraPetch-Bold.ttf`, `ChakraPetch-Medium.ttf`, `Inter.ttf` (OFL), TMP LiberationSans. **Önceden üretilmiş SDF varlığı yok; serif ve monospace font yok.** |
| UI sprite | `Resources/UI/TempoMeter/` 17 PNG (kılıç Tempo); `Art/Assets/RewardIcons/` 4 PNG. Geri kalan her şey prosedürel (`AtelierKit`, `TempoUITheme`, `SealGraphics`, `PerkGlyphFactory`, `SealSigils`, `TempoMenuBackdrop`). |
| İkon alanları | `ItemSO.icon` 24/24 boş; silah SO'larında 16/16 boş (`Weapons` 2, `Ebeveyn` 4, `Generated` 4, `GeneratedV2` 6). Ödüllerde 3 dolu. S30 ile 3 silah daha ana oyuna geliyor. |
| Prosedürel güçlü yanlar | 174 perk için `PerkGlyphFactory` glifleri, mühür halkası mesh'i, kılıç sayaç üreticisi (`Docs/art/tools/gen_tempo_meter_sprites.py`). |
| Sahne/model | Kahraman 3B model hattı (`Hero.fbx`, form malzemeleri, `TempoEmissionDriver`), Asset Lab (24 karakter/düşman, 6 NPC, 14 silah), `IsoStage` derinlik kamerası. |

### 1.5 Girdi, odak ve Esc

- `PlayerInputActions.inputactions` yalnız `Gameplay` haritasını içeriyor; gamepad binding'i yok. UI'nın büyük kısmı doğrudan `Keyboard.current/Mouse.current` okuyor (8 dosya).
- **Rebinding var:** `TempoKeybinds` (`PerformInteractiveRebinding`, çakışma `TempoKeybindRules`, Esc/Tab sabit, `ExtraKey` E/I/P/Q/K/R/F). Konseptlerdeki tuş ipuçları buradan gelmeli; görseldeki E/Q/F harfleri kanon değil.
- Odak: `SetSelectedGameObject` yalnız Pause, Settings, MenuStyler ve SavaşınYankıları'nda. Skill Tree `Navigation.None`; atölye pencereleri, Kalıp Defteri, TempoPedia ve Nabız Odası'nda ilk odak ve gezinme tanımı yok. `EnsureEventSystem` üç kopya.
- `HubNoticeUI` `SceneManager.sceneLoaded +=` aboneliğini bırakmıyor. Beş dosyada `+=`/`-=` sayısı eşit değil (ComboHUD, DonanSaniye, TempoBladeMeterUI, TempoPediaPanel, HubNoticeUI); bunlar uygulamada elle doğrulanmalı. Gerçek sızıntı olduğu kanıtlanmadı.

### 1.6 Korunması zorunlu davranışlar (K/M hattından)

K24 (çift tık 0,35 sn), S10 (isteğe bağlı plan modu: taslak, geri alma, toplu onay; onaydan önce harcama yok; **uygulanmadı**), K59 (Donan Saniye: ilk basış yazıyı bitirir, ikincisi kapatır), K60 (gösterildi/öğrenildi eşikleri), K54 (Sıfırla yalnız açık sekme), K58 (Yankılar anlık görüntü), K36 (Esc sahne görülmüşlüğü), K63 (alıştırma kendi yankısı), K11 (askıya alma erteli, S20), K52 (21:9/16:10/5:4 ve sürüm etiketi), K53 (lisans; kilit simgesi boş). S27: rapor `SkillRunReport.relocationDodges`'i ayrı satır olarak okur, `Dodge` toplamından türetmez. UI işi bu kayıtları kapatmaz; yalnız ilgili manuel kabul satırlarına kanıt üretir. Açık UI M'leri: M01, M06, M10, M13, M14, M15, M16, M20, M21, M22 (teslim raporunda "kapsam dışı, UI işi").

---

## 2. Konsept–runtime eşleştirme matrisi

**Okuma kuralı:** her satır bir konsept dosyasıdır. "Runtime" sütunu §1.3'teki yüzey kodudur; birden çok konsept aynı yüzeye düşebilir. Konsept yolları arşiv köküne görelidir (`TempoBlade_Final_Orijinal.zip`). Zorluk: D düşük, O orta, Y yüksek, ÇY çok yüksek. Paket ve sıra §5'tedir. Ortak bileşen kodları §3'tedir: **PNL** panel/çerçeve, **BTN** buton durumları, **TAB** sekme, **CRD** kart/liste satırı, **SCR** bağımsız kaydırma, **TIP** tooltip/terim bağlantısı, **MOD** modal, **NTF** bildirim, **PRG** ilerleme, **RDR** radar, **CTA** sabit eylem şeridi, **KBD** gerçek tuş ipucu, **FX** kırılma/glitch, **3DP** canlı 3B önizleme, **ICN** ikon kütüphanesi.

**Toplam:** 70 konsept → 27 runtime yüzeyi (R01–R27) + ortak tasarım sistemi (3.7'nin 6 paftası) + 1 isteğe bağlı anlatı varyantı (3.3-13). Konsept sayısı ile yüzey sayısı aynı şey değildir.

### 2.1 Faz 1 (13)

| # | Konsept | Runtime | Kod / veri | Görsel ve işlevsel eksik | Ortak bileşen | Üretilecek varlık | Bağımlılık | Zorluk | Paket |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `01_Faz_1/01_Alti_Muhur.png` | R03 seçici | `SkillTreePanel` seçici, `SkillTreeManager`, `SkillTreeIds` | Taş disk yüzeyi, kırık parça yerleşimi, seçili altın çerçeve, alt kısayol şeridi; 3×2 düzen ve veriler var | PNL CRD BTN KBD FX | Taş/çatlak dokusu (1), mühür simgeleri 6 (`SealGraphics` üstüne) | UI-02 kit, tema | O | UI-03 / 3 |
| 2 | `01_Faz_1/02_Perk_Agaci.png` | R03 ağaç | `SkillTreePanel` (1.867), `SealView`, `SealLayout`, `PerkNodeView`, `PerkGlyphFactory` | Taş mühür zemini, üç dal rengi, sağ panel düzeni, sabit CTA; **eski arama, filtre, plan ve favori korunmalı** (konsept bunları sadeleştirmiş ama şartname §2.1 istiyor); klavye gezinme yok; S10 plan modu uygulanmadı | PNL TAB CRD SCR TIP CTA BTN KBD FX | Mühür taş dokusu (1–3 dal varyantı shader ile), dal amblemleri 3×6 (prosedürel glif üzerine) | UI-02, S10 kararı | ÇY | UI-03 / 4 |
| 3 | `01_Faz_1/03_Normal_Savas_HUD.png` | R01 | `TempoBladeMeterUI`, `OlcuNabizHUD`, `ComboHUD`, `PerkResourceStrip`, `CombatCallout` | Yerleşim boss referansındaki ortak düzene geçer (sol üst Can + Tempo); ayrı kalp Can'ı yok; Ölçü eylem ikonları ve Es işareti; yoldaş çağırma bağlamsal bölge; öğretici ve ödül öncelik alanı | PRG KBD ICN NTF FX | Eylem ikonları 6, Nabız jeton ikonları 11, yetenek çerçevesi | Kalp göstergesi, M10/M15/M16 | Y | UI-02 (HUD çekirdeği) → UI-03 / 1 |
| 4 | `01_Faz_1/04_Boss_Savas_HUD.png` | R01 + R02 | `EnemyBoss.BossHealth01`, `PhaseIndex`, `OnPhaseBegan` | **Boss barı yok** (M06); iki faz elması (görseldeki hatalı ilk elma düzeltilir); "Faz II — Yeni Biçim" kısa bildirimi; gerçek boss adı ve armasına bağlanmalı | PRG NTF FX | Boss barı çerçevesi (SDF), küçük arma seti (boss sayısı kadar, prosedürel olabilir) | Boss faz verisinin her boss için doğrulanması | O | UI-02 HUD / 2 |
| 5 | `01_Faz_1/05_Dukkan_Malzeme.png` | R04 | `ShopUI`, `ShopDayService`, `ItemSO` | Tüccar + **küçük işlevsel terazi** (kullanıcı kararı; terazi kalkmaz, ölçek ve yer değişir); kategoriler, stok, bakiye sonrası; bağımsız liste kaydırma | PNL TAB CRD SCR CTA BTN TIP NTF | Malzeme ikonları 24, terazi parçaları (kod), tüccar görseli (karar K-05) | İkonlar, UI-02 | O | UI-03 / 5 |
| 6 | `01_Faz_1/06_Dukkan_Silah.png` | R04 | `ShopUI`, `WeaponIdentityChart` (`MaskableGraphic`), `WeaponIdentityMath` (saf) | Liste + ortak radar + sayısal fark tablosu; radar zaten var; S34 üç silahın dükkân erişimi, S35 fiyatlar ekonomi aşamasında | RDR CRD SCR CTA TIP ICN | Silah ikonları 19 (§4.3) | S34/S35/S36, ikonlar | Y | UI-03 / 5 |
| 7 | `01_Faz_1/07_Demirci_Dov.png` | R05 | `BlacksmithUI`, `WeaponProgressionService` | Üst üç sekme, sol gerçek silah listesi, merkez obsidyen halka + silah, sağ sabit kaynak paneli; +9 ve üstünde seviye kaybı uyarısı | TAB CRD SCR CTA PRG FX 3DP | Halka parçaları (kod + doku), malzeme ikonları (ortak) | İkonlar, 3DP | Y | UI-03 / 6 |
| 8 | `01_Faz_1/08_Demirci_Uyandir.png` | R05 | aynı | Nadirlik geçişi, açılan katman, enerji rengi; sahte "Akort sekmesi" yok | aynı | Nadirlik rozetleri (kod) | 7 | O | UI-03 / 6 |
| 9 | `01_Faz_1/09_Demirci_Yemin.png` | R05 | aynı (`GetActiveOathId`, `HasRetiredOath`) | Yemin bugün Efsanevi üstü hatta var; ayrı sekme, etkin/aday/kilitli kartlar, ilk ücretsiz kuralı koddan doğrulanmalı | CRD MOD CTA | Yemin amblemleri (gerçek yemin sayısı kadar; kod adlarından sayılacak) | 7 | O | UI-03 / 6 |
| 10 | `01_Faz_1/10_Envanter_Silahlar.png` | R06 | `StatsPanel` → üç sekmeli Envanter | Bugün tek ekran (beden haritası + silah rafı). Sekmeli envantere bölünür; sol canlı Edge (form ve kuşanılan silah); aday ↔ kuşanılan ayrımı | TAB CRD SCR RDR CTA 3DP | Silah ikonları (ortak) | 3DP render dokusu, `IsoStage` dışı önizleme kamerası | Y | UI-03 / 7 |
| 11 | `01_Faz_1/11_Envanter_Heybe.png` | R06 | `AtelierKit.InventoryCounts`, `ItemSO` | Kompakt ızgara (5 sütun önerisi; 4–6 test), sınırsız kapasite, sağ sabit ayrıntı | CRD SCR TIP | Malzeme ikonları (ortak) | İkonlar | D | UI-03 / 7 |
| 12 | `01_Faz_1/12_Envanter_Istatistikler.png` | R06 | `StatsPanel`, oyuncu stat kaynakları | Gerçek stat ve katkı dökümü; sahte radar yok. Eski "beden haritası" metaforu konseptte tabloya dönmüş (karar K-06) | CRD TIP 3DP | Stat mikro ikonları yaklaşık 12 | 10 | O | UI-03 / 7 |
| 13 | `01_Faz_1/13_Can_Karma_Insan_Iblis.png` | R01 | `PlayerCombat.OnHealthChanged`, `HeroForm` | **Ayrı kalp Can göstergesi yok** (M10): üç form varyantı, tek HP havuzu, kalp atımı, form seçim animasyonu; Can–Tempo ölçek dengesi açık kullanıcı konusu | PRG FX | Kalp madalyonları 3 + mühürlü kalp kaplaması + bar uçları (§4.3) | K-02 (ölçek), kalp eşlemesi kanon doğrulaması | O | UI-02 HUD / 2 |

### 2.2 Faz 2 (15)

| # | Konsept | Runtime | Kod / veri | Görsel ve işlevsel eksik | Ortak bileşen | Üretilecek varlık | Bağımlılık | Zorluk | Paket |
|---|---|---|---|---|---|---|---|---|---|
| 14 | `02_Faz_2/01_Muhurdar_Kapilari.png` | R07 | `RewardDoor`, `SealBoonView` (**IMGUI**), `SealBoonCatalog` (4 Mühürdar, 19 armağan kimliği) | Yakın kart ve uzak Tempo eşikli bilgi (T0–T3) uGUI dünya-alanı karta taşınır; kilit simgesi boş (K53); Ön-Tempo istisnası korunur | CRD TIP FX ICN | Mühürdar amblemleri 4, armağan ikonları 19, kilit ikonu | IMGUI'den çıkış, ikonlar | O | UI-04 / 1 |
| 15 | `02_Faz_2/02_Armagan_Kazanildi.png` | R08 | `SealBoonView` | IMGUI kartı uGUI bildirimine taşınır; 4 sn gösterim korunur; Mühürdar renk varyantı | NTF FX ICN | (14 ile ortak) | 14 | D | UI-04 / 1 |
| 16 | `02_Faz_2/03_Nefes_Al_Olgunluk.png` | R09 | `TempoPausePanel`, `SealBoonRun` | Bugünkü pause'a Mühürdar armağanları ve Olgunluk sütunları eklenir; bkz. 3.4-01 (aynı yüzeyin son hâli) | PNL CRD SCR BTN MOD | (14 ile ortak) | 14, UI-02 | Y | UI-04 / 2 |
| 17 | `02_Faz_2/04_Kalip_Defteri.png` | R10 | `KalipDefteriPanel`, `Combat/Olcu/*` | Eylem ikon zinciri, Es işareti, Vurgu otomatik, zamanlama ayrıntısı; canlı önizleme isteğe bağlı (ödül ve girdi üretmez) | CRD SCR TIP ICN KBD | Eylem ikonları (ortak) | HUD ikonları (UI-03) | O | UI-04 / 3 |
| 18 | `02_Faz_2/05_TempoPedia.png` | R11 | `TempoPediaPanel` (3 sütun hazır), `TempoPediaRules`, `TempoPediaCatalog` (6 kategori) | Parşömen sayfa, illüstrasyon alanı, arama ve "okunmamış" filtresi, mürekkep izi; M20 adı ("Ebe'nin Defteri — TempoPedia") | PNL SCR CRD TIP | Parşömen dokusu, giriş illüstrasyonları (§4.2 öneri: 3B render + mürekkep shader) | M20, illüstrasyon yaklaşımı (K-07) | Y | UI-04 / 4 |
| 19 | `02_Faz_2/06_Donan_Saniye.png` | R12 | `DonanSaniye.cs`, `DonanSaniyeRules` | Mor örtü, odak merceği, duran saat, bağ çizgisi; HUD Faz 1 ortak düzenine uyar (görseldeki dikey HUD kanon değil); K59/K60 korunur | PNL FX KBD | Saat ve mercek (shader), kart çerçevesi (ortak) | UI-02 FX | O | UI-04 / 5 |
| 20 | `02_Faz_2/07_Dene_Yanki.png` | R13 | `TempoPediaTrials` | Görev paneli yaklaşık %20 küçük; hasarsız yankı sayacı; Esc bırak; K63 | PNL PRG KBD | Yankı hayalet malzemesi (shader) | 19 | O | UI-04 / 5 |
| 21 | `02_Faz_2/08_Savasin_Yankilari_Genel_Bakis.png` | R14 | `SavasinYankilariPanel`, `RunReportBuilder` (saf) | Üç sekme ve sabit Hub'a Dön/Ana Menü; özet kartları; koşu süresi M23/S16 tanımı olmadan yok | TAB CRD PRG CTA FX | Mühür küçük ikonları (ortak), DÜŞTÜN/ZAFER sahnesi (3B poz önerisi) | M23 | O | UI-04 / 6 |
| 22 | `02_Faz_2/09_Savasin_Yankilari_Gelisim.png` | R14 | aynı | Nominal ceza / engellenen / gerçek kayıp ayrımı; kaynak dağılımı yalnız gerçek telemetriyle | CRD PRG TIP | — | 21 | O | UI-04 / 6 |
| 23 | `02_Faz_2/10_Savasin_Yankilari_Savas_Analizi.png` | R14 | aynı (`relocationDodges` S27) | Altı arma tarz kartı, temel eylem sütunları, en sık 5 hata, Ebe notu parşömeni | CRD PRG ICN TIP | Tarz armaları 6, eylem/hata ikonları yaklaşık 15 | 21 | Y | UI-04 / 6 |
| 24 | `02_Faz_2/11_Nabiz_Iblis.png` | R15 | `NabizOdasiPanel`, `PulseRingRules`, `PulseTokenLibrarySO`, `CrossPulseRules` | Kalp sahnesi, halka yuvaları, jeton listesi, Kaydet/Vazgeç; plak tüketimi kalıcı (onay önerisi); 3/5 sınırı (8 gösterilmez) | PNL TAB CRD SCR MOD CTA TIP | Kalp illüstrasyonları (§4.3, 13 ile aile), jeton ikonları 11 | Kalp ailesi | Y | UI-04 / 7 |
| 25 | `02_Faz_2/12_Nabiz_Insan.png` | R15 | aynı | İnsan teması (siyah-gümüş geometrik) | aynı | (24 ile ortak) | 24 | D | UI-04 / 7 |
| 26 | `02_Faz_2/13_Nabiz_Muhurlu_Insan.png` | R15 | aynı (Ebeveynin Mührü) | Salt okunur, zincir kaplama, dizilim korunur | PNL FX | Zincir/mühür kaplaması 1 | 24 | O | UI-04 / 7 |
| 27 | `02_Faz_2/14_Nabiz_Uykuda_Insan.png` | R15 | aynı | 10 savunma sayacı; düzenleme ve yapay Uyandır CTA yok | PRG | — | 24 | D | UI-04 / 7 |
| 28 | `02_Faz_2/15_Form_Secimi.png` | R16 | `FormChoiceUI`, `HeroForm`, `HeroFormSwap`, `RouteFlow` | İki doğa eşit ağırlık; aday + ayrı onay/Vazgeç (bugün iki tık); görseldeki "Güçlü Tempo Patlaması" yerine "Hızlı Tempo Akışı"; iblis boynuz düzeltmesi; Çatlak Ayna ifşa edilmez; Esc tüketilir | PNL BTN MOD FX 3DP | İki form karakter görüntüsü (3DP önerisi), 8 yetenek ikonu | Form modelleri, kalp ailesi | Y | UI-05 / 1 |

### 2.3 Faz 3 (42)

| # | Konsept | Runtime | Kod / veri | Görsel ve işlevsel eksik | Ortak bileşen | Üretilecek varlık | Bağımlılık | Zorluk | Paket |
|---|---|---|---|---|---|---|---|---|---|
| 29 | `03_Faz_3/3.1_Ana_Menu/01_Karma_Ana_Menu.png` | R17 | `TempoMenuStyler`, `TempoMenuBackdrop`, `MainMenuManager` | Katmanlı kompozisyon: sol navigasyon, sağ Edge, katedral ve tutulma; form kayıttan, yoksa Karma; M14 | BTN KBD FX | Arka plan levhası (§4.2), logo, Edge (3DP veya resim: K-04) | Form modelleri | Y | UI-05 / 2 |
| 30 | `03_Faz_3/3.1_Ana_Menu/02_Insan_Ana_Menu.png` | R17 | aynı | İnsan varyantı; kırık boynuz belirgin | aynı | Levha varyantı | 29 | O | UI-05 / 2 |
| 31 | `03_Faz_3/3.1_Ana_Menu/03_Iblis_Ana_Menu.png` | R17 | aynı | İblis varyantı | aynı | Levha varyantı | 29 | O | UI-05 / 2 |
| 32 | `03_Faz_3/3.2_Diyalog/01_Gundelik_Ebe.png` | R18 | `NpcDialoguePanel`, `DialogueBook`, `IliskiState` | Portre yok; kompakt panel; tuş ipuçları gerçek binding'den | PNL KBD | Portreler (K-04) | Portre kararı | O | UI-05 / 3 |
| 33 | `03_Faz_3/3.2_Diyalog/02_Gumus_Elyra.png` | R18 | aynı | Gümüş sunum: çerçeve varyantı + seçenek satırı | PNL BTN | Elyra portresi | 32 | O | UI-05 / 3 |
| 34 | `03_Faz_3/3.2_Diyalog/03_Altin_Lilith.png` | R18 | aynı | Altın sunum; kısa replikte küçük panel | PNL BTN | Lilith portresi | 32 | O | UI-05 / 3 |
| 35 | `03_Faz_3/3.2_Diyalog/04_Romantik_Lilith.png` | R18 | aynı (romantik seçenek bugün mor + etiket) | İki aşamalı aday/onay; ametist (görseldeki altın değil). Eski bağ ilerleme çubuğu konseptte yok (karar K-09) | PNL BTN MOD | — | 32 | O | UI-05 / 3 |
| 36 | `03_Faz_3/3.2_Diyalog/05_Savas_Ici_Kisa_Konusma.png` | R19 | `IliskiBubble` | NPC'yi izleyen portresiz balon; telegrafı örtmeme kuralı; HUD önceliği | PNL | — | UI-03 HUD | O | UI-05 / 3 |
| 37 | `03_Faz_3/3.3_Hikaye/01_Saniye_Ani_Heroine.png` | R20 | `SecondMoment` (kendi canvas'ı), `ParentScript` | Altyazı bloğu ve kırık cam olay efekti; sahne canlı kalır | FX | Kırılma kaplaması (shader) | UI-02 FX | O | UI-05 / 4 |
| 38 | `03_Faz_3/3.3_Hikaye/02_Saniye_Ani_Demon_King.png` | R20 | aynı | Halkın donmuş anı parçaları: cam içi sahne bir render-texture maskesi ister | FX | Cam içi parça dokuları (az sayıda) | 37 | Y | UI-05 / 4 |
| 39 | `03_Faz_3/3.3_Hikaye/03_Pencere_Heroine.webp` | R21 | `ParentWindowState`, HUD | Modal yok; yalnız HUD + altyazı + boss barı; oyuncu kontrolü sürer | PRG FX | — | R02 boss barı | O | UI-05 / 4 |
| 40 | `03_Faz_3/3.3_Hikaye/04_Pencere_Demon_King.webp` | R21 | aynı | aynı | aynı | — | 39 | O | UI-05 / 4 |
| 41 | `03_Faz_3/3.3_Hikaye/05_Ikinci_Karar_Insan.png` | R22 | `StoryPanelUI.ShowChoice`, `RouteFlow`, `RouteChapter.asset` | Anlatı paneli, eşit ağırlıklı iki seçim, ayrı onay, "Bu seçim geri alınamaz."; callback bir kez | PNL BTN MOD FX | Anlatı sahnesi resmi (§4.2) | Karakter kanonu | O | UI-05 / 4 |
| 42 | `03_Faz_3/3.3_Hikaye/06_Ikinci_Karar_Iblis.png` | R22 | aynı | aynı | aynı | Anlatı sahnesi resmi | 41 | O | UI-05 / 4 |
| 43 | `03_Faz_3/3.3_Hikaye/07_Reddedilen_Yari_Insan_Rotasi.png` | R23 | `StoryPanelUI.ShowMessage(finalBossIntroTitle, …, "Devam")` | Başlık + metin + tek Devam; boss barı girişte yok; logo ve alt başlık zorunlu değil | PNL BTN FX | Sahne resmi veya canlı ikili kadraj (K-04) | Form modelleri | Y | UI-05 / 4 |
| 44 | `03_Faz_3/3.3_Hikaye/08_Reddedilen_Yari_Iblis_Rotasi.png` | R23 | aynı | Roller ve enerji tarafı gerçekten değişir | aynı | Sahne varyantı | 43 | O | UI-05 / 4 |
| 45 | `03_Faz_3/3.3_Hikaye/09_Son_Kimsenin_Cocugu.png` | R24 | `StoryPanelUI.ShowMessage(…, "Son")` | Tek Son; otomatik kapanma yok; erken açılma yok | PNL BTN | Son resmi 1 | Karakter kanonu | O | UI-05 / 4 |
| 46 | `03_Faz_3/3.3_Hikaye/10_Son_Secilmis_Yol.png` | R24 | aynı | aynı | aynı | Son resmi 1 | 45 | O | UI-05 / 4 |
| 47 | `03_Faz_3/3.3_Hikaye/11_Son_Kimsenin_Silahi.png` | R24 | aynı | aynı | aynı | Son resmi 1 | 45 | O | UI-05 / 4 |
| 48 | `03_Faz_3/3.3_Hikaye/12_Son_Varis.png` | R24 | aynı | aynı | aynı | Son resmi 1 | 45 | O | UI-05 / 4 |
| 49 | `03_Faz_3/3.3_Hikaye/13_Iki_Yari_Tek_Kader.webp` | — (isteğe bağlı) | — | **Zorunlu ekran değil** (şartname §5); Form Seçimi ve gerçek rota esas. Yalnız 3.7-04 "hikâye kararı" modal stilinin referansı | MOD | — | — | — | Uygulanmaz (UI-07'de referans) |
| 50 | `03_Faz_3/3.4_Duraklatma/01_Savas.webp` | R09 | `TempoPausePanel`, `PauseManager`, `SealBoonRun` | Mevcut Koşu, Armağanlar, Olgunluk; koşuyu terk kritik onayı (bugün iki tık) | PNL CRD SCR BTN MOD | (14 ile ortak) | 14 | Y | UI-04 / 2 |
| 51 | `03_Faz_3/3.4_Duraklatma/02_Hub.webp` | R09 | aynı | Yalnız form/can + dört eylem | PNL BTN | — | UI-02 | D | UI-03 / 0 (kit pilotu) |
| 52 | `03_Faz_3/3.5_Ayarlar/01_Goruntu.webp` | R25 | `TempoSettingsPanel` (4 sekme hazır), `TempoSettings` | Sağ bağlamsal önizleme, sabit footer, kritik ekran değişiminde güvenli geri dönüş (K55, K52) | PNL TAB SCR BTN MOD | Kalite önizleme görüntüleri (oyundan yakalama) | UI-02 | O | UI-03 / 0 |
| 53 | `03_Faz_3/3.5_Ayarlar/02_Ses.webp` | R25 | aynı | Kategori kaydırıcıları, önizleme; desteklenmeyen kategori gösterilmez | aynı | — | 52 | O | UI-03 / 0 |
| 54 | `03_Faz_3/3.5_Ayarlar/03_Oynanis.webp` | R25 | aynı | Yoğunluk ayarları (sarsıntı, parlama, glitch, hitstop, sinematik). Görseldeki "Neon ve glitch" adı yeni yönle çelişiyor (karar K-10) | aynı | — | 52 | O | UI-03 / 0 |
| 55 | `03_Faz_3/3.5_Ayarlar/04_Kontroller.webp` | R25 | `TempoKeybinds`, `TempoKeybindRules` | Klavye şeması önizlemesi; dinleme, çakışma, sabit tuş durumları (K56) | aynı KBD | Klavye şeması (kodla çizilir) | 52 | Y | UI-03 / 0 |
| 56 | `03_Faz_3/3.6_Ogretici/01_Temel_Savas.webp` | R13 | `TempoPediaTrials` | DENE Parry 3/3; gerçek input ve sayaç | PNL PRG KBD | — | 20 | O | UI-04 / 5 |
| 57 | `03_Faz_3/3.6_Ogretici/02_Ayaz_Egitim.webp` | R26 | `TrainingArea` (451) | Sekiz form şeridi, temiz seri; M01 | PNL PRG KBD | — | UI-02 | O | UI-05 / 5 |
| 58 | `03_Faz_3/3.6_Ogretici/03_Olcu_Vurgu.webp` | R01 + `CombatCallout` | `ComboPatternTracker`, `CalloutRules` | Ölçü/Vurgu öğretici kartı (M15); bugün yalnız callout duyurusu. Yeni öğretici akışı icat edilmez; mevcut olaylara bağlı kart | PNL KBD ICN | — | UI-03 HUD | O | UI-05 / 5 |
| 59 | `03_Faz_3/3.6_Ogretici/04_Alistirma_Tamam.webp` | R13 | `TempoPediaTrials`, K60 | Tamamlandı olayı bir kez; yankı çözülme efekti | NTF FX | — | 56 | D | UI-04 / 5 |
| 60 | `03_Faz_3/3.7_UI_Bilesenleri/01_Panel_Cerceve.webp` | Ortak | `TempoUITheme`, `AtelierKit`, `ModalUIRuntimeUtility` | 6 panel ailesi, modüler köşe/kenar/ayırıcı, astral süs | PNL | §4.3 | — | O | UI-02 |
| 61 | `03_Faz_3/3.7_UI_Bilesenleri/02_Dugmeler_Kontroller.webp` | Ortak | `TempoButtonFX`, `ButtonJuice`, `AtelierKit.Act/Chip` | 5 buton türü × 7 durum, sekme, kaydırıcı, aç/kapa, değer seçici, onay kutusu, tuş atama, kaydırma çubuğu | BTN TAB KBD | — | — | Y | UI-02 |
| 62 | `03_Faz_3/3.7_UI_Bilesenleri/03_Tooltip_Bilgi_Kartlari.webp` | Ortak | (yok) | Genel tooltip yok: basit, eşya, armağan, yetenek, karşılaştırma, koşul kartları; terim bağlantısı | TIP | — | — | O | UI-02 |
| 63 | `03_Faz_3/3.7_UI_Bilesenleri/04_Modal_Onay.webp` | Ortak | `ModalUIManager` | Standart, kritik (güvenli varsayılan Vazgeç), maliyet, engel, hikâye kararı | MOD | — | — | O | UI-02 |
| 64 | `03_Faz_3/3.7_UI_Bilesenleri/05_Bildirim_Durum.webp` | Ortak | `CombatCallout`, `HubNoticeUI`, `LootPopup` | Toast ailesi, 9 durum rozeti, segmentli/elmas/halka/çizgi ilerleme | NTF PRG ICN | Semantik ikonlar | — | O | UI-02 |
| 65 | `03_Faz_3/3.7_UI_Bilesenleri/06_Glitch_Displacement.webp` | Ortak | (UI'da yok; dünyada `AstralGlitch` shader'ı) | 6 efekt ailesi, 2 anahtar kare dizisi, 4 yoğunluk | FX | — | Ayarlar (yoğunluk) | Y | UI-02 |
| 66 | `03_Faz_3/3.8_Developer_Mode/01_Genel.webp` | R27 | `DevModeRoot`, `DevGui`, `Categories/DevGeneral*` | Görsel dil; üst durum çubuğu, sol navigasyon, alt olay kaydı | PNL TAB | Monospace font | K-08 | O | UI-06 / 1 |
| 67 | `03_Faz_3/3.8_Developer_Mode/02_Karakter_Savas.webp` | R27 | `Character/*`, `DevCombatCategory` | Override tablosu, görsel doğrulama anahtarları; siluet gerçek hurtbox değildir | PNL TAB | — | 66 | O | UI-06 / 2 |
| 68 | `03_Faz_3/3.8_Developer_Mode/03_Dusman_Karsilasma.webp` | R27 | `Encounter/*`, `DevBossesCategory` | Hamle zaman çizelgesi (oranlar düzeltilir), tehdit tablosu | PNL TAB | — | 66 | O | UI-06 / 2 |
| 69 | `03_Faz_3/3.8_Developer_Mode/04_Ilerleme_Dunya.webp` | R27 | `Progression/*` | Sabit zar, salt önizleme, sonuç kartı | PNL TAB | — | 66 | O | UI-06 / 3 |
| 70 | `03_Faz_3/3.8_Developer_Mode/05_Telemetri_Gorsel_Debug.webp` | R27 | `Telemetry/*` | Kare süresi grafiği, P50/P95/P99, ölçülemedi durumu | PNL TAB | — | 66 | O | UI-06 / 3 |

**Yardımcı referanslar** (`04_Ek_Referanslar/`): `Perk_Agaci_Bilesik_Referans.png` 2 numaralı satırın bileşik kuralıdır; `Nabiz_Insan_Islevsel_Varyant.png` bağımsız kabul değildir, 25 numaralı satırda işlevsel düzen için yalnız karşılaştırma amaçlı bakılır; `Heroine_Karakter_Kirpimi.png` ekran değildir. **Eski oyun ekranları** (`05_Eski_Oyun_Ekranlari/`, 14) 9 Aralık durumudur; yukarıdaki "eksik" sütunu bugünkü koda göre yazıldı, eski görüntüye göre değil.

### 2.4 Konseptler arası çelişkiler (şartnameye göre çözüldü)

| Çelişki | Çözüm |
|---|---|
| HUD konsepte göre dört farklı yerleşimde (Faz 1-03 sol alt büyük kılıç; Faz 1-04 sol üst; Faz 2-06 dikey liste; Faz 2-07 alt şerit) | Şartname §2.2: sol üst ayrı Can + Tempo, alt sol Nabız, alt orta Ölçü, alt sağ yetenek. **Boss düzeni ortak nihai düzen.** Diğer görsellerin HUD'u kanon değil. |
| Dükkân konseptinde terazi tüccarın masasında küçük bir dekor | Kullanıcı kararı: terazi işlevsel. Küçülür ama satın alma uygunluğuna ve dengelenmeye tepki verir. |
| Perk Ağacı konsepti eski arama, filtre ve lejantı göstermiyor | Şartname §2.1 filtre, arama, plan ve favoriyi istiyor; eski işlevler korunur, sağ veya sol panelde katlanabilir. |
| Faz 3 tipografisi tamamen serif; Art Bible §11 "Chakra Petch + Inter korunur, arayüzün yeniden tasarımı önerilmez" diyor | Art Bible §11 Faz 1–3 konsept kapanışından önce yazılmış. **Kullanıcı kararı gerekli** (K-03). |
| Romantik diyalog görselinde altın dekor | Şartname: ametist; görsel yazılı kararın yerine geçmez. |

---

## 3. Ortak UI mimarisi önerisi

Temel ilke: **mevcut runtime uGUI kalır.** Yeni bir paket (DOTween, UI Toolkit vb.) eklenmez; proje paketleri ve ayarları değişmez. Her öneri mevcut bir sınıfı ya genişletir ya da açıkça değiştirir. Eski parça, yerini alan parça çalışınca aynı pakette kaldırılır.

### 3.1 Tasarım token'ları

- `TempoUITheme` statik cephe olarak kalır (74 dosya ona bağlı). Değerleri `Resources/UI/TempoUIThemeAsset` (ScriptableObject) içinden okur: renk, tip ölçeği, boşluk, yarıçap, süre, font varlıkları, çerçeve malzemesi. Varlık yoksa bugünkü sabitler varsayılan kalır.
- `AtelierKit`'in 16 rengi `TempoUITheme` takma adlarına indirilir (`AtelierKit.Gold => TempoUITheme.FocusGold` gibi). Böylece tek palet kalır.
- **Renk rolleri** (şartname §1): `Bg0 #0A0A0A`, `Panel`, `PanelRaised`, `Line`, `TextBright` (fildişi), `TextMuted`; anlam renkleri `Info/Tempo` (camgöbeği), `Focus/Reward` (altın), `Danger/Demon` (kırmızı), `Human` (fildişi-gümüş), `Astral` (mor); ağaç renkleri Dash/Parry/Cadence/Overdrive/İnsan/İblis; durum renkleri Başarı/Uyarı/Kilitli/Devre dışı. Art Bible paleti (`#0A0A0A #292929 #8B5CF6 #22D3EE #EF4444`) taban olarak korunur; altın ve fildişi eklenir. Konsept görsellerinden ölçülen yaklaşık değerler başlangıçtır; nihai değerler kontrast testinden sonra yazılır (gövde metni koyu mor zemin üstünde en az WCAG AA).
- **Tip ölçeği (1080p):** Başlık 64, Bölüm 30, Menü öğesi 32, Gövde 22, Yardımcı 18, Dipnot 15. Ölçek, `CanvasScaler 1920×1080 match 0.5` sözleşmesiyle aynı kalır.
- **Boşluk ve ölçek:** 4 tabanlı ızgara (4/8/12/16/24/32/48). Panel iç boşluğu 24; kart arası 12.
- **Süreler** şartname §1'deki aralıkların ortasından başlar: hover 110, sekme 140, menü 200, tepki 200, işlem 500, faz 700 ms; tooltip gecikmesi 300 ms.
- Renkler semantik ad olmadan kullanılmaz; yeni koddaki `new Color(` literali derleme sonrası grep sayımıyla izlenir (hedef: yeni dosyalarda 0).

### 3.2 Tipografi ve font varlıkları

- TTF'den çalışma anında dinamik atlas üretimi yerine **önceden üretilmiş statik TMP SDF varlıkları** kullanılır: Türkçe karakter seti (İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü â î û) ve gerekli noktalama önceden bulunur. Dinamik yedek atlas yalnız beklenmeyen glifler için kalır.
- Rol eşlemesi: **Display/Heading** serif (konseptlerin dili, lisans kararı K-03), **Body** okunur gövde (Inter korunabilir veya serif gövde; K-03), **Mono** Developer Mode ve kaydı için.
- Büyük harf dönüşümünde Türkçe kural uygulanır (`ToUpper(new CultureInfo("tr-TR"))`). Örnek tuzak: "İNSANI SEÇ", "DÜŞTÜ".
- Sabit font asset yolu `Resources/Fonts/` altında kalır. `TempoUITheme.GetFont(role)` imzası değişmez.

### 3.3 Panel, çerçeve, buton ve seçim durumları

- **Panel aileleri** (3.7-01): Ana, Alt, Anlatı, Kompakt, Başarı, Kritik. Hepsi tek `TempoFrame` bileşeni ve bir `FrameStyle` kaydıyla kurulur. Stil kaydı kenar rengi, köşe tipi (kesik, dikenli, L süs), süs sprite'ları ve doku içerir.
- **Çerçeve çizimi önerisi (risk alıyorum):** çerçeveler 9-slice PNG yerine tek bir `TempoUI/Frame` SDF shader'ıyla çizilir. Shader parametreleri: kenar kalınlığı, köşe kesiği, iç doku, kenar ışığı, damar akışı ve **kırılma yoğunluğu**. Konseptteki dikenli köşe, kanatlı tepe ve elmas gibi süsler ayrı küçük sprite olarak çerçeveye iliştirilir.
  - *Neden:* sonsuz çözünürlük (21:9 ve 5:4'te bozulmaz); İnsan, İblis, Karma, altın ve kritik varyantları tek malzemeyle gelir; Glitch & Displacement aynı shader'ın parametresi olur, ayrı efekt katmanı gerekmez; atlas boyutu küçük kalır.
  - *Risk:* sonuç fazla "temiz" ve vektörel görünebilir; konseptlerin el boyası metal hissi kaybolabilir. Önlem: grenli taş/metal dokusu ve süs sprite'ları ressamca üretilir, shader yalnız iskeleti çizer. UI-02'nin ilk dilimi bu kararı tek panelde ölçer (§7). Tutmazsa 9-slice'a dönüş tek malzemenin değişmesidir.
- **Buton türleri** (3.7-02): Birincil (altın), İkincil (çelik), Kritik (kırmızı), İkonlu, Menü (elmas imleçli). **Durumlar:** Normal, Hover, Klavye odağı, Seçili, Basılı, Devre dışı, Kilitli.
  - `TempoButtonFX` + `ButtonJuice` → **`TempoSelectableVisual`** (tek durum makinesi). Unity `Selectable` geçişlerini kullanmaz, kendi durumunu shader parametresine ve süslere yazar.
  - Odak ve hover görsel olarak ayrıdır (odak altın, hover mor ışık). Kilitli durum metin ve ikon taşır, yalnız renk taşımaz.
- **Sekme** (`TempoTabs`): yamuk uçlu; aktif altın + alt elmas; Q/E veya gerçek binding ipucu; sekme geçişi ödül animasyonunu tekrar etmez.
- **Kart ve satır** (`TempoCard`): ikon yuvası, başlık, alt satır, sağ değer, durum rozeti (aktif/aday/kilitli/mühürlü/kuşanılan/yeni). Seçili = altın çerçeve + sol elmas; kuşanılan = camgöbeği; nadirlik renk ve ikonla bağımsız gösterilir.
- **Sabit CTA şeridi** (`TempoActionBar`): maliyet, bakiye sonrası ve ana eylem. Liste kayarken yerinde durur.

### 3.4 Glitch & Displacement ve hareket sistemi

- **Tek kapı:** `UIFractureDirector` kurulur. Savaştaki `VFX/ImpactDirector` "darbe hissi tek kapıdan" ilkesinin UI karşılığıdır. UI'da kırılma, yankı, displacement ve rezonans efektlerini yalnız bu sınıf başlatır. İsteği olay türüyle alır (`Interaction`, `Event`, `Cinematic`), ayarlardaki yoğunluk çarpanını ve "azaltılmış hareket" seçeneğini uygular, savaş sahnesinde üst sınırı düşürür, aynı anda çalışan efekt sayısını sınırlar.
- **Altı efekt ailesi** (3.7-06) shader parametreleri ve küçük parça sprite'larıyla çizilir:
  - Astral Kırılma: Voronoi/çatlak maskesi.
  - Displacement: kenar parçalarında UV kayması + yalnız kenarlarda kromatik ayrışma.
  - Zamansal Yankı: 2–3 düşük alfa kopya.
  - Enerji Akışı: kenar boyunca gradyan kaydırma.
  - Kristal Parçalanma: 5–8 parça sprite'ı + hafif parçacık.
  - Rezonans: SDF halka.
- **Dört yoğunluk:** I Ambient (yalnız menü atmosferi), II Interaction, III Event, IV Cinematic. Her efekt Başlangıç → Gelişme → Zirve → Sönüm eğrisini izler.
- **Yasaklar:** teknolojik scanline, sürekli titreşim, yüz/metin/HUD/telegraf üstüne binen bozulma yok. Savaşta Event yoğunluğu en fazla II'nin üst sınırında kalır.
- **`UITween`** (yeni, küçük, paket dışı): unscaled zaman varsayılan, iptal edilebilir tutamak, **nesil sayacı** (yeni seçim eski tween'i geçersiz kılar, eski callback çalışmaz), panel kapanınca toplu iptal. Bugünkü elle `Update/Lerp` desenleri dosya dosya buna taşınır.
- Hareket anlamı şartname §1'deki gibi: seçim ince ışık, erişim damar, başarı bütünleşme, kayıp sönme, tehlike sınırlı kırmızı. **Sonuç önce sistemde kesinleşir**, animasyon yalnız gösterir; animasyonu atlamak aynı sonucu verir.

### 3.5 Tooltip ve Obsidian usulü terim bağlantıları

- Tek `TooltipService` olur. Aynı anda tek etkin tooltip; zincirleme açılmaz; 300 ms gecikme; fare **ve** klavye odağıyla açılır; savaşta nişanı engellemez. Savaş sırasında tooltip yalnız pause ve paneller içinde açılır.
- **Terim köprüsü:** metinlerde TMP `<link="term:denge-hasari">denge hasarı</link>` etiketi kullanılır. Terim rengi ve alt işareti token'dan gelir. Kısa açıklama tooltip'te, uzun ayrıntı TempoPedia'da olur.
  - *Önerim:* terim sözlüğü yeni bir veri dosyası değil, **`TempoPediaCatalog`'un Mekanikler kategorisinden beslenir.** Böylece tek bilgi kaynağı korunur ve keşfedilmemiş/spoiler kuralları (`TempoPediaRules`) aynen uygulanır. Kullanıcının Obsidian köprüsü isteği burada TempoPedia ile doğal olarak birleşir.
- Kart tipleri (3.7-03): basit, eşya, armağan, yetenek, karşılaştırma, koşul. Hepsi `TempoCard` + `TempoFrame` varyantıdır.

### 3.6 Modal, bildirim ve ilerleme

- **Modal** (`TempoModal`): beş tür (standart, kritik, maliyet, engel, hikâye kararı). Kritikte varsayılan odak **Vazgeç**'tedir. Altında `ModalUIManager.TryOpenModal/Release` sözleşmesi aynen kullanılır. Arka plan karartma ve bulanıklaştırma tek bileşendir.
- **İki aşamalı karar deseni** (`CommitGuard`): Form Seçimi, Romantik seçim, İkinci Büyük Karar ve Plak açma için ilk girdi "aday", ikinci ayrı girdi "onay". Callback tek sefer çalışır; çift tık kalıcı seçim yapmaz. K24'ün çift tıkla perk alımı bu desene **girmez** (bilinçli istisna, korunur).
- **Bildirim** (`TempoToast`): başarı, kaynak, başarısızlık, defter, uyarı, yeni alıştırma. Gerçek olay ve gerçek süre kullanılır. `HubNoticeUI` kuyruğu ve `CombatCallout` bütçe kuralları korunur, yalnız görünüşleri ortak bileşene geçer. `SealBoonView` IMGUI kartı da buraya taşınır.
- **İlerleme** (`TempoProgress`): segmentli, elmas sayaç, halka (süre/cooldown), çizgi. Tempo kılıcı bu ailenin dışında kalır; özgün bileşendir.

### 3.7 İkon kütüphanesi

- İkonlar **mevcut SO alanlarına** bağlanır: `ItemSO.icon`, `WeaponSO.icon`, `RewardDefinitionSO.icon` (data-driven-content kuralı). Yeni içerik sözleşmesi icat edilmez.
- SO'su olmayan aileler (eylem, Nabız jetonu, Mühürdar, armağan, yemin, stat, sistem) için tek `UIIconCatalog` varlığı kullanılır. Anahtarlar kalıcı kimliklerdir: `PulseTokenId`, `BoonId`, `Sealkeeper`, `WeaponIds`, eylem enum'ları.
- **Perk ikonları üretilmez:** 174 perk için `PerkGlyphFactory` prosedürel glifleri korunur, yalnız taş/mürekkep shader'ıyla giydirilir. Perk başına görsel üretmek gereksiz maliyettir ve mevcut güçlü bir sistemi bozar.
- Eksik ikon her zaman **görünür yer tutucu** olur (ad baş harfi + nadirlik çerçevesi). Boş Image veya sahte ikon kullanılmaz.

### 3.8 9-slice, sprite atlas ve malzeme yaklaşımı

- **Atlaslar** (Unity `.spriteatlas`, paket gerektirmez):
  - `UI_Core`: süsler, köşeler, mikro ikonlar, rozetler.
  - `UI_Icons_Items`, `UI_Icons_Weapons`, `UI_Icons_Combat`: eylem, jeton, Mühürdar, armağan.
  - `UI_Hearts`: kalp ve zincir kaplaması.
  - Kılıç Tempo PNG'leri bugünkü `Resources` yolunda ve `Sprite.Create` yüklemesinde kalır (Multiple-slice tuzağı ve kullanıcı varlığı); taşınmaz.
- **Malzeme:** tek `TempoUI/Frame` (SDF çerçeve + kırılma), tek `TempoUI/Glyph` (ikon tint, kilitli/devre dışı desatürasyon, mürekkep/taş varyantı). Malzeme örnekleri `MaterialPropertyBlock` yerine paylaşılan malzeme + vertex rengi/UV kanalıyla ayrışır; amaç batching'i korumak (uGUI MPB desteklemez).
- **9-slice** yalnız shader ile çizilemeyen ressamca parçalarda kullanılır (parşömen, kalp barı uçları).
- `Shader.Find` ile çalışma anında yüklenen yeni shader'lar `TempoBuild.ShaderKeeps` listesine eklenmelidir (CLAUDE.md build kuralı).

### 3.9 Responsive yerleşim

- Tasarım tabanı 1920×1080, `CanvasScaler match 0.5`. CanvasScaler beş yerde kopya; tek `TempoCanvasFactory` ile kurulur.
- **Güvenli çerçeve kuralı:** 21:9'da içerik 16:9 genişliğinde ortalanır; arka plan, atmosfer ve HUD köşe öğeleri tam genişliğe yayılır. 16:10 ve 5:4'te dikey boşluk panel içi kaydırmaya akar; CTA sabit kalır.
- Orta kompozisyonlar (halka, terazi, kalp, mühür) `AtelierStage` ile ölçeklenir.
- `ResponsiveSplitLayout` kaldırılır (kullanılmıyor).
- Kabul: K52 ile aynı dört oran.

### 3.10 Klavye odağı, gerçek input ve Esc

- **`TempoScreen` yaşam döngüsü tabanı** (yeni, ince sınıf). Her tam ekran panel bundan türer:
  - `Open()` sırayla `ModalUIManager.TryOpenModal` (gerekiyorsa), `EscapeRouter.Push`, `GamePause.Hold` (gerekiyorsa) çağırır, önceki seçimi kaydeder ve ilk odağı verir.
  - `Close()` bunların tersini yapar, tween'leri iptal eder, `UIScope` aboneliklerini bırakır ve odağı geri verir.
  - Sözleşmeler (CLAUDE.md: `GamePause`, `ModalUIManager`, `EscapeRouter`) değişmez, yalnız tek yerden çağrılır. HubNoticeUI türü abonelik sızıntıları bu desenle yapısal olarak biter.
- **Odak:** her panelin ilk odağı ve açık gezinme kuralı vardır. Skill Tree `Navigation.None` kaldırılır, düğüm grafında yön tuşlarıyla en yakın komşu kullanılır. `EnsureEventSystem` tek yerde toplanır.
- **Esc:** `EscapeRouter`'a "tüket ama kapatma" kaydı eklenir (`PushBlocking`). Form Seçimi, Hikâye kararı ve Savaşın Yankıları Esc'yi tüketir ama işlem yapmaz; alttaki pause yanlışlıkla açılmaz. Bugün bu üç panel kayıtlı değil.
- **Gerçek input:** tüm tuş ipuçları `TempoKeybinds.KeyName(...)`'den gelir (`KBD` bileşeni). Görseldeki E/Q/F harfleri sabit yazılmaz. Gamepad şu an kapsam dışıdır (inputactions'ta binding yok); yine de `Cancel/Submit/Navigate` uGUI aksiyonları üzerinden çalışmaya hazır tutulur.

### 3.11 Olay abonelikleri, callback ve animasyon yaşam döngüsü

- UI yalnız mevcut olaylara ve olgulara abone olur: `TempoManager.OnTempoChanged/OnTierChanged`, `PlayerCombat.On*`, `CombatCore.Facts`, `EnemyBoss.OnPhaseBegan`, `SealBoonRun`, `PulseRingController`. Eşik ve kural UI'da yeniden tanımlanmaz (Tempo 40/70/90 `TempoManager`'da).
- **`UIScope`**: `Subscribe(evt, handler)` kaydı tutar ve `Close`/`OnDisable` anında hepsini bırakır.
- **Callback bir kez:** karar ve satın alma işlemlerinde işlem kimliği (`opId`) tutulur. İkinci tetik, yeni seçim veya sahne değişimi eski callback'i geçersiz kılar.
- **Kapalı ekranda iş yok:** kapalı panelde `Update` çalışmaz (bileşen kapatılır), tween ve parçacık durur.
- Saf mantık (kart sıralaması, karşılaştırma farkı, olgunluk durumu, terim çözümleme, `CommitGuard`, `UITween` nesil kuralı, `UIFractureDirector` bütçesi) **saf sınıf** olarak yazılır ve ilgili harness `SRC` listesine eklenir. Mevcut proje deseni budur ve Unity açmadan doğrulanır.

### 3.12 Developer Mode yaklaşımı

- Kod ve işlev korunur (dokuz kategori, yalıtım, release kilidi, `DevScenarios/DevScenarioApi`). Konsept bir **araç paneli** gösteriyor; oyuncu UI'sı kadar cila gerektirmiyor.
- **Önerim (K-08):** IMGUI kalır, `DevGui` kendi renk ve stil tablosu yerine tema token'larından üretilen bir `GUISkin` ve 9-slice dokular kullanır. Konseptin dört yapısal unsuru eklenir: üst durum çubuğu, sol kategori listesi, sağ inspector ve alt filtrelenebilir olay kaydı.
  - *Neden:* 46 dosya, yaklaşık 12.300 satırı uGUI'ye taşımak UI-06'yı tüm oyun ekranlarından pahalı yapar ve değeri düşüktür. IMGUI release build'e girmiyor; S06 "önce işlevsel, sonra nihai görsel" diyor.
  - *Alternatif:* tam uGUI. Ancak oyun UI'sı bittikten sonra ve ayrı yetkiyle.

---

## 4. Görsel varlık üretim envanteri

### 4.1 Sınıflandırma

| Sınıf | Neler | Not |
|---|---|---|
| **A. Kod ve vektör geometri** | Panel iskeleti (SDF), ayırıcılar, elmaslar, sekme uçları, kaydırıcı, onay kutusu, aç/kapa, kaydırma çubuğu, radar (mevcut `WeaponIdentityChart`), ilerleme aileleri, faz elmasları, boss barı gövdesi, terazi mekanizması, klavye şeması, zaman çizelgesi ve grafik (Dev Mode), mikro ikonlar (kilit, tik, çarpı, uyarı, ok, saat, elmas, sonsuz, arama, filtre) | Mikro ikonlar tek renkli vektör olarak elde çizilebilir (SVG → PNG). Görsel model gerekmez. |
| **B. Prosedürel sprite ve shader** | Çerçeve shader'ı, damar/enerji akışı, kırılma ve displacement, rezonans halkası, yankı hologramı, donma/mercek/duran saat (Donan Saniye), portal girdabı, kalp atımı ışığı, mürekkep izi (`TempoPediaTrace` mevcut), mühür taşı çatlakları (`SealGraphics` mevcut), perk glifleri (`PerkGlyphFactory` mevcut), Tempo dolum maskesi (mevcut) | Mevcut prosedürel güç büyük; yeniden yazılmaz, giydirilir. |
| **C. Görsel üretim modeli gerektirenler** | Süs parçaları (köşe filigranı, kanatlı tepe, astral kristal, anlatı yıldızı), grenli doku (obsidyen, dövme metal, parşömen, taş), kalp madalyonları, malzeme/eşya ikonları, Nabız jetonları, Mühürdar amblemleri, armağan ikonları, yemin amblemleri, savaş tarzı armaları, logo, ana menü arka plan levhaları, anlatı ve son illüstrasyonları | Ayrıntı §4.3. |
| **D. Mevcut varlıklardan yeniden kullanım** | Kullanıcının kılıç Tempo sprite seti (17), `RewardIcons` (4), canlı 3B kahraman ve form malzemeleri, silah modelleri, Hub ve arena sahneleri (dükkân/demirci arka planı olarak bulanık canlı sahne), Asset Lab modelleri, `PerkGlyphFactory`, `SealGraphics`, `WeaponIdentityChart` | Konseptlerdeki boyalı arka planlar ekran resmi olarak kullanılmaz; canlı sahne + vinyet kullanılır. |
| **E. Nihai karakter ve çevre modellerine bağımlı** | Edge'in üç formu (menü, form seçimi, envanter önizlemesi, Reddedilen Yarı), Heroine ve Demon King (karar, Saniye Anı, sonlar), NPC portreleri (Ebe, Elyra, Lilith, Ayaz, Ozan, Silahtar, tüccar), silah ikonları (S36: her silahın özgün modeli), TempoPedia düşman/boss görselleri | Vertical Slice onayı olmadan seri üretim yapılmaz (CLAUDE.md). Bu sınıf geçici yer tutucuyla ilerler. |

### 4.2 Yaklaşım kararları (önerilerim)

1. **Portre ve TempoPedia görselleri 3B render + ressamca son işlemle.** Asset Lab, model, poz ve ışık hazır. Render'a mürekkep/parşömen ya da yağlı boya hissi veren bir son işlem shader'ı uygulanır. Kazanç: canlı modelle **birebir kimlik tutarlılığı**, final model güncellenince tek tuşla yenileme, düzinelerce resim yerine bir hat. Risk: render "oyun içi ekran görüntüsü" gibi durabilir. Önlem: tek bir pilot (Ebe portresi + 1 düşman sayfası) kullanıcı onayına gider.
2. **Ana menü katmanlı ve hibrit:** arka plan levhası (katedral, tutulma, uzak mimari) görsel modelden, Edge canlı 3B modelden, ön plan parçaları ve FX shader'dan. Şartname tek videoya gömülü menüyü reddediyor; bu yaklaşım üç formu tek model ve üç malzemeyle çözer. Edge'in model kalitesi menü ölçeğinde yetersiz kalırsa yedek: formu boyalı karakter katmanı (3 resim).
3. **Anlatı karar ve son ekranları boyalı tek kare:** üç mekânı tek karede birleştiren kompozisyonlar (İkinci Karar) ve dört son 3B'de kurulmaya değmez. 8 illüstrasyon: 2 karar + 2 Reddedilen Yarı + 4 son. Saniye Anı ve Pencere canlı kalır (kontrol oyuncuda; şartname).
4. **Silah ikonları 3B modelden otomatik render** (ikon fırını, Asset Studio hattı). Silah kimliği modelle kilitlenir; S36 her silaha özgün model istediği için ikonlar model işinden sonra yeniden basılır.
5. **Konsept görselleri ekran arka planı olarak kullanılmaz.** Yalnız referans ve kabul karşılaştırması içindir.

### 4.3 Üretim listesi ve tahmini adetler

| Pafta / küme | İçerik | Biçim ve çözünürlük | Varyant | Tahmini adet | Sınıf |
|---|---|---|---|---|---|
| P1 Süs kiti | Köşe filigranı (4 aile: mor dikenli, gümüş, altın ince, kırmızı), kanatlı tepe, astral kristal, anlatı yıldızı, elmas uçlar | Şeffaf PNG, her parça 256–512 px kaynak; pafta 2048×2048 | İnsan/İblis/Karma tonları shader tint ile | 14–18 parça | C |
| P2 Dokular | Obsidyen grain, dövme metal, taş çatlak, parşömen, kırılma maskesi | Döşenebilir 512–1024 px, gri tonlu (tint için) | — | 5 | C (+B) |
| P3 Kalp ailesi | Karma (çift kalp), İnsan (siyah, gümüş kontur), İblis (kızıl, damarlı); mühürlü zincir kaplaması; uyku hâli; HUD küçük sürümleri | Şeffaf PNG, büyük 1024 px (Nabız Odası), HUD 256 px | Atım ışığı shader ile | 3 temel + 2 kaplama + 3 HUD = 8 | C |
| P4 Can barı uçları | Sol madalyon yuvası, orta gövde (9-slice), sağ uç; üç form | Şeffaf PNG 1024×128 kaynak | 3 form | 6–9 | C (+A) |
| P5 Malzeme ikonları | `ItemSO` 24 kayıt | Şeffaf PNG 256 px (liste 64, ayrıntı 160 görünür) | Nadirlik çerçevesi koddan | 24 | C |
| P6 Silah ikonları | 12 normal + 4 ebeveyn + S30 3 silah | 3B render, şeffaf 256 px | — | 19 (üretimde doğrulanır) | D/E |
| P7 Savaş eylem ikonları | Vuruş, Atılma, Savuşturma, Çarpışma, Es (müzikal sus), Vurgu; Savaş Analizi ek eylem ve hata işaretleri | Tek renkli vektör, 128 px; durumlar (normal/aktif/tamam) koddan | — | 6 + yaklaşık 14 | A (gerekirse C) |
| P8 Nabız jetonları | İblis 7 + İnsan 4 (Es ortak) = `PulseTokenId` 11 | Şeffaf PNG 256 px | Kilitli/etkin koddan | 11 | C |
| P9 Mühürdar ve armağan | 4 Mühürdar amblemi (Saat, Örs, Koro, Kuyu) + `BoonId` armağanları (19 kimlik) | Şeffaf PNG 256 px | Nadirlik koddan | 4 + 19 = 23 | C |
| P10 Yemin amblemleri | Gerçek yemin kimlikleri kadar | Şeffaf PNG 256 px | — | 3–6 (koddan sayılacak) | C |
| P11 Savaş tarzı armaları | Savunmacı, Dansçı, Saldırgan, Mesafeci, Çarpışmacı, Fırsatçı | Şeffaf PNG 256 px | — | 6 | C |
| P12 Mühür (skill tree) simgeleri | Dash, Parry, Cadence, Overdrive, İnsan, İblis | Vektör veya PNG 256 px; taş disk prosedürel | — | 6 | A/C |
| P13 Stat ve sistem mikro ikonları | Can, Hasar, Menzil, Aralık, Çarpan, radar eksenleri 6; kilit, tik, uyarı, bilgi, kitap, saat, kum saati, altın, stok, sonsuz, arama, filtre, yıldız, kapı… | Tek renkli vektör 64–96 px | — | yaklaşık 40 | A |
| P14 Logo | TempoBlade logotype (kılıç-I) | Vektör + şeffaf 2048 px | Enerji rengi shader ile (form) | 1 | C → A temizlik |
| P15 Ana menü levhaları | Katedral + tutulma (Karma/İnsan/İblis) arka plan ve orta plan katmanları | 3840×2160, katmanlı (2–3 katman) | 3 form | 3–9 katman | C (E bağımlı) |
| P16 Anlatı illüstrasyonları | 2 İkinci Karar, 2 Reddedilen Yarı, 4 son | 3840×2160 opak; panel alanı boş bırakılır | — | 8 | C (E bağımlı) |
| P17 Portreler | Ebe, Elyra, Lilith, Ayaz, Ozan, Silahtar, tüccar; Heroine ve Demon King gerekirse | 3B render + son işlem, 1024 px büst, şeffaf | 1–3 ifade (yalnız metin gerektiriyorsa) | 7–20 | D/E |
| P18 TempoPedia görselleri | 6 kategori girişleri (kesin sayı katalogdan) | 3B render + mürekkep shader 1024 px | Keşfedilmemiş siluet koddan | katalog kadar (render hattı) | D/E |

**Toplam görsel model işi (C sınıfı, E'ye bağımlı olmayan):** yaklaşık 95–110 tekil görsel (P1–P5, P8–P11, P14). **E'ye bağlı** olanlar (P15–P16 ve gerekirse portreler) yaklaşık 11–17 büyük illüstrasyon; bunlar Vertical Slice ve final model onayından sonra üretilmeli.

### 4.4 OpenAI Image Studio altyapısının kullanımı (öneri; çağrı yapılmadı)

- Doğrudan Studio arayüzü yerine projede hazır olan **`Tools/AssetStudio/imagegen/tb-imagegen.mjs`** kullanılır. Bu araç Studio'nun `node_modules/openai` paketini ve model beyaz listesini (`gpt-image-2.5/2.6-flare/sunburst`) okuyor, **katı bütçe kapısı** (plan başına `ceilingUsd ≤ 7,50`), sıralı çağrı, defter (`ledger`) ve kuru koşu (`estimate`, ücretsiz `run`) sunuyor. Anahtar yalnız süreç ortamından okunuyor; ücretli koşu `--pay` ister.
- **Önerilen hat:**
  1. Her pafta için bir plan JSON yazılır (P1, P3, P5, P8, P9…). Varsayılanlar: `size 1536x1024` veya `1024x1024`, `quality high`, `background transparent` (Studio route'u `transparent`'i PNG ve WebP ile kabul ediyor; `tb-imagegen` şemasında `background` alanı var; şeffaflığın bu betikte uçtan uca çalıştığı **ayrıca doğrulanmalı**).
  2. `refs` ile 3.7 paftaları ve ilgili konsept stil referansı verilir; bir ikon ailesinin ilk görseli `@id` ile sonraki görsellere referans olur (aile tutarlılığı).
  3. Çıktılar `Docs/AssetStudio/...` aday klasörüne iner. Temizleme (kenar alfa, merkezleme, boyut) bir Python betiğiyle yapılır ve kullanıcı onayından sonra `Assets/_Project/Art/UI/...` altına alınır.
  4. `estimate` ile her paftanın maliyeti ücretli koşudan önce kullanıcıya gösterilir.
- **Lisans:** üretilen görseller K53 lisans envanterine "üretim kaynağı + tarih + plan kimliği" ile girer.

### 4.5 Korunanlar

Kullanıcının özgün kılıç Tempo göstergesi (`TempoBladeMeterUI` ve 17 sprite; üretici `gen_tempo_meter_sprites.py`) ve savaş HUD'undaki Tempo paneli korunur. Kılıç silueti, mavi dolum, kademe dairesi ve damarlar yeniden çizilmez, yalnız konumu (sol üst) ve Can şeridinin ayrılması değişir. Kılıç görseli menü logosunda, silah ikonunda, dükkânda ve skill tree'de kullanılmaz. Kullanıcının müziği ve Parry SFX'i korunur.

---

## 5. Uygulama paketleri ve bağımlılıklar

Önerilen sıra korunuyor; değişiklikler gerekçeli. Her paket ayrı yetki ve ayrı commit dizisidir. Her pakette doğrulama kısa tutulur: değişen saf sınıfların harness testleri, `Tools/compile-check.sh` ve paket kabul listesi. Uzun regresyon, soak ve build yalnız UI-07'de ve kullanıcı isterse.

```
UI-02 Tasarım sistemi + HUD çekirdeği
  ├─► UI-03 Ana oyun ekranları (+ Ayarlar ve Hub pause pilotu)
  │     └─► UI-04 Diğer oyun içi ekranlar
  │           └─► UI-05 Menü, diyalog, hikâye, öğretici
  └─► UI-06 Developer Mode (UI-02'den sonra bağımsız; UI-03..05 ile paralel olabilir)
UI-03..06 ─► UI-07 Bütünleşik kabul ve cila
Görsel üretim hattı (P-paftalar) UI-02 kararlarından sonra paralel; E sınıfı Vertical Slice onayına bağlı.
```

| Paket | Kapsam | Bağımlılık | Teslim edilecek başlıca dosyalar | Kısa kabul ölçütleri |
|---|---|---|---|---|
| **UI-02 Ortak tasarım sistemi ve varlıkları** | Token varlığı ve `TempoUITheme` genişletme; `AtelierKit` paletinin indirilmesi; statik TMP font varlıkları; `TempoFrame` + SDF shader; `TempoSelectableVisual`; `TempoTabs`, `TempoCard`, `TempoActionBar`, `TempoModal`, `CommitGuard`, `TempoToast`, `TempoProgress`, `TooltipService` + terim bağlantısı; `UITween`; `UIFractureDirector`; `TempoScreen` + `UIScope`; `TempoCanvasFactory` + katman tablosu; `EscapeRouter.PushBlocking`; `UIIconCatalog`. **HUD çekirdeği dilimi:** `HeartHealthView` (Can, 3 form) ve `BossHealthBar` (faz elmasları). Kaldırma: `ResponsiveSplitLayout`, `ButtonJuice` (yerine `TempoSelectableVisual`), kopya `EnsureEventSystem` ve CanvasScaler blokları. | K-02, K-03 kararları; P1–P3 paftalarının ilk sürümü (yer tutucuyla başlanabilir) | `Scripts/UI/Kit/*` (yeni), `Scripts/UI/Theme/TempoUITheme.cs`, `Resources/UI/TempoUIThemeAsset.asset`, `Resources/Shaders/TempoUIFrame.shader`, `TempoUIGlyph.shader`, `Resources/Fonts/*SDF.asset`, `Scripts/UI/Hud/HeartHealthView.cs`, `BossHealthBar.cs`; saf sınıflar ve harness testleri; `TempoBuild.ShaderKeeps` güncellemesi | Bileşen galerisi (Editor menüsü, sahneyi kendiliğinden kaydetmeyen) 3.7'nin altı paftasındaki tüm durumları üretir. Odak ve hover ayrı görünür. Kritik modalde varsayılan Vazgeç. Tooltip klavyeyle açılır, zincirlenmez. Tween iptali ve tek callback harness'te geçer. Can tek havuz, current/max doğru, form değişiminde kalp değişir. Boss barında gerçek HP ve faz elmasları var, normal savaşta görünmez. Tempo kılıcı değişmeden çalışır. Yeni kodda renk literali yok. `compile-check` 0 hata. |
| **UI-03 Ana oyun ekranları** | Pilot: Hub duraklatma (51) ve Ayarlar (52–55; yoğunluk ve azaltılmış hareket UI-02 FX'in ayarı). Ardından savaş HUD'unun tamamı (3, 4, 13: Ölçü ikonları, Nabız, yetenek, yoldaş, öncelik alanları), Altı Mühür ve Perk Ağacı (1, 2; S10 plan modu kararına göre), Dükkân (5, 6), Demirci (7–9), Envanter üç sekme (10–12). | UI-02; P5/P6/P7/P8 ikonları (yer tutucuyla başlayabilir); S10 ve K-06 kararları | `TempoPausePanel`, `TempoSettingsPanel`, `OlcuNabizHUD`, `TempoBladeMeterUI` (yalnız Can şeridinin ayrılması ve konum), `SkillTree/*`, `ShopUI`, `BlacksmithUI`, `StatsPanel` → `InventoryPanel` (sekmeli), `WeaponIdentity/*`; `AtelierKit` sadeleşmesi | Her ekran 1920×1080 ve 21:9/16:10/5:4'te okunur; CTA sabit, liste bağımsız kayar; gerçek tuş ipuçları; satın alma, dövme ve kuşanma yalnız gerçek işlemden sonuç gösterir; +9 kaybı, sınırsız stok, yetersiz altın, kuşanılan ↔ aday ayrımı; K24 çift tık korunur; skill tree klavyeyle gezilir. Eski stil kodu (`TempoMenuStyler` taraması bu ekranlarda) kaldırılmış. |
| **UI-04 Diğer oyun içi ekranlar** | Mühürdar kapı kartı ve armağan bildirimi IMGUI'den uGUI'ye (14, 15; `SealBoonView.OnGUI` kaldırılır); savaş pause'u NEFES AL. ve Olgunluk (16, 50); Kalıp Defteri (17); TempoPedia (18; M20 adı); Donan Saniye (19); DENE (20, 56, 59); Savaşın Yankıları (21–23; S27 ayrı satır); Nabız Odası (24–27). | UI-03 (HUD ikonları, pause pilotu); P8/P9/P11; K-07 | `SealBoonView` → `SealDoorCard` + `BoonToast`, `TempoPausePanel`, `KalipDefteriPanel`, `TempoPedia/*`, `DonanSaniye.cs`, `TempoPediaTrials`, `RunReport/*`, `NabizOdasiPanel` | Kapı seçimi ödül vermez, kazanım oda temizlenince; T0–T3 bilgi eşikleri; K59/K60/K63 davranışı aynı; Nabız 3/5 sınırı, Kaydet/Vazgeç, plak tüketimi onaylı ve kalıcı; rapor nominal/engellenen/gerçek kaybı ayırır; sekme tekrarı kazanım animasyonu oynatmaz; kalıcı yeniden açılışta tekrar ses yok. |
| **UI-05 Menüler, diyalog, hikâye, öğretici** | Form Seçimi (28; aday + ayrı onay, Esc tüketilir); ana menü üç form (29–31); diyalog beş sunum tek bileşen (32–36); Saniye Anı ve Pencere altyazı ve FX (37–40); İkinci Karar, Reddedilen Yarı, dört son (41–48; `StoryPanelUI` yeniden giydirilir); Ayaz eğitimi ve Ölçü/Vurgu öğretici kartı (57, 58). | UI-02/03; P14–P17; K-04 (illüstrasyon ve portre yolu); E sınıfı varlıklar yer tutucuyla | `FormChoiceUI`, `Theme/TempoMenu*` → `MainMenuScreen`, `NpcDialoguePanel`, `IliskiBubble`, `SecondMoment` (yalnız sunum), `StoryPanelUI`, `TrainingArea` (sunum) | Ana menü kayıttaki formu gösterir, kaydı değiştirmez; diyalogda gizli ilişki ve spoiler ifşa edilmez; romantik ve karar seçimleri iki aşamalı, callback bir kez; ilk ebeveyn Pencere'de öldüyse ikinci karar atlanır; Reddedilen Yarı girişinde boss barı yok; sonlar gerçek olaydan sonra açılır, otomatik kapanmaz; metinler `RouteChapter.asset` ile aynı. |
| **UI-06 Developer Mode** | K-08'e göre IMGUI yeniden giydirme: token'dan `GUISkin`, üst durum çubuğu, sol kategori, sağ inspector, alt olay kaydı ve filtre; zaman kontrolü şeridi; S39 (test kaydındaki üç gereksiz silah referansı) bu pakette temizlenir. | UI-02 token'ları; S39 | `DevMode/DevGui.cs`, `DevModeRoot.cs`, kategori çizim kodu (mantık değişmez) | Release kilidi aynı (`release-compile-check` 0 hata, yayın DLL'inde dev tipi yok); normal kayıt parmak izi aynı; dokuz kategori erişilebilir; telemetride ölçülemeyen değer "Ölçülemedi" yazar. |
| **UI-07 Bütünleşik kabul ve cila** | Tüm ekranlarda şartname §7 listesi; dört ekran oranı; azaltılmış hareket; p50/p95 UI maliyeti (S22 bütçesiyle); gerçek Unity build ve smoke (kullanıcı onayıyla); manuel kabul tablosu (M01, M06, M10, M13–M16, M20–M22, K52/K53/K55/K56); kalan eski kodun silinmesi; 3.3-13 varyantının yalnız modal stil referansı olarak kapanışı. | UI-03..06 | Kabul raporu `Docs/design/ui-07-kabul-raporu-*.md`, karşılaştırmalı ekran görüntüleri | PASS/FAIL/BLOCKED ayrı; test edilmeyen PASS sayılmaz; K/M kayıtları korunur, yalnız kanıt eklenir. |

**Önerilen sıradan farklar ve gerekçeler:**
- Kalp Can ve boss barı UI-02'ye alındı: M06 ve M10 en görünür eksikler, Faz 1 HUD sözleşmesinin çekirdeği. Ortak bileşenlerin gerçek veriyle ilk sınavı olur.
- Ayarlar ve Hub duraklatma UI-03'ün başına alındı: en düşük riskli tam ekranlar olarak kitin pilotudurlar. Ayrıca glitch yoğunluğu ve azaltılmış hareket ayarı olmadan UI-02 FX kabul edilemez.
- Mühürdar ve armağan IMGUI'den çıkışı UI-04'ün ilk işi: savaş pause'unun armağan sütunu buna bağlı.
- UI-06, UI-02'den sonra her an yapılabilir; oyuncu ekranlarıyla dosya çakışması yok.

---

## 6. Kullanıcı kararı gerektiren konular

| Kod | Konu | Seçenekler / önerim |
|---|---|---|
| **K-01** | "Mevcut savaş Hub Tempo paneli" ifadesi | Kodda Hub'a özel Tempo paneli yok; Hub'da Tempo yalnız `StatsPanel` beden haritasında. Yorumum: savaş **HUD'undaki** kılıç Tempo paneli kastediliyor. Doğrulayın; Hub'da da gösterilsin isteniyorsa ayrı karar. |
| **K-02** | Can–Tempo ölçek dengesi ve kalp renk eşlemesi | Açık kullanıcı konusu (Faz 1 günlüğü §3.5). Önerim: kalp madalyonu kılıç madalyonunun yaklaşık %70'i, sol üstte üst üste; eşleme İnsan siyah, İblis kızıl, Karma ikisi (kanonla doğrulanacak). UI-02 HUD diliminde iki ölçek gerçek boyutta gösterilip seçilir. |
| **K-03** | Tipografi: serif başlık fontu ve gövde fontu; Art Bible §11 "Chakra Petch + Inter korunur" çelişkisi | (a) Serif başlık + Inter gövde (önerim: okunurluk ve mevcut kodun en az değişimi); (b) tamamen serif (konseptlere en yakın; küçük boyutta okunurluk riski); (c) Chakra/Inter kalsın (konseptlerle uyuşmaz). Font OFL veya ticari lisanslı olmalı, Türkçe glifler doğrulanmalı. Seçim Art Bible §11'e not olarak işlenir. |
| **K-04** | Portre, ana menü ve anlatı görsellerinin üretim yolu | Önerim §4.2: portre ve TempoPedia 3B render + son işlem; menü hibrit; 8 anlatı kartı boyalı. Alternatif: hepsi görsel model (kimlik tutarlılığı riski, daha çok ücretli çağrı). |
| **K-05** | Dükkân tüccarı | Bugün dükkânda karakter yok. Konsept büyük boyalı tüccar gösteriyor. Seçenekler: mevcut bir NPC (ör. Silahtar) 3B render; yeni karakter (kanon ve model işi); tüccarsız, yalnız terazi. |
| **K-06** | İstatistikler: eski beden haritası metaforu | Konsept tabloya geçiyor. Önerim: tablo + solda canlı Edge; beden haritası kaldırılır (proje kuralı: devralınan eski parça tutulmaz). |
| **K-07** | TempoPedia illüstrasyon kapsamı | Tüm girişlere görsel mi, yalnız düşman ve boss mu? Önerim: düşman/boss/silah render, mekanik ve dünya için ikon ve mürekkep süsü. |
| **K-08** | Developer Mode görsel yolu | (a) IMGUI + tema GUISkin + yapısal düzen (önerim); (b) tam uGUI yeniden yazım (yüksek maliyet, ayrı paket). |
| **K-09** | Diyalogda ilişki ilerleme çubuğu | Eski panelde sayısal bağ çubuğu var, konseptte yok. Şartname "görünür gizli puan veya ilişki barı yok" diyor. Önerim: kaldır, yalnız kademe adı kalsın. Onayınız gerekir; mevcut davranış değişir. |
| **K-10** | "Neon ve glitch efektleri" ayar adı | Yeni yön teknolojik glitch değil, büyüsel kırılma. Öneri: "Kırılma efektleri" veya "Astral efekt yoğunluğu". Mevcut `TempoSettings` anahtarı korunur, yalnız etiket değişir. |
| **K-11** | S10 isteğe bağlı plan modu | Karar verilmiş (C) ama uygulanmamış. UI-03'teki Perk Ağacı işine dahil edilsin mi, ayrı mekanik görev mi? Satın alma davranışına dokunduğu için ayrı onay öneririm. |
| **K-12** | `Docs/UIReferences/` klasörü | ZIP izlenmeyen dosya olarak duruyor ve `.gitignore`'da değil. Yanlışlıkla eklenmesini önlemek için `.gitignore` satırı önerilir. Bu analizde değiştirilmedi. |
| **K-13** | Görsel üretim bütçesi ve sırası | Pafta başına `tb-imagegen estimate` çıktısı onayınıza sunulur. Hangi paftalar UI-02 ile paralel üretilsin (önerim P1, P2, P3, P8, P9), hangileri Vertical Slice onayını beklesin (P15–P17)? |
| **K-14** | Gamepad desteği | Inputactions'ta yok. Bu UI dalgasında yalnız "hazır" mimari mi (önerim), yoksa tam destek mi? |

---

## 7. UI-02 için somut uygulama önerisi

**Amaç:** sonraki tüm paketlerin üzerine kurulacağı tek tasarım sistemi ile HUD çekirdeğinin iki eksik parçası (Can, boss barı). Mekanik, ekonomi, denge, kayıt ve sahne değişmez. Sahneye yazan araç yoksa sahne kaydedilmez.

**Önkoşullar:** K-02 (ölçek ve eşleme) ve K-03 (fontlar) kararları. Karar gelmezse UI-02 mevcut Chakra/Inter ve önerilen ölçekle ilerler, fontlar sonra bir varlık değişimiyle döner.

**Dilimler (her biri ayrı commit, sırayla):**

1. **Token ve font temeli**
   - `TempoUIThemeAsset` (ScriptableObject) ve `TempoUITheme` genişletmesi: semantik renkler, tip ölçeği, boşluk, süre.
   - `AtelierKit` renkleri takma ada döner.
   - Statik TMP SDF font varlıkları ve Türkçe glif listesi.
   - Doğrulama: `compile-check`; `Tools/OmurgaHarness` içine küçük saf test (token çözümleme, Türkçe büyük harf).
2. **Yaşam döngüsü ve girdi**
   - `TempoScreen`, `UIScope`, `UITween` (nesil sayacı), `TempoCanvasFactory` + `UILayer` tablosu (mevcut sortingOrder değerleri aynen taşınır).
   - `EscapeRouter.PushBlocking`, tek `EnsureEventSystem`.
   - Saf testler: tween iptali, eski callback'in çalışmaması, Esc yığını ve blocking.
3. **Çerçeve ve durumlar (çerçeve kararının ölçüldüğü dilim)**
   - `TempoUIFrame.shader`, `TempoFrame` + altı `FrameStyle`, `TempoSelectableVisual` (yedi durum), `TempoTabs`, `TempoCard`, `TempoActionBar`.
   - `ButtonJuice` kaldırılır; `TempoButtonFX` yeni bileşene devreder ve kaldırılır.
   - Yer tutucu süs ve dokularla bir editör bileşen galerisi (`TempoBlade/UI/Bileşen Galerisi`, onaylı, sahneyi kaydetmeyen).
   - **Karar noktası:** galeri ekran görüntüsü kullanıcıya gider. SDF çerçeve tutmazsa 9-slice'a dönülür.
4. **Bilgi ve karar bileşenleri**
   - `TooltipService` + terim bağlantısı (`TempoPediaCatalog` Mekanikler kaynağı).
   - `TempoModal` (beş tür) + `CommitGuard`, `TempoToast`, `TempoProgress`, `UIIconCatalog` + görünür yer tutucu.
   - Saf testler: terim çözümleme ve keşif kuralı, `CommitGuard` tek callback, toast kuyruğu.
5. **Kırılma sistemi**
   - `UIFractureDirector` + altı efekt ailesi (shader parametreleri ve parça sprite'ları), dört yoğunluk, savaş tavanı.
   - `TempoSettings`'e yalnız okunan yoğunluk ve azaltılmış hareket köprüsü (ayar arayüzü UI-03'te).
   - Saf test: eşzamanlı efekt bütçesi ve tavan.
6. **HUD çekirdeği**
   - `HeartHealthView` (Karma/İnsan/İblis, tek HP, atım, hasar ve iyileşme tepkisi, form seçiminde bir kez geçiş).
   - `BossHealthBar` (`BossHealth01`, `OnPhaseBegan`, iki faz elması, kısa faz bildirimi; normal savaşta yok).
   - `TempoBladeMeterUI`'nin Can şeridi devre dışı bırakılır, kılıç ve dolum aynen kalır.
   - Saf `HudMath` genişletmesi: current/max, faz elması durumları.
7. **Temizlik**
   - `ResponsiveSplitLayout` silinir.
   - Kopya CanvasScaler ve EventSystem blokları ortak fabrikaya bağlanır.
   - UI dosyalarındaki renk literalleri yalnız bu paketin dokunduğu dosyalarda token'a çevrilir.

**UI-02 kabul ölçütleri (kısa):** bileşen galerisi 3.7'nin altı paftasındaki tüm türleri ve durumları gösterir; odak, hover ve seçili ayrışır; kilitli durum ikon ve metinle okunur; kritik modalde varsayılan Vazgeç; tooltip klavyeyle açılır ve zincirlenmez; kırılma efekti metin ve yüz üzerinde değil, azaltılmış harekette statik; Can ve boss barı gerçek veriyle; Tempo kılıcı davranışı değişmemiş; yeni dosyalarda renk literali yok; `compile-check` 0 hata; eklenen saf testler geçer. Play Mode ve görsel kabul kullanıcıda (izolasyon kuralıyla).

**UI-02'nin bilerek dışında tutulanlar:** ekranların yeniden giydirilmesi (UI-03'ten itibaren), gerçek görsel üretim (paftalar kullanıcı onayıyla ayrı), Developer Mode, mekanik ve ekonomi değişiklikleri, K/M kayıtlarının kapatılması.

---

## 8. Bu analizde yapılmayanlar

- Unity, Play Mode, harness, `compile-check` ve build çalıştırılmadı; mevcut testlerin bugünkü sonucu doğrulanmadı.
- Görsel üretilmedi; `tb-imagegen` dahil hiçbir ücretli veya ücretsiz model çağrısı yapılmadı. Şeffaf arka planın `tb-imagegen` içinde uçtan uca çalıştığı doğrulanmadı.
- Abonelik dengesizlikleri (§1.5) ve bazı runtime ayrıntıları kod okumasından çıkarıldı; çalışma anında gözlenmedi.
- Konsept görsellerinden ölçülen renk, boyut ve piksel değerleri yaklaşıktır.
- Yemin kimlik sayısı ve TempoPedia giriş sayısı kesin sayılmadı; uygulamada koddan sayılacak.
