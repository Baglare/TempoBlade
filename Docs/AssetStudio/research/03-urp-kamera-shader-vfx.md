# 03 — URP, kamera, shader, materyal, VFX ve performans dökümü (Astral Fracture uygulanabilirliği)

Tarih: 2026-11-30 · Dal: `feature/combat-v3` · Unity 6000.6.5f1 · URP **17.6.0** (`Library/PackageCache/com.unity.render-pipelines.universal@2309ae255609/package.json:4`)
Yöntem: Salt okunur dosya incelemesi. Unity Editor, build ve Frame Debugger çalıştırılmadı. FBX üçgen/kemik sayıları geçici bir salt okunur Python FBX ayrıştırıcısıyla (scratchpad) sayıldı.
Etiketler: **DOĞRULANDI** = dosya/kod kanıtı var · **VARSAYIM** = çıkarım; Play Mode veya Frame Debugger ile doğrulanmalı.

---

## 0. Yönetici özeti (ilk okunacak kısım)

1. **KRİTİK — Varsayılan görüntü kipinde post-processing hiç çalışmıyor olabilir (DOĞRULANDI, kod düzeyinde; çalışma anında denenmedi).** `Assets/Settings/UniversalRenderer3D.asset` içinde `postProcessData: {fileID: 0}`. URP 17.6'da `UniversalRenderer.cs:318` → `postProcessEnabled = data.postProcessData != null` ve `UniversalRendererRenderGraph.cs:648` → `applyPostProcessing = cameraData.postProcessEnabled && this.postProcessEnabled`. `postProcessData` alanında `[Reload]` özniteliği yok (`UniversalRendererData.cs:134`), dolayısıyla editör de onu otomatik doldurmuyor. IsoStage perspektif kamerası bu renderer'ı kullanıyor (`IsoStage.cs:293`). Sonuç: `TempoNeonDirector`'ın Bloom/ChromaticAberration/Vignette/ColorAdjustments/LensDistortion/FilmGrain Volume'u (`TempoNeonDirector.cs:377-431`) derinlik kamerasında hiçbir şey çizmiyor. Bunun yanında HDR emisyon da (Hero_Blade 1.8, Hero_Eye 2.5) bloom'suz olarak kırpılıyor. 2D renderer'da `m_PostProcessData` atanmış (`Renderer2D.asset:63`), bu yüzden eski ortografik kipte post işleme çalışır. **Astral Fracture'ın neon/kristal dili Bloom'a dayanıyor; ilk iş bu atamayı yapmak.**
2. **Kamera:** IsoStage kipinde FOV 24°, yaklaşık 32 birim uzaklık, zemine yaklaşık **30° etkin yükseklik** (konsept görsellerden daha alçak). 1080p'de kahraman **ekran merkezinde ~125–140 px**, ekranın üst kenarında ~80–90 px, alt kenarında ~170–190 px boyunda görünür. Bu boyutta 2 px altındaki ayrıntılar (parmaklar, ince kayışlar, küçük zırh vidaları, dokudaki mikro ayrıntı) israftır.
3. **Mevcut modeller bu ekran boyutu için 3–6 kat fazla ağır (DOĞRULANDI):** Kahraman 44,3k üçgen, 23 mesh, 18 malzeme. Düşmanlar 36,8k–83,5k üçgen (Paladin 83,5k), 8–13 mesh, 6–11 malzeme. Hepsinde 52 kemik var. 18 düşmanlı bir odada yalnız düşmanlar ~900k skinned üçgen ve ~200 SkinnedMeshRenderer eder. `TempoNeonShell` her SMR'yi ikinci bir SMR olarak kopyaladığı için (`TempoNeonCharacters.cs:247-266`) tempo yükselince skinning ve draw sayısı ikiye katlanır.
4. **Malzemeler:** Projedeki 106 `.mat` dosyasının tamamı URP **Lit** kullanıyor (guid `933532a4…`). **Hiçbirinde doku yok** (`2800000` referansı 0); hepsi düz renk. Stilize karakter shader'ı (ramp/rim) yok.
5. **Shader'lar:** 5 özel HLSL shader var, hepsi `Assets/_Project/Resources/Shaders/` altında ve hepsi efekt amaçlı (BodyFX, NeonComposite, NeonScreen, NeonShell, StageGround). Yüzey/aydınlatma shader'ı yok. `Assets/_Project/Shaders/` klasörü **yok**. Projede Shader Graph dosyası yok (yalnız TMP'nin kendi grafikleri var).
6. **Glitch dili** global `_TempoNeonParams (I, tier, burst, glitch)` üzerinden çalışıyor. Karakter RT'sini dilimleyen kromatik/kesik efekt (`TempoNeonComposite`) **yalnız eski kipte** devrede. Derinlik kamerası kipinde (varsayılan) glitch yalnız NeonShell vertex dilimleri, UI kaplaması (NeonScreen) ve ModelHitFlash ile görünüyor. Ekran uzayında bir glitch renderer feature yok.
7. **Render Graph zorunlu (DOĞRULANDI):** `RenderGraphSettings.cs:66` → `enableRenderCompatibilityMode => false`. Yeni renderer feature'lar yalnız `RecordRenderGraph` ile yazılabilir.
8. **URP 17.6'da yerleşik bir SSR renderer feature var, ama derlemeye girmiyor (DOĞRULANDI):** `Runtime/RendererFeatures/ScreenSpaceReflectionRendererFeature/` kodu `#if URP_SCREEN_SPACE_REFLECTION` ile sarılı. Bu tanım URP runtime rsp dosyasında yok (`Library/Bee/artifacts/1900b0aE.dag/Unity.RenderPipelines.Universal.Runtime.rsp`). Deneysel kabul edilmeli; ıslak obsidyen zemin için buna güvenme.
9. **Işık ayrımı katmanla yapılıyor (`Light.cullingMask`).** Forward+'a geçilirse URP bu ayrımı garanti etmiyor; editör ipucu Rendering Layers kullanılmasını söylüyor (`UniversalRenderPipelineLightUI.Skin.cs:24-25`). Bu yüzden Forward+ geçişi ışık düzenini yeniden kurmayı gerektirir.
10. **Gölgeler büyük olasılıkla fiilen kapalı (VARSAYIM).** İki directional ışık var: `Iso3DLight` (1.1, gölgesiz, `Iso3DCamera.cs:66-74`) ve arena güneşi (0.9, Soft, `Iso3DArena.cs:283-288`). `RenderSettings.sun` boş (`Gameplay.unity:40 m_Sun: {fileID: 0}`), dolayısıyla URP en parlak directional ışığı ana ışık seçer: gölgesiz `Iso3DLight`. Üstelik karakterler güneşin culling mask'ında olmadığı için ondan gölge düşürmez. Frame Debugger ile doğrulanmalı.

---

## 1. Kamera kurulumu ve ekran boyutu → model ayrıntı bütçesi

### 1.1 Kamera düzenleri (DOĞRULANDI)

| Kip | Kamera | Renderer | Ayar | Kaynak |
|---|---|---|---|---|
| Ana kamera (Cinemachine) | Ortografik, size **8** | Renderer2D (index 0) | IsoStage açıkken `cullingMask = 0`, hiçbir şey çizmez | `Gameplay.unity:2743` (CM Lens OrthographicSize 8), `Gameplay.unity:3826-3827`, `IsoStage.cs:217` |
| **IsoStage (varsayılan)** | Perspektif, `fieldOfView = 24`, `zoom = 0.85`, `extraPitch = 5`, `tierZoom = {1, 1, .97, .93}`, near 0.3, far 600 | UniversalRenderer3D (ilk UniversalRendererData) | Visual3D + Arena3D katmanları; `renderShadows = true`; `renderPostProcessing` oyunda `TempoNeonDirector` tarafından açılır | `IsoStage.cs:33-41, 281-295, 383-388` |
| IsoStage GroundCapture | Ortografik, size = 8 × `coverage` 1.6 | Renderer2D | 2D katmanı şeffaf RT'ye çizer: `Screen × min(1.6, 1.5)` = 1080p'de **2880×1620 ARGB32 + 24-bit derinlik**, MSAA ve HDR kapalı | `IsoStage.cs:265-278, 328-351, 366-370` |
| Eski kip (F9 / ayar) | `Iso3DCamera` ortografik (size kaynakla aynı), Visual3D → ekran boyutunda ARGB32 RT → UI RawImage + NeonComposite | UniversalRenderer3D | HDR ve MSAA kapalı, post işleme kapalı | `Iso3DCamera.cs:105-113, 172-179, 200-209` |
| Eski kip arena | `Iso3DBackgroundCamera` ortografik, Arena3D → opak RT → Floor sorting layer | UniversalRenderer3D | post işleme kapalı | `Iso3DBackgroundCamera.cs:54-55, 75-82, 113-124` |

Darbe zoom'u Cinemachine ortografik boyutunu en fazla 0.5×'e kadar çarpar (`ImpactCameraExtension.cs:34-35`). IsoStage `mainSize`'ı bu değerden okuduğu için zoom perspektif kamerayı da yaklaştırır.

Geometri: zemin/karakter eğimi `Iso3DSettings.Tilt = Euler(-35, 0, 0)`, derinlik `z = y·cot35°` (`Iso3DVisual.cs:122-133`). Perspektif kamera bunun üstüne 5° daha eğilir. Hesap sonucu: görüş ekseni ile zemin normali arasındaki iç çarpım −0.50, yani kamera **zemine yaklaşık 30° yükseklikten bakıyor**. Konsept görseller (`06_t3_crowd_combat.png` vb.) 45–55° civarında. Kamera alçak olduğu için karakterlerin ön yüzü ve duvarlar daha çok görünür, zemin yansımalarında Fresnel güçlenir.

### 1.2 Karakterin 1080p'deki piksel boyu (hesap)

Girdiler: ortografik 8, zoom 0.85 → görünen yarı yükseklik 6.8 birim, kamera uzaklığı 6.8 / tan12° = 32.0 birim, ekran merkezinde **79.4 px/birim**. Karakterin yukarı ekseni (35° yatık) görüş düzlemine 0.866 oranında izdüşer. Kahraman boyu: Hips kemiği yerden 1.06 m (`Hero.fbx.meta:639-641`), insan oranlarıyla toplam boy **~1.8–2.0 m (VARSAYIM)**, model ölçeği 1 (`Hero.fbx.meta globalScale: 1`, `Player.prefab` ölçekleri 1).

| Tempo | Merkez | Ekran üst kenarı | Ekran alt kenarı |
|---|---|---|---|
| T0–T1 (zoom 1.0) | 124–138 px | 78–87 px | 169–188 px |
| T2 (0.97) | 128–142 px | 81–90 px | 175–194 px |
| T3 (0.93) | 133–148 px | 84–93 px | 182–202 px |
| Eski ortografik kip | 100–111 px (67.5 px/birim) | aynı | aynı |

Perspektif etkisi belirgin: üst kenardaki düşman, alttakinin yaklaşık yarısı boyunda görünür. Yatay görüş 1080p'de merkezde ~24 birim.

### 1.3 Bu boyutta ne görünür, ne israftır

- Karakter ekranda yaklaşık 130×50 px yer kaplar, yani ~6500 px. Kahramanın 44k üçgeni **piksel başına ~7 üçgen** eder. Bu, alt-piksel üçgenler, quad overdraw ve boşa giden skinning demektir.
- **Görünenler:** siluet (omuz, boynuz, pelerin, silah boyu), 3–5 büyük renk/değer bloğu, emisif hatlar (2–4 px kalınlıkta yazılabilir), kenar ışığı, baş/göz parlaması.
- **İsraf olanlar:** parmak geometrisi ve parmak kemikleri, 1 cm altı kayış/toka/perçin, yüz ayrıntısı (yüz ~12–15 px), kumaş kıvrım geometrisi, 1024 px üstü karakter dokuları, mikro normal ayrıntısı.
- **Doku yoğunluğu:** 2 m boyundaki karakter 1080p'de en fazla ~200 px boyunda görünür. 512² gövde atlası 1080p'de yeterli, 1024² ise 4K'da ve menü/hub yakın çekimlerinde yeterli. 2048² hiçbir durumda gerekmez.

---

## 2. Renderer özellikleri (DOĞRULANDI)

Aktif pipeline seçimi QualitySettings üzerinden: `GraphicsSettings.m_CustomRenderPipeline: {fileID: 0}` (`ProjectSettings/GraphicsSettings.asset:49`). Kalite seviyeleri `Düşük → UniversalRP_Dusuk`, `Orta → UniversalRP_Orta`, `Yüksek → UniversalRP_Yuksek` (`QualitySettings.asset:51, 104, 157`). `m_CurrentQuality: 2` (Yüksek), Standalone varsayılanı 2, Android/iPhone/WebGL varsayılanı 1. `Assets/Settings/UniversalRP.asset` hiçbir yerden referans almıyor (yetim; grep 0 sonuç).

Renderer listesi (tüm URP asset'lerinde): `[0] Renderer2D` (varsayılan), `[1] UniversalRenderer3D`.

| Ayar | Düşük | Orta | Yüksek | Satır |
|---|---|---|---|---|
| HDR | kapalı | açık | açık | `m_SupportsHDR` :27 |
| MSAA | 1× (kapalı) | 2× | 4× | `m_MSAA` :29 |
| Render scale | 0.75 | 1 | 1 | :30 |
| Ana ışık gölgesi | kapalı | 1024 | 2048 | :46-47 |
| Ek ışık / nesne | 2 | 4 | 8 | `m_AdditionalLightsPerObjectLimit` :49 |
| Ek ışık gölgesi | kapalı | kapalı | kapalı | :50 |
| Gölge mesafesi / kaskad | 20 / 1 | 35 / 1 | 50 / 2 | :58-59 |
| Yumuşak gölge | kapalı | kapalı | açık | :67 |
| Depth / Opaque texture | kapalı / kapalı | kapalı / kapalı | kapalı / kapalı | :23-24 |
| SRP Batcher | açık | açık | açık | :73 |
| GPU Resident Drawer | kapalı | kapalı | kapalı | :86 |
| Light Layers | kapalı | kapalı | kapalı | :77 |
| Color grading | LDR, LUT 32 | aynı | aynı | :80-81 |
| Lens flare (data / SS) | açık | açık | açık | :84-85 |

Kalite seviyesindeki `antiAliasing` alanı (0/0/4) URP'de etkisizdir; geçerli olan URP asset'indeki MSAA değeridir.

**UniversalRenderer3D** (`Assets/Settings/UniversalRenderer3D.asset`): `m_RenderingMode: 0` (**Forward**; Forward+ ya da Deferred değil), `m_DepthPrimingMode: 0`, `m_CopyDepthMode: 1`, `m_IntermediateTextureMode: 0`, `m_RendererFeatures: []` (**hiç renderer feature yok**), `postProcessData: {fileID: 0}` (bkz. 0.1).
**Renderer2D**: `m_RendererFeatures: []`, `m_UseNativeRenderPass: 0`, `m_PostProcessData` atanmış.

**Render Graph:** zorunlu, uyumluluk kipi yok (`RenderGraphSettings.cs:66`).

**Volume:** Varsayılan profil `Assets/DefaultVolumeProfile.asset` (global settings `:357` guid `3f9215ea…`). Bloom intensity 0 (`:300-312`), Tonemapping `mode: 0` = None (`:543-549`). Sahnelerde Volume bileşeni yok. Tek dinamik Volume `TempoNeonDirector` tarafından çalışma anında kurulan global Volume (priority 50, yalnız oyun sırasında etkin) (`TempoNeonDirector.cs:377-396, 398-431`).

**Shader stripping:** `m_StripUnusedVariants: 1`, `m_StripUnusedPostProcessingVariants: 0`, `m_StripDebugVariants: 1` (`UniversalRenderPipelineGlobalSettings.asset:15-31`). Always Included listesinde yalnız Unity yerleşikleri var (`GraphicsSettings.asset:29-36`).

**Katmanlar:** `Visual3D` (karakterler), `Arena3D` (ortam) (`TagManager.asset:17-18`). Rendering Layer adı yalnız `Default`.

---

## 3. Mevcut shader'lar ve karakter malzemeleri

Tüm özel shader'lar `Assets/_Project/Resources/Shaders/` altında. Hepsi URP `Core.hlsl` kullanan elle yazılmış HLSL, `CBUFFER_START(UnityPerMaterial)` içerdiği için SRP Batcher uyumlu. `TempoNeon.LoadShader` ile `Resources.Load` üzerinden yükleniyorlar (`TempoNeonDirector.cs:44-51`).

| Shader | Ne yapar | Kullanan | Not |
|---|---|---|---|
| `TempoBlade/BodyFX` (`TempoBodyFX.shader`) | Işıksız ve opak. (1) Vuruşta düz renk siluet (`_Flat`), (2) dünya düzlemiyle ikiye kesme (`_Slice/_Side/_PlanePoint/_Offset`), (3) küp-voksel çözülme (`_Dissolve`), kesik ağzı kenar rengi | `ModelHitFlash` (malzemeyi geçici olarak değiştirir), `DeathSlice` | Yalnız UniversalForward pass'ı var; ShadowCaster/DepthOnly yok, bu yüzden efekt sırasında gölge ve derinlik yazmaz |
| `TempoBlade/NeonComposite` | Karakter RT'sinin UI kompozitesi: yatay dilim kaydırma, RGB ayrışması, veri çizgisi bulaşması, tarama çizgisi, 12 örnekli disk bloom ve halo | `Iso3DCamera` overlay, **yalnız eski kip** | `_TempoNeonParams` ile sürülür |
| `TempoBlade/NeonScreen` | Tam ekran UI kaplaması, tamamen prosedürel: neon çerçeve nabzı, T3 elektrik kenarı ve köşe parlamaları, tarama/gren, halka, veri yağmuru, altıgen ızgara | `TempoNeonDirector` ScreenSpaceOverlay canvas (sortingOrder −50) | Her iki kipte de çalışır; sahneyi örneklemez, yalnız üstüne ekler |
| `TempoBlade/NeonShell` | Normal yönünde şişirilmiş kabuk, fresnel kenar, Y yönünde tarama bandı, kamera-sağ yönünde vertex glitch dilimleri, `_Corrupt > 0.6` ile bloklu dropout ve tam gövde flaşı | `TempoNeonCharacters` (her renderer için ek kopya) | Additive, Transparent+10, ZWrite kapalı |
| `TempoBlade/StageGround` | 2D yakalama RT'sini eğik zemin quad'ına premultiplied olarak serer | `IsoStage` | Transparent−20, ZWrite kapalı |

**Karakter ve çevre malzemeleri (DOĞRULANDI):** 106 malzemenin hepsi `Universal Render Pipeline/Lit`. Doku yok, renk ve emisyon kodda tablodan yazılıyor: kahraman `Editor/HeroModelSetup.cs:33-52` (18 malzeme; `Hero_Horn/Blade/Trim/Eye` emisif), düşmanlar `Editor/EnemyModelSetup.cs:283`, prop'lar `Editor/PropModelSetup.cs:129`, arena çalışma anında `Iso3DArena.cs:126` (`Shader.Find("…/Lit")`). Toon, ramp veya rim içeren bir yüzey shader'ı **yok**. Kenar ışığı gerçek nokta ışıklarla taklit ediliyor (`HeroPresence.cs:3-10, 73-120`).

---

## 4. Mevcut glitch, kromatik ve tempo görselleri; bağlı oldukları olaylar

Merkez: `TempoNeonDirector` (DontDestroyOnLoad, kendiliğinden kurulur). Her kare `_TempoNeonParams = (I, tier, B, G)`, `_TempoNeonColor/_TempoNeonColor2` ve `_TempoNeonTime` global değerlerini yazar (`TempoNeonDirector.cs:250-253`).

| Kaynak | Tetik | Etki | Kanıt |
|---|---|---|---|
| Yoğunluk I | `TempoManager.tempo` (T0 = 0, T1 → 0.12, T2 → 0.38, T3 → 0.85 tavan) | Bloom/CA/Vignette/Contrast/Grain hedefleri, ekran kaplaması, kabuk gücü | `:259-271` |
| Kademe değişimi | `tier` değişimi → `TempoNeon.Kick(0.3 + 0.15·tier)` + `OnTierShift` | Patlama (B) + glitch sıçraması | `:219-226, 35-41` |
| Glitch G | `Kick` sonrası sıçrama; I ≥ 0.3 iken Poisson'a benzer rastgele sıçramalar (ortalama 12 sn → 1.6 sn); oyuncu hasar alınca (`PlayerCombat.OnHealthChanged`) sıçrama | CA, lens distortion, NeonComposite dilimleri, NeonShell dilimleri | `:273-302, 306-332` |
| Patlama B | Kick, ~0.5 sn'de söner | Bloom, postExposure, lens distortion | `:229-230, 412-428` |
| Emisyon rengi | `TempoManager.OnTierChanged` | `TempoEmissionDriver` MPB `_EmissionColor` (T0 sönük, T1 camgöbeği, T2 mor, T3 kızıl) | `TempoEmissionDriver.cs:3-11, 46` |
| Kahraman varlığı | `OnTierChanged` | Kenar ve dolgu nokta ışıkları, zemin halkası rengi | `HeroPresence.cs:57, 73-120` |
| Neon ışıkları | I ve B, sahne yükleme | Oyuncu neon ışığı (0–4 yoğunluk, 3–7 menzil), T2'den itibaren en yakın 5 düşmana faction ışığı (toplam ≤ 6), arena ışıklarının modülasyonu | `TempoNeonLights.cs:5-12, 177-197, 242-252, 367-373` |
| Neon kabuk / artçı görüntü | ~4 Hz tarama; T3'te oyuncu hayaletleri (≤ 5) | Kopya renderer | `TempoNeonCharacters.cs:9-12, 124-127, 428-431` |
| Vuruş flaşı | `ModelHitFlash.Flash` (ImpactDirector ve vuruş akışı) | Beyaz siluet + bir karelik camgöbeği kayma | `ModelHitFlash.cs:4-12` |
| Kesik ölümü | `DeathSlice` | BodyFX düzlem kesimi ve çözülme | `TempoBodyFX.shader:3-6` |
| Kademe flaşı | `OnTierChanged` | Ekran flaşı + sarsıntı (`TempoTransitionFX`) | `TempoTransitionFX.cs:5-8, 50-60` |
| Darbe kamerası | Yalnız `ImpactDirector` | Hitstop, yavaş çekim, sarsıntı, tepme (`IsoStage.Kick`), zoom | `ImpactDirector.cs:15-24, 389-402` |

**Boşluk (DOĞRULANDI):** Derinlik kamerası kipinde (1) post Volume'u çizilmiyor (0.1) ve (2) NeonComposite devre dışı (`Iso3DCamera.cs:138-141` overlay kapalı). Bu yüzden varsayılan kipte sahneyi gerçekten bozan (örnekleyen) bir ekran-uzayı glitch'i **yok**. Var olanlar yalnız üstüne eklenen UI efektleri ve vertex kabukları.

---

## 5. Astral Fracture için eksikler: URP 17.6 / Unity 6.6'da en ucuz güvenilir yol

Önkoşul (her şeyden önce): **UniversalRenderer3D'ye PostProcessData atanmalı** (paket varsayılanı `Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset`). Ardından Tonemapping Neutral/ACES, Bloom threshold ~1.0 ile emisyonlar 2–6 HDR aralığına çekilir. Bu bir ProjectSettings/asset değişikliğidir ve kullanıcı onayı gerektirir (`unity-editor-safe-setup` kuralı). Eski kip de çalışır durumda kalmalı; NeonComposite yolu bozulmamalı.

Mimari öneri: Yeni ekran efektlerini **yalnız sahne kamerasına** bağlamak için ayrı bir renderer data (örneğin `UniversalRenderer3D_Stage`) oluşturulmalı. `Iso3DCamera` ve `Iso3DBackgroundCamera` aynı `UniversalRenderer3D`'yi şeffaf ya da opak RT'ye çizmek için kullanıyor. Oraya tam ekran feature eklenirse alfa kanalı bozulur ve iş tekrarlanır. Bu durumda `IsoStage.FindUniversalRendererIndex` ilk `UniversalRendererData`'yı değil, açıkça adlandırılmış index'i seçecek biçimde değiştirilmelidir (`IsoStage.cs:319-326`).

### 5.1 Stilize karakter shader'ı (ramp + rim + emisyon maskesi)
- **Yol:** Elle yazılmış HLSL `TempoBlade/AstralLit`. Önerilen yapı:
  - 1D ramp dokusu ya da 2–3 bantlı smoothstep ile ana ışık difüzü.
  - `_TempoNeonColor` ile renklenen ve kenarda sabit kalınlıkta görünen rim (NdotV + ekran-uzayı kalınlık telafisi).
  - Obsidyen için matcap benzeri sahte speküler (görüş-uzayı normaliyle küçük bir matcap dokusu; ortam yansıması gerekmez).
  - Emisyon maskesi (vertex color ya da mask kanalı) `TempoEmissionDriver` MPB `_EmissionColor` sözleşmesini korur.
- **Pass'lar:** UniversalForward, ShadowCaster, DepthOnly, DepthNormals (ileride SSAO/decal/SSR için). Tüm özellikler `UnityPerMaterial` CBUFFER içinde, `_TempoNeon*` global'leri CBUFFER dışında (mevcut shader'lardaki gibi).
- **Neden Shader Graph değil:** `.shadergraph` JSON'u AI ajanlarının üretip diff'lemesi için kırılgan. Paket kurulu (`com.unity.shadergraph 17.6.0`, `packages-lock.json:224`) ama projede hiç grafik yok. HLSL dosyası metin olarak doğrulanabilir.
- **Maliyet:** Lit'ten ucuz (PBR BRDF ve ortam probu örneklemesi yok).
- **Risk:** Ek ışıkları elle döngüyle işlemek gerekir. Forward+'a geçilirse `_CLUSTER_LIGHT_LOOP` (VARSAYIM: 6.x anahtar adı) varyantı da yazılmalı.

### 5.2 Obsidyen ıslak zemin yansıması (SSR fiilen yok)
Seçenekler, ucuzdan pahalıya:
1. **Oda başına baked Reflection Probe + yüksek smoothness'lı Lit/özel zemin.** Yalnız statik çevreyi yansıtır, karakter yansıması yoktur. Neredeyse bedava. Not: `m_ReflectionProbeBoxProjection: 0`; açılması önerilir.
2. **Emisif "ışık izi" yansımaları (önerilen sanat yolu, kendi fikrim).** Gerçek yansıma yerine, her emisif kaynağın (kristal, kılıç ağzı, göz, büyü) altına zemin düzleminde dikey uzatılmış additive bir şerit çizilir. Islak asfalttaki ışık çizgilerine benzer. Konum zaten bilinir (`Iso3DSettings.DepthForY`), uzunluk kamera açısıyla ölçeklenir, yoğunluk `_TempoNeonParams`'tan gelir. Maliyet: tek atlas, instanced quad'lar. Sanatsal olarak konseptlerdeki mor zemin parıltısını gerçek SSR'den daha net verir. **Risk:** Hareketli karakter silueti yansımaz; "sahte" okunabilir.
3. **Yalnız karakter ve emisif katmanının düzlemsel yansıması.** Zemin düzlemi tek ve bilinen bir düzlem (`Tilt` ile orijinden geçen düzlem, `IsoStage.cs:408`). İkinci bir kamera bu düzleme göre aynalanır (oblique near plane), yalnız Visual3D (+ yeni bir "Glow" katmanı) yarım çözünürlükte, gölgesiz ve post'suz çizilir. Zemin shader'ı bunu ekran UV'si + normal bozulması + mip bulanıklığıyla örnekler. Maliyet: ~20 karakterin yeniden çizimi (aşağıdaki bütçeyle ~200k üçgen), ek render pass'ı ve 1 RT. Ek bir URP kamerası ek culling ve setup demektir. Orta seviye risk.
4. **SSPR (compute, ekran-uzayı düzlemsel yansıma).** Tek zemin düzlemi için çok uygundur ama Opaque Texture, Depth Texture ve compute gerektirir. Render Graph ile yazmak ve bakımı daha zordur.
5. **URP 17.6 SSR feature'ı.** `URP_SCREEN_SPACE_REFLECTION` derleme tanımı olmadan çalışmaz, deneysel. Önerilmez.
- **Öneri:** Önce 1 + 2. Görsel yeterli değilse 3'ü Yüksek kaliteye özel ekle. Not: IsoStage'de 2D yakalama quad'ı zeminin üstüne şeffaf olarak biniyor (`TempoStageGround`, Transparent−20); yansıma zemin shader'ında opak aşamada çizilir, çakışma yok.

### 5.3 Emisif kristal
- HDR emisyon + Bloom (önkoşul düzeltmesi). İç derinlik hissi için **interior mapping / parallax** kullanılır; Opaque Texture gerektirmez. Yüzeyde fresnel kenar ve tempo nabzı. Kristal başına nokta ışık **yok**; ışık sayısı sınırına takılmamak için ortam ışığı emisyon ve ışık izi yansımasıyla taklit edilir. Kristaller statik olduğu için SRP Batcher ve GPU Resident Drawer'dan yararlanır (GRD şu an kapalı).

### 5.4 Ekran-uzayı glitch renderer feature'ı
- **Yol:** Özel bir `ScriptableRendererFeature` + `RecordRenderGraph`, `RenderGraphUtils.AddBlitPass` ya da materyal blit'i (`Blit.hlsl`, `_BlitTexture`). `AfterRenderingPostProcessing` (ya da önce, Bloom'dan etkilenmesi istenirse `BeforeRenderingPostProcessing`). Yalnız `_TempoNeonParams.w > 0` ya da yeni bir olay kanalı aktifken pass eklenir; boşta maliyet sıfırdır.
- İçerik NeonComposite'teki yatay dilim, RGB ayrışması ve blok dropout mantığının tam ekrana taşınmış hâlidir. Glitch "olay temelli" kalmalı: parry, kademe geçişi, hasar alma, elit ya da boss fazı. Bu olaylar `CombatCore.Facts` ve `TempoManager` olaylarından beslenir, oynanış kodu görsele bağlanmaz.
- **Alternatif:** Yerleşik `FullScreenPassRendererFeature` (Render Graph destekli). Ancak o renderer'ı kullanan bütün kameralarda çalışır, bu yüzden ayrı renderer data şart (yukarıdaki mimari not).
- Maliyet: tam ekranda tek blit + 1 geçici RT, yalnız olay anında.

### 5.5 Gerçeklik yırtığı (reality tear)
- **En ucuz ve tutarlı yol:** Stencil "portal". Yırtık mesh'i (ince, tırtıklı şerit) stencil'e yazar, arkasında yalnız stencil içinde görünen bir **astral boşluk** materyali (yıldız alanı cubemap'i + paralaks katmanları + tempo rengi) çizilir, kenarda emisif ve glitch'li bir bant olur. Opaque Texture gerekmez. Renderer feature olarak `RenderObjects` (stencil ayarlı) ya da shader içinde Stencil bloğu yeterlidir.
- **Gerçek kırılma** (sahneyi bükme) istenirse: yalnız sahne kamerasında `requiresColorOption = On` ile Opaque Texture açılır, yırtık shader'ı `_CameraOpaqueTexture`'ı UV kaydırması ve RGB ayrışmasıyla örnekler. Bu, global olarak açmaktan ucuzdur, ama her karede bir renk kopyası maliyeti getirir (Orta/Yüksek'te kabul edilebilir).

### 5.6 Diğer eksikler
- **Ana ışık ve gölge düzeni:** Tek bir yetkili directional ışık seçilmeli (`RenderSettings.sun` atanmalı). Karakterleri de kapsayan bir gölge kurulmalı ya da 2D blob gölge (`GroundShadow`) bilinçli olarak tek çözüm kabul edilmeli.
- **Işık ayrımı:** Forward kalınacaksa per-object limiti 4 (Orta) iken HeroPresence (2) + TempoNeonLights (≤ 6) + ArenaGlow noktaları sınırı kolayca aşar ve ışıklar titreyerek düşer (VARSAYIM). Ya ışık sayısı kısılır ya da Rendering Layers + Forward+'a geçilir. Forward+ geçişinde `cullingMask` ile yapılan katman ayrımı Rendering Layers'a taşınmalı.

---

## 6. Performans bütçesi önerisi (18 düşmanlı kalabalık oda)

**Varsayımlar:** Hedef PC (Standalone varsayılanı Yüksek), 1080p/60 fps, ekranda 1 kahraman + 18 düşman (1–2 elit) + olası boss, Forward, MSAA 4× (Yüksek). Karakter ekranda ≤ 200 px.

| Varlık | Üçgen (LOD0) | LOD1 | Doku | Malzeme | Mesh/SMR | Kemik | Gerekçe |
|---|---|---|---|---|---|---|---|
| Kahraman | **12–18k** | yok (hep yakın) | 1× 1024² atlas (albedo + mask: emisyon/metal/rim kanalları); normal map isteğe bağlı 512² | **≤ 3** (gövde, emisif, isteğe bağlı şeffaf pelerin/saç kartı) | **1–2 SMR** | Humanoid 52 + ≤ 8 ek (pelerin/saç) | 130–200 px boy, sürekli ekran merkezinde |
| Sıradan düşman | **6–10k** | 3–5k (ekran üstü, < 100 px) | 512² atlas, normal yok | **≤ 2** | **1 SMR** | ≤ 40 (parmak kemikleri çıkarılır; Humanoid'de parmak isteğe bağlı) | 18 adet × 10k = 180k; skinning ve draw sayısını belirleyen kalem |
| Elit | 10–14k | 5–7k | 512–1024² | ≤ 3 | 1–2 | ≤ 52 | Ayırt edilebilir siluet |
| Boss | 25–40k | — | 1024² (+512² emisif/mask) | ≤ 4 | ≤ 3 | ≤ 80 | Ekranda 2–3 kat büyük |
| Silah (ayrı prop) | 0.5–1.5k | — | atlas paylaşımı (karakterin atlası) | 0 ek (karakter malzemesi) | karakterin mesh'ine bağlı ya da tek MeshRenderer | 0 (kemiğe bağlı) | 1–3 px kalınlıkta görünür; siluet ve emisif kenar yeterli |
| Çevre modülü (duvar, sütun, karo) | 0.3–3k | 0.1–1k | 3–5 paylaşılan 1024² trim sheet / atlas (tüm kit için) | 1 (kit başına ortak) | statik, batch'lenebilir | — | SRP Batcher + GPU Resident Drawer adayı |
| Kristal ve dekor | 0.2–1.5k | — | ortak emisif atlas | 1 | statik | — | Nokta ışık yerine emisyon |

**Sahne toplamı hedefi:** Görünür ≤ 600k üçgen. Karakterler ≤ 250k (bugün yalnız düşmanlar ~900k). ≤ 25 SkinnedMeshRenderer (bugün ~200+; kabuklar açıkken ~400). Karakter draw'ları (forward + gölge + depth) ≤ ~150, toplam batch/SetPass ≤ ~400. Gerçek zamanlı nokta ışık ≤ 8 görünür.

**Gerekçe ve ölçümler (DOĞRULANDI, FBX sayımı):**
- Kahraman 44,306 üçgen / 23 geometri / 18 malzeme / 52 kemik.
- Chanter 45.4k/10/8, Duelist 62.1k/13/9, Footman 51.6k/13/7, GreatDemon 41.4k/17/11, Imp 36.8k/8/6, Inquisitor 46.8k/12/11, Marksman 61.0k/12/10, **Paladin 83.5k**/13/9, Shade 52.8k/9/8, Skirmisher 44.6k/9/7, Trapper 52.5k/12/11, Warlock 45.5k/10/7.
- ArenaKit 3.8k (11 parça), Shop prop 0.8k.
- Her ek malzeme, her kopya ve her pass bir draw demektir. 10 malzemeli bir düşman forward + gölge + (kabuk) olarak ~30 draw eder; 18 düşmanda bu ~540 draw yapar. Malzemeyi 2'ye ve mesh'i 1'e indirmek bunu ~50'ye düşürür.
- Skinning maliyeti köşe sayısı × SMR sayısıyla ölçeklenir. NeonShell kopyaları (`TempoNeonCharacters.cs:256-266`) aynı mesh'i ikinci kez skin'ler. Daha ucuz bir yol: kabuğu ayrı bir SMR yerine **aynı SMR'ye ek malzeme yuvası** (ikinci pass) olarak eklemek. Bu skinning'i tekrarlamaz (VARSAYIM; Unity'de submesh sayısından fazla malzeme son submesh'i tekrar çizer). Ya da kabuğu AstralLit içinde bir rim/tempo terimi olarak çözmek.
- Doku belleği: 18 × 512² (BC7, mip ile ~0.35 MB) ≈ 6 MB; ihmal edilebilir. Asıl sınır üçgen, draw ve SMR sayısı.

---

## 7. Shader.Find / ShaderKeep tuzakları ve yeni shader ekleme prosedürü

### 7.1 Mevcut durum (DOĞRULANDI)
- `TempoBuild.ShaderKeeps` (`Editor/TempoBuild.cs:67-77`): Lit (opak / emisyon / şeffaf), Unlit (opak / şeffaf), Particles/Unlit şeffaf, 2D Sprite-Unlit-Default, Sprites/Default.
- `EnsureShaderKeeps` (`:291-330`) eksik keep malzemesini `Assets/_Project/Resources/ShaderKeep/` altına **yalnız build menüsü ya da `BuildFromCommandLine` çalışınca** oluşturur (`:187, :213`). **Bu klasör şu an repoda yok.** Yani keep'ler yalnız build anında var olur ve git'e girmemiş durumdadır.
- `RequiredResources` özel shader'ları build ön kontrolünde zorunlu tutar (`:52-58`).
- Çalışma anında `Shader.Find` kullanılan yerler: `Sprites/Default` (~20 dosya, ör. `EnemyBase.cs:720`), `Universal Render Pipeline/Lit` (`Iso3DArena.cs:126`, `HeroMutationPlaceholder.cs:63`, `ProjectileVisual3D.cs:453`), `Particles/Unlit` (`HitSpray.cs:149`, `HeroAnimatorDriver.cs:247`, `ProjectileVisual3D.cs:471`), değişken adla `EnemyAnimatorDriver.cs:365`, 2D sprite unlit (`BladeSweep.cs:406`, `EnemyAttackTelegraph.cs:256`).

### 7.2 Tuzaklar
1. **Keep shader'ı değil, varyantı korur.** Keep yalnız `_EMISSION` ve `_SURFACE_TYPE_TRANSPARENT` kombinasyonlarını taşıyor. Çalışma anında `EnableKeyword("_NORMALMAP")`, `_ALPHATEST_ON`, `_RECEIVE_SHADOWS_OFF`, `_SPECULARHIGHLIGHTS_OFF` gibi başka bir anahtar açılırsa ve buildde aynı kombinasyonu taşıyan bir malzeme yoksa, `m_StripUnusedVariants: 1` yüzünden varyant silinir ve pembe ya da yanlış görüntü çıkar. `ShaderKeep` yapısı yalnız iki bool taşıyor; yeni kombinasyon için yapı genişletilmeli (anahtar listesi alanı).
2. **`EnemyAnimatorDriver.cs:365` `Shader.Find(shaderName)`** değişken ad kullanıyor. Listede olmayan bir ad gelirse sessizce Unlit'e düşer ya da build'de yok olur.
3. **Resources altındaki özel shader'lar** `Resources.Load` ile geldiği için build'e girer (Resources içindeki shader'ın kullanılmayan varyantları da stripping kuralına tabidir; mevcut shader'larda yalnız `multi_compile_instancing` var, risk düşük). Yeni shader `multi_compile` ile ışık/gölge varyantları eklerse, URP asset'inde kapalı özelliklerin varyantları strip edilir. Örneğin yumuşak gölge yalnız Yüksek'te açık; bu doğru davranıştır, ama test hangi kalite seviyesinde yapılırsa o seviye görülür.
4. **Kalite seviyeleri farklı URP asset'leri kullanıyor.** Build'e üç asset de girer (QualitySettings referansı). Yetim `UniversalRP.asset` girmez. Shader özelliği (ör. Opaque Texture) yalnız bir asset'te açılırsa diğerlerinde varyant ya da doku eksik kalır.
5. **`ModelHitFlash` malzeme değiştirir** (`sharedMaterials` takası, `ModelHitFlash.cs:108-115, 215`). Yeni karakter shader'ında submesh ve malzeme sayısı azaldığında bu akış sorunsuz çalışır. Ancak flaş sırasında BodyFX'in ShadowCaster pass'ı olmadığından gölge bir kare kaybolur; yeni BodyFX'e ShadowCaster eklenebilir.
6. **`GameObject.Find("Iso3DLight")` ile oluşturulan ad `"Iso3DLight (runtime)"` uyuşmuyor** (`Iso3DCamera.cs:64-66`). Şimdilik `instance` koruması ikinci oluşturmayı engelliyor, ama ışık kurulumu yeniden düzenlenirken dikkat edilmeli. `TempoNeonLights.cs:426-427` iki adı da arıyor.
7. **Render Graph zorunlu.** Eski `Execute` / `OnCameraSetup` API'siyle yazılmış örnek feature'lar çalışmaz.
8. **Always Included Shaders'a ekleme yapma.** Tüm varyantları zorla derler ve build süresi/boyutu patlar. Doğru yol Resources ya da keep malzemesi.

### 7.3 Yeni shader ekleme prosedürü (öneri)
1. **Konum:** Çalışma anında adla yüklenecekse `Assets/_Project/Resources/Shaders/<Dosya>.shader` ve `TempoNeon.LoadShader("<Dosya>")` (Shader.Find değil). Yalnız asset malzemelerinden (prefab/FBX remap) kullanılacaksa `Assets/_Project/Art/Shaders/` gibi Resources dışı bir yer yeterlidir; prefab referansı build'e taşır.
2. **Ad:** `Shader "TempoBlade/<Ad>"`, dosya adı `Tempo<Ad>.shader`, mevcut kalıpla aynı.
3. **İçerik sözleşmesi:** URP `Core.hlsl`/`Lighting.hlsl`; tüm malzeme özellikleri `CBUFFER_START(UnityPerMaterial)` içinde (SRP Batcher); `_TempoNeon*` global'leri CBUFFER dışında. Yüzey shader'ında UniversalForward + ShadowCaster + DepthOnly + DepthNormals. `multi_compile_fragment` ile yalnız gereken URP anahtarları: `_MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE`, `_ADDITIONAL_LIGHTS`, `_SHADOWS_SOFT` ve Forward+'a geçilirse küme döngüsü anahtarı. `multi_compile_instancing`. Gereksiz anahtar için `shader_feature_local`.
4. **Build koruması:** Resources'tan yükleniyorsa `TempoBuild.RequiredResources` listesine `"Shaders/<Dosya>"` eklenir. Çalışma anında yerleşik bir URP shader'ı `Shader.Find` ile yeni bir anahtar kombinasyonuyla kullanılacaksa `ShaderKeeps`'e o kombinasyon için yeni bir giriş eklenir; gerekirse `ShaderKeep` yapısına anahtar listesi alanı eklenir.
5. **Global parametre sözleşmesi:** Tempo ile sürülen her yeni shader `_TempoNeonParams/_TempoNeonColor/_TempoNeonColor2/_TempoNeonTime` global'lerini okur; yeni global gerekiyorsa yalnız `TempoNeonDirector.Update` yazar (tek kaynak).
6. **İki kip kuralı:** Hem IsoStage hem eski ortografik kipte görsel olarak kabul edilebilir olmalı (CLAUDE.md: "ikisi de çalışır durumda tutulmalı"). Örneğin ortografik kipte görüş vektörü (`TempoNeonShell` satır 144'teki ortografik-doğru görüş vektörü kalıbı).
7. **Doğrulama (kullanıcı tarafından):** Play Mode'da Düşük/Orta/Yüksek kalite, F9 ile iki kip, Frame Debugger'da pass ve draw sayısı, development build'de pembe malzeme kontrolü. Bu raporda hiçbiri çalıştırılmadı.

---

## 8. Doğrulanmamış / açık noktalar
- Kahramanın gerçek boyu (1.8–2.0 m aralığı Hips yüksekliğinden çıkarıldı).
- Post işlemenin IsoStage'de gerçekten görünmediğinin Play Mode'da gözle teyidi. Kod yolu kesin, ama editörde renderer asset'i başka bir yolla doldurulmuş olabilir (diskteki asset `{fileID: 0}`).
- Ana ışık seçimi ve gölgelerin fiilen olup olmadığı (Frame Debugger: "MainLightShadow" pass'ı).
- Per-object ışık limitinin karakterlerde ışık kesmesine yol açıp açmadığı.
- NeonShell'in SMR kopyası yerine ek malzeme yuvasıyla yapılmasının skinning tasarrufu (Unity sürüm davranışı).
- FBX üçgen sayıları ham FBX'ten alındı. İçe aktarmada `MASK` sonrası yardımcı geometri farkı ya da import ayarı (ör. "Keep Quads") Unity'deki sayıyı biraz değiştirebilir.
