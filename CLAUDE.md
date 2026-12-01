# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

@AGENTS.md

TempoBlade: Unity **6000.6.5f1** (URP, Input System) ile 2.5D izometrik aksiyon roguelite. Oyun kodu ve verisi `Assets/_Project/` altında; asmdef yok, her şey `Assembly-CSharp` / `Assembly-CSharp-Editor`. Ayrıntılı sistem rehberi `README.md`'de (sürüm satırı eski: 6000.3.1f1 yazıyor). `Docs/PLAN.md` ve `Docs/TASKS.md` niyettir, uygulanmış özellik kanıtı değildir.

## Derleme ve doğrulama

Otomatik test paketi yok; doğrulama Unity Play Mode ile kullanıcı tarafından yapılır. Unity'yi veya build'i açık izin olmadan çalıştırma. Değişen C# kodu, Unity'nin kendi derleyicisi ve Unity'nin ürettiği yanıt dosyalarıyla Unity açılmadan derlenebilir:

```bash
# Git Bash; MSYS yol dönüştürmesi kapalı olmalı, yollar C:/ biçiminde verilmeli
export MSYS_NO_PATHCONV=1
U="C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Data"
R=Library/Bee/artifacts/1900b0aE.dag          # Unity'nin son derlemesinden kalan .rsp dosyaları
T=$(cygpath -m "$TMP")/tbc; mkdir -p "$T"
sed -E "s#^-out:.*#-out:\"$T/Assembly-CSharp.dll\"#; /^\"?-refout:/d" $R/Assembly-CSharp.rsp > "$T/a.rsp"
echo >> "$T/a.rsp"                            # .rsp son satırı satır sonu olmadan bitiyor
# Unity'nin henüz görmediği yeni dosyaları ekle: echo '"Assets/.../Yeni.cs"' >> "$T/a.rsp"
"$U/DotNetSdk/dotnet.exe" exec "$U/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" -noconfig "@$T/a.rsp"
# Editor assembly: Assembly-CSharp-Editor.rsp için aynısı; içindeki
# "$R/Assembly-CSharp.ref.dll" referansını "$T/Assembly-CSharp.dll" ile değiştir.
```

Bu adımları tek komutta yapan betik ve Unity'siz saf mantık denemeleri:

```bash
bash Tools/compile-check.sh        # iki derleme birimi, yeni .cs dosyalarını kendisi ekler
bash Tools/OverhaulHarness/run.sh  # dövüş omurgası, düşman çekirdeği, skill tree, perk kuralları
bash Tools/OmurgaHarness/run.sh    # kayıt göçü, ganimet, dükkân, Ölçü, Nabız
```

Yeni saf sınıf eklenince ilgili `run.sh` içindeki `SRC` listesine yazılır.

`Library/` Unity açılınca oluşur; dag klasör adı (`1900b0aE.dag`) değişebilir, `ls Library/Bee/artifacts/*.dag` ile bak.

## Mimari (birden çok dosyada dağılan kısımlar)

- **Sahne ve run akışı:** MainMenu → Hub → Gameplay (build sırası; başka sahne yok). Ana menü düzeni `TempoMenuStyler` ile kurulur ve sahneye işlenmiştir (aynı kurulum çalışma anında üstünden tekrar geçer; nesneler adıyla bulunur). Duraklatma ve ayarlar panelleri sahnede değildir, çalışma anında kurulur (`TempoPausePanel`, `TempoSettingsPanel`). Hub'ın yürünebilir alanı `HubPlayArea` verisidir. Gameplay her oda için yeniden yüklenir; `RunManager` run durumunu taşır, `RoomManager` `RoomSO.roomPrefab`'ı kurar, dalgaları doğurur, temizlenince `RewardDoor`'ları açar. Kalıcı durum `SaveManager` → `Documents/TempoBlade/save.json`. Run ve kalıcı durum ayrı kalmalı.
- **Oyuncu sahnede değil, prefab'dan doğar:** `PlayerSpawnPoint` `Prefabs/Player.prefab`'ı oluşturur. Oyuncuya bağlı kurulum/bileşen değişiklikleri sahneye değil prefab'a yapılmalı.
- **Yöneticiler ve olaylar:** Çoğu yönetici `Instance` singleton'ı (TempoManager, RoomManager, AudioManager...). UI/VFX/ses, oynanış koduna `Action` olaylarıyla bağlanır (`TempoManager.OnTempoChanged/OnTierChanged`, `PlayerCombat.OnAttackStarted/OnAttackHit/OnComboChanged/OnHealthChanged`, `ParrySystem.OnParryStarted`, `PlayerController.OnDodgeStarted`). Yeni görsel davranışı bu olaylara bağla, oynanış kodunu görsele bağımlı yapma.
- **Dövüş omurgası (`Combat/Core/`, saf C#):** oyuncu eylemleri tek kapıdan geçer (`PlayerActionDriver` → `CombatCore.Actions`, `ActionResolver`: El ve Hareket şeritleri, hazırlık/etkin/toparlanma evreleri, yasal geçiş pencereleri, girdi tamponu, birleşik eylem). Bekleme süreleri `CooldownLedger`'dadır; yürütücüler kendi zamanlayıcısını tutmaz. Her düşman saldırısı ve mermi bir tehdit kimliği taşır (`ThreatBridge`, `ThreatLedger`): tek tehdit tek savunma sonucu ve tek ödül. Çözülen her şey `CombatFact` olarak yayımlanır (`CombatCore.Facts`); Tempo, Karşılık Gücü, XP, Ölçü notası, Nabız adımı ve darbe hissi olgu abonesidir. İkincil etkiler `CombatFactBus.Child` ile yayımlar ve birincil ödül üretemez. Savunma Tempo'su yalnız `DefenseBudget` üzerinden verilir. **Yeni ödül ya da etki eklerken oynanış koduna doğrudan `AddTempo`/hitstop/bekleme yazma; olgu yayımla ya da mevcut kancayı kullan.** Sayılar `CombatCoreRules` (asset: `Resources/CombatCoreRules`). Uygulama notları ve test listesi: `Docs/design/combat-overhaul-dalgasi.md`.
- **Düşmanlar:** dönüştürülen düşmanlar `Enemy/Brain/EnemyBrain` üzerinden çalışır (ortak durum makinesi, `AttackDefinition` verisi, `UtilityBrain` puanlaması); saldırı sırası `CombatDirector`'ın tehdit bütçesindedir. Adalet kuralları tek yerde: taahhütten sonra hamle ve nişan değişmez, hiçbir şey uyarı süresini kısaltamaz. Yeni yakın dövüş saldırısı `StrikeFairness` çizelgesine de sorulur: hatasız, perk'siz oyuncunun Dash ve Parry/Kanlı Kabul ile savunamayacağı dizi başlamaz, ertelenir (mermiler girmez). Kendi dizisini kuran düşman `CollectStrikeSteps`'i ezmelidir. Hasar `EnemyDamagePayload` → `EnemyDefenseController` yolundan geçer; can, gard ve denge üç ayrı kaynaktır. Oda yoğunluğu çalışma anında `EncounterDensityLayer` ile azaltılır.
- **Skill Tree:** kurallar ve 174 perk kataloğu `Progression/SkillTree/` (saf), çalışma katmanı `Progression/SkillTree/Runtime/` (`SkillTreeManager`, stat anahtarları `PerkStats.Get`, veri tetikleyicileri, `PerkBehaviour` sınıfları, kayıt `PerkRegistry*.cs`). Yeni perk, kayıt girişi ve gerekirse bir davranış sınıfıyla eklenir; oyuncu kodu "perk X var mı" diye sormaz. Arayüz `UI/SkillTree/` (çalışma anında kurulur), düzenleme yalnız Hub'da. Eski `AxisProgressionManager` ve dört perk kontrolcüsü etkisiz kabuktur; `TempoBlade/Temizlik` menüsüyle kaldırılır.
- **Darbe hissi tek kapıdan:** hitstop, yavaş çekim, sarsıntı, kamera itmesi ve zoom kararını yalnız `VFX/ImpactDirector` verir; başka yerden `HitStopManager`/`CameraShakeManager` çağırma.
- **Tempo:** 0–100, kademe eşikleri `TempoManager`'da (40/70/90 → T1/T2/T3). Hasar/hız çarpanları ve UI renkleri kademeden gelir; eşiği UI'da yeniden tanımlama.
- **Dövüş sözleşmeleri:** `Combat/` içindeki `IDamageable`, `IDeflectable`, `DeflectContext`, `ParrySystem` (`TryBlockMelee`, `TryDeflect`, `TryParry`) ve `CombatPhysicsQueryUtility` oyuncu, düşman ve mermiler arasında ortaktır. Kusursuz parry, mermi sektirme ve karşı saldırı penceresi temel mekaniktir (perk gerektirmez); eski `ParryPerkController` etkisiz bir kabuktur.
- **Kılıç süpürmesi:** `Combat/BladeSweep` bıçağı taban→uç doğru parçası olarak ele alır, önceki ve şimdiki konumu arasını CircleCast ile tarar (prosedürel yay veya izlenen 3D bıçak noktaları). `PlayerCombat.PerformHit` hedef başına mantığı yerel `HandleHit`, kapanışı `FinishAttack` içinde tutar; vuruşlar savuruş boyunca gelir. **Hasar yetkisi prosedürel yaydadır:** erişim silahın `attackOffset + range` değeri, yay açısı ve darbe gecikmesi silah türünden (`WeaponArchetypeDefaults.GetArcDegrees/GetImpactLead`, `WeaponResolvedStats.arcDegrees/impactLead`). Animasyondaki 3D kılıcı izleme yalnız `trackedBladeIsAuthority` açılırsa hasar verir (eski yol; yavaş silahta vuruş kaçırıyordu). Saldırı başında girdi tamponu, nişan mıknatısı ve kısa adım uygulanır (`ApplyAimAssist`, `PlayerController.StartAttackStep`). `ParryBladeGuard` parry başında koruma yayı çizer ve kararı `ParrySystem`'e bırakır. Düşmanlar `EnemyBladeSwing` ile aynı süpürmeyi kullanır; eski anlık daire ve `AttackHitbox` tetik yolu kaldırıldı.
- **2.5D görüntü katmanı (`VFX/Visual3D/`):** Oynanış 2D'dir (Rigidbody2D, XY düzlemi); karakterler canlı 3D modeldir. `Iso3DVisual` modeli 2D hedefin üstüne koyar, 35° yatırır, `IsoFacingController` yönüne çevirir, derinliği `z = y·cot35°` ile verir. Karakterlerde 2D gövde sprite'ı, sprite Animator'u ve yönlü sprite animasyon sistemi yoktur (kaldırıldı): düşmanın yatay bakışı `EnemyBase.FacingDirection` durumudur (`UpdateFacing`), vuruş parlaması `ModelHitFlash`, atılma izi sürücülerdeki `TrailRenderer`'dır. Zemin gölgesi (`GroundShadow`) ve saldırı yayı (`WeaponArcVisual`) 2D kalır. Proje varsayılan olarak URP **2D Renderer** kullanır; 3D katmanı `Iso3DCamera`, `Visual3D` layer'ını ikinci bir Universal renderer ile şeffaf bir RenderTexture'a çizer ve HUD'un altına tam ekran bindirir (iki farklı renderer'lı base kamerayı doğrudan üst üste çizmek sarı/başlatılmamış tampon verir). Kamera ve ışık Play'de kendiliğinden kurulur.
- **Derinlik kamerası (`VFX/Visual3D/IsoStage.cs`):** varsayılan görüntü kipi. Arena3D + Visual3D katmanlarını tek perspektif kamera ekrana çizer; 2D oyun katmanı ayrı bir yakalama kamerasıyla dokuya çizilip eğik zemin düzlemine serilir (`TempoBlade/StageGround`). Ana kamera yerinde kalır (Cinemachine, `Camera.main`) ama bir şey çizmez. **Ekran-dünya dönüşümünde `Camera.main.ScreenToWorldPoint` kullanma; `IsoView.ScreenToGameplay` / `GameplayToScreen` kullan.** `IsoStage.Enabled` kapalıyken (menü, Ayarlar, Play'de F9) eski üç katmanlı ortografik düzen çalışır; ikisi de çalışır durumda tutulmalı.
- **Vuruş hissi:** `ModelHitFlash` (malzeme değiştirerek beyaz siluet), `HitSpray`, `HitRecoil` (yalnız görüntü), `EnemyKnockback` (ağır vuruşta gerçek itme), `LocalFreeze`, `DeathSlice` (kesik ölümü) ve `ProjectileVisual3D` çalışma anında kendiliğinden kurulur; prefab kurulumu yoktur. Sesler `ProceduralSfx` ile kodda sentezlenir; katalogdaki gerçek klip önceliklidir. `EnemyBase.Die` ölen düşmanı tek yerden kapatır (`ShutDownForDeath`); alt sınıfların ayrıca kapatması gerekmez.
- **Build:** `TempoBlade/Build/Oyunu Derle` (`Editor/TempoBuild.cs`) ön kontrol yapar, `Resources/ShaderKeep` malzemelerini ve `Resources/BuildInfo.txt` damgasını yazar. Çalışma anında `Shader.Find` ile yeni bir shader kullanılırsa `TempoBuild.ShaderKeeps` listesine eklenmeli, yoksa build'de kaybolur.
- **Kahraman hattı:** Blender kaynağı `ArtSource/Hero/hero_esik.blend` (MPFB tabanı + kostüm, `mixamo` iskeleti; `hero_base.blend` çıplak taban) → `Art/Models/Hero/Hero.fbx` (Humanoid). Dışa aktarırken gövdenin shape key'leri işlenip MASK uygulanır (yardımcı geometri çıkmasın), sonra dosya geri alınır. Malzeme paleti `Editor/HeroModelSetup.cs` tablosundadır; parlayan yuvalar (`Hero_Horn/Blade/Trim/Eye`) `TempoEmissionDriver` ile tempoya bağlanır, `HeroPresence` kenar ışığı ve zemin halkası ekler. Animasyonlar `Art/Animations/Hero/` (Mixamo, "Without Skin"); `HeroAnimationImporter` bu klasörü otomatik Humanoid alır. Avatarı kopyalama (CopyFromOther) Mixamo kök adı farklı olduğu için başarısız olur, her klip kendi avatarını oluşturur. `HeroAnimatorDriver` Animator'u oynanış olaylarından sürer.
- **Dövüş animasyon altyapısı:** her saldırının bir hareket şekli vardır (`Combat/AttackMotion`: oyuncuda `ComboStepData.motion` / `PlayerCombat.CurrentAttackMotion`, düşmanda `TelegraphAttack(..., motion, attackId)` / `EnemyBase.CurrentAttackMotion`; prosedürel yayın yönü de buradan gelir). Klipler veridedir: `CombatAnimationLibrarySO` (Resources) silah türü → `CombatAnimationSetSO`, düşman tipi → set ve çarpışma kurallarını tutar; `CombatAnimationPlayer` klibi Playables ile Controller'ın üstünde oynatır ve prosedürel tepki pozları ekler. Kılıç çarpışmasında `ClashChoreography` (silah + hareket) × (düşman + saldırı) eşleşmesinden iki tarafın tepkisini seçer; önce kütüphanedeki en özel kural, yoksa yön mantığı. Klip ya da kütüphane yoksa sürücüler Controller'daki Attack1-3 durumlarına düşer. Ayrıntı ve klip ad kuralı: `Docs/design/animasyon-altyapisi.md`.
- **Editör kurulum menüleri:** `TempoBlade/2.5D/1–5` (proje ayarları, yer tutucu, kahraman modeli, Animator, bıçak noktaları), `TempoBlade/Animasyon/Dovus Animasyon Kutuphanesini Kur` (klip adlarından set ve kütüphane) ve `TempoBlade/Temizlik/...` (eski sahne/prefab kalıntıları; editörde güncel görünüm önizlemesi). Hepsi tekrarlanabilir ve onay ister; sahneyi kendiliğinden kaydetmez (temizlik menüsü kaydedeceği sahneleri onay penceresinde söyler). Yeni kurulum araçları da bu kalıbı izlemeli.

## Bilinen tuzaklar

- Bu projede yeni PNG'ler otomatik olarak **Multiple** sprite moduyla dilimlenir; `Resources.Load<Sprite>` yalnız ilk dilimi döndürür. Resources'tan sprite gerekiyorsa `Texture2D` yükleyip `Sprite.Create` kullan (bkz. `UI/TempoBladeMeterUI`).
- Unity 6.6'da `Object.GetInstanceID()` ve TMP `enableWordWrapping` derleme hatasıdır (`GetEntityId()`, `textWrappingMode` kullan); `FindFirstObjectByType` eskimiştir (`FindAnyObjectByType`).
- Unity sürüm geçişleri prefab/sahne/ProjectSettings dosyalarını içerik değişikliği olmadan yeniden yazar; bunları ayrı commit'te tut. TMP fallback font atlası (`LiberationSans SDF - Fallback.asset`) oynarken kendiliğinden değişir; işle ilgisizse commit'e katma.
- `Builds/`, `Library/`, `UserSettings/` git dışıdır. Unity açıkken dal birleştirirken dosyalara dokunmamak için `git fetch . dal:main` ile ileri sar.

## Sanat yönü

**Tek güncel sanat kaynağı Astral Fracture Art Bible'dır (v0.3): `Docs/ArtBible/AstralFracture/ART_BIBLE.md`.** Kullanıcı kararları 17.1, açık konular 17.2'dedir. Konseptler aynı klasörde `01`–`08`, üretilen referanslar `referanslar/KATALOG.md`. Rehber yalnız görünüşü yönetir; Combat V3 mekaniğini değiştiremez. Palet `#0A0A0A #292929 #8B5CF6 #22D3EE #EF4444` korunur. Savaş alanında parlak kırmızı yalnız kritik tehdittir. T0→T3 tırmanışı güçlüdür, T4 görünümü yalnız Taşkın'a aittir. Dokusuz malzeme zorunluluğu yoktur.

Model, animasyon, çevre ve VFX üretimi `Tools/AssetStudio/` hattıyla yapılır: ajan kullanımı `Tools/AssetStudio/AJAN_REHBERI.md`, veri biçimleri `Docs/AssetStudio/SOZLESMELER.md` ve V2 ekleri `Docs/AssetStudio/V2_SOZLESMESI.md`. Vertical Slice (`Assets/_Project/AstralSlice/`) kullanıcı tarafından onaylanmadan oyunun geri kalanı dönüştürülmez ve seri içerik üretilmez.

Eski yön (2026-11-26, dark fantasy × cyber-glitch) tarihsel kayıttır: `Docs/art/claude_design_promptlari.md`, `Docs/art/konseptler/`. Kılıç tempo sayacı sprite'ları hâlâ `Docs/art/tools/gen_tempo_meter_sprites.py` ile üretilir.
