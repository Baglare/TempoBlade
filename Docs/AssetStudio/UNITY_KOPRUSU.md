# Asset Studio — Unity köprüsü

Sözleşme: `SOZLESMELER.md` bölüm 0, 2, 3, 5. Bu not köprünün nasıl çalıştırıldığını, ne yazdığını ve çalışma anındaki parçaları anlatır.

## Kullanım

- **Menü:** `TempoBlade/Asset Studio/Uretilenleri Ice Aktar` — ne yazılacağını onay penceresinde söyler; sahneye dokunmaz, sahne kaydetmez. `TempoBlade/Asset Studio/Ice Aktarmayi Denetle` yalnız raporu yazar.
- **Prototip görsellerini mevcut silahlarda açmak:** `TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula` ve `... Kaldir`. Katalogdaki `applyTypeDefaults` anahtarını açar/kapatır (onaylı, Undo'lu; değişen tek dosya katalogdur, Play'deyken takılı görsel hemen yenilenir). Onay penceresi etkilenecek mevcut silahları sayar. Köprü bu anahtara hiç dokunmaz.
- **Batch (izole kopyada):**
  ```
  py -3 Tools/AssetStudio/unity/isolated.py run --method AssetStudioBridge.ImportAllBatch --expect-result
  py -3 Tools/AssetStudio/unity/isolated.py run --method AssetStudioBridge.ValidateAllBatch --expect-result
  ```
  Onaysızdır. Hata ya da başarısız denetimde `EditorApplication.Exit(1)`. Son satır `TB_RESULT {json}` (`ok`, `valid`, sayılar, `errors`, `warnings`). `-asNoWeaponSO` ek argümanı prototip `WeaponSO` üretimini atlar.
- **Rapor:** `Docs/AssetStudio/raporlar/unity-import.json` (`tb.unity-import/1`; öğe başına `checks[]`, `tb.inspect/1` biçiminde).

Gerçek projede Unity açıkken batch çalıştırılmaz; köprü önce izole kopyada denenir, çıktılar `isolated.py pull` ile geri taşınır.

## Ne yazar

| Girdi | Çıktı |
|---|---|
| `Art/Generated/Weapons/<id>/<id>.weapon.json` + `<id>_<rol>.fbx` | FBX `.meta` ayarları; `Materials/Weapons/Generated/<id>_<yuva>.mat`; `Prefabs/Weapons/Generated/WPN_<id>_<rol>.prefab`; katalog girişi |
| `Art/Models/Hero/Hero.fbx` | katalogdaki sağ/sol soket yerel pozu (`socketsMeasured`) |
| `Art/Animations/Hero/<klip>.move.json` + `<klip>.fbx` | klibin avatarı Hero.fbx'ten; `HeroSet_<Tür>` (yoksa varsayılan setin klipleriyle kurulur) ya da ortak katmanda `HeroSet_Default` kaydı; kütüphane bağlaması |
| katalogdaki her silah (prototip) | `ScriptableObjects/Weapons/Generated/Weapon_Gen_<id>.asset` — **WeaponDatabase'e eklenmez** |

**FBX ayarları:** dosya ölçeği (1 birim = 1 m, Hero.fbx ile aynı), kamera/ışık/animasyon/iskelet yok, ağ sıkıştırma kapalı, köşe kaynaşması ve ikincil UV üretimi kapalı (UV2 = `TEXCOORD1` kırılma verisidir; Unity lightmap UV'si üretirse veri bozulur), Read/Write açık (denetim köşe rengini okur; ağlar küçük), malzemeler yuva adıyla `<id>_<yuva>.mat`'a yeniden eşlenir. Ölçek denetimi: `Grip→BladeTip` uzaklığı manifesttekinden %2'den fazla saparsa `globalScale` düzeltilir ve uyarı yazılır.

**Malzemeler:** altı sabit yuva her silahta kurulur (`AF_Obsidian` koyu mor-siyah cam, `AF_DarkMetal` koyu çelik, `AF_Core` öz rengi HDR ışıma, `AF_Trim` soluk pirinç, `AF_Wrap` koyu deri, `AF_Crystal` yarı ışıyan öz rengi). Yuva görünüşü yalnız ilk kurulumda yazılır (elle ayar korunur); öz rengi ve `_Axis*` her çalışmada güncellenir.

**Prefab çerçevesi:** kök `WPN_<id>_<rol>` Grip noktasındadır; `+z = BladeTip − Grip`, `+x = (EdgeRef − BladeBase)` z'ye dikleştirilmiş, `y = cross(z, x)`. Model (FBX iç içe prefab örneği) çocuk olarak bu çerçeveye hizalanır. Kökte `WeaponVisual` (`bladeBase`, `bladeTip`, `gripOff`, `renderers`).

**Shader eksenleri:** `_AxisEdge/_AxisFlat/_AxisAlong` = Blender silah çerçevesinin (+X kenar, +Y yüz, +Z boy) 1 m'lik birim vektörlerinin ağın nesne uzayındaki karşılığı. Manifest çerçeve noktalarından (Blender) ve FBX'teki boş nesnelerden (Unity) doğrusal dönüşüm çözülür. Çerçeve noktaları Blender'da tek düzlemde (y = 0) olduğundan üçüncü eksen ölçülemez; FBX aktarımının bir yansıma içerdiği (det −1) varsayılarak `-(A × B)` alınır. **Bu varsayım Unity'de görsel olarak doğrulanmalıdır** (`_Fracture = 1` iken parçalar yüz yönünde ters kaçıyorsa işaret tersine çevrilir). Bir silahın parçaları farklı nesne uzayı eksenine sahipse hata yazılır (malzemeler silah başına ortaktır).

**Katalog eşleşmesi:** `weaponName` önceliği: manifest `weaponName` > üretilen `WeaponSO.weaponName` (= `displayName`) > girişte elle yazılmış değer. Tür varsayılanı: manifestte `typeDefault` varsa o; yoksa köprüdeki **prototip tablosu**: Sword → `sword_fay_hatti`, Greatsword → `greatsword_dikilitas`, DualBlades → `dualblades_ikiz_kiymik`. Bu yalnız girişin `typeDefault` **bayrağını** işaretler.

**Tek anahtar: `applyTypeDefaults` (varsayılan KAPALI).** Katalogdaki bu alan kapalıyken `typeDefault` bayrakları yok sayılır: yeni görseli yalnız `weaponName`'i birebir eşleşen silahlar (üretilmiş `Weapon_Gen_*`) alır; mevcut `Weapon_Starter` / `Weapon_Dagger` / `Weapon_Test` eski `Hero_Sword`'u göstermeye devam eder. Açıkken özel eşleşmesi olmayan her silah, türünün varsayılanını takar. Anahtarı yalnız kullanıcı açar (yukarıdaki menü ya da katalogun Inspector'ı). Köprü ve `pull` anahtarı kapalı bırakır; denetim raporu değerini bilgi olarak yazar (`applyTypeDefaults`) ve üretilmiş her `WeaponSO`'nun anahtardan bağımsız, adla eşleştiğini denetler (`nameMatch:<id>`).

**Asset Studio klipleri yalnız Asset Studio görseliyle oynar.** Köprü, `.move.json`'u olan her klibi katalogdaki `studioClips` listesine yazar. Bu klipler soket tutuşuna (çekiç tutuşu) göre çözülür; eski `Hero_Sword` el kemiğine başka hizada bağlı olduğu için aynı klipte bıçağı yanlış yöne bakar. Bu yüzden eski kılıç görünürken (`HeroWeaponSocket.BlocksClip`) sürücü böyle bir klibi oynatmaz, varsayılan sete (Mixamo klipleri) düşer. Sonuç: anahtar kapalıyken mevcut silahların hem görünüşü hem saldırı animasyonu bugünkü hâlindedir; tür katmanındaki `Hero_Sword_LTR` de yalnız yeni görsel takılıyken oynar. (Bireysel klipler zaten `attackId` eşleşmesi olmadan seçilmez.)

**Prototip WeaponSO:** tür şablonu (`Weapon_Starter`/`Weapon_Dagger`/`Weapon_Gen_greatsword_dikilitas`; tanınmayan türde `Weapon_Starter` + uyarı) `EditorUtility.CopySerialized` ile kopyalanır; `weaponName = displayName`. `.move.json`'da `layer: weapon` ve `mechanics` olan kliplerden ilgili kombo adımının `motion`, `windupTime`, `activeTime`, `recoveryTime`, `committed` alanları yazılır. Var olan `Weapon_Gen_*` yeniden kopyalanmaz, yalnız zamanlama güncellenir.

**Klip kaydı:** `attackId` = klip adının son parçası (`animationKey`) yalnız `layer: weapon` için; tür katmanında boş. `impactNormalized` manifestten, yoksa `windup / (windup + active + recovery)`. `CombatAnimationSetup` menüsü sonradan çalıştırılırsa aynı klibin kombo adımı ve darbe değeri korunur (o menünün kuralı).

## Çalışma anı (`Scripts/VFX/Visual3D/Weapons/`)

- `WeaponVisualCatalogSO` — `Resources/AssetStudio/WeaponVisualCatalog`; arama: ad → (yalnız `applyTypeDefaults` açıksa) tür varsayılanı → null (eski kılıç). `studioClips`: köprünün kaydettiği hamle klipleri.
- `HeroWeaponSocket` — `HeroAnimatorDriver.Awake` içinde `EnsureFor(this)` ile kurulur. El kemiklerinin altına `WeaponSocket_R/L` açar, `PlayerCombat.currentWeapon`'ı hafif yoklamayla izler (oynanışta silah değişim olayı yok; oynanış koduna olay **eklenmedi**). Katalogda karşılık varsa prefab'ı takar ve `Hero_Sword`'un yalnız `MeshRenderer.enabled`'ını kapatır (BladeBase/BladeTip çocukları yaşar). `CurrentAnimationKey` verir.
- `WeaponFractureDriver` — `_Fracture` tabanı Tempo kademesinden (T0 0, T1 0,10, T2 0,28, T3 0,55), kısa darbeler `PlayerCombat.OnAttackHit`, `ParrySystem.OnParrySuccess`, `BladeClash.OnClashResolved` olaylarından; `_GlitchAmount` yalnız olay anında.
- `WeaponVisual` — `MaterialPropertyBlock` ile `_Fracture/_GlitchAmount`.
- Shader `Resources/Shaders/AstralWeapon.shader` (`TempoBlade/AstralWeapon`), `TempoBuild.ShaderKeeps` listesinde.

Mevcut dosyalarda yapılan en küçük değişiklikler:

- `HeroAnimatorDriver`: `Awake`'te `HeroWeaponSocket.EnsureFor(this)`; `HandleAttack`'te `FindAttack(..., null, ...)` yerine `weaponSocket.CurrentAnimationKey` (eski kılıçta null). Seçilen klip bir Asset Studio klibiyse ve eski kılıç görünüyorsa (`weaponSocket.BlocksClip`) `library.defaultHeroSet`'ten yeniden seçilir; o da engelliyse Controller'daki genel saldırı durumuna düşülür.
- `ModelHitFlash.InvalidateRenderers()`: renderer önbelleğini bırakır; ayrıca `TempoBlade/AstralWeapon` malzemeli renderer'lar artık "efekt kopyası" sayılıp dışlanmaz (silah vuruş parlaması alır).
- `TempoEmissionDriver.SetExtraRenderers(Renderer[])`: ek renderer'lara yalnız `_EmissionColor` yazar (taban rengi boyanmaz). Shader bunu `_TempoTint` payıyla ışımaya katar.
- `HeroAnimationImporter`: klibin yanında `<klip>.move.json` varsa avatar Hero.fbx'ten kopyalanır (`CopyFromOther`); Mixamo klipleri eskisi gibi kendi avatarını kurar. Bu yüzden `anim_factory` klipleri Hero.fbx ile **aynı kök ve kemik adlarını** (`Human.rig`, `mixamorig:*`) taşımalıdır.
- `TempoBuild.ShaderKeeps`: `Keep_AstralWeapon`.

## Bilinen sınırlar

- Neon kabuk (`TempoNeonCharacters`) takılan silaha kopya kurmaz; T3 neon kipinde silah kabuksuz görünür.
- `BladeSweep` bıçak noktaları eski `Hero_Sword` çocuklarında kalır (hasar yetkisi prosedürel yayda olduğu için oynanış etkilenmez; iz efektleri yeni bıçağı izlemez).
- Kombo adımı eşleşmesi: set girişindeki `comboStep` oynanıştaki `data.comboStep` ile aynı tabandadır (0). Play Mode koşusunda doğrulandı (bireysel klipler beklenen adımda seçildi).
- Bireysel klip yakın hareketi de kapar: `CombatAnimationSetSO.Score` kimlik (+50) ve adım (+20) puanını hareket yakınlığının üstüne ekler; ör. kılıçta 0. adımda `SlashLeftToRight` istenirse `Hero_Sword_RTL_fayhatti` genel `Hero_Slash2`'yi geçer (vitrin raporu `chain[].clipPicks`). Bugünkü kombolarda 0. adım zaten RTL olduğu için oyunda görünmüyor.
- `CombatAnimationSetup` menüsü (`Dovus Animasyon Kutuphanesini Kur`) setleri klip adlarından yeniden kurar; `studioClips` listesi katalogdadır ve o menüden etkilenmez.
- Vitrin yakalama yolunda (RenderTexture'a tek kamera isteği, Universal renderer) post-processing etkisizdir: Bloom'lu geçici Volume görüntüyü değiştirmiyor (post açık/kapalı kare farkı 0,00001). Vitrin görüntüleri fiilen post'suzdur.
- Unity doğrulaması ve bilinen kusurlar: `Docs/AssetStudio/raporlar/unity-dogrulama.md`.
