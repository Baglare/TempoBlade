# VFX Fabrikası, Astral shader'lar ve dilimin görüntü kurulumu

Durum: 2026-12-01. Sözleşme: `V2_SOZLESMESI.md` (bölüm 3–5). Sanat kuralları: Art Bible 2, 3.2, 5, 10, 12. Buradaki her şey yalnız `AstralSlice.Active` iken çalışır; diğer sahnelerin görüntüsü değişmez.

## 1. Parçalar

| Parça | Yer |
|---|---|
| Shader'lar | `Assets/_Project/Resources/Shaders/Astral*.shader` |
| Ortak HLSL | `Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/` (`AstralCore`, `AstralLighting`, `AstralPasses`, `AstralStars`) |
| Çalışma zamanı | `Assets/_Project/Scripts/VFX/Astral/` |
| Dilim kapısı | `Assets/_Project/Scripts/AstralSlice/AstralSlice.cs` |
| Editör araçları | `Scripts/Editor/AssetStudio/Vfx*.cs` |
| Tarifler (`tb.vfx/1`) | `Tools/AssetStudio/specs/vfx/*.json` |
| Üretilen varlıklar | `AstralSlice/Settings/**`, `AstralSlice/Textures/**` |

| Editör aracı | İş |
|---|---|
| `VfxSetup.BuildAllBatch` (menü: TempoBlade/Asset Studio/Astral Goruntu ve VFX Kur) | dokular, renderer'lar, pipeline, Volume, malzemeler, profiller, `AstralRig.prefab`; shader hatalarını denetler |
| `VfxFactory` | tarif → `AstralVfxProfileSO` + `AstralVfxLibrary` |
| `VfxMaterialBinder` | manifest malzeme kaydı → Unity malzemesi |
| `VfxPipelineGuard` | Play hatayla bitse de dilim pipeline'ının Edit Mode'da kalmasını önler |
| `VfxShowcase.RenderAllBatch` | gerçek render denetimi (kademe, açı, olay, iz, glitch, maliyet) |
| `VfxPlaytest.StartBatch` | Play Mode zinciri, `Gameplay` sahnesi (yalnız izole kopya). Kapıyı **bilerek** açar; kareleri `sentetik_Gameplay_kapiAcik_*` adını taşır, dilim ya da normal oyun kanıtı değildir |
| `VfxAssetIntegrity.StartBatch` | Play dilim varlıklarını kirletiyor mu: SHA-256, bellekteki serileşmiş hâl ve `SaveAssets` (yalnız izole kopya; `-tbVfxAssets`) |
| `VfxSlicePlay.StartBatch` | gerçek dilim sahnesi: dört silah, T0–T4, zemin ışığı, kontrast, kanal, StepRing, glitch maskesi, ön plan, ölüm, doğal Clash (yalnız izole kopya; önce `AstralSliceBuilder.BuildBatch`) |

## 2. Doğal dilden efekte: ajan akışı

1. İsteği bir **niyet cümlesine** indir ve tarifin `intent` alanına yaz. Önce silüeti seç, sonra rengi.
2. `specs/vfx/<id>.json` oluştur. `base` ile en yakın profili miras al ve **yalnız farkı** yaz.
3. Silaha özelse `weaponId`, türe özelse `weaponType` doldur; ikisi birden yazılmaz. Çözüm sırası: silah → tür → `default`.
4. `VfxSetup.BuildAllBatch` çalıştır. Bilinmeyen alan, olay adı, biçim ya da glitch adı **hatadır**.
5. `VfxShowcase.RenderAllBatch -- -tbOnly trails,events` ile zaman dilimlerini üret, aç ve bak. Zayıfsa tarifi değiştir; üretilen `.asset` elle düzeltilmez.

İstek sözcüğünden alana örnekler: "ağır, taş gibi" → `trail.shape: slab`, yüksek `opacity`, uzun `life`, az ve iri `shards`. "Keskin, tek çizgi" → `line`, kısa `life`, düşük `breakup`, dar `shardSpread`. "Müzikal, yankılı" → `strings`, `secondary: 1`, uzun `life`. "Kıymık kıymık" → `splinter`, `breakup: 1`, çok sayıda küçük `shards`.

### Tarif alanları

- **Kök:** `schema`, `id` (dosya adıyla aynı), `base`, `weaponId`, `weaponType`, `intent`, `trail`, `arc`, `events`. Kimlik alanları miras alınmaz; `trail`, `arc` ve `events` alan alan birleşir.
- **`trail`:** `shape` (`brush|line|strings|slab|splinter`), `colorA`, `colorB`, `hot` (sRGB onaltılı), `colorGain`, `hotGain` (doğrusal HDR çarpan), `secondary` (ikinci rengin payı, T1 sonundan T2'ye açılır), `intensity`, `life` (sn), `innerCut` (0 taban – 1 uç), `tipExtend`, `breakup`, `brushLength` (1/m), `opacity` (koyultma), `speedRange` (izin belirdiği ve tam göründüğü uç hızı, m/sn), `speedWidth` (hızla uca eklenen genişlik, m; hızın karesiyle artar).
- **`arc`:** `enabled`, `colorA/B`, `gainA/B`, `intensity`, `innerRatio`, `brush`, `life`, `height`. **Açı ve dış yarıçap tarifte yoktur**; her zaman mekanikten gelir.
- **`events`:** `swing`, `hit`, `accent`, `parry`, `perfectParry`, `clash`, `dash`, `bloodAccept`, `tierUp`, `tierDown`, `kill`. Alanlar: `enabled`, `colorA/B`, `gainA/B`, `size`, `life`, `shards`, `shardSpeed`, `shardSize`, `shardSpread`, `goldSparks`, `flare`, `light`, `lightRange`, `glitch` (`none|micro|medium|large`), `glitchStrength`, `invertOneFrame`, `wave`.
- **Parlak kırmızı reddedilir** (kritik tehdide ayrılmıştır). Şarap (`#5C0D21`) kabul edilir.

### Profiller

| Profil | Çözüm | İz silüeti |
|---|---|---|
| `default` | varsayılan | fırça |
| `sword`, `greatsword`, `dualblades` | tür | fırça, levha, kıymık |
| `fay_hatti` | `sword_fay_hatti` | tek temiz çizgi |
| `kirik_akor` | `sword_kirik_akor` | üç paralel tel, kuyrukta vuruşlara bölünür |
| `dikilitas` | `greatsword_dikilitas` | kopan taş levhalar |
| `ikiz_kiymik` | `dualblades_ikiz_kiymik` | testere dişli iki ince şerit |

## 3. Malzeme sözleşmesi (manifest → shader)

API (editör):

```csharp
Material m = VfxMaterialBinder.Build(kayit, dokuKlasoru, "Assets/.../M_X.mat", uyarilar, karakter: false);
VfxMaterialBinder.Apply(bellekMalzemesi, kayit["shader"], kayit, dokuKlasoru, uyarilar, karakter: false); // varlık üretmez
```

`kayit`, `AssetStudioBridge.Json.Parse` çıktısındaki malzeme sözlüğüdür. Doku yolları `dokuKlasoru`'na göredir ya da `Assets/` ile başlayan tam yoldur. Bağlayıcı doku içe aktarma ayarlarını düzeltir (BaseColor ve Emission sRGB; Normal, MRA ve macro lineer; macro clamp). Var olan `.mat` yerinde güncellenir, GUID korunur. Karakterlerde `karakter: true` verin: tutulmada karakter rengi çekilmez ve basamaklama artar.

| Manifest `shader` | Shader |
|---|---|
| `surface`, `cloth`, `skin` | `TempoBlade/AstralSurface` |
| `floor` | `TempoBlade/AstralFloor` |
| `crystal` | `TempoBlade/AstralCrystal` |
| `foliage` | `TempoBlade/AstralFoliage` |
| `weapon` | `TempoBlade/AstralWeaponV2` (V1 `TempoBlade/AstralWeapon` oyunun geri kalanındadır, değişmez; 4b) |
| `fog` | `TempoBlade/AstralFog` |
| `foreground` (ek) | `TempoBlade/AstralForeground` (koyu ön plan silüeti; `params.darken`, `params.rimColor`) |
| `skycard` | `TempoBlade/AstralSky` |
| `void` (ek) | `TempoBlade/AstralVoid` |
| `rift` (ek) | `TempoBlade/AstralRift` (arka kıyıya dik konan yırtık kartı) |

| Manifest alanı | Özellik | Not |
|---|---|---|
| `textures.baseColor` | `_BaseMap` | foliage ve fog'da alfa |
| `textures.normal` | `_BumpMap` | OpenGL +Y |
| `textures.mra` | `_MRAMap` | R metal, G AO, B kırılma, A pürüzsüzlük |
| `textures.emission` | `_EmissionMap` | yoksa surface ve crystal'da beyaz, floor'da siyah |
| `textures.macro` (floor, UV1) | `_MacroMap` + `_HasMacro` | yoksa (0, 1, 0,5) |
| `params.baseColor`, `emissionColor` | `_BaseColor`, `_EmissionColor` | |
| `params.emissionStrength` | `_EmissionStrength` | fog'da renk çarpanı, skycard'da `_Brightness` |
| `params.metallic`, `smoothness` | `_Metallic`, `_Smoothness` | her zaman MRA'nın çarpanı; MRA varken varsayılan 1 |
| `params.normalStrength`, `tiling`, `alphaCutoff` | `_BumpScale`, `_Tiling`, `_Cutoff` | `alphaCutoff` surface'te yalnız 0,001'den büyükse `_ALPHATEST_ON` açar |
| `params.rim` | `_RimColor`, `_RimPower` | sayı (0,25 taş, 1 kristal), renk ya da `{color, power, strength}`; `params.rimColor` da okunur. `karakter: true` iken güç ×0,55, üs 6,5 |
| `params.tierEmission` | `_TierEmission` | sayı, `[t0,t1,t2,t3]` ya da `{t0..t3}`; **toplamsaldır**, `emissionStrength: 0` olsa da çalışır |
| `params.tierMaskB` (surface) | `_TierMaskB` | 1: kademe maskesi MRA.B; 0: emisyon dokusu (yoksa bütün ağ) |
| `params.tempoChannel` (surface) | `_TempoChannel` | 0 kapalı; 1 yalnız UV2, damarsız soluk gövde; 2 UV2 ve UV3 (aşağıda) |
| `textures.channels` (floor, UV1) | `_ChannelMap` + `_HasChannel` | kanalın zemindeki halesi |
| `params.wetSmoothness`, `wetDarken`, `damp`, `reflection` (floor) | aynı adlı `_` özellikler | |
| `params.wetF0` (floor) | `_F0` | ıslak yüzeyin dik bakıştaki yansıtma oranı; varsayılan 0,07 |
| `atmosphere.heightFog` (yerleşim, malzeme alanı **değil**) | `AstralAtmosphere.underColor/underMax/underStart/underEnd` | `AstralRenderScope.SetAtmosphere` ile; `top: -3` → `underStart: 3` |
| kod yok (floor, shader varsayılanı) | `_Column`, `_SunSpec`, `_Streak` | ışık sütunu şiddeti; birikintide kalan yönlü ışık parlaması; düzlemsel yansımanın dikey uzaması |
| `params.proceduralCracks` (floor) | `_CrackStrength` | varsayılan **0** (kapalı); kendi çatlak ağı olmayan kit 0,5 civarı verir (seyrek, kıyıda) |
| `params.useUV`, `height` (crystal) | `_UseUV`, `_Height` | dokusuz kristal kaydı ışık ağı sayılır (`_Flat = 1`) |
| `params.windStrength` | `_WindStrength` | foliage, cloth (cloth'ta UV.v = 1 sabit kenardır) |
| `params.translucency` (foliage) | `_Transmission` çarpanı | |
| `params.doubleSided` | `_Cull` | cloth'ta varsayılan çift yüz; foliage her zaman çift yüz |
| `params.blend`, `softDepth`, `scroll`, `flicker`, `density`, `beam` (fog) | `_Src/_DstBlend`, `_Softness`, `_Scroll`, `_Flicker`, `_Density`, `_Beam` | |
| `params.coreColor`, `coreGlow`, `veinGlow` (weapon) | aynı adlı `_` özellikler | doku varsa `_ASTRAL_MAPS` açılır |
| `params.rift` (skycard) | `_RiftAmount` | gök yırtığı. **Oyun kamerası ufku görmez**, bu yüzden oyunda görünmez; görünen yırtık için `rift` kartı kullanın. Alt bulut denizinde 0 verin |

**Kademe ışıması malzemeden gelir** (`tierEmission` → `_TierEmission`, shader `_AstralTempo` ile sürer). `tempoChannel` açık malzemede kanal onun **yerine** geçer, ikisi toplanmaz; `AstralFeatures.Channels` kapalıyken `tierEmission` geri gelir. Yerleşimdeki `tierReactions[].effect = "emission"` satırları çalışma anında uygulanmaz, yoksa iki kez eklenir. `displace`, `rise`, `spin`, `bob` sahnenindir.

**Altın kakma (surface).** Kanal kapalıyken kademe ışıması sıcak metalde yüzeyi doldurmaz: MRA.B'deki oyuk izinde kalır ve üzerinde bir ışık paketi akar. Kanal malzemesinde ışıklı pay yumuşak doyar ve tepesi mora kayar. Kule önündeki beyaz şerit ıslak zeminden değil, bu metalin parlamasından geliyordu.

**Tempo Kanalları (UV sözleşmesi).** UV2: x kristalden uzaklık (0–1), y kol kimliği. UV3: x çizgiye enine konum (−1..+1), **y = 1 verinin geçerli olduğunu bildirir**. Mod 2'de işareti olmayan yüzde kanal ve kademe ışıması kapalıdır; uzaklık tahmin edilmez (`StepRing` bu durumdadır). Erişim (`channelReach`) yerleşimden hesaplanır: T1 0,358 (kule halkası), T2 0,494 (kollar), T3 1,03 (hepsi). İkinci ve üçüncü halka 0,384 ve 0,440'ta kollardan ayrıldığı için T2'de kısmen yanabilir. Kanal `AstralWarningShade` ile uyarının altında ve çevresindeki 0,30 m'de söner, 0,90 m'de tam ışığına döner.

**Islak zemin ışığı.** Uzun izi, her nokta ve spot ışık için `AstralLightColumn` çizer. Sütun, ışığın zemindeki izdüşümünden kameraya doğru uzanır. Bu yüzden **ışığın konumu görüntünün parçasıdır**: ışık zemine 5 cm'den yakınsa sütun çizilmez, aynı yerdeki çok sayıda ışığın izleri üst üste biner.

**V1 dokunulmazlığı (4b).** Bağlayıcı V2 malzemesini yalnız `Assets/_Project/AstralSlice/` altına yazar (başka yol hatadır) ve `Art/Generated/Weapons/` altındaki V1 dokusunu kabul etmez, çünkü `.meta`'sını değiştirmesi gerekirdi.

**Korunan sözleşmeler.** `_EmissionColor` MPB'si (`TempoEmissionDriver`) ve `_Fracture`, `_GlitchAmount` MPB'leri geçerlidir. `AstralWeaponV2` V1'in köşe sözleşmesini (UV1, UV2, köşe rengi) ve `_Fracture`, `_GlitchAmount` adlarını aynen taşır. `WeaponVisual` bunları özellik kimliğiyle yazdığı için sürücüler V2'de de çalışır. Ölçülen eşitlik (`VfxShowcase -tbOnly weaponv2`; yalnız `fay_hatti`, dokular kapalı, post kapalı, 960×540): SSAO kapalıyken V1–V2 farkı en çok 1/255'tir, aynı V1 sahnesinin iki çekimi arasındaki fark da 1/255'tir. SSAO açıkken en çok 41/255 (227 piksel), çünkü V1 SSAO okumaz. Öbür silahlarda ölçülmedi. Aydınlatılan shader'ların (surface, floor, crystal, foliage, weapon) ShadowCaster, DepthOnly ve DepthNormals geçişleri vardır. Fog, sky, void, rift, trail, FX ve ghost ışıksızdır, gölge ve derinlik geçişi yoktur. `ModelHitFlash` malzemeyi takas ettiği için etkilenmez.

**Build koruması.** Astral shader'ları `TempoBuild.ShaderKeeps` listesinde **değildir** (V1 `AstralWeapon` hariç); normal build akışı dilim için malzeme üretmez. Çalışma anı kodu Astral shader'larını adla aramaz, hepsi varlık referansıyla gelir. Koruma dilime özeldir ve dilim tarafındadır (`AstralPerfBuild` ya da `AstralSlice/**`). `shader_feature` kullananlar: `AstralWeaponV2` (`_ASTRAL_MAPS`) ve `AstralSurface` (`_ALPHATEST_ON`). `Resources` altında olmak bu varyantların build'e girdiğini kanıtlamaz; oyuncu build'iyle doğrulanmalıdır.

## 4. Globaller

| Global | Anlam | Yazan |
|---|---|---|
| `_AstralTempo` | kademe 0–3 (yumuşak), yoğunluk, olay darbesi, zaman | `AstralTempoDriver` |
| `_AstralState` | tutulma (T4) 0–1, T4 kalan oran, çatlak yayılımı, boş | `AstralTempoDriver` |
| `_AstralWave`, `_AstralWaveColor` | yerden yayılan dalga | `AstralTempoDriver` |
| `_AstralEnergyA`, `_AstralEnergyB` | kademe rengi (mor → beyaza yakın mor), camgöbeği | `AstralTempoDriver` |
| `_AstralPlane`, `_AstralCenter` | eğik zemin düzlemi, arena merkezi ve yarım genişliği | `AstralRenderScope` |
| `_AstralHero` | kahramanın ayağı, w = kahraman ışığının şiddeti (T4'te söner) | `AstralTempoDriver` |
| `_AstralFog*`, `_AstralUnderColor`, `_AstralEnv*` | sis, zemin altı rengi, çevre küpü, kenar ışığı çarpanı | `AstralRenderScope` |
| `_AstralReflectionTex`, `_AstralReflectionParams` | ayna görüntüsü (yatay ters) | `AstralPlanarReflection` |

Hepsi sıfırken etkiler kapalıdır.

## 5. Görüntü kurulumu

`AstralRig.prefab` üç bileşen taşır: `AstralRenderScope`, `AstralTempoDriver`, `AstralVfxDirector`. **Dilim sahnesine bir kez konması yeter.** Kapı açılınca uygular, kapı kapanınca ya da nesne yok olunca geri yükler.

- **Pipeline:** `AstralPipeline`, `UniversalRP_Yuksek`'in kopyasıdır; kaynak değişmez. Renderer listesi: `[0]` ortak `Renderer2D` (yalnız başvuru; 2D yakalama kamerası), `[1]` `AstralStageRenderer` (Forward+, `PostProcessData` atanmış, `AstralScreenFeature`, SSAO), `[2]` `AstralReflectionRenderer`. Sıra `IsoStage.FindUniversalRendererIndex` ile uyumludur (ilk Universal = 1). HDR 64 bit, MSAA 4×, sahne kamerasında SMAA, derinlik dokusu açık, opak doku kapalı, ana ışık gölgesi 4096 ve 75 m.
- **Geçiş:** `QualitySettings.renderPipeline` bellekte değişir ve diske yazılmaz. Kalite seviyesi Play'de değişirse eski seviye geri yüklenir. `VfxPipelineGuard` son güvencedir.
- **Volume:** `AstralVolume` (öncelik 100) `TempoNeonDirector`'un Volume'unun (50) üstündedir. T3'te `AstralVolumeT3` (kontrast, pozlama ve parlama farkı) `BrokenWeight` ağırlığıyla karışır. Eski neon katmanına (`TempoNeon*`) bu katman dokunmaz; dilimdeki davranışı dilim sahnesinin kendi kapısındadır.
- **Çalışma zamanı API'si (`AstralRenderScope`):** `SetPost(bool)` ve `PostEnabled` (post aç/kapat), `SetArena(merkez, yarımGenişlik)`, `SetAtmosphere(AstralAtmosphere?)` (`null` varsayılana döner). Sis uzaklıkları **arena merkezinden** ölçülür; kameradan ölçülen değer `AstralAtmosphere.FromCameraDistance(m)` ile çevrilir (32 m çıkarır).
- **Uzak sis düzeltmesi:** `AstralRenderSettingsSO.farFogGain`, `farFogAdvance` ve `farFogRange`, yerleşimden gelen atmosfere de uygulanır. Yerleşim dosyası değişmez; amaç arka planın zeminden açık kalmasıdır.
- **Derinlik dolgusu (`AstralDepthFill`):** yalnız arena kıyısının dışına ve yüksek mimariye ışık verir. Doygun renkler (sancak, kızıl yaprak) nötr, gri taş lavanta ışık alır.
- **Kaynak kuralı:** `VfxSetup`, `AstralRig.prefab` üzerindeki kademe renklerini, `energyByTier`'ı, `heroLight`'ı ve kanal alanlarını her kurulumda kaynaktan yazar (`channelReach` yerleşimden gelir). Prefab'ı elle değiştirmek kalıcı olmaz. Öbür alanlar (süreler, dalga, hale) eşitlenmez.
- **DoF yoktur.** Bakış 30° olduğu için derinlik aralığı oynanış alanını da kapsar ve düşmanları bulanıklaştırma riski vardır. Derinlik hissini uzaklık sisi verir.
- **Islak zemin:** düzlemsel yansıma. Yansıma matrisi yerine dönüş kullanılır (determinant +1), bu yüzden `GL.invertCulling` gerekmez; shader `1 − u` okur. Eğik yakın kırpma zemini ve 2D uyarı katmanını yansımanın dışında tutar.
- **Forward+ ve `Light.cullingMask`:** kümelenmiş ışıkta katman maskesi garanti değildir; karakter ışıkları zemine de düşebilir. Ayrım gerekirse Rendering Layers kullanılmalıdır. `AstralScreenFeature.HeroRenderingLayer` (bit 20) ayrılmıştır.

## 6. Tempo ve T4 "Sessiz Tutulma"

`AstralTempoDriver` `TempoManager`'ı yalnız **okur**. T0–T3 için `CurrentTier`, T4 için `EffectiveTierIndex >= 4` kullanılır. **T4'ün kalan süre oranı `TempoManager.Overflow01`'dir:** T4'e yalnız sayaç doluyken girilir, T4 sürerken depolama kapalıdır ve sayaç `FourthThreshold.BurnPerSecond` = kapasite/süre hızıyla boşalır. `SetTaskinVisual(bool)`, `SetTaskinPreviewRemaining(float)` ve `SetPreviewTier(int)` yalnız önizleme içindir.

Arayüzsüz kademe işaretleri:
- **T0:** zemin ve çevre rengini yitirir (`AstralTierColor`; altın ve karakter hariç), kademe enerjisi en alttadır.
- **T1:** renk ve kakma uyanır.
- **T2:** zeminde seyrek ışık yarıkları açılır, çatlaklar belirir.
- **T3:** gök kırık bir pencere gibi ışık verir (`AstralRiftLight`): zemine açılı mor-beyaz levhalar düşer, karşıdan camgöbeği ışık gelir, kahramanın çevresinden kıymıklar yükselir (2,5–10 m; yaklaşık dörtte biri camgöbeği).

**Kahraman ışığı.** Kahramanın beden renderer'ları `AstralScreenFeature.HeroKeyLayer` bitini (21) taşır; yarım saniyede bir yeniden taranır, çıkışta bit geri alınır. `AstralSurface` yalnız bu bitte soğuk anahtar ışık ve güçlü arka kenar verir. Düşmanların arka kenarı daha zayıftır. Zemindeki havuz bilerek zayıftır, çünkü `HeroPresence` ışığı aynı yere düşer.

T4'te:
1. Renk derecesi **saydamlardan önce** uygulanır. 2D uyarı katmanı (IsoStage zemini, saydam) sonra ve tam renkte çizilir. Opak nesnelerdeki kritik kızıl ton maskesiyle korunur.
2. Kahramanın bedeni `AstralVoid` ile bir kez daha çizilir (rendering layer). Malzeme takası yoktur. Silah silüete girmez, çünkü köşelerini kendi kırılma ötelemesi taşır.
3. Soluk altın hale kahramanın arkasındadır ve süre azaldıkça kapanır. Altının ışıdığı tek yer burasıdır. Okunmazsa silüet değil `AstralVfxDirector.haloThickness` artırılır.
4. Glitch, Dash kopyası, dalga ve anlık ışık bastırılır; iz ince ve pürüzsüz bir boşluk şeridine döner.

## 7. Efekt çalışma zamanı

- `AstralVfxDirector` mevcut olaylara abone olur ve oynanışa yazmaz. **Duraklama ve sarsıntı yalnız `ImpactDirector`'dadır.** Efektlerin rastgeleliği `UnityEngine.Random` akışını tüketmez.
- **Mekanik yay:** `AstralFxBatch.AddArc` oyun düzleminde daire dilimi çizer. Açı ve erişim, saldırıdan sonraki karede canlı `WeaponArcVisual.arcAngle/range` alanlarından okunur; `OnAttackStarted` verisindeki `range` perk erişimini içermez. `WeaponArcVisual` kapatılmaz (savunma sektörünü de o gösterir); bu katman onu yalnız **okur**. Dilimdeki rengi ve kalınlığı dilim tarafının kapısındadır. Tek yazma `BladeSweep.showInGame`'dir: oyuncunun örneğinde kapatılır, çıkışta geri yüklenir.
- **Bıçak izi:** `AstralBladeTrail` gerçek `BladeBase`/`BladeTip` noktalarını örnekler; kareler arası Catmull-Rom ile 8 alt adım üretir. Görünürlük ve uç genişliği (`speedWidth`) uç hızından gelir. İz bir hilaldir: iç kenar kuyruğa doğru daralır, dış kenar `max(mekanik menzil, gerçek uç uzaklığı)` ile sınırlıdır (`LimitReach`). Mekanik sektörün dışında görünürlük %70'e iner (`OutsideSector`). Efekt saatinde ölçeksiz pay yalnız `timeScale < 0.99` iken kullanılır. İzin taradığı açı ölçülür (`LastSweep`). **Hasar yetkisi yaydadır:** iz mekanik yaydan belirgin biçimde geniş olabilir (bölüm 8) ve isabet alanı gibi okunma riski vardır.
- **Anlık efektler:** kıymık, parlama, mühür, şok, kırık çizgi, içe çökme, vurgu çizgisi, hale ve yay tek ağ ve tek malzemeyle çizilir (havuz 320).
- **Mühür kırılması ve hasar (`AstralSealBreak`):** `Material`, `TryDeath(konum, ölçek, fraksiyon, enerjiHedefi)` ve `TryHurt(konum, şiddet, yön)`. Kapı kapalıysa ya da yönetmen hazır değilse `null`/`false` döner; çağıran taraf eski efekti oynatır. Shader `TempoBodyFX`'in MPB adlarını okur, `DeathSlice`'ın süresi ve hareketi değişmez. `VfxSetup` `M_AstralSealBreak`'i üretir ve `AstralVfxLibrary`'ye bağlar (manifest malzemesi değildir). Halka ve parlak kırmızı yoktur, fraksiyon yalnız kıymık tonunu seçer. Art arda ölümlerde kıymık azalır. Enerji parçacığı havuzu 16'dır. `TryHurt`'e yön verilmezse en yakın düşman kullanılır; bu, asıl saldırgan olmayabilir.
- **Kumaş ayrımı:** `AstralSurface`, kahraman olmayan karakterlerin açık ve sıcak olmayan kumaşını lavanta griye çeker ve bütün karakterlerin ışığını yumuşak doyurur. Dokular değişmez. Bu yalnız Muhafızı değil, açık kumaşlı bütün düşmanları etkiler.
- **Dash:** en çok üç pişirilmiş poz (`BakeMesh`). İlk Dash ağları ayırır, sonrakiler yeniden kullanır. 44 bin üçgenlik kahramanda pişirme bedeli vardır.
- **Glitch:** yalnız olay noktasında, yerel kırık cam merceği (ekran yüksekliğine göre yarıçap: mikro 0,055, orta 0,135, büyük 0,18). Sınır 2 / 3 / 4 kare; aynı boyda iki glitch arası en az 0,30 / 0,90 / 2,50 sn. Aralığa takılan istek `AstralGlitch.Suppressed` ile sayılır. Geçiş yalnız glitch sürerken eklenir. `TempoSettings.NeonEffects` şiddeti, `GameFeel.FlashMultiplier` parlamayı çarpar; ters ton mordur.
- **Koruma maskesi (`AstralScreenGuard`):** glitch merceği ve T3 kırılma dalgası kahramanı, uyarı yaylarını ve yaysız uyarıları bozmaz. Uyarı dizilerini kanal gölgesi için de yayımlar.
- **T3'e yükseliş (`AstralBreakWave`):** 0,32 sn'lik ince kırılma dalgası; 0,12 sn'lik kontrast sıkışması yalnız karartır. T3'te eski şok halkası çizilmez. Geçişin mekanik zamanlaması değişmez.
- **Ön plan (`AstralForeground`):** kadrajın alt köşelerinde iki koyu silüet. Yalnız sahne kamerasında çizilir, collider ve gölge yoktur. Kahramana, düşmana ya da uyarıya değince söner (`Protect`, `Fade`). Prefab ve malzeme başvurularını dilim verir.
- **Parça anahtarları (`AstralFeatures`):** `Trails`, `Channels`, `Foreground`. Varsayılan açıktır, diske yazılmaz, her Play'de sıfırlanır. Kapatılan parçanın nesnesi ve malzemesi bellekte kalır; bu parçaların render hedefi, ek ışığı ya da yansıması yoktur.
- **Yalnız ölçüm anahtarları:** `AstralGlitch.Muted`, `AstralGlitch.NeonOverride`, `AstralBreakWave.Muted`, `AstralBreakWave.PreviewAge`, `AstralScreenGuard.Disabled`, `AstralScreenGuard.ChannelShadeDisabled`, `AstralVfxDirector.LegacyFxClock`, `AstralFxBatch.MuteArcs`. Oyun kodu bunları açmaz; testler PlayerPrefs'e yazmaz.

## 8. Doğrulama ve ölçümler

Sayılar izole kopyada, gerçek dilim sahnesinin 35° kamerasında alınan karelerdendir (1920×1080, `VfxSlicePlay`). Oyuncu build'i ölçümü değildir. Son üç tur: **S** (son malzeme düzeltmesinden önce), **T** (son görsel ayarlar; T4'ün varlığa yazma düzeltmesinden önce), **U** (T ile aynı çalışma zamanı kodu; testte yalnız SMAA'sız eş kareler eklendi). `VfxSlicePlay` üçünde de `ok=false` verir; nedenleri aşağıdadır, sınırlar gevşetilmedi. `VfxPlaytest` T'de geçti. Dilim tarafının kapı kapalı karşılaştırması bu kodla henüz koşulmadı.

**Ton** (dövüş alanı, sRGB parlaklık; doygunluk medyan):

| Kare | P5 | P50 | P95 | Doygunluk |
|---|---|---|---|---|
| 05 referans | 0,074 | 0,174 | 0,476 | 0,36 |
| 06 referans | 0,066 | 0,187 | 0,620 | 0,47 |
| T turu T0 | 0,078 | 0,169 | 0,338 | 0,32 |
| T turu T1 | 0,078 | 0,169 | 0,320 | 0,44 |
| T turu T2 | 0,095 | 0,176 | 0,322 | 0,44 |
| T turu T3 | 0,103 | 0,192 | 0,341 | 0,47 |

P95, S'ye göre düştü (T1 0,376 → 0,320; T3 0,469 → 0,341). Kakma parlaması kısıldı, ama kadraj da turdan tura değişiyor; payları ayrılmadı (U'da T1 0,337, T3 0,405). En parlak vurgular referansın gerisindedir. T'de kadraj kenarlarının %11,3–11,7'si 0,02'nin altındadır (05 %3,8, 06 %6,2). En güçlü aday koyu ön plandır; ayrı ölçülmedi.

**Kule önü.** Beyaza yakın şerit ıslak zeminden değil, altın kakmanın metal parlamasından geliyordu. Ölçülen bölgede en küçük kanalı 235 ve üstünde olan piksel S, T ve U'da, Bloom açıkken de kapalıyken de **0**'dır. 200 ve üstündeki pikseller kahramanlı T1 karesinde 2254'ten (S) 188'e (T) indi. Kadrajlar aynı değildir ve kutuya kaidenin beyaz halkası da girebilir (U'da 869–1330). Şeridin kaybolduğu yakın karelerde gözle doğrulandı. Mor izin alt bölümü hâlâ geniştir. T'nin T1 karesinde kahraman izin üst kısmında durur; üst gövde/zemin oranı 3,98'dir.

**Kahraman kontrastı** (üst gövde/zemin, doğrusal parlaklık, hedef 2:1; kahramanlı ve kahramansız eş kareler):

| An | S | T | U |
|---|---|---|---|
| Oturmuş T0 / T1 / T2 / T3 | 2,43 / **1,96** / 2,38 / 2,54 | 6,18 / 3,98 / 4,51 / 3,28 | 3,52 / 2,36 / 3,35 / 3,25 |
| Flaş T0 / T1 / T2 / T3 | 2,31 / 2,10 / **1,78** / 2,10 | 5,82 / 3,89 / 4,29 / 3,28 | 3,45 / 2,89 / 3,52 / 3,43 |
| T3'e yükselişin tepesi | 4,04 | 3,93 | 4,52 |
| Muhafızlı kalabalık T0 / T1 / T2 / T3 | 3,87 / 3,09 / 3,51 / 3,00 | **1,44 / 1,08 / 1,05 / 1,06** | 3,59 / 3,83 / 4,52 / 4,28 |
| `dovus_300` | **1,60** | **1,12** | **1,08** |
| `dovus_600` | 2,81 | 2,37 | 2,88 |

**2:1 hedefi her yönde sağlanmıyor.** T'nin kalabalık karelerinde kahraman sola dönüktür ve kemik rengi astarı görünür: koyu ve açık kumaş ortalamada birbirini götürür. Kahraman gözle okunuyor, ama ölçü tutmuyor. `dovus_300` üç turda da hedefin altındadır.

**Dar kenar ışığı zayıftır.** S'nin kalabalık T3 karesinde görünen kahraman piksellerinin yalnız %5,2'si ışıkla 0,10'dan fazla, %0,5'i 0,35'ten fazla parlar. Yan yana karede saç ve omuzda kopuk noktalar görülür; kesintisiz bir kenar çizgisi oluşmaz.

**Tempo Kanalları.** Erişim T0–T3'te 0 / 0,358 / 0,494 / 1,03. T1 (yalnız kule halkası), T2 (kol ve kısmen yanan dış halkalar) ve T3 (bütün halkalar) karelerde ayırt edilir; uzaktan bazı çizgiler hâlâ pembemsi görünür. Kanal piksellerinin toplam parlaklığının P99'u uyarı alanınınkinden S'de (0,525 / 0,756) ve U'da (0,545 / 0,558) düşük, T'de (0,543 / 0,498) **yüksektir**. Yani uyarıdan sönük kalma koşulu her karede sağlanmıyor. Bu değer altını ve zemini de içerir; kanalın kendi katkısının P99'u 0,21–0,23'tür.
- **Uyarının altı:** normal çiftte 6 (S), 153 (T) ve 20 (U) piksel parlar; gölge kapalıyken 250, 23.874 ve 1.882. U'da Bloom kapalıyken 19 olan sayı, SMAA da kapatılınca **0**'a iner. Kalan pikseller, kapalı karedeki eski ışımanın değiştirdiği SMAA kenarlarıdır. Kanıt yalnız U'nun sahnesindendir.
- **`StepRing`:** S'deki ölçüm geçersizdi, çünkü üç halkanın ortak merkezi arenanın ortasına düşüyordu. Düzeltilmiş test kuledeki halkayı gizler (en az 268.193 piksel değişir). Kanal açılınca T0–T3'te parlayan piksel SMAA açıkken U'da 0 / 36 / 114 / 52, SMAA kapalıyken **0 / 0 / 0 / 0**'dır. Halka T1'de kanalla yanmaz. Kaidedeki beyaz halka kanaldan bağımsızdır ve T0'da da yanar. Kareler: `dilim_U/stepring_T*`.
- **Merkez yıldız:** damarlar 4K karede süreklidir. Bağlantı uçlarındaki küçük kayma 1080p oyun kamerasında göze çarpmaz; geometri değişmedi.

**İzler.** Dikilitaş'ın beyaz kenarı incedir ve uca doğru azalır. Hedefin yanındaki kopuk mor parça **mekanik yaydır**: 21. karede yalnız yay gizlenince 2985 (T) ve 2575 (U) piksel değişir, parça kaybolur ve geriye ince bir çizgi kalır. Karede düşman uyarısı yoktu. Yay gerçek isabet alanını gösterdiği için kaldırılmadı; kopuk görünümü sürer. İkiz Kıymık en geniş anda ekranın %0,14'üdür; iki ayrı renkli hilal yakın karede seçilir, ama 1080p'de küçüktür ve ters yön net okunmaz. Menzil büyütülmedi.

**Glitch.** Maske: uyarı yayının içinde değişen piksel S, T ve U'da, Bloom açıkken de kapalıyken de **0**; maskesiz 18.535 / 23.796 / 21.457. En uzun kesintisiz süre 3 kare, etkin kare oranı son iki turda %2,6–3,7. `FlashMultiplier` 1'den 0'a inince parlama artışı T'de 5577'den 1851'e, U'da 6085'ten 2047'ye iner; `NeonEffects` 0 iken glitch tetiklenmez (ölçüm geçersiz kılmasıyla, PlayerPrefs'e yazılmadan). Doğal Clash S'de 2, T'de 1, U'da 0 kez yakalandı; aynı tip önce/sonra eşi alınmadı.

**Ön plan.** 30/35/40/45° ve çapraz 35° kameralarda, 16:9 ve 16:10'da en geniş alan %4,97 (sınır %8). Korunan noktada ilgili taraf 1→0→1 söner. HUD ile çakışma burada görülmedi, çünkü kamera yakalaması HUD'u çizmez.

**Ölüm.** Dört düşman türünde birer patlama; art arda 5 ölümde 5 patlama, havuz en çok 44/320.

**Gameplay testi (`VfxPlaytest`)** T'de geçti: kapı kapatılınca pipeline geri yüklenir, mekanik yay canlı değerle aynıdır, `Director.Step` ölçülen anlarda 0 bayt ayırır. Ölçüm iz güncellemesini, Dash pişirmesini ve gerçek olay anlarını kapsamaz. Bu test normal oyunun görüntü eşitliğini kanıtlamaz.

**Varlık bütünlüğü.** Çalışma anında varlık malzemesine yazılmaz. T4 silüeti, `_AstralVoidFade` globalini yalnız kendi çiziminde kurar ve hemen sıfırlar (0 etkisizdir). Glitch, kırılma dalgası ve T4 derecesi, diske kaydedilmeyen `screenMaterial`'ı kullanır. `VfxAssetIntegrity` gerçek dilimde iki tur koşar: A (kopyanın Play ayarı; domain reload açık) T0→T4→T0 ve sahne kapanışı; B (domain reload kapalı) T4 yarım açıkken Play'den çıkış. T4 önizlemeyle açılır, çizim yolu gerçek T4 ile aynıdır. Her aşamada 580 dosyanın SHA-256'sı, seçili aşamalarda bellekteki 125 dilim varlığı karşılaştırılır. Yeni kodda dilimde değişen dosya ve bellek varlığı 0'dır; sahne kapanınca pipeline geri döner, test başında, sahne kapanınca ve iki turun sonunda çalışma anı Astral malzemesi yoktur. Eski kod aynı testte 15 sorunla kalır: `_Coverage` 0,284–0,712 olur ve `SaveAssets` `M_AstralEclipse.mat`'e yazar. Dilim dışındaki tek fark olan `EditorSettings.asset`'i, kopyada domain reload ayarını değiştirip geri alan testin kendisi yazar.

### Performans ayar noktaları

**Güvenilir saf GPU ölçümü yok.** Vitrin ölçümü (RTX 4060 Laptop, 1080p) CPU ve GPU duvar saatidir ve son kod değişikliklerinden öncedir. Derisiz sahnede düzlemsel yansımanın farkı yaklaşık 3,1 ms'dir. Toplam 90 ms'nin büyük bölümü, vitrinin her çizimde yeniden hesaplattığı deri ağlarından gelir; oyun maliyeti sayılmaz. "Olası etki" sütunu **tahmindir**. Ölçüm gelmeden kalite düşürülmez.

| Geçiş | Ayar yeri | Not | Olası etki ve görüntüyü en az bozan azaltma (tahmin) |
|---|---|---|---|
| Ay gölgesi | `AstralPipeline`; kaynağı `VfxSetup` (4096, 75 m, 2 kademe, yumuşaklık 3) | asset'te yapılan değişikliği sonraki kurulum ezer | yüksek: önce yumuşaklık 3→2, sonra çözünürlük 4096→2048, en son uzaklık 75→60 m |
| Düzlemsel yansıma | `AstralRenderSettings`: `planarReflection`, `reflectionScale`, `reflectionFar` | kurulum `reflectionFar`'ı kod varsayılanına döndürür, ölçeğe dokunmaz | orta: ölçek 0,5→0,35. Kapatılınca yalnız çevre küpü kalır, görüntü belirgin değişir |
| MSAA 4× ve SMAA | `AstralPipeline` (`VfxSetup`); SMAA `AstralRenderScope` kodunda | ikisi birlikte çalışır | orta: MSAA 4→2 |
| SSAO | `AstralStageRenderer` (`VfxSetup`) | `Downsample` zaten açık | düşük–orta |
| Bloom | `AstralVolume` ve `AstralVolumeT3` (`VfxSetup`) | yüksek kalite filtre açık | düşük: yüksek kalite filtreyi kapatma |
| Işık sütunları | zemin malzemesi, `_Column` | 0 olunca ek ışık döngüsü atlanır; maliyet pikseldeki ışık sayısıyla artar | düşük–orta; kapatmak görüntüyü belirgin değiştirir |
| Derinlik dolgusu, T2–T3 ışık levhaları | ortak shader kodu | **profilden ayarlanamaz** | düşük |
| Kahraman ışığı | `AstralTempoDriver.heroLight` | kurulum kod varsayılanını yazar | düşük |
| Sis | yerleşimin `atmosphere` bölümü, `AstralRenderSettings.farFog*` | shader içindedir, ayrı geçiş değildir; yerleşimdeki sis kartları saydam üst üste çizimdir | shader düşük, kartlar değişken |
| Glitch | olay başına boy ve şiddet VFX profilinde; süre ve aralık `AstralGlitch` kodunda | ekran geçişi yalnız glitch sürerken eklenir | düşük, kısa süreli |
| Mühür kırılması | `M_AstralSealBreak` | yalnız ölen gövdede, piksel başına 27 hücre; `_Cells` parça boyudur, maliyeti azaltmaz | kısa süreli, kalabalık ölümde artar |
| Bıçak izi | `AstralFeatures.Trails` | tek ağ, saydam | düşük |
| Tempo Kanalları | `AstralFeatures.Channels` | zemin ve kakma shader'ında; uyarı sayısı kadar döngü | düşük |
| Ön plan | `AstralFeatures.Foreground` | iki ağ, ek geçiş yok | düşük |

Ay ışığının ve diğer ışıkların sayısı, menzili ve gölgesi yerleşim dosyasındadır. Dilim bütün kalite seviyelerinde aynı pipeline'ı kullanır; oyun kalite ayarı bu değerleri değiştirmez.

### Bilinen sınırlar

- 05/06'ya göre en parlak vurgular geridedir. Islak izler kırıktır, ama 05'teki kadar uzun ve net değildir; kule önündeki izin alt bölümü geniştir.
- Kahramanın 2:1 oranı bakış yönüne bağlıdır. Dar kenar ışığı zayıftır.
- Dikilitaş'ın mekanik yayı kopuk bir parça gibi görünebilir. İkiz Kıymık'ın izi 1080p'de küçüktür.
- Kanal çizgileri uzaktan pembemsi okunabilir ve her karede uyarıdan sönük değildir. T2'de iki dış halka kısmen yanabilir.
- Ön plan koyudur, kadraj kenarındaki ezilmiş siyahı artırıyor olabilir (ayrı ölçülmedi).
- Bıçak izi mekanik yaydan geniştir; isabet alanını zemin yayı gösterir.
- Bu kodla oyuncu build'i alınmadı; shader varyantları ve GPU maliyeti dilim tarafında ölçülecek.
- V1–V2 silah shader'ı eşitliği yalnız `fay_hatti`'nde ve dokular kapalıyken ölçüldü.
