# Asset Studio — Ajan Rehberi

Bu rehber bir AI ajanının (Claude, Codex, Gemini) kullanıcıya sormadan **istekten Unity'ye** varlık üretmesi içindir. Veri biçimleri bağlayıcı olarak `Docs/AssetStudio/SOZLESMELER.md`'dedir; sanat yönü `Docs/ArtBible/AstralFracture/ART_BIBLE.md`'dir.

İş bölümü: **yaratıcı adım senin** (istek → tarif JSON'u). **Deterministik adımlar `studio.py`'nin** (doğrulama, Blender üretimi, denetim, Assets'e terfi, iş kaydı, rapor). Aynı tarif aynı çıktıyı verir.

Komut öneki (Windows): `py -3 Tools/AssetStudio/studio.py` (aşağıda `studio`). Her komut `--json` alır; makine çıktısını onunla oku.

## 0. Başlamadan

```
studio doctor --json
```

`providers[].available` hangi yolun açık olduğunu söyler. Şu an: silah (`parametric-blender`) açık; hamle (`blade-first-solver`) `anim_factory.py` hazır olunca açılır; `openai-image` yalnız bütçe defteriyle; yerel image-to-3D ve text-to-motion kapalı (nedenleri doctor çıktısında). Kapalı bir yolu deneme.

## 1. İşi aç

```
studio job new "kırık ay gibi kavisli, camgöbeği özlü katana" --kind weapon --ref C:/yol/referans.png
```

Çıktıdaki klasörde (`D:/TempoBladeStudio/jobs/<zaman>-<ad>/`) iki dosya olur: `job.json` (durum, sayaçlar, günlük) ve **`BRIEF.md`**. BRIEF'i baştan sona oku: istek, referanslar, okuma listesi, tarif özeti, bütçeler, kabul eşikleri, örnek tarif ve kurallar oradadır. `--kind set` birden çok tarif (ör. silah + hamleleri) içindir.

## 2. Tarifi yaz

- Silah: `<iş>/specs/<id>.json`, şema `tb.weapon/1`. Örnekler: `Tools/AssetStudio/specs/weapons/*.json`.
- Hamle: `<iş>/specs/<klip>.json`, şema `tb.move/1`. Örnek: SÖZLEŞMELER bölüm 4.
- `identity.fikir` ve `identity.hareketKimligi` yaz; animasyon ve inceleme bunları okur.
- Yeni silah mevcut aynı türden silahlara benzememeli (yüz silueti IoU < 0.72). Benzerlik bir uyarıdır, sanat yönü kararıdır.

## 3. Doğrula ve düzelt

```
studio validate <iş>/specs/<id>.json --json
```

Her sorun `{level, path, msg, expected, got, hint}` taşır. `error` varsa üretim yapılmaz. `path` alanı JSON içindeki yerdir (ör. `parts[0].fracture.cuts[2]`); `expected`'a göre düzelt, `hint`'i uygula. `warn` engellemez ama üçgen bütçesi riski gibi uyarıları ciddiye al.

## 4. Ekle, üret, denetle

```
studio job add <iş> <iş>/specs/<id>.json
studio job run <iş> [--no-preview]
```

`job run` her tarifi sırayla: doğrular → Blender'da **sahneleme klasörüne** üretir → `inspector.py` ile denetler → geçerse Assets'e terfi eder (FBX + manifest → `Assets/_Project/Art/Generated/Weapons/<id>/`, `.blend` → `D:/TempoBladeStudio/work/weapons/<id>/`, önizleme → `Docs/AssetStudio/onizleme/silahlar/<id>/`, rapor → `Docs/AssetStudio/raporlar/<id>.inspect.json`). **Denetimden geçmeyen hiçbir şey Assets'e girmez**; raporu sahneleme klasöründe kalır.

Çıkış kodları: `0` tamam, `1` doğrulama/denetim başarısız (düzelt), `2` kullanım hatası, `3` bağımlılık hazır değil (bekle, deneme sayılmaz), `4` araç hatası (günlüğe bak, deneme sayılmaz), `5` insan kararı gerekli.

## 5. Başarısızsa

1. `studio job status <iş> --json` → `assets[].hints`: her ipucu `{where, problem, expected, got, hint}`.
2. Tarifi düzelt, `job add` ile yeniden ekle, `job run`.
3. **Değişmemiş tarif yeniden çalıştırılmaz** (sayaç yanmaz, "ATLANDI" der). Aynı şeyi tekrar deneme.
4. Varlık başına **3 deneme** (`--max-attempts`). Üçüncü başarısızlıkta iş `insan-karari-gerekli` olur ve araç daha fazla denemez. Bu noktada DUR.

Önizlemeye bak: `Docs/AssetStudio/onizleme/silahlar/<id>/<id>_tabaka.png` (4 açı + kırılma 0/0.5/1 + siluet). Görüntüyü okuyabiliyorsan değerlendir; teknik denetim geçti diye sanatsal olarak iyi sayma.

## 6. Raporla

```
studio job report <iş>
```

`<iş>/RAPOR.md`: üretilenler, denetim sonuçları, önizleme yolları, deneme sayıları, açık sorunlar. Kullanıcıya bu dosyanın yolunu ve kısa özetini ver; geçmeyeni gizleme.

## 7. Unity'ye

```
studio unity import      # izole kopyada: sync -> AssetStudioBridge.ImportAllBatch
studio unity validate    # AssetStudioBridge.ValidateAllBatch -> Docs/AssetStudio/raporlar/unity-import.json
studio unity pull --dry-run
studio unity pull        # yalnız izinli üretimleri gerçek projeye taşır
```

Unity batchmode **yalnız izole kopyada** (`D:/TempoBladeStudio/unity/TempoBlade`) çalışır. Gerçek projede editör açık olabilir; ona karşı Unity çalıştırma. Derleme hatası (çıkış 4, `compile_errors`) senin tarifinden değil koddandır: raporla, kodu düzeltmek ayrı bir iştir. `pull`'dan önce her zaman `--dry-run` çıktısını oku; çakışma varsa durup sor.

## Hamleler

Akış aynıdır (`--kind move`, şema `tb.move/1`). Ek kurallar: tam bir `impact` anahtarı, `start` ilk/`end` son, zamanlar kesin artan, `end` pozu `start` ile aynı. Hamle animasyonu mekanik saate uyar: `timing`'i Combat V3 verisinden al, uydurma. Hamle denetimi (`studio inspect move <klip>`) manifest ölçümlerini kabul eşikleriyle karşılaştırır: darbe azimutu ±12°; yatay hareketlerde süpürme > %70 yay, dikey hareketlerde (Overhead, Slam, Rising) yükseliş değişimi ≥ 70° ve darbede bıçak yataya ±20°, saplamalarda ileri ilerleme ≥ 0,25 m; uç hızı tepesi etkin evrede (±2 kare); ayak kayması < 1 cm; tutuş hatası < 2 cm; gövde kesme yok; bilek 45° uyarı, 60° hata; Unity oynatma hızı sürücünün 0,75–8 bandında. Görsel erişim ve iptal pencereleri bilgi olarak raporlanır. Silah elde anatomik çekiç tutuşuyla durur (SOZLESMELER bölüm 3); tutuş sabitlerini değiştirme.

## Dilim (Astral Fracture Vertical Slice)

```
studio slice build     # sahneyi, odaları ve oda prefab'ını izole kopyada kurar; worktree'ye `unity pull` ile alınır
studio slice play      # Play Mode denemesi: dalgalar, saldırı/savunma olguları, ölümde yeniden başlatma
studio slice render    # play + 4 kamera × T0–T3 × normal/kalabalık görüntüleri ve video kareleri
studio slice perf      # play ile aynı koşu; kalabalık T3 ölçümünü basar (editör batch ölçümü, oyun ölçümü değil)
```

Rapor izole kopyada `Docs/AssetStudio/raporlar/slice-playtest.json` dosyasındadır. Deneme isteklerini (`requests`) başarı sayma; sonuç `primaryFacts` içindeki gerçek olgulardır. Görüntüleri aç ve `05_normal_combat.png` / `06_t3_crowd_combat.png` ile karşılaştır. Aynı hata için en çok 3 deneme yap, sonra dur ve raporla.

Unity ve Blender koşuları `slot.py` sırasından kendiliğinden geçer. Komutu zaten `slot.py` ile başlattıysan `TB_STUDIO_NO_SLOT=1` ver, yoksa aynı yuvayı bekleyip kilitlenir.

### V2 üretim komutları

```
studio weapon build specs/weapons/<id>.json          # tb.weapon/2 -> weapon_run.py -> Art/Generated/WeaponsV2/<id>/
studio anim build specs/moves/astral/<klip>.json     # solver 2 -> Art/Animations/AstralV2/Hero ya da Enemy
studio stance build specs/stances/<klip>.json
studio anim inspect <klip>   |  studio stance inspect <klip>
studio char build specs/characters/<id>.json --stage draft|full   |  studio char inspect <id>
studio env build specs/environments/<sahne>.json     |  studio env inspect <niyet.json>
studio vfx build   |  studio vfx inspect             # izole kopyada Unity
```

Akış: isteği bir niyet cümlesine indir → tarifi yaz → `build` → `inspect` → önizlemeyi aç ve bak → `slice build` → `slice render`. Hata alırsan tarifi düzelt. Aynı varlık için en çok 3 deneme yap, sonra dur ve raporla.

### V1 dokunulmazlığı (`V2_SOZLESMESI.md` 4b)

Oyunun geri kalanı V1 varlıklarını kullanır. V2 hiçbir V1 dosyasının üstüne yazmaz; `applyTypeDefaults` değiştirilmez.

- `studio.py` V2 çıktısını V1 klasörüne terfi ettirmez. Var olan V1 dosyasını yalnız `TB_ALLOW_V1=1` ile ezer (bilinçli V1 üretimi).
- `isolated.py pull` V1 yollarına yalnız `--allow-v1` ile yazar; dilim işlerinde verme.
- `isolated.py restore-v1` yalnız izole kopyadaki V1 dosyalarını kaynakla eşitler. V1 regresyonundan önce çalıştır, çünkü Unity kopyada bazı V1 dosyalarını yeniden yazabilir.
- Dosya denetimi: `py -3 -B Tools/AssetStudio/unity/v1_check.py`. `hiddenByGit` listesine bak: `skip-worktree` işaretli dosyaların farkını `git diff` göstermez.
- Çalışma zamanı denetimi (izole kopya, Gameplay): `isolated.py run --method AstralV1Regression.StartBatch --no-quit --expect-result -- -tbV1Regression`. Piksel karşılaştırması değildir.
- V2 ölçümü (izole kopya): `isolated.py run --method AstralInspector.RunBatch --expect-result`. Raporun `notMeasured` listesini sonuca ekle.

## Bütçe

- Ücretli tek çağrı türü OpenAI görsel üretimidir ve **yalnız** `Tools/AssetStudio/imagegen/tb-imagegen.mjs` ile yapılır (önce `estimate`, sonra kuru `run`, sonra `--pay`). Araç deftere çağrıdan önce yazar.
- `studio budget` defteri okur (harcanan / 7,50 USD tavan / kalan); deftere yazmaz.
- Tavanı aşacak ya da `reserved` (yarım kalmış) kayıt varken: DUR, insana sor.
- Başka hiçbir ücretli API çağırma. Sırları (API anahtarı, `.env`) okuma, yazma, günlüğe basma.

## Korunan dosyalar (asla değiştirme)

`Assets/_Project/Prefabs/Player.prefab`, `Assets/_Project/Scenes/*.unity`, `Assets/TextMesh Pro/**`, `Enemy_Berserker` / `Enemy_Colossus` prefab ve asset'leri, `Packages/manifest.json`, `ProjectSettings/**`, `ArtSource/**/*.blend` (açılabilir, KAYDEDİLMEZ). Bir varlık bunlardan birini değiştirmeyi gerektiriyorsa DUR.

## Ne zaman durup insana sorarsın

- Sanat yönü kararı: siluet mevcut bir silaha çok benziyor ve fark etmek kimliği değiştiriyor; Art Bible ile istek çelişiyor; Art Bible 17. bölüm önerisine dayanmak gerekiyor.
- Bütçe tavanı ya da `reserved` kayıt.
- Bir varlık 3 denemede geçmedi (`insan-karari-gerekli`, çıkış 5).
- Korunan dosya gereksinimi, `WeaponDatabase`'e kayıt (oyuna içerik eklemek kullanıcının kararıdır) ya da git işlemi.
- Araç hatası (çıkış 4) iki kez üst üste aynı yerde: günlüğü ve hatayı raporla, aracı onarmaya kalkma.

## Kısa örnek (silah, baştan sona)

```
studio doctor --json
studio job new "ince, uzun, iki fay hatlı mızrak; uç kristal" --kind weapon
#  -> BRIEF.md'yi oku, <iş>/specs/spear_kristal_uc.json yaz
studio validate <iş>/specs/spear_kristal_uc.json
studio job add <iş> <iş>/specs/spear_kristal_uc.json
studio job run <iş>
#  çıkış 1 -> job status'taki hints ile düzelt -> job add -> job run (en çok 3)
studio job report <iş>
studio unity import && studio unity validate && studio unity pull --dry-run
```
