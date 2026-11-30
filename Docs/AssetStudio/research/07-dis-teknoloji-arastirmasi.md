# 07 · Dış Teknoloji Araştırması: AI 3D / Rig / Hareket / DCC Otomasyonu (2026-11-30)

Kapsam: TempoBlade "Astral Fracture" Asset Studio hattı için açık kaynak + yerel çalışan çözümler.
Yöntem: web araması + resmî repo/model kartı okuma (WebSearch/WebFetch), yerel salt okunur kontrol.
Etiketler: **DOĞRULANDI** = birincil kaynakta (resmî repo/model kartı/lisans metni/resmî doküman) okundu veya yerelde ölçüldü. **İKİNCİL** = yalnız mirror/blog/topluluk kaynağında görüldü. **VARSAYIM** = benim çıkarımım/deneyimim, kaynakla teyit edilmedi.

> Hukuki not: Lisans özetleri mühendislik kararı içindir, hukuki görüş değildir. Ticari sürümden önce her lisans dosyası tekrar okunmalı.

---

## 0. Yerel ortam gerçekleri (karar için en kritik bölüm)

| Olgu | Kanıt | Durum |
|---|---|---|
| GPU = **NVIDIA GeForce RTX 4060 Laptop, 8188 MiB VRAM**, sürücü 621.14 | `nvidia-smi --query-gpu=name,memory.total` çıktısı | DOĞRULANDI |
| Unity **6000.6.5f1** | `ProjectSettings/ProjectVersion.txt` satır 1-2 | DOĞRULANDI |
| `Packages/manifest.json` içinde `com.unity.animation.rigging`, MCP veya `com.unity.ai.*` paketi **yok**; yalnız `com.unity.2d.animation` (satır 3) ve `com.unity.modules.animation` (satır 27) | `Select-String` taraması | DOĞRULANDI |
| Blender `C:/Program Files`, Steam ve `%LOCALAPPDATA%/Programs` altında bulunamadı | dizin taraması | DOĞRULANDI (başka yerde kurulu olabilir) |
| Bu ajan oturumunda bir Blender MCP araç seti tanımlı (`execute_blender_code`, `look`, `get_scene_info`, `generate_3d`, `search_assets`, `import_asset` ...). Araç adları ahujasid/blender-mcp v2.4+ ile birebir uyumlu | oturum araç listesi; repo README | DOĞRULANDI (kullanılmadı, Blender'a bağlanılmadı) |
| Ayrıca `mpfb` (MakeHuman/MPFB Bridge) MCP araçları ve `dcc-mcp` skill'i mevcut | oturum araç listesi | DOĞRULANDI (kullanılmadı) |
| Art Bible referansları: `Docs/ArtBible/AstralFracture/01_concept_obsidian.png … 08_existing_ui_overview.png`, `README.md` | dizin listesi | DOĞRULANDI |

**Sonuç:** Hedef donanım fiilen **8 GB sınıfı**. Aşağıdaki 12/16/24 GB tabloları, ileride kart/bulut değişirse diye verildi. 8 GB'ta "resmî minimum 24 GB" olan modellerin hepsi ya topluluk düşük-VRAM çatallarıyla ya da CPU offload ile, yavaş ve kırılgan şekilde çalışır.

**Mevcut hatla uyum (kaynak: `TempoBlade/CLAUDE.md` "Kahraman hattı" ve "Dövüş animasyon altyapısı" bölümleri; kod satırı ayrıca doğrulanmadı):** Kahraman zaten `ArtSource/Hero/hero_esik.blend` (MPFB tabanı + `mixamo` iskeleti) → `Art/Models/Hero/Hero.fbx` (Humanoid); klipler `Art/Animations/Hero/` (Mixamo), `HeroAnimationImporter`; saldırılar `Combat/AttackMotion` + `CombatAnimationLibrarySO` / `CombatAnimationPlayer` (Playables) ile veriden oynatılıyor; hasar yetkisi prosedürel yayda (`BladeSweep`, `WeaponArchetypeDefaults`). Bu, aşağıdaki "prosedürel poz + IK + Playables" önerisinin **mevcut mimariye doğrudan oturduğu** anlamına gelir: yeni klipler aynı `mixamo` adlı iskelete üretilirse retarget gerekmez, ve animasyon görsel olarak kalabilir; hasar zamanlaması zaten animasyondan bağımsız.

---

## A. Görüntü/Metin → 3D

| Model | Lisans (ticari oyun?) | VRAM | Windows | Çıktı | Kaynak |
|---|---|---|---|---|---|
| **TRELLIS.2 (4B)** | Kod+ağırlık **MIT** (DOĞRULANDI). Ama **nvdiffrast / nvdiffrec ayrı NVIDIA lisansı** (README "separate license terms" der, DOĞRULANDI); bunların ticari kullanımı kısıtlı olduğu İKİNCİL (TRELLIS issue #298, CGWORLD) | Resmî: **≥24 GB**, A100/H100'de doğrulanmış (DOĞRULANDI). Topluluk: 8 GB'ta 512³ low-vram (İKİNCİL: trellis2.app, IgorAherne çatalı, ComfyUI-Trellis2) | Resmî: yalnız Linux test edildi (DOĞRULANDI); ComfyUI-Trellis2 Windows wheel'leri veriyor (İKİNCİL) | GLB + PBR (base color, roughness, metallic, opacity) | https://github.com/microsoft/TRELLIS.2 · https://huggingface.co/microsoft/TRELLIS.2-4B · https://github.com/visualbruno/ComfyUI-Trellis2 · https://github.com/microsoft/TRELLIS/issues/298 |
| **Hunyuan3D 2.1** | "Tencent Hunyuan 3D 2.1 Community License": **AB, Birleşik Krallık, Güney Kore hariç** dünya; >1M MAU ise Tencent'ten ayrı lisans; çıktılarda hak iddia etmez; çıktıyla başka AI modeli geliştirmek yasak (DOĞRULANDI, LICENSE okundu) | Resmî: şekil **10 GB**, doku **21 GB**, toplam **29 GB**; `--low_vram_mode` var (DOĞRULANDI README alıntısı, arama özeti) | WinPortable/mmgp topluluk paketleri (İKİNCİL) | Şekil + PBR doku | https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1 |
| **Hunyuan3D-2mini** (+ Turbo/FlashVDM) | Hunyuan 2.0 Community License (aynı bölge dışlaması, İKİNCİL) | README: şekil **6 GB**, şekil+doku 16 GB (İKİNCİL özet) | Evet (topluluk) | Şekil (+ ayrı doku) | https://github.com/Tencent/Hunyuan3D-2 · https://huggingface.co/tencent/Hunyuan3D-2mini |
| **Hunyuan3D 3.0** | **Açık ağırlık yok**; barındırılan ürün/API (İKİNCİL: Eylül 2025 haberleri) | – | – | – | https://www.tencent.com/en-us/articles/2202235.html |
| **Hunyuan3D-Part (P3-SAM + X-Part light)** | "Hunyuan 3D-Part Community License" — AB/UK/G.Kore hariç (İKİNCİL mirror); açık sürüm "light" X-Part | belirtilmedi | ? | Parça segmentasyonu + parça üretimi | https://huggingface.co/tencent/Hunyuan3D-Part |
| **TripoSG (1.5B)** | **MIT** (repo kenar çubuğu, DOĞRULANDI) | **≥8 GB** (README, DOĞRULANDI) | Belirtilmemiş; conda/pip CUDA (VARSAYIM: Windows'ta kurulur, torch-cluster sorun çıkarabilir) | **Yalnız geometri** GLB, `--faces` ile yüz sınırı; doku yok | https://github.com/VAST-AI-Research/TripoSG |
| **TripoSR** | MIT | ~6 GB (İKİNCİL README alıntısı) | Evet | Düşük kalite, eski (2024) | https://github.com/VAST-AI-Research/TripoSR |
| **SF3D / SPAR3D (Stability)** | Stability AI Community License: yıllık gelir **< 1M USD** ise ticari serbest, üstü Enterprise (DOĞRULANDI stability.ai duyuru/lisans sayfası) | ~ düşük (VARSAYIM 6-8 GB) | Evet | Hızlı, UV'li, düşük-orta detay | https://huggingface.co/stabilityai/stable-point-aware-3d · https://stability.ai/license |
| **Step1X-3D** | **Apache-2.0** (repo+HF, İKİNCİL ama tutarlı) | Bulunamadı (VARSAYIM: geometri ~16 GB+, doku ayrıca) | ? (custom_rasterizer derlemesi gerek) | Geometri + ayrı doku hattı | https://github.com/stepfun-ai/Step1X-3D |
| **Direct3D-S2** | **MIT** (İKİNCİL tutarlı) | 512 çöz.: **≥10 GB**, 1024: ~24 GB (İKİNCİL README alıntısı) | Pinokio paketi var (İKİNCİL) | Yalnız geometri, yüksek detay | https://github.com/DreamTechAI/Direct3D-S2 |
| **PartCrafter** | **MIT** (İKİNCİL) | Bulunamadı | ? | Görselden ayrı parça meşleri | https://github.com/wgsxm/PartCrafter |
| **SAM 3D Objects (Meta)** | Özel "SAM License": telifsiz ticari izin AMA **"silah geliştirme/kullanımı" ve askerî amaç yasağı** (İKİNCİL Roboflow + HF kartı). Oyun silahı muhtemelen kapsam dışı ama metin muğlak → hukuki risk | ? | ? | Fotoğraftan nesne | https://huggingface.co/facebook/sam-3d-objects |

### Teknik kalite hükmü (VARSAYIM, sektör deneyimi + makale iddiaları)
- **Topoloji:** Tümü marching-cubes / dual-contouring üçgen çorbası üretir (100k–1M+ üçgen). Oyuna hazır quad/edge-flow **hiçbirinde yok**. Retopo + decimate zorunlu.
- **UV:** TRELLIS.2/Hunyuan2.1 otomatik atlas (xatlas türevi) çıkarır; parçalı, dikiş dolu, texel yoğunluğu tutarsız. Elle boyama/tiling için uygun değil.
- **PBR:** "PBR" denen çıktılarda ışık/gölge çoğu zaman albedo'ya pişmiş; metal/roughness gürültülü. Astral Fracture'ın **kontrollü neon emisyon + obsidyen yansıma** dili için emisyon maskesi hiçbirinde ayrı kanal değil → shader'da kural tabanlı yeniden üretmek gerek.
- **Sert yüzey silah:** Keskin kenar, simetri, ince bıçak ve delik/oyuk yapılarda tipik kusurlar: yuvarlanmış kenarlar, kalınlaşmış bıçak, kopuk kabza, asimetri, iç yüzeyde delik. TripoSG/Direct3D-S2 keskinlikte daha iyi iddiasında ama **ölçülebilir hassasiyet (bıçak uzunluğu, kabza çapı, pivot) hiçbirinde yok.** → Silahlar için AI üretimi **önerilmez**; parametrik üretim (H) çok daha güvenilir.
- **Stilize karakter:** Tek görselden gövde/kostüm iyi; eller, parmaklar, yüz ve arka taraf zayıf; T-poz olmayan girdi rig'i bozar. A/T-pozlu konsept girdi şart. Kol-gövde birleşik (tek kabuk) çıktı rig'de skin ağırlığı sorununa yol açar.
- **Düşman/"fracture" yaratıklar, kristal kayalar, mimari parçalar, prop:** AI 3D'nin **en güçlü olduğu yer** burası (organik/düzensiz, hassasiyet istemeyen, kamera uzak – izometrik).

### Karar
- **ÖNERİLEN (8 GB):** **TripoSG (MIT, 8 GB)** geometri + kendi doku/shader hattı; düzensiz prop/kaya/kristal/arka plan için. Lisans en temiz.
- **ÖNERİLEN (lisans temiz, kalite üst, ama 8 GB'ta zorlanır):** **TRELLIS.2** — ancak **nvdiffrast bağımlılığını ticari hatta kullanmadan** (doku pişirme için alternatif rasterizer/ Blender bake) ve topluluk low-VRAM yoluyla. 12-16 GB+ kartta birincil seçim.
- **YEDEK:** Direct3D-S2 (MIT, 10 GB → 8 GB'ta sınırda), Step1X-3D (Apache-2.0, VRAM bilinmiyor), SPAR3D (gelir <1M USD şartı).
- **KAÇIN / dikkat:** **Hunyuan3D 2.x/Part ailesi** — Türkiye lisans bölgesinde ama oyun **AB/UK/Kore'de satılacaksa** "Territory dışı kullanım lisanssız" ifadesi çıktıların dağıtımına uzanıp uzanmadığı belirsiz; Steam küresel satışında risk. Ayrıca doku 21 GB. Hunyuan3D 3.0 açık değil. SAM 3D: silah yasağı maddesi.

---

## B. Otomatik retopo / UV / LOD

| Araç | Durum | Kaynak |
|---|---|---|
| **Blender QuadriFlow** (`bpy.ops.object.quadriflow_remesh`) | Blender'a gömülü, GPL; betikle çağrılabilir. Manifold olmayan AI meşlerini sık reddeder (İKİNCİL: QuadMend satıcı iddiası). Önce Voxel remesh ile kapatmak gerekir (VARSAYIM) | https://docs.blender.org/api/current/bpy.ops.object.html |
| **Instant Meshes** | BSD-3 (İKİNCİL), CLI ile çalışır; Windows binary. Organik için iyi, sert yüzeyde kenar kaybı | https://github.com/wjakob/instant-meshes |
| **Blender Decimate (Collapse/Planar) + Voxel Remesh** | Gömülü; LOD zinciri için en güvenilir ve deterministik yol | Blender doküman |
| **xatlas** | MIT (VARSAYIM; birincil kaynakta teyit edilmedi), python bağlayıcısı `xatlas` pip; otomatik UV paketleme | https://github.com/jpcy/xatlas |
| **Blender Smart UV Project + UV Pack** | Gömülü, betiklenebilir | – |
| **Unity LOD / Mesh simplification** | Unity 6 Mesh LOD (otomatik LOD üretimi) mevcut (VARSAYIM: 6.2+ özelliği; teyit edilmedi) | – |

**Karar:** ÖNERİLEN: Blender içi zincir **Voxel Remesh → QuadriFlow (organik) veya Decimate Planar (sert) → Smart UV/xatlas → normal/AO bake (yüksek→düşük)**; tamamı `blender --background --python` ile. YEDEK: Instant Meshes CLI. KAÇIN: ücretli Quad Remesher'ı otomasyon çekirdeği yapmak (lisans/koltuk), AI çıktısını retopo'suz Unity'ye almak (izometrik kamerada bile overdraw/skin sorunları).

---

## C. Otomatik rig

| Araç | Lisans | Notlar | Kaynak |
|---|---|---|---|
| **UniRig** (VAST/Tsinghua, SIGGRAPH'25) | README'de lisans satırı **yok** (DOĞRULANDI); HF dönüşümü MIT der (İKİNCİL) | Üretim **≥8 GB** (DOĞRULANDI). İnsan/hayvan/nesne iddiası; girdi obj/fbx/glb/vrm. Articulation-XL2.0 ile eğitilmiş iskelet+skin checkpoint yayımlı; Rig-XL/VRoid tam checkpoint "planlı". İskelet yanlışsa (kuyruk/kanat eksik) skin ciddi bozulur (DOĞRULANDI). Halef: **SkinTokens** (HF'de MIT etiketi, İKİNCİL) | https://github.com/VAST-AI-Research/UniRig · https://huggingface.co/VAST-AI/SkinTokens |
| **Puppeteer** (Seed3D, NeurIPS'25) | Apache-2.0 (İKİNCİL Gitee mirror) | İskelet+skin tahmini, FBX dışa aktarım, video yönlendirmeli animasyon | https://github.com/Seed3D/Puppeteer |
| **RigAnything** (Adobe araştırma) | Kod lisansı bulunamadı | Şablonsuz otoregresif; HF checkpoint var | https://github.com/Isabella98Liu/RigAnything |
| **Mixamo** | Ücretsiz, kapalı. Ek Şartlar (2021-06-23): **ML/AI eğitimi için kullanım yasak**; ham dosyaları yeniden dağıtmak yasak; oyun içinde kullanım kabul gören kullanım (İKİNCİL forum) | **Resmî API yok**; tarayıcı otomasyonu gri alan → otomasyon çekirdeği **yapılamaz** | https://wwwimages2.adobe.com/content/dam/cc/en/legal/servicetou/Mixamo-Addl-Terms-en_US-20210623.pdf |
| **AccuRIG 2.0** (Reallusion) | Ücretsiz, Windows-only, dışa aktarım için ActorCore hesabı; personel ticari kullanıma izin veriyor (İKİNCİL) | GUI aracı, betik/CLI yok → otomasyon dışı | https://www.cgchannel.com/2025/07/rig-and-animate-3d-characters-for-free-with-accurig-2-0/ |
| **Anything World** | Kapalı, bulut/ücretli (VARSAYIM) | Yerel değil | – |
| **Blender Rigify** | GPL, gömülü, tamamen betiklenebilir | Meta-rig'i meşe hizalamak elle/heuristik. Humanoid + temel quadruped/kuş/örümcek meta-rig'leri var. Oyun dışa aktarımı için "deform kemik" ayıklama gerek | Blender doküman |
| **MPFB (MakeHuman) + Rigify** | Açık (MPFB GPL, MakeHuman varlıkları CC0 – VARSAYIM) | Bu oturumda MCP aracı var; parametrik insan gövdesi + Rigify/game rig | oturum araçları |

**Humanoid olmayan düşman anatomisi:** AI rig'ler (UniRig/Puppeteer) en çok burada değerli ama en kırılgan da burada: kuyruk, kanat, çoklu kol, kristal sarkıntılar eksik/yanlış kemik alır. **VARSAYIM/hüküm:** Astral Fracture düşmanlarının çoğu "parçalanmış/yüzen kristal" ise **kemik yerine rijit parça hiyerarşisi** (her kristal parçası ayrı transform, prosedürel animasyon) hem daha kaliteli hem daha ucuz.

**Karar:** ÖNERİLEN: **Humanoid → kendi şablon iskeletimiz (Unity Humanoid uyumlu, Rigify/MPFB'den) + otomatik ağırlık (Blender "Automatic Weights" / Voxel Heat Diffuse alternatifi) + kural tabanlı kontrol**; **non-humanoid → rijit parça hiyerarşisi veya UniRig/Puppeteer ile ilk taslak + insan düzeltmesi**. YEDEK: UniRig (lisans netleşene kadar yalnız iç deneme). KAÇIN: Mixamo/AccuRIG'i otomatik hattın parçası yapmak.

---

## D. Hareket üretimi

### D1. Metin → hareket
| Model | Lisans | VRAM / OS | Not | Kaynak |
|---|---|---|---|---|
| **NVIDIA Kimodo** (Mart 2026) | Kod **Apache-2.0**; ağırlık **NVIDIA Open Model License** ("ready for commercial use") — **Kimodo-SOMA-SEED-v1.1** ve G1-RP (DOĞRULANDI HF kartı). **Kimodo-SMPLX-RP-v1** ise NVIDIA R&D (araştırma) lisansı → ticari değil | Test GPU'ları RTX 3090/4090/5090 vb.; resmî VRAM yok. Topluluk: tam GPU ~17 GB, metin kodlayıcı CPU'da <3 GB, NF4 ile ~5 GB (İKİNCİL çatal). **Windows + Linux** (DOĞRULANDI) | 30 eklemli SOMA iskeleti, 30 fps, en çok 10 sn. **Kısıtlar:** frame bazlı tam poz, end-effector pozisyonu, kök yolu/waypoint, yön (DOĞRULANDI). Kart "combat"ı güçlü alan sayar; **silah anılmaz**. BVH dışa aktarım resmî; FBX/Mixamo retarget topluluk (ComfyUI-Kimodo) | https://huggingface.co/nvidia/Kimodo-SOMA-SEED-v1.1 · https://research.nvidia.com/labs/sil/projects/kimodo |
| **HY-Motion 1.0 / Lite** (Tencent, Ara 2025) | Özel "HY-Motion 1.0 Community License" (İKİNCİL CGWORLD; birincil LICENSE dosyası okunamadı — 404); Tencent ailesinde bölge dışlaması yaygın → doğrulanmalı | **26 GB / Lite 24 GB** (DOĞRULANDI README) → 8 GB'ta **çalışmaz**. Win/mac/Linux | README sınırları: insan dışı karakter yok, nesne/çevre yok, çok kişili etkileşim yok, **kusursuz döngü/in-place yok** (DOĞRULANDI) | https://github.com/Tencent-Hunyuan/HY-Motion-1.0 |
| **MoMask** | Kod MIT, ama **HumanML3D/AMASS ile eğitilmiş ağırlık → ticari değil** | düşük (VARSAYIM ~4-6 GB) | Araştırma kalitesi, 20 fps, SMPL | https://github.com/EricGuo5513/momask-codes |
| MDM, T2M-GPT, MotionGPT, MotionLCM | Kod çoğunlukla MIT/Apache; **ağırlıkların hepsi HumanML3D/KIT (AMASS türevi)** → ticari kullanım yok | düşük | Akademik | AMASS lisansı (aşağıda) |
| **AnimationGPT / CombatMotion** | Oyun varlıklarından türetilmiş dövüş veri seti (katana vb. silah tipi etiketli) → kaynak oyun telifi nedeniyle ticari risk (VARSAYIM) | – | Silahlı dövüş metin etiketli tek açık örnek | https://github.com/fyyakaxyy/animationGPT |

### D2. Videodan hareket
- **GVHMR:** ağırlıklar "non-commercial research" (İKİNCİL HF kopyası); SMPL bağımlı. **WHAM:** "research purposes" (İKİNCİL). **4DHumans (HMR2.0):** SMPL bağımlı (VARSAYIM: aynı kısıt). → Hepsi **SMPL model lisansı** nedeniyle ticari üründe Meshcapade lisansı gerektirir (aşağıda). Referans çekim → iç kullanım/blocking için evet, ship edilen klibe doğrudan dönüşüm için hukuken riskli.

### D3. Veri setleri ve lisanslar
| Veri | Lisans | Ticari? | Kaynak |
|---|---|---|---|
| **AMASS** | Yalnız ticari olmayan araştırma/eğitim/sanat; **ticari amaçlı ağ eğitimi açıkça yasak** (DOĞRULANDI arama özeti, lisans sayfası) | Hayır (MPI'den ayrı lisans) | https://amass.is.tue.mpg.de/license.html |
| **SMPL / SMPL-X model** | Akademik; ticari için **Meshcapade** lisansı | Hayır (ücretli) | https://smpl.is.tue.mpg.de/license.html · https://meshcapade.com/assets/body-models |
| **HumanML3D** | AMASS+HumanAct12 türevi → araştırma | Hayır | – |
| **CMU Mocap** | "research and commercial projects için ücretsiz, kaynak belirtin" (İKİNCİL alıntı; resmî sayfa teyit edilmedi). Dönüştürülmüş FBX kopyalarından biri CC BY-NC | Evet (orijinal BVH) — ama silahlı dövüş çok az | https://mocap.cs.cmu.edu/ |
| **Mixamo** | Oyunda kullanım evet, yeniden dağıtım/AI eğitimi hayır | Kısmen | yukarıda |
| **100STYLE** | **CC BY 4.0** (yaratıcı sayfası; İKİNCİL) | Evet (atıfla) — yalnız lokomotion stilleri | https://ianxmason.github.io/100style |
| **LAFAN1 (Ubisoft)** | **CC BY-NC-ND 4.0** (İKİNCİL tutarlı) | Hayır | https://github.com/ubisoft/ubisoft-laforge-animation-dataset |
| **Bandai-Namco Motiondataset 1/2** | README: **CC BY-NC 4.0** (bazı haberler NC-ND der) — her iki halde **ticari değil** | Hayır | https://github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset |
| **BONES-SEED** (Kimodo SOMA-SEED eğitimi) | Kapılı; "akademik + nitelikli startup" için açık; ticari geniş kütüphane ücretli (İKİNCİL). Kimodo SOMA-SEED **ağırlıkları** ise Open Model License ile ticari serbest (DOĞRULANDI) | Ham veri: belirsiz; model çıktısı: evet | https://huggingface.co/datasets/bones-studio/seed |

### D4. SMPL → Unity Humanoid
Yol: SMPL/SOMA eklem rotasyonları → BVH → Blender'da hedef iskelete retarget (kemik eşlemesi + rest-pose düzeltme) → FBX → Unity Humanoid Avatar. Kimodo için resmî BVH dışa aktarım var (DOĞRULANDI, `kimodo.exports.bvh`, tek klip). **Önemli tuzak (VARSAYIM):** Humanoid retarget parmakları ve silah kemiğini (prop bone) taşımaz; silah ucu izi Generic/IK ile ayrıca çözülmeli.

### D5. DÜRÜST HÜKÜM: silahlı dövüşte AI hareket üretimi
1. **Lisans duvarı:** Akademik t2m modellerinin neredeyse tamamı AMASS türevi verilerle eğitildi → **ticari oyunda kullanılamaz**. Ticari temiz seçenek pratikte yalnız **Kimodo SOMA-SEED (Open Model License)**, belki HY-Motion (lisans + 24 GB engeli).
2. **Silah boyutu yok:** Hiçbir açık modelde silah nesnesi, el-nesne teması, kabza tutuşu, iki elli kavrama, kılıç ucu yörüngesi temsil edilmiyor (HY-Motion README nesne/etkileşimi açıkça kapsam dışı sayar; Kimodo silahı anmaz; Text2HOI/HandX makaleleri el-nesne verisinin kıtlığını vurgular).
3. **Oyun hissi yok:** Modeller mocap gerçekçiliğine yakınsar: yumuşak antisipasyon, gerçekçi takip. Aksiyon oyununun ihtiyacı olan **kare doğruluğunda anticipation → active (hitbox penceresi) → recovery**, abartılı smear pozları, hit-stop'a uyumlu "tutma" kareleri, **tempo/BPM'e kilitli zamanlama** (TempoBlade!) bunların hiçbiri metinden güvenilir çıkmıyor.
4. **Döngü/in-place yok, kök hareketi kontrolsüz:** HY-Motion kusursuz döngü ve in-place'i açıkça desteklemiyor (DOĞRULANDI). Oyun klibi çoğunlukla in-place + kontrollü root motion ister.
5. **8 GB:** HY-Motion çalışmaz; Kimodo yalnız metin kodlayıcı CPU'ya alınarak (İKİNCİL) çalışır.

**Daha güvenilir hibrit (ÖNERİLEN):**
`Anahtar poz kütüphanesi (insan onaylı, parametrik) → pose-to-pose zamanlama (frame verisi, BPM'e bağlı) → eğri şablonları (ease/overshoot/hold) → IK (silah tutuşu, iki el, ayak kilidi) → fizik/yay tabanlı ikincil hareket (pelerin, saç, kristal parçalar, silah titreşimi) → Unity'de Playables/Animation Rigging ile katmanlama`.
Kimodo burada **yalnız ara kare/ lokomotion ve "blocking" önerisi** için ve keyframe/end-effector kısıtı ile kullanılabilir: bizim poz kütüphanemizi kısıt olarak verip arasını doldurtmak (bu, makalenin desteklediği kullanım; DOĞRULANDI kısıt tipleri). Bu, AI'yı sanatçı değil "inbetweener" yapar — gerçekçi rol.

---

## E. Prosedürel / kural tabanlı animasyon

- **Blender Python (bpy):** `pose_bone.rotation_quaternion` + `keyframe_insert`, F-Curve `keyframe_points[i].interpolation/handle_*` ile eğri kontrolü, NLA ile katmanlama; `--background` modda tamamen başsız üretim mümkün (DOĞRULANDI genel Blender API; somut örnek repo aranmadı). IK: Blender IK constraint + "bake action" ile sonradan FK'ye pişirme.
- **Unity Animation Rigging:** Unity 6.6'da **core package** oldu (DOĞRULANDI: "New in Unity 6.6" / 6000.6 manual). TwoBoneIKConstraint, MultiAim, MultiParent (silahı el↔sırt arasında geçirme), DampedTransform (ikincil hareket), ChainIK. Projede **henüz manifestte yok** (DOĞRULANDI). VARSAYIM: core paket de manifest'e eklenerek etkinleşir.
- **İki elli tutuş:** Ana el silahı taşır (parent), ikinci el TwoBoneIK hedefini silah üzerindeki "grip_secondary" soketine bağlar; dirsek ipucu (hint) poz kütüphanesinden. Kanıtlanmış, deterministik yöntem.
- **Playables:** AnimationMixerPlayable / AnimationLayerMixerPlayable + AvatarMask ile üst gövde saldırısı + alt gövde lokomotion; ritim kilitli zamanlamada `PlayableGraph` manuel `Evaluate(dt)` ile beat'e senkron (VARSAYIM: TempoBlade'in mevcut combat-v3 mimarisine bakılmadı).
- **Güç:** Tam kontrol, kare doğruluğu, hitbox/olay verisiyle aynı kaynaktan üretim, tekrar üretilebilir, lisans temiz, 8 GB sorunu yok, LLM ajanının en iyi yaptığı iş (yapılandırılmış veri yazmak).
- **Sınır (dürüst):** Ağırlık transferi, nefes, mikro hareket, tam vücut koordinasyonu (kalça-omuz karşı rotasyon) pozlarla taklit edilir ama "mocap canlılığı" çıkmaz; yürüme/koşu döngüsü prosedürelde zor → lokomotion için Kimodo/CMU/100STYLE (ticari uygun) kullanılmalı. İyi poz kütüphanesi **bir kez insan gözüyle** kurulmak zorunda; AI pozu sıfırdan "güzel" önermiyor (VARSAYIM).

**Karar:** ÖNERİLEN: Saldırı/yetenek/hit-react klipleri = prosedürel poz + eğri + IK + Unity'de ikincil hareket. YEDEK: Kimodo ara kare doldurma. KAÇIN: Saldırı klibini tamamen metin→hareketten almak.

---

## F. Retarget

| Araç | Durum | Kaynak |
|---|---|---|
| **Rokoko Studio Live (Blender)** | Retarget özelliği **ücretsiz, premium gerekmez** (DOĞRULANDI Rokoko destek makalesi); canlı yayın ücretli. Repo lisansı teyit edilmedi | https://support.rokoko.com/hc/en-us/articles/4410463481489 |
| **Auto-Rig Pro** | Ücretli (~50 USD tam), Unity/Unreal FBX dışa aktarım + Remap; açık kaynak değil. Unity Humanoid'de 3 omurga kemiği sorunu raporu (İKİNCİL) | https://superhivemarket.com/products/auto-rig-pro |
| **Blender yerleşik/açık alternatifler** | Copy Rotation constraint + bake; "blender-skeletal-motion-animate" (Rokoko çatalı, arşivlenmiş) | https://github.com/V-Sekai/blender-skeletal-motion-animate |
| **Unity Humanoid** | Avatar eşlemesi ile otomatik retarget; parmak/prop kemiği/twist sınırlı, kök hareketi ayarları | Unity doküman |

**Karar:** ÖNERİLEN: Tüm karakterler tek **ortak oyun iskeleti** (Humanoid uyumlu, 4 omurga değil 3'te Avatar eşlemesine dikkat) → retarget ihtiyacını en aza indir; dış hareket (Kimodo BVH, CMU) **Blender'da betikli constraint-bake** ile. YEDEK: Rokoko eklentisi (GUI ağırlıklı, betikle sınırlı otomasyon – VARSAYIM). KAÇIN: Her karakter için ayrı iskelet.

---

## G. Ajan ↔ DCC köprüleri

| Köprü | Durum | Kaynak |
|---|---|---|
| **blender-mcp (ahujasid)** | **v2.4.0'dan itibaren GPL-3.0+** (önceki ≤2.3.4 MIT) (DOĞRULANDI). 12 araç: `execute_blender_code`, `look` (çok açılı render!), `generate_3d` (Rodin/Tripo/Hunyuan/Meshy — **bulut, ücretli**), Sketchfab/PolyHaven. **Soket kimlik doğrulamasız** → yalnız localhost. Varsayılan anonim telemetri; `DISABLE_TELEMETRY=true` ile kapanır (DOĞRULANDI) | https://github.com/ahujasid/blender-mcp |
| **Resmî Blender Lab MCP** | projects.blender.org/lab/blender_mcp; eklenti + ayrı MCP süreci, TCP soket; arka plan (background) modda ertelenmiş yanıt desteklenmez (DOĞRULANDI readme). Blender 5.1+ ve v1.0.3 (2026-09-11) (İKİNCİL). blender.org: "LLM kodunu korumasız çalıştırır" uyarısı (İKİNCİL) | https://projects.blender.org/lab/blender_mcp |
| **Unity resmî MCP** (`com.unity.ai.assistant`) | Unity 6+, açık beta 2026-05-11; **Unity aboneliği gerekir** (kredi harcamaz); Project Settings > AI > Unity MCP (İKİNCİL arama özeti, Unity blog/doküman) | https://unity.com/blog/unity-ai-mcp-how-to-get-started · https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.11/manual/integration/mcp-overview.html |
| **CoplayDev/unity-mcp** | **MIT**, **v10.0.0 (2026-06-30)**, Unity 2021.3–6.x, 48 araç (DOĞRULANDI README) | https://github.com/CoplayDev/unity-mcp |
| **Unity CLI** (`unity`, 2026-07-20 duyuru) | Çalışan Editor'e `unity command eval "<C#>"` (Roslyn, ana iş parçacığı, güvenlik token'ı); `com.unity.pipeline` paketi gerekir (İKİNCİL Unity blog özeti). Bu oturumda `unity:unity-cli` skill'i de var | https://unity.com/blog/meet-the-unity-cli |
| **Batchmode `-executeMethod`** | Editor klasöründe statik metot; istisna → çıkış kodu 1 (DOĞRULANDI Unity 6.6 manual özeti). Deterministik CI/ithalat için en sağlam yol | https://docs.unity.com/en-us/engine/6000.6/manual/unity-editor/command-line-arguments/run-unity.md |

**Karar:**
- **ÖNERİLEN (üretim hattı):** **Başsız, deterministik betikler**: `blender --background --python build_asset.py -- spec.json` ve `Unity -batchmode -projectPath … -executeMethod AssetStudio.Import.Run -quit`. MCP'ler değil, **spec dosyası + betik** gerçeğin kaynağı olmalı; ajan spec yazar, betik üretir. Tekrarlanabilirlik ve CI için tek doğru yol.
- **ÖNERİLEN (etkileşimli iterasyon/denetim):** blender-mcp `look` ile çok açılı görsel kontrol (zaten oturumda var). Unity tarafında **Unity CLI `command eval`** veya CoplayDev unity-mcp (MIT, ücretsiz).
- **YEDEK:** Resmî Blender Lab MCP (daha küçük yüzey, Blender 5.1+), Unity resmî MCP (abonelik gerektirir).
- **KAÇIN:** MCP soketini ağa açmak; `generate_3d` bulut üreticilerini hatta gizli maliyet olarak bırakmak; blender-mcp GPL-3 kodunu kendi dağıtılan aracımıza gömmek (yalnız araç olarak kullanmak sorun değil — VARSAYIM).

---

## H. Parametrik sert yüzey (silah) modelleme

- **Blender Geometry Nodes + bpy/bmesh:** Profil eğrisi (bıçak kesiti) × yol eğrisi (bıçak omurgası) → Curve to Mesh; kabza = döndürülmüş profil (Screw/Revolve); muhafız = simetrik ekstrüzyon + bevel; kristal oyuklar = Boolean (Exact) + bevel modifier; ağırlıklı normaller (Weighted Normal) ile sert yüzey gölgeleme. Tüm parametreler (uzunluk, genişlik, eğrilik, kristal sayısı, "fracture" kesik açıları) JSON'dan sürülür; pivot/soket (grip_primary, grip_secondary, tip, trail_start/end) betik tarafından **kesin koordinatla** yerleştirilir → IK ve VFX trail için hayati. (VARSAYIM: belirli açık örnek repo bu araştırmada aranmadı/doğrulanmadı.)
- **SDF yaklaşımı:** SDF (ör. `sdf` Python, libfive) ile organik-kristal birleşimler; ama sonuç yine marching cubes → retopo gerekir. Kristal/obsidyen kırık yüzeyler için Voronoi fracture (Blender Cell Fracture eklentisi, gömülü) daha doğrudan.
- **CadQuery/build123d (OpenCascade, Apache-2.0):** Kesin B-rep, fillet/chamfer mükemmel; STEP/STL çıktısı, üçgenleme kontrolü iyi ama UV yok, oyun pipeline'ına ek adım (VARSAYIM).

**Karar:** ÖNERİLEN: **Blender bmesh/Geometry Nodes parametrik silah üreticisi** (modüler parça kütüphanesi: bıçak/muhafız/kabza/topuz/kristal çekirdek × parametre). Bu, Astral Fracture'ın "obsidyen + kristal + kontrollü neon" dilini kural olarak kodlamaya da izin verir (emisyon maskesi = kristal yüz ID'si → vertex color/UV2). YEDEK: CadQuery/build123d kesin parçalar. KAÇIN: Silahları görsel→3D AI ile üretmek.

---

## I. Otomatik kalite denetimi

| Kontrol | Yöntem / araç | Durum |
|---|---|---|
| Manifold, açık kenar, ters normal, dejenere yüz, kendiyle kesişme | Blender **3D-Print Toolbox** (gömülü eklenti, betiklenebilir), `bmesh` sorguları; **trimesh** (`is_watertight`, `is_winding_consistent`) — trimesh MIT (VARSAYIM) | ÖNERİLEN |
| UV: örtüşme, texel yoğunluğu, dışarı taşma | bmesh UV döngüsü üzerinden alan/örtüşme hesabı; xatlas istatistikleri | ÖNERİLEN (kendi betik) |
| Üçgen bütçesi, LOD oranları, malzeme sayısı, kemik/etki sayısı (≤4) | Unity `AssetPostprocessor` + `-executeMethod` doğrulayıcı | ÖNERİLEN |
| **Ayak kayması / zemine gömülme / jitter** | Tanımlar: temas karesinde (ayak yüksekliği < ~5 cm) yatay hız > eşik (CleanMDM: 0.1 m/s; Kimodo benchmark: toe 0.05 m eşik) (DOĞRULANDI metrik dokümanları). Kimodo benchmark kodu (`benchmark/parse_folder.py`) referans | ÖNERİLEN: kendi Python/C# ölçeri |
| **Mesh penetrasyonu (kol-gövde, silah-gövde)** | Her kare için kemik kapsülleri veya düşük poli proxy ile çarpışma sorgusu (Unity Physics.ComputePenetration veya trimesh proximity) | ÖNERİLEN (VARSAYIM yöntem) |
| Silah ucu yörüngesi / hitbox penceresi tutarlılığı | Soket (tip) konumunu kare kare örnekle; aktif karelerde menzil/yay hesabı | ÖNERİLEN (oyuna özgü) |
| **Çok açılı render + VLM denetimi** | Blender'da sabit kamera seti (izometrik oyun açısı + 4 yan + üst), sabit ışık; blender-mcp `look` aynı işi etkileşimli yapar (DOĞRULANDI araç). VLM'e Art Bible referans görselleri + kontrol listesi ver; **VLM puanı yalnız işaretleyici**, kesin ret/kabul ölçülebilir kontrollerden gelmeli | ÖNERİLEN (sınırlı güven) |

**Not (dürüst):** VLM'ler siluet/renk paleti/"neon miktarı"nda yardımcı; topoloji, skin hatası, 2-3 karelik pop, ayak kayması gibi hataları güvenilir yakalamaz → bunlar sayısal ölçülmeli.

---

## J. GPU sınıfına göre ne çalışır

| İş | 8 GB (mevcut RTX 4060 Laptop) | 12 GB | 16 GB | 24 GB |
|---|---|---|---|---|
| TripoSG geometri | Evet (resmî min 8 GB; sınırda) | Rahat | Rahat | Rahat |
| TRELLIS.2 | Yalnız topluluk low-vram, 512³, ~2 dk/varlık (İKİNCİL) | 512³ rahat, 1024³ belki | 1024³ (İKİNCİL "önerilen 16 GB+") | Resmî min |
| Hunyuan3D 2mini şekil | Evet (6 GB) | Evet | +doku (16 GB) | Evet |
| Hunyuan3D 2.1 şekil / doku | Şekil low-vram ile belki; doku hayır | Şekil | Şekil; doku offload ile | Doku (21 GB) evet; ikisi birlikte 29 GB hayır |
| Direct3D-S2 | Hayır/sınırda (512 için 10 GB) | 512 | 512 | 1024 |
| UniRig çıkarım | Evet (8 GB resmî) | Evet | Evet | Evet |
| Kimodo | Metin kodlayıcı CPU'da (İKİNCİL <3 GB) | Aynı | Aynı | Tam GPU (~17 GB, İKİNCİL) |
| HY-Motion | Hayır | Hayır | Hayır | Lite (24 GB) sınırda |
| Blender betik/GN/bake, Unity batch | Evet | Evet | Evet | Evet |

Laptop GPU uyarısı (VARSAYIM): uzun toplu üretimde termal kısıtlama ve paylaşılan VRAM taşması (WDDM) hızı ciddi düşürür; aynı anda Unity Editor açıkken VRAM ~1-2 GB daha azdır.

---

## K. "Kaliteli üretim nerede teknik olarak mümkün değil" — net cevap

1. **Oyuna hazır, kenar akışlı, animasyona uygun karakter topolojisi AI'dan doğrudan:** mümkün değil (hiçbir açık model quad/edge-flow üretmiyor).
2. **Ölçü/pivot hassasiyetli sert yüzey silah AI'dan:** mümkün değil → parametrik üretim.
3. **Ticari lisanslı + silahlı + oyun zamanlamalı metin→hareket:** mümkün değil (veri lisansı + silah temsili yok + zamanlama kontrolü yok). Yalnız Kimodo SOMA-SEED lisans olarak temiz, ama silahı bilmez.
4. **Non-humanoid düşmana güvenilir otomatik rig:** kısmen; insan düzeltmesi şart (UniRig kendi README'sinde eksik kemiğin skin'i bozduğunu söyler).
5. **Stil tutarlılığı (Astral Fracture'ın kontrollü neonu) AI dokusundan:** güvenilir değil → shader + kural tabanlı emisyon maskesi.
6. **8 GB'ta 24 GB+ modelleri (TRELLIS.2 tam, HY-Motion, Hunyuan 2.1 doku) üretim hızında çalıştırmak:** pratikte değil.

Mümkün ve güçlü olan: düzensiz prop/kaya/kristal/arka plan geometrisi (AI 3D + otomatik retopo), parametrik silah/mimari modül üretimi, prosedürel saldırı klipleri, ajanla sürülen başsız Blender/Unity betikleri, sayısal kalite kapıları.

---

## L. Açık sorular / doğrulanamayanlar
- HY-Motion 1.0 lisans metni (birincil dosya 404) — bölge dışlaması var mı?
- UniRig ve RigAnything resmî kod lisansı (README'de yok).
- nvdiffrast güncel lisansı (ticari kısıt hâlâ var mı) — TRELLIS.2 doku pişirmesini etkiler.
- Hunyuan "Territory" dışlamasının **çıktıların** AB'de satılan oyunda bulunmasını kapsayıp kapsamadığı.
- BONES-SEED ham veri lisansı; Kimodo çıktısının bu veriden bağımsız ticari serbestliği (model kartı "ready for commercial use" der).
- Step1X-3D, PartCrafter VRAM; Kimodo resmî VRAM.
- Blender'ın yerel kurulum yolu/sürümü (Blender Lab MCP 5.1+ ister).
- Unity resmî MCP aboneliği kullanıcıda var mı?
