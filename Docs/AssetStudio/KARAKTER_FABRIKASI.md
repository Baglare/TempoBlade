# Karakter Fabrikası (Asset Studio V2)

Tarif (JSON) → beden yüzeyinden türetilmiş modüller → bake'li PBR atlas → FBX ve manifest. Üretim deterministiktir: tek bir ağ ya da doku elle düzeltilmez, düzeltme tarife ya da üreticiye işlenir. Ortak kurallar `V2_SOZLESMESI.md` içindedir; çelişkide o belge geçerlidir.

## 1. Nasıl çalışır

1. **Beden.** `ArtSource/Hero/hero_base.blend` (MPFB gövde, 52 kemik) yalnız okunur; kopyası çalışma alanında açılır. `body.radial` ve `body.torso` ağın oranını değiştirir. 52 kemik ve dinlenme pozu değişmez.
2. **Yüzey haritası (chart).** Gövde, kollar, bacaklar, ayaklar, boyun ve etek zarfı bir eksen çevresinde (θ, t) haritasına çevrilir. Yarıçap bedene atılan ışınlardan **ölçülür**. Kafa ayrı bir küresel haritadır.
3. **Parçalar.** Giysi ve zırh bu haritaların üstünde gerçek kalınlıklı kabuktur: temiz kenar, pah (`bevel`) ve kabartma bordür (`trim`). Alt giysi ve eller bedenin kendi yüzlerinden kesilir. Altta kalan, hiç görünmeyen beden yüzeyi büyük ölçüde alınmaz; örtülü gövde ağının bir bölümü hareket payı olarak bırakılır.
4. **Ağırlık.** Bedenin en yakın üçgeninden barisentrik okunur (köşe başına en çok 4). Kaynak uzva göre süzülür, böylece bir bacağın ağırlığı öbürüne bulaşmaz. Sert plakalar tek parça ağırlık alır. Kumaş, zincir kemiklerine ve uyluk takibine (`leg`) bağlanır.
5. **Görünüş ve bake.** Prosedürel `look` malzemeleri (kumaş, metal, deri, ten, saç, ışık, boşluk) Cycles ile atlasa pişirilir. Kenar parlaklığı Bevel düğümünden, yüz ise 2B prosedürel boyamadan gelir.
6. **FBX ve doğrulama.** Dosya geri okunur ve `Hero.fbx` ile karşılaştırılır.

## 2. Ajan akışı: metin ya da referanstan karaktere

1. Referansı aç. Silüeti, oranı, değer dağılımını, malzemeleri ve **asimetriyi** madde madde yaz. Yüksekliği piksel/metre oranıyla `z` değerlerine çevir.
2. En yakın tarifi temel al (`extends`). İnsan askerleri `_human_soldier` kullanır. Önce `body`, `headScale` ve `offScale` ile oranı oturt, sonra büyük kütleleri, en son ayrıntıyı ekle.
3. Taslak al, **aç ve bak**. Referansla farkları listele, tarife işle, tekrarla (kahraman için en az dört, düşman için en az iki tur). Kusurlu bölge için `--cams` ile yakın çekim al.
4. Silah ya da kalkan taşıyorsa yönü tahmin etme. `char_deform.py --measure-forearm` ile **o karakterin bekleme ve gard klibinden** ölç, `up`/`out` alanına yaz.
5. `char_deform.py` ile hareketli testi çalıştır. Önce `--no-render` ile ölç, sonra en kötü kareleri render edip gözle incele.
6. `--stage full`, ardından `char_verify.py`, `char_preview.py` ve `char_sheet.py` çalıştır. Kalan farkları raporda açıkça yaz.

## 3. Komutlar

Depo kökünden, mutlak yollarla. Her Blender koşusu `slot.py` ile başlar; son satır `TB_RESULT {json}` olur.

```
B=D:/SteamLibrary/steamapps/common/Blender/blender.exe
T=D:/TempoBladeStudio/wt/TempoBlade/Tools/AssetStudio
S="py -3 $T/slot.py blender -- $B -b --factory-startup --python"

# taslak (bake yok)
$S $T/blender/char_factory.py -- --spec $T/specs/characters/<id>.json --stage draft [--states mixed:0,demon:2]
     [--views 0,90,180] [--only Head,Hair] [--cams bot:20:0.2:0.55] [--no-face] [--sheet-pose]
# tam uretim
$S $T/blender/char_factory.py -- --spec $T/specs/characters/<id>.json --stage full
# dogrulama ve bake'li onizleme
$S $T/blender/char_verify.py -- --manifest <.../id.char.json> --report <json>
$S $T/blender/char_preview.py -- --blend <work>/<id>.blend --spec <id.json> --manifest <id.char.json> --out <klasor> --states mixed:0
py -3 $T/blender/char_sheet.py --views <klasor> --out Docs/AssetStudio/onizleme/karakterler --id <id> [--ref <png> --crops x0,y0,x1,y1;...]
# hareketli deformasyon (taslak .blend ve _taslak.char.json ile de calisir)
$S $T/blender/char_deform.py -- --blend <b> --manifest <m> --out <klasor> --clips Hero_Run,Hero_Sword_Dash --every 3 [--no-render] [--measure-forearm]
```

`--cams` biçimi `ad:yaw:z:ölçek`. Yaw 0 ön, 90 karakterin soludur. Eksi değerle başlayan açı listesini `--views=-30,90` biçiminde yaz. `TB_CYCLES=CPU` GPU yerine CPU kullanır. Çalışma dosyaları `D:/TempoBladeStudio/work/character/<id>/` altındadır.

## 4. Tarif alanları (`tb.char/1`)

| Alan | Anlam |
|---|---|
| `id`, `kind`, `enemyType`, `prefab`, `faction`, `forms`, `matPrefix` | kimlik ve manifest alanları |
| `extends`, `removeModules`, `partSets` | taban tarif (modüller ada göre birleşir) ve `{"use": "ad"}` ile çağrılan ortak parça takımları |
| `body.radial` | kemik başına yarıçap çarpanı, `[baş, uç]`; iki yana uygulanır |
| `body.torso` | `[[z, en, derinlik], ...]` |
| `headScale` | `head` ve `horn` etiketli modülleri tek noktadan ölçekler |
| `offScale` | harita başına giysi kalınlığı çarpanı (`arm`, `leg`, `torso`, `robe`) |
| `footSlim` | bot inceliği; boyu `boot` parçasındaki `length: [burun, topuk]` belirler |
| `unityScale` | Unity'de kök ölçeği (ağ 1,87 m kalır) |
| `head`, `face` | kafa yüzeyi ayarları ve yüz boyama renkleri |
| `looks` | görünüş ayarları; `from` ile başka bir görünüşten türetilir |
| `clothGroups` | kumaş zincirleri: `thetas` + `t` ya da serbest `points`; `parent`, `leg: [ön, yan, arka]`, `stiffness`, `damping`, `gravity`, `radius`, `maxAngle` |
| `modules[]` | `name`, `forms`, `tierMin`/`tierMax`, `tags`, `smooth` (keskin kenar açısı), `parts[]` |
| `previewClip` | önizlemedeki bekleme/gard klibi |
| `weaponObjects`, `glowObjects`, `lightSignature`, `colliders` | manifest'e aktarılır |
| `clothGroups` ek alanları | `wrap` (bedeni çeviren grup arkada da kapanır), `legRamp` (uyluk takibinin z aralığı), `drapeBody` (zincirin üstünde kalan kumaş bedenin ağırlığını izler) |
| `helperBones` | kumaş olmayan dönen kemikler; manifestte `extraBones` (`role`, `axis`, `degPerSec`) |
| `elite` | düşmanlarda otomatik kırık hale: `opening` (30–200°), `openingDir` (0 ön, 90 karakterin solu, 180 arka), `radius`, `width`, `splinters`; `false` ile kapatılır |
| `t4` | T4 "Sessiz Tutulma" modüllerini ve kemiklerini anlatan blok |
| `rigOps` | deneysel anatomi (bölüm 7) |
| `kind: "npc"` | NPC (Hat 3G): elit hale ve düşman denetimleri (silah/ışık) uygulanmaz; Unity'de katalog yerine `AstralNpcBridge` prefab'ı kurar (bölüm 10) |
| `body.bumps` | iki yana aynalanan yumuşak kabartı (göğüs, kalça): `[{x, z, r, rz, amt, side: front\|back, lift}]`; kol ve bacak ağırlığı taşıyan köşelere değmez |
| `face` ek alanları | `blush` (yanak), `lash` (kirpik kalınlığı, kadın yüzlerde > 1), `browW` (kaş kalınlığı), `eyeshadow: [renk, alfa]`, `tears: [renk, alfa]` (gözden yanağa iz), `freckles` (çil sayısı) ve `freckleColor`, `smile` (ağız köşeleri ve gamze), `lip` (dolgun renkli dudak) |

**Haritalar:** `torso`, `robe` (gövde ve etek zarfı), `neck`, `armL/R`, `legL/R`, `footL/R`. `arm*` ve `leg*` iki yana açılır. Gövde, boyun ve bacakta `t`, metre cinsinden z'dir; bacağın alt ucunda dikkat: ayak bu haritaya girmez. Kolda `t`: −0,6..0 omuz üstü, 0..1 üst kol, 1..2 ön kol. Gövdede θ=0 ön, +90 karakterin soludur. Bacakta +90 dış yandır. Kolda θ=0 dış yüz, +90 öndür.

**Parça türleri:** `panel`, `tube`, `bodypart`, `chartline`, `lines`, `free`, `scarf`, `boot`, `bootplate`, `buckle`, `star`, `emblem`, `gem`, `horn`, `crystal`, `halo`, `head`, `hair`, `hood`, `eyes`, `loft`, `blade_ridge`, `weapon` (`talon`: kavisli hançer; `hiltLook`, `guardLook`, `guardSpikes`, `curve`, `width`, `glow`, `ring`, `ribbon` dahil), `shield`. Yeni tür: `@part("ad")` ile bir fonksiyon kaydet.

`panel` çekirdek parçadır: `rows: [[θSol, tSol, θSağ, tSağ], ...]` yukarıdan aşağı. `off` kalınlık payı, `offgrid` faset kabartması, `hem` etek ucu biçimi, `pleat` pli, `crumple` kırışma, `trim` bordür, `lines` nakıştır. Son satırda iki θ eşitse uç gerçekten sivri biter.

**Ağırlık (`weights`):** `body` (aktarım), `plate` (tek parça), kumaş grubunun adı ya da `{"*Arm": 0.8, "*Shoulder": 0.2}`.

## 5. Çıktılar

`Assets/_Project/Art/Generated/Characters/<id>/`: `<id>.fbx`, `<id>.char.json` (`tb.char.manifest/1`), `Textures/T_<id>_<atlas>_{BaseColor,Normal,MRA,Emission}.png`.

- Atlaslar: `main`, `skin`, `hair`, `astral` (en çok dört malzeme). Dokularla FBX birlikte içe aktarılmalıdır; yeniden üretim UV'yi değiştirir.
- MRA kanalları sözleşmedeki gibidir (B = kenar maskesi). BaseColor içinde hafif temas gölgesi vardır; AO'yu tam güçte tekrar uygulama.
- Göz ışığı `skin` emission dokusundadır; kademe değerleri `eyeGlowByTier` alanındadır.
- **Görünürlük:** bir modül, form `forms` içindeyse **ve** `tierMin ≤ kademe ≤ tierMax` ise açıktır. Kural bütün ağlara uygulanmazsa formlar üst üste çizilir. `tierMin: 4` modülleri yalnız Taşkın içindir; kapısı `TempoManager`'dadır.
- **Kumaş:** çalışma zamanı `stiffness`, `damping`, `gravity`, `radius`, `colliders` ve **`maxAngle`** değerlerini uygulamalıdır. `maxAngle`, eklemin dinlenme yönünden en büyük sapmasıdır (derece). Saçta bu sınır yoksa tutamlar kafadan kopar.

## 6. Klipler ve deformasyon testi

- Mixamo klipleri (ölçülenler: Idle1, Idle3, Run, Slash1, Slash2, Dodge, Death) 65 kemiklidir ve dinlenme pozları farklıdır; Humanoid retarget ister. Ölçülen stüdyo klipleri ortak 52 kemikle örtüşür. Sözleşmedeki "bütün klipler retarget olmadan çalışır" ifadesi yalnız stüdyo klipleri için geçerlidir.
- Kumaş, Unity'deki `AstralClothChains.cs` ile **aynı kurallarla** çözülür: 90 Hz adım, `stiffness × 0,2`, dinlenme uzaklığıyla sınırlı kapsüller, Neck/Spine yönlü gövde kapsülü, üst kemiğe göre açı sınırı ve koni taraması. O dosya değişirse `Rig` sınıfı da değişmelidir. Testte karakter yerinde oynar ve yerçekimi diktir; `RootFollow` ile Iso3D eğimi yoktur.
- Sertlik seçimi: yerçekimi denge kayması yaklaşık `9,81 · gravity / (90² · stiffness · 0,2)` metredir. Eski pelerin (0,30 / 0,35) yalnız 7 mm kayıyordu, yani katıydı. Sonraki değer (0,02 / 1,0) yaklaşık 30 cm, 06:51 sürümündeki (0,05 / 1,0) yaklaşık 12 cm verir.
- `char_deform.py` her klibi ölçer ve yöntemi raporlar (`studyo/yerel` ya da `Mixamo/retarget`). Retarget, Unity'nin kas çözümünün **yaklaşığıdır**; Unity sonucu ayrıca görülmelidir.
- Ölçümler: modül başına kenar uzaması (%99,5 dilimi ve en büyük değer) ve etek köşelerinin bacak kapsülüne girme oranı. Bacak yarıçapı sabit değildir: `body` etiketli ağdan kemik başına ölçülür (medyanın %80'i). Bunlar **aday kare bulur, kabul ölçütü değildir.** Zırh-zırh kesişmesini ölçmez; kareler gözle incelenir. Yerinde oynatılır, kök yer değiştirmesi uygulanmaz.
- **Uzun kumaş ve bacak teması (`contact`)** ayrı ölçülür, bacak `thigh`, `calf` ve `foot` olarak bölünür. `tris` ağ üçgenlerinin kesişmesi, `verts` ve `depthMm` kumaşın kemik ekseniyle bacak köşesi arasında kalması, `axis` ise kemik ekseninin kumaşı delmesidir. `passed` yalnız baldır ve çizmeyi (`lowerLeg`) kapsar, uyluk ayrıca raporlanır.
  - `--contact auto|none|G1,G2` grupları seçer. `auto`, `Spine` kemiklerine bağlı ve zinciri 0,5 m'den uzun grupları alır; **etek ve paçavralar bunun dışındadır, adlarıyla istenmelidir.** `--require-contact` temas varsa 3 koduyla biter. Temas bütün karelerde aranacaksa `--every 1` gerekir.
  - Her koşuda pozitif ve negatif kontroller ile dinlenme pozu ölçülür. Grup ya da bacak bölümü eksikse sonuç `null` olur, süreç 3 koduyla biter. Beklenmeyen hata 4 koduyla biter, bilinmeyen seçenek reddedilir. Bu yüzden 4 kodu kumaş kusurunun kanıtı sayılmaz.

## 7. Farklı anatomi (deneysel)

`char_exotic.py`, `rigOps` ile bedeni ve iskeleti birlikte değiştirir: `stretch` (kemik uzatma ve kalınlaştırma) ve `duplicate` (uzuv kopyalama). Kopya kol kendi kemiklerini, ağırlıklarını ve haritasını (`armB*`) alır; bütün parça türleri üstünde çalışır. Örnek: `deneme_dev_dortkollu.json`.

Bu bedenin iskeleti ortak iskelet **değildir**; kendi kliplerini ister. Deneme yalnız taslak önizlemesidir: bake edilmedi, FBX'i yazılmadı, hareketli testi yapılmadı. Dört ayaklı ya da bacaksız beden denenmedi.

## 8. Sınırlar ve tuzaklar

- Blender 5.3'te UV katmanına `N` adı verme: Cycles bunu normal niteliği olarak okur. Fabrika `Part` adını kullanır.
- FBX kemik kuyruğunu saklamaz. Uyum ölçütü kemik başı ve dinlenme matrisidir; içe aktarıcının tahmin ettiği kuyruk farkı bir hata göstergesi değildir.
- Kumaş dokuması atlas çözünürlüğüyle sınırlıdır. Yakın planda gerçek dokuma için shader'da döşenen bir ayrıntı normali gerekir.
- Yüz boyalıdır: göz kapağı ve ağız oynamaz, yüz animasyonu yoktur.
- Saç tutamları kapalı kabuktur; saydam saç kartı yoktur.
- Bir look'un bake'i GPU başka işle paylaşılıyorsa çok yavaşlayabilir (ana atlas için 6 dakikanın üstü ölçüldü).
- Yapay zekâyla üretilmiş 3D ağ kullanılmadı.

## 9. Sonuçlar (2026-12-01)

**Pelerin düzeltmesi (06:51):** Muhafız, Duelist ve Gölge yeniden üretildi; 27 dosya birlikte kopyalandı. Kahraman ve Piyade'nin Assets dosyaları özet karşılaştırmasında değişmedi. Karakter klasörlerinde `.meta` dosyası yoktu. Kopyadan sonra Assets'teki üç FBX doğrulamadan geçti. **Unity'de denenmedi.** Aşağıdaki iki tabloda bu üç karakterin satırları yeni, kahraman ve Piyade'nin satırları 03:03 sürümündendir.

İlk toplu sürüm (03:03):

Beş karakter önce hazırlık klasöründe üretildi. Bütün doğrulama ve deformasyon raporları geçerli ve dosyalardan yeni olduğunda 52 dosya Assets'e birlikte kopyalandı. Sonra Assets'teki FBX'ler başsız Blender'da yeniden okundu. **Bu sürüm Unity'de bu ajan tarafından denenmedi.** Baş farkı (mm) ve dinlenme matrisi farkı, `Hero.fbx` ile 52 ortak kemikteki en büyük değerdir.

| Karakter | Toplam üçgen | Kemik | Malzeme | Baş / matris farkı | Atlaslar |
|---|---|---|---|---|---|
| `hero_esik` | 51.689 | 90 (52 + 36 kumaş + 2 dönen) | 4 | 0,0 / 3.7e-06 | Astral 512² 362 px/m; Hair 1024² 998 px/m; Main 2048² 414 px/m; Skin 1024² 1959 px/m |
| `enemy_footman` | 19.966 | 72 (52 + 19 kumaş + 1 dönen) | 2 | 0,0 / 8.4e-06 | Astral 256² 498 px/m; Main 2048² 542 px/m |
| `enemy_duelist` | 20.591 | 77 (52 + 24 kumaş + 1 dönen) | 2 | 0,0 / 3.4e-06 | Astral 256² 351 px/m; Main 2048² 642 px/m |
| `enemy_warden` | 21.415 | 72 (52 + 19 kumaş + 1 dönen) | 2 | 0,0 / 5.1e-06 | Astral 256² 368 px/m; Main 2048² 457 px/m |
| `enemy_shade` | 15.737 | 72 (52 + 19 kumaş + 1 dönen) | 2 | 0,0 / 6.5e-06 | Astral 1024² 716 px/m; Main 2048² 798 px/m |

Toplamlara kapalı form, kademe ve elit modülleri de dahildir. Kahramanda aynı anda görünen üçgen: mixed_T0 40.401, mixed_T3 41.189, mixed_T4 41.373, human_T0 39.547, human_T3 39.831, human_T4 40.519, demon_T0 38.919, demon_T3 39.203, demon_T4 39.891.

### Boş geçiş denetimi

İlk raporda düşmanlar için görünen `legPenetration 0.0` geçersizdi: `skirt` etiketi olmadığından hiç ölçüm yapılmamıştı. Artık ölçülemeyen denetim `null` ve hata döndürür, süreç 3 koduyla biter. Aynı açık diğer denetimlerde de arandı:

- **Deformasyon:** eksik etiket, kumaş köşesi ya da beden yarıçapı, inandırıcı olmayan bacak yarıçapı, sonlu olmayan köşe, hiç ölçülmeyen kare, 50'den az ortak kemikli klip, eksik manifest kemiği, collider'sız kumaş ve yanlış yönlü gövde kapsülü hata verir. Negatif kontrol, uyluğun içine konan yapay noktaların yakalandığını gösterir.
- **Doğrulama:** boş ya da skinned olmayan ağ, hiçbir köşeyi sürmeyen ek kemik, T0'da görünmeyen form, eksik collider kemiği, eksik silah, ışık ya da elit bilgisi, varsayılan açık elit modülü, eksik doku ve boş atlas hata verir. İskelet eşiği NaN'ı geçirmez; 2 mm kaydırılmış kemik negatif kontroldür.
- **Üretim:** dolu alanı beklenenin %60'ının altında kalan atlas ve gövde oranı değişince kemik ekseninden yana kayan bacak üretimi durdurur. Taslakta ve önizlemede hiç modül göstermeyen durum da hata verir.

### Hareketli test

Kenar uzaması modül başına %99,5 dilimindeki en kötü değerdir (1 = uzama yok). Son sütun, `skirt` modüllerinde kumaş kemiğine bağlı köşelerin bacak kapsülüne en çok girdiği karedir. Yapay uç pozlar yalnız kahramanda denendi.

| Karakter | Oynatılanlar | Kare | En kötü iki uzama | Bacağa giren köşe (en kötü kare) |
|---|---|---|---|---|
| `hero_esik` | kollar_yukari, derin_comelme, genis_adim, burulma, Hero_Run, Hero_Slash1, Hero_Sword_Run, Hero_Sword_RTL_fayhatti, Hero_Sword_Overhead, Hero_Sword_Dash | 167 | Body 3,3 (en büyük kenar 9,4), Hero_Slash1#9; Scarf 3,2 (en büyük kenar 5,3), Hero_Sword_Overhead#9 | %16,7 (derin_comelme#15) |
| `enemy_footman` | Enemy_Melee_Run, Enemy_Melee_RTL, Enemy_Melee_Guard | 85 | Tabard 3,3 (en büyük kenar 4,6), Enemy_Melee_RTL#33; Body 3,1 (en büyük kenar 12,7), Enemy_Melee_RTL#33 | %2,2 (Enemy_Melee_RTL#36) |
| `enemy_duelist` | Enemy_Duelist_Run, Enemy_Duelist_WalkFast, Enemy_Duelist_Thrust, Enemy_Duelist_RTL | 103 | Mantle 4,6 (en büyük kenar 6,7), Enemy_Duelist_Thrust#9; Tabard 4,0 (en büyük kenar 5,6), Enemy_Duelist_Run#6 | %1,9 (Enemy_Duelist_RTL#18) |
| `enemy_warden` | Enemy_Warden_Run, Enemy_Warden_WalkFast, Enemy_Warden_Slam, Enemy_Warden_Bash, Enemy_Warden_Guard | 144 | Tabard 4,7 (en büyük kenar 5,3), Enemy_Warden_Bash#27; Body 3,8 (en büyük kenar 17,8), Enemy_Warden_Slam#30 | %5,4 (Enemy_Warden_Run#45) |
| `enemy_shade` | Enemy_Assassin_Run, Enemy_Assassin_Walk, Enemy_Assassin_Thrust, Enemy_Assassin_RTL | 90 | Body 2,6 (en büyük kenar 4,4), Enemy_Assassin_Thrust#24; Shade_Rags 2,5 (en büyük kenar 6,5), Enemy_Assassin_RTL#27 | %1,6 (Enemy_Assassin_Run#54) |

Önceki kumaş turunun (03:03) etkisi, aynı denetimde ve bacak düzeltmesinden sonraki ara taslaklarda: Piyade %6,0 → %2,2, Duelist %20,5 → %7,4, Muhafız %15,7 → %9,9. Üç düşmanın tablodaki yeni değerleri, model ve klip listesi de değiştikten sonra alındı; farklar tek bir nedene bağlanamaz. **Bu değerler ilk rapordaki oranlarla karşılaştırılamaz, çünkü ölçüm yöntemi değişti.**

### Pelerin–bacak teması

Her kare (`--every 1`) ölçüldü. Eski ve yeni Muhafız aynı betikle ve aynı altı kliple (Run, Walk, WalkFast, Idle, Slam, Bash) ölçüldü. Eski pelerin, denetimden kalması beklenen örnektir.

| Model (`Cape`) | Baldır/çizme teması olan kare | Çıkış kodu |
|---|---|---|
| Eski Muhafız | 407 / 471 (Run 82, Walk 47, WalkFast 39, Idle 97, Slam 90, Bash 52) | 3 |
| Yeni Muhafız | 0 / 471 (uylukta 10: Slam 1, Bash 9) | 0 |
| Yeni Duelist: Run, Walk, WalkFast, Idle, Thrust, RTL | 0 / 388 (eskisi 189) | 0 |
| Yeni Gölge: Run, Walk, Idle, Thrust, RTL | 0 / 283 (eskisi 26) | 0 |

Duelist ve Gölge'nin eski sayıları `--require-contact` olmadan ölçüldü. Muhafız'da uyluk teması ölçülen 10 kareden üçüne (Bash#13, Bash#16, Slam#52) taslakta dört açıdan bakıldı; görünen çıkış yoktu.

**Etek ve paçavra da ölçülünce sonuç 0 değildir.** Bu ölçüm kabul kapısı değildir; en kötü karelerin bir bölümüne gözle bakıldı. Aşağıdaki sayılar `Cape` grubunu da içerir, ama onun baldır/çizme teması 0'dır.

| Model | Baldır/çizme teması olan kare |
|---|---|
| Muhafız (`Cape,Skirt`) | Run 76/106, Walk 21/55, WalkFast 24/43, Idle 0/97, Slam 1/101, Bash 27/69 |
| Duelist (`Cape,Skirt`) | Run 34/86, WalkFast 6/33, öbür dört klipte 0 (eski modelde Run 52, WalkFast 26) |
| Gölge (`Cape,Rag,RagF`) | Run 53/76, Walk 32/33, Idle 55/55, Thrust 40/60, RTL 33/59 |

Raporlar: `onizleme/karakterler/<id>_temas.json` (pelerin), `<id>_temas_etek.json` (etek ya da paçavrayla) ve `enemy_warden_temas_eski_pelerin.json` (kalan örnek).

**Tasarım kararı.** Muhafız'ın pelerini simetrik, altın dikişli ve iki sivri kuyruklu bir **sancak kesimi** oldu. Koşan çizme kuyrukların arasından geçer, açıklıkta bordo etek görünür. Yırtık "Açık Yara" kenarı kullanılmadı, çünkü o iblislerin dilidir; Muhafız "Mühürlü Düzen"dir. Pelerin eskisinden kısadır. İlk denemelerde sık zincirle büyütülmüş kapsüller (A) ve kalçadan ayrık uzun kanatlar (B) temasları kaldırmadı. Kanat başına üç zincirli denemelerde Bash'te buruşma görüldü; seçilen kesimde her kanadı tek zincir taşır.

- **Muhafız:** `Cape` 4 × 4 yerine 2 × 4 kemik. Uyluk kapsülü büyütülünce etek ölçümü kötüleşti, bu yüzden 0,11 kaldı. Baldır 0,15 oldu, 0,13'lük ayak kapsülleri eklendi. Kısa pelerin, Slam#47'de eteği delen uyluğu açıkta bıraktı; eteğin bacak takibi artırılınca bu karede kapandı.
- **Duelist:** baldır WalkFast#11'de pelerinden çıkıyordu. Yalnız pelerin düzeltilince baldırın eteğin uzun kuyruğunu da deldiği görüldü, ikisi de kısaltıldı. `Cape` 2 × 4 yerine 1 × 4 kemik. Eteğin kalça payı ve bacak takibi artırıldı.
- **Gölge:** RTL#32'de kalça bordo paçavradan görünüyordu, Run#71'de çizme pelerini deliyordu. Arka paçavraların kalça payı ve bacak takibi artırıldı, pelerin kısaltıldı. Kemik adları aynı kaldı.
- Baldır/ayak kapsülleri (0,15 / 0,13) ve pelerin ayarları (sertlik 0,05, sönüm 0,30, açı sınırı 45°) üç karakterde de aynıdır.

### Önceki turda (03:03) bulunan kök nedenler

- **Bacak ağı kemikten kaymıştı.** Gövde oran tablosu bacaklara da uygulanıyordu (Duelist baldırında kabaca 3–4 cm). Bacaklar tablodan çıkarıldı.
- **Koltuk altı ağırlığı kol ile gövde arasında zıplıyordu.** 4 mm arayla biri %100, öbürü %25 kola bağlı köşeler vardı. Gövde parçaları artık bedenin kendi köşe ağırlığını taşıyor ve komşularla yumuşatılıyor. Muhafız'ın Slam#30 karesinde %99,5 uzama 6,8'den 3,8'e indi. Yakın çekimde kopma görülmedi, ama 7.583 kenarın 5'i hâlâ 10 kattan çok uzuyor.
- **Etek zincirleri arkada birleşmiyordu** (Duelist koşusu#51). `wrap` ile birleşti; bu klipteki yırtık yakın çekimde kayboldu.
- **Pelerin katıydı.** Neden manifestteki sertlikti. Zincir belden başlıyor, sırttaki kumaş bedeni izliyor, Spine ve Spine1 kapsülleri eklendi.
- **Duelist:** kılıç zaten tek kemiğe bağlıydı, ama balçağın kolları yumruktan yaklaşık 6,5 cm uzaktı. "Altın blok" küçük kalkandı (sınır kutusunun en kısa kenarı 13,4 cm). Omuz örtüsünün kumaş zinciri yoktu. Balçak ve kalkan düzeltildi; örtü `MantleR` grubuyla (3 × 3 kemik) hareket ediyor.

### Elit hale ve T4

- Her düşmanda kapalı bir `Elite_Halo` modülü vardır (`forms: ["base"]`, `tierMin = tierMax = 99`, `elite: true`, `defaultVisible: false`). `Elite_HaloSpin` kemiğine bağlıdır. Açıklık ağın kendisindedir: Piyade 75° arka, Duelist 95° sol, Muhafız 60° arka, Gölge 130° ön. Bu yönler görsel öneridir, mekanik bilgi taşımaz. Manifestteki `elite` bloğu ölçek çarpanını (1,10) ve ışıma çarpanını (2,0) verir.
- T4 "Sessiz Tutulma"da ışık dikişleri ve `Shards_T3` kapanır, göz ışığı kısılır. `T4_Halo` ince, soluk altın kırık haledir; `T4_Void` boşluk dolu kıymık yörüngesidir. Gövdenin yıldız alanlı koyu silueti FBX'te değil, shader tarafındadır. Halenin T4 süresiyle kapanması da modelde yoktur.

### Kalan sınırlar

- **Koltuk altı (bilinen sınır):** kollar neredeyse dik kalkınca belden kola perde oluşur ve omuzluklar kola girer. 52 kemikli iskelette yardımcı omuz kemiği yoktur; bu turda eklenmedi.
- **Uzama:** bütün karakterlerin gövdesinde tekil kenarlar hâlâ çok uzuyor (tablodaki en büyük kenar değerleri). Duelist'in omuz örtüsü hızlı hamlede %99,5 diliminde 4,6 kata çıkıyor.
- **Kumaş teması:** pelerinde baldır/çizme teması ölçülen kliplerde 0'dır, etek ve paçavralarda 0 değildir (yukarıdaki tablo). Duelist'in WalkFast#11 karesinde arka etekte küçük koyu bir nokta kalıyor. Gölge'nin baldırı ve çizmesi yırtık paçavraların arasından geçiyor. Muhafız'ın WalkFast klibinde öndeki diz kalkınca ön etek bilek hizasına açılıyor ve kenarı tırtıklı görünüyor; eski etek ayarını taşıyan taslakta da vardı. Muhafız'ın kuyruk uçlarında yakından küçük kırışıklar var, Bash'te kuyruklar savruluyor. Ölçülmeyen kliplerde pelerin teması bilinmiyor; klip, çözücü ya da model değişirse ölçüm yenilenmelidir. Çözücü yalnız zincir uçlarını çarpıştırır. Kahramanın en kötü kumaş değeri yapay derin çömelme pozundan gelir. Zırh-zırh kesişmesi ölçülmez.
- **Kalkan:** Unity'deki kliplerden bağımsızdır, yön `shieldFrames` ile sabittir. Güncel kliplerde (Blender) yukarı yön sapması en çok: Muhafız Idle 6°, Guard 22°, Run 27°; Piyade Idle 7°, Guard 12°, Run 18°. Slam ve Bash sayıyla ölçülmedi.
- **Kahraman, kr-01'e göre:** omuz hattı geniştir. Palto kırılmalarının çoğu bake'tir, kuşak daha az çaprazdır, nakış incedir, atkı sadedir, altın ve yıldız mattır. Yüz boyalıdır ve oynamaz. Çizme kapalı ve plakalıdır, ama burun biçimi yakından sadedir. İblis kıymıkları yalnız yanlardadır.
- **Düşmanlar:** miğferler yakından büyük fasetlidir. Elit hale yandan ince bir çizgi gibi görünür; oyun kamerasında okunurluğu Unity'de kontrol edilmelidir. Gölge'nin kendi boynuz kıymıkları elit haleyle aynı bölgededir.
- **Bütçe:** kahramanda saç ve çizme ayrıntısı toplamı ve görünen üçgeni artırdı (değerler yukarıda). Düşmanlar 25 bin hedefinin altında; Art Bible'ın daha düşük düşman bütçesi ölçüt alınmadı.
- **Önizleme:** oyun kamerası karelerinde karakter 150 pikselden küçük çıkabilir. Piksel ölçüsü Unity'de alınmalıdır.
- **Dört kollu deneme** bu turda yeniden üretilmedi. Önizlemesi önceki üretici sürümündendir.
- Başkalaşım aileleri üretilmedi.

## 10. NPC'ler (Hat 3G, 2026-12-05)

Altı NPC (`npc_ebe`, `npc_silahtar`, `npc_ayaz`, `npc_elyra`, `npc_lilith`, `npc_ozan`) bu fabrikadan çıkar; tarifler `Tools/AssetStudio/specs/characters/npc_*.json`. Hepsi kahraman iskeletini (52 kemik, `Human.rig`) paylaşır, bu yüzden klipleri ortaktır.

- Klipler `anim_npc.py` ile üretilir (`ANIMASYON_FABRIKASI.md`, "NPC klipleri"): `Art/Generated/Animations/Npc/*.fbx` + `*.npcclip.json`.
- Unity: `TempoBlade/Asset Studio/NPC Modellerini Kur` menüsü ya da `isolated.py run --method AstralNpcBridge.BuildBatch --expect-result`. Köprü malzemeleri ve FBX ayarını `AstralCharBridge.ImportNpc` ile yapar (Generic, avatarsız, **hiyerarşi korunur**: klip yolu `Human.rig/mixamorig:...` modeldekiyle aynı kalır), klipleri Generic aktarır, NPC başına `AstralSlice/Npc/<id>.controller` ve `AstralSlice/Resources/Iliski/Npc/<id>.prefab` yazar. Model omuzlardan ölçülüp +Z'ye çevrilir. Her eğrinin modelde bir yolu olduğu denetlenir.
- NPC'ler `CharacterVisualCatalog`'a girmez (`AstralCharBridge.Build` atlar); kumaş zinciri prefab'daki `NpcModel` içinde taşınır.

## 11. Onaylanan ağı oyuna taşıma · Lilith CH-R11

Kabul edilen görünüm CH-R10. Oyun içi kabul ayrı bir adım. Yerel dosyalar yoksa mevcut prefab çalışır. Aynı NPC kimliği, Generic Animator, durum süreleri, etkileşim ve hikâye akışı kullanılır. Yeni ağda klip yollarını değiştirmek yerine bağ pozundaki dönüş farkları uygulanır. Omuz aralığını, beli ve kemik boylarını değiştirmeyin.

### Yerel kurulum ve geri dönüş

- Bu makinede türevler `Assets/_Project/AstralSlice/Resources/Iliski/LilithR11` altında. Başka checkout için `C:/AvenoxBrain/Artifacts/CH-R11/Lilith-Local.zip` içindeki Assets ağacını proje köküne açın. Dolu klasörün üstüne yazmayın. FBX, doku ve yerel meta dosyalarını Git'e eklemeyin.
- Unity'de Gameplay sahnesinden `TempoBlade → Asset Studio → Lilith → Hub'da dene (bağımsız Play)` seçin. E ile konuşun. Diyaloğu kapatınca aynı menüden bitiriciyi deneyin. Normal Play kayıtlı kilitleri kullanır.
- Play'i durdurup aynı menüde `Eski görünümü kullan` seçeneğini işaretleyin. Seçim o editör oturumunda sonraki yüklemelerde geçerli. Kalıcı geri dönüş için Unity kapalıyken yerel klasörü ve klasör metasını Assets dışına taşıyın.

### Yeniden üretim

1. Kaynak FBX, manifest ve PBR haritalarını salt okunur girdi kabul edin. Boş çıktı klasörünün kardeşi CH-R10 olmalı. `Tools/AssetStudio/blender/lilith_r11` altındaki `derive.py` betiğini Blender 5.3 arka planında `-b --factory-startup -P derive.py -- ÇIKTI` ile çalıştırın. Ardından NumPy ve Pillow bulunan ortamda `py -3 install.py ÇIKTI` kullanın.
2. Önce bağ pozunda sağ ve solu, dirsek düzlemini ve kabza ile uç arasındaki ekseni ölçün. Eldiven ve silahı tek el kemiğine sabitleyin. Konuşma ve vuruş boyunca kolları önden ve yandan kontrol edin. LilithAppearance içindeki el eksenleri ve hareket sınırları bu ağa özeldir.
3. Baş ve kalçadan çıkan serbest parçaları kökten uca yumuşak ağırlıklarla bağlayın. Lilith'te saç, iki etek ucu ve ön şerit için üçer kemik mevcut AstralClothChains çözücüsünü paylaşır. Saçın UV ve renk maskesini birlikte kullanın. MRA kırmızı kanalı en fazla %30, alfa en fazla %10,5 azaltılır.
4. Ağırlıklar tamamlandıktan sonra aynı iskelet, UV ve malzemeyle iki sadeleştirilmiş kopya çıkarın. Bu örnekte oranlar 0,32 ve 0,095. Bunlar genel bütçe değildir. Yüz çizgisi, parmak, saç ucu ve kumaş konturunu aynı pozda karşılaştırın. LODGroup eşikleri 0,36 ve 0,14. Kalite ayarının LOD bias değeri de seçimi etkiler.
5. İzole Asset Studio kopyasında `py -3 run_hub.py ÇIKTI LAB` ve ardından `py -3 publish.py ÇIKTI/unity-DAMGA` kullanın. LAB ayrı ürün adı ve kayıt köküyle hazırlanmış, kapalı Unity projesidir. Oyun kamerasını yakın inceleme ışığından ayrı değerlendirin. Kare sürelerini medyan ve P95 ile, GPU verisi varsa ayrıca raporlayın. Manuel kabul alınmadan diğer karakterlere uygulamayın.

