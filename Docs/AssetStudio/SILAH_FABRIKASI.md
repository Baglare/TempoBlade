# Silah Fabrikası V2

Tarif (`tb.weapon/2`) + aile grameri (`tb.weapon.family/1`) → FBX, dört PBR dokusu, manifest, `.blend` ve önizleme tabakaları. Sözleşmenin kaynağı `SOZLESMELER.md` bölüm 2 ile `V2_SOZLESMESI.md` bölüm 2–4'tür. Bu belge üretimin nasıl yapıldığını anlatır. Ölçülen değerler (üçgen, erişim, siluet örtüşmesi, kontrast) belgeye kopyalanmaz. Her silahın manifestinde ve `onizleme/silahlar/<id>/<id>.inspect.json` raporunda durur.

## 1. Dosyalar

| Dosya | İş |
|---|---|
| `blender/weapon_run.py` | Toplu koşucu (Blender dışında): üretim → karşılaştırmalı denetim → taşıma |
| `blender/weapon_factory.py` | Tarif ve aileyi birleştirir, pişirir, FBX/manifest/`.blend` yazar |
| `blender/weapon_geo.py` | Geometri çekirdeği: `relief` (CDT kabartma), `sweep`, `lathe`, `crystal`, `stack` |
| `blender/weapon_parts.py` | Bıçak, kırılma, katman, pencere, ışık teli, kazıma, motif işlemleri, kabza |
| `blender/weapon_surface.py` | Atlas paketleme, Cycles ile doku pişirme, PNG yazımı |
| `blender/weapon_preview.py` | Önizleme, referans kıyası, oyun ölçeği tabakaları |
| `blender/weapon_silhouette.py` | Referans görselden siluet çıkarır (numpy + Pillow, Blender dışında) |
| `blender/inspector.py` | Denetim (`tb.inspect/1`) |
| `specs/weapons/*.json` | Oyuna giden silah tarifleri |
| `specs/weapons/preview/*.json` | Yalnız önizleme tarifleri (`"previewOnly": true`) |
| `specs/weapons/families/*.json` | Aileler. `_base.json` ortak yüzeylerdir, tek başına kullanılmaz |
| `specs/weapons/silhouettes/*` | `<ad>.ref.json` (kırpma tarifi) → `<ad>.json` (çıkarılan profil) |

## 2. Çalıştırma

```
cd D:/TempoBladeStudio/wt/TempoBlade/Tools/AssetStudio
py -3 -B blender/weapon_run.py sword_fay_hatti --fast         # 512 px, hızlı biçim denemesi; taşınmaz
py -3 -B blender/weapon_run.py sword_fay_hatti --stage-only   # tam kalite, yalnız work/weapon/stage
py -3 -B blender/weapon_run.py sword_fay_hatti sword_kirik_akor   # üret, denetle, taşı
py -3 -B blender/weapon_run.py sword_fay_hatti --skip-build   # sahnelemedekini yeniden denetle ve taşı
```

Blender koşuları kendiliğinden `slot.py` sırasına girer; komutu ayrıca `slot.py` ile sarma. Aynı türden silahları **aynı koşuda** ver: siluet karşılaştırması hepsinin yeni sürümü üzerinden yapılır.

**Çıktı klasörü `Assets/_Project/Art/Generated/WeaponsV2/<id>/`dir** (`V2_SOZLESMESI.md` bölüm 4b). `Art/Generated/Weapons/**` V1'dir ve oyunun geri kalanı onu kullanır. `weapon_run.py` oraya yazmayı kodda reddeder. Manifestteki `assetFolder` Unity klasörünü, `blend` animasyonun okuduğu dosyayı gösterir (`D:/TempoBladeStudio/work/weapons/<id>/<id>.blend`). V1 `.blend` kopyaları `D:/TempoBladeStudio/work/weapons_v1/<id>/<id>.blend` altındadır; V1 klibi çözmek için `--weapons-dir` ile bu klasör verilir.

`previewOnly` silahlar `D:/TempoBladeStudio/work/weapon/preview/<id>/` altına gider, `Assets`'e yazılmaz. `--fast` çıktısı manifestte işaretlenir ve `--skip-build` ile de taşınamaz. Koşucu dosya silmez ve `.meta` dosyalarına dokunmaz.

**`studio.py` henüz V2 değildir.** `studio.py weapon build` `tb.weapon/2` tarifini doğrulamada reddeder ve taşırken dokuları kopyalamaz. Bu iki yer `studio.py` sahibinindir. `weapon_factory.py` ve `inspector.py`'nin eski argümanları geçerlidir. `weapon_factory.py` `tb.weapon/1` tarifini de okumak üzere yazıldı (balçak ve topuz adları ailenin motiflerine eşlenir), ama bu yol V2'de sınanmadı.

## 3. Ajan akışı: doğal dilden ya da görselden silaha

1. **Fikri tek cümleye indir.** "Bu silahı renksiz ve 90 piksel boyunda nasıl tanırım?" sorusunun yanıtı tarifin `craft.silhouette` alanıdır. Yanıt yoksa modellemeye başlama.
2. **Aileyi seç.** `families/*.json` içindeki `grammar` alanını oku; özellikle `avoid`. Fikir hiçbir aileye uymuyorsa yeni aile ekle (bölüm 6).
3. **Referans varsa siluetini çıkar** (bölüm 4). Yoksa `width`, `backWidth` ve `spine` anahtarlarıyla çiz.
4. **Aynı türden en yakın tarifi kopyala.** Ölçüleri koru: uzunluk, `grip.length/radius/anchor/offHand`. Animasyonlar bunlara göre çözülür. `id` ve `animationKey` sonradan değişmez.
5. **`--fast` ile üret, görselleri aç.** Sırayla `kiyas`, `detay`, `tabaka`, `oyun`. Kusuru tarife ya da aileye işle; çıktıyı elle düzeltme.
6. **Tam kalitede üret, denetim raporunu oku.** `error` taşımayı durdurur, `warn` sanat kararıdır ve raporda açıkça belirtilir. En az üç tur yap.

## 4. Referanstan siluet (`silhouetteRef`)

```json
{"schema": "tb.silhouette.ref/1", "image": "Docs/.../sl-01-kilic.png",
 "crop": [160, 4, 372, 700], "axisX": 265, "tipY": 15, "baseY": 642,
 "envelope": 0.93, "threshold": 14, "close": 2, "simplify": 0.0025}
```

```
py -3 -B blender/weapon_silhouette.py specs/weapons/silhouettes/<ad>.ref.json --debug D:/TempoBladeStudio/work/weapon/siluet
```

`crop` tek bir görünümü içerir. `axisX`, `tipY` ve `baseY` tam görselin pikselidir. Hata ayıklama görüntüsünü **mutlaka aç**: yeşil ve sarı çizgi silahın kenarında olmalıdır.

| Belirti | Çözüm |
|---|---|
| Koyu kenar maskeden kaçıyor | `threshold` düşür, `close` artır |
| Yandaki serbest parça bıçağa yapışıyor | `close` düşür |
| Fay boşluğunda bıçak daralıyor | `envelope` 0,9–0,95 |
| Dip satırı balçağı alıyor | `baseY` yukarı al; altın balçakta `excludeGold` açık kalsın |

Tarifte: `"silhouetteRef": {"file": "sl01_kilic", "widthScale": 1.32}`. İsteğe bağlı alanlar:

- `span [t0, t1]`: profil boyun yalnız bu bölümünü kaplar; üstü asılı parçalardır.
- `flipX`: keskin ağız +X'te kalmalıdır.
- `tipX`: ucun ekseni (m).
- `leftUntil` / `rightUntil`: üst köşesi kopmuş levha.

`width` yine yazılır (yedek ve v1 doğrulaması için). Siluet yalnız **yan profildir**: kesit, kalınlık, balçak, iç çizgi ve asılı parçalar otomatik çıkmaz, tarifte kurulur. Çıkarım yalnız `.ref.json` ile verilen görünüm için geçerlidir. Sonuç JSON'u kaynağın SHA-256 özetini taşır.

## 5. Tarif alanları (v1'e ek)

| Alan | Anlam |
|---|---|
| `family` | aile kimliği (`families/<ad>.json`) |
| `previewOnly` | `Assets`'e taşınmaz |
| `craft` | `silhouette`, `workmanship`, `material`: nadirliğin neyle taşındığı |
| `reference` | `{image, crop}`: `kiyas` tabakasının sol karosu |
| `vfxProfile`, `trail` | silaha özgü değer; yoksa ailenin değeri |
| `combat` | `{attackOffset, range, source}`: **yalnız ölçüm**. Manifeste `mechanicalReach` adıyla yazılır, çünkü köprü kökteki `combat` anahtarını okur. WeaponSO yetkilidir |
| `surfaces` | bu silah için yüzey değişikliği |
| `textureSize` | varsayılan 1024 |
| `blade.base` | balçağa giren omuz: `{z, half, neck, shoulder, flare}` (m) |
| `blade.tip` | `[x, z]` m: görsel uç asılı bir parçadaysa `BladeTip` buraya konur |
| `blade.facet` | `{amount, count, stretch, ring}`: yontma fasetler. `"mode": "kite"` + `tilt`, `inner`, `outer`: fay yönüne eğik, uzun ve kasıtlı yarılma düzlemleri (astral ve kadim ailelerinin varsayılanı) |
| `blade.backWallMat` | sırt duvarının malzemesi; `"core"` ışıyan kopma yüzü verir |
| `mate` | çift silahta kenetlenen sırtların ortak derinliği. Yalnız kayıttır; sağlayan `backWidth` anahtarlarıdır (aynı z'de iki genişliğin toplamı sabit) |
| `blade.featuresAdd[]` | ailenin özelliklerine eklenenler (aşağıda) |
| `fracture.paths[]` | çizilmiş çatlak: `[[u, t, boşluk], ...]`; yan sınırda bitmezse parça koparmaz |
| `fracture.rest[]` | parça başına dinlenme kayması `[dx, dz, derece]` (alttan üste, ilk parça hariç) |
| `fracture.loose[]` | asılı plaka: `outline`, `thickness`, `bevel`, `mat`, `drift` |
| `guard`, `pommel` | `{motif, scale, at, ops[]}` |
| `ornaments[]` | motif adı ya da `{motif, at, scale, ops[]}` |
| `grip.wrapStyle` | `spiral`, `cross`, `cord`, `scales`, `plain`; `turns`, `cover`, `rings`, `vineTurns` |

Nokta uzayı: `u` eksen 0, kenar +1, sırt −1; `t` dip 0, uç 1. `"space": "m"` verilirse noktalar doğrudan `(x, z)` metredir. Referans pikselinden hesaplanan çatlaklar için uygundur.

`features` türleri:

| `kind` | İş |
|---|---|
| `groove` | oluk; `mat: "core"` verilirse ışık damarı. `path` noktasının üçüncü sayısı genişlik çarpanı |
| `window` | delik: `shape` (`lens`, `slot`, `gothic`, `rhombus`, ...), `n`, `grow` ya da serbest `outline` |
| `teeth` | kenar ya da sırtta dişler; `hook` kanca yapar |
| `layer` | gövdenin üstünde ikinci plaka; altındaki parçayla birlikte kopar |
| `strings` | pencerede gerili ışık telleri; `broken` kopuk tellerin sırası |
| `engrave` | dokuya kazıma: `border`, `glyphs`, `scroll`, `chevron`, `constellation`, `circuit`, `ribs`, `ripples`; `glow` ışıtır |

### Mühürlü silah

`"fracture": {"pattern": "none"}` ve `"coreBlade": {"enabled": false}`. Manifestte `sealed: true` olur, kabuk parçalanmaz ve öteleme sıfırdır. Nadirlik bu durumda işçilik, silüet, malzeme, iz ve VFX ile taşınır. Örnek: `preview/sword_son_muhur.json`.

## 6. Yeni aile eklemek (kod değişmeden)

1. `families/<ad>.json` oluştur, `"extends": "_base"` yaz. Derin birleştirme yapılır; listeler tamamen değişir.
2. `grammar`'ı doldur: `form`, `section`, `guard`, `pommel`, `ornament`, `avoid`. Başka bir aileyle aynı cümleyi kuruyorsan aile değil renk çeşididir.
3. `surfaces` içinde en az değişen yuvaları tanımla: `obsidian` (kabuk; metal ya da taş da olabilir), `metal`, `trim`, `wrap`, `wrapOver`, `core`, `crystal`. Yeni yüzey adı serbesttir; bir işlemde `"surface": "<ad>"` ile seçilir.
4. `blade` varsayılanları, isteğe bağlı `sections` (`{"edge": [[q, oran], ...], "back": [...], "ridge": true}`), `fracture` ve `grip` ekle.
5. `guards`, `pommels` ve `ornaments` tablolarına motif ekle; `defaults` ile varsayılanı seç.
6. `core`, `coreBehavior`, `vfxProfile` ve `trail` değerlerini ver.

Motif işlemleri: `limb` (pençe, kanat, boynuz), `plate` (delikli, sırtlı levha), `stack` (kat kat pah), `gem` (yuvalı taş), `arc` (halka, kırık hale), `lathe`, `crystal`, `scroll` (filigran), `chain`, `tassel`, `ribbon`, `cage`. Ortak alanlar: `at`, `rot`, `rotZ`, `scale`, `mirror: "x"`, `faces: "both"`, `repeat {n, step, rot, rotZ, scale}`, `drift`, `surface`, `texel`, `minRarity`, `maxRarity`. Ölçü metredir. Balçağın kökeni bıçak dibi, topuzunki kabza ucudur.

Kesitler: `diamond`, `hex`, `bevelbox`, `box`, `edge`, `talon`, `half`, `tri`, `round5/6/8/12`. Tamamen yeni bir **biçim işlemi** (örneğin örgü) ya da **yüzey deseni** kod ister; aile verisi yalnız var olanları birleştirir.

Yüzey parametrelerinin tamamı ve varsayılanları `weapon_surface.py` içindeki `DEFAULTS` tablosundadır. Cam kabukta `glassVein` (seyrek kıl damar) ve `bandSmooth` (pahın ek parlaklığı) kullanılır. `pattern` değerleri: `ripples`, `hammered`, `brushed`, `satin`, `damascus`, `leather`, `weave`, `stone`, `bone`, `scales`, `circuit`, `crystal`, `none`.

## 7. Dokular ve shader sözleşmesi

- Silah başına tek atlas: `T_<id>_BaseColor` (sRGB), `T_<id>_Normal` (OpenGL +Y, doğrusal), `T_<id>_MRA` (doğrusal: R metalik, G AO, B kırık/detay maskesi, A pürüzsüzlük), `T_<id>_Emission` (sRGB). Altı malzeme yuvası aynı atlası okur; çift silahta iki parça da.
- **Sarma modu Repeat olmalıdır.** Aynalı yüzler aynı adayı paylaşır ve UV'leri tam birim kaydırılır. Clamp ile aynalı yüzler bozulur.
- **Tanjant gerekir** (MikkTSpace). Köprü şu anda `importTangents = None` yazar; normal haritası bağlanınca bu değişmelidir.
- **Emission dokusu rengi taşır** ve 0–1 aralığındadır; `emissionStrength` ile çarpılır. Doku bağlıyken malzemenin taban, metalik, pürüzsüzlük ve öz rengi çarpanları nötr olmalıdır, yoksa renk iki kez uygulanır. Kabuktaki kenar çizgisi ve ışık taşması da bu dokudadır. Köşe rengi R maskesi yalnız öz ve kristalde 1 olduğundan **emission dokusu R ile çarpılmamalıdır**.
- Köşe verisi v1 ile aynıdır: UV1, UV2 ve köşe rengi. UV0 artık gerçek atlastır.
- Normal ayrıntısı ayrı bir yüksek poligon modelden değil, Cycles Bevel düğümü ile yordamsal kabartmadan pişer.
- **İnce yüzeylerde (`wrap`, `wrapOver`, `cloth`) `bevelRadius` 0'dır.** Bevel ışını ince şeridin kendi arka yüzüne çarpıp normali ters çevirir. Kontrollü denemede (Fay Hattı, 1024 px) Z < 0 oranı Bevel açıkken binde 1,93, kapalıyken 0 çıktı. Parçalar birbirinden ayrılınca oran değişmedi (binde 1,97), yani sebep parça kesişimi değildir. Kalan kusurlu texeller dosyada kırpılır, kırpmadan önceki oran manifestte `textures.normalBackfacingPerMille` olarak durur.
- Aynı denemede yeşil kanal (kubbe testi: üst kenar +, alt kenar −, yani OpenGL +Y) ve tanjant yönü (UV yönüyle uyumsuz 0 yüz) doğrulandı.
- **Ağ üretimde üçgenlenir.** Pişirme ağı ve oyun ağı aynı kuralla bölünür, çünkü Unity bir dörtgeni başka köşegenden bölerse normal haritası pişirildiği yüzeyle örtüşmez.

## 8. Denetim

V1 denetimleri korunur. Üçgen sınırı 8.000'e çıktı. V2 ekleri:

| Denetim | Düzey | Anlam |
|---|---|---|
| `doku.var`, `doku.boyut` | error | dört doku manifestin yanında ve doğru boyutta |
| `doku.yuvaTutarliligi` | error | sargı, metal ve süs ışımaz; öz ve kristal ışır. Kaymış malzeme indeksini yakalar |
| `ag.tersAda` | error | içi dışına dönmüş ada (Cull Back'te görünmez olur) |
| `doku.tanjantYonu`, `ag.ucgenlenmis` | error | bitangent işareti UV yönüyle aynı; bütün yüzler üçgen |
| `doku.normalYonu` | warn | **ham** pişirmede Z < 0 texel oranı (manifestten; sınır binde 0,5) |
| `ag.yuzYonu`, `ag.acikKenar` | warn | birbirine ters bakan komşu yüzler; ağdaki delik |
| `doku.texelYogunlugu` | warn | alan ağırlıklı medyan, px/m |
| `siluet.ikiEl` | warn | çift silahta sağ ve sol bıçağın oyun ölçeğinde IoU'su (aynasız, sınır 0,75) |
| `siluet.oyunOlcegi[...]` | warn | 80 px/m, 35°, renksiz, Grip'e hizalı ve boya göre normalize edilmemiş IoU (dik ve yatay poz) |
| `kamera.yatayGenislik` | warn | yatay savuruşta bıçağın medyan piksel genişliği |
| `kontrast.*` | warn | dokudan **tahmini** silah/zemin ve kabuk/zemin oranı; Unity ölçümü değildir |
| `erisim.gorselMekanik` | warn | mekanik erişim − (Grip→BladeTip) = darbede Grip'in kalçadan önde olması gereken mesafe |
| `erisim.kaynakUyumu` | warn | tarifteki `combat` ile WeaponSO dosyası aynı mı |

`erisim.*` hiçbir mekanik değeri değiştirmez.

## 9. Sınırlar

- Bütün önizlemeler Blender EEVEE görüntüsüdür. Bloom, oyunun shader'ı ve gerçek sahne ışığı yoktur. Oyun ölçeği tabakası ortografiktir; FOV 24 perspektifinin yaklaşığıdır.
- Bıçak tek bir (x, z) düzleminde kurulur. Tırpan başı, çekiç kütlesi ve mızrak gövdesi için hazır bir yol yoktur; `plate`, `limb` ve `lathe` ile kurulabilir ama denenmemiştir.
- Siluet yalnız yan profili verir; iç çizgi ve kırık düzeni tarifte elle kurulur.
- Faset dağılımı tohumludur ama sanatçı eliyle yerleştirilmiş değildir. Yakın çekimde bazı üçgenler keyfî görünebilir.
- Asılı parçalar ve kırık boşlukları yakın çekim ve Tempo geçişleri içindir. 80 px/m'de yalnız kaba kütle, öz çizgisi ve açık renkli pah bandı okunur.
- Püskül, şerit ve zincir serttir; kumaş kemiği yoktur.
- Çıktı aynı Blender sürümü ve aynı girdiyle tekrarlanabilir olacak biçimde tohumlanır; bayt düzeyinde eşitlik denetlenmedi.
