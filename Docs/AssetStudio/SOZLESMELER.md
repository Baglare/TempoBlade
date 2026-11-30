# TempoBlade Asset Studio — Veri Sözleşmeleri (v1)

Bu belge üretim hattındaki araçların birbirine verdiği sözdür. Araçlar birbirinin kodunu değil, buradaki dosya biçimlerini bilir. Biçim değişirse önce bu belge değişir.

Durum: 2026-11-30, ilk prototip. Sayılar ve alan adları prototipte doğrulandıkça güncellenir.

## 0. Temel ilkeler

1. **Üretim araçları oyun çalışma zamanından ayrıdır.** Araçlar `Tools/AssetStudio/` altındadır ve oyuna yalnız dosya (FBX, JSON) bırakır. Unity tarafında bunları okuyan tek yer `Assets/_Project/Scripts/Editor/AssetStudio/` köprüsüdür.
2. **Mekanik saat yetkilidir.** Hasar, menzil, yay ve zamanlama Combat V3 verisindedir (`WeaponSO`, `ComboStepData`, `WeaponArchetypeDefaults`). Model ve animasyon bu veriye uyar; tersini yapmaz. Bıçağın 3D uzunluğu hasarı değiştirmez.
3. **Çerçeveler eksen adıyla değil, fiziksel noktalarla tanımlanır.** Blender sağ el, Unity sol el koordinat kullanır; FBX aktarımı eksenleri çevirir. Bu yüzden hiçbir araç "+Z bıçaktır" varsayımına güvenmez. Her silah adlandırılmış boş nesneler (Grip, BladeBase, BladeTip, EdgeRef) taşır; her iki taraf çerçeveyi bu noktalardan kurar: `z = bıçak yönü`, `x = keskin kenar yönü (z'ye dikleştirilmiş)`, `y = cross(z, x)`.
4. **Üç animasyon katmanı ayrıdır:** ortak (silahsız/her silah), silah türü, bireysel silah. Unity'de bu ayrım zaten var: varsayılan set → `HeroSet_<Tür>` → `attackId` eşleşmesi (+50 puan).
5. **Karakter silahtan bağımsızdır.** Silah, el kemiğinin altındaki bir sokete takılan ayrı bir prefab'dır.
6. **Hiçbir araç tek bir AI sağlayıcısına bağlı değildir.** Yaratıcı girdi (tarif JSON'u) herhangi bir ajandan gelebilir; üretim deterministiktir (aynı tarif + aynı tohum = aynı çıktı).

## 1. Klasörler

```
Tools/AssetStudio/
  studio.py                  Orkestratör CLI (yalnız standart kütüphane)
  blender/                   Blender içinde çalışan betikler (bpy)
    tb_common.py             ortak: sahne, malzeme, ışık, render, FBX
    weapon_factory.py        silah DNA'sı -> FBX + manifest + önizleme
    tb_rig.py                kahraman iskeleti yardımcıları (IK, tutuş, bake)
    anim_factory.py          hamle tarifi -> FBX klip + manifest + önizleme
    inspector.py             teknik ve görsel denetim
  imagegen/                  OpenAI görsel üretimi (bütçe defterli)
  unity/                     izole Unity kopyası koşucusu
  specs/weapons/*.json       silah DNA'ları (tb.weapon/1)
  specs/moves/*.json         hamle tarifleri (tb.move/1)
Assets/_Project/Art/Generated/Weapons/<id>/      <id>_<rol>.fbx, <id>.weapon.json
Assets/_Project/Art/Animations/Hero/             Hero_*.fbx klipleri + <klip>.move.json
Assets/_Project/Prefabs/Weapons/Generated/       WPN_<id>_<rol>.prefab (köprü üretir)
Assets/_Project/Materials/Weapons/Generated/     <id>_<yuva>.mat (köprü üretir)
Assets/_Project/Resources/AssetStudio/WeaponVisualCatalog.asset (köprü üretir)
Docs/AssetStudio/onizleme/                       önizleme tabakaları ve raporlar
D:/TempoBladeStudio/                             çalışma alanı (TB_STUDIO_WORK ile değişir): işler, .blend, izole Unity kopyası
```

Blender yolu: `TB_BLENDER` ortam değişkeni, yoksa `D:/SteamLibrary/steamapps/common/Blender/blender.exe`. Başsız çağrı her zaman `blender -b --factory-startup --python <betik> -- <argümanlar>` biçimindedir (kullanıcı eklentileri yüklenmez). Her betik son satırda `TB_RESULT {json}` yazar; orkestratör sonucu buradan okur.

## 2. Silah DNA'sı — `tb.weapon/1`

Girdi: `Tools/AssetStudio/specs/weapons/<id>.json`. Üretici: `blender/weapon_factory.py`.

Sanat doktrini **Kabuk ve Öz**: silahın gerçek gövdesi ışıktan bir özdür; obsidyen kabuk onu sarar ve fay hatlarından ayrılır. Ayrılma miktarı tek bir shader parametresidir (`_Fracture`, 0–1).

| Alan | Anlam |
|---|---|
| `id` | küçük harf, alt çizgili kimlik: `sword_fay_hatti` |
| `displayName` | oyunda görünen ad |
| `weaponType` | `WeaponType` enum adı: Sword, DualBlades, Greatsword, Spear, Katana, Scythe, WarHammer, DualSwords |
| `rarity` | 1–5 (Normal, Nadir, Destansı, Efsanevi, Mitik) |
| `hands` | 1 ya da 2 (iki elli tutuşta `GripOff` çerçevesi üretilir) |
| `animationKey` | bireysel silah klip anahtarı; harf ve rakam, alt çizgisiz (`fayhatti`). Klip dosya adındaki son parça ve Unity'deki `attackId` budur |
| `seed` | rastgelelik tohumu |
| `core.color`, `core.strength` | öz rengi (`violet`, `cyan` ya da RGB) ve önizleme parlaklığı |
| `identity` | serbest metin: fikir, hareket kimliği |
| `parts[]` | bir ya da iki parça; `role`: `main` (sağ el) ya da `off` (sol el) |
| `parts[].blade` | `length`, `section` (diamond/hex/single), `width`/`backWidth`/`thickness`/`spine` anahtarları `[[t, metre], ...]`, `tipBias`, `notches[]`, `vein` |
| `parts[].fracture` | `pattern` (none/shear/step/shatter), `cuts[]` ya da `count`+`zone`, `tilt`, `gap`, `restStep`, `drift`, `spread`, `split` |
| `parts[].guard` | `type` (none/bar/star/claw/halo) ve türe özel ölçüler |
| `parts[].grip`, `pommel`, `orbiters`, `coreBlade` | kabza, topuz, serbest kristaller, öz bıçağı |

Çıktı: `Assets/_Project/Art/Generated/Weapons/<id>/`

- `<id>_<rol>.fbx`: tek ağ (mesh) + çocuk boş nesneler `Grip`, `BladeBase`, `BladeTip`, `EdgeRef`, iki elli silahta `GripOff`. Ağın kökeni `Grip` noktasıdır (ana elin avuç merkezi). Ölçü birimi metre.
- Malzeme yuvaları (ad sabit): `AF_Obsidian`, `AF_DarkMetal`, `AF_Core`, `AF_Trim`, `AF_Wrap`, `AF_Crystal`.
- Köşe verisi: `UV1 = (kenar, yüz)` ve `UV2 = (boy, faz)` parçanın `_Fracture = 1` iken gideceği öteleme (metre, silah çerçevesi bileşenleri). Köşe rengi `R = ışıma maskesi`, `G = boy boyunca 0–1`, `B = parça kimliği`.
- `<id>.weapon.json` (`tb.weapon.manifest/1`): `id`, `displayName`, `weaponType`, `rarity`, `hands`, `animationKey`, `core`, `parts[]` (`role`, `fbx`, `tris`, `verts`, `bladeLength`, `reach`, `gripLength`, `shardCount`, `faultLines`, `materials`, `frames`, `maxDrift`), `totalTris`, `preview`.
- Çalışma alanına `<id>.blend` (animasyon ve denetim bunu kullanır).

Bütçe: silah parçası başına en çok 1.500 üçgen, en çok 6 malzeme yuvası, doku yok (düz renk + shader).

## 3. Kahraman eli ve soket

Kaynak iskelet: `ArtSource/Hero/hero_esik.blend`, armatür `Human.rig`, 52 kemik, `mixamorig:` önekli. Kahraman Blender'da −Y yönüne bakar; sağı −X, yukarısı +Z. Mevcut kılıç `Hero_Sword` ayrı bir nesnedir ve `mixamorig:RightHand` kemiğine bağlıdır.

**Sağ el soketi** anatomik çekiç tutuşudur ve yalnız iskeletin fiziksel noktalarından kurulur (Blender ve Unity aynı tanımı kendi tarafında, dinlenme pozunda hesaplar). `Hand`, `Middle1`, `Index1`, `Pinky1` ilgili kemiklerin baş noktaları, `Hips` kalça kemiğidir.

- parmak yönü `v1 = Middle1 − Hand`, eklem hattı `v2 = Index1 − Pinky1`
- avuç normali `n`: `v1` ve `v2`'ye dik birim vektör; işareti `dot(n, Hips − Hand) > 0` olacak biçimde (dinlenme pozunda avuç gövdeye bakar)
- avuç düzlemindeki eksenler: `e1 = normalize(v1 − (v1·n) n)` (bilekten parmak köklerine), `e2 = ± normalize(cross(n, e1))`; işareti `dot(e2, v2) > 0` olacak biçimde (işaret parmağı tarafına)
- bıçak yönü `z = normalize(cos 25° · e2 + sin 25° · e1)`: kabza avucu çapraz geçer, bıçak işaret parmağı tarafından çıkar
- kenar yönü `x = normalize(e1 − (e1·z) z)`: keskin kenar yumruğun vuruş yönüne (parmak köklerine) bakar; bıçağın yüzleri avuç normaline bakar
- köken: `Hand + 0,72 · |v1| · e1 + 0,024 m · n` (kapalı yumruğun içi, avuç ortası)
- `y = cross(z, x)`

Bütün işaretler iç çarpım koşuluyla sabitlendiği için tanım koordinat sisteminin elinden (sağ/sol) bağımsızdır.

Üç sabit iki tarafta adlandırılmış sabittir ve birebir aynıdır; biri değişirse üçü de (bu belge dahil) birlikte değişir:

| Sabit | Değer | Blender (`tb_rig.py`) | Unity (`HeroWeaponSocket.cs`) |
|---|---|---|---|
| kökenin `e1` boyunca oranı | 0,72 | `GRIP_ALONG_PALM` | `GripAlongPalm` |
| kökenin avuç içine ötelemesi | 0,024 m | `GRIP_PALM_OFFSET` | `GripPalmOffset` |
| kabzanın avuçtaki çapraz açısı | 25° | `GRIP_DIAGONAL_DEG` | `GripDiagonalDegrees` |

Ayar notu (2026-11-30): ilk tanım 0,62 / 0,024 m / 12° idi; izin verilen aralıkta (köken ±1,5 cm, açı 0–25°) iki sayı değişti, 0,024 m değişmedi. El yakın çekimleri: `Docs/AssetStudio/onizleme/hamleler/tutus/`.

- **Oran 0,62 → 0,72** (bu iskelette +1,16 cm): 0,62'de kabza avucun bilek tarafında kalıyor, parmakların kök boğumu kabzaya değmeden en büyük açısına dayanıyordu. 0,72'de dört parmak kabzanın çevresinde kapanıyor.
- **Açı 12° → 25°**: 12°'de bıçak ile ön kol arasındaki nötr açı 82° idi (bıçak ön kola neredeyse dik); kol uzandığında bıçağı hedefe çevirmek için bilek sınırına dayanıyordu. 25°'de nötr açı 69,5°; bilek serçe tarafına 30–45° açılınca bıçak ile ön kol arasındaki açı 40–25°'ye iniyor ve savuruş bilekten gelebiliyor. Kabzanın bileğe uzaklığı 8,0 cm, ön kola 10,9 cm (bilek ve ön kolun içinden geçmiyor).

**Sol el soketi**: sağ soketin, dinlenme pozunda karakterin orta düzlemine (x = 0) göre aynalanmış hâli. Aynalamada köken ve iki yön (`z`, `x`) aynalanır, `y` yeniden hesaplanır.

Eski kural (2026-11-30 sabahı, kaldırıldı): soket `Hero_Sword` nesnesinin yerleşiminden türetiliyordu. O kılıç bilekten parmaklara uzanan eksene yerleştirilmişti; bıçak ön kolun uzantısı oluyor, topuz ön kolun içinde kalıyordu. `Hero_Sword` artık soket tanımına girmez; yalnız görüntüsü kapatılır.

Soket el kemiğine göre sabittir. Unity köprüsü iki soketin el kemiği yerel pozunu `Hero.fbx` varlığından düzenleme anında ölçer ve katalogda saklar. Silah prefab'ının kökü `Grip` noktasındadır; sokete birim dönüşümle takılır.

## 4. Hamle tarifi — `tb.move/1` ("önce bıçak")

Girdi: `Tools/AssetStudio/specs/moves/<klip>.json`. Üretici: `blender/anim_factory.py`.

Fikir: animatör gövdeyi değil **bıçağı** canlandırır. Tarif, silahın uzaydaki yolunu ve mekanik zamanlamayı verir; gövde (eller, kollar, omurga, kalça, ayaklar) bu yoldan çözülür. Böylece temas karesi ve yay açısı tanım gereği doğru çıkar; bireysel silah kimliği bıçak yolunun "el yazısı"dır.

Karakter uzayı (tarifte kullanılan): köken kalçanın yerdeki izdüşümü; eksenler `(sağ, ileri, yukarı)` metre. Yön açıları: `az` (azimut, derece; 0 = tam ileri, + = karakterin sağı), `el` (yükseliş; 0 = yatay, + = yukarı).

```json
{
  "schema": "tb.move/1",
  "clip": "Hero_Sword_RTL_fayhatti",
  "layer": "weapon",
  "weaponType": "Sword",
  "weaponId": "sword_fay_hatti",
  "motion": "SlashRightToLeft",
  "comboStep": 0,
  "grip": "oneHand",
  "timing": { "windup": 0.24, "active": 0.14, "recovery": 0.42, "fps": 30 },
  "mechanics": {
    "arcDegrees": 100, "reach": 1.95, "impactLead": 0.07,
    "cancel": { "windupCancelUntil01": 0.35, "recoveryToDash01": 0.45, "recoveryToDefense01": 0.55, "recoveryToAttack01": 0.60 },
    "attackStep": { "distance": 0.35, "duration": 0.12, "startAt01": 0.1 },
    "committed": false
  },
  "bladeKeys": [
    { "at": "start",       "grip": [0.22, 0.18, 1.02], "az": 25,  "el": 55, "ease": "hold" },
    { "at": "windup:0.75", "grip": [0.42, -0.05, 1.28], "az": 115, "el": 30 },
    { "at": "impact",      "grip": [0.10, 0.48, 1.15], "az": 0,   "el": 5 },
    { "at": "active:1.0",  "grip": [-0.22, 0.34, 1.05], "az": -55, "el": -5 },
    { "at": "recovery:0.4","grip": [-0.30, 0.20, 0.98], "az": -80, "el": -15 },
    { "at": "end",         "grip": [0.22, 0.18, 1.02], "az": 25,  "el": 55 }
  ],
  "offKeys": [],
  "body": [],
  "style": { "anticipation": 0.6, "snap": 0.85, "overshoot": 0.15, "settle": 0.5, "stop": "hard" }
}
```

- `clip`: Unity ad kuralına uyar ve dosya adıdır. Ortak katman `Hero_<Hareket>[N]`, tür katmanı `Hero_<Tür>_<Hareket>[N]`, bireysel katman `Hero_<Tür>_<Hareket>[N]_<animationKey>`. Hareket belirteçleri: RTL, LTR, Overhead, Rising, Thrust, Spin, Slam, Bash, Lunge.
- `layer`: `common`, `weaponType` ya da `weapon`.
- `timing`: saniye. Klip `windup + active + recovery` uzunluğundadır; **darbe anı tam `windup` saniyesindedir**.
- `at`: `start`, `end`, `impact` ya da `<evre>:<0–1>` (`windup`, `active`, `recovery`).
- `grip`: ana elin tutuş noktası (karakter uzayı). `az`/`el`: bıçağın yönü. `roll` verilmezse keskin kenar bıçağın açısal hız yönüne çevrilir (kesiş yönü kendiliğinden doğru olur).
- `offKeys`: çift silahta sol el silahının anahtarları (aynı biçim). İki elli tutuşta verilmez; sol el `GripOff` noktasına çözülür.
- `body`: isteğe bağlı elle düzeltme anahtarları (`hips`, `twist`, `lean`, `footL`, `footR`, `head`). Verilmezse gövde bıçaktan türetilir.
- `style`: zamanlama eğrisinin karakteri. `anticipation` kurulumun ne kadar geriye toplandığı, `snap` darbeye girişin sertliği, `overshoot` darbe sonrası taşma, `settle` duruşa dönüşün yumuşaklığı, `stop` (`hard`/`soft`) darbe sonrası bıçağın duruşu.
- `mechanics`: oyun verisinin kopyası. Köprü bunu `ComboStepData` ve denetim için kullanır; klip üretimi yalnız `arcDegrees` ve `reach` değerlerini doğrulama hedefi olarak kullanır.

Çıktı: `Assets/_Project/Art/Animations/Hero/`

- `<clip>.fbx`: yalnız armatür ve tek animasyon (30 fps, kök hareketi yok; kalça yer değiştirebilir, ayaklar yere kilitlidir). Parmaklar kabzayı kavrar.
- `<clip>.move.json` (`tb.move.manifest/1`): tarifin kopyası ve ölçümler:
  - `length`, `fps`, `frameCount`, `impactFrame`, `impactNormalized` (= `windup / length`)
  - `phases01`: `windupEnd`, `activeEnd`
  - `bladeTrack[]`: kare başına `base` ve `tip` (karakter uzayı)
  - `metrics`: `sweepDegreesInActive`, `azimuthAtImpact`, `tipSpeedPeakFrame`, `tipSpeedPeak`, `reachAtImpact`, `footSlideMax`, `gripErrorMax`, `offGripErrorMax`, `penetrationFrames`
- Çalışma alanına önizleme: kare şeridi ve yörünge görüntüsü.

Sözleşmeye ek, isteğe bağlı alanlar (hepsinin varsayılanı var; verilmezse davranış yukarıdaki tanımdır):

| Alan | Varsayılan | Anlam |
|---|---|---|
| `animationKey` | klip adının son parçası | bireysel katmanda `attackId` |
| `identity` | — | serbest metin: hamlenin hareket kimliği |
| `stance.footL`, `stance.footR` | sol ayak önde | `[sağ, ileri, açı°]` ayak yerleşimi |
| `bladeKeys[].ease` | — | `hold` (bu anahtarda dur), `pass` (durmadan geç) |
| `bladeKeys[].roll` | — | kenar açısı, derece; verilirse o karede kesin geçerlidir |
| `style.twist`, `lean`, `hips` | 1 | gövde burulması, yatışı ve kalça kaymasının çarpanı |
| `style.crouch` | 0,03 | sabit çömelme, metre |
| `style.bodyLead` | 0 | gövdenin bıçaktan kaç kare önde gittiği |
| `style.weight` | 1 | ağırlık aktarımı: kurulumda arka ayağa oturur, darbede ön ayağa yüklenir (0 = kapalı) |
| `style.balance` | 1 | boş elin silah elinin yer değiştirmesine karşı gitmesi (0 = kapalı) |
| `style.offhand` | `guard` | boş elin duruşu: `guard`, `back`, `low` |
| `style.stepVisual` | 0,6 | `attackStep.distance` değerinin klipte ne kadarının atıldığı |
| `style.lockFrames` | 2 | sert duruşta bıçağın kaç karede yerine geldiği |
| `style.wristCock`, `wristSnap`, `wristRest` | 18, 26, 6 | bilek programı, derece: kurulumda başparmak tarafına kurulma, darbede serçe tarafına açılma, duruşta açılma |
| `style.gripSlack` | 0,12 | tarifteki `grip` bir hedeftir; kol rahat etmiyorsa tutuş bu yarıçap (m) içinde kaydırılır, bıçağın yönü değişmez |
| `style.edge` | `auto` | önde giden kenar: `auto`, `x` (gerçek kenar; tek ağızlı silahta zorunlu), `-x` |
| `style.edgeLimit` | 80 | kenarın rahat tutuştan en çok kaç derece sapabileceği |
| `style.edgeFrom`, `style.edgeUntil` | kurulum anahtarı, etkin sonu | kesiş penceresinin başı ve sonu (`at` biçiminde); pencere dışında kenar rahat tutuşa döner |
| `style.recovery` | `fk` | `fk`: toparlanmada silah kolları poz-poz (eklem uzayında) ilk karenin pozuna döner, bıçak yolu izlenmez. `ik`: bıçak yolu sonuna kadar izlenir |
| `style.recoveryFrom` | etkin sonu (+ bekleme) | `fk` toparlanmanın başladığı an (`at` biçiminde) |
| `mechanics.windup`, `active`, `recovery`, `impactTime` | — | mekanik saatin türetilmiş değerleri (saniye). `impactTime` denetimde Unity hız çarpanı için kullanılır |
| `mechanics.playbackSpeed` | — | klip kurulumu / `impactTime`; oyunda klip bu oranda hızlanır (0,75–8) |
| `mechanics.source` | — | sayıların hangi oyun verisinden türetildiği (serbest metin) |
| `mechanics.attackStep.lateralDegrees` | 0 | adımın ileri eksenden sapması |

Manifestteki ek alanlar: `motionClass` (`horizontal` / `vertical` / `thrust` / `other`), `acceptance[]` (`name`, `ok`, `value`, `limit`, `note`, `level`: `error` / `warn` / `info`), `ok` (yalnız `error` düzeyi), `timingFrames`, `footStep`, `leadingEdge`, `socket` (`constants` ve iki el kemiği yerel matrisi), `fist` (parmak açıları), `recovery` (`mode`, `fromFrame`), `previewWeapon`, `exportCheck`, `warnings`. `metrics` içinde sözleşmedekilere ek: `motionClass`, `cockFrame`, `elevationAtCock`, `elevationAtActiveEnd`, `elevationSwing`, `elevationAtImpact`, `tipHeightAtImpact`, `gripAdvanceInActive`, `wristBendMax`, `wristBendMaxFrame`, `wristBendAtImpact`, `wristBendPerHand`, `forearmTwistMax`, `trueEdgeLeads`, `edgeAlignErrorAtImpact`, `reachMechanic`, `reachGap`, `reachMaxInActive`, `azimuthError`, `gripShiftMax`, `startEndPoseDiff`.

Kabul eşikleri (denetim bunları uygular):

- darbe karesinde azimut hedefin ±12° içinde
- **yatay hareketlerde** (RTL, LTR, Spin): etkin evrede yatay süpürme `arcDegrees`'in %70'inden fazla
- **dikey hareketlerde** (Overhead, Slam, Rising): `arcDegrees` yatay vuruş yayıdır ve bu hareketlere uygulanmaz. Bunun yerine: kurulum sonu ile etkin evre sonu arasında bıçağın yükseliş açısı en az 70° değişir ve darbe karesinde bıçak yataya ±20° içindedir (Overhead/Slam için uç hedef hizasına inmiştir; yere çarpış darbeden sonradır)
- **saplama hareketlerinde** (Thrust, Lunge): etkin evrede tutuş noktası ileri yönde en az 0,25 m ilerler; süpürme ölçütü uygulanmaz
- en yüksek uç hızı etkin evrede ya da hemen öncesinde (±2 kare)
- ayak kayması 1 cm altında; tutuş hatası 2 cm altında; silahın gövdeyi kestiği kare yok
- bilek bükülmesi 45° altında (bilgi: aşılırsa uyarı, 60° üstü başarısız)

Görsel erişim (darbe karesinde kalça izdüşümünden bıçak ucuna yatay uzaklık) raporlanır ve `mechanics.reach` ile karşılaştırılır; fark bilgidir, başarısızlık değildir (bkz. Art Bible 4.1: mekanik erişim yetkilidir).

## 5. Unity köprüsü

Köprü (`Editor/AssetStudio/AssetStudioBridge.cs`) iki biçimde çalışır: menüden (onay isteyerek) ve `-batchmode -executeMethod AssetStudioBridge.ImportAllBatch` ile (onaysız, sahne kaydetmeden).

Yaptıkları:

1. `Art/Generated/Weapons/**/<id>.weapon.json` → parça başına malzemeler (`TempoBlade/AstralWeapon` shader'ı), `WPN_<id>_<rol>.prefab` (kök `Grip` noktasında, `z` bıçak, `x` kenar; kökte `WeaponVisual` bileşeni), katalog kaydı.
2. `Art/Animations/Hero/*.move.json` → klibin `CombatAnimationSetSO` kaydı (`motion`, `attackId = animationKey`, `comboStep`, `impactNormalized`) ve kütüphane bağlaması. Mevcut menünün ad kuralıyla uyumludur; menü yeniden çalıştırılırsa aynı klibin değerleri korunur.
3. Kahraman soketlerinin ölçümü (bölüm 3) ve katalogda saklanması.
4. İsteğe bağlı: tarifte `combat` bloğu varsa `ScriptableObjects/Weapons/Generated/` altında `WeaponSO` üretir. **`WeaponDatabase`'e kaydetmez**; oyuna içerik eklemek kullanıcının kararıdır.
5. `ValidateAllBatch`: içe aktarma denetimi raporu (`Docs/AssetStudio/raporlar/unity-import.json`).

Katalogda iki güvenlik alanı vardır. `applyTypeDefaults` (varsayılan kapalı): kapalıyken yeni görseli yalnız adı birebir eşleşen üretilmiş silahlar (`Weapon_Gen_*`) alır, oyundaki mevcut silahlar eski kılıcı göstermeye devam eder; yalnız kullanıcı açar (`TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula`). `studioClips`: köprünün kaydettiği hamle klipleri; eski kılıç görünürken bu klipler oynatılmaz, çünkü soket tutuşuna göre çözülmüşlerdir. Ayrıntı: `UNITY_KOPRUSU.md`.

Çalışma anı (`Scripts/VFX/Visual3D/Weapons/`): `WeaponVisualCatalogSO`, `WeaponVisual`, `HeroWeaponSocket` (soketleri kurar, mevcut silaha göre prefab takar, eski `Hero_Sword` görüntüsünü kapatır; katalogda karşılığı yoksa eski kılıç görünür), `WeaponFractureDriver` (Tempo kademesi ve dövüş olaylarından `_Fracture` sürer). Oynanış koduna dokunmaz; yalnız olaylara abone olur.

Korunan dosyalar (araçlar ve ajanlar değiştirmez): `Assets/_Project/Prefabs/Player.prefab`, `Assets/_Project/Scenes/*.unity`, `Assets/TextMesh Pro/**`, `Assets/_Project/Prefabs/Enemies/Enemy_Berserker.prefab`, `Enemy_Colossus.prefab` ve bunların `ScriptableObjects` karşılıkları, `Packages/manifest.json`, `ProjectSettings/**`.

## 6. Denetim raporu — `tb.inspect/1`

`inspector.py` ve orkestratör her varlık için `{ "id", "kind", "checks": [{ "name", "ok", "value", "limit", "note" }], "ok" }` üretir. Bir denetim başarısızsa orkestratör tarifi düzeltip yeniden dener; en çok 3 deneme. Üç denemede geçmeyen iş "insan kararı gerekli" olarak işaretlenir, gizlenmez.

## 7. Bütçe defteri — `tb.ledger/1`

Ücretli her çağrı (yalnız OpenAI görsel üretimi) çağrıdan **önce** deftere en kötü durum tahminiyle yazılır, çağrıdan sonra gerçek kullanım ile güncellenir. Defter: `Docs/ArtBible/AstralFracture/referanslar/ledger.json`. Tavan 7,50 USD; `harcanan + tahmin > tavan` ise çağrı yapılmaz. Başarısız çağrılar tahmini tutarıyla deftere düşer.
