# Çevre Fabrikası (Environment Factory)

Durum: 2026-11-30. Sözleşme: `V2_SOZLESMESI.md`. Bu belge, doğal dille bir oda isteğinin nasıl dokulu, modüler ve yerleşimi hazır bir odaya dönüştüğünü anlatır. Bütün dokular ve geometri bu depodaki betiklerle üretilir; dış doku, dış model ya da ücretli servis kullanılmaz.

## 1. Parçalar

| Dosya (`Tools/AssetStudio/blender/`) | Görev | Çalıştığı yer |
|---|---|---|
| `env_factory.py` | tek giriş noktası; Blender adımlarını `slot.py` ile sıraya koyar | sistem Python'u |
| `env_common.py` | yollar, trim sheet satırları, yaprak atlası kareleri, **malzeme tablosu** | ikisi de |
| `env_textures.py` | doku üretici (numpy, scipy, Pillow) ve oda makro haritası | sistem Python'u |
| `env_geo.py` | ağ kurucu: pahlı kutu, tornalama, profil süpürme, dışbükey taş, kristal, kart | Blender |
| `env_kit.py` | modüller, FBX, manifest; odaya özgü zemin, kakma ve çatlak ağları | Blender |
| `env_layout.py` | niyet → yerleşim (kurallar ve tohum) | sistem Python'u |
| `env_channels.py` | Tempo Kanalları: kakma çizgi grafiği, en kısa yol mesafesi (ağ ve harita aynı veriyi kullanır) | ikisi de |
| `env_slabs.py` | zemin levhaları, kopan köşeler, yassı zemin ayrıntısı | ikisi de |
| `env_channel_check.py` | FBX ile kanal haritasının hizasını bağımsız ölçer, üst görünüm kanıtı üretir | sistem Python'u |
| `env_repro.py` | FBX içerik özeti (tekrarlanabilirlik) ve zemin teması denetimi; kite yazmaz | sistem Python'u / Blender |
| `env_preview.py` | modül tablosu ve oda render'ı (EEVEE) | Blender |

Veri:

- Niyet: `Tools/AssetStudio/specs/environments/<sahne>.json` (`tb.env.intent/1`)
- Çıktı: `Assets/_Project/Art/Generated/Environment/astral_gothic/`
  - `astral_gothic.env.json` (`tb.env.manifest/1`), `<sahne>.layout.json` (`tb.layout/1`)
  - `Models/*.fbx`, `Textures/T_Env*_*.png`, `Textures/T_<sahne>_FloorMacro.png`
- Önizleme: PNG'ler çalışma klasöründe (`work/environment/prev/`), belgeye giren JPEG kopyalar `Docs/AssetStudio/onizleme/cevre/blender_*.jpg`. **Bunlar Unity çıktısı değildir.**
- Ara dosyalar: `D:/TempoBladeStudio/work/environment/` (`.blend`, EXR, yalnız önizleme odaları)

## 2. Komutlar

Depo kökünde:

```bash
F=Tools/AssetStudio/blender/env_factory.py
S=Tools/AssetStudio/specs/environments/astral_slice.json
py -3 -B $F all $S                              # doku + kit + oda + 24 görüş + karşılaştırma + denetim
py -3 -B $F textures floor trim                 # yalnız seçilen dokular
py -3 -B $F kit                                 # modüller, FBX, manifest
py -3 -B $F kit BackArcade_A,Fore_L_Bough       # yalnız bu FBX'ler yazılır; öbürleri Unity'de boşuna yeniden alınmaz
py -3 -B $F room $S Inlay                       # yalnız Inlay FBX'i yazılır; öbür parçaların dosyası ve kaydı kalır
py -3 -B $F room $S                             # yerleşim, makro harita, zemin/kakma/çatlak
py -3 -B $F preview $S revak_40,kule_35 1920    # seçili görüşler
py -3 -B $F preview $S merkez_35_T3             # T3 hâli (kakma ve çatlak ışıması; taşların hareketi yok)
py -3 -B $F gallery                             # modül tablosu
py -3 -B $F compare $S                          # 05 ile yan yana, etiketli
py -3 -B $F check $S                            # sözleşme denetimi
```

**Toplu sürüm.** Kit başka ajanlar kullanırken değişecekse üretim önce bir hazırlık kopyasında yapılır:

```bash
export TB_ENV_KIT_DIR=D:/TempoBladeStudio/work/environment/stage   # canlı kitin kopyası
py -3 -B $F kit <yeni modüller>; py -3 -B $F room $S; py -3 -B $F check $S
py -3 -B Tools/AssetStudio/blender/env_channel_check.py $TB_ENV_KIT_DIR/astral_slice.layout.json
py -3 -B $F release    # yalnız değişen dosyalar; JSON'lar en son; her dosya tek adımda yerine geçer
```

`release` tek tek dosyaları güvenle değiştirir, ama dosya kümesinin tamamı tek işlem değildir: o sırada Unity içe aktarması çalışmamalıdır.

`room`, kitin `.blend` dosyasına dokunmaz. `preview`, önce `kit` ve `room` çalışmış olmasını ister. Adımlar sırayla çalıştırılır; doku üretimi sürerken önizleme başlatılırsa eksik doku hatası verir.

## 3. İstekten üretime: ajan akışı

1. **İsteği çöz.** Cümleden şunları çıkar: taraf (insan = bütün, iblis = kırık), boyut, kenarların ne olduğu, en çok bir ya da iki odak, ruh hâli. Örnek: "İnsan tarafında küçük, bütün bir avlu; arkada revak, yanlarda heykel" → `fracture: 0`, `arena 24×13`, `edges.back = arcade`, yan kenarlarda `Statue_Winged` direği. Sonuç `sealed_court.json`.
2. **Niyet dosyasını yaz.** Var olan bir niyeti kopyala; `scene`, `seed`, `intent`, `arena`, `fracture`, `edges`, `landmarks`, `floor` alanlarını değiştir. Deneme için `publish: false` yaz: çıktı depoya değil çalışma klasörüne gider.
3. `room` ve `preview` çalıştır, **görüntüleri aç ve bak**. Merkez ve revak görüşleri dört açıdan, `dip_*` görüşleri (oyuncu ön kenarda, uçurumun altı kadrajda) 30–45° arasında incelenir.
4. Kusuru doğru katmanda düzelt:
   - kompozisyon → niyet dosyası,
   - tekrarlanan yerleşim hatası → `env_layout.py` kuralı,
   - biçim → `env_kit.py` modülü,
   - yüzey → `env_textures.py`.
   Üretilmiş FBX, PNG ya da layout elle düzeltilmez.
5. Uyarıları oku (`modül uzatması`, `ışık bütçe dışı`). Uzatma uyarısında kenar parçalarının `part` oranları değiştirilir.
   `check` ayrıca ön taraftaki kristal, dal ve uçurumun en alçak açıda (30°) yürünebilir alanı örtüp örtmediğini sınır kutusuyla denetler; ağaç ve asılı taşlar bu denetime girmez.
6. `check` temizse `publish: true` yap, `room` adımını yinele ve entegrasyona bırak.

Yeni modül: `env_kit.py` içinde `@module("Ad", tohum, [etiketler], "köken")` ile bir işlev yazılır. Kenarlar pahlı olur, oyma trim sheet satırından gelir (`row="quatre"` gibi) ve **bütçe modül başına 6.000 üçgendir**. Var olan modüllerin tohumu değiştirilmez.

## 4. Niyet alanları (`tb.env.intent/1`)

| Alan | Anlamı |
|---|---|
| `scene`, `kit`, `seed`, `publish` | ad, kit, tohum; `publish` true ise kit klasörüne yazar |
| `arena {width, height}` | oyun birimi; derinlik `height / sin 35°` |
| `apron` | oynanış sınırından zemin kenarına pay (m) |
| `fracture` | 0–1; kırık korkuluk modülü olasılığı. Kenar parçasında ayrıca verilebilir |
| `cornerCuts[] {corner, x, z}` | köşeyi çapraz keser. **Oynanabilir alanı da daraltır**; layout'ta `blockers` olur. Kesik dışbükey alan bırakır (cep oluşmaz). Doğum noktalarına uzaklık önce hesaplanır: `AstralSliceBuilder` 1,2 birimin altını hata sayar. Dilimde NW 11×11 ve SE 6×6 var |
| `edges.<front/right/back/left/ne/nw>[]` | o kenarın parçaları: `style` (`arcade`, `balustrade`, `parapet`, `low`), `part` (oran), `posts`, `bays`, `piers`, `banners` (ayak sıraları), `lanterns`, `leaves`, `crystals`, `rubble`. `low` kenarda `broken` kırık modül listesidir: **ön kenarda (kamera tarafı) yalnız `Parapet_Broken`** (`Balustrade_Broken` 1,40 m, 1,1 m sınırını aşar). `arcade` kenarda `doors` kapı olan göz sıralarıdır: o gözde korkuluk olmaz, `arena.doors`'a yazılır |
| `landmarks[]` | `kind`: `spire`, `statue`, `tree`, `crystals`, `column`, `prop`, `light`, `rift`, `burst`. `prop` ve `column` `blocker` alabilir: `{"circle": r}` ya da `{"box": [en, derinlik]}` (modülün yaw'ıyla döner); `contact` ve `noInlay` yarıçapı da verilebilir |
| `interactables[]` | Paket 5, oynanışta vurulan nesneler: `hangSlab` (zemindeki `Anchor_Nail` + üstünde asılı `FrozenSlab_C`; `height`, `radius` düşüş alanı) ve `crystalCover` (kırılır kristal siper; `radius` engel, `hits`, `burst`). Davranışı Unity'de `AstralArenaProps` verir |
| `start` | oyuncunun odaya girdiği nokta (sahne x, z); yoksa ön kenardan 4 m içeride |
| `void` | asılı taş sayısı, uzak siluetler (`far`), sis kartları (`mist`), ışık huzmeleri (`shafts`) |
| `floor` | `slabSize`, `joint`, `jointAxes` (derz yönleri, derece), `puddles`, `inlay` (`ring`, `line`, `star`), `cracks` |
| `mood` | `moon`, `fill`, `back` (yönlü ışıklar) ve `atmosphere` (ortam, yansıma, mesafe/yükseklik sisi, gök düzlemi, bloom) |

**Işık bütçesi.** Üretici bütün ışıkları aday toplar, öncelik sırasına göre en çok 10 nokta/spot yazar. Bütçe dışında kalan ışık `warnings` alanına yazılır, emisyonu ve parçacığı durur. **Bu uyarı bırakılmaz:** fener ve camgöbeği vurgu en düşük öncelikte kaldığı için önce onlar düşer. Dilimde tam 10 aday vardır. Yönlü ışıklar (ay + iki gölgesiz) bu sayıya girmez. Renk: mor baskın, camgöbeği tek vurgu, kehribar yalnız fener.

## 5. Uzay, köken ve FBX

- Layout sahne uzayındadır: köken arena merkezi, x sağ, y yukarı, z uzağa. `rot` Unity Euler (derece, Unity sırası), `scale` yereldir.
- **FBX'ler Unity'de kimlik dönüşle doğrudan sahne uzayına oturacak biçimde yazılır.** Blender aktarımı `(x, y, z) → (x, z, −y)`, Unity içe aktarımı x'i aynaladığı için ağa 180° Z dönüşü işlenir. Üretilen FBX dosyaları ayrıştırılarak denetlendi: düğüm dönüşü 0, ölçek 1, `UnitScaleFactor` 100; x aynalanınca `Foliage_Bough` (+x, −z), `Lantern_Post` (−z) ve `Buttress_Flying` (+z) beklenen yöne bakıyor. Slice ajanı Unity'de odada kullanılan 48 modülün sınır kutusunu 5 cm içinde manifestle aynı ölçtü (2026-12-01). Simetrik kutular ters dönmeyi göstermez; Unity'de ayrı yön denetimi yapılmadı. `AstralEnvBridge` her modülün sınır kutusunu manifestle karşılaştırır; eksen hatası orada hata olarak çıkar.
- Modülün ön yüzü −z'ye bakar. Köken, manifestteki `origin` alanında yazar. Varsayılan taban ortasıdır. İstisnalar: sancak ve asılı fener üstten asılır, asılı taşların kökeni üst yüzdür, hale ve `FarRing` merkezindendir, `FarBridge` ilk ayaktandır, uçurum üst kenardandır.
- `boundsMin`/`boundsMax` manifestte sahne eksenleriyle verilir; içe aktarım bunlarla denetlenebilir.
- Normaller özeldir (alan ağırlıklı, pahlı kenar yuvarlak okunur): içe aktarımda **Normals = Import, Tangents = Calculate Mikktspace**.

## 6. Doku ve malzeme

- `T_*_MRA.png`: R metalik, G AO, B yükseklik/detay, **A pürüzsüzlük**. Lineer. Unity'de `sRGB` kapalı, `alphaIsTransparency` kapalı olmalı; proje yeni PNG'leri sprite diye dilimlediği için **Texture Type açıkça ayarlanmalıdır** (normal haritalar Normal Map).
- UV0 metre tabanlıdır ve döşemeyi içerir: malzemede `tiling = 1`. Yoğunluk `EnvFloor`, `EnvMasonry`, `EnvTrim`, `EnvStone`, `EnvMetal`, `EnvGold`, `EnvBark` için 512 texel/m, `EnvRock` için 256. Uzak siluetler (`FarTower`, `FarBridge`, `FarRing`) dokuyu bilerek 2–3 kat büyütür. Yerleşimdeki `scale` da yoğunluğu değiştirir.
- `EnvFloor`: levhalar gerçek geometridir (pahlı, hafif eğik, derzli). UV0 levha başına döndürülür, böylece 4 m'lik doku tekrarı görünmez. UV1 (`UVArena`) `floor.uvRect` alanına 0..1 oturur; makro harita 2048 pikseldir ve levha tonunu da taşır. Kanalları: **R ıslaklık, G kir ve geniş AO (1 temiz), B ton (0,5 nötr)**.
- Zemin malzemesinin ek alanları: `wetSmoothness`, `wetDarken`, `damp`, `wetF0`, `macroUv`. Su birikintisi formülü `TempoBlade/AstralFloor` ile aynıdır; shader değişirse `env_preview.py` de değişmelidir. `wetF0` shader'daki `_F0`'ın karşılığıdır, ama `VFX_FABRIKASI.md` tablosunda bağlanmamıştır (shader varsayılanı da 0,07). Birikinti, yansıtacak parlak bir şey yoksa koyu leke gibi okunur.
- `EnvCrystal`: UV0 v = dip (parlak) → uç. `EnvFoliage`: alfa BaseColor'dadır, normaller taçtan dışa bakar. `EnvFlame`, `EnvShaft` toplamalı; `EnvMist` alfa karışımlı karttır.
- `tierEmission: [T0, T1, T2, T3]` alanı olan malzemelerde (`EnvInlay`, `EnvCrack`) ışıma kademeyle değişir. T0'da kakma metaldir, çatlak koyudur. Unity'de ilk değerler T3'te kakmayı beyaza patlatıp uyarılarla yarıştırdı; değerler yaklaşık üçte bire indirildi (kakma T3 = 0,32; çatlak T3 = 2,5).
- Zemin ve kakma y = 0'ın en çok 2,2 cm üstüne çıkar. Dilim, 2D uyarılar (y = 0) altta kalmasın diye çevre kökünü 2,5 cm indirir (`AstralEnvironment.GroundDrop`). Kakma yükseltilirse bu pay da değişmelidir.

### Tempo Kanalları

- `floor.channelSource {item, angle}` dalganın başladığı noktadır: kristalin çevresindeki ilk halkada kolun tam karşısı. Dalga halkayı iki yandan dolanır, önde buluşur, sonra kola akar. Mesafe, grafikteki en kısa yol / `maxMeters`'tır ve sıçramaz. Kapalı halkada karşı noktada yön döner; bu bilinçlidir.
- **Asıl kaynak `Inlay_<sahne>` ağıdır:** UV0 metre, UV1 arena 0..1, **UV2 (FBX'te üçüncü UV katmanı) x = mesafe, y = kol kimliği.** Yalnız `EnvInlay` yuvası taşır; `EnvMetal` çerçevede UV2 = 0'dır. `StepRing` modülündeki kakma halkasında UV2 yoktur. UV3'ü de yoktur: Unity eksik kanalı 0 okuyorsa shader UV3.y < 0,5 gördüğü için halkada kanalı kapalı tutar. Bunu render-vfx Play'de doğrulayacak; modül bilerek değiştirilmedi.
- **UV3 (dördüncü katman), yalnız `EnvInlay`:** x = şeride enine koordinat; kenarlarda −1 ve +1, ortada 0. **y = 1: kanal verisi geçerli** (`EnvMetal`de x = y = 0). Çift çizginin yan şeritleri ve yıldız kolları da kendi enlerinde −1..+1 taşır. `params.tempoChannel`: 1 = yalnız UV2, **2 = UV3 de var** (shader y < 0,5 olan yüzde kanalı kapatır); UV3 ile manifest birlikte yayımlanır. İki yerde (merkez yıldızın iki ucu) düğüme bağlı olmayan komşu kol ucun üstünden geçer; `env_channel_check.py` bunları bilgi olarak yazar.
- `T_<sahne>_Channels.png` (2048) ve `_1024`: hale içindir. R mesafe (çizgi dışına yayılır), G kakma örtüsü, B yakınlık (0,6 m), **A kol kimliği; saydamlık değildir.** Lineer, clamp, UV = `floor.uvRect`.
- `layout.floor.channels`: `maxMeters`, `spireRingEnd` (ilk halkanın en büyük mesafesi), `armsEnd` (arena halkasına varış), `source`.
- Grafiğe bağlanamayan parçaya mesafe uydurulmaz; kanallı odada parça kaldırılır ve komut bunu yazar (`bilgi: kanala baglanmayan ...`). `channelSource` yoksa kakma olduğu gibi kalır. **Bağlantı kuralı:** iç içe halkalar kendiliğinden bağlanmaz; onları kesen bir çizgi gerekir. Yıldız kolları da ancak bir halkayı ya da çizgiyi keserse bağlanır (kolun boyu `size`). Bir noInlay alanı (sütun, levha çivisi) çizgiyi ikiye bölerse uzak parça düşer. Kaynak (`channelSource.item`) bir halka olmalıdır. Paket 5'te ilk taslaklarda Saray'ın yıldızı ve Zincir Kuyusu'nun iç halkaları bu yüzden görünmüyordu.
- Manifest: `EnvInlay.params.tempoChannel = 1`, `EnvFloor.textures.channels`. Bağlamak render-vfx'in işidir.

### Zemin ayrıntısı ve ön plan

- `floor.calm {pos, radius, fade}` sakin dövüş alanıdır. Arma, kıymık ve kopan köşe bu alana girmez; tek tük ince çatlak ve yaprak girebilir. Levhaların ton farkı da içeride azdır. Açık ton yarıda kesilir ki geniş açık leke oluşmasın.
- `floor.detailSpec` (`crests`, `cracks`, `shardGroups`, `leafDrifts`, `looseLeaves`) tek `Details_<sahne>` ağı olur. Collider yoktur ve **üst sınır 2,22 cm'dir** (`env_slabs.DETAIL_TOP`): y = 0'daki uyarı katmanı, kök 2,5 cm indiği için hepsinin üstünde kalır. Ayrıntılar kakma çizgilerini örtmez. Kenardaki eski yaprak yığınları bu sınıra girmez.
- Yaprak atlası koyulaştırıldı: yere yayıldığında kırmızı uyarıya benzememeli.
- `Fore_*` modülleri **sahneye konmaz** (`instances`'ta yoktur); render-vfx kameraya bağlar. Köken kadraj köşesidir: sol parça +x/+y, sağ parça −x/+y yönünde içeri uzanır. Manifestteki `corner`, `fitDistance` (6 m) ve `silhouetteArea` (önden ortografik, yaprak alfası sayılır) alanları ölçüdür. `check` ölçü sınırlarını, parça başına 0,4 m²'yi ve 16:10'da en geniş sol + sağ çiftin %8'i aşmadığını denetler. Tek malzeme: `EnvForeground` (`foreground`).
- `void.far` içindeki `BackArcade_*` ve `BackCrystal` arka plan katmanlarıdır, `void.veils` aralarındaki sis perdeleridir. Kemerlerin **açıklığı**, kuzeye bakan kameranın gördüğü banda (z = 30'da yaklaşık y −8..+1) getirilir. Daha yakına ya da yukarı konursa yalnız çatı okunur ve heykelin silueti kaybolur.
- `oyun_merkez`, `oyun_kb`, `oyun_kd`, `oyun_gd`, `oyun_gb` görüşleri 35°, FOV 24'te kahraman merkezde ve dört köşedeyken kadrajı ön plan setiyle gösterir.

## 7. Layout alanları (`tb.layout/1`, ekler)

- `arena.walkable` oynanabilir çokgen, `arena.blockers[]` (`polygon` ya da `circle`, `reason`) alan içindeki engellerdir. **Çarpışma üretmez:** entegrasyon bunlardan 2D çarpıştırıcı kurmalıdır. Oyun koordinatına geçiş: `gameY = z · sin 35°`. Çember engel bu dönüşümde elips olur.
- Paket 5 ekleri: `arena.doors[] {pos (kemer gözü), inward, edge (tetik noktası, gözün 1,3 m içi), wall}`, `arena.interactables[] {kind, pos, radius, ... nail/slab/crystal (örnek sırası), blocker (engel sırası)}`, `arena.start`, `arena.spawns` (boşsa Unity kurucusu seçer). Örnek sırası zemin parçaları başa eklendikten sonraki sıradır; `AstralEnvBridge` örneği `Group_<grup>/<modül>_<sıra>` adıyla kurar.
- `floor.holes[] {pos, radius, jag, seed}`: yarık. Zemin levhaları deliğin çevresinde kopar ve 0,5 m ızgaradan kurulur; kenar levhaları kaya gövdeyle aşağı iner. Yarık bir daire engeldir.
- `floor`: zemin ve makro haritanın girdileri (üretim verisi); çalışma anında yalnız `macro` ve `uvRect` gerekir.
- `atmosphere`: ortam rengi, yansıma geçişi, mesafe ve yükseklik sisi, gök düzlemi (y, boyut, döşeme), bloom.
- `fogCards[] {kind: mist|shaft, pos, size, rot, color, alpha}`: XY düzleminde, −z'ye bakan dörtgenler.
- `particles[] {kind: dust|leaf|ember|flame, pos, size, rate, color}`: `rate` saniyede parçacıktır.
- `tierReactions[]`: örnek etiketi → kademe ve etki. `tier1Glow` kakma, `tier2Shift` kenar taşları, `tier3Crack` çatlaklar, `tier3Rise` asılı taşlar; `slowSpin`, `slowBob`, `crystalPulse` sürekli ve hafiftir.

## 8. Paket 5: oda arenaları

- 11 niyet: `oda_fay_*`, `oda_devrik_*`, `oda_meydan_*` (her biri `kirik` ve `butun` giyimiyle) ve `boss_zincir_kuyusu`, `boss_bos_kalip`, `boss_taht_salonu`, `boss_saray_avlusu`, `boss_durmus_zaman`. Oda verisi eşlemesi `AstralArenaBuilder.Map`'tedir (kullanıcı onayı 2026-12-04).
- Giyim farkı: `kirik` (Şeytan Kalesi rotası) çok çatlak, kıymık ve moloz, az yaprak; `butun` (İnsan Krallığı rotası) bütün taş, bol yaprak, sıcak fener, çatlak yok denecek kadar az (`floor.detailSpec`, `fracture`, kenar parçaları).
- Yeni modüller (`env_kit_arena.py`): `Column_Fallen` (devrik sütun siperi), `Throne_Broken`, `Chain_Anchor`, `Fountain_Frozen`, `Anchor_Nail` (asılı levhanın çivisi).
- Unity: `TempoBlade/Astral/Oda Arenalarini Kur (Paket 5)` (`AstralArenaBuilder`) her yerleşimden `AstralSlice/Prefabs/Arenas/<sahne>.prefab` ve `AstralArenaData` yazar, `AstralSlice/Data/AstralArenaCatalog.asset`'i doldurur. Oda yalnız editörde ve F8 görünümünde `AstralRoom` ile kurulur; katalogda olmayan oda dilim arenasını kullanır.
- Üçgen tavanı odanın alanıyla ölçeklenir: Yıldız Meydanı (36×20) 400.000, diğerleri 345.000.

## 9. Sınırlar ve bilinenler

- Önizleme ekran uzayı ışın izleme kullanır. Motorda ıslak zemin `AstralFloor` ve düzlemsel yansımayla (`AstralPlanarReflection`) kurulur. İki yöntemin görüntüsü farklıdır; önizlemedeki zemin yansıması motor için söz değildir.
- Işık eşlemesi: nokta `P = 39,5 · I` W, yönlü `S = π · I`. Ortam ve yansıma Blender'da aynı dünyadan gelir; motorda ayrı ayarlanır. Ton eğrisi ve bloom yaklaşıktır.
- Önizlemedeki gri figürler 1,87 m ölçek işaretidir, karakter değildir.
- T0 ve `_T3` görüşleri aynı önizleme koşusunda karıştırılamaz (betik durur); kademe malzemeye yazılır.
- `fracture` korkuluk ve parapet modülü seçimini yönetir. Kemer, ayak ve sütunun kırık hâli ayrı modüldür ve niyette adıyla seçilir; sürekli bir kırılma kaydırıcısı yoktur.
- Uçurum yalnız kameraya bakan kenara konur; yan ve arka kenarın altı boştur, çünkü kamera onları görmez. Serbest kamerada görünür.
- `maxTris` niyet alanı o odanın üçgen tavanıdır; `check` aşımı hata sayar.
- LOD ve ışık haritası yoktur. Yağmur, su akışı ve kumaş simülasyonu üretilmez (`windStrength` shader içindir).
- **Tekrarlanabilirlik.** 2026-12-01 08:52 sürümünde zemin ağı iki ayrı Blender sürecinde, 54 ortak modülün ağı da iki ayrı süreçte aynı çıktı. Bundan önceki zemin FBX'leri tekrarlanamıyordu (tohumsuz `mathutils.noise`); `mathutils.noise` kullanılmaz, yerine `env_slabs.wobble` vardır. FBX dosyası zaman damgası ve kimlik taşıdığı için bayt bayt aynı değildir; `env_repro.py digest a.fbx b.fbx` köşe, yüz, UV ve malzeme içeriğini karşılaştırır. Dokular için süreçler arası karşılaştırma yapılmadı.
- **Zemin teması.** Levha üstü en çok 4 mm'dir (`env_slabs.FLOOR_TOP`); kakma çerçevesi 5 mm'de, altın şeritler 10 mm ve üstündedir. `env_repro.py contact <kit> <sahne> [eski_kit]` kakma ve ayrıntının zeminden payını ölçer. Zemin, kakma ya da ayrıntı her değiştiğinde çalıştırılmalıdır.
- **Yayım kilidi.** `release` tek başına yuva almaz. Yayım ağır yuva **tutularak** (`slot.py heavy -- ...`) ve izole Unity ya da senkron süreci olmadığı denetlenerek yapılmalıdır.
- Kaynak ve lisans: bütün doku ve modeller proje içi üretimdir; dış varlık yoktur.
