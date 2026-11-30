# 06 · Yerel üretim araçları envanteri (Asset Studio)

Tarih: 2026-11-30 (yaklaşık 04:00, UTC+3). Makine: Windows 11 Pro 10.0.26300. Yalnız salt okunur komutlar çalıştırıldı. Unity açılmadı, build alınmadı, ücretli API çağrılmadı. İstisna: kurulu Blender bir kez `-b --factory-startup --python-expr` ile başlatıldı; yalnız sürüm yazdırdı, dosya yazmadı. Canlı Blender'a iki salt okunur durum sorgusu gönderildi (`get_addon_status`, `mpfb_get_status`).

Etiketler: **DOĞRULANDI** = bu oturumda komut çıktısıyla görüldü. **VARSAYIM** = genel bilgiye dayanan, burada ölçülmemiş tahmin.

## 1. Özet tablo

| Araç | Durum | Sürüm | Yol | Başsız (CLI/batch) |
|---|---|---|---|---|
| GPU | VAR | RTX 4060 Laptop, 8188 MiB VRAM (ölçüm anında 1001 MiB dolu), sürücü 621.14 | `nvidia-smi` | — |
| RAM / CPU | VAR | 31,7 GB / i7-13700H, 14 çekirdek, 20 iş parçacığı | — | — |
| Disk | VAR | C: **51,6 GB boş** (878,7 GB dolu), D: 481,9 GB boş | — | — |
| Blender | VAR (tek kurulum) | **5.3.0** (build 2026-11-10) | `D:\SteamLibrary\steamapps\common\Blender\blender.exe` (Steam) | **EVET**: `-b` testi 0,8 sn, `bpy.app.background=True` |
| Blender MCP (mcp-for-blender) | VAR, çalışıyor | addon 2.0, protokol 16 (sunucu 17 bekliyor, **güncel değil**) | `%APPDATA%\Blender Foundation\Blender\5.3\scripts\addons\blender_mcp.py`; MCP komutu `uvx mcp-for-blender` | Hayır, canlı GUI Blender gerekir |
| DCC MCP Blender eklentisi | VAR, çalışıyor | 0.2.30 | `...\5.3\extensions\user_default\dcc_mcp_blender\` | Kısmen: Blender içinde HTTP sunucusu |
| DCC MCP Core (CLI/gateway) | VAR, sunucu çalışıyor (PID 90720) | 0.20.55 | `C:\Users\Monster\AppData\Local\dcc-mcp\bin\dcc-mcp-cli.exe`, `dcc-mcp-server.exe` | EVET (CLI) |
| MPFB | VAR (5.2 ve 5.3) | 2.0.18 | `...\5.3\extensions\blender_org\mpfb\` | EVET (bpy içinden) |
| MPFB Bridge | KURULU, **sunucu kapalı** | 0.3.0 | `...\5.3\extensions\user_default\mpfb_bridge\`; MCP: `C:\Users\Monster\AI-Tools\mpfb-mcp\.venv\Scripts\mpfb-mcp.exe` | Hayır (canlı Blender + panelden başlatma) |
| Rigify | VAR (Blender ile gelir) | 5.3 yerleşik | `addon_utils` içinde `rigify` modülü | EVET |
| Unity Editor | VAR | 6000.0.29f1, 6000.3.1f1, **6000.6.5f1** | `C:\Program Files\Unity\Hub\Editor\<sürüm>\Editor\Unity.exe` | Teknik olarak EVET, **şu an TempoBlade için ENGELLİ** (bölüm 4) |
| Unity Hub | VAR, çalışıyor | 4.0.2 (Store paketi) | `C:\Program Files\WindowsApps\UnityTechnologies.UnityHub_4.0.2...` | — |
| `unity` CLI | VAR | (sürüm çağrılmadı; `--help` çalıştı) | `C:\Users\Monster\AppData\Local\Unity\bin\unity.exe` | EVET (build/test/run/command/mcp alt komutları) |
| Python (py launcher) | VAR | 3.14 (varsayılan), 3.13, 3.12, 3.11, 3.10 | `C:\Python314\`, `%LOCALAPPDATA%\Programs\Python\Python31x\` | EVET |
| uv / uvx | VAR | — | `...\Python313\Scripts\uv.exe` / `uvx.exe` | EVET |
| Node | VAR | v24.14.0 | `C:\Program Files\nodejs\node.exe` | EVET |
| ffmpeg | VAR | 6.1.1 essentials (gyan.dev) | `C:\Windows\system32\ffmpeg.exe` | EVET |
| Ollama | VAR | 0.40.11 (0.40.19 güncellemesi var) | `%LOCALAPPDATA%\Programs\Ollama\ollama.exe` | EVET |
| Docker | VAR | 29.8.2 | `%LOCALAPPDATA%\Programs\DockerDesktop\resources\bin\docker.exe` | EVET (daemon durumu ölçülmedi) |
| ComfyUI (portable) | VAR | python_embeded 3.13.9, torch 2.10.0+cu130, CUDA kullanılabilir | `D:\ComfyUI_windows_portable\` | EVET (`run_nvidia_gpu.bat` / API; bu oturumda başlatılmadı) |
| codex CLI | VAR | codex-cli 0.171.0 | `%APPDATA%\npm\codex.ps1` | EVET |
| agy (Antigravity) | VAR | 1.5.20 | `%LOCALAPPDATA%\Microsoft\WinGet\Packages\Google.AntigravityCLI_...\agy.exe` | EVET (varsayım: `--version` dışı denenmedi) |
| gemini CLI | VAR | 0.70.0 | `%APPDATA%\npm\gemini.ps1` | EVET |
| git | VAR | — | `C:\Program Files\Git\cmd\git.exe` | EVET |
| Yerel image-to-3D (TRELLIS / Hunyuan3D / TripoSR / InstantMesh) | **YOK** | — | `C:\AvenoxData`, `C:\Users\Monster`, `D:\` derinlik 2'de ad eşleşmesi yok; ComfyUI `custom_nodes` yalnız `ComfyUI-Manager`, `ComfyUI_IPAdapter_plus` | — |

## 2. Donanım (DOĞRULANDI)

- `nvidia-smi`: `NVIDIA GeForce RTX 4060 Laptop GPU, 8188 MiB, 1001 MiB, 621.14`.
- RAM 31,7 GB (`Win32_ComputerSystem.TotalPhysicalMemory`). CPU `13th Gen Intel(R) Core(TM) i7-13700H`, 14 çekirdek / 20 mantıksal.
- Disk: C: 51,6 GB boş, D: 481,9 GB boş. **Sonuç:** büyük model ağırlıkları, ComfyUI modelleri ve render önbellekleri D:'ye konmalı. C: dar.

## 3. Blender

### 3.1 Kurulum (DOĞRULANDI)
- Tek `blender.exe`: `D:\SteamLibrary\steamapps\common\Blender\blender.exe`. Program Files, `%LOCALAPPDATA%\Programs`, WindowsApps (Appx sorgusu boş), `C:\AvenoxData` içinde yok. PATH'te `blender` yok, tam yol kullanılmalı.
- `--version` çıktısı: `Blender 5.3.0`, build date 2026-11-10. Steam kurulumu kendini güncelleyebilir. **Risk:** sürüm sabitlenemez, hat sürüm kontrolü yapmalı.
- Kullanıcı ayar klasörleri: `%APPDATA%\Blender Foundation\Blender\5.2` ve `5.3`. 5.2 bir önceki Steam sürümünden kalmış (bilgi notu `knowledge/concepts/blender-mpfb-ilk-karakter.md` satır 10: 2026-11-08'de Blender 5.2.3 LTS kullanılmış).

### 3.2 Başsız çalıştırma (DOĞRULANDI)
`blender.exe -b --factory-startup --python-expr "..."` komutu 0,8 sn'de `HEADLESS_OK 5.3.0 True` yazdı. GUI Blender (PID 88800) açıkken ikinci bir arka plan süreci sorunsuz başladı. `-b -P script.py` hattı kullanılabilir. Projede bu kalıp zaten var: `ArtSource/Props/props_builder.py` satır 3, `blender.exe -b --factory-startup -P ArtSource/Props/props_builder.py`.
- Not: `--factory-startup` kullanıcı eklentilerini (MPFB, dcc_mcp) yüklemez. MPFB gerektiren başsız iş için `--factory-startup` kaldırılmalı ya da betik içinde `addon_utils.enable("bl_ext.blender_org.mpfb")` çağrılmalı (VARSAYIM: modül adı Blender 5 uzantı adlandırmasından çıkarıldı, denenmedi). Rigify `--factory-startup` ile de modül listesinde görünüyor (DOĞRULANDI), etkinleştirilmesi gerekir.

### 3.3 Eklenti ve uzantılar (DOĞRULANDI, dizin listesi)
| Klasör | 5.2 | 5.3 |
|---|---|---|
| `scripts/addons/blender_mcp.py` (mcp-for-blender addon, `bl_info` version (2,0), satır 36) | var (+ `.bak`) | var |
| `extensions/blender_org/mpfb` (id `mpfb`, version `2.0.18`) | var | var |
| `extensions/user_default/mpfb_bridge` (version `0.3.0`) | var | var |
| `extensions/user_default/dcc_mcp_blender` (version `0.2.30`, `blender_version_min = "4.5.0"`) | yok | var |
| `extensions/.local/lib` | yok | var (uzantı wheel'leri) |

`dcc_mcp_blender` içinde hazır modüller: `_asset_pipeline_ops.py`, `_asset_build_ops.py`, `_rigging_ops.py`, `_animation_ops.py`, `_nla_ops.py`, `_interchange_ops.py`, `_uv_ops.py`, `_material_pipeline_ops.py`, `_multiview_ops.py`, `_comfyui_publish_ops.py`, `_render_job_ops.py`, `_provenance.py` vb. Asset Studio için en ilgili olanlar interchange (FBX/GLB), rigging, NLA ve multiview render modülleri.

### 3.4 Canlı Blender MCP hangi Blender'a bağlı? (DOĞRULANDI)
- Çalışan tek süreç: `blender` PID 88800, yol `D:\SteamLibrary\...\blender.exe`, pencere başlığı `(Unsaved) — Blender 5.3.0`.
- Bu süreç dinliyor: `127.0.0.1:9876` (mcp-for-blender addon soketi) ve `127.0.0.1:63770` (DCC MCP Blender HTTP sunucusu; günlük `C:\Users\Monster\AppData\Local\dcc-mcp\log\dcc-mcp-blender.88800.20261130.log`, 51 skill keşfetti).
- `mcp__blender__get_addon_status` yanıtı: `blender_version: 5.3.0`, `addon_version [2,0]`, `protocol_version 16`, `expected_protocol_version 17`, `up_to_date: false`. Tüm kütüphaneler (polyhaven, sketchfab, polypizza) ve üreticiler (tripo, hunyuan3d, hyper3d, meshy) **off**. `media: image/video "not in this addon version"`. Telemetri kapalı. Güncelleme komutu `uvx mcp-for-blender install-addon` (çalıştırılmadı).
- `mcp__mpfb__mpfb_get_status`: **bağlanamadı**, `127.0.0.1:9877` kapalı. MPFB Bridge kurulu ama komut sunucusu panelden başlatılmamış.
- **Sonuç:** canlı Blender MCP = Steam Blender 5.3.0, PID 88800, kaydedilmemiş sahne. Aynı Blender'a iki MCP yolu bağlı: mcp-for-blender (9876) ve DCC MCP (63770). MPFB MCP üçüncü yol, şu an kapalı.

## 4. Unity

### 4.1 Editörler ve CLI (DOĞRULANDI)
- `C:\Program Files\Unity\Hub\Editor\`: `6000.0.29f1`, `6000.3.1f1`, `6000.6.5f1`.
- `unity --help` alt komutları: `build` ("Spawns the editor in batch mode"), `test`, `run` (batch mode), `command|cmd` (çalışan editöre komut), `recompile`, `status`, `mcp` ("MCP server and client configuration for Unity Editor"), `pipeline`, `job`, `open/close`.
- `unity status --json`: `STATUS_NO_INSTANCES`, ileti: Pipeline paketi kurulu editör yok. Yani `unity command/recompile/mcp` canlı editörü süremez; bunun için TempoBlade'e Pipeline paketi gerekir (`unity pipeline install`, çalıştırılmadı; proje paketi değişikliği kullanıcı onayı ister, bkz. `AGENTS.md` `unity-editor-safe-setup`).

### 4.2 Editör açık mı, proje kilitli mi? (DOĞRULANDI)
- `Unity.exe` PID 27784: pencere `TempoBlade - Hub - Windows, Mac, Linux - Unity 6.6 (6000.6.5f1) <DX12>`, komut satırı `-projectpath C:\AvenoxBrain\Projects\TempoBlade` (Hub'dan açılmış).
- PID 2408 ve 3208: aynı projenin `AssetImportWorkerHW1/HW2` batch işçileri (`-parentPid 27784`).
- `C:/AvenoxBrain/Projects/TempoBlade/Temp/UnityLockfile` **mevcut**.
- **Sonuç:** TempoBlade için `Unity.exe -batchmode -projectPath ...` (ve `unity build/test/run`) şu an çalışmaz; Unity aynı projeyi ikinci kez açmayı kilit nedeniyle reddeder. Batch içe aktarma ya da prefab kurulumu için ya editör kapatılmalı ya da açık editör içinden çalışılmalı (MCP/Pipeline paketi ya da editör menü aracı). Alternatif: projenin ayrı bir kopyasında/worktree'de batch (VARSAYIM: `Library` yeniden içe aktarma süresi uzun olur).
- Not: süreç komut satırında Hub oturum token'ı geçiyor; değeri bu rapora yazılmadı.

### 4.3 `Packages/manifest.json` (DOĞRULANDI, `Packages/manifest.json` satır 2-59)
| Paket | Durum |
|---|---|
| unity-mcp / `com.coplaydev.unity-mcp` / MCP for Unity | **YOK** |
| `com.unity.ai.*` (Assistant/Generators) | **YOK** |
| `com.unity.formats.fbx` (FBX Exporter) | **YOK** |
| `com.unity.animation.rigging` | **YOK** |
| `com.unity.recorder` | **YOK** |
| `com.unity.pipeline` (unity CLI'nin editör sürücüsü) | **YOK** |
| `com.unity.cinemachine` | VAR, 6.6.0 (satır 11) |
| `com.unity.timeline` | VAR, 6.6.0 (satır 20) |
| `com.unity.render-pipelines.universal` | VAR, 17.6.0 (satır 18) |
| `com.unity.test-framework` | VAR, 1.8.0 (satır 19) |
| `com.unity.2d.animation`, `aseprite`, `psdimporter` | VAR |

`Packages/` altında yerel/gömülü paket yok (yalnız `manifest.json`, `packages-lock.json`). Proje kökünde `.mcp.json` yok. `~/.claude.json` içinde TempoBlade için proje düzeyi MCP sunucusu tanımlı değil.

## 5. Python, Node, ffmpeg, Docker, Ollama

- `py -0p` (DOĞRULANDI): 3.14 `C:\Python314\python.exe` (varsayılan), 3.13/3.12/3.11/3.10 `%LOCALAPPDATA%\Programs\Python\Python31x\python.exe`.
- İlgili paketler (`pip list`, DOĞRULANDI):
  - 3.14: numpy 2.4.4, pillow 12.2.0
  - 3.13: numpy 2.2.4, pillow 12.0.0
  - 3.12, 3.11: hiçbiri
  - 3.10: numpy 2.2.0, pillow 11.0.0, **torch 2.5.1+cu124**
  - Hiçbir sistem Python'unda **trimesh, pygltflib, open3d, bpy, diffusers, transformers, mcp, rembg, onnxruntime yok**.
  - ComfyUI gömülü Python: 3.13.9, torch 2.10.0+cu130, `torch.cuda.is_available()=True`.
  - Proje venv'leri (`C:\AvenoxData\Environments\...`: Kiyafet, VisionForge, VoxForge) taranmadı; bunlar başka projelere ait.
- Node v24.14.0, ffmpeg 6.1.1, Docker 29.8.2 (DOĞRULANDI). Docker daemon'un açık olup olmadığı ölçülmedi.
- Ollama 0.40.11 modelleri (DOĞRULANDI): `qwen3-vl:4b-instruct` (3,3 GB), `qwen3-vl:4b` (3,3 GB), `gemma3:4b` (3,3 GB). Görsel-dil modelleri, render kontakt tabakalarını yerelde ön değerlendirmek için kullanılabilir (VARSAYIM: kalite yetersiz olabilir, sanat kabulü yerine geçmez).

## 6. C:\AvenoxData ve yerel AI modelleri (DOĞRULANDI)

- `C:\AvenoxData\locations.json` 17 kaynak tanımlıyor: Kiyafet venv'leri, VisionForge venv, VoxForge venv/veri/Coqui modeli, MediaTracker arşivleri, GameLocalizer, party-builds. **3D/görsel üretimle ilgili kaynak yok.**
- `C:\AvenoxData\Models`: yalnız ses/konuşma modelleri (Coqui XTTS v2, VoxCPM2, chatterbox, faster-whisper-large-v3, spkrec-ecapa). 3D modeli yok.
- **ComfyUI** `D:\ComfyUI_windows_portable\` (locations.json'da kayıtlı değil):
  - custom_nodes: `ComfyUI-Manager`, `ComfyUI_IPAdapter_plus`.
  - checkpoints: `DreamShaperXL_Lightning.safetensors`, `sdxl_lightning_4step.safetensors`; loras: `dark_gothic_fantasy_xl_3.01.safetensors`; upscale: `realesrganX4plus_v1.pt`; vae: `ae.safetensors` (FLUX VAE adı) + taesd/taef1 önizleme kodçözücüleri.
  - Yani SDXL tabanlı konsept/doku üretimi yerelde mümkün. Hunyuan3D/TRELLIS düğümü veya ağırlığı yok.

## 7. GPU yerel image-to-3D kaldırır mı?

DOĞRULANDI kısım: 8 GB VRAM, 32 GB RAM, D:'de 480 GB, CUDA'lı torch (ComfyUI ortamı). Kurulu image-to-3D yok.

VARSAYIM (genel bilgi, burada denenmedi):
- **TRELLIS (v1, image-large):** resmi gereksinim en az 16 GB VRAM. 8 GB'ta topluluk düşük bellek kipleriyle yavaş/kısıtlı çalışabilir; güvenilir değil. **TRELLIS.2** daha ağır (24 GB sınıfı), kaldırmaz.
- **Hunyuan3D-2 mini / 2.0 yalnız şekil:** yaklaşık 5-6 GB VRAM, 8 GB'ta çalışır. **Doku üretimi (paint)** 2.0'da yaklaşık 16 GB, 2.1'de daha fazla ister; 8 GB'ta ancak CPU offload/düşük bellek çatallarıyla (ör. Hunyuan3D-2GP) ve uzun sürelerle mümkün.
- **TripoSR / Stable Fast 3D / InstantMesh:** 6-8 GB içinde çalışır, kalite düşük-orta, oyun kalıbı için yeniden topoloji gerekir.
- **Değerlendirme:** bu dizüstüde yerel image-to-3D yalnız "şekil taslağı" (prop, silah, aksesuar bloğu) için gerçekçi. Doku ve karakter kalitesi için bulut üretici (Tripo/Meshy/Hunyuan bulut) ya da Blender'da prosedürel + MPFB hattı daha güvenli. Laptop GPU'da uzun koşularda ısıl kısma beklenir. C:'de 51 GB boş olduğundan ağırlıklar D:'ye kurulmalı.

## 8. Ajan CLI'ları ve MCP yapılandırması

- Sürümler (DOĞRULANDI): codex-cli 0.171.0, agy 1.5.20, gemini 0.70.0, dcc-mcp-cli/server 0.20.55.
- `C:\Users\Monster\.claude.json` global `mcpServers` (yalnız ad ve komut):
  - `blender`: `uvx mcp-for-blender`
  - `mpfb`: `C:\Users\Monster\AI-Tools\mpfb-mcp\.venv\Scripts\mpfb-mcp.exe`
- Proje düzeyi `UnityMCP` (hepsi `uvx --from mcpforunityserver==... mcp-for-unity`):
  - `C:/UnityProjeler/PulseForge` (10.1.0), `C:/BitirmeProjesi/butterfly-effect` (10.3.0), `C:/PartyProMax/party-pro-max` (10.3.0, `--offline`). Bunlar eski yollar. **TempoBlade için tanımlı değil**, TempoBlade manifest'inde de Unity tarafı paketi yok.
- `C:\Users\Monster\.claude\settings.json`: etkin eklentiler `claude-mem@thedotmack`, `dcc-mcp@dcc-mcp`. `mcpServers` alanı yok. Token/anahtar değerleri okunmadı ve yazılmadı.
- **dcc-mcp nedir:** `C:\Users\Monster\.claude\plugins\marketplaces\dcc-mcp\plugins\dcc-mcp\.claude-plugin\plugin.json` sürüm 0.19.121 (eklenti), açıklama "Discover and control 37 released creative applications plus 1 current Core application routes". Anahtar kelimeleri arasında Blender, Unity Editor, Unreal, Godot, Maya, Houdini, ComfyUI, Substance Painter/Designer, Krita, GIMP, Photoshop, ZBrush, MotionBuilder, Marmoset, OpenUSD, OBS, RenderDoc var. `%LOCALAPPDATA%\dcc-mcp\` içinde `bin\dcc-mcp-cli.exe`, `bin\dcc-mcp-server.exe` (gateway, PID 90720 çalışıyor), `log\`, `update\`, `gateway_admin.sqlite`. Bu makinede **fiilen sürülen DCC: yalnız Blender** (5.3'teki `dcc_mcp_blender` 0.2.30; günlükler 2026-11-27…30 arasında yalnız `dcc-mcp-blender.*`). Unity veya ComfyUI tarafı adaptörü kurulu olduğuna dair kanıt bulunmadı (VARSAYIM: Unity adaptörü projeye bir paket ister).

## 9. Avenox bilgi notları

- `C:\AvenoxBrain\knowledge\concepts\oyun-varlik-uretimi-arac-secimi.md` (tam özet): 26 Kasım 2026 tarihli satın alma araştırması. Öneri: TempoBlade'de mevcut MPFB/Mixamo Hero iskeleti ve canlı 3D görüntü hattı korunsun, ayrı aksesuarlar denensin; PulseForge'da semantik uGUI işaretleri prosedürel üretilsin; Fly Butterfly'da tekil eşyalar görselden-3D araçlarla kıyaslansın, modüler cepheler ölçülü kurulsun. Kullanıcı satın alma kararı vermedi. Rapidata sabit veri sürümünde görsele sadakatte Hi3D v3.0 ve Meshy 7.1 önde; Ekim Top3D düşük poligon kategorisinde Tripo P1/P2 önde. Oyuna kabul için aynı kaynak resim, aynı üçgen/malzeme bütçesi, gerçek düzeltme süresi ve oyun kamerasında görünüm ayrıca ölçülmeli. Eğitim tarifesi: Tripo 5,99 USD/ay (12 ay), Meshy 9 USD (ilk ay); yeniden kontrol edilmeli. Yerel fener kontrol modeli 1.404 üçgen, tek malzeme, 64×32 palet dokusu (GLB ve PNG doğrulanmış). Ücretli üretici koşusu, Unity içe aktarımı, oyuncu testi yapılmadı. Kaynaklar: `C:\AvenoxBrain\Artifacts\AI-Oyun-Varliklari-2026-11-26\` (rapor.html, fener-referans.png, valenne-fener.glb).
- `knowledge/concepts/tempoblade-esik-player-dcc-mcp.md`: 27 Kasım'da Blender 5.3.0 + DCC MCP Blender 0.2.30 + Core 0.20.53 ile `hero_base.blend` üzerine "Eşik" kostümü. Çıktılar `C:\AvenoxBrain\Artifacts\TempoBlade-Hero-DCC-MCP\` (`Hero_Esik.blend/.fbx`, karşılaştırma renderları). FBX geri içe aktarımında 52 kemik ad/ebeveyn eşitliği, 20 mesh, 19 skinli mesh, 16 malzeme, kılıç `mixamorig:RightHand` bağlantısı doğrulanmış; 43.504 üçgen. Unity Avatar/URP malzeme/klip doğrulaması yapılmamış. Satır 23'teki öneri: model/rig işlerinde DCC MCP ilk tercih, her iterasyonda sabit kamera renderı, her iskeletli exportta ayrı sahneye geri alma ve kemik karşılaştırması.
- `knowledge/concepts/blender-mpfb-ilk-karakter.md`: 2026-11-08, Blender 5.2.3 + MPFB 2.0.18 ile MPFB MCP üzerinden ilk insan; ham 18.486 poligon, MASK sonrası 13.378; kaydedilmedi.
- "Claude Design": `knowledge/concepts/tempoblade-proje-durumu.md` satır 160 ve `tempoblade-hikaye-ve-gorsel-kimlik.md`. `Docs/art/claude_design_promptlari.md` Claude Design için TEMEL BLOK + 14 bölüm prompt setidir; tuval bir claude.ai artifact'ında. Claude Design yerel araç değil, görsel konsept kaynağıdır.

## 10. Yeniden kullanılabilir üretim betikleri

TempoBlade'in kendi içinde (DOĞRULANDI, dosya başlıkları okundu):
- `ArtSource/Enemies/enemy_builder.py`: MPFB gövdesi `Human` + `Human.rig` (mixamo) hazırken `exec` ile yüklenir; `shell`, `panel`, `rigid`, `helmet`, `pauldrons`, `body_paint`, `export_fbx` gibi parça kurucuları. Canlı Blender içinde çalışmak üzere yazılmış.
- `ArtSource/Enemies/demon_builder.py`: `enemy_builder` üstüne `horns`, `demon_mask`, `hood`, `robe`, `rune_strip`, `orb`, `shard_blade`, `halo`, `spikes`, `claws`, `chain`, `censer`, `net`.
- `ArtSource/Props/props_builder.py`: **başsız** (`-b --factory-startup -P`), `TB_*` malzeme adları, her yapı ayrı FBX → `Assets/_Project/Art/Models/Props/`, ölçü 1 birim = 1 oyun birimi, ön yüz -Y.
- `Tools/AssetStudio/blender/tb_common.py` (10.502 B, 2026-11-30, **git'te izlenmiyor**; `git status` `?? Tools/AssetStudio/`): sahne sıfırlama, Astral Fracture önizleme malzemeleri (`astral_materials`), stüdyo ışığı, kamera, render, kontakt tabakası, `script_args()` ile `sys.argv` okuma. Başka bir ajan/oturum bugün başlatmış görünüyor; ona dokunulmadı.
- `.blend` kaynakları: `ArtSource/Hero/hero_base.blend`, `hero_esik.blend`, 12 düşman `.blend` (`ArtSource/Enemies/`), `ArtSource/Props/props.blend`, `ArtSource/Arena/arena_kit.blend`.

Diğer projeler:
- butterfly-effect worktree'lerinde (`.worktrees/d05-gorev-zincirleri`, `e54-kisisel-ajandalar`, `e6-oyuncu-kabulu` vb.) Valenne çevre betikleri: `ArtSource/ValenneEnvironment1812/Buildings/build_refined_buildings.py`, `Props/build_utility_props.py`, `Workshops/build_workshops.py`, `ValenneKanalboyu1812/build_kanalboyu.py`, `ValenneKanalboyuProduction1812/build_production.py`, `ValennePropStudy1812/build_prop_study.py`, `ValenneWorkshop1812/build_workshop.py`. Modüler bina/prop prosedürel kurulum kalıbı için referans; Valenne'e özgü, doğrudan alınmaz. (Ana çalışma ağacında `.worktrees` dışı `import bpy` eşleşmesi bulunmadı.)
- DersOyun, Petglare, VisionForge ve diğerlerinde `.venv/node_modules/Library` dışı `import bpy` içeren betik **bulunmadı** (Grep, `**/*.py`).

## 11. Asset Studio için sonuçlar

1. **Blender başsız hattı hazır**: `"D:\SteamLibrary\steamapps\common\Blender\blender.exe" -b [--factory-startup] -P script.py -- args`. Canlı GUI Blender açıkken de çalışır. Yol sabit kodlanmamalı, yapılandırmadan okunmalı (Steam yolu, PATH'te yok).
2. **Canlı Blender**: Steam Blender 5.3.0 PID 88800, iki MCP kanalı açık (mcp-for-blender 9876, protokol eski; DCC MCP 63770). MPFB MCP için kullanıcı Blender içinden bridge sunucusunu başlatmalı (9877).
3. **Unity batchmode şu an engelli**: TempoBlade editörde açık (PID 27784) ve `Temp/UnityLockfile` var. Ajan entegrasyonu için seçenekler: (a) editör kapalıyken `unity build/run` batch, (b) açık editörde Unity MCP/Pipeline paketi (projeye paket eklemek kullanıcı onayı ister), (c) mevcut `TempoBlade/...` editör menüsü kalıbında `AssetPostprocessor` tabanlı otomatik içe aktarma (editör açıkken dosya bırakmak yeterli).
4. **Eksik paketler**: FBX Exporter, Animation Rigging, Recorder, unity-mcp, com.unity.ai.*, com.unity.pipeline yok. Cinemachine ve Timeline var.
5. **Python araç yığını eksik**: trimesh/pygltflib/open3d hiçbir sistem Python'unda yok; GLB doğrulama için `uv` ile izole bir ortam kurulmalı (karar ana ajana ait, burada kurulmadı).
6. **Yerel image-to-3D yok**; 8 GB VRAM ile yalnız hafif şekil üreticileri gerçekçi (VARSAYIM). Yerel 2D konsept/doku için ComfyUI + SDXL Lightning + dark gothic LoRA hazır.
7. **Disk**: C: 51,6 GB boş; ağır modeller/önbellekler D:'ye.
