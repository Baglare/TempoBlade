# 02 — Karakter, rig, gömülü silah ve Blender→Unity hattı

Tarih: 2026-11-30 · Dal: `feature/combat-v3` · Kapsam: salt okunur araştırma (Unity/Blender/build çalıştırılmadı).

Yöntem: `.meta`, `.prefab`, `.controller`, `.asset` YAML'ları ve C# kaynakları doğrudan okundu. İkili FBX'ler, yazılan küçük bir Python FBX ayrıştırıcısıyla (scratchpad'de, repoya yazılmadı) çözüldü: düğüm hiyerarşisi, geometri üçgen sayısı, malzeme yuvaları, skin bağlantısı, köşe sınırları. `.blend` dosyaları açılmadı (canlı Blender oturumuna dokunmamak için).

Etiketler: **DOĞRULANDI** = dosyadan okunarak teyit edildi. **VARSAYIM** = çıkarım, Unity/Blender'da teyit gerekir.

---

## 0. Tek paragraflık sonuç

Kılıç **gömülü değil**: `Hero.fbx` içinde `Hero_Sword` adında, `mixamorig:RightHand` kemiğine **kemik-ebeveynli (skin'siz) ayrı bir MeshRenderer** olarak duruyor; 5 malzeme yuvalı, 724 üçgen. Bu yüzden Blender'da ayırma/yeniden dışa aktarma gerekmiyor. En düşük riskli yol: çalışma anında sağ el kemiğine bir `WeaponSocket` kurup yeni silah prefab'ını oraya takmak, `Hero_Sword` renderer'ını `enabled=false` yapmak ve `BladeSweep.bladeBase/bladeTip`'i yeni prefab'ın noktalarına yeniden bağlamak. Hasar yetkisi prosedürel yayda olduğu için (`trackedBladeIsAuthority: 0`) bu değişiklik oynanışı etkilemez. Player.prefab ve sahnelere dokunmadan yapılabilir.

---

## 1. Hero.fbx — iskelet, mesh, malzeme, ölçek, avatar

Kaynak zinciri (DOĞRULANDI, `CLAUDE.md` "Kahraman hattı" + `Editor/HeroModelSetup.cs:8`): `ArtSource/Hero/hero_esik.blend` (MPFB gövde + kostüm, mixamo iskeleti; `hero_base.blend` çıplak taban) → `Assets/_Project/Art/Models/Hero/Hero.fbx` (Kaydara FBX Binary). Kahraman için **betik yok**: `ArtSource/Hero/` altında `.py` yok; düşman ve prop'ların betikleri var (`ArtSource/Enemies/enemy_builder.py`, `demon_builder.py`, `ArtSource/Props/props_builder.py`). Kahraman kostümü elle kurulmuş (VARSAYIM; hiçbir dokümanda kahraman kurulum adımı yok).

### 1.1 İskelet (DOĞRULANDI)
- Kök düğüm `Human.rig` (armature), altında 52 `LimbNode` kemik; **hepsi `mixamorig:` önekli**.
- Zincir: `mixamorig:Hips → Spine → Spine1 → Spine2 → {Neck → Head, Left/RightShoulder → Arm → ForeArm → Hand}`, bacaklar `UpLeg → Leg → Foot → ToeBase`.
- El kemikleri: `mixamorig:RightHand`, `mixamorig:LeftHand`.
- Parmaklar **var**: her elde Thumb/Index/Middle/Ring/Pinky × 3 eklem = 30 parmak kemiği (yaprak/`_end` kemiği yok, `add_leaf_bones=False` kalıbıyla uyumlu).
- Twist kemiği, silah kemiği, prop kemiği **yok**.
- `Hero.fbx.meta` Humanoid eşlemesi satır 182–591: `Spine1→Chest`, `Spine2→UpperChest` (590–591), 30 parmak dahil tam eşleme. Meta'daki iskelet kopyasının kökü `Hero(Clone)` (599).

### 1.2 Mesh'ler ve malzeme yuvaları (DOĞRULANDI, FBX ayrıştırma)
23 mesh nesnesi; 22'si SkinnedMeshRenderer, 1'i (`Hero_Sword`) skin'siz:

| Nesne | Üçgen | Skin | Malzeme yuvaları (sırayla) |
|---|---:|---|---|
| `Human` (gövde, MPFB taban) | 26 756 | evet | Hero_Undersuit, Hero_Skin |
| `Hero_Coat` | 11 240 | evet | Hero_Coat |
| `Hero_CoatTails` | 1 472 | evet | Hero_Coat, Hero_Trim |
| `Hero_Sword` (RightHand altında) | 724 | **hayır** | TB_BicakCelik, **Hero_Blade**, TB_Karacelik, TB_Pirinc, TB_Deri |
| `TB_Omuzluk`, `TB_Omuzluk_Sag` | 522 ×2 | evet | TB_Karacelik, TB_Kenar, TB_Pirinc |
| `Hero_Hood` | 516 | evet | Hero_Coat, TB_Astar, TB_Dikis, TB_Pirinc, Hero_Trim |
| `TB_Kemer` | 284 | evet | TB_Deri, TB_Pirinc, TB_Karacelik, **Hero_Blade** (5 poligon) |
| `Hero_Horns` | 272 | evet | TB_Obsidyen, Hero_Horn |
| diğer 13 TB_* parça (kayış, çizme, kolçak, baldırlık, yaka, saç, palto şeritleri) | 96–240 | evet | çeşitli TB_* |
| `Hero_Eyes` | 40 | evet | Hero_Eye |

- **Toplam: 44 306 üçgen** (gövde %60). Düşmanlarla aynı MPFB taban gövdesi (26 756 üçgen) — üçgen bütçesinin ana tüketicisi.
- 18 malzeme remap'i `Hero.fbx.meta:7–96` (Hero_Blade, Hero_Coat, Hero_Eye, Hero_Horn, Hero_Skin, Hero_Trim, Hero_Undersuit, TB_Astar, TB_BicakCelik, TB_Deri, TB_Dikis, TB_Dokuma, TB_Karacelik, TB_Kenar, TB_Obsidyen, TB_Pirinc, TB_Sac, TB_Sac_Vurgu) → `Assets/_Project/Art/Materials/Hero/*.mat`. Renk tablosu `Editor/HeroModelSetup.cs:34–54`.
- **Dikkat:** `Hero_Blade` yuvası yalnız kılıçta değil, kemerde de (`TB_Kemer`, 5 poligon) kullanılıyor. "Hero_Blade yuvasını gizle" yaklaşımı kemerdeki parlak tokayı da etkiler.

### 1.3 Ölçek ve eksen (DOĞRULANDI)
- FBX GlobalSettings: `UnitScaleFactor 100` (cm), `UpAxis 1 (Y)`, `FrontAxis 2`.
- Meta: `globalScale: 1` (127, 991), `useFileScale: 1` (166) → Unity'de 1 birim = 1 m.
- Gövde geometrisi yerel Z 0 … 1,87 → **boy ≈ 1,87 m** (Blender Z-up; FBX düğümlerinde −90° X dönüşü var, meta 899+ `rotation: {x: -0.7071068 ...}`).
- `Iso3DVisual` modeli 35° yatırır ve +Z'yi oyun yönüne çevirir (`VFX/Visual3D/Iso3DVisual.cs:85`, `Iso3DSettings.ElevationDeg = 35f` :125).

### 1.4 Avatar / import (DOĞRULANDI)
- `animationType: 3` (Human) `Hero.fbx.meta:998`, `avatarSetup: 1` (CreateFromThisModel) :1000, `importAnimation: 0` :178, `importBlendShapes: 0` :136, `materialImportMode: 1` :98, `optimizeGameObjects: 0` :107 (kemik transform'ları açık; çalışma anında kemiğe nesne takmak mümkün).
- Bu ayarları `HeroModelSetup.Run()` yazar (`Editor/HeroModelSetup.cs:81–88`).

---

## 2. Kılıç nerede, bıçak noktaları, güvenli ayırma

### 2.1 Konum (DOĞRULANDI)
- `Hero_Sword` **ayrı obje**, ebeveyni `mixamorig:RightHand` (`Hero.fbx.meta:824–828`): yerel konum `(0, 0.0546, 0)`, dönüş `(-0.4655, 0.5255, 0.3806, 0.6019)`.
- Skin'siz (FBX'te Skin deformer bağlantısı yok) → Unity'de `MeshFilter + MeshRenderer`. Hero.fbx'teki **tek MeshRenderer** budur; bu nedenle `Player.prefab:2175–2179` stripped `MeshRenderer` (source fileID `6658852698528722769`) `Hero_Sword`'dur (VARSAYIM, güçlü: FBX'te başka skin'siz mesh yok).
- Kılıç mesh'i yerel sınırları: X ±0,12 (balçak genişliği), Y ±0,03 (kalınlık), Z −0,16 … 1,02 → **uzun eksen +Z, uzunluk 1,18**. Orijin kabza/el bölgesinde.

### 2.2 Bıçak noktaları (DOĞRULANDI)
- Menü `TempoBlade/2.5D/5 - Kilic Noktalarini Ekle` → `Editor/HeroBladeSetup.cs`. `SwordName = "Hero_Sword"` (:13), `BaseFraction = 0.19f` ("0.23 / 1.18", :14). En uzun ekseni bulur, el kemiğinden uzak uç = `BladeTip`, taban = kabza→uç arasında %19 (:44–59), BladeSweep'e bağlar (:74–76).
- Prefab'daki sonuç: `BladeTip` GO `Player.prefab:216–246`, yerel `z = 1.02` (:241); `BladeBase` GO `:1522–1552`, yerel `z = 0.0642` (:1547) = −0,16 + 0,19×1,18. İkisi de Hero.fbx prefab örneğine **eklenmiş nesne** (`m_AddedGameObjects`, hedef `-5312664724793055370` = Hero_Sword transform'u, `Player.prefab:~2149–2156`).
- `BladeSweep` bileşeni `Player.prefab:1372–1399`, `bladeBase`/`bladeTip` referansları :1390–1391. `PlayerCombat.bladeSweep` :1085.
- **Hasar yetkisi bunlarda değil:** prefab `useTrackedBlade: 1` (:1090), `trackedBladeIsAuthority: 0` (:1092). Kod: `PlayerCombat.cs:1426` yalnız authority açıkken `BeginTracked` çağırır, aksi halde `BeginArc` (prosedürel yay, :1435). Yani bıçak noktaları bugün fiilen pasif (görsel/izleme için hazır).

### 2.3 Güvenli ayırma — seçenekler ve risk

| Yol | Ne gerekir | Risk |
|---|---|---|
| **A. Unity çalışma anı: `Hero_Sword` MeshRenderer `enabled=false` + sokete yeni prefab** (önerilen) | Yeni runtime bileşen; Player.prefab/sahne/FBX değişmez | En düşük. Geri dönüş: bileşeni kaldır. Kılıç verisi ve BladeBase/Tip korunur. |
| B. Hero_Blade alt-mesh'ini gizleme | Malzeme/alt-mesh manipülasyonu | Anlamsız: kılıç zaten ayrı renderer; ayrıca Hero_Blade kemerde de var. |
| C. Blender'da kılıcı silip FBX'i yeniden dışa aktarma | `hero_esik.blend` düzenleme + shape key/MASK uygulama + geri alma ritüeli (CLAUDE.md "Kahraman hattı") | Orta-yüksek: FBX yeniden import edilince `Hero_Sword` kaybolur → BladeBase/BladeTip'in ebeveyni (`m_AddedGameObjects` hedefi) kırılır, prefab'da kayıp eklenmiş nesneler ve null `bladeBase/Tip`; `TempoEmissionDriver.emissiveRenderers` içindeki MeshRenderer referansı null olur; `HeroBladeSetup` menüsü çalışmaz. Kullanıcının commit edilmemiş Player.prefab değişikliğiyle çakışır. |
| D. Unity'de `Hero_Sword` GO'yu `SetActive(false)` | — | A'dan kötü: BladeBase/BladeTip onun çocukları; pasif nesnede noktalar da pasifleşir (transform hâlâ hesaplanır ama ileride izleme açılırsa kafa karıştırır). `renderer.enabled=false` tercih edilmeli. |

Yan sistemlerin kapatılmış renderer'a tepkisi (DOĞRULANDI):
- Neon kabuk (`VFX/Neon/TempoNeonCharacters.cs:397–399`): kaynak `src.enabled` false ise kabuk da gizlenir. ✔
- `ModelHitFlash` renderer listesini **ilk flaşta tembel** toplar (`ModelHitFlash.cs:144–157`, `renderers != null` ise yeniden toplamaz) — kapatılmış renderer'a property block yazması zararsız; ama yeni eklenen silah, liste oluştuktan sonra takılırsa flaş almaz.
- `TempoEmissionDriver` yuva maskesini `Start()`'ta kurar (`TempoEmissionDriver.cs:40–43`, `BuildSlotMask` :63+); yeni renderer'lar için yeniden kurma API'si yok.

---

## 3. Düşman modelleri (DOĞRULANDI)

Hepsi gerçek, Blender'da `enemy_builder.py` / `demon_builder.py` ile kurulmuş model; aynı MPFB taban gövde (26 756 üçgen) ve **aynı 52 kemikli `mixamorig:` iskeleti** (parmaklar dahil). Ortak Animator: `Art/Animations/Hero/Hero.controller` (guid `257d38d0…`), sürücü `EnemyAnimatorDriver`. Kurulum: `Editor/EnemyModelSetup.cs` menüleri 7/8/9.

| Prefab | Model | Üçgen | Silah/el parçası (kemik) |
|---|---|---:|---|
| Enemy_Melee | Footman.fbx | 51 600 | Foot_Axe (RightHand), Foot_Shield (LeftForeArm) |
| Enemy_Duelist | Duelist.fbx | 62 096 | Duel_Sword (RightHand), Duel_Buckler (LeftForeArm) |
| Enemy_Warden | Paladin.fbx | 83 536 | Pal_Mace (RightHand), Pal_TowerShield (LeftForeArm) |
| Enemy_Deadeye | Marksman.fbx | 61 048 | Mark_Crossbow (RightHand) |
| Enemy_Trapper | Trapper.fbx | 52 484 | Trap_Hook (RightHand), Trap_Net (LeftHand) |
| Enemy_WardenLinker | Inquisitor.fbx | 46 760 | Inq_Censer_L/R (Left/RightHand) |
| Enemy_Caster | Warlock.fbx | 45 468 | Warl_Orb_L/R |
| Enemy_Kamikaze | Imp.fbx | 36 812 | Imp_Claws_L/R |
| Enemy_Assassin | Shade.fbx | 52 838 | Shade_Dagger (RightHand) |
| Enemy_Dasher | Skirmisher.fbx | 44 604 | Skir_Shard_L/R |
| Enemy_Resonator | Chanter.fbx | 45 384 | Chant_Hand_L/R |
| Enemy_Boss | GreatDemon.fbx | 41 404 | Boss_Claws_L/R; prefab ölçeği 1,3 (`EnemyModelSetup.cs:176`) |
| Enemy_Berserker (izlenmiyor, yeni) | Enemy_Melee **varyantı** → Footman | — | yalnız konum/ad/`enemy` override |
| Enemy_Colossus (izlenmiyor, yeni) | Enemy_Boss **varyantı** → GreatDemon | — | konum/ölçek override |
| Enemy_Dummy | Visual3D yok (3D model yok) | — | — |

- Tüm düşman silahları kahramandaki gibi **kemik-ebeveynli rigid mesh**: `enemy_builder.py:136–144` `rigid()` → `ob.parent_type='BONE'`, `sword()` :237–248 `hand_frame()` (:223) ile RightHand ucuna hizalar. Ortak "soket" kavramı yok; silah, FBX'in parçası.
- Dışa aktarma ayarı (`enemy_builder.py` `export_fbx`): `object_types={'ARMATURE','MESH'}`, `apply_unit_scale=True`, `apply_scale_options='FBX_SCALE_ALL'`, `axis_forward='-Z'`, `axis_up='Y'`, `add_leaf_bones=False`, `bake_anim=False`. Kahramanın da aynı ayarlarla çıktığı VARSAYIM (kemik/ölçek desenleri birebir aynı).
- Düşman prefab'larında BladeBase/BladeTip yok (yalnız Player.prefab:226/1532).

---

## 4. Animasyon klipleri ve Animator Controller (DOĞRULANDI)

Klasör `Assets/_Project/Art/Animations/Hero/` — 11 klip, hepsinin take adı `mixamo.com` (Mixamo "Without Skin"). `HeroAnimationImporter` (`Editor/HeroAnimationImporter.cs`) bu klasörü ve `Art/Animations/Enemies/`'i (henüz yok) Humanoid, CreateFromThisModel, malzemesiz alır; adında idle/run/walk/strafe/loop geçenler döngülü + XZ kilitli (:20, :54–67).

| Klip | Döngü | Controller durumu |
|---|---|---|
| Hero_Idle1 / Idle2 | evet | Idle1 / Idle2 (IdleVariant) |
| Hero_Idle3 | evet | Locomotion blend tree eşik 0 |
| Hero_Run | evet | Locomotion blend tree eşik 1 |
| Hero_Slash1 / 2 / 3 | hayır | Attack1 / 2 / 3 |
| Hero_Dodge, Hero_Parry, Hero_Hit, Hero_Death | hayır | Dodge, Parry, Hit, Death |

- `Hero.controller`: tek katman "Base Layer", varsayılan durum **Locomotion** (1D blend tree, `Speed`). Parametreler: `Speed` (float), `AttackIndex` (int), `AttackSpeed` (float), `IdleVariantIndex` (int), `Dead` (bool), tetikler `Attack`, `Parry`, `Dodge`, `Hit`, `IdleVariant`. Kurulum menüsü `Editor/HeroAnimatorSetup.cs`.
- Üst katman: `CombatAnimationPlayer` (Playables) `Resources/CombatAnimationLibrary.asset` → `HeroSet_Default` / `EnemySet_Default` (`ScriptableObjects/Animations/Combat/`) — ikisi de aynı üç klibi (Slash1/2/3) motion 1/2/3'e bağlar; `heroSets: []`, reaksiyon klibi yok (prosedürel pozlar). Darbe anları: Slash1 0,41, Slash2 0,49, Slash3 0,55 (`Docs/design/animasyon-altyapisi.md:58–62`).
- Düşmanlar kahramanın kliplerini paylaşır (aynı controller + aynı set). Silah türüne özel klip yok; `Docs/design/animasyon-altyapisi.md:41–48` ad kuralı (`Hero_[Silah_]Hareket[N]`) tanımlı ama boş.
- Not: `BENIOKU.md` `Hero_Idle.fbx` diyor; gerçekte `Hero_Idle1–3` var (belge eski).

---

## 5. Silah görseli oyunda değişiyor mu? (DOĞRULANDI: hayır)

- `PlayerWeaponRuntime.EquipWeapon` (`Player/PlayerWeaponRuntime.cs:90–104`) yalnız `owner.currentWeapon`'u atar, kayda yazar, komboyu sıfırlar. Görsel/model değişimi yok, **olay (event) yayımlamıyor**. Çağıranlar: `PlayerCombat.EquipWeapon` (:391), `LoadEquippedWeapon` (:311 Start yolunda), `UI/StatsPanel.cs:305–310`.
- `WeaponSO` görsel alanı olarak yalnız `Sprite icon` (:17) ve `weaponType` (:18) taşır; mesh/prefab alanı yok. `WeaponType`: Unknown, Sword, DualBlades, Greatsword, Spear, Katana, Scythe, DemonHand, WarHammer, DualSwords (`WeaponCombatDefinitions.cs:6–18`).
- Silah türü görsele yalnız dolaylı yansıyor: animasyon seti seçimi (`HeroAnimatorDriver.CurrentSet`, :159–163) ve prosedürel yay açısı/2D `WeaponArcVisual`. 3D kılıç her silahta aynı `Hero_Sword`.
- "Weapon socket" kavramı **kodda yok** (`Socket|WeaponSocket` aramasında eşleşme yok). En yakın emsal: `HeroMutationPlaceholder` çalışma anında `animator.GetBoneTransform(HumanBodyBones.RightHand)`'e ilkel parça takar (`VFX/Visual3D/HeroMutationPlaceholder.cs:69–83`, `EnsureFor` :28–35) — soket deseninin bu projede çalışan kanıtı.

---

## 6. Player.prefab 3D hiyerarşisi: prefab'da mı, çalışma anında mı?

**Prefab'da serileştirilmiş** (DOĞRULANDI):
```
Player (Player.prefab:953)
└─ Visual3D (:733)  [Iso3DVisual :755, TempoEmissionDriver :774, HeroAnimatorDriver :797]
   └─ Model = Hero.fbx PrefabInstance (:1553–2159, guid c111042f…)
      ├─ Animator → Hero.controller (m_Controller override ~:2070), applyRootMotion/culling override
      ├─ 23 renderer (60 m_Layer=8 Visual3D, 23 sorting override)
      └─ … mixamorig:RightHand / Hero_Sword
            ├─ BladeBase (eklenmiş, :1522)
            └─ BladeTip  (eklenmiş, :216)
```
- `TempoEmissionDriver.emissiveRenderers` = 1 SkinnedMeshRenderer + 1 MeshRenderer (Hero_Sword) (:786–788), `materialNamePrefixes: []`, `tintBaseColor: 1` → **renderer'ın tüm yuvaları** tempo rengine boyanıyor. Bu, `HeroModelSetup.cs:131–139`'un bugün yazacağı durumla (yalnız parlayan yuvalar, `tintBaseColor=false`) **uyuşmuyor**; HEAD'deki prefab da aynı → menü 3, kodun son hâliyle prefab'a yeniden uygulanmamış (VARSAYIM: menü değişikliği prefab'a işlenmedi).
- Kullanıcının commit edilmemiş Player.prefab farkı (283 satır, 273 silme) eski perk kontrolcülerinin (Dash/Parry/Overdrive/CadencePerkController) kaldırılması — 3D hiyerarşiye dokunmuyor.

**Çalışma anında eklenen** (DOĞRULANDI): `HeroPresence` ve `CombatAnimationPlayer` (`HeroAnimatorDriver.Awake` :63–67), `DashTrail` (:226–264), `HeroMutationPlaceholder` parçaları, `ModelHitFlash` (`ModelHitFlash.cs:82`), `HitRecoil` (`HitRecoil.cs:33`), neon kabuk kopyaları (`TempoNeonCharacters`, `AfterSceneLoad` bootstrap :34–41), Iso3D kamera/ışık (`Iso3DCamera.EnsureExists`, `Iso3DVisual.Awake` :51). Layer `Visual3D` her Awake'te yeniden uygulanır (`Iso3DLayer.ApplyRecursively`, :50).

---

## 7. Öneri: bağımsız silah prefab'ı için en küçük değişiklik

Hedef: Player.prefab'a, sahnelere, `Hero.fbx`'e, mevcut `WeaponSO` asset'lerine dokunmadan; oynanış koduna görsel bağımlılık eklemeden.

### 7.1 Silah prefab sözleşmesi (Asset Studio'nun üreteceği)
- Orijin = kavrama noktası (Hero_Sword orijini ile aynı), **+Z = bıçak yönü**, X = balçak/kenar genişliği, Y = kalınlık (Hero_Sword sınırlarıyla aynı eksenler: X ±0,12, Y ±0,03, Z −0,16…1,02).
- Çocuk boş nesneler: `BladeBase`, `BladeTip` (zorunlu; mevcut adlar); isteğe bağlı `Grip_Off` (ikinci el), `FX_Edge`.
- Kök bileşen `WeaponVisual` (yeni, küçük MonoBehaviour): `Transform bladeBase, bladeTip; Renderer[] glowRenderers; string[] glowMaterialPrefixes` (tempo parlaması için).
- Ölçek 1 = 1 m, malzemeler URP/Lit (yeni shader varsa `TempoBuild.ShaderKeeps`'e eklenmeli — CLAUDE.md "Build").

### 7.2 Çalışma anı soket (yeni dosyalar, mevcut prefab değişmez)
1. **`VFX/Visual3D/HeroWeaponSocket.cs`** (yeni): `EnsureFor(GameObject player)` deseni (HeroMutationPlaceholder ile aynı). Awake/ilk LateUpdate'te:
   - `Animator.GetBoneTransform(HumanBodyBones.RightHand)` → altına `WeaponSocket` boş nesnesi; yerel poz = mevcut `Hero_Sword`'un yerel pozu (FBX'ten okunur: `(0, 0.0546, 0)` + meta dönüşü) — böylece yeni prefab mevcut kılıç kavrayışına oturur ve Mixamo kliplerinin el yörüngesi değişmez.
   - Etkin silah için prefab'ı `Instantiate(prefab, socket, false)`, `Iso3DLayer.ApplyRecursively`, `Hero_Sword` MeshRenderer'ı `enabled=false` (GO'yu pasifleştirme).
   - `BladeSweep.bladeBase/bladeTip`'i prefab'ın noktalarına ata; silah kaldırılınca eski `Hero_Sword/BladeBase|BladeTip`'e geri dön.
2. **Eşleme verisi:** `Resources/WeaponVisualCatalog.asset` (yeni `WeaponVisualCatalogSO`: `weaponName → prefab`, yoksa `weaponType → prefab`, yoksa null = mevcut Hero_Sword). `WeaponSO`'ya alan eklememek `data-driven-content` kuralına en uyumlu yol; ileride istenirse `WeaponSO`'ya opsiyonel `GameObject visualPrefab` eklenebilir (ekleme-yalnız, asset kimliği korunur).
3. **Tetik:** iki seçenek:
   - (sıfır oynanış değişikliği) Soket `LateUpdate`'te `combat.currentWeapon` referansını önceki değerle karşılaştırır; değişince yeniden takar.
   - (daha temiz, 3 satır) `PlayerCombat`'a `public event Action<WeaponSO> OnWeaponEquipped;` ve `PlayerWeaponRuntime.EquipWeapon` sonunda çağrı. Mimari kural "görsel olaylara bağlanır" ile uyumlu.
4. **Kanca noktası:** `HeroAnimatorDriver.Awake` içine `HeroWeaponSocket.EnsureFor(...)` satırı (prefab'da zaten bulunan bileşen; YAML'a dokunulmaz) — ya da `RuntimeInitializeOnLoadMethod` + `PlayerSpawnPoint` sonrası arama.
5. **Yan sistem yamaları (küçük):**
   - `TempoEmissionDriver`: `public void SetExtraRenderers(Renderer[] r, string[] prefixes)` + `BuildSlotMask()` yeniden çağrı (bugün yalnız `Start`'ta kuruluyor).
   - `ModelHitFlash`: `public void InvalidateRenderers()` (cache'i null'a çeker; `EnsureRenderers` :144 tembel yeniden toplar). Silah değişiminde çağrılır.
   - `TempoNeonCharacters`: oyuncu kabuğu bir kez kurulur (`TrySetup` :243–292); yeni silaha kabuk için yeniden kurulum gerekir. İlk sürümde kabuksuz kalabilir (VARSAYIM: görsel kayıp küçük; T3 neon modunda fark edilir).
6. **Doğrulama:** `bash Tools/compile-check.sh` (Unity açılmadan derleme). Görsel uyum ve tutuş açısı Play Mode'da kullanıcı tarafından denenmeli (bu raporda çalıştırılmadı).

Oynanış etkisi: yok — `trackedBladeIsAuthority=false` (prefab :1092, kod `PlayerCombat.cs:40,1426`), hasar ve erişim `WeaponSO.attackOffset + range` ile prosedürel yayda. Bıçak noktaları yalnız izleme/ileride iz efekti için.

### 7.3 Neyin tutmayabileceği (açık risk)
- Mixamo klipleri tek elli kılıç için; mızrak/tırpan/büyük kılıç prefab'ı aynı sokette tutuş olarak yanlış görünebilir (el ekseni değil, kol yörüngesi sorunu). Silah türü başına soket ofseti (`WeaponVisual.gripOffset`) ve ileride türe özel klip seti (`heroSets`) gerekecek.
- Ölçek: Iso3DVisual ebeveyn ölçeğini terslediği için (`Iso3DVisual.cs:88–92`) soket altındaki nesne dünya ölçeğinde 1 kalır; ama RightHand kemiğinde ~1.00001 ölçek kalıntıları var (meta :823) — ihmal edilebilir.
- `HeroModelSetup` menüsü yeniden çalıştırılırsa prefab'daki Model yerinde kalır (`alreadyHero`, :107–112) — soket çalışma anında kurulduğu için etkilenmez.

---

## 8. Asset Studio için çıkarımlar (kısa)
- Rig standardı fiilen hazır: **52 kemik `mixamorig:` + 30 parmak, Humanoid, CreateFromThisModel, 1 birim = 1 m, Y-up/−Z ileri, leaf bone yok**. Yeni karakterler bu standarda uyarsa mevcut 11 Mixamo klibi ve Hero.controller doğrudan çalışır.
- Silah/aksesuar kalıbı: kemik-ebeveynli rigid mesh (Blender `parent_type='BONE'`). Asset Studio karakter FBX'ine silah gömmek yerine ayrı silah prefab'ı + çalışma anı soket üretmeli; mevcut düşmanlar gömülü kalabilir.
- Bütçe: gövde tek başına 26 756 üçgen; izometrik kamerada fazla. Yeni karakterlerde MPFB proxy/decimate düşünülmeli (VARSAYIM: performans ölçülmedi).
- Otomasyon emsali: `props_builder.py` arka planda `blender -b --factory-startup -P` ile çalışıyor (`props_builder.py:2–3`); düşman betikleri açık oturumda `exec` ile. Kahraman için tekrarlanabilir betik yok — Asset Studio'nun ilk açığı.

## 9. Doğrulanmayanlar
- `.blend` içerikleri (modifier, shape key, MASK, kostüm parçalarının Blender adları) açılmadı.
- `Player.prefab`'daki emissive SkinnedMeshRenderer'ın (`8138523820207138008`) hangi mesh olduğu (Hero_Horns olası) çözülmedi — fileID'ler hash (`fileIdsGeneration: 2`).
- Unity, Play Mode, derleme çalıştırılmadı; önerilen kod yazılmadı.
