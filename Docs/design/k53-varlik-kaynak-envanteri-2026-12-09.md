# K53: Dağıtılan varlıkların kaynak ve lisans envanteri (2026-12-09)

Durum: salt okunur envanter. Hiçbir varlık silinmedi, değiştirilmedi, taşınmadı. Bu belge hukuki garanti vermez, hukuki görüş değildir; yalnız depoda bulunan kanıtı listeler.

Dayanak: depo HEAD `d72a6a62` (2026-12-09). Ekleme tarihleri `git log --diff-filter=A` ile alındı. "Lisans kanıtı" sütunu yalnız depoda dosya olarak bulunan kanıtı sayar. Kullanıcının sözlü beyanı (ör. "AI ile üretildi", "lisansını ben onaylıyorum") kayıtlı olsa bile tek başına üçüncü taraf kaynak izni kanıtı sayılmadı; beyan olarak ayrıca belirtildi.

Etiketler: KANIT = dosya yolu verilen bulgu. NOT_VERIFIED = depoda kanıt yok. "Build" sütunu: evet = Resources altında ya da koddan/prefabdan referanslı (kanıt yolu yazılı), belirsiz = emin olunamadı.

Build kaynağı: `ProjectSettings/EditorBuildSettings.asset` sahneleri `MainMenu`, `Hub`, `Gameplay` (3 sahne). `Resources/` altı otomatik girer. Astral varlıkları (`Art/Generated/**`, `Art/Models/Arena` vb.) çalışma anında `AstralAssets.Load` ile yüklenir; build'de `Resources/AstralAssetRegistry` (build öncesi `AstralAssetRegistryBuilder` kurar, depoda dosyası YOK) aracılığıyla girer (`Assets/_Project/Scripts/AstralSlice/AstralAssets.cs:8-48`). Bu yüzden Astral grupları için "build" sütunu çoğunlukla "belirsiz (kayıt build'de kuruluyor)".

## 1. Bulgu özeti (en önemlisi)

| # | Bulgu | Kanıt |
|---|---|---|
| 1 | "Modern tiles_Free" paketinin LICENSE.txt'i **yalnız ticari olmayan** kullanıma izin veriyor ("YOU CAN'T USE THE ASSET IN COMMERCIAL PROJECTS"). Paketten `Interiors_free_48x48.png` dilimi `Door.prefab` içinde bir SpriteRenderer'da referanslı; `Door.prefab` `AstralAssets.RequiredPaths` içinde (build'e kayıt yoluyla giriyor). | `Assets/_Project/Art/Assets/Modern tiles_Free/LICENSE.txt`; `Assets/_Project/Prefabs/Rooms/Door.prefab:448` (guid 90d6db7a... = `Interiors_free_48x48.png.meta`); `Scripts/AstralSlice/AstralAssets.cs:19-23`; `AstralRoom.cs:26,115` |
| 2 | Mixamo animasyonları için depoda lisans METNİ yok; yalnız proje içi özet var (`donors.json`: "oyun içinde kullanım serbest; ham yeniden dağıtım ve AI eğitimi yasak"). Ham `Hero_*.fbx` Mixamo dosyaları depoda duruyor (git'te); "ham dosyanın yeniden dağıtılması yasak" notuna göre depo/yedek paylaşımı ayrıca değerlendirilmeli. | `Tools/AssetStudio/specs/moves/donors/donors.json`; `Docs/AssetStudio/ANIMASYON_FABRIKASI.md:132-134` |
| 3 | Üç müzik (BGM_*.wav) için kaynak, üretim aracı/servisi ve lisans kanıtı yok. Commit mesajı yalnız "Add adaptive music tracks". | `Assets/_Project/Resources/Audio/Music/`; commit `55ffb451` (2026-11-28) |
| 4 | `2D Pixel Art Icon` ve `2D Pixel Spaceship` paketlerinin lisans metni yok; yalnız tanıtım amaçlı ReadMe.pdf var (bir e-posta ve site adresi; lisans içermiyor). | `Assets/_Project/Art/Assets/2D Pixel Art Icon/2D Pixel Art Icons Swords/ReadMe.pdf` |
| 5 | AI ile üretilen/yardımla üretilen varlıkların (Reward ikonları, HUD sprite'ları, Art Bible referans görselleri) hangi model/servisle üretildiğine ve onun kullanım koşuluna dair depoda kanıt yok (referans görseller için model adı `gpt-image-2.6-sunburst` defterde var ama kullanım koşulu metni yok; üstelik bunlar build'e girmiyor). | bkz. satır 14, 15, 24 |

## 2. Varlık grupları

Sütunlar: grup / yol | dosya (git, .meta hariç) | kaynak | üretim yolu | sürüm / eklenme | lisans, atıf, izin kanıtı | build | not

### 2.1 Üçüncü taraf hazır paketler

| Grup / yol | Dosya | Kaynak | Üretim yolu | Eklenme | Lisans / atıf kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Art/Assets/Modern tiles_Free/` | 66 (64 png) | Üçüncü taraf ücretsiz sürüm ("free version", tam sürüm 1,20 USD), yayıncı adı dosyada yok | Hazır paket | 2026-04-11, `face51ac` "Import and reorganize art assets" (mesaj "third-party/free art packs" diyor) | `LICENSE.txt` VAR: ticari kullanıma KAPALI, ticari projede düzenlenmiş kullanım da yasak. `READ ME.txt` VAR (satış notu). Atıf istemi yok. | Evet, kısmen: yalnız `Interiors_free_48x48.png` Door.prefab'tan; diğer 73 GUID için başka referans bulunmadı (örneklendi) | KRİTİK: ticari yayın söz konusuysa kaldırma ya da tam sürüm lisansı gerekir (karar kullanıcıda; silme önerilmiyor, yalnız tespit). Sarı renkle (1, 0.907, 0) boyanmış kapı yer tutucusu gibi duruyor (Door.prefab:449) |
| `Assets/_Project/Art/Assets/2D Pixel Art Icon/` | 3 (1 png, 1 pdf) | Üçüncü taraf; ReadMe.pdf yazar e-postası ve site verir (`ooosuperpositionprinciple@gmail.com`) | Hazır paket | 2026-04-11, `face51ac` | Lisans metni YOK; ReadMe.pdf lisans içermiyor. NOT_VERIFIED | Evet: 17 dosya GUID ile referans veriyor (örnek: `Prefabs/Enemies/Enemy_Dummy.prefab`, `ScriptableObjects/Weapons/Ebeveyn/Weapon_Ebeveyn_*.asset`) | Silah ikonu olarak kullanılıyor görünüyor |
| `Assets/_Project/Art/Assets/2D Pixel Spaceship - Two Small Ships/` | 16 (1 png) | Üçüncü taraf | Hazır paket | 2026-04-11, `face51ac` | Lisans/atıf dosyası YOK. NOT_VERIFIED | Muhtemel evet: `Prefabs/Projectiles/Projectile_Caster/Dasher/Deadeye.prefab` GUID ile referans veriyor; `Projectile_Caster` `Enemy_Caster.prefab` içinde | Mermi görseli olarak. Güncel yol `ProjectileVisual3D` ise sprite kullanılmıyor olabilir: belirsiz |
| `Assets/TextMesh Pro/` (şablon içeriği, EmojiOne dahil) | 7 dosya (git): ttf, SDF asset, mat, txt | Unity TextMesh Pro paketi içe aktarımı; LiberationSans; EmojiOne örnek emojileri | Unity "TMP Essentials" | 2026-03-02, `919f22a4` Initial commit | `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt` VAR (SIL OFL); `Assets/TextMesh Pro/Sprites/EmojiOne Attribution.txt` VAR ama yalnız "lisans koşullarını sitelerinden inceleyin" diyor, lisans metni içermiyor: EmojiOne için NOT_VERIFIED (EmojiOne sprite sayfası depoda var mı bakılmadı) | Evet (Resources/ altı + TMP varsayılanları); EmojiOne sprite asset kullanımı belirsiz | Unity'nin kendi paket lisansı depoda ayrı yok (bkz. 2.4) |

### 2.2 Fontlar

| Grup / yol | Dosya | Kaynak | Üretim | Eklenme | Lisans kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Resources/Fonts/Inter.ttf` | 1 | Inter (açık font) | İndirme | 2026-11-26, `2d18003c` | `OFL-Inter.txt` VAR (aynı klasör) | Evet (Resources) | name tablosu okunmadı (SINIR) |
| `Assets/_Project/Resources/Fonts/ChakraPetch-Bold.ttf`, `ChakraPetch-Medium.ttf` | 2 | Chakra Petch | İndirme | 2026-11-26, `2d18003c` | `OFL-ChakraPetch.txt` VAR | Evet (Resources) | Aynı |
| `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` | 1 | Liberation Sans | TMP şablonu | 2026-03-02 | `LiberationSans - OFL.txt` VAR | Evet | |

### 2.3 Animasyonlar

| Grup / yol | Dosya | Kaynak | Üretim | Eklenme | Lisans kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Art/Animations/Hero/Hero_{Idle1,Idle2,Idle3,Run,Slash1,Slash2,Slash3,Parry,Hit,Dodge,Death}.fbx` | 11 fbx | Adobe Mixamo ("FBX for Unity, Without Skin, 30 fps") | İndirme; `Art/Animations/Hero/BENIOKU.md` | 2026-11-26, `3a34335c` | Depoda Mixamo lisans METNİ yok. Yalnız `donors.json` özeti (10 donör; `Death` donör listesinde yok). NOT_VERIFIED (metin) | Belirsiz: kodda adla referans yalnız Editor betiklerinde (`CombatAnimationSetup.cs:22`, `HeroAnimationImporter.cs:40`); runtime'a `CombatAnimationLibrary.asset`/Hero.controller üzerinden girer, GUID taraması yapılamadı (zaman aşımı) | Mixamo kullanım koşulları (Adobe) kullanıcı tarafından yeniden okunmalı |
| `Assets/_Project/Art/Animations/Hero/Hero_{Sword_LTR,Sword_RTL_fayhatti,Sword_RTL_kirikakor,Greatsword_Overhead_dikilitas,DualBlades_RTL_ikizkiymik}.fbx` + `.move.json` | 5 fbx, 5 json | Stüdyo üretimi; gövde donörleri Mixamo (`ANIMASYON_FABRIKASI.md:132`: "Saldırı gövdelerinin çoğu iki Mixamo savuruşuna dayanır") | `Tools/AssetStudio` hamle çözücü (`anim_factory`), tarif `Tools/AssetStudio/specs/moves/*.json` | 2026-11-30 ila 2026-12-05 | Türev iş: kaynak Mixamo (yukarıdaki durum geçerli). Ayrıca Kimodo (NVIDIA Open Model License) "yalnız bacak" denemesi için anılıyor; hangi klibin Kimodo kullandığı `ANIMASYON_FABRIKASI.md:134` metninde belirsiz. NOT_VERIFIED | Belirsiz | Türev işin Mixamo koşullarına etkisi hukuki yorum gerektirir |
| `Assets/_Project/Art/Animations/AstralV2/Hero/` ve `/Enemy/` | 148 + 175 fbx (+ 323 `.move.json`) | Stüdyo üretimi (Mixamo olmayan ad kalıbı `Enemy_Assassin_Guard`, `Enemy_BossEcho_Cast`...) | `anim_factory` hamle çözücüsü; donör Mixamo (aynı not) | 2026-12-01 `2863e5d4`; son 2026-12-05 `a6528ee6` (Örs Parçası klipleri) | Mixamo donör notu geçerli; AstralV2'ye özgü lisans kaydı yok. NOT_VERIFIED | Belirsiz (AstralAssetRegistry; `AstralGameplayLook.AnimationsPath`) | |
| `Assets/_Project/Art/Generated/Animations/Npc/` | 22 fbx | Stüdyo üretimi (`anim_npc`) | `Tools/AssetStudio` NPC klip hattı | 2026-12-05, `1c17dfb6` | Donör durumu belgelenmemiş. NOT_VERIFIED | Belirsiz | |

### 2.4 Modeller, dokular (Asset Studio ve Blender)

| Grup / yol | Dosya | Kaynak | Üretim | Eklenme | Lisans kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Art/Models/Hero/Hero.fbx` | 1 | `ArtSource/Hero/hero_esik.blend`: MPFB (MakeHuman) taban gövde + kostüm; `mixamorig:` iskelet | Blender, MPFB eklentisi 2.0.18 (`Docs/AssetStudio/research/06-yerel-arac-envanteri.md:18`) | 2026-11-26, `7f123ed1` | MPFB/MakeHuman taban mesh ve varlık lisansı depoda YOK. NOT_VERIFIED. Mixamo iskelet adlandırması lisans değil | Evet: `Prefabs/Player.prefab` referans verir | MPFB çıktı lisansı (varlık paketleri dahil) kullanıcı tarafından doğrulanmalı |
| `Assets/_Project/Art/Models/Enemies/` (12 fbx: Chanter, Duelist, Footman, GreatDemon, Imp, Inquisitor, Marksman, Paladin, Shade, Skirmisher, Trapper, Warlock) | 12 | `ArtSource/Enemies/*.blend`, betik `enemy_builder.py`, `demon_builder.py` | Blender betiği; aynı MPFB gövde (`research/02-karakter-rig-silah-hatti.md:92`) | 2026-11-26 `7f123ed1` / 2026-11-28 `4b994bc2` | MPFB notu geçerli. NOT_VERIFIED | Evet: 12 prefab referans verir (`Prefabs/Enemies/Enemy_*.prefab`) | Eski yol olabilir; Astral karakterler bunların yerini alıyor |
| `Assets/_Project/Art/Models/Props/` (6), `Models/Arena/ArenaKit.fbx` (1) | 7 | `ArtSource/Props/props_builder.py`, `ArtSource/Arena/arena_kit.blend` | Blender betiği (kod tabanlı üretim) | 2026-11-26 / 2026-11-28 | Dış varlık kullanımı belgelenmemiş; betik tabanlı üretim. NOT_VERIFIED (dış öğe yok iddiası doğrulanmadı) | Evet: `Hub.unity`, `Door.prefab`, `Room_*_Arena.prefab` referans verir | |
| `Assets/_Project/Art/Generated/Characters/` (düşman, boss, NPC, hero_esik) | 306 (30 fbx, 246 png) | Stüdyo üretimi | `Tools/AssetStudio` karakter fabrikası: tarif JSON (`specs/characters/*.json`) → MPFB gövdesinden türetilmiş modüller → bake'li PBR atlas (`Docs/AssetStudio/KARAKTER_FABRIKASI.md:3`). Gövde MPFB'dir | 2026-12-01 `2863e5d4`; NPC 2026-12-05 `1c17dfb6` | Dokular "proje içi üretim"; `V2_SOZLESMESI.md:92` `LISANSLAR.json` tutulacağını söylüyor ama dosya DEPODA YOK (`find` ile arandı). MPFB notu geçerli. NOT_VERIFIED | Belirsiz (AstralAssetRegistry) | |
| `Assets/_Project/Art/Generated/Environment/astral_gothic/` | 218 (120 fbx, 84 png, 14 json) | Stüdyo üretimi | `Tools/AssetStudio` çevre fabrikası; `Docs/AssetStudio/CEVRE_FABRIKASI.md:168`: "bütün doku ve modeller proje içi üretimdir; dış varlık yoktur" (belge beyanı, bağımsız doğrulanmadı) | 2026-12-01 `2863e5d4`; 2026-12-04 `862fb8b3` | Belge beyanı var, ayrı lisans dosyası yok. Beyan olarak kaydedildi | Belirsiz (kayıt) | |
| `Assets/_Project/Art/Generated/WeaponsV2/` (12 fbx, 40 png) ve `Generated/Weapons/` (5 fbx) | 62 + 9 | Stüdyo üretimi | `parametric-blender` (silah) `Tools/AssetStudio/specs/weapons/` | 2026-11-30 `1b6e93c3`; 2026-12-01; 2026-12-04 `162def6b` | Ayrı lisans kaydı yok. NOT_VERIFIED | Belirsiz | `Generated/Weapons/` (eski prototip) kullanımda mı belirsiz |
| `Assets/_Project/AstralSlice/Textures/` (T_AstralBrush/Cracks/Mist.png, AstralEnvironment.asset) | 4 | Stüdyo üretimi (VFX fabrikası) | `Docs/AssetStudio/VFX_FABRIKASI.md` hattı; üretici betik doğrulanmadı | 2026-12-01 `2863e5d4` | Ayrı lisans kaydı yok. NOT_VERIFIED | Belirsiz (AstralSlice) | |

### 2.5 Arayüz görselleri

| Grup / yol | Dosya | Kaynak | Üretim | Eklenme | Lisans kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Resources/UI/TempoMeter/` | 15 png | Kılıç tempo sayacı. Commit mesajı: "Sprite layers ... generated by `Docs/art/tools/gen_tempo_meter_sprites.py`"; "uGUI port of the Claude Design sword meter" | Betik ile üretim (`gen_tempo_meter_sprites.py`) | 2026-11-26, `91f181ca` | Kod ile üretilmiş görünüyor, dış öğe kanıtı yok; "Claude Design" tasarımının kullanım koşulu depoda yok. NOT_VERIFIED | Evet (Resources) | |
| `Assets/_Project/Art/Assets/RewardIcons/` | 6 png (dmguppng, goldpng, healpng, healthuppng, tempobladeicon, tempopng) | Kaynak belirsiz (ad kalıbı bir dışa aktarımı düşündürüyor; tahmin) | Bilinmiyor | 2026-04-11 `face51ac` | NOT_VERIFIED | Evet: `ScriptableObjects/Rewards/GoldReward.asset`, `HealReward.asset`, `MaxHealthReward.asset`, `ProjectSettings/ProjectSettings.asset` (ikon) referans verir | `ProjectSettings.asset` bu klasördeki bir görseli oyun ikonu olarak kullanıyor olabilir (tahmin; GUID eşleşmesi bakıldı, dosya adı doğrulanmadı) |
| `Assets/Screenshots/` | 4 png | Oyun içi ekran görüntüleri | Ekran yakalama | 2026-03-02 Initial commit | Kendi içeriğimiz; üçüncü taraf kanıtı yok | Hayır görünüyor (Resources dışı, GUID referansı bulunmadı, örneklendi) | |

### 2.6 Sesler

| Grup / yol | Dosya | Kaynak | Üretim | Eklenme | Lisans / izin kanıtı | Build | Not |
|---|---|---|---|---|---|---|---|
| `Assets/_Project/Resources/Audio/Music/BGM_BladeInMotion.wav`, `BGM_DormantHeart.wav`, `BGM_FracturedTempo.wav` | 3 wav | Kullanıcının müzikleri (KORUNUR). Üretim aracı/servisi depoda yazılı değil | NOT_VERIFIED | 2026-11-28, `55ffb451` "Add adaptive music tracks" | Lisans/izin/kaynak kanıtı YOK. NOT_VERIFIED | Evet (Resources, `MusicManager`) | Kullanıcı beyanı varsa kayda geçirilmeli; beyan tek başına izin kanıtı değil |
| `Assets/_Project/Resources/Audio/Music/Katman/Perc_Tick.ogg`, `Perc_Pulse.ogg`, `BGM_BladeInMotion_vurus.txt` | 2 ogg + 1 txt | Kodla sentez | `Tools/SesUretim/sentez.py` | 2026-12-04, `3ca35bef` | `Docs/design/ses-kaynaklari.md` "kodla üretilen, dış örnek yok" | Evet (Resources) | txt ölçüm verisi, `BGM_BladeInMotion` müziğinden türetilmiş |
| `Assets/_Project/Audio/Sfx/{Arena,Boss,Dash,Hit,Tempo}/` | ~30 ogg | Kodla sentez | `sentez.py` (numpy/scipy, sabit tohum) | 2026-12-04 `3ca35bef`; Boss 2026-12-05 `8dced532` | `ses-kaynaklari.md` ("proje malı"); depoda ayrı lisans dosyası yok, kaynak kod tek kanıt | Evet: ses kataloğu (`DefaultAudioCueCatalog.asset`) üzerinden; GUID taraması yapılmadı | `Sfx/Tempo/TierUp_T3.ogg` PerfectParry_Crack türetmesi içerir: aşağıdaki Parry izniyle aynı |
| `Assets/_Project/Audio/Sfx/Parry/PerfectParry_{Body,Crack,Ring}.ogg`, `Parry_{Body,Thud}.ogg` | 5 ogg | Kullanıcının Parry sesi (KORUNUR); `Tools/SesUretim/kaynak/PerfectParryVFX.wav`, `ParryVFX.wav` kaynaklarından türev | `sentez.py` düzenleme (kırpma, EQ, perde) | 2026-12-04 `3ca35bef`; kaynak wav'lar 2026-04-18 `18d8fa50` | `ses-kaynaklari.md`: "Kullanıcı onayı, 2026-12-04: Lisansını ben onaylıyorum lisanslı ayarlamıştık zamanında." Bu bir BEYANDIR; ilk kaynak, satın alma kaydı ya da lisans belgesi depoda YOK. NOT_VERIFIED (belge) | Evet | Kaynak wav'lar `Tools/SesUretim/kaynak/` altında, build dışı |
| `Assets/_Project/Audio/Sfx/Parry/Focus_*.ogg`, `Sfx/Dash/*`, `Sfx/Hit/*` | ~16 ogg | Kodla sentez | `sentez.py` | 2026-12-04 | `ses-kaynaklari.md` | Evet | |
| Kodda sentezlenen sesler (`ProceduralSfx`) | kod: `Scripts/Managers/ProceduralSfx.cs` | Kodla sentez (`CLAUDE.md` "Vuruş hissi") | Çalışma anında | n/a | Üçüncü taraf örnek yok; kodun kendisi | Evet | |

### 2.7 Üçüncü taraf Unity paketleri (`Packages/manifest.json`)

| Paket | Sürüm | Lisans kanıtı depoda |
|---|---|---|
| `com.unity.render-pipelines.universal` | 17.6.0 | YOK |
| `com.unity.inputsystem` | 1.20.0 | YOK |
| `com.unity.cinemachine` | 6.6.0 | YOK |
| `com.unity.ugui` | 2.6.0 | YOK |
| `com.unity.2d.*` (animation 16.0.1, aseprite 6.0.0, psdimporter 15.0.1, sprite 1.0.0, spriteshape 16.0.0, tilemap 1.0.0, tilemap.extras 9.0.1, tooling 4.0.1) | bkz. manifest | YOK |
| `com.unity.timeline` | 6.6.0 | YOK |
| `com.unity.visualscripting` | 1.9.12 | YOK |
| `com.unity.test-framework` | 1.8.0 | YOK |
| `com.unity.collab-proxy`, `ide.rider`, `ide.visualstudio`, `multiplayer.center`, `device-simulator.devices` | çeşitli | YOK (editör araçları, build'e girmez) |
| `com.unity.modules.*` (çekirdek modüller) | 1.0.0 | YOK |

Kanıt: `Packages/manifest.json`. Hepsi Unity Technologies paketidir; lisans metinleri paket önbelleğindedir (`Library/PackageCache`, git dışı) ve depoda ayrı dosya yoktur. Hiçbir üçüncü taraf (Unity dışı) paket yok (manifest'te scoped registry görülmedi). Unity Editor/Runtime lisans planı (Personal/Pro, splash) bu envanterde doğrulanamadı.

### 2.8 Dağıtılan varlık olmayan ama depoda AI üretimi içerik

| Grup / yol | Dosya | Kaynak | Lisans kanıtı | Build |
|---|---|---|---|---|
| `Docs/ArtBible/AstralFracture/*.png` (8 konsept) ve `referanslar/**` (34 referans görsel, `referanslar.zip` izlenmiyor) | ~42 png | Referans: OpenAI Images API, model `gpt-image-2.6-sunburst`, defter `referanslar/ledger.json`, katalog `KATALOG.md`, aracı `Tools/AssetStudio/imagegen/tb-imagegen.mjs` (maliyet 1,6484 USD) | Hizmetin kullanım koşulu metni depoda YOK. NOT_VERIFIED | Hayır (Docs) |

## 3. NOT_VERIFIED özeti (kullanıcının kapatması gereken eksikler)

NOT_VERIFIED kalan grup sayısı: **19** (2.1: 3 [Pixel Art Icon, Pixel Spaceship, EmojiOne]; 2.3: 4 [Mixamo metni, Sword_* türev, AstralV2, Npc]; 2.4: 7 [Hero.fbx, Enemies, Props/Arena, Characters, Environment, Weapons, AstralSlice textures]; 2.5: 2 [TempoMeter, RewardIcons]; 2.6: 2 [Music BGM, Parry kaynakları]; 2.8: 1 [AI referans görselleri]). Ek olarak 1 grup lisans ihlali riski taşıyor (Modern tiles_Free, kanıt VAR ama koşul ticari kullanıma kapalı).

En önemli 5 eksik:
1. **Modern tiles_Free**: ticari kullanım yasak; `Door.prefab` dolaylı olarak build'e giriyor. Ticari yayın planı varsa kaldırma (kapı görselini değiştirme) ya da tam sürüm satın alma kararı.
2. **Müzikler (3 BGM wav)**: kaynak, üretim aracı ve lisans/hak kanıtı yok.
3. **Mixamo**: lisans metni ve indirme kaydı yok; türev klipler (Sword_*, AstralV2, NPC) bu donörlere bağlı.
4. **MPFB/MakeHuman gövdesi** (Hero, düşmanlar, tüm Astral karakterler): taban mesh ve kullanılan varlık paketlerinin lisansı depoda yok.
5. **Parry sesi**: yalnız kullanıcı beyanı var; lisanslı kaynak belgesi (satın alma/lisans kaydı) yok. Pixel Art Icon / Spaceship paketleri ve AI ile üretilen UI/RewardIcons için de aynı belge eksikliği.

Diğer: `LISANSLAR.json` (V2_SOZLESMESI.md:92) hiç üretilmemiş; Unity paket lisansları depoda yok; yazı tipi name tablosu okunmadı.

## 4. Build'e girmeyen ama depoda duran varlıklar (yalnız tespit, silme önerilmez)

| Yol | Neden build dışı görünüyor | Kanıt |
|---|---|---|
| `Assets/_Project/Art/Assets/Modern tiles_Free/` içindeki 73 dilim (Characters_free, Interiors_free diğer boyutlar, Old, free_overview.png) | Yalnız `Interiors_free_48x48.png` referanslı | GUID taraması: referans yalnız `Door.prefab` |
| `Assets/Screenshots/` (4 png) | Resources dışı, referans yok | GUID taraması |
| `Assets/_Recovery/` | Boş klasör | `ls` |
| `Tools/SesUretim/kaynak/*.wav` | Assets dışında | `ses-kaynaklari.md` |
| `ArtSource/**` (blend dosyaları, `hero_esik.blend1` yedeği) | Unity dışı kaynak | dizin |
| `Docs/ArtBible/**`, `Docs/AssetStudio/onizleme/**`, `Docs/design/ses-ornekleri/**` | Docs | dizin |
| `Builds/TempoBlade_v0.x` (git dışı) | Eski derlemeler; bu envanterin "son build" için hangi sürümü esas alacağı belirsiz | `ls Builds` |
| `Assets/_Project/Art/Generated/Weapons/` (eski prototip 5 fbx) ve `Art/Models/Enemies` (eski kum havuzu modelleri) | Astral hattı devraldıysa kullanımda olmayabilir (belirsiz) | CLAUDE.md "Sanat yönü": tek güncel kaynak Astral; GUID taraması yapılmadı |
| `Assets/_Project/UI/`, `Assets/_Project/VFX/` | Boş klasörler | `ls` |

## 5. Sınırlar (neye bakılamadı)

- Unity açılmadı, build alınmadı; "son build" içeriği (`Builds/`) incelenmedi, build girişi sahne/prefab/Resources referansından çıkarıldı.
- Astral grupları için `AstralAssetRegistry` build öncesi kurulduğundan (depoda yok) kesin build listesi çıkarılamadı.
- GUID taramaları yalnız 9 grupta tamamlandı; Mixamo `Hero_*`, Astral grupları ve Sfx için tarama zaman aşımına uğradı, "belirsiz" bırakıldı.
- Font name tablosu (lisans/telif alanı) okunmadı; yalnız OFL txt dosyalarının varlığına bakıldı.
- Mixamo, MPFB, EmojiOne, Unity, OpenAI hizmet koşullarının güncel metinlerine bakılmadı (web araması yapılmadı).
- Görsel/işitsel içerik incelenmedi; "kodla üretildi" beyanları belgelerden alındı, yeniden üretim denenmedi.
- Git geçmişinde kullanıcı hesaplarının gerçek yazarlığı (kimin ne indirdiği) doğrulanamaz.
- `ProjectSettings.asset` ikonunun hangi dosyaya işaret ettiği GUID düzeyinde kontrol edilmedi.

## Temizlik turu (2026-12-09, commit `ffe905cd`)

Kullanıcı kararı: ticari lisansı olmayan ya da artık kullanılmayan eski 2D prototip varlıkları kaldırılır; yerlerine
yeni görsel çizilmez ("onları asla kullanmayacağız, direkt sil").

### Kaldırılanlar (meta dosyalarıyla, 206 git girdisi, yaklaşık 3,0 MB)

| Kaldırılan | Dosya | Neden |
|---|---|---|
| `Art/Assets/Modern tiles_Free/` | 66 | LICENSE.txt ticari kullanımı yasaklıyor. Tek etkin bağımlılık `Door.prefab > LockIcon` idi. |
| `Art/Assets/2D Pixel Art Icon/` | 3 | Lisans metni yok. Yalnız `WeaponSO.icon` alanı ve `Enemy_Dummy.prefab` sprite'ı bakıyordu. |
| `Art/Assets/2D Pixel Spaceship - Two Small Ships/` | 16 | Lisans metni yok. Yalnız üç mermi prefab'ının gizlenen sprite'ı bakıyordu. |
| `Art/Assets/RewardIcons/dmguppng.png`, `tempopng.png` | 2 | Hiçbir varlık, sahne ya da kod bakmıyor. |
| `Assets/Screenshots/` | 4 | Eski Hub kamera denemesi görüntüleri; oyunda kullanılmıyor. |
| `Prefabs/UI/BuyWeaponButton.prefab` (ve boş klasör) | 1 | Hiçbir sahne, prefab ya da kod bakmıyor (eski dükkân arayüzü). |
| Boş klasörler: `Assets/_Recovery`, `Assets/_Project/UI`, `Assets/_Project/VFX` | — | İçleri boştu; yalnız meta dosyaları vardı. |

### Boşaltılan bağımlılıklar (yerine görsel konmadı)

| Bağımlılık | Eski değer | Yeni değer | Oyundaki etkisi |
|---|---|---|---|
| `Prefabs/Rooms/Door.prefab > LockIcon` SpriteRenderer | `Interiors_free_48x48_240` (Modern tiles_Free) | boş | Kilitli kapıda 2D kilit simgesi çizilmez. `RewardDoor.lockIcon` nesnesi durur, açılıp kapanması sürer. Astral kapı görünümü (`AstralSeal`) ayrı çizilir. |
| 16 silah varlığında `WeaponSO.icon` | Pixel Art Icon dilimleri | boş | Yok: alanı çalışma zamanında okuyan kod bulunmuyor (yalnız `RewardDoor` ve `AstralSeal` ödül ikonunu okur, silah ikonunu değil). |
| `Prefabs/Enemies/Enemy_Dummy.prefab` SpriteRenderer | Pixel Art Icon dilimi | boş | Kukla 3D modelle çizilir; 2D gövde sprite'ı kullanılmıyordu. |
| `Projectile_Caster`, `_Dasher`, `_Deadeye` SpriteRenderer | Pixel Spaceship dilimleri | boş | Yok: `ProjectileVisual3D` mermi sprite'larını zaten gizliyor. `Projectile` sektirme rengini yine SpriteRenderer'a yazar, çizilen bir şey olmaz. |

### Kullanıldığı doğrulanıp bırakılanlar

`RewardIcons/goldpng`, `healpng`, `healthuppng` (ödül varlıkları bakıyor), `tempobladeicon` (uygulama ikonu),
`Scripts/VFX/Astral/ShaderLibrary/*.hlsl` (shader `#include` ile), `ScriptableObjects/Loot/Loot_Enemy_*.asset`,
`ScriptableObjects/Enemies/Elite/*`, `AstralSlice/Materials/M_EnvMist.mat`, `M_EnvShaft.mat` ve
`AstralSlice/Textures/T_AstralMist.png`: erişilebilirlik taraması bunlara GUID ile bakan varlık bulamadı, ama adla ya da
editör aracıyla yüklenip yüklenmedikleri kesin kanıtlanmadı. **Silinmediler.** Kaynağı belgelenmemiş olarak kalanlar
(RewardIcons'un kalan dört görseli, BGM, Parry sesi, Mixamo, MPFB) yukarıdaki NOT_VERIFIED listesinde durur.

### Eksik referans denetimi

`MissingRefAudit.RunBatch` (yalnız okur) izole Unity kopyasında temizlikten sonra çalıştı: 68 prefab, 863
ScriptableObject / Material varlığı, üç build sahnesi, 19 099 bileşen, 37 177 nesne referansı tarandı.
Kırık referans (Missing Sprite / Material / Mesh / prefab) 0, kayıp betik (Missing Script) 0.
Bilinçli boşaltılan alanlar "boş"tur, "kırık" değildir. Sınır: çalışma anında adla yüklenen kaynaklar
(`Resources.Load`, `Shader.Find`) bu denetimin değil build ve smoke testinin konusudur.
