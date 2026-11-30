# Animasyon Fabrikası ("önce bıçak")

Durum: 2026-11-30, anatomik tutuş sürümü. Kaynak: `Tools/AssetStudio/blender/anim_factory.py` ve `tb_rig.py`. Sözleşme: `SOZLESMELER.md` bölüm 3 ve 4.

Hamle tarifi (`tb.move/1`) silahın uzaydaki yolunu ve mekanik zamanlamayı verir. Fabrika bu yoldan gövdeyi çözer, bütün kemiklere kare başına anahtar yazar ve yalnız armatürü tek animasyonla FBX olarak çıkarır. Blender kısıtı (IK constraint) kullanılmaz; çözücü kendi FK/IK matematiğini çalıştırır, bu yüzden "kısıtları kaldır" adımı yoktur.

## Çalıştırma

```
"D:/SteamLibrary/steamapps/common/Blender/blender.exe" -b --factory-startup ArtSource/Hero/hero_esik.blend ^
  --python Tools/AssetStudio/blender/anim_factory.py -- ^
  --spec Tools/AssetStudio/specs/moves/<klip>.json ^
  --weapons-dir D:/TempoBladeStudio/work/weapons ^
  --out-dir Assets/_Project/Art/Animations/Hero ^
  --preview-dir Docs/AssetStudio/onizleme/hamleler/<klip> [--no-preview]
```

Son satır `TB_RESULT {json}` olur. `hero_esik.blend` hiçbir koşulda kaydedilmez (betiklerde kaydetme çağrısı yoktur).

Ek bayraklar:

| Bayrak | İş |
|---|---|
| `--no-export` | FBX ve manifest yazmaz (deneme) |
| `--no-preview` | karo render'ı yapmaz; yörünge görüntüsü yine çizilir. Bu koşu 2–4 saniye sürer |
| `--no-verify` | yeniden içe alma denetimini atlar |
| `--debug-dir <klasör>` | kare başına tanı dosyası `<klip>.tani.json` ve karolar buraya yazılır |
| `--extra-frames 3,7,9` | büyük ek kareler (karo klasörüne) |
| `--grip-preview` | darbe karesinde el yakın çekimi: `<klip>_tutus_R.png` (çift silahta ve iki elli tutuşta `_L` de) |
| `--preview-weapon <silahId>` | aynı klibi başka bir silahla gösterir ve ölçer (tür katmanı denemesi); hiçbir şey dışa yazılmaz, çıktı adı `<klip>__<silahId>_*` |
| `--grip-check --weapon-id <silahId>` | klip üretmez: dinlenme pozunda, kollar önde, yalnız tutuşu çeker (`tutus_<silahId>_R.png`) ve parmak açılarını, kabzanın bileğe/ön kola uzaklığını verir |

Önizleme karoları repoya değil `--debug-dir` (verilmezse `D:/TempoBladeStudio/tmp/anim/kareler/<klip>/`) altına yazılır; repoya yalnız tabakalar girer.

Çıktılar:

- `Assets/_Project/Art/Animations/Hero/<klip>.fbx` ve `<klip>.move.json`
- `Docs/AssetStudio/onizleme/hamleler/<klip>/<klip>_oyun.png` (oyun kamerasına yakın açı, 8 kare), `_yan.png` (yandan, aynı kareler), `_yorunge.png` (solda üstten, sağda yandan bıçak ucu izi), `_tutus_R.png` (el yakın çekimi, 4 açı)
- `Docs/AssetStudio/onizleme/hamleler/tutus/tutus_<silahId>_<R|L>.png`: dinlenme pozundaki tutuş (4 açı: avuç içi, el sırtı, topuz ucundan, bıçak tarafından)

Karo şeridindeki 8 kare: başlangıç, kurulum ortası, darbe−2, darbe−1, darbe, etkin sonu, toparlanma ortası, son. Üst bant evreyi gösterir (gri kurulum, kırmızı etkin, camgöbeği toparlanma); sarı bant darbe karesidir. Yörünge görüntüsünde sarı yay mekanik vuruş alanıdır (`arcDegrees`, iç yarıçap 0,25, dış yarıçap `reach`), büyük sarı nokta darbe karesi, yeşil nokta başlangıç, ince beyaz çizgi kareler arası planlanan yoldur.

## Tutuş (sözleşme bölüm 3)

Soket yalnız iskeletin fiziksel noktalarından kurulur (`tb_rig.calibrate_sockets`, Unity'de `HeroWeaponSocket.MeasureSockets`): kabza avucu çapraz geçer, bıçak işaret parmağı tarafından çıkar, keskin kenar parmak köklerine (yumruğun vuruş yönüne) bakar. Eski `Hero_Sword` nesnesi tanıma girmez; önizlemede yalnız gizlenir. Üç sabit iki tarafta aynıdır: `GRIP_ALONG_PALM = 0,72`, `GRIP_PALM_OFFSET = 0,024 m`, `GRIP_DIAGONAL_DEG = 25°`.

Bu tutuşun hareket için anlamı:

- **Bıçak ön kolun uzantısı değildir.** Nötr bilekte bıçak ile ön kol arasında 69,5° vardır. Bilek serçe tarafına açıldıkça (en çok 45°) bu açı 25°'ye kadar iner. Savuruşun son kısmı bilekten gelir.
- **Kenar yönü kolu belirler.** Keskin kenar parmak köklerine baktığı için ön kol, bıçağın kestiği yönün karşısından gelir. Sağdan sola kesişte (forehand) darbe karesinde avuç yukarı bakar; soldan sağa kesişte (backhand) avuç aşağı bakar. İkisi de gerçek kenarla yapılır; eski tutuştaki "ters kenarla kes" çözümüne gerek kalmadı.
- **İki elli tutuşta** iki avuç birbirine bakar, sol el `GripOff` noktasındadır (Dikilitaş'ta kabzada 16 cm geride).

Yumruk (`tb_rig.fist_pose`) her klipte sabittir: dört parmak kabza ekseni etrafında, her boğum kabza silindirine değene kadar kıvrılır (yarıçap silah ağından ölçülür); başparmak karşı yönden dolanıp parmakların üstüne kapanır. Parmak açıları manifestte `fist` altındadır.

## Çözücü nasıl çalışır

1. **Kalibrasyon.** İki el soketi yukarıdaki tanımla hesaplanır ve el kemiğine göre sabit matris olarak tutulur. Sol soket sağın `x = 0` düzlemine göre aynasıdır. İkisi de manifestte `socket` altında yazılır.
2. **Silah çerçevesi.** Silah `.blend` dosyasından eklenir; çerçeve eksen adından değil `Grip`, `BladeBase`, `BladeTip`, `EdgeRef` noktalarından kurulur.
3. **Zaman çizelgesi.** Evre sınırları kareye yuvarlanır; darbe anı her zaman tam bir karedir.
4. **Bıçak yolu.** Tutuş noktası Catmull-Rom eğrisiyle, yön aynı eğrinin küresel karşılığıyla geçirilir. Anahtarlar arası hız `style` ile biçimlenir: `anticipation` darbeden önceki anahtarda bıçağı bekletir, `snap` darbeye girişi hızlandırır, `settle` dönüşü yumuşatır. `stop: "hard"` ise bıçak darbeden sonra `lockFrames` karede sabit hızla yerine gelir ve aniden durur. `stop: "soft"` ve `overshoot > 0` ise bıçak hedefini aşar ve sönerek geri gelir.
5. **Kenar yönü.** Kesiş penceresinde (varsayılan: darbeden önceki anahtardan etkin evre sonuna; `style.edgeFrom` / `edgeUntil` ile değişir) keskin kenar bıçağın açısal hız yönüne çevrilir. Pencere dışında kenar, kolların en rahat tuttuğu yöne döner.
6. **Bilek programı.** Kurulum anahtarında bilek başparmak tarafına kurulur (`wristCock`), darbede serçe tarafına açılır (`wristSnap`), duruşta `wristRest`'e döner. Çözücü ön kolu bu programa göre yerleştirir; ölçülen bükülme anatomik nötre göredir.
7. **Gövde.** Bıçak azimutu ve tutuş konumundan burulma, yatış ve kalça kayması türetilir; sinyaller zamanda yumuşatılır. Ağırlık aktarımı (`style.weight`): kurulumda kalça arka ayağa oturur, darbede öne ve aşağı yüklenir, toparlanmada geri gelir. Kollar hedefe rahat ulaşamıyorsa kalça kayar, gövde yatar, gerekiyorsa çömelir; yine yetmiyorsa tutuş noktası `gripSlack` yarıçapı içinde kaydırılır (bıçağın yönü değişmez).
8. **Ayaklar.** İki ayak yere kilitlidir. `mechanics.attackStep` varsa öndeki ayak kurulumda adım atar ve toparlanmanın sonunda geri döner.
9. **Kollar.** El soketi silaha göre sabittir; serbest tek derece dirseğin omuz–bilek ekseni etrafındaki açısıdır. Boş el (`style.offhand`) göğse göre bir denge pozundadır ve silah elinin yer değiştirmesine karşı gider (`style.balance`).
10. **Bütün klip üzerinde seçim.** Rahat kenar yönü (roll) ve dirsek açısı kare kare açgözlü seçilmez; ikisi de klibin tamamında dinamik programlamayla (Viterbi) seçilir. Açgözlü seçim iki rahat dal arasında tek karede sıçrayabiliyordu (dirsek 30–40 cm, burulma 100°+).
11. **Toparlanma poz-pozdur.** Etkin evre bittikten (ve varsa bekleme anahtarından) sonra silah tutan kolların eklem dönüşleri o karenin pozundan **ilk karenin pozuna** küresel ara değerle gider (`style.recovery: "fk"`, varsayılan). Bıçak yolu bunun sonucudur; toparlanmadaki `bladeKeys` yalnız gövde sinyallerini besler. Klip başladığı kol pozunda biter. İki elli tutuşta sağ kol poz-poz döner, sol el her karede yeniden `GripOff`'a çözülür. `"ik"` verilirse eski davranış (bıçak yolu sonuna kadar izlenir) geri gelir.
12. **Bake ve dışa aktarım.** 52 kemiğe kare başına dönüş, kalçaya konum anahtarı yazılır (30 fps). Armatür nesnesi sabittir, kök hareketi yoktur. FBX yazılırken sahne dinlenme pozu anahtarı taşıyan −1 karesinde durur; dosyadaki varsayılan poz `Hero.fbx` ile aynıdır.
13. **Denetim.** Yazılan FBX ve `Hero.fbx` aynı oturumda içe alınır: kemik sayısı, hiyerarşi, dinlenme pozu ve kare başına kemik dünya matrisleri karşılaştırılır. Sonuç manifestte `exportCheck` altındadır.

Ölçümler çözücünün niyetinden değil, bake sonrası Blender'ın değerlendirdiği gerçek kemik pozlarından hesaplanır. Silah önizlemede ve ölçümde oyundaki gibi sokete takılıdır. Toparlanmanın poz-poz karelerinde "plan" gerçek çerçeveyle güncellendiği için `gripErrorMax` orada bake sadakatini ölçer, bıçak yoluna uyumu değil.

## Kabul ölçütleri

Sayılar `SOZLESMELER.md` bölüm 4'tedir; `anim_factory.py` (`LIMIT_*`) ve `studio.py` (`MOVE_LIMITS`) aynı sayıları kullanır. Manifestte her ölçüt `acceptance[]` içinde `level` ile yazılır: `error` başarısızlıktır, `warn` uyarıdır, `info` bilgidir. `ok` yalnız `error` düzeyine bakar.

| Hareket sınıfı | Hareketler | Ölçüt |
|---|---|---|
| yatay | RTL, LTR, Spin | etkin evrede süpürme > `arcDegrees` × 0,70 |
| dikey | Overhead, Slam, Rising | kurulum sonu → etkin sonu yükseliş değişimi ≥ 70° ve darbe karesinde bıçak yataya ±20° (`arcDegrees` uygulanmaz) |
| saplama | Thrust, Lunge | etkin evrede tutuş noktası ≥ 0,25 m ileri (süpürme uygulanmaz) |

Hepsinde: darbe azimutu ±12°, uç hızı tepesi etkin evrede ya da hemen öncesinde, ayak kayması < 1 cm, tutuş hatası < 2 cm, gövdeyi kesen kare yok, bilek bükülmesi > 60° başarısız, > 45° uyarı, gerçek kenarın kesiş yönünde olmaması uyarı. Görsel erişim (kalça izdüşümünden bıçak ucuna yatay uzaklık) `mechanics.reach` ile yan yana raporlanır; bilgidir, zorlanmaz.

`studio.py inspect move <klip>` aynı ölçütleri `.move.json` üstünde uygular ve Unity hız çarpanını da denetler: `klip darbe anı / clamp(mechanics.impactTime, 0,04, 0,40)` değeri 0,75–8 içinde olmalıdır (`HeroAnimatorDriver` ile aynı formül).

## Tarif nasıl yazılır

Biçim ve isteğe bağlı alanların tablosu `SOZLESMELER.md` bölüm 4'tedir. Uygulamada dikkat edilecekler:

- **`grip` avuç ortasıdır** (kapalı yumruğun içi). Ön kol bıçağın devamı değil; bıçaktan kenar yönüne doğru 25–70° açıyla gelir. Bıçak ileri bakıyor ve sola kesiyorsa dirsek elin sağ gerisindedir; kolu uzatmak istiyorsan eli hedefe doğru değil, kesiş yönünün tersine doğru açık bırak.
- **Tutuş noktaları karakter uzayındadır, kalça ise hareket eder.** Adım ve ağırlık aktarımı kalçayı darbede 0,2–0,4 m ileri taşır. Darbe anahtarının `grip` ileri değeri kalçanın o andaki yerine göre düşünülmeli (kılıçta 0,5–0,7; büyük kılıçta 0,8 civarı), yoksa eller göğse yapışır.
- **Önce `--no-export --no-preview --debug-dir` ile dene.** `<klip>.tani.json` her kare için `wristR/L` (bilek bükülmesi) ve `foreTwistR/L` (ön kol burulması) verir. Bilek 45° altında kalmalı. Burulma tek karede 60°'den fazla değişiyorsa kol dal değiştiriyor demektir: o karenin tutuş noktasını değiştir.
- **Bir pozun rahat olup olmadığını tahmin etme, sor.** Verilen bıçak yönü ve kesiş yönü için kolun en rahat ettiği tutuş konumları taranabilir (bu çalışmada kullanılan tarama betiği `D:/TempoBladeStudio/tmp/grip/explore.py`; repoda değildir).
- **`timing` klibin kendi süresidir, `mechanics` oyunun saatidir.** `HeroAnimatorDriver` klibi `mechanics.impactTime` anına hizalar ve hızı 0,75–8 aralığına kıstırır; klibin tamamı aynı hızla oynar. Klip kurulumu `impactTime`'ın 1,3 katıysa klip oyunda 1,3 kat hızlanır. Daha sık örnekleme istiyorsan üç evreyi birlikte büyüt (Kırık Akor 1,667 kat: 9 / 5 / 17 kare).
- **Darbe anahtarı zorunludur** (`"at": "impact"`). Darbeden sonraki ilk anahtar kesişin bittiği yerdir.
- **Art arda iki anahtarın yönü 150°'den fazla ayrılmasın;** araya anahtar koy.
- **Tek ağızlı silahın oynayacağı her klipte `style.edge: "x"` ver.** `auto` kolun rahat ettiği kenarı seçer; tür katmanı klibini `--preview-weapon` ile tek ağızlı silahla da dene.

## Beş klibin son ölçümleri (2026-11-30)

| Klip | Kare / darbe | Sınıf ölçütü | Uç hızı tepesi | Bilek en çok | Burulma en çok | Görsel / mekanik erişim | FK toparlanma |
|---|---|---|---|---|---|---|---|
| `Hero_Sword_RTL_fayhatti` | 24 / 7 | süpürme 76° (> 70°) | kare 7 | 40,1° | 134° | 1,31 / 1,95 | kare 11'den |
| `Hero_Sword_RTL_kirikakor` | 31 / 9 | süpürme 107° (> 70°) | kare 8 | 43,9° | 136° | 1,38 / 1,95 | kare 16'dan |
| `Hero_Sword_LTR` | 24 / 7 | süpürme 78° (> 70°) | kare 7 | 43,2° | 138° | 1,24 / 1,95 | kare 13'ten |
| `Hero_Greatsword_Overhead_dikilitas` | 44 / 16 | yükseliş değişimi 114° (≥ 70°), darbede 8° (±20°), uç yüksekliği 1,24 m | kare 15 | 44,7° | 136° | 1,94 / 2,26 | kare 29'dan |
| `Hero_DualBlades_RTL_ikizkiymik` | 18 / 5 | süpürme 61° (> 49°) | kare 4 | 44,3° | 153° | 0,85 / 1,48 | kare 11'den |

Beş klipte de: başarısız ölçüt yok, uyarı yok; darbe azimutu sapması 0°, ayak kayması 0, tutuş hatası 0, gövdeyi kesen kare 0, gerçek kenar (+x) önde; yeniden içe alma denetimi geçti (52 kemik, hiyerarşi aynı, dinlenme ve animasyon sapması 0,01 mm altında). `Hero_Sword_LTR` tek ağızlı Kırık Akor'la da ölçüldü (`--preview-weapon sword_kirik_akor`): gerçek kenar önde, kenar hizası sapması 0°.

Kliplerin kimliği:

- **Fay Hattı**: 4 karelik sıkı kurulum, darbe çevresinde iki düz kiriş (tek çizgi; uç hızı tepesi 55 m/sn), darbeden iki kare sonra ani duruş; bıçak iki kare hiç kıpırdamaz, sonra toparlanır.
- **Kırık Akor**: kılıç sağ omuzda yüksek gardda başlar; kurulumda bıçak başın arkasından dolanır (kare 3'te uç gövde ekseninin 85 cm arkasında, ense hizasında), sağdan öne yuvarlak bir yayla iner, darbeden sonra sola-geriye taşar. Boş el geride dengeler.
- **Kılıç LTR (tür katmanı)**: ters el; bıçak gövdenin solunda kurulur, avuç aşağı bakarak sağa açılır, kol sağa uzanır.
- **Dikilitaş**: bıçak başın üstünden arkaya devrilir, eller öne çıkarken bıçak geç kalır, darbe karesinde hedef hizasındadır (uç 1,24 m), üç kare sonra yere 9 cm kala saplanır ve 10 kare bekler. İki el kabzada.
- **İkiz Kıymık**: iki bıçak yanlara açılır, bilekten kapanır, darbede önde X yapar (sağ bıçak −15°, sol bıçak +15°; sol bıçak 14 cm altta), birbirinin içinden geçip açılır.

## Bilinen sınırlar

1. **Ön kol burulması anatomik sınırın üstünde.** Çekiç tutuşunda forehand kesiş avuç yukarı (yaklaşık 90° dışa dönüş) biter; kesişin devamında çözücü 130–150° burulmaya çıkıyor. İnsan bileği burada tutuşu gevşetir ya da bileği devirir; çözücüde tutuş katıdır. Burulmanın yarısı ön kol kemiğine dağıtılır. Oyun kamerası mesafesinde görünmesi beklenmez, yakın çekimde ön kol ağı burulmuş görünür. Sözleşmede burulma ölçütü yoktur; manifestte `forearmTwistMax` olarak raporlanır.
2. **Bilek sınıra yakın çalışıyor.** Beş klipte en yüksek bükülme 40–45° arasındadır (uyarı eşiği 45°). Çözücünün maliyeti 37°'den sonra artar; daha fazla pay için tutuş noktası ya da kesiş derinliği değişmelidir.
3. **Görsel erişim mekanik erişimden kısa** ve zorlanmadı: kılıçta 1,24–1,38 / 1,95, çift bıçakta 0,85 / 1,48, büyük kılıçta 1,94 / 2,26. Çekiç tutuşunda kol tam uzanıp bıçak ileri bakamaz (bıçak–ön kol açısı en az 25°). Yay görseli ile bıçak ucu üst üste gelmez; hasar yetkisi prosedürel yaydadır.
4. **Kurulum kısa olduğu için vuruş 1–2 karede geçer.** Kılıçta bıçak darbe çevresinde kare başına 40–60° döner; yörünge görüntüsündeki düz kirişler bundandır. Oyun kareler arasını eklem dönüşlerini aradeğerleyerek doldurur.
5. **Toparlanmada bıçak yolu tarif edilmez.** Poz-poz dönüşte bıçak, tarifteki toparlanma anahtarlarından geçmez; gövdeyi kesip kesmediği ölçülür ama yol elle biçimlendirilemez (`style.recovery: "ik"` ile eski davranışa dönülür, o zaman dal sıçraması riski geri gelir).
6. **Kurulumda tek karelik dirsek geçişi kalabiliyor.** Kırık Akor'da bıçak başın arkasından yana gelirken (kare 5 → 6) dirsek yukarıdan aşağı iner ve burulma bir karede 54° değişir; Dikilitaş'ta kenar kesiş yönüne dönerken 46° (sağ kol, kare 10 → 11) ve 55° (sol kol, kare 13 → 14). Öteki üç klipte en büyük tek karelik değişim 37–53°. Hareketin doğası bu (atış benzeri), ama tek kareye sıkışıyor.
7. **İki elli tutuşta dirsekler içeride.** İki avuç tam paralel tutulduğu için başın üstünde dirsekler yana açılmaz, öne toplanır.
8. **`attackStep` kök hareketi değildir.** Kök sabittir; öndeki ayak `distance × stepVisual` kadar ileri adım atar ve toparlanmada geri döner. Oyun gövdeyi ayrıca ileri taşıdığı için ayak dünya uzayında bir miktar kayar. Kilitli ayak ölçümü kök uzayındadır.
9. **Ayaklar düz basar.** Topuk kalkması, parmak ucu dönüşü ve ağırlık aktarımında ayak yuvarlanması yok.
10. **Parmaklar klip boyunca sabittir.** Yumruk kabzayı sarar ama tutuş sıkılıp gevşemez; boş el yarı kapalı yumruktur.
11. **Başlangıç ve bitiş pozu:** silah kolları ilk karenin pozuna döner; en büyük kemik farkı 3–6° (gövde sinyallerinden ve iki elli tutuşta sol elin yeniden çözülmesinden).
12. **Penetrasyon denetimi kabadır.** Gövde, baş ve bacaklar için kapsül kullanılır; kollar, boynuzlar ve palto etekleri denetlenmez. İki bıçağın birbirine değmesi de denetlenmez (İkiz Kıymık'ta bıçaklar 14 cm yükseklik farkıyla geçirilir).
13. **Tek ağız görsel olarak doğrulanmadı.** `Hero_Sword_LTR` Kırık Akor'la ölçümde gerçek kenarla kesiyor; oyun açısı tabakasında bıçak profili hangi kenarın önde olduğunu seçtirecek kadar büyük değil.
14. **Unity tarafı doğrulanmadı.** Klipler Blender içinde yeniden içe alınarak denetlendi. `HeroWeaponSocket.MeasureSockets` yeni tanımla derleniyor ve aynı tanım Blender'da `Hero.fbx` üstünde aynı soketi veriyor (fark 0), ama Unity'de çalıştırılmadı: Humanoid eşlemesi, katalogdaki soketlerin yeniden ölçülmesi, silahın eldeki görünümü ve oyun içi oynatma ayrıca denenmelidir. Katalogda eski soket ölçüsü duruyorsa köprü yeniden çalıştırılana kadar silah eski yerinde görünür.
