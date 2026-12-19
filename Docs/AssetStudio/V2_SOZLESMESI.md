# Asset Studio V2 ve Vertical Slice — ortak sözleşme

Durum: 2026-11-30. `SOZLESMELER.md` (v1) geçerlidir; bu belge V2 eklerini ve dilimin (Vertical Slice) mimarisini tanımlar. Çelişkide bu belge üstündür.

## 3B üretim sınıfı

1. [Art Bible sınıf tablosundan](../ArtBible/AstralFracture/ART_BIBLE.md#3b-üretim-tercihleri-karar--ch-r08) ilk yöntemi seç. Aday kaydında sınıfı, kullanılan yöntemi ve varsa sınıf değişikliğinin görsel gerekçesini belirt. Smart Mesh P1/P2 için ayrı karşılaştırma yap.
2. Ücretli işlemden önce görünürlüğü, kullanım haklarını, hesap yetkisini ve maliyeti doğrula. Sınıf seçimi ek kredi harcama izni vermez.
3. Ham geometri ve dokuları koru. Animasyon için ayrı bir kopya hazırla. Karakterlere sabit üçgen kotası uygulama. Gerçek kameradaki görüntüyü, hareket sırasında deformasyonu ve performansı birlikte değerlendir. Teknik sonuçları ve kullanıcının görsel kabulünü ayrı kaydet.

## 0. Çalışma kuralları (herkes)

- **Kaynak ağaç:** `D:/TempoBladeStudio/wt/TempoBlade` (git worktree, dal `feature/astral-fracture-slice`). `C:/AvenoxBrain/Projects/TempoBlade` kullanıcının açık editörüdür: **hiçbir dosyasına yazılmaz**, orada Unity ya da derleme çalıştırılmaz.
- Hiçbir ajan commit, push, dal değiştirme, stash, reset yapmaz. Commit'i ana oturum atar.
- Kullanıcının çalışan Unity ve Blender süreçlerine dokunulmaz; ada göre süreç öldürme (`taskkill /IM`) yasaktır. Canlı Blender MCP köprüsü (`mcp__blender__*`, `mcp__mpfb__*`) kullanılmaz; Blender yalnız başsız ve `--factory-startup` ile çalışır. MPFB gerekiyorsa başsız süreçte kendi betiğin etkinleştirir.
- **Koruma kuralı** (kullanıcı onayı, 2026-12-02): sahneler, prefab'lar ve ayarlar (TMP, `ProjectSettings` ve `Packages` dahil) istenen iş gerektiriyorsa değiştirilebilir. Önce kullanıcının commit'lenmemiş değişiklikleri ayrı commit'e alınır ya da yedeklenir; hiçbiri ezilmez. Kullanıcı kayıtları (`Documents/TempoBlade`, `Documents/TempoBlade_Izole`), `ArtSource/**` özgün dosyaları ve ana projenin kendisi (`C:/AvenoxBrain/Projects/TempoBlade`) korunur. Ana projeye yazma, silinen veriyi geri getirilemez kılma, birleştirme ve push ayrı onay ister.
- Combat V3 mekaniği, perk, sayı, hasar, zamanlama değişmez. Görsel, mekanik olaylara abone olur.
- Ücretli API ya da servis çağrısı yok; yeni görsel üretimi yok. Hesap açılmaz, lisans/kullanım şartı kullanıcı adına onaylanmaz.
- Bellek dar (32 GB, kullanıcının editörü açık). **Her Unity batch koşusu ve her AI çıkarımı** `py -3 Tools/AssetStudio/slot.py heavy -- ...`, **her başsız Blender koşusu** `py -3 Tools/AssetStudio/slot.py blender -- ...` ile başlatılır.
- Geçici dosya `D:/TempoBladeStudio/work/<ajan>/` altına; depo içine `__pycache__`, ham ara çıktı, model ağırlığı girmez.
- Üretim deterministiktir: tek içerik elle düzeltilmez; düzeltme üreticiye ve tarife işlenir. Sonuç gözle incelenir (render'ı `Read` ile aç), referansla yan yana karşılaştırılır ve zayıfsa yeniden üretilir. En az üç uygulama → inceleme → düzeltme turu.
- Rapor dürüsttür: çalıştırılmayan kontrol "çalıştırılmadı", beğenilmeyen sonuç "yetersiz" diye yazılır. Referans görsel hiçbir yerde motor çıktısı gibi sunulmaz.
- Belgeler Türkçe, tanımlayıcılar İngilizce. Kod yorumları mevcut kodun üslubunda (ASCII Türkçe).

## 1. Sahiplik (dosya çakışması olmasın)

| Ajan | Yazdığı yerler |
|---|---|
| research | `Docs/AssetStudio/research/08-*.md`, `D:/TempoBladeStudio/lab/**` |
| environment | `Tools/AssetStudio/blender/env_*.py`, `Tools/AssetStudio/specs/environments/**`, `Art/Generated/Environment/**`, `Docs/AssetStudio/CEVRE_FABRIKASI.md`, `onizleme/cevre/**` |
| character | `Tools/AssetStudio/blender/char_*.py`, `specs/characters/**`, `Art/Generated/Characters/**`, `Docs/AssetStudio/KARAKTER_FABRIKASI.md`, `onizleme/karakterler/**` |
| weapon | `blender/weapon_*.py`, `blender/inspector.py`, `specs/weapons/**`, `Art/Generated/Weapons/**`, `Docs/AssetStudio/SILAH_FABRIKASI.md`, `onizleme/silahlar/**` |
| animation | `blender/anim_*.py`, `blender/tb_rig.py`, `specs/moves/**`, `specs/stances/**`, `Art/Animations/**`, `HeroAnimatorDriver.cs`, `EnemyAnimatorDriver.cs`, `CombatAnimationPlayer.cs`, `ClashChoreography.cs`, `CombatAnimation*SO.cs`, `HeroAnimationImporter.cs`, `Docs/AssetStudio/ANIMASYON_FABRIKASI.md`, `onizleme/hamleler/**` |
| render-vfx | `Resources/Shaders/Astral*.shader`, `Scripts/VFX/Astral/**`, `Scripts/Editor/AssetStudio/Vfx*.cs`, `specs/vfx/**`, `AstralSlice/Settings/**`, `AstralSlice/Textures/**`, `Docs/AssetStudio/VFX_FABRIKASI.md` |
| slice (en son, entegrasyon) | `Assets/_Project/AstralSlice/**` (Settings ve Textures hariç), `Scripts/AstralSlice/**`, `Scripts/Editor/AssetStudio/**` (Vfx*.cs hariç), `Scripts/VFX/Visual3D/Weapons/**`, `Tools/AssetStudio/unity/**`, `studio.py`, `AJAN_REHBERI.md`, `README.md`, `raporlar/**`, `onizleme/unity/**` |
| slice (ek, 2. tur) | dilim kapılı küçük kancalar için `HeroPresence.cs`, `TempoEmissionDriver.cs`, `TempoNeon*.cs`, `ModelHitFlash.cs`, `WeaponArcVisual.cs`, `DamagePopupManager.cs`, `Iso3DArena.cs`, `SaveSandbox` ve kayıt kancaları; `IsoStage.cs` (kayıt yalıtımı, `SliceGroundClip`, dilim odak kaydırması; nişan dönüşümü `IsoView` ile tutarlı kalır); `EnemyAttackTelegraph.cs` (yalnız salt okunur `TryGetWedge` ve çizimi gizleyen dilim kapısı; `Warn/SetAim/Cancel/IsWarning/TimeUntilHit/IsHeavy` ve süreler değişmez; yeni çizim o karede çalıştığını bildirmezse eski yay görünür); `EnemyBase.cs` (yalnız beyaz lekenin kaynağı açma/kapama deneyiyle kanıtlanırsa: `deathVFX` Instantiate'i dilimde atlanır; ölüm akışı, ödüller, `deathDelay` ve prefab değişmez); `Iso3DVisual.cs` (yalnız sekiz yön ölçümü yön izdüşümü hatasını doğrularsa: `targetYaw` dilimde zemin yönünden `atan2(x, y / sin 35°)`; kapı kapalıyken eski açı. Nişan, hit, collider, uyarı geometrisi, `turnSpeed` ve konum değişmez); düşman bakışı (yalnız `Scripts/AstralSlice/**` içinden, yay sürerken mevcut `SetActionFacingOverride` çağrısıyla; `IsoFacingController.cs`, düşman kodu, nişan, hit ve zamanlama değişmez); dilimden çıkışta yalnız dilimin kendi `RunManager` nesnesinin kaldırılması (yalnız `SliceRoot`, veri sızıntısı testle kanıtlanırsa); `HitSpray.cs` (yalnız dilim kapılı renk seçimi: oyuncu kemik `#DCD6CC` + mor `#8B5CF6`, Demon ikinci rengi koyu şarap `#5C0D21`; sayı, hız, yön ve zamanlama değişmez); `DeathSlice.cs` (yalnız dilim kapılı: gövde filtresinde açık adlı shader listesi; `Build()` içinde dilim karakteri parçalarında `lossyScale` düzeltmesi; `HandleKilled` içinde mühür kırılması malzemesi, boşsa eski malzeme. Kesme düzlemi, hareket, süreler ve MPB adları değişmez); `GameFeelDirector.cs` (yalnız dilim kapılı sunum: `FlushHeal` efekt rengi kemik `#DCD6CC`; `HandleHealthChanged` içindeki `FeelBurst.Hurt` ve `HandleEnemyKilled` içindeki `FeelBurst.Death` çağrılarının yerine dilim efekti; aynı metotta seri öldürme `Flash` rengi; `HandleTierChanged` içinde yalnız T3 ve üstüne yükselişteki ekran flaşının rengi (koşul, süre ve şiddet değişmez); `HandleHealthChanged` içindeki hasar `Flash` çağrısında yalnız dilimde alfa aralığı 0,16–0,30 (hasar şiddetiyle, aynı InverseLerp eğrisiyle); `HandleTierChanged` içindeki düşüş `Flash` çağrısında yalnız dilimde alfa 0,12. Renk, süre, koşul, "TEMPO ↓" ve `FlashMultiplier` değişmez. Koşullar, zamanlama, `ImpactDirector`, hasar yazısı, can çubuğu, glitch süresi ve ortak SO değişmez; `FeelBurst.cs` değişmez) |
| ana oturum | Art Bible, `SOZLESMELER.md`, bu belge, `CLAUDE.md`, `Docs/art/**`, `RAPOR*.md`, `slot.py`, `tb_common.py` (değişiklik isteyen ana oturuma yazar) |

**Not (2026-12-01):** Tablodaki `Art/Generated/Weapons/**` ve `Art/Animations/**` girdileri için 4b geçerlidir; V2 çıktısı `WeaponsV2/**` ve `AstralV2/**` altına yazılır.

**Not (2026-12-01, kullanıcı onaylı dört deneme):** Ana oturum, yalnız bu denemeler için slice ve render-vfx alanındaki şu dosyalarda değişiklik yaptı: `SliceState.cs`, `SliceRoot.cs`, `SlicePanel.cs`, `AstralScreenGuard.cs`, `AstralScreenFeature.cs`, `AstralCore.hlsl`; yeni dosya `AstralLightShadow.shader`. Boynuz şeridi (`SliceHornRibbon.cs`, `hornRibbon`) kullanıcı onayıyla çıkarıldı. Kalan üç anahtar (`SliceState.breathCamera`, `lightShadow`, `softChannelReturn`) kullanıcı kararıyla dilimin parçasıdır ve worktree'de varsayılan AÇIKTIR. `breathCamera` açıkken `cameraIndex` kullanılmaz: sabit açı isteyen her test onu başta kapatmalıdır (`AstralSlicePlaytest`, `VfxSlicePlay` ve `SlicePerfProbe` kapatır; `-tbFikir` kamera bölümünde açar). Panelde F5 ya da açı seçimi otomatik kamerayı kapatır. Combat V3'e dokunulmaz.

Yollar `Assets/_Project/` ya da `Tools/AssetStudio/` altındadır. Başkasının dosyasında değişiklik gerekiyorsa sahibine ya da ana oturuma yaz; kendin değiştirme.

### 1a. Ana oyuna entegrasyon, aşama 1 (2026-12-01, kullanıcı onaylı; yalnız worktree)

- `AstralLook.cs`: dilim ve ana oyunun ortak görünüm parçası. Kayda, oda akışına, forma, sahneye ve mekaniğe dokunmaz; `AstralSlice` kapısını açmaz. `SliceRoot` görünüm işlerini artık buradan yapar; kayıt yalıtımı, dalgalar, kendi kamerası ve yeniden yükleme `SliceRoot`'ta kalır.
- `AstralGameplayLook.cs`: **yalnız Unity editöründe**, yalnız `Gameplay` sahnesinde. Her Play'de KAPALI başlar, F8 ile değişir. Varlıklar `Resources`'a konmaz. Oyuncu build'i Astral pipeline'a göre hazırlanmadığından build'de yoktur; build desteği ayrı iştir.
- **`SliceRoot` Gameplay'e konmaz:** `SaveSandbox` açar, gerçek ilerleme kaydedilmez.
- Yeni gövdesi olmayan düşman türlerine ölçek koruması ve bakış bileşeni eklenmez. Odaların eski arenası kalır; sis ve düzlemsel yansıma çalışma anındaki ayar kopyasında kapalıdır (varlık değişmez).
- Kamera: oda temizken 30°, oda etkinken ya da düşman varken 40°. Açı `LateUpdate`'te, kamera yerleşmeden önce yazılır; oda aynı sahnede başlasa da ilk çizilen kare 40°'dir.
- Kontrast: dilimdeki +27, eski odaların koyu zeminini yarı yarıya karartıyordu (kırmızı medyan 39 → 18). Bellekteki profil kopyasında 6'dır (32); `AstralVolume.asset` değişmez. Profil kopyalanırken her bileşen ayrı kopyalanır. Eski modelli düşmanlar yine koyu kalabilir.
- Test: `AstralGameplayPlaytest` (`-tbGameplayLook`), yalnız izole kopyada. Derlenmiş kayıt klasörleri ve ürün adı `TempoBlade_AstralTest` değilse Play'e girmez. `TempoBlade_Izole` yeterli yalıtım DEĞİLDİR: kullanıcının deneme kopyası ve build'i de onu kullanır.
- Sonuç (2026-12-01): son koşu 71/71, hata 0; dilimin kısa denemesi (`-tbFikir`) kontrast ve test düzeltmelerinden önceki kodla 26/26. Performans, uzun oynanış, oyuncu savuruşunun renk geri dönüşü ve T3 karesi (çekimde T2) doğrulanmadı.
- Düzeltme: "Muhafız'ın pelerini başının üstüne kalkıyor" kaydı yanlıştı. Görülen parça, sırtı kameraya dönükken önünde tuttuğu kule kalkanının arka yüzüdür. Yaklaşık 24.000 karede pelerin baş kemiğinin en çok 0,13 m üstüne çıktı. Kalkanın ölçüldüğü koşuda (11.889 kare) kalkan hep gövdenin önündeydi ve üst kenarı 0,65 m'ye çıktı. Dört donmuş anda kalkan gizlenince parça kayboldu, pelerin gizlenince kaldı. Pelerin kodu değişmedi.

### 1b. Ana oyuna entegrasyon, aşama 2: odalar ve kırılan mühür kapıları (2026-12-02, kullanıcı onaylı; yalnız worktree)

- **Kapsam:** yeni görünüm seçiliyken kurulan 17 oda verisinin hepsi (normal, rota, boss, test) dilim odasıdır (32×18). Yalnız Unity editöründe çalışır, her Play'de kapalı başlar. Oyuncu build'inde odalar eski kalır.
- **Bağlantı:** `RoomManager.RoomBuilder` boşsa ya da null dönerse oda verisindeki prefab kurulur. `RoomSO` kopyalanmaz ve değişmez, çünkü rota ve form akışı odanın kimliğini karşılaştırır. `RewardDoor.State` yalnız okunur. Ortak oyun koduna başka ekleme yoktur.
- **Seçim:** F8 dilim dışında menü, Hub ve `Gameplay`'de çalışır (`AstralLookKey`). Seçim oda kurulurken okunur; dövüşte F8 yalnız görünümü değiştirir. O durumda aynı oda eski arena parçaları ve eski kapılarla çizilir; dilim odasının köşe ve kristal engelleri eski görünümde çizilmez ama çarpışmaları sürer.
- **Ayarlar:** Astral odada dilimin render ayarları aynen kullanılır (kontrast +27, yansıma, sis). Eski odada aşama 1'in kopyası geçerlidir.
- **Yerleşim:** oyuncuya 5,5, kapıya 3 birimden yakın düşman doğuş noktası kullanılmaz. Normal odalarda 4 nokta kalır. Eskiden tek doğuş noktası olan boss odalarında nokta (0, 1)'dir.
- **Kapılar:** oyunun `Door.prefab`'ı sol arkadaki üç kemerdedir (`AstralRoom.Bays`). Yönler eski kapılardan aynen alınır: hepsi `Right` olduğundan oyuncu her odada başlangıç noktasında doğar. Yönü "düzeltmek", eski odaya geçişte oyuncuyu kapı ya da duvar içinde doğurabilir.
- **Boss odaları:** eski prefab'larında kapı yoktur ve sonraki odaya yalnız `RewardDoor` geçirir. Yeni boss odalarında üç kapı vardır; kapıları yine `RoomManager` açar, koşu bittiyse açılmaz. Testte boss yankısından sonra rota başladı ve ilk rota odasına geçildi. Eski odaların davranışı değişmedi.
- **Kırılan mühür (`AstralSeal`):** kapı açılınca son düşmanın öldüğü yerden üç mühre ödül renginde birer çatlak uzar, varınca mühür kırılır. Çatlak ekran dışındaki kapının yolunu gösterir. Kapının açılma anını geciktirmez. Parçalar çalışma anında üretilir, yeni varlık yoktur. Renkler gece moruna yaklaştırılır ve çatlak dallıdır ki kırmızı ödül düşman uyarısı sanılmasın. Simge, altın çerçeveli koyu madalyondadır; yalnız çok koyu simgeler (hasar, can artırma, tempo) açık renge çevrilir.
- **Test (`-tbRooms`):** son kodla 142/142, hata 0: 17 oda, altı boss (her biri 16 sn), üç kapıdan klavyeyle yürüyerek geçiş, Hub'da seçim, dövüşte F8, boss sonrası rota. Dışarı çıkan düşman ya da oyuncu ölçülmedi (0,00 m). Ana oyun akışı 71/71, dilim 26/26. İlk koşudaki kırmızılar kayıtlıdır: doğuş noktası kapıya yakındı (düzeltildi), test üçüncü odada koşuyu bitirmişti (test düzeltildi). O koşuda çok dalgalı boss odalarının boss'ları hiç doğmamıştı.
- **Doğrulanmadı:** hız ve oda açılırken takılma, uzun oynanış, dar odada denge, boss'ların bütün hamleleri, mini boss odası, oyuncu build'i. Bütün odalar aynı yer olduğu için tekrar hissi riski vardır.

### 1c. Modernleştirme: duraklatma, Esc, run sonu ve emekli kod (2026-12-02, kullanıcı isteği; yalnız worktree)

- **Neden:** mağaza ilk kez kapatılınca oyun hız 0'da kalıyordu (ölçüm: `me0`, durum `Menu`, hız 0). Panel eski durumu saklayıp geri yazıyordu; `SetState(Menu)` hıza dokunmuyordu. Esc'nin iki iş yaptığı varsayımı ölçümde **yanlış çıktı**; Esc'nin tek yerden okunması ayrı bir sadeleştirmedir.
- **`GamePause`:** oyunu durduran ekranların tek kaydı. Asıl durum (Menu, Gameplay, GameOver) duraklatmayla değişmez, `Paused` yazılamaz. Yok olan sahibin kaydı düşer; tekil sahne yüklemesinde kayıtlar temizlenir ve hız 1 olur. `GameStateGuard` kaldırıldı. Savaş yavaşlatması `HitStopManager`'dadır ve değişmedi.
- **`EscapeRouter`:** Esc'nin tek okuyucusu. En son açılan paneli kapatır; açık panel yoksa duraklatmayı açar ya da kapatır. Ana menüde, GameOver'da ve başka bir pencere açıkken duraklatma açılmaz.
- **Demirci:** Hub'daki alan tuvali, asıl panel onun alt nesnesini gösterir. `HubManager` paneli alt nesnelerde arar; demirci artık oyunu durdurur ve Esc ile kapanır.
- **Run sonu:** `GameOverManager` tekildir ve arayüzü yoktur. Ölüm ve zaferin tek ekranı `SavasinYankilariPanel`'dir; rapor kurulamazsa aynı ekran özetsiz açılır. "Eski özeti göster" kaldırıldı. Sahnedeki pasif `GameOverPanel` hiçbir koda bağlı değildir.
- **Silinen:** eski eksen beceri ağacı (kod, 102 varlık, altı kurulum betiği), dört perk kontrolcüsü, oda sonu eksen özeti, `GameStateGuard`, `die.cs`. Kayıt göçü ve onun okuduğu alanlar durur. `SkillTreeTesterSaveStore` test yalıtımına bağlı olduğu için durur.
- **Bağımlılık (çözüldü, 2026-12-02):** kullanıcının `Player.prefab`, `Hub.unity` ve `Gameplay.unity` sürümleri `66a4cd7` ile olduğu gibi commit'lendi. Ana projede bu üç dosya hâlâ commit'siz; birleştirmeden önce orada da saklanmalıdır.
- **Eski pencereler:** Dükkân, Demirci ve İstatistikler'de sahneden kalan renkli zemin, eski stat kartları ve "[ESC]" yazısı düzen kurulunca gizlenir (`HideSceneLeftovers`). Silahın hata ayıklama satırları oyuncuya gösterilmez. Dört kullanılmayan kaynağı hep 0 gösteren İngilizce cüzdan ekranı (`ProgressionWalletUI`, O tuşu) silindi; altın İstatistikler'dedir, kaynak servisi ve kayıt alanları durur. Üç pencerenin düzeni hâlâ eskidir (yeniden tasarım ayrı iş).
- **Test:** `AstralGameplayPlaytest -tbMenus` (son kodda 120/120, hata 0). Panel görüntüleri geçici bir kameraya çizilir; arkalarında oyun görüntüsü yoktur. Fareyle tıklama, gerçek ekran ve build denenmedi.

## 2. Uzay ve ölçü

- 1 birim = 1 m. Karakter kökeni ayak tabanının ortası, boy 1,87 m (kahraman), **ortak 52 kemikli `mixamorig:` iskelet ve `Hero.fbx` ile aynı dinlenme pozu**. Stüdyo klipleri (`AstralV2`) bu iskelete doğrudan uyar. Ölçülen eski Mixamo klipleri (Idle1/3, Run, Slash1/2, Dodge, Death) 65 kemikli ve farklı dinlenme pozludur; Unity Humanoid retarget ister. Eski düşman prefab'larının iskelet konumları da `Hero.fbx`'ten farklıdır; V2 gövde bunlara hareket aktarımıyla bağlanır, ada göre doğrudan bağlanmaz. `unityScale` FBX'e işlenmemiştir, model köküne bir kez uygulanır.
- Çevre yerleşimi "sahne uzayı"ndadır: köken oyun alanının merkezi, `x` sağ, `y` yukarı, `z` kameradan uzağa, metre. Köprü bu kökü `Iso3DSettings.Tilt` ile eğer. Oyun yüksekliği `h` olan alanın zemindeki derinliği `h / sin(35°)` metredir.
- **Dilim odası: 32 × 18 oyun birimi**, yani 32 m × 31,4 m görünür zemin. Kameraya bakan (−z) kenarda 1,1 m'yi geçen geometri yok. İzin verilen tek istisna, kadrajı çerçeveleyen ve oynanış alanını örtmeyen köşe öğeleridir.
- Kamera profilleri: gerçek yere bakış açısı 30°, 35°, 40°, 45° (`IsoStage.extraPitch` = 5, 0, −5, −10), FOV 24. Her varlık bu dört açıdan incelenir. Oyun ölçeği 1080p'de yaklaşık 80 px/m.

## 3. Malzeme ve doku (dokusuz zorunluluğu kalktı)

- PBR dokular serbesttir. Dosyalar: `T_<ad>_BaseColor.png` (sRGB), `T_<ad>_Normal.png` (OpenGL +Y, lineer), `T_<ad>_MRA.png` (lineer: **R metalik, G AO, B kırılma/detay maskesi, A pürüzsüzlük**), isteğe bağlı `T_<ad>_Emission.png`. Her yüzeyin metre başına texel yoğunluğu manifestte yazılır.
- Manifestlerdeki malzeme kaydı: `{ "slot", "shader": "surface|floor|crystal|foliage|cloth|skin|weapon|fog|skycard", "textures": {baseColor, normal, mra, emission}, "params": {baseColor, metallic, smoothness, normalStrength, emissionColor, emissionStrength, tiling, rim, alphaCutoff, ...} }`. `shader` adlarını URP karşılıklarına render-vfx ajanı bağlar (`TempoBlade/AstralSurface`, `AstralFloor`, `AstralCrystal`, `AstralFoliage`, `AstralWeapon`...).
- **Çevre ek alanları (isteğe bağlı; yoksa malzeme yine doğru görünür):**
  - `floor`: BaseColor/Normal/MRA UV0'da (4 m döşeme). `textures.macro` (lineer, oda başına) UV1'de 0–1 arena: R ıslaklık/birikinti, G kir ve geniş AO (1 = temiz), B ton değişimi (0,5 nötr). Yoksa (0, 1, 0,5). Başlangıç formülü: `wet = smoothstep` (R, MRA.b ile kırılmış); pürüzsüzlük `lerp(a, 0.95, wet)`, albedo `*= lerp(1, .55, wet)`, normal gücü `*= lerp(1, .15, wet)`, albedo `*= lerp(.45, 1, G) * (0.75 + 0.5 * B)`. Katsayılar render'a göre ayarlanabilir.
  - `crystal`: UV0.v dip (0) → uç (1), UV0.u yüzler boyunca; emission dipte parlaktır. `foliage`: alfa BaseColor.a, çift yüzlü, normaller taç merkezinden dışa.
  - `fog`: alfa BaseColor.a (`T_EnvMist`), `params.blend` = `additive` ya da `alpha`. Altın kakma ve T3 çatlakları ayrı ağlardır; kademe ışıması `params.tierEmission`.
  - Bu dokuların hepsi lineer/sRGB kuralına uyar: `macro` lineer, BaseColor sRGB.
- Yalnız kendi ürettiğimiz ya da lisansı açıkça CC0/ticari serbest olan doku kullanılır; kaynak ve lisans `LISANSLAR.json` içinde tutulur.

## 4. Manifestler

- **Çevre** `tb.env.manifest/1`: `Art/Generated/Environment/<kit>/<kit>.env.json`: `modules[] {name, fbx, object, size, tris, materials[], tags[]}`, `materials[]`. Yerleşim `tb.layout/1`: `Art/Generated/Environment/<kit>/<sahne>.layout.json`: `arena {width, height}`, `instances[] {module, pos, rot (euler), scale, group, tags[]}`, `lights[] {type, pos, color, intensity, range, tag}`, `fogCards[]`, `particles[] {kind, pos, size, rate, color}`, `tierReactions[] {tag, tier, effect}`. Yerleşimi bir tohum ve kısa niyet dosyası (`specs/environments/<sahne>.json`) üretir. Paket 5 (2026-12-04) ekleri: `arena.doors[]`, `arena.interactables[]`, `arena.start`, `arena.spawns`, `floor.holes[]` (ayrıntı `CEVRE_FABRIKASI.md` §7–8); oyun verisi Unity'de `AstralArenaData`'dır.
- **Karakter** `tb.char.manifest/1`: `Art/Generated/Characters/<id>/<id>.char.json`: `id`, `kind` (`hero|enemy`), `enemyType`, `height`, `fbx`, `skeleton`, `modules[] {name, forms[] (human|demon|mixed), tierMin, tierMax, tris}`, `materials[]`, `lightSignature`, `weaponObjects[]`, `clothBones[]`. Modül = FBX içinde ayrı skinned ağ; formlar ve kademeler bu ağların açılıp kapanmasıyla kurulur. **Ek kumaş/saç kemikleri** ortak 52 kemiğin altına eklenebilir (`clothBones`; çalışma anında yaylı zincir sürer); 52 kemiğin kendisi değişmez.
- **Silah** `tb.weapon/2`: v1 + `family` (`astral|royal|demon|void|ancient|paradox|...`, genişletilebilir), `vfxProfile`, `trail {color, color2, width, shape}`, dokular. Nadirlik; kırılma, işçilik, silüet, materyal, animasyon ve VFX'in bileşimidir. Mühürlü ve parçalanmamış Mitik silah mümkündür.
- **Duruş** `tb.stance/1`: silah türü başına bekleme ve koşu klipleri: `Hero_<Tür>_Idle.fbx`, `Hero_<Tür>_Run.fbx` (+ `.move.json`). Sürücü bunları Controller durumlarının yerine oynatır.
- **VFX** `tb.vfx/1`: `specs/vfx/<profil>.json` → `AstralVfxProfileSO`. Çözüm sırası: silah → silah türü → varsayılan. Olay adları: `swing`, `hit`, `accent` (Vurgu), `parry`, `perfectParry`, `clash`, `dash`, `bloodAccept`, `tierUp`, `tierDown`, `kill`.

## 4b. V1 dokunulmazlığı (2026-12-01 kararı)

Oyunun geri kalanı V1 varlıklarını kullanıyor: `WeaponVisualCatalog.applyTypeDefaults` checkpoint'te açıktır ve **hiçbir ajan bu değeri değiştirmez**. Bu yüzden **V2 hiçbir V1 varlığının üstüne yazmaz**. Bölüm 1 ve 4'teki yollarla çelişirse bu bölüm geçerlidir.

| Ne | V1 (checkpoint `1b6e93c` ile aynı kalır) | V2 |
|---|---|---|
| Silah | `Art/Generated/Weapons/<id>/` | `Art/Generated/WeaponsV2/<id>/` (id ve dosya adları aynı) |
| Klip | `Art/Animations/Hero/` (checkpoint'te bulunan bütün dosyalar) | `Art/Animations/AstralV2/Hero/` ve `.../Enemy/` (klip adları aynı; duruş ve yeni klipler dâhil) |
| Silah shader'ı | `TempoBlade/AstralWeapon` | `TempoBlade/AstralWeaponV2` (`AstralWeaponV2.shader`) |
| Katalog, prefab, malzeme | `Resources/AssetStudio/**`, `Prefabs/Weapons/**`, `Materials/Weapons/**` | yalnız `AstralSlice/**` altında |
| Animasyon kütüphanesi ve setleri | `CombatAnimationLibrary.asset`, `ScriptableObjects/Animations/Combat/**` | dilime ait ayrı kütüphane ve setler; yalnız `AstralSlice.Active` iken seçilir |

- Ortak `.meta` dosyaları (tanjant ayarı dâhil) değişmez; V2 ayarları V2 dosyalarının `.meta`'sındadır.
- V1 geri yüklemesi: önce V2 çıktısı yeni yola **taşınır**, sonra V1 dosyası `C:/AvenoxBrain/Projects/TempoBlade` içinden (salt okunur kaynak) kopyalanır ve `git diff --quiet 1b6e93c -- <yol>` ile doğrulanır. C: kaynağı checkpoint'ten farklıysa (kullanıcı değiştirmiş olabilir) `git show 1b6e93c:<yol>` ikili olarak kullanılır. `git restore/checkout/stash/reset` kullanılmaz. Korunan dosyalar bu işin dışındadır.
- Ortak kodda (sürücüler, içe aktarıcı, SO'lar) her yeni davranış dilim kapılıdır; `HeroAnimationImporter` V1 klipleri için aynı içe aktarma sonucunu üretir.
- Teslimde denetim: `git diff --name-only 1b6e93c -- Assets` listesinde yalnız dilim kapılı kod dosyaları ve V2 yollarıyla sınırlı editör kodu kalabilir. `TempoBuild.cs` değişmez; dilimin shader/varyant koruması `AstralPerfBuild` ya da `AstralSlice/**` içindedir; değişmiş V1 modeli, klibi, shader'ı, malzemesi, prefab'ı, katalogu ya da kütüphanesi hatadır.

## 5. Dilim çalışma zamanı

- Sahne `Assets/_Project/AstralSlice/Scenes/AstralSlice.unity`, menü `TempoBlade/Astral Slice/Sahneyi Ac`. Build listesine ve `EditorBuildSettings`'e eklenmez.
- `AstralSlice.Active` (statik, yalnız bu sahnede true) bütün yeni görsellerin kapısıdır. Diğer sahnelerde davranış **birebir eskisidir**; yeni bileşen kendini yalnız bu bayrakla etkinleştirir (silah VFX'i dâhil).
- Dilimde kayıt yazılmaz (save sandbox); kullanıcının kayıtları okunmaz ve değişmez.
- Post-processing, Bloom, tonemapping yalnız dilime ait renderer ve pipeline asset'iyle açılır; ortak URP asset'leri ve ProjectSettings değişmez, Play'den çıkınca eski pipeline geri gelir.
- Efekt ve emisyonlar `_TempoNeonParams` yerine kendi `_AstralTempo` (kademe 0–3 yumuşak, yoğunluk, olay, zaman) global'ini okur.
- T4 yalnız Taşkın uzmanlaşmasına aittir; görsel kimliği vardır ama mekanik kapısı (`TempoManager`) değişmez.
- Kırmızı: savaş alanında parlak kırmızı yalnız kritik tehdit. Sürekli ve hafif astral çevre efektleri (toz, sis, yavaş dönen halka) serbest; güçlü glitch yalnız olayla.

## GPU skinning istisnası (2026-12-01, kullanıcı onayı)

Kullanıcı, testler temizse `ProjectSettings/ProjectSettings.asset` içinde yalnız `gpuSkinning` ve `meshDeformation` değerlerinin 0'dan 1'e çevrilmesini, yalnız bu worktree için onayladı. Koşul: ayar açıkken V1 regresyonu, dilim Play turu ve build denetimi koşulur; üçünün şartları sonuçlardan önce yazılıdır. Biri koşmazsa ya da yeni kırmızı verirse ayar kapalı kalır. Ana proje, başka ayarlar ve paketler kapsam dışıdır. **Sonuç (2026-12-01): V1 ve build geçti; Play turunda yeni bir köşe kırmızısı çıktı ve kare kanıtı eksik kaldı. Şart sağlanmadı, ayar KAPALI. Açmak için yeni kullanıcı kararı gerekir.**
