# 08 · Üretim teknolojileri V2: yeniden araştırma ve yerel prototipler

Tarih: 2026-11-30 / 2026-12-01. Makine: RTX 4060 Laptop 8 GB, 32 GB RAM, i7-13700H, Windows 11.
Bu belge 07'yi günceller. Çelişkide 08 geçerlidir.

Etiketler: **DOĞRULANDI** = birincil kaynak (resmî depo, lisans metni, model kartı, satıcı belgesi) bu çalışmada okundu. **İKİNCİL** = yalnız üçüncü taraf kaynak. **VARSAYIM** = çıkarım.
Sonuç türü: **DENENDİ** = bu makinede çalıştırıldı ve ölçüldü. **OKUNDU** = yalnız belge incelendi, çalıştırılmadı.

> Lisans notları mühendislik kararı içindir, hukuki görüş değildir. Yayından önce metinler yeniden okunmalıdır.

## 1. Yöntem ve sınırlar

- Yalnız resmî GitHub/HF deposundan, kapısız indirme yapıldı. Hesap açılmadı, token kullanılmadı, kapılı model indirilmedi. HF'ye örtük token gönderimi kapatıldı (`HF_HUB_DISABLE_IMPLICIT_TOKEN=1`).
- Kapılı ağırlığın üçüncü tarafça kapısız yeniden yüklenmiş kopyası da kullanılmadı. Bu, sahibinin şart kapısını dolanmak olurdu. Llama-3 ve DINOv3 bu yüzden denenmedi.
- Kullanımın kendisini şart kabulü sayan Tencent lisanslı kod çalıştırılmadı (bölüm 3.1).
- TripoSG, TripoSR ve Kimodo ağırlıkları (büyük dosyalar) HF'nin yayımladığı SHA-256 değerleriyle karşılaştırıldı, hepsi eşleşti (`lab/scripts/verify.py`).
- Çıkarımlar `slot.py heavy` ve kaynak bekçisi `lab/scripts/guard.py` ile yürütüldü. Bekçi; boş RAM, commit, VRAM ve GPU yükü eşiği tutmadan işi başlatmaz, hiçbir sürece dokunmaz. Kullanıcı oyun oynarken boş RAM 0,6 GB'a düştü ve çıkarım bu nedenle ertelendi. Bekçi başta oyunu tanımıyordu, yalnız kaynak eşiklerine bakıyordu. İlk TripoSG koşuları ve bütün Kimodo koşuları böyle çalıştı. İkinci oyun (00:21'den beri) fark edilince bekleyen iki iş durduruldu ve bekçiye Steam oyunu denetimi eklendi. Sonraki iki çıkarım (TripoSR ve son VAE taraması) bu denetimle çalıştı. Ama o oyun açıkken, fark edilmeden önce, iki başsız Blender FBX işi (geri alma denetimi ve düzeltilmiş aktarım) çalıştırıldı. Blender işleri bekçiden geçmiyor, yalnız yuva sırası kullanıyor.

## 2. 07'ye göre düzeltmeler

| 07'deki ifade | Düzeltme | Durum |
|---|---|---|
| "TripoSG lisansı en temiz (MIT)" | **Yanlış.** Ağırlık ve üst lisans MIT. Ama `triposg/LICENSE` Tencent **FlashVDM Community License**, `triposg_transformer.py` ise Tencent **HunyuanDiT** lisansı taşıyor. Arka plan silici RMBG-1.4 de `bria-rmbg-1.4` lisanslı. | DOĞRULANDI (depo dosyaları, NOTICE) |
| Hunyuan bölge dışlaması çıktıları kapsıyor mu, belirsiz | **FlashVDM, HunyuanDiT ve HY-Motion metinlerinde kapsıyor:** "Output or results ... outside the Territory" kullanılamaz. Bölge dışı: FlashVDM ve HY-Motion için AB, Birleşik Krallık ve Güney Kore; HunyuanDiT için AB. Küresel Steam satışıyla uyuşmaz. | DOĞRULANDI (bu üç metin). Hunyuan3D'nin çıktı maddesi bu turda yeniden okunmadı |
| HY-Motion lisansı okunamadı | Okundu: `License.txt`. AB/UK/Kore dışlaması çıktıyı da kapsıyor. VRAM 26 GB, Lite 24 GB. | DOĞRULANDI |
| Kimodo resmî VRAM bilinmiyor | README: tamamı GPU'da ~17 GB, `TEXT_ENCODER_DEVICE=cpu` ile <3 GB. Güncel model SOMA-RP-v1.2 (2026-10-15). | DOĞRULANDI |
| Kimodo yalnız metinle anlamlı | **Metinsiz de çalışıyor.** Kod boş metni sıfır vektöre çeviriyor, resmî ölçüt setinde `constraints_notext` bölümü var. | DOĞRULANDI + **DENENDİ** |
| UniRig lisansı belirsiz | MIT. SkinTokens da MIT. | DOĞRULANDI |
| nvdiffrast ticari kısıtı bilinmiyor | Hâlâ ticari olmayan kullanım (NVIDIA Source Code License). | DOĞRULANDI |

## 3. Referans görselden özgün 3D

### 3.1 Karşılaştırma

| Seçenek | Lisans | 8 GB durumu | Sonuç | Karar |
|---|---|---|---|---|
| **TripoSG, resmî kod** | Yukarıdaki karma lisans. Kullanım, Tencent şartlarının kabulü sayılıyor. DOĞRULANDI | ≥8 GB (README) | Çalıştırılmadı | **Kullanma** |
| **TripoSG, MIT ağırlık + kendi çıkarımımız** | Ağırlık MIT. DOĞRULANDI | Hatalı çıkarımda 3,04 GB ayrılan tepe | **DENENDİ, başarısız** (3.2) | **Kullanma** |
| **TripoSR** | Kod ve ağırlık MIT, kapısız, 1,68 GB. DOĞRULANDI | 2,32 GB ayrılan tepe | **DENENDİ, çalıştı, kalite yetersiz** (3.3) | **Kullanma** |
| **TRELLIS.2, ComfyUI yerel** | Kod ve ağırlık MIT. ComfyUI ≥0.34 nvdiffrast/nvdiffrec bağımlılığını kaldırdı (2026-08-31). Ama **DINOv3 gerekiyor**: Meta'da kapılı, kullanım kabul sayılıyor; askerî/savaş amaçlı kullanım ve "guns or illegal weapons" yasak. DOĞRULANDI | int8 dosyası 5,25 GB. 8 GB'a sığması olası, sıralı yükleme ve offload gerekir (VARSAYIM) | OKUNDU. Şart kabulü gerektiği için denenmedi | **Kullanıcı DINOv3 şartlarını kendisi kabul ederse ilk denenecek aday** |
| **Pixal3D** (TencentARC) | HF kartında ve LICENSE dosyasında MIT. DINOv3 koşullaması kullanıyor. DOĞRULANDI | Tam depo 46 GB | OKUNDU | TRELLIS.2 ile aynı koşul |
| **Hi3D v1.0** (2026-10-23) | Özel. Ticari kullanım serbest, MAU >200 bin ya da aylık gelir ≥1 M USD ise ayrı lisans. Modeli içeren ticari üründe "Powered by Hi3D 1.0" gerekir; yalnız çıktı dağıtımına etkisi ayrıca okunmalı. DOĞRULANDI | Linux ve flash-attn ister. 96 GB kartta ölçülmüş. CPU offload var ama alt sınır verilmemiş | OKUNDU. **Yalnız iyileştirici:** kaba ağ ister | Şimdilik kullanma |
| **Step1X-3D** | Apache-2.0. DOĞRULANDI | README'deki bellek tablosu doğrulanmadı | OKUNDU | Yedek araştırma |
| **Direct3D-S2** | MIT. DOĞRULANDI | 512 için ~10 GB (İKİNCİL) | OKUNDU | Yedek araştırma |
| **PartCrafter** | Depo MIT. TripoSG kodunu devralıp almadığı incelenmedi (VARSAYIM: alıyor) | ? | OKUNDU | Lisans incelenmeden kullanma |
| **SF3D / SPAR3D** | Stability Community, 07'ye bakın | Bu turda yeniden incelenmedi | OKUNDU (07) | Bu turda değerlendirilmedi |

### 3.2 TripoSG prototipi (DENENDİ, BAŞARISIZ)

Depo kodu lisans nedeniyle **çalıştırılmadı**. Bunun yerine yayımlanmış MIT ağırlıklarının anahtar adları, boyutları ve `config.json`'dan bağımsız bir çıkarım yazıldı (`lab/scripts/tsg_clean.py`). Ağırlıklar (7,95 GB) SHA-256 ile doğrulandı. Not: depo dosyaları lisans incelemesi sırasında kısmen okundu (pipeline, `inference_utils`, görüntü hazırlama ve transformer başlığı). Transformer ve VAE'nin `forward` gövdeleri kopyalanmadı. Bu yüzden "temiz oda" iddiası yok.

Sıra DINOv2 → DiT (bf16) → VAE (fp16). 6 nesnenin tamamı (mm05 mangal ve halka, sl01, sl02, sl03, kr01) hata vermeden bitti:

| Ölçüm | Değer |
|---|---|
| Örnekleme (50 adım) / çözme | 31–35 sn / 12–63 sn |
| VRAM tepe (torch ayrılan / ayrılmış havuz) | DiT 3,04 / 3,19 GB, VAE 1,8–1,9 GB |
| Ham üçgen | 131 bin (sl03) – 3,0 milyon (kr01) |
| Ham ağ sağlığı | 11–134 parça; su geçirmez ağ yalnız 1/6 (sl03) |
| 8 bin üçgene indirme (iki nesne) | sl01: 52 açık, 17 manifold olmayan kenar. mm05 halka: 21 açık, 13 manifold olmayan kenar |

**Görsel hüküm: kullanılamaz.** Render alınan iki nesne (sl01 ve mm05 halka) referansa hiç benzemiyor; ikisi de birbirine benzer, ızgara desenli kütleler (`lab/triposg/eval1/sheet.jpg`). Kalan dördü render edilmedi. Bu yüzden simetri sayıları (ortalama %0,6–1,1) kalite ölçüsü sayılmaz ve bıçak kalınlığı değerlendirilmedi.

**Teşhis:** Torus ve ince kutu, VAE'den gidiş-dönüşte en iyi 0,16 ve 0,09 IoU verdi. Yani hata çıkarımın **VAE** kısmını kapsıyor. DiT de `t` değişince tepki vermiyor. Seçilen atlama sırası gürültüyle −0,885 korelasyon vermişti, ama bu bir kanıt değil: girdi uzun atlama bağlantısıyla çıkışa yansımış olabilir. **Sonuç, TripoSG modelinin kalitesi hakkında hiçbir şey söylemez;** yalnız bu bağımsız çıkarımın hatalı olduğunu gösterir. Ölçülen VRAM ve süre de doğru çalışan modele birebir aktarılamaz.

**Son tarama (5 Fourier düzeni × 2 başlık sayısı × 2 GELU = 20 birleşim, torus):** en iyi IoU **0,1605** (hedef 0,9). Süre sınırı doldu, deneme kapatıldı.

**Karar: kullanma.** Ağlar `lab/out` altına konmadı.

### 3.3 TripoSR prototipi (DENENDİ, çalıştı, kalite yetersiz)

Kaynak: `VAST-AI-Research/TripoSR` kodu (MIT; bir dosyada Apache-2.0 başlığı) ve `stabilityai/TripoSR` ağırlığı (MIT, 1,68 GB, SHA-256 eşleşti). DINO için yalnız `facebook/dino-vitb16` yapılandırması indirildi. Pickle ağırlık `weights_only=True` ile açıldı. Derleme isteyen torchmcubes yerine skimage kullanıldı. Maskeler kendi `crops.py` betiğimizden geldi (RMBG yok). Eksik ya da fazla ağırlık çıkmadı.

Ölçüm (256³ ızgara): yükleme 59 sn, nesne başına 5,6–6,9 sn, VRAM tepesi **2,32 GB** (torch ayrılan). RAM tepesi ölçülmedi.

| Nesne | Ham → LOD0 üçgen | Ayna sapması, ort. / p95 (% boy) | Görsel hüküm |
|---|---|---|---|
| mm05 mangal | 87.282 → 5.998 | 0,32 / 0,86 | Silüet tanınıyor. Kristaller neredeyse tek düzlemde, örtüler gövdeye karışmış |
| mm05 halka | 55.660 → 6.000 | 0,51 / 1,31 | **En iyisi:** halka boşluğu ve kristal doğru. Kaide yamuk, kenarlar erimiş |
| sl01 (eğik girdi) | 11.212 → 6.000 | Geçersiz (model eğik) | Kırık muhafaza yayları kapalı halkaya dönmüş, kırılma yarıkları silik |
| sl02 (ön görünüş) | 11.600 → 6.000 | Geçersiz (tasarım asimetrik) | Silüet iyi. Yüzey kırıkları ve keskin kenar kaybolmuş, uç küt |
| sl03 (eğik girdi) | 12.888 → 6.000 | Geçersiz | Uçan parçalar gövdeye yapışmış, yüzey topaklı |
| kr01 ön görünüş | 53.630 → 15.000 | Geçersiz (kostüm asimetrik) | **Kullanılamaz:** bacaklar adım atar gibi, yüz ve parmak yok, etek ve gövde tek kabuk |

- **Ağ sağlığı:** altı LOD0 da tek parça; açık kenar, manifold olmayan kenar ve dejenere yüz yok. Ham ağlar su geçirmez, ama 6–20 dejenere yüz içeriyor. mm05 halka (1) ve kr01 (2) için küçük parçalar önceden atıldı. Kendiyle kesişme ve UV kalitesi ölçülmedi. Köşe renkleri üretildi ama değerlendirilmedi.
- **İnce bıçak:** eksen hizalı ölçüm yalnız sl02'de geçerli. İncelenen bıçak dilimlerinde kalınlık boyun %4,3–4,4'ü, genişlik %10–13'ü. Referansın yan görünüşünde kalınlık gözle yaklaşık %4. Yani asıl kusur kalınlaşma değil, **kenarın ve ucun yuvarlanması**.
- **Yön:** "ön" kamera modelin arkasını görüyor (180° ters), bu yüzden ön yüz yakından incelenmedi. İlk render yatıktı ve simetri yanlış eksende ölçülmüştü; tablodakiler düzeltilmiş koşudandır. Yan yana görseller: `D:/TempoBladeStudio/lab/out/triposr-karsilastirma/`.
- Nesne başına tek görünüş ve tek çözünürlük denendi. Daha iyi bir ayar olmadığı kanıtlanmadı.

**Karar: hat içinde kullanma.** Silah, karakter ve yakın çevre öğeleri için uygun değil. Bu nesnelerde mevcut parametrik üreticileri öneriyorum, çünkü kenarı ve ölçüyü doğrudan denetliyorlar. Onların çıktısıyla yan yana karşılaştırma yapılmadı. Ağlar `lab/out` altına konmadı.

## 4. Metin, video ya da referans hareketten animasyon

| Seçenek | Lisans | 8 GB durumu | Sonuç | Karar |
|---|---|---|---|---|
| **Kimodo, metinsiz (kısıtlı ara kare)** | Kod Apache-2.0, ağırlık NVIDIA Open Model License: ticari kullanım serbest, NVIDIA çıktıda hak iddia etmiyor, metinde silah kısıtı geçmiyor; ihracat/yaptırım kuralları ve NVIDIA Trustworthy AI şartları geçerli. DOĞRULANDI | **1,13 GB ayrılan tepe** | **DENENDİ** (4.1) | **Hibrit kullan** |
| **Kimodo, metinle** | Metin kodlayıcı LLM2Vec, **kapılı** `meta-llama/Meta-Llama-3-8B-Instruct` tabanını ister. DOĞRULANDI | Resmî: CPU'da <3 GB VRAM. 8B bf16 ağırlık ~16 GB RAM tutar (VARSAYIM), editör açıkken riskli. NF4 ~5 GB (İKİNCİL, topluluk çatalı) | **Denenmedi** (hesap ve şart kabulü gerekir) | Kullanıcı Llama-3 erişimini kendisi alırsa dene |
| **ARDY** | Kod Apache-2.0, ağırlık lisansı model başına. Metinde aynı kapılı kodlayıcı. DOĞRULANDI | CPU kodlayıcı seçeneği var | OKUNDU | Kimodo yeterliyse gereksiz |
| **MotionBricks** | Kod Apache-2.0, ağırlık NVIDIA Open Model Agreement. **Örnek BONES klipleri yalnız iç değerlendirme için.** DOĞRULANDI | TensorRT. Windows ve RTX 4090'da denenmiş, alt sınır yok. SOMA+G1 deposu 1,58 GB | OKUNDU. Son 4 poz + 1–4 hedef poz, metin yok | **İkinci ara kare adayı.** Örnek klipler oyuna giremez |
| **GEM-X** (video → SOMA) | Kod Apache-2.0, ağırlık NVIDIA Open Model License; kart ticari kullanım ve oyun animasyonunu sayıyor. El ağırlığı (EgoHand) ve YOLOX ayrı. DOĞRULANDI | Depo 10,5 GB, VRAM yazmıyor. Render yalnız Linux x86-64 | OKUNDU | **Video için lisansı en uygun aday.** Kendi çekim videomuzla ayrı prototip gerekir |
| **HY-Motion / FlowHMR** | HY-Motion: AB/UK/Kore dışlaması çıktıyı kapsar (DOĞRULANDI). FlowHMR ona dayanır, kendi lisansı okunmadı | 24–26 GB / 12+ GB | OKUNDU | Kullanma |
| **GVHMR, WHAM, AMASS türevi modeller** | 07 geçerli, bu turda yeniden incelenmedi | – | OKUNDU (07) | Ticari hatta kullanma |

Kimodo belgelerindeki sınırlar (DOĞRULANDI): istem başına en çok 10 sn, kısıt türü başına 20'den az anahtar kare (yoğun kök yolu hariç). Modelin kendisi ayak kaydırabilir ve kısıtı tam tutturmayabilir; resmî son işlem bunun için var. Eğitim verisinde oyun dövüşü var, silah ve çok kişi için özel destek belirtilmiyor.

### 4.1 Kimodo prototipi (DENENDİ)

Kaynak: `nv-tlabs/kimodo` + `nvidia/Kimodo-SOMA-RP-v1.2` (1,13 GB, SHA-256 eşleşti). SEED-v1.1 de indirildi ama **çalıştırılmadı**. Windows'ta paket kurulmadan, kaynak klasörü yola eklenerek çalıştı. C++ `MotionCorrection` derlenmedi, yani **resmî ayak/kısıt son işlemi denenmedi**.
Yöntem: Metin yok (sıfır vektör, resmî boş metin yolu). `cfg = separated [0, 2]`, 100 adım. Girdi kendi `dikilitas` ve `fayhatti` kliplerimizden alınan anahtar pozlar ya da düz kök yolu. Metin kodlayıcı, CPU'da ya da NF4 ile **denenmedi**.

Ölçüm: model yükleme 3,6 sn (bir koşuda ölçüldü), klip başına 4,4–7,5 sn, VRAM tepesi 1,13 GB (torch ayrılan). RAM tepesi ölçülmedi.

| Üretim | Sayısal sonuç | Görsel hüküm (kare kare) |
|---|---|---|
| Koşu 3,5 m/s, 1 tohum | Ham ayak kayması 19,9 cm/sn. 23 karelik döngünün uç farkı 1,8 cm | **Bacak ve kalça inandırıcı.** Eller göğüs önünde birleşik |
| Koşu 5 m/s, 3 tohum | Kayma 49–56 cm/sn (s1, s2). **s0 havada süzülüyor:** en alçak parmak 25 cm, kayma 479 cm/sn | Aktarılan s2'de bacaklar iyi, baş ve gövde aşırı eğik. s0 elendi. s1'e gözle bakılmadı |
| Ağır silahla bekleme, yalnız tam poz, 2 tohum | Kayma 1,1–1,2 cm/sn | Aktarılmadı, gözle bakılmadı |
| Ağır silahla bekleme + el/ayak kısıtı | Ham kayma 1,4; aktarım sonrası 1,5–1,7 cm/sn | **Sağlam ama neredeyse durağan.** Sol el kabzada değil. Döngü kapatılmadı |
| Büyük kılıç indirme, 6 anahtar, 2 tohum | Kayma 30–41 cm/sn, sağ el tepe hızı ~6 m/sn | Bakılan s1 **yetersiz:** eller ayrı, bıçak başın arkasına devrilmiyor, ağırlık hissi yok |
| Kılıç kesişi, 4 anahtar, 2 tohum | Kayma 25–29 cm/sn | Bakılan s0 **yetersiz:** 13–17. karelerde bıçak başın üstünden arkaya atlıyor, RTL yayı yok |

**Anahtar pozu tutturma:** Gövde eklemlerinde ortalama sapma 4,3–7,6 cm. Bilek en çok 6–15 cm. En kötü eklem sağ dirsek, en çok 10–26 cm. Nedeni (model, kısıt ağırlığı ya da bizim SOMA eşlememiz) ayrıştırılmadı. Bu ayarlarla vuruş karesi Kimodo'ya bırakılamaz. `retarget` ölçümündeki 358–515 cm/sn, yerinde koşunun bant hızıdır; ayak kayması sayılmaz.

**SOMA → mixamorig retarget:** Kemik başına sabit hizalama, numpy ve başsız Blender ile yazıldı (`lab/scripts/retarget_core.py`, `bl_retarget.py`). Kök, bacak boyu oranıyla ölçekleniyor. Parmaklar taşınmıyor. Önizleme, gerçek kahraman ağıyla alındı.
İlk FBX'lerin dinlenme pozu 0,5–0,9 m sapıyordu, çünkü Blender FBX yazıcısı o anki pozu dinlenme pozu sayıyor. −1. kareye dinlenme anahtarı konup orada aktarılarak düzeltildi. Geri alma testinde 5/5 klipte 52 kemik ve adlar eşit, kemik başı farkı 0,00 mm. **Kemik roll/yönelimi ölçülmedi, Unity'de denenmedi.**

**Karar: hibrit kullan.** Şimdilik yalnız alt gövde, kalça ve bekleme alt katmanı için ham kaynak. Saldırı klipleri mevcut anahtar poz + bıçak-IK hattında kalsın. Her tohum sayısal elemeden ve kare kare incelemeden geçmeli. Çıktılar: `D:/TempoBladeStudio/lab/out/kimodo-hareket/`.

## 5. Otomatik rig ve retarget

| Seçenek | Lisans | Durum | Karar |
|---|---|---|---|
| **Ortak 52 kemik + kendi ağırlık aktarımımız** | Bizim | Mevcut hat. V2 sözleşmesi dinlenme pozunu sabitliyor | **Hat içinde kullan** |
| **SkinTokens** | MIT. DOĞRULANDI | OKUNDU. README **≥14 GB VRAM**, flash-attn istiyor. `--use_skeleton` ile yalnız ağırlık üretebilir. ComfyUI sarmalayıcısı ~4 GB diyor (İKİNCİL). 14 GB tek başına eleme nedeni değil, ama offload denenmedi | Bizim iskeletle ağırlık üretimi için ileride denenecek ilk aday |
| **UniRig** | MIT. DOĞRULANDI | OKUNDU. 8 GB (07). spconv/flash-attn kurulumu | İnsansı olmayan düşman için yedek |
| **SOMA → mixamorig, kendi betiğimiz** | Bizim | **DENENDİ** (4.1). Unity'de denenmedi | **Hibrit kullan** (Kimodo aktarımı) |

## 6. Silahlı dövüş ve iki karakterli koreografi

- **Silahı temsil eden, ticari kullanıma açık ve yayımlanmış ağırlıklı bir model bu aramada bulunamadı.** Bu, öyle bir model olmadığını kanıtlamaz. Kimodo eli ve bileği kısıtlar ama kabzayı, ucu ve silah temasını bilmez.
- **InterGen:** depo CC BY-NC-SA 4.0, veri kümesi ticari olmayan kullanım için. DOĞRULANDI → kullanma.
- **InterMask:** kod MIT (DOĞRULANDI). Ağırlığın eğitildiği verinin kısıtı bu turda doğrulanmadı (VARSAYIM: InterHuman/Inter-X) → ticari hatta kullanma.
- **HY-Motion:** çok kişili etkileşimi ve kusursuz döngüyü desteklemediğini kendisi yazıyor. DOĞRULANDI.
- **Karar:** Parry ve Clash gibi eşli koreografide temas noktasını ve zamanını kural tabanlı tek kaynak versin. İki karakter kendi bıçak-IK'sıyla bu noktaya kilitlensin. Kimodo yalnız temas öncesi ve sonrasındaki gövde ara karelerini önersin. Bu hibrit iki karakterle **denenmedi**.

## 7. Blender üzerinden AI destekli modelleme ve animasyon

| Yol | Durum | Karar |
|---|---|---|
| **Tarif (JSON) + başsız Blender betiği** | Mevcut hat; deterministik ve denetlenebilir | **Hat içinde kullan** |
| **blender-mcp** | GPL-3.0+ (07). Canlı Blender'a bağlanır; V2 sözleşmesi yasaklıyor | Hat dışı, yalnız kullanıcının kendi oturumunda |
| **Blender Lab MCP** | Güncel sürümü bu turda birincil kaynaktan doğrulanamadı (07: İKİNCİL) | Hat dışı |
| **AutoRemesher** | MIT, depo 2026-10-07'de güncellenmiş. DOĞRULANDI. Çalıştırılmadı | Organik parçalar için denenecek retopo adayı |
| **xatlas** | MIT. DOĞRULANDI. Çalıştırılmadı | UV için yedek |
| **Cascadeur** | Satıcı sayfası: Free 0, Indie 96 USD/yıl ya da 19 USD/ay, Pro 396 USD/yıl ya da 49 USD/ay. Free'de FBX yok. Free'nin ticari kullanımı konusunda sayfa kendi içinde çelişkili. DOĞRULANDI (fiyatlar değişebilir) | Elle cila için harici seçenek, otomatik hat değil |

## 8. Harici ve ücretli üretim (hiçbiri çağrılmadı)

| Servis | Birim maliyet | Lisans | Durum |
|---|---|---|---|
| **Tripo API** | 1 kredi = 0,01 USD. Görselden 3D 0,20–0,30 USD, retopoloji 0,10–0,40, otomatik rig 0,25, retarget 0,10/animasyon | Satıcı blogu API çıktısında ticari kullanım diyor (İKİNCİL). Abonelik sayfası 403 verdi, yeniden denenmedi | Fiyatlar DOĞRULANDI (geliştirici sitesi) |
| **Meshy API** | `meshy-7.1`/`meshy-6`: yalnız ağ 20, 2K/4K dokulu 30, 8K dokulu 35 kredi. Lite modellerde yalnız ağ 5. Rig 5, animasyon 3/hareket | Ücretli planda özel lisans ve tam ticari kullanım. Ücretsiz planda CC BY 4.0 (atıf zorunlu) | Kredi ve lisans DOĞRULANDI. Pro ~20 USD/1000 kredi İKİNCİL |
| **Rodin, Hi3D barındırılan** | Kaynaklar çelişiyor; API için 120 USD/ay sınıfı geçiyor | Okunmadı | İKİNCİL |

Kalite bu turda ölçülmedi, çünkü servis çağrılmadı. 07/06'daki sıralamalar İKİNCİL'dir.
**Öneri:** Yerel sonuç yetersiz kalırsa kullanıcı, tek bir büyük prop'u (ör. mm-05 mangalı) aynı üçgen bütçesiyle Tripo ve Meshy'de kendisi denesin. Tripo'nun API liste fiyatı bu deneme için 0,20–0,30 USD + retopoloji.

## 9. Prosedürel + AI hibrit

1. **Hareket:** Bizim onaylı anahtar pozlarımız → SOMA → Kimodo (metinsiz) → mixamorig → **bizim bıçak-IK ve ayak kilidi** → bizim zamanlama. Mekanik zamanlama ve vuruş karesi her zaman `tb.move` verisinden gelir.
2. **Şekil:** AI şekil yalnız düzensiz prop için taslak olabilir: parça temizliği → retopo/sadeleştirme → UV → `Astral*` malzeme. Bıçak ucu, kenar, kabza ve soket ölçüleri her zaman parametrik üreticiden gelir.
3. **Karakter:** AI gövde rig'li karakterin yerine geçmez. Ortak 52 kemik ve modüler skinned parça şartı korunur.

## 10. Karar özeti

| Alan | Karar | Dayanak |
|---|---|---|
| Görselden 3D | **Hat içinde kullanma.** Kullanıcı DINOv3 şartlarını kendisi kabul ederse TRELLIS.2'yi dene | TripoSR DENENDİ: kalite yetersiz. TripoSG ağırlıklarıyla kendi çıkarımımız DENENDİ: başarısız. TRELLIS.2 yalnız OKUNDU |
| Metin/kısıttan hareket | **Kimodo hibrit:** alt gövde, kalça ve bekleme alt katmanı için ham kaynak. Saldırı klibi için kullanma | DENENDİ (metinsiz) |
| Videodan hareket | GEM-X'i ayrı prototiple dene | OKUNDU |
| Rig | Ortak 52 kemik. SkinTokens sonraki aday | OKUNDU |
| Retarget | Kendi betiğimiz, hibrit. Kullanmadan önce kemik yönelimi ve Unity testi şart | DENENDİ, bu iki test yapılmadı |
| Silahlı / iki kişilik dövüş | Kural tabanlı temas + bıçak-IK | OKUNDU, hibrit denenmedi |
| Blender + AI | Tarif + başsız betik | Mevcut hat, yeni AI aracı denenmedi |
| Harici üretim | Yalnız kullanıcı isterse, tek nesneyle kalite karşılaştırması | OKUNDU, hiçbir servis çağrılmadı |

## 11. Denenen ve denenmeyen

- **Denendi:** metinsiz Kimodo-SOMA-RP-v1.2 ve mixamorig aktarımı; TripoSR; TripoSG ağırlıklarıyla kendi çıkarımımız (başarısız).
- **İndirildi, çalıştırılmadı:** Kimodo-SOMA-SEED-v1.1 (1,13 GB).
- **Kapı ya da lisans nedeniyle denenmedi:** Kimodo metin yolu (CPU/NF4, Llama-3), TRELLIS.2 ve Pixal3D (DINOv3), TripoSG'nin kendi kodu (Tencent şartları).
- **Süre ya da öncelik nedeniyle denenmedi:** Kimodo son işlemi, MotionBricks, GEM-X, SkinTokens, UniRig, Step1X-3D, Direct3D-S2, Hi3D, AutoRemesher, iki kişilik hibrit. Hiçbiri yalnız VRAM nedeniyle elenmedi, ama düşük VRAM yolları ölçülmedi.
- **Harici servisler:** hiçbiri çağrılmadı, kaliteleri ölçülmedi.
- **İndirme boyutları:** TripoSG 7,95 GB, TripoSR 1,68 GB, Kimodo RP ve SEED 1,13'er GB. Model ve paket önbellekleri D: altına yönlendirildi. Torch ortamlarının ve uv önbelleğinin toplam boyutu ölçülmedi.

## 12. Kaynaklar

- Kimodo: https://github.com/nv-tlabs/kimodo · https://huggingface.co/nvidia/Kimodo-SOMA-RP-v1.2 · https://research.nvidia.com/labs/sil/projects/kimodo/docs/key_concepts/limitations.html
- NVIDIA Open Model License: https://www.nvidia.com/en-us/agreements/enterprise-software/nvidia-open-model-license/
- Llama-3 (kapılı): https://huggingface.co/meta-llama/Meta-Llama-3-8B-Instruct
- ARDY: https://github.com/nv-tlabs/ardy · MotionBricks: https://github.com/NVlabs/motionbricks · https://huggingface.co/nvidia/MotionBricks · GEM-X: https://huggingface.co/nvidia/GEM-X
- HY-Motion lisansı: https://github.com/Tencent-Hunyuan/HY-Motion-1.0/blob/master/License.txt
- TripoSG: https://github.com/VAST-AI-Research/TripoSG (`LICENSE`, `NOTICE`, `triposg/LICENSE`, `triposg_transformer.py`) · https://huggingface.co/VAST-AI/TripoSG · FlashVDM: https://github.com/Tencent/FlashVDM · HunyuanDiT: https://github.com/Tencent-Hunyuan/HunyuanDiT
- TripoSR: https://github.com/VAST-AI-Research/TripoSR · https://huggingface.co/stabilityai/TripoSR
- TRELLIS.2: https://github.com/microsoft/TRELLIS.2 · https://blog.comfy.org/p/trellis2-and-pixal3d-are-now-native · https://huggingface.co/Comfy-Org/TRELLIS.2 · DINOv3: https://ai.meta.com/resources/models-and-libraries/dinov3-license · nvdiffrast: https://github.com/NVlabs/nvdiffrast/blob/main/LICENSE.txt
- Pixal3D: https://huggingface.co/TencentARC/Pixal3D · Hi3D: https://huggingface.co/hi3d-official/Hi3Dv1.0 · Step1X-3D: https://github.com/stepfun-ai/Step1X-3D · Direct3D-S2: https://github.com/DreamTechAI/Direct3D-S2 · PartCrafter: https://github.com/wgsxm/PartCrafter
- SkinTokens: https://github.com/VAST-AI-Research/SkinTokens · UniRig: https://github.com/VAST-AI-Research/UniRig · InterGen: https://github.com/tr3e/InterGen · InterMask: https://github.com/gohar-malik/intermask
- AutoRemesher: https://github.com/huxingyi/autoremesher · xatlas: https://github.com/jpcy/xatlas · Cascadeur: https://cascadeur.com/plans
- Tripo: https://developers.tripo3d.ai/ · Meshy: https://docs.meshy.ai/en/api/pricing · https://docs.meshy.ai/en/webapp/pricing
