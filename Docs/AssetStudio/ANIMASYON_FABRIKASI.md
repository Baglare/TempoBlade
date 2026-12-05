# Animasyon Fabrikası V2 ("önce bıçak, gövde gerçek hareketten")

Durum: 2026-12-01. Sözleşmeler: `V2_SOZLESMESI.md` (özellikle 4b), `SOZLESMELER.md` bölüm 3 ve 4. Kliplerin güncel ölçümleri bu belgede tutulmaz; her klibin yanındaki `<klip>.move.json` dosyasındadır (`metrics`, `acceptance`).

Bıçak hâlâ tarifin merkezidir: darbe karesinde nereye baktığı ve ne zaman vurduğu oyun verisinden gelir. V1 bütün gövdeyi bıçaktan türetiyordu ve kukla gibi duruyordu. V2'de kalça, omurga, baş ve (varsa) kollar gerçek bir insan hareketinden gelir; tarif onu zamanda büker, karakter katmanı ekler ve bıçağı ölçülü bir sapmayla yerine oturtur.

## V1 ve V2 ayrıdır

| Ne | V1 (checkpoint `1b6e93c`, değişmez) | V2 (yalnız dilim) |
|---|---|---|
| klip ve manifest | `Art/Animations/Hero/` | `Art/Animations/AstralV2/Hero/`, `AstralV2/Enemy/` |
| kahraman tarifleri | `specs/moves/*.json` | `specs/moves/astral/` |
| öteki tarifler | yok | `specs/moves/enemies/`, `specs/stances/`, `specs/stances/enemies/` |
| silah `.blend` | `D:/TempoBladeStudio/work/weapons_v1` | `D:/TempoBladeStudio/work/weapons` |
| kütüphane | `Resources/CombatAnimationLibrary.asset` | dilimin kendi kütüphanesi (`AstralSlice/` altında) |

`--out-dir` verilmezse V2 klibi adına göre `AstralV2/Hero` ya da `AstralV2/Enemy` altına yazılır. V2 klibini bir V1 animasyon klasörüne yazmak reddedilir (denendi). `studio.py move build` klibi önce geçici klasöre üretip sonra kendisi kopyaladığı için bu korumanın dışındadır; V2 tarifleriyle kullanılmaz.

## Dosyalar

| Dosya | İş |
|---|---|
| `blender/anim_factory.py` | komut satırı. `"solver": 2` ve `tb.stance/1` V2'ye, öteki tarifler V1 çözücüsüne gider |
| `blender/anim_donor.py` | donörü okur ve kahraman iskeletine aktarır |
| `blender/anim_body.py` | çözücü: gövde, ayak, anatomik kol, köprü |
| `blender/anim_v2.py` | ölçüm, kabul, manifest, dışa aktarım |
| `blender/anim_character.py` | V2 düşmanın kendi silahı ve kalkanı: tutuş parçası, gerçek ağ kesişimi, kalkan yönü, eski iskelet zinciri |
| `blender/anim_blend.py`, `blender/gait_sync.py` | adım karışımında ayak kaymasını ölçer; `GaitSync.cs`'in Python portu |
| `blender/anim_view.py` | MP4 ve yoğun kare tabakası |
| `blender/anim_scene.py` | geçiş dizileri ve iki karakterli çarpışma |
| `specs/moves/donors/donors.json` | donör kaydı ve lisansları |
| `specs/sequences/*.json`, `specs/clash/*.json` | geçiş dizileri ve çarpışma çiftleri |

## Çalıştırma

Depo kökünden. Blender sıradan ve `--factory-startup` ile açılır; `hero_esik.blend` kaydedilmez.

```
py -3 Tools/AssetStudio/slot.py blender -- D:/SteamLibrary/steamapps/common/Blender/blender.exe -b --factory-startup ^
  ArtSource/Hero/hero_esik.blend --python Tools/AssetStudio/blender/anim_factory.py -- ^
  --specs "Tools/AssetStudio/specs/moves/astral/*.json,Tools/AssetStudio/specs/stances/*.json" ^
  --weapons-dir D:/TempoBladeStudio/work/weapons ^
  --preview-root Docs/AssetStudio/onizleme/hamleler --tile 200 --tiles 32 ^
  --model Assets/_Project/Art/Generated/Characters/hero_esik/hero_esik.fbx
```

| Bayrak | İş |
|---|---|
| `--specs` | tek süreçte birden çok tarif (virgülle ayrılmış yol ya da kalıp). Tek tarif için `--spec` |
| `--no-export` | FBX ve manifest yazmaz (deneme) |
| `--no-preview`, `--no-video` | çizim yapmaz / yalnız tabaka üretir |
| `--views on,oyun,yan,arka`, `--tile`, `--tiles` | kameralar, karo boyu, tabakadaki en çok karo |
| `--preview-root` | önizleme `<kök>/<klip>/` altına gider |
| `--model` | önizlemede başka bir karakter. Model kendi iskeletiyle oynar; modül ve dokular `<id>.char.json`'dan seçilir. Klip verisini etkilemez |
| `--preview-weapon` | klibi başka bir silahla çözer ve ölçer; dışa yazmaz |
| `--sequence <tb.sequence/1>`, `--clash <tb.clash/1>` | geçiş filmi / çarpışma ölçümü ve filmi |

Son satır `TB_RESULT {json}` olur. Varsayılan görünümlerle her klip için `<klip>_on_yogun.jpg`, `<klip>_oyun_yogun.jpg` ve iki MP4 yazılır. Karonun üst bandı evreyi, sarı bant darbe karesini, alttaki mor çubuk bıçak ucu hızını, turuncu çubuk ön kol burulmasını gösterir. `oyun` görünümü yere 37,5° bakar.

## Çözücü nasıl çalışır

1. **Donör ve aktarma.** Kemik dönüşleri dinlenme pozuna göre dünya dönüşü olarak aktarılır. Kol ve bacakta kemik yönü ile eklem ekseni, elde avuç çerçevesi hizalanır. Donör 30 fps okunur ve bacak oranıyla ölçeklenir. `mirror` hareketi sağ-sol çevirir.
2. **Zaman bükme.** `donor.warp` klip anlarını donör karelerine bağlar (monoton eğri); donörün darbesi oyunun darbe karesine oturur.
3. **Katmanlar.** `layers` kalça kayması, kalça ve göğüs dönüşü ile baş için anahtar verir. `style.chain` kalçayı göğüsten, göğsü kollardan önce açar. Baş `style.gaze` kadar ileri bakar.
4. **Momentum (`style.carry`).** Darbedeki kalça ve göğüs hızının, klibin zaten sürdürmediği kısmı sönerek devam eder: kalça süzülür, omuzlar geç yerleşir. Sert duruşta yalnız bıçak kilitlenir, gövde durmaz.
5. **Ayaklar.** Konum, ayağın top noktasıdır. Ayak yerde kilitli, `world` (oyun gövdeyi ilerletirken dünyada sabit), `drag` (parmak ucu yerde sürüklenir) ya da adımdadır. Havadaki adım 0,15–0,22 sn sürer; ayak önce yerde bekler. Klip `leap` değilse adımlar sıraya konur, biri basmadan öteki kalkmaz. Bacak yetişmezse önce topuk kalkar, sonra kalça iner. Koşuda temas kareleri donörden bulunur ve top noktası tam adım hızıyla geri gider (`strideSpeed`).
   - **Sprint (`gait`).** Koşu donörü istenen zemin hızına göre yeniden kurulur: her bacağın zamanı ayrı bükülür, basma kısalır, uçuş uzar. Basmanın ortası yerinde kalır; bu yüzden koşu, sprint ve hızlı sprint aynı evrededir ve çalışma anında karıştırılır.
   - **Yürüyüş (`walk`).** Ayak yolu doğrudan hesaplanır. Basma payı tam %50'dir: bir ayağın kalktığı kare ötekinin bastığı karedir. Böylece olay sırası koşuyla aynı olur. Sol basmanın ortası koşuyla aynı evrededir. Kalkış ve basışta ayak önce zeminle eşit hızda kalıp yükselir, sonra hızlanır. Koşu ve sprintte aynı kural pencerenin bir kare dışında uygulanır; sprintler 120 fps'tir.
6. **Kollar.** 9 serbestlik vardır: köprü 2, omuz 3, dirsek 1, burulma 1, bilek 2. Yalnız bıçak anahtarlarında çözülür (Levenberg–Marquardt, çok başlangıç). Çözüm dalı bütün anahtarlar birlikte dinamik programlamayla seçilir.
7. **Anahtarlar arası.** Geçiş eklem uzayındadır, kare kare IK yoktur. Donör kolu kullanılıyorsa çözüm donörden sapma olarak saklanır ve yumuşak yayılır; yay ve ivme gerçek hareketten kalır.
   - **Kalkan (`face`).** Kalkan sol ön kola sabittir. Nesne döndürülmez: omuz, dirsek ve ön kol, anatomik sınırlar içinde, manifestteki `shieldFrames` yönlerini istenen yöne ve dike getirecek biçimde çözülür. Yalnız anahtarlarda çözülür, denetim her karededir.
8. **Köprü (`startFrom`, `endAt`).** Klip, bağlandığı durumun pozundan ve hızından başlar; bu fark vuruştan önce söner. Klip duruş pozunda biter. Saldırı zinciri gerçek kombodur: sonraki adım, önceki klibin `windup + active + 0,6 × recovery` anına bağlanır. O an sürücünün klibi bıraktığı 0,86'dan sonraysa adım duruştan başlar. Ayaklar da önceki adımın konumundan devam eder.
9. **İki elli tutuş.** Sol el her karede `GripOff` noktasına, önceki kareden sürekli çözülür ve köprü pozlarına çekilir.
10. **Zemin koruması.** Bıçak ucu 3 cm'nin altına inecekse üst kol, zamanda yumuşatılmış bir açıyla kalkar.
11. **Dışa aktarım.** Klip 52 kemiğe yazılır, aynı oturumda yeniden içe alınıp `Hero.fbx` iskeletiyle karşılaştırılır (`exportCheck`).

## Kabul ölçütleri

Sayılar `anim_v2.py` içindeki `LIMITS` ve `anim_body.py` başındaki sabitlerdir. `error` düzeyi klibi başarısız yapar.

| Ölçüt | Sınır | Düzey |
|---|---|---|
| ön kol burulması | 85° | error |
| dirseğin omuz–bilek ekseni çevresinde kare başına (60 fps) dönmesi | 30° / 20° | error / warn |
| bilek bükülmesi (iki eksen birlikte) | 60° / 46° | error / warn |
| **donma:** saldırıda darbeden, çarpışmada `contactAt` anından klibin %86'sına kadar kalça 0,12 ve omuzlar 0,18 m/sn'nin birlikte altında kalamaz | 3 kare | error |
| **yavaş tutma:** toparlanmada poz yerinde kalır | hafif 0,22, orta ve ağır 0,28 (toparlanmaya oranı) | warn |
| düşmanın silahı ile gövdesi ya da kalkanı kesişir (gerçek ağ) | 3 cm / 1,2 cm | error / warn |
| kalkan ile gövde kesişir (gerçek ağ) | 1,2 cm | warn |
| **kalkan, her karede:** üstünün dikeyden / yüzünün önden yatay sapması (`hit` ve `stagger` yalnız uyarı) | 30° / 60° | error |
| kalkan, `face` istenen anda istenen yönden sapma | 40° | error |
| eski iskelet zinciri benzetiminden sonra ek kalkan sapması / ayak yüksekliği farkı | 3° / 2 cm | error |
| **köprü:** klip başı ve sonu, bağlı olduğu pozla aynı | 5°, kalça 1 cm | error |
| **temas bulundu** | koşuda ayak başına 6 kare, sprintte 4, ötekilerde 2 | error |
| temas eden ayak hedefine ulaşıyor / top noktası yerde | 1,2 cm / 1,5 cm | error |
| ayak kayması (kilitli ayak) | 1 cm, koşuda 2 cm | error |
| iki ayak birden havada (`leap` değilse; koşuya uygulanmaz) | 0 kare | error |
| temas eden bacağın dikeyle açısı (koşuya uygulanmaz) | 62° / 56° | error / warn |
| gövde merkezi destek çokgeninde: klip sonunda / hareket sırasında | 2 cm / 14 cm | error / warn |
| tutuş hatası (iki el) | 2 cm | error |
| bıçak gövdeyi ya da bacağı, balçak gövdeyi, başı ya da önkolu kesmez; uç yere girmez | 0 kare, 0 m | error |
| çift silahta iki silah arası (bıçak ve balçak) | 1,2 cm | error |
| Unity hız çarpanı (klip darbe anı / `impactTime`) | 0,90–1,15 | error |
| darbe azimutu; yatayda süpürme; dikeyde iniş ve darbe hizası; saplamada ilerleme; uç hızının tepesi | `SOZLESMELER.md` bölüm 4 | error |
| kalkan darbesi (Bash): sol elin ilerlemesi ve hız tepesi | 0,25 m; darbe çevresi | error |
| döngü dikişi | 1° | error |
| çarpışma kilidinde bıçaklar arası boşluk | 6 cm | error |
| el, üst kol ve göğüs açısal hızı; dikişte hız sıçraması | `LIMITS` | warn |

- **Boş ölçüm geçmez.** Temas bulunamazsa `footSlideMax` 0 değil `null` olur; `contactFound` ve `footSlide` "TEMAS BULUNAMADI" hatası verir. Temas listesi boşaltılarak sınandı.
- **Donma eşiği kameradan gelir.** Oyun ölçeğinde 0,15 m/sn karede 0,2 pikseldir ve gözle durmuş görünür. İlk sürümdeki Fay Hattı RTL klibi bu ölçütle 15. kareden başlayan 11 kare donma verir ve başarısız olur. Gövde kısa aralıkta ileri geri titriyorsa bu ölçüt onu yakalamaz. İlk Clash_Bind kilidi böyleydi: ölçütü geçti, gözle donmuş görünüyordu.
- **Yavaş tutma iki ölçüttür.** Gövde (0,35 m/sn) ve bıçak ucu (0,9 m/sn) birlikte yavaştır ya da kalça, omuzlar, baş ve uç küçük bir hacmin dışına çıkmaz (`holdDiameter`). Yalnız hıza bakan ilk sürüm her klipte 0,0 verdi, yani boştu: Dikilitaş'ta uç 0,4–1,0 m/sn ile ileri geri oynuyor ama poz yer değiştirmiyordu. Clash_Bind de aynı nedenle kaçmıştı. **Eşikler az sayıda örneğe göre ayarlandı:** yavaş bulunan Dikilitaş 0,317, Overhead_kirikakor 0,319 ve Fay RTL 0,382; beğenilen Kırık Akor RTL 0,235 ve Greatsword_RTL 0,255. Ağır sınıfın sınırı bu yüzden 0,36'dan 0,28'e indirildi. Bağımsız bir doğrulama değildir.
- **Gerçek ağ kesişimi** iki karede bir, deri bağlanmış ağlarla ölçülür. Pelerin, etek ve öteki yumuşak parçalar hariçtir; derinlik köşe temelli bir yaklaşıktır.
- **Eski iskelet zinciri bir benzetimdir.** Oyunda klip önce Humanoid ile eski modele, oradan `FollowLive` ile V2 iskeletine geçer. İkinci adım C# formülüyle aynıdır. Birinci adım için iki varsayım denenir (uzuv yönü korunur / dinlenmeye göre dönüş aynen kopyalanır), kötüsü raporlanır. Birinci varsayımda zincir cebirsel olarak birimdir ve fark sıfır çıkar; tek başına kanıt değildir. `hipsRatio` ve dinlenme açıları Unity ölçümüyle aynı çıktı. Kas uzayı ve `humanScale` modellenmez; kalkan yönü Unity'de ayrıca ölçülmelidir.
- **Destek çokgeni**, yerdeki ayakların topuk, top ve parmak noktalarından kurulur. Adımdaki ayağın 0,24 sn içinde basacağı nokta da destektir. Ayaklardan ikisi de havadaysa ölçülmez.
- **Balçak**, silah ağında kabza çevresindeki 12 yönün en dıştaki köşeleriyle temsil edilir; tek taraflı balçak da görülür.
- **V1 ile doğrudan karşılaştırılmayan iki ölçüm:** `elevationSwing` baş üstünden geçişi sürekli sayar, `gripAdvanceInActive` etkin evredeki en büyük ilerlemeyi alır. Eski tanımlar sırasıyla iki açının farkı ve son karedeki değerdi.
- Gövde merkezi birkaç kemiğin ağırlıklı ortalamasıdır, gövde kapsülleri kabadır. Kumaşla kesişme ölçülmez.

## Ajan akışı: istekten klibe

1. **Mekaniği oku.** Süre ve hareketler `WeaponComboDefaults`, `WeaponArchetypeDefaults` ve `WeaponSO`'dan, düşmanda `EnemyMoveLibrary`'den gelir. Kahramanda `impactTime = windupTime × windupMultiplier + impactLead + sweepDuration / 2`, düşmanda uyarı süresidir. `timing.windup` buna eşittir. Oyun verisi değişmez. Klibin toparlanması mekanikten uzun olabilir; sürücü, oyuncu hareket edince klibi bırakır.
2. **Donör seç.** Donörü kahramanda kare kare çizip bıçağın azimut ve yükselişini çıkar. Kurulum, darbe ve takip karelerini `warp`'a yaz.
3. **Karakteri kur:** zamanlama (`warp`), gövde (`layers`), bıçağın darbe dışındaki yolu (`bladeKeys`). Darbe anahtarı zorunludur; `"free": true` anahtarı donöre bırakır.
4. **Zinciri bağla:** `startFrom` (önceki adım ya da duruş) ve `endAt` (duruş).
5. **Dene:** `--no-export --no-preview`. `keySolve` içinde `cost` ya da `gripMiss` yüksekse hedef poz anatomik değildir. `wp` değerini düşür ya da tutuş noktasını değiştir; sınırları gevşetme.
6. **Yoğun tabakayı aç**, pozları sırayla incele, referanslarla (`an-01`–`an-04`) karşılaştır. Ölçümleri geçen ama kötü görünen klip kabul edilmez. Gözle görülen kusuru denetim yakalamıyorsa önce denetimi düzelt ve eski kusurlu klipte sına.
7. **Geçiş dizisine bak** (`--sequence`), sonra videosuyla üret. Manifestte `ok` ve `exportCheck.ok` doğru olmalıdır.

Referans hareket de `mixamorig:` kemik adları ve T-poz dinlenmeyle donör olarak eklenir. BVH okuma yolu yazıldı ama gerçek dosyayla denenmedi.

## Donör kaydı ve lisans

`donors.json` her donörün dosyasını, kaynağını, lisansını ve `allowed` alanını tutar. `license` boşsa ya da `allowed` doğru değilse yükleme hata verir. Bütün donörler projedeki Mixamo klipleridir: oyun içinde kullanım serbest, ham dosyanın yeniden dağıtılması ve yapay zekâ eğitiminde kullanılması yasaktır. Metinden hareket üretimi (Kimodo) kullanılmadı. Üretici raporuna göre bilek 6–15 cm, dirsek 10–26 cm sapıyor ve koşuda eller göğüste birleşiyor. Yalnız kalça ve bacaklar da denendi: `kosu35` koşunun, `kosu50` sprintin altına kondu. Ayak kayması ve dikiş iki tarafta da sınırın içindeydi, ama yan tabakada Kimodo bacaklarının dizi daha alçak, adımı daha kısa, salınan ayağı yere daha yakındı. Daha iyi olmadığı için bırakıldı; verisi depoya ve donör kaydına girmedi.

## Tarif alanları (V2 ekleri)

| Alan | Anlam |
|---|---|
| `solver`, `leap` | `2`; `leap: true` iki ayağın havada olmasına izin verir (sıçrayış, atılma) |
| `startFrom`, `endAt` | `{"clip", "at"}`; `at` saniyedir |
| `donor` | `clip`, `warp` ya da `range`, `hips` (üç eksende çarpan), `hipsOffset`, `body` (0–1), `arms` (`RL`, `R`, `L`, boş), `mirror`, `strip` (`linear` koşu, `start` başlangıç konumu) |
| `layers[]` | `hips` [sağ, ileri, yukarı] m; `hipRot`, `chest` [dönüş, yana, öne]°; `head` [dönüş, eğim]° |
| `feet[]` | `L`, `R`: top noktası [sağ, ileri, açı°, topuk°]; `liftL/R`, `worldL/R`, `dragL/R`. Hiç verilmezse ayak donörden gelir |
| `bladeKeys[]`, `offKeys[]` | V1 alanlarına ek: `free`, ağırlıklar (`wp`, `wz`, `edge`), `flow` (0 dur, 1 geç, >1 hızlanarak geç), `space: "chest"`, `follow` |
| `offHand[]` | boş elin ya da kalkan elinin tutuş noktaları; `face: [azimut, yükseliş]` kalkan yüzünün yönü, `wf` ağırlığı |
| `walk` | `{speed, L/R: [sağ, açı, merkez], lift, heel, hover}` ve gövde: `sway`, `bob`, `surge`, `hipYaw`, `hipRoll`, `chestYaw`, `chestRoll`, `nod`. Döngü ve çift kare sayısı gerekir |
| `character` | V2 düşmanın kimliği (`enemy_*`). `weaponId` yerine geçer; silah, kalkan ve ölçek karakterden gelir. `enemy_shade` yalnız sağ elinde tek hançer taşır |
| `weightClass` | `light`, `medium`, `heavy`; verilmezse silah ve düşman türünden çıkar |
| `gait` | `{speed, contact, center, lift, ampMax}`: zemin hızı (m/sn), basma süresi (sn), basma merkezi (m), salınım kaldırması (m), adım büyütme sınırı |
| `lead` | `off`: vuran bıçak sol eldekidir, ölçüm ondan yapılır |
| `style` | `chain`, `carry`, `gaze`, `gazePitch`, `armLag`, `rootComp`, `breath`, `refWeight`, `edge` |
| `setFallback` | Düşman setinin yedeği (ör. `Boss`): sette olmayan duruş, savunma, tepki ve saldırı yedek setten gelir. Bir türün bütün tariflerinde aynı olmalı; köprü yedek seti `AstralEnemySet_<tür>`'den bağlar, bulamazsa hata verir |
| `variants[]` | Aynı klibin ek saldırı kaydı: `{attackId, fromWindup}`. Klip, hazırlığın `fromWindup` oranından (0–0,9) başlar; sürücü kalan hazırlığı uyarıya sığdırır. Örnek: Örs'ün hafif darbesi çekiç klibinin omuz aşamasından iner |
| `startFrom`/`endAt` karakteri | Köprü klibi, köprüyü kuran tarifin `character` gövdesiyle çözülür (oyunda o karakter aynı klibi kendi gövdesiyle oynar) |
| `tb.stance/1` | `kind` (`idle`, `run`, `walk`, `walkFast`, `sprint`, `sprintFast`, `parry`, `dash`, `hit`, `guard`, `stagger`, `clash`, `phaseShift`), `timing {length, fps, loop}`, `contactAt`, `reaction`; anahtarlarda `at` 0–1 oranıdır. Manifestte `contacts {L, R: [[ilk, son]]}` tam temas pencereleridir (döngü başına saran pencerede ilk > son); `bothFeetAirFrames` yalnız ilk 12 kareyi yazar, temas hesabında kullanılmaz |

## Unity tarafı

**Kapı:** `HeroAnimatorDriver.StanceLayerActive = StanceLayerEnabled && AstralSlice.Active`. Anahtar varsayılan olarak kapalıdır ve her Play'de sıfırlanır. `CombatAnimationLibrarySO.SliceOverride` yalnız `AstralSlice.Active` iken ortak kütüphanenin yerine geçer.

**Kapalı kapıda V1 davranışı** kod karşılaştırmasıyla incelendi, oyunda denenmedi:

- Set ve kütüphanenin V1 seçim kodundan satır silinmedi; yalnız `stances` listesi, `FindStance` ve `SliceOverride` eklendi. Ortak setlerde liste boştur. Unity bu asset'leri yeniden kaydederse dosyaya boş `stances` alanı yazılabilir.
- Sürücülerde değişen her satır, kapı kapalıyken eski çağrıya ve eski sayılara düşer. `SuspendStance` katman hiç kurulmadıysa hiçbir şey yapmaz. Harman kapı kapanınca kemiklere dokunmaz.
- `HeroAnimationImporter` yalnız `AstralV2/` yolunu ekler. V1 yol koşulları ve sürüm numarası aynıdır.

**Kapı açıkken:**

- **Duruşlar:** `CombatAnimationSetSO.stances[]` → `kind`, `weaponKey` (boşsa türün geneli), `clip`, `speed`, `strideSpeed`. Kayıtta manifestteki **`strideSpeedScaled`** kullanılır (`strideSpeed × unityScale`), yoksa ayak kayar. Kahraman duruşları yalnız Asset Studio silahı takılıyken oynar.
- **Zemin hızı:** Kapı açıkken duruş katmanına oyun düzlemindeki hız değil 3B zemin hızı verilir: `sqrt(vx² + (vy / sin 35°)²)`. Mekanik ve Animator'ın `Speed` parametresi değişmez.
- **Adımlar (`SetGaits`, `GaitSync`):** Sette `Walk`, `WalkFast`, `Sprint` ya da `SprintFast` varsa çalışır; yalnız `Run` varsa eski formül (0,55–1,9) kalır. V1 setlerinde duruş listesi boştur.
  - **Evre:** Sol basış, sol kalkış, sağ basış ve sağ kalkış bütün kliplerde aynı ana getirilir. Basma bölümünün süresi, ayak zeminle eşit hızda kalacak biçimde hızdan bulunur. Pencereler kayıttaki `contactLeft` ve `contactRight` alanlarından gelir: manifestteki `contacts / frameCount`. **Birinin penceresi boşsa ya da sıraya uymazsa bütün takım tek doğrusal evreye düşer** (`GaitSync.Synced = false`) ve ara ağırlıklarda ayak daha çok kayar.
  - **Hız:** Her hızda tek klip oynar, farkı oynatma hızı karşılar. Klip, iki hızın geometrik ortasında (±%4 histerezisle) 0,35 sn'de değişir. Eklem karışımı doğrusal olmadığı için iki klip arasında sürekli durulmaz.
  - **Yavaşlarken:** En yavaş klip yürüyüşse oynatma 0,3'e, koşuysa 0,55'e kadar iner. Daha yavaşta beklemeyle karışıp adım küçülür (en az 0,45 ağırlık) ve ayak sürter. 0,10–0,25 m/sn arasında beklemeye geçilir. Üst sınır en hızlı klipte 1,25'tir; üstünde ayak kayar.
- **Adımların Blender ölçümü** (`anim_blend.py`; üretilen FBX'ler, yerel eklem karışımı; **Unity'nin kas uzayı değildir**). Ölçülen nokta `ToeBase` kemiğinin **başıdır** (ayak topu eklemi; kemiğin ucu ya da taban köşesi değil). Ayak, bu nokta **kemiğin dinlenme yüksekliğinin** en çok 1,5 cm üstündeyken basıyor sayılır. Eşik zeminden ölçülmez: dinlenme yüksekliği 2,85 cm × ölçektir, üst sınır Warden 4,92, Duelist 4,49, Melee 4,35, Assassin 4,21 cm olur. Sınırlar medyan 0,10 ve p95 0,35 m/sn; basan ayak bulunamazsa değer `null` olur ve ölçüm başarısız sayılır (negatif eşikle sınandı). Port C# çıktısıyla karşılaştırıldı: 3000 karede fark en çok 3·10⁻⁵.
  - Sabit ağırlıkta (0, 0,125, 0,25, 0,375, 0,5, 0,75, 1) aynı FBX'lerle eski doğrusal evrede 43/84, yeni eşitleyicide 64/84 ölçüm geçti. Kahraman 21/42'den **42/42**'ye çıktı. Kılıç Run–Sprint 0,25'te p95 0,818'den 0,105'e, Sprint–SprintFast 0,25'te 1,426'dan 0,129'a indi. Walk–WalkFast her ağırlıkta geçiyor.
  - **Geçmeyen 20 ölçüm** Walk ya da WalkFast ile Run arasındaki ara ağırlıklardır: medyan 0,05–0,30, p95 0,45–1,50. Assassin'de 0,25 ve üstünde medyan eski yöntemden kötüdür. Sürücü bu ağırlıklarda durmaz, yalnız geçerken uğrar.
  - **Geçişin kendisi (0,35 sn, 12 evre, iki yön) de çoğunlukla sınırı aşar.** Medyan / p95: Warden Walk–WalkFast 0,04 / 0,06 (geçer); kahraman Run–Sprint 0,10–0,12 / 0,18–0,21, Sprint–SprintFast 0,27–0,34 / 0,46–0,59; Duelist Walk–WalkFast 0,16 / 0,20; koşuya geçişte Melee 0,12–0,15 / 0,70–0,71, Warden 0,15–0,26 / 0,83–0,94, Assassin 0,21–0,27 / 0,87–1,10, Duelist 0,45–0,49 / 1,09–1,25.
  - **Kararlı hızda sınırın içinde:** ölçülen hızlarda Warden 0,47–4,73, Duelist 0,50–5,12, Melee 0,69–4,88, Assassin 0,84–5,37, kahraman 2,47–13,99 m/sn. Bunların altında bekleme karışımı, üstünde 1,25 sınırı ayağı kaydırır. Yürüyüşün 0,8–1,25 oynatma hedefi daha dardır: Warden 1,28–2,0, Duelist 1,36–2,13, Melee 2,24–3,5, Assassin 2,32–3,63 m/sn; daha yavaşta ayak kaymaz ama ritim ağırlaşır. WalkFast Warden'da 2,6, Duelist'te 2,8 m/sn'dir.
- **Hızlar (slice, t3i; 24 karelik pencere, duran kareler dahil):** Kahraman T0 6,00 / 8,53 / 10,46, sabit T3 9,00 / 12,79 / 15,69 m/sn (yatay / çapraz / dikey). Klip hedefleri olan 7,2 ve 12,6 eski kare medyanlarından gelmişti; bunlar 1,2 kat şişkindi. 18,8 m/sn gerçek hız değildir.
  - Klipler yeniden üretilmedi. `gait_sync` hesabına göre T0–T3'teki 12 hızın 11'inde oynatma 0,83–1,25'tir. T0 ve T3 hızları ölçüldü; T1 ve T2 kademe çarpanıyla hesaplandı. T3 dikey tam sınırdadır (1,25). **İstisna T1 çapraz, 9,38 m/sn:** gelinen yöne göre Sprint 1,30 ya da SprintFast 0,74. Perk çarpanı katılmadı; üst uç 15,75 m/sn'dir.
  - Düşmanların klip başına **ortalaması** dur-kalkları da içerir, sürekli yürüme hızı değildir: Walk Warden 1,23, Duelist 1,28, Melee 2,02, Assassin 1,96; WalkFast Warden 2,44, Duelist 2,65 m/sn. Walk ortalamaları 0,8 oynatmanın biraz altına düşer (0,68–0,77). 5/6 oranı düşmanlarda kanıtlanmadı, sürekli yürüme hızı açık konudur.
- **Unity'de ayak kayması kabulü geçmedi (slice, t3i, kararlı adım, bilek kemiği; medyan / p95 m/sn).** Altı karelik net: Warden 0,33 / 3,65, Duelist 0,45 / 3,90, Melee 0,72 / 3,82, Assassin 1,03 / 3,85. Kare başı sonuçlardan düşüktür ama fizik sıçraması tek etken değildir, kalan kayma açıklanmadı. Bilek, topuk kalkarken ayak topu sabitken de yer değiştirir. İlk `ToeBase` denemesi bu belgedeki eşik zeminden sanıldığı için neredeyse hiç pencere bulmadı; doğru eşikle t3k'de yeniden ölçüldü ve kabul yine geçmedi. Dönmeyen kararlı adımda yükseklik tanımıyla kare başı medyan / p95: Warden 0,59 / 2,48 (n=57), Duelist 0,83 / 3,24, Melee 0,94 / 3,38, Assassin 0,98 / 5,16 m/sn. 6 karelik net: Duelist 0,42 / 1,34, Melee 0,58 / 1,56, Assassin 0,48 / 2,96; Warden'ın 4 penceresi hükme yetmez.
  - Slice'ın varsayılan kapalı görsel kök yumuşatması kontrollü koşuda bilek kaymasını azalttı (60 fps: D 1,52'den 0,20'ye, W 3,09'dan 1,04 m/sn'ye, satır başına n=8–9). Klip kabulü değildir, gerçek dövüşte denenmedi; görsel en çok 0,11–0,12 m geride kalır. Varsayılanı kullanıcı seçer. Prefab'ların `m_Interpolate` ayarına dokunulmadı.
- **Düşmanın zemin hızı (`GroundSpeedEstimator`):** Yalnız kapı açıkken duruş katmanını sürer. Hız her `FixedUpdate`'te, gövde konumunun değişimi fizik adımının süresine bölünerek bulunur. Eski hesap görüntü karesinin `deltaTime`'ını kullanıyordu. `linearVelocity` kullanılmaz: knockback, Clash itmesi ve seçkin Assassin'in iki atılması konumu doğrudan `Transform`'a yazar. `smoothedSpeed` ve `SpeedId` hesabı değişmedi.
  - Karede sıfır, bir ya da çok fizik adımı ve zaman ölçeği sonucu bozmaz; oyun zamanı durunca son değer kalır. Bileşen açılıp kapanınca ve kapı kapalıyken hız sıfırlanır, ilk adım yalnız konumu kaydeder. Yumuşatma 12/sn'dir ve değer bir fizik adımı (20 ms) geriden gelir.
  - **Işınlanma:** Bir adımdaki yol `38 m/sn × max(fizik adımı, son görüntü karesi; en çok 0,05 sn)` değerini aşarsa kesinti sayılır (60 fps'te 0,76 m, en çok 1,9 m). Son değer korunur; kesintiler kesilmeden 0,1 sn'yi aşarsa hız sıfıra iner. 38 m/sn, koddaki üst sınırı belli en hızlı hareketten gelir: İblis formunda ezici Clash itmesi (37,7). Kayıtlı atılmalar en çok 20,8, seçkin Warden hücumu yaklaşık 22 m/sn'dir. **Sınırlar:** 60 fps'te 0,76 m'den kısa ışınlanma yakalanmaz. Seçkin Assassin'in mesafesi sınırsız `LungeTo` hamlesi eşiği aşarsa kesinti sayılır. Hitstop sırasında gerçek zamanla ilerleyen Clash itmesi de tek adıma yığılıp kesinti sayılabilir.
  - **Birim benzetimi** (gerçek C# sınıfları, Unity'nin kare döngüsünün taklidi, 30/60/120/144 fps, Warden klipleri; Unity ölçümü değildir): sabit 2,0 m/sn'de 4 saniyede eski hesap 80–288, yeni hesap 0 klip değişimi yapar. 3 m ışınlanmada (1,3 m/sn) eski hesabın en yüksek hızı 31–36 m/sn, klip değişimi 3; yenide 1,30 m/sn ve 0. 40 farklı evrede dört fps'te de kaçan ışınlanma yoktur. Durma, knockback ve motor atılmasında yeni hesabın anlık hatası, 20 ms'lik gecikme yüzünden eskisinden biraz büyüktür.
  - Atılma gerçek harekettir, gizlenmez. 20,8 m/sn'lik atılma bitince değer 60 fps'te yaklaşık 0,18 sn Run, 0,27 sn WalkFast eşiğinin üstünde kalır. Bu sürede tam ağırlıktaki eylem klibi görüntüyü kapatır; klip biterken alttaki adım görünebilir, bu Unity'de ölçülmedi.
  - `legacyRawGroundSpeed` ve `legacyGroundSpeed` eski hesabı aynı koşuda tutar, hiçbir klibi sürmez. Bu hatanın Unity'deki ayak kaymasına payı ölçülmedi.
  - **Unity (slice, t3k, yeni hız, yumuşatma kapalı; aynı karelerde gerçek sürücü ve eski hızla ilerleyen gölge `GaitSync`):** istenen adım değişimi Melee'de 684'ten 202'ye (277 sn), Assassin'de 116'dan 64'e (55 sn), Duelist'te 81'den 35'e (21 sn) indi. Warden'ın 3,9 saniyesi hüküm için yetmez. Yeni hızın standart sapması listelenen beş satırda da eskisinden küçük, 24 karelik gerçek hızınkinden büyüktür. Bu, klip seçimini gösterir, ayak kaymasını göstermez.
- **Sürekli yürüme (slice, t3k; 24 karelik hız ve oynatma medyanı):** Melee Walk 2,55 m/sn / 0,91 (122 bölüm), Assassin Walk 2,49 / 0,87 (15), Duelist Walk 1,91 / 1,11 (yalnız 4). Üçü de 0,8–1,25 içindedir, klip hedefleri değişmedi. Warden ve WalkFast ölçülemedi. Ölçüm 8 m/sn'yi aşan karelerden sonraki 0,5 sn'yi attığı için veri eksiktir.
- **Kalan kaymada sınanmamış aday, yön izdüşümü:** `Iso3DVisual` modeli oyun düzlemindeki açıya döndürür (`atan2(x, y)`), ama y hareketi zeminde 1/sin 35° = 1,743 kat uzar. İlerleme yönü `atan2(x, 1,743·y)` olur. Fark ana yönlerde 0°, D+W'de 15,2°, en çok 15,7°'dir. Dönüşü oturmuş ve hızı doğru bir ileri yürüyüşte beklenen kayma `2·hız·sin(fark/2)`'dir. D+W'de hızın %26'sı, bütün yönler eşit olasılıklıysa medyanda %19'u eder. **Bu koddan hesaplandı, Unity'de ölçülmedi.** Kare başı kaymanın tamamını açıklamaz. `Iso3DVisual` V1 ile ortaktır, değiştirilmedi. Düşman hareket ederken yönünü `linearVelocity`'den alır, yani kod normal yürüyüşte oyuncuya bakarak geri gitmesini beklemez.
- **Çarpışmada FollowThrough:** Kapı açıkken düşmanın setinde bu tepkinin klibi varsa o oynar; kapı kapalıysa ya da klip yoksa eski prosedürel yol çalışır.
- **Giriş (`PlayInertial`):** Klip tam ağırlıkla başlar. Eski pozla fark ve hız farkı kemiklerde tutulup darbeden önce sönümlenir. Yeni klibin hızı bir kare sonra bilindiği için hız farkı o karede tamamlanır. Çıkış hâlâ çapraz geçiştir (0,22 sn).
- **Klibi bırakma:** Mekanik saldırı bittikten sonra oyuncu 1 m/sn'den hızlı hareket ederse klip bırakılır.
- **Darbe hizası:** Üst sınır 0,40 yerine 0,70 sn'dir; Büyük Kılıç'ın ikinci adımı (0,439 sn) böyle hizalanır.
- **Karışım:** Controller, duruş ve eylem sırayla üst üste biner. Klibi olmayan atılma, darbe ve parry'de duruş katmanı kısa süre iner.

## Bilinen sınırlar

1. **Bu çalışmada Unity açılmadı.** Kod derleniyor; humanoid aktarım, Playables karışımı, hız koruyan harman ve oyun içi görünüm denenmedi. Geçiş filmleri çapraz geçişin Blender'daki taklididir; harmanı ve Unity'nin kas uzayını göstermez.
2. **Çalışma anında ayak IK'sı yok.** Harman sırasında ayak kısa süre kayabilir. Çarpışma, iki kök arasında 1,90 m ve 1,05 ölçekli V2 Duelist varsayar; dilim görsel kökleri buna kaydırır.
3. **Adım telafisi kısmidir** (`rootComp`). Oyun gövdeyi daha çok ilerletir, nişan mıknatısı da mesafeyi değiştirir. `footSlideMax` bu yüzden oyundaki toplam kaymayı ölçmez.
4. **Parmaklar sabittir;** yüz yok, kumaşı çalışma anı sürer.
5. **Donör çeşidi az.** Saldırı gövdelerinin çoğu iki Mixamo savuruşuna dayanır. Saplamalar, makas, kalkan darbesi, Duelist saldırıları, savunma ve tepkiler katmanlı modelden gelir ve donörlü savuruşlardan serttir.
6. **Kurulum kısadır.** Darbe hançerde 0,11, kılıçta 0,18 sn'de gelir. Köprüyle birlikte kurulum pozu birkaç kare görünür.
7. **Düşman klipleri kendi V2 silah ve kalkanıyla çözülür**, ama oyunda eski modelin Humanoid iskeletinden geçer. Bu zincir yalnız benzetildi. `reachAtImpactScaled` görsel erişimdir; mekanik menzille birebir eşit değildir, hamlenin kalanını oyunun hareketi kapatır.
8. **Köprü yalnız tanımlı zinciri kapsar.** Beklenmeyen kesintiler çalışma anındaki harmana kalır.

## NPC klipleri (`anim_npc.py`, Hat 3G, 2026-12-05)

`anim_factory` bıçak merkezlidir: her klip bir bıçak hedefi ister. NPC'lerin Hub duruşları ve yoldaş hareketleri (dinleme, pervazı tutan el, kılıcı yere dayayıp sekiz form sayma, saz çalma, hançer atma) bıçakla anlatılmaz. Bu yüzden ayrı, küçük bir araç vardır: `blender/anim_npc.py`, tarif `tb.npcclip/1`, tarifler `specs/npc_clips/*.json`.

```
py -3 Tools/AssetStudio/slot.py blender -- <blender.exe> -b --factory-startup ArtSource/Hero/hero_esik.blend ^
  --python Tools/AssetStudio/blender/anim_npc.py -- build --specs "Tools/AssetStudio/specs/npc_clips/*.json" ^
  --out-dir Assets/_Project/Art/Generated/Animations/Npc
```

`preview` kipi klibi bir NPC'nin çalışma `.blend`'inde oynatır ve kare tabakası çizer (`--clips`, `--out`, `--times`, `--views`).

**Tarif alanları:** `pose` (kemik başına dönüş, derece, karakter uzayı: x sağ, y ileri, z yukarı), `hips`, `keys[]` (`at` 0..1; `bones`, `hips`, `feet{L,R}`, `footRot`, `arms{L,R: hand, pole}`, `aim{L,R: fingers, palm}`, `curl{L,R}`), taban `arms`/`aim`/`curl`, `life` (nefes, sallanma, baş), `feet` (`"plant"` ayak IK'sı, `"free"` FK), `events` (0..1, oyun anı: `release`, `hit`, `pulse`), `maxDegPerFrame60`, `loop`, `role`, `identity`.

**Nasıl çözer:** anahtarlar Catmull-Rom ile örneklenir (döngüde periyodik). Kökten uçlara tek geçiş: kol ve bacak zinciri iki kemik IK ile (kol hedefi omuza 0,2 m'den yakınsa dirsek katlanır; hedefi uzak tut), el yönü parmak + avuç vektöründen, parmak bükümü başparmağa göre işaretlenen menteşe ekseniyle.

**Kabul:** ayak kayması ≤ 12 mm (`plant`), döngü dikişi ≤ 1°, 60 fps eşdeğerinde kare başına en hızlı kemik dönüşü ≤ sınır (varsayılan 30°, saldırı kliplerinde 60°). Dışa aktarılan FBX geri okunur; dinlenme ve hareket sapması 0 olmalıdır. Sonuç `<klip>.npcclip.json` (`tb.npcclip.manifest/1`, `ok`).

**Unity:** `AstralNpcBridge` klipleri Generic aktarır (kahramanla aynı iskelet, avatar yok) ve klip adından durumu çıkarır: `Npc_<Ad>_Idle/Talk/IdleFree/CombatIdle/Pause`, `Throw/Finish/Strum` = `Act`, ortak `Npc_Down` ve `Npc_Run`. `NpcModel` durumları oynatır; olay anı (`events`) yoldaşın bıçağı bıraktığı ya da vurduğu kareyi verir.

