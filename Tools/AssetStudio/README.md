# Tools/AssetStudio

TempoBlade için AI-öncelikli üretim hattı: tarif JSON'u → Blender (başsız) → FBX + manifest → denetim → Unity köprüsü (izole kopya). Oyun çalışma zamanından ayrıdır; oyuna yalnız dosya bırakır.

- Veri sözleşmeleri (bağlayıcı): `Docs/AssetStudio/SOZLESMELER.md`
- AI ajanı kullanımı: `AJAN_REHBERI.md`
- İzole Unity kopyası: `Docs/AssetStudio/IZOLE_UNITY.md`
- Görsel üretimi ve bütçe defteri: `imagegen/README.md`

## Dosyalar

| Dosya | Görev |
|---|---|
| `studio.py` | Orkestratör CLI (yalnız standart kütüphane, Python 3.10+) |
| `blender/tb_common.py` | Blender ortak yardımcıları |
| `blender/weapon_factory.py` | `tb.weapon/1` → FBX + `<id>.weapon.json` + önizleme |
| `blender/inspector.py` | Silah denetimi (`tb.inspect/1`) |
| `blender/anim_factory.py` | `tb.move/1` → FBX klip + `<klip>.move.json` (yazılıyor) |
| `unity/isolated.py` | İzole Unity kopyası: prepare, sync, run, pull, status |
| `imagegen/` | OpenAI görsel üretimi, defterli |
| `specs/weapons/`, `specs/moves/` | Tarifler |

## studio.py

```
py -3 Tools/AssetStudio/studio.py <komut> [--json]
```

| Komut | Ne yapar |
|---|---|
| `doctor` | Blender, Unity, gerçek proje kilidi, izole kopya, Node, GPU/VRAM, ComfyUI, Ollama, codex/agy/gemini; üretim yöntemleri "kullanılabilir / kullanılamaz + neden" |
| `validate <tarif>...` | `tb.weapon/1` ve `tb.move/1` şema + anlam doğrulaması; her sorunda alan yolu, beklenen, gelen, öneri |
| `weapon build <tarif> [--no-preview] [--allow-fail]` | doğrula → üret (sahneleme) → denetle (aynı türden silahlarla siluet karşılaştırmalı) → geçerse terfi |
| `move build <tarif> [--allow-fail]` | doğrula → `anim_factory.py` → manifest ölçümlerini kabul eşikleriyle denetle → geçerse terfi |
| `inspect weapon <id> [--against <id2>]` | `Docs/AssetStudio/raporlar/<id>.inspect.json` |
| `inspect move <klip \| yol.move.json> [--report yol]` | hamle denetimi (Blender'sız) |
| `unity import \| validate \| pull [--dry-run] \| status` | `isolated.py` üstünden: sync → run `AssetStudioBridge.ImportAllBatch` / `ValidateAllBatch` |
| `job new "<istek>" [--ref görsel] [--kind weapon\|move\|set] [--max-attempts 3]` | `D:/TempoBladeStudio/jobs/<zaman>-<ad>/` altında `job.json` + ajan için `BRIEF.md` |
| `job add <iş> <tarif>` · `job run <iş>` · `job status <iş>` · `job report <iş>` · `job list` | iş akışı, deneme sınırı, Markdown rapor |
| `budget` | `Docs/ArtBible/AstralFracture/referanslar/ledger.json` özeti (yazmaz) |

`<iş>` tam yol, klasör adı, benzersiz bir parça ya da `son` olabilir.

Çıkış kodları: `0` tamam · `1` doğrulama/denetim başarısız · `2` kullanım/girdi hatası · `3` bağımlılık hazır değil · `4` araç hatası (Blender/Unity çöktü, zaman aşımı, derleme hatası) · `5` insan kararı gerekli.

### Sahneleme ve terfi

Üretim önce sahneleme klasörüne yapılır (`D:/TempoBladeStudio/tmp/orch/staging/...` ya da iş içinde `<iş>/out/denemeN/`). Denetimden geçen varlık kopyalanır:

- `Assets/_Project/Art/Generated/Weapons/<id>/<id>_<rol>.fbx`, `<id>.weapon.json` (manifestteki `blend` son yola çevrilir)
- `D:/TempoBladeStudio/work/weapons/<id>/<id>.blend` (+ `uretim.log`, `denetim.log`, siluet maskeleri)
- `Docs/AssetStudio/onizleme/silahlar/<id>/` (önizleme tabakası ve tek görüntüler)
- `Docs/AssetStudio/raporlar/<id>.inspect.json`
- Hamlede: `Assets/_Project/Art/Animations/Hero/<klip>.fbx`, `<klip>.move.json`, `Docs/AssetStudio/onizleme/hamleler/<klip>/`

Geçmeyen varlık Assets'e girmez; raporu sahnelemede kalır. `--allow-fail` yalnız bir insan kararıyla kullanılır. Blender'a her yol mutlak verilir (göreli önizleme yolu Blender'da sürücü köküne gider).

### İş akışı ve deneme sınırı

`job run` her varlığı sırayla dener; başarısızlıkta durur, `assets[].hints` (alan/denetim, sorun, beklenen, gelen, öneri) yazar. Değişmemiş tarif yeniden çalıştırılmaz. Bağımlılık ya da araç hatası deneme sayılmaz. Varlık `--max-attempts`'e ulaşınca iş `insan-karari-gerekli` olur ve daha fazla denenmez. Durumlar: `tarif-bekleniyor`, `hazir`, `calisiyor`, `duzeltme-bekleniyor`, `arac-hatasi`, `insan-karari-gerekli`, `tamam`.

### Üretim yöntemi kayıt defteri

`studio.py` içindeki `PROVIDERS` listesi. Yeni yöntem: `{"id", "produces", "paid", "check"}` sözlüğü ekle; `check(tools)` → `(kullanılabilir_mi, neden)`. `tools`, `probe_tools()` sonucudur (Blender, GPU, ComfyUI ...). Şu an: `parametric-blender` (silah), `blade-first-solver` (hamle), `openai-image` (referans görsel; yalnız defterle), yer tutucu `image-to-3d-local` ve `text-to-motion-local` (8 GB VRAM, kurulu model yok, lisans; araştırma 06/07).

### V2 ve dilim

V2 üretim komutları, `slice` komutları ve V1 koruması `AJAN_REHBERI.md` içindedir ("Dilim", "V2 üretim komutları", "V1 dokunulmazlığı"). `unity/v1_check.py` V1 dosyalarını checkpoint'le bayt düzeyinde karşılaştırır (metinde yalnız satır sonu farkını yok sayar).

## Denetim eşikleri

Silah (`blender/inspector.py`, `LIMITS`): parça başına ≤ 1500 üçgen; ≤ 6 malzeme yuvası, adlar `AF_Obsidian, AF_DarkMetal, AF_Core, AF_Trim, AF_Wrap, AF_Crystal`; Grip kökende, BladeTip−Grip = manifest `reach` (±1 cm), iki elde GripOff kabza üstünde ve elle arası ≥ 8 cm; kopuk köşe yok (hata), dejenere yüz ve manifold olmayan kenar (uyarı); `Drift1/Drift2/Col` katmanları; kırık silahta maxDrift 0.02–0.35 m; kabza yarıçapı 0.011–0.02, uzunluk ≥ 0.11 (tek el) / 0.30 (iki el); ağırlık merkezi (bilgi); 256 px yüz silueti, aynı türden silahla IoU < 0.72 (uyarı); 1080p oyun kamerasında 79,4 px/birim boy ve bıçak genişliği ≥ 3 px (uyarı).

Hamle (`studio.py`, `MOVE_LIMITS`): SÖZLEŞMELER bölüm 4 eşikleri (yatay hareketlerde süpürme, dikey hareketlerde yükseliş değişimi, saplamalarda ileri ilerleme; bilek 45° uyarı / 60° hata) + Unity oynatma hızı: klibin darbe anı / clamp(mechanics.impactTime, 0.04, 0.40) değeri sürücünün 0.75–8 bandında olmalı (bant dışı hata; 0.85–1.25 dışı bilgi) + görsel erişim ile mekanik erişim farkı ve iptal pencerelerinin klipte nereye düştüğü (bilgi).

## Ortam değişkenleri

`TB_BLENDER` (varsayılan `D:/SteamLibrary/steamapps/common/Blender/blender.exe`), `TB_STUDIO_WORK` (varsayılan `D:/TempoBladeStudio`), `TB_UNITY` (doctor için Unity.exe).
