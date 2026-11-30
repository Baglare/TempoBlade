# İzole Unity ortamı ve koşucu

Kullanıcının editörü gerçek projede (`C:/AvenoxBrain/Projects/TempoBlade`) açık ve proje kilitli. Asset Studio'nun Unity adımları (köprü içe aktarması, render önizlemesi, Play Mode denemeleri) bu yüzden ayrı bir proje kopyasında çalışır. Koşucu: `Tools/AssetStudio/unity/isolated.py` (yalnız standart kütüphane, Python 3.10+).

```
gerçek proje ──prepare/sync──▶ D:/TempoBladeStudio/unity/TempoBlade ──run──▶ Unity -batchmode
     ▲                                                                            │
     └────────────── pull (yalnız izin listesi, korunanlar asla) ◀────────────────┘
```

Durum dosyaları `D:/TempoBladeStudio/unity/` altındadır (`TB_STUDIO_WORK` ile değişir):

| Dosya | İçerik |
|---|---|
| `TempoBlade/` | proje kopyası |
| `baseline.json` | taban anlık görüntüsü: yol → boyut, mtime, sha1 (ve gerçek projedeki kaynağının boyut/mtime/sha1 değeri) |
| `state.json` | kurulum zamanı, kalıcı dışlamalar, Library durumu, son koşu |
| `runs/run-<zaman>.json` | her koşunun JSON özeti |
| `logs/prepare-*.log` | robocopy çıktısı |
| `isolated.json` | isteğe bağlı yapılandırma (aşağıda) |

## Komutlar

Hepsi `py -3 Tools/AssetStudio/unity/isolated.py <komut>` biçimindedir ve stdout'a JSON basar. Genel seçenekler: `--real`, `--copy`, `--state-dir`, `--config`, `--unity` (ya da `TB_UNITY`).

### prepare

```
isolated.py prepare [--exclude DESEN ...] [--no-library] [--force] [--mirror]
```

- `Assets`, `Packages`, `ProjectSettings` ve `Docs/AssetStudio` klasörlerini robocopy ile kopyalar (`/E /COPY:DAT /DCOPY:DAT /MT:16`, zaman damgaları korunur). `Temp`, `Logs`, `Builds`, `obj`, `.git`, `UserSettings` kopyalanmaz.
- Hız için `Library`'yi de kopyalar (kilit ve sürece özgü dosyalar `*-lock`, `EditorInstance.json`, `uds.lock`, `ilpp.pid`, `burst.pid` hariç). **PID dosyaları neden önemli:** Unity açılışta `Library/ilpp.pid` içindeki süreci "artakalan IL Post Processing runner" sayıp öldürür. Gerçek projeden kopyalanmış `ilpp.pid` kullanıcının açık editörüne ait runner'ı gösterir; ilk duman denemesinde (30 Kasım 2026, 04:32) kopyadaki Unity tam olarak bunu yaptı ("Found a lingering IL Post Processing runner process with PID 28272. Killing it."). Açık editör runner'ı bir sonraki derlemede yeniden başlatır, ama derleme o anda sürüyorsa başarısız olabilir. Koşucu artık bu dosyaları kopyalamaz ve her `run` öncesi kopyada gerçek projeninkiyle aynı değeri taşıyan PID dosyasını siler (kopyanın kendi önceki runner PID'ine dokunmaz). Library 25 GB'tan büyükse ya da robocopy başarısız olursa (çıkış kodu 8 ya da üstü, örneğin kilitli dosyalar) kopyadaki Library silinir ve Unity ilk açılışta yeniden içe aktarır.
- Kullanıcının commit edilmemiş değişiklikleri (Player.prefab, sahneler, izlenmeyen Berserker/Colossus) kopyaya olduğu gibi gider. Gerçek projede hiçbir dosya yazılmaz.
- `--exclude`: desene uyan dosyalar kopyadan silinir ve desen `state.json`'a kalıcı dışlama olarak yazılır. Sonraki `sync` bu dosyaları getirmez. Başka ajanın yarım bıraktığı `.cs` dosyaları kopyada derlemeyi kırmasın diye kullanılır.
- **Yalıtım yamaları** (yalnız kopyada): `SaveManager.FOLDER_NAME` ve `SkillTreeTesterSaveStore.FolderName` değerleri `TempoBlade_Izole` olur; `ProjectSettings.asset` dosyasında `productName: TempoBlade_Izole`. Play Mode koşuları böylece kullanıcının `Documents/TempoBlade` kayıtlarına, PlayerPrefs'ine ve `persistentDataPath` klasörüne dokunmaz. Aranan metin bulunamazsa yama uygulanmaz ve raporda görünür. `sync` gerçek sürüm değişince dosyayı yeniden kopyalar ve yamayı yeniden uygular. Yamalı dosyalar `pull` ile asla geri gitmez. Kapatmak için `isolated.json` içine `"isolate": false` yaz.
- Sonunda kopyanın tabanını yazar.
- Kopya zaten varsa çalışmaz; `--force` üstüne kurar (`--mirror` ile kopyadaki fazla dosyaları da siler; Unity'nin kopyada ürettikleri gider).

### sync

```
isolated.py sync [--only DESEN ...] [--exclude DESEN] [--release DESEN | --release-all] [--no-delete] [--force] [--dry-run]
```

- Gerçek projedeki değişiklikleri kopyaya taşır. Gerçekte boyutu ve mtime'ı değişmeyen dosyaya bakılmaz; değişene sha1 ile bakılır.
- `--only`: yalnız desene uyanlar (örnek: `--only "Assets/_Project/Scripts/Editor/AssetStudio/AssetStudioCapture.cs*"`).
- Kopyada Unity'nin ürettiği ya da değiştirdiği bir dosya gerçek projede de değiştiyse **çakışma** raporlanır ve yazılmaz (çıkış 6). `--force` gerçek sürümü yazar.
- Gerçekte silinen ve kopyada tabandan beri değişmemiş dosyalar kopyadan da silinir (`--no-delete` ile silinmez). Kopyada Unity'nin ürettiği dosyalar (gerçekte hiç olmamış olanlar) silinmez.
- Kopya Unity'de açıkken çalışmaz.

### run

```
isolated.py run --method Sinif.Metot [--timeout 1800] [--no-quit] [--no-quit-on-compile-error]
                [--nographics] [--expect-result] [--heartbeat 60] [-- ek Unity argümanları]
```

Çağrı:

```
Unity.exe -batchmode -projectPath <kopya> -executeMethod <Sinif.Metot> -logFile <kopya>/Logs/studio-<zaman>.log -quit
```

- Grafik gereken işlerde (render, önizleme) `-nographics` **verilmez**; yalnız `--nographics` istenirse eklenir.
- `--no-quit`: `-quit` verilmez. Play Mode koşuları içindir; metot işi bitince kendisi `EditorApplication.Exit(kod)` çağırır.
- `--no-quit-on-compile-error`: `-ignorecompilererrors` eklenir; derleme hataları raporda kalır ama koşuyu başarısız saymaz (Unity son başarılı derlemeyle devam eder).
- Zaman aşımında Unity süreç ağacı `taskkill /T /F` ile öldürülür. İlerleme her `--heartbeat` saniyede stderr'e günlüğün son satırıyla yazılır.
- Günlükten ayıklananlar: derleme hataları (`error CS`), `Shader error` satırları, istisnalar (`...Exception:`), ölümcül işaretler (derleme hatasıyla durma, metot bulunamadı, başka Unity örneği, lisans) ve `TB_RESULT {json}` satırları.

Çıkış kodları:

| Kod | Anlam |
|---|---|
| 0 | başarılı |
| 1 | Unity sıfırdan farklı çıkış verdi (metot istisna attı, metot bulunamadı...) |
| 2 | derleme hatası |
| 3 | zaman aşımı |
| 4 | bir `TB_RESULT` satırında `"ok": false`, ya da `--expect-result` verildi ve satır yok |
| 5 | ön koşul: kopya yok, kopya başka Unity'de açık, Unity bulunamadı |
| 6 | sync/pull çakışması |

Sonuç satırı sözleşmesi: Unity metodu `AssetStudioCapture.Result(json)` çağırır (`Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, ...)`, satır `TB_RESULT {json}`). JSON'da `ok` alanı varsa koşucu onu okur. Başarısızlıkta metot `EditorApplication.Exit(3)` ile çıkabilir.

### pull

```
isolated.py pull [--dry-run] [--only DESEN ...] [--verbose]
```

Tabandan sonra kopyada oluşan ya da değişen dosyalardan yalnız izin listesindekileri gerçek projeye yazar ve listeyi basar. Önce `--dry-run` ile bak.

İzin listesi (`isolated.json` içinde `pull_allow` ile değişir):

| Desen | Kural |
|---|---|
| `Assets/_Project/Prefabs/Weapons/Generated/**` | her dosya |
| `Assets/_Project/Materials/Weapons/Generated/**` | her dosya |
| `Assets/_Project/Resources/AssetStudio/**` | her dosya |
| `Assets/_Project/ScriptableObjects/Weapons/Generated/**` | her dosya |
| `Assets/_Project/ScriptableObjects/Animations/Combat/**` | her dosya |
| `Assets/_Project/Resources/CombatAnimationLibrary.asset(.meta)` | her dosya |
| `Assets/_Project/Art/Generated/**/*.meta` | her .meta |
| `Assets/_Project/Art/Animations/Hero/*.meta` | yalnız gerçekte olmayan .meta ve yalnız `.move.json`'u olan kliplerinki |
| `Assets/_Project/Scripts/**/*.meta`, `Assets/_Project/Resources/Shaders/*.meta` | yalnız gerçekte .meta'sı olmayan ve asıl dosyası gerçekte bulunan yeni dosyalar için |
| yukarıdaki `Generated` klasörlerinin klasör .meta'ları | yalnız yeni |
| `Docs/AssetStudio/**` | kopyada üretilen rapor ve önizlemeler |

Korunanlar (izin listesinden önce uygulanır, asla geri yazılmaz): `Assets/_Project/Prefabs/Player.prefab(.meta)`, `Assets/_Project/Scenes/**`, `Assets/TextMesh Pro/**`, `ProjectSettings/**`, `Packages/**`, `**/Enemy_Berserker*`, `**/Enemy_Colossus*`, `ArtSource/**`.

Çakışma: gerçek projedeki dosya kopyanınkinden farklıysa ve tabandaki sürüm de değilse (kullanıcı ya da açık editör onu değiştirmiş, ya da kendisi üretmiş) dosya yazılmaz ve `conflicts` içinde uyarılır (çıkış 6). En önemli durum: kullanıcının açık editörü bir FBX için kendi `.meta`'sını (başka GUID ile) üretmişse kopyanınki onun üstüne yazılmaz. GUID'ler farklıysa kopyada üretilen prefab'lar gerçek projede yanlış referans taşır; o zaman `sync --only "<o .meta>" --force` ile gerçek .meta'yı kopyaya al, adımı kopyada yeniden çalıştır, sonra `pull` et.

Gerçek projeye yazılan dosya tabana işlenir; aynı dosya ikinci kez çekilmez.

### status

Kopya var mı, Library var mı, kopya şu an Unity'de açık mı, kurulum, sync ve taban tarihleri, kalıcı dışlamalar ve son koşunun özeti.

## Yapılandırma: `D:/TempoBladeStudio/unity/isolated.json`

İsteğe bağlıdır. Verilen üst düzey anahtarlar varsayılanın yerine geçer (birleştirilmez): `roots`, `library_max_gb`, `pull_allow` (`[{pattern, mode}]`, mode: `any`, `new_meta_with_move`, `new_meta_for_new_file`), `protected`, `isolate`, `patches` (`[{path, find, replace}]`). Desenler: `*` klasör sınırını aşmaz, `**` aşar; büyük/küçük harf duyarsızdır.

## Tipik akış

```bash
py -3 Tools/AssetStudio/unity/isolated.py status
py -3 Tools/AssetStudio/unity/isolated.py sync                      # gerçek projedeki son hâli al
py -3 Tools/AssetStudio/unity/isolated.py run --method AssetStudioBridge.ImportAllBatch --expect-result
py -3 Tools/AssetStudio/unity/isolated.py pull --dry-run            # ne geri gidecek?
py -3 Tools/AssetStudio/unity/isolated.py pull
```

Kullanıcının editörü geri çekilen dosyaları odaklandığında kendisi içe aktarır.

## Render: `AssetStudioCapture`

`Assets/_Project/Scripts/Editor/AssetStudio/AssetStudioCapture.cs` (editör, static):

- `CaptureCamera(Camera cam, int w, int h, string pngPath)` (ve `warmupRenders` alan aşırı yüklemesi): gerçek URP render'ı. `RenderPipeline.SubmitRenderRequest` ile `UniversalRenderPipeline.SingleCameraRequest` (URP 17.6 kaynağında `IsRenderRequestSupported` bunu ve `StandardRequest`'i kabul eder), desteklenmezse `StandardRequest`, URP yoksa `Camera.Render`. Hedef `R8G8B8A8_SRGB` RenderTexture; `ReadPixels` → `EncodeToPNG`. Göreli yol proje köküne göre çözülür. Dönüş `CaptureInfo`: `ok`, `path`, `method`, `meanLuma`, `lumaStdDev`, `coverage` (arka plandan belirgin farklı piksel oranı), `error`.
- Projenin varsayılan renderer'ı URP 2D Renderer'dır; ışıklı 3D görüntü için `UseUniversalRenderer(cam)` kamerayı listedeki ilk Universal renderer'a alır (`Iso3DCamera` ile aynı kural).
- `SmokeBatch()`: geçici boş sahnede küp + zemin + yönlü ışık + kamera kurar, `Docs/AssetStudio/onizleme/unity/_duman.png` yazar (proje köküne göre, yani kopyada kopyanın içine), `TB_RESULT` basar. Görüntü boşsa ya da tek renkse (`coverage < 0,02` ya da `lumaStdDev < 0,01`) başarısız sayar ve `EditorApplication.Exit(3)` ile çıkar. `-tbOut <yol>` ile çıktı yolu değişir. Sahne kaydetmez.

```bash
py -3 Tools/AssetStudio/unity/isolated.py run --method AssetStudioCapture.SmokeBatch --expect-result
```

`-nographics` ile grafik aygıtı olmaz; `CaptureCamera` bunu algılayıp hata döner.

**İlk render tuzağı (doğrulandı):** aynı karede `new Material(...)` ile oluşturulan malzemelerle yapılan ilk render bayat malzeme verisi kullanır. Denemede kırmızı ve mavi iki URP/Lit küpün ikisi de kırmızı çizildi; ikinci render ve SRP Batcher kapalı render doğruydu. Duman testindeki mor küp ve koyu zemin de ilk render'da aynı gri tonla çıkmıştı. Bu yüzden `CaptureCamera` asıl yakalamadan önce bir ısınma render'ı atar (`CaptureCamera(cam, w, h, png, warmupRenders)` ile değiştirilebilir, varsayılan 1). `SmokeBatch` ayrıca orta pikselin (mor küp) mavisinin yeşilinden büyük olduğunu denetler; malzeme rengi görüntüye ulaşmazsa başarısız sayar.

### Doğrulama kaydı (30 Kasım 2026)

- `prepare` (önceki koşuda): Library ile birlikte kopyalandı, 2209 dosyalık taban yazıldı. Kalıcı dışlamalar: `Scripts/VFX/Visual3D/Weapons/**` (+ klasör .meta), `Scripts/Editor/AssetStudio/AssetStudioBridge*`, `Resources/Shaders/AstralWeapon*`. Bunlar başka ajanın yazmakta olduğu, gerçek projede o an derlenmeyen dosyalardı; kopyada derlemeyi kırmasınlar diye dışarıda tutuldu. Sonraki `sync` çağrıları yalnız `--only "Assets/_Project/Scripts/Editor/AssetStudio/AssetStudioCapture.cs*"` ile yapıldı. Bu dosyalar hazır olunca `sync --release-all` ile serbest bırakılır.
- `run --method AssetStudioCapture.SmokeBatch --expect-result`: çıkış 0, derleme hatası yok, D3D12, Linear renk uzayı, `SingleCameraRequest`, renderer 1 (UniversalRenderer3D). İlk açılış 46 sn, sonraki koşular 16–18 sn. PNG (kopyada `Docs/AssetStudio/onizleme/unity/_duman.png`) açılıp bakıldı: gölgeli mor küp, koyu zemin; orta piksel `#5F41B2`.
- `pull --dry-run`: `_duman.png`, `AssetStudioCapture.cs.meta`, `Scripts/Editor/AssetStudio.meta` ve üretilmiş silahların `.meta` dosyaları geri gidebilir görünüyor; TMP fallback atlası korunan olarak atlandı. Gerçek `pull` çalıştırılmadı.

### Doğrulama kaydı (30 Kasım 2026, öğleden sonra: tam zincir)

Kalıcı dışlama kalmadı (`status.excludes` boş). Sıra ve süreler (hepsi çıkış 0; günlüklerde "lingering IL" / "Killing" satırı yok):

| Adım | Süre | Not |
|---|---|---|
| `sync` | — | 61 dosya, çakışma yok |
| `run --method AssetStudioBridge.ImportAllBatch --expect-result` | 78 sn | 4 silah, 5 prefab, 24 malzeme, 5 klip, soketler ölçüldü |
| `run --method AssetStudioBridge.ValidateAllBatch --expect-result` | 16 sn | 11 öğe, hepsi geçti |
| `run --method AssetStudioShowcase.RenderAllBatch --expect-result -- -tbTiles <klasör>` | 23–28 sn | 28 PNG |
| `run --method AssetStudioPlaytest.StartBatch --no-quit --expect-result -- -tbPlaytest` | 43–46 sn | 21 saldırı, 29 PNG; Play Mode batch'te çalışıyor |
| `pull --dry-run`, `pull` | — | 66 dosya, çakışma yok |

Öğrenilenler:

- **GUID tutarlılığı sıra ile sağlanır:** önce `sync` (gerçek projedeki `.meta`'lar kopyaya gider), sonra kopyada içe aktarma, sonra `pull`. Bu koşuda gerçek proje ile kopyadaki 102 `.meta`'nın GUID'i birebir aynıydı. Klasör `.meta`'ları (`Materials.meta`, `Materials/Weapons.meta`, `Prefabs/Weapons.meta`) izin listesinde değildir; açık editör kendi GUID'iyle üretir (klasör GUID'ine başvuru yoktur).
- **Var olan klip `.meta`'sı geri yazılmaz:** klip yeniden üretilip kare sayısı değişince kopyadaki `.meta`'da `lastFrame` güncellenir ama gerçekteki eski kalır (`rule_skipped`). `HeroAnimationImporter` klip aralığını her içe aktarmada dosyadan aldığı (`defaultClipAnimations`) için klip yine tam boy içe aktarılır; kopyada böyle oldu (klip 31 kare). Gerçek projedeki açık editörde bu ayrıca denenmedi.
- **Play Mode'da varlık kirletmeden anahtar denemek:** `Resources`'tan yüklenen ScriptableObject bellekte değiştirilir, `SetDirty`/kaydetme çağrılmaz, çıkışta geri alınır. Koşudan sonra kopyadaki dosyanın değişmediği denetlenir (`applyTypeDefaults: 0`).
- **Sabit zamanlı Play (`Time.captureFramerate = 120`) gerçek süreden hızlı akar:** gerçek saniyeyle beklerken oyun zamanı çok ilerler (Tempo söner). Beklemeler kare sayısıyla yapılır, tutulması gereken değer her karede yeniden yazılır.
- Play Mode koşusundan sonra kopyada on iki düşman prefab'ı değişmiş görünür (`not_allowed`, geri taşınmaz).
- Kullanıcı kayıtları (`Documents/TempoBlade`) koşudan önce ve sonra SHA-256 ile karşılaştırıldı: aynı.

## Play Mode'u batchmode'da çalıştırmak

Bu projede daha önce (29 Kasım 2026, bkz. `knowledge/concepts/tempoblade-ugui-canvasrenderer-ve-play-mode-testi.md` ve `tempoblade-savunulabilirlik-ve-oynanis-oncesi-denetim.md`) gerçek Play Mode, kullanıcının editörü açıkken şöyle denendi:

1. Assets, Packages ve ProjectSettings geçici klasöre kopyalandı.
2. Kopyada kayıt yolu (`SaveManager`, `SkillTreeTesterSaveStore`) ve ürün adı (PlayerPrefs) değiştirildi. Gerçek kayıtların SHA-256 değerleri testten önce ve sonra karşılaştırıldı; aynı kaldı.
3. Bir Editor sürücüsü batchmode'da `-executeMethod` ile Play'e girdi, senaryoyu sürdü, sonucu günlüğe yazdı ve çıktı (D3D12, `-nographics` yok).
4. Önce eski, sonra düzeltilmiş kod aynı kopyada çalıştırıldı.
5. Ders: ilk içe aktarma sırasında kopyanın `Library` klasörü taranmamalı (antivirüs, dosya izleyici, yedekleme). Tarama sürerken paket çözümleme EPERM ile durdu; taramasız yeniden deneme geçti. Koşucunun taban anlık görüntüsü bu yüzden Library'ye hiç bakmaz ve `prepare` dışında kopyayı taramaz. `sync` ve `pull` Unity çalışırken çalıştırılmamalı; koşucu kopya kilitliyken `sync`'i reddeder.

Koşucu 1. ve 2. adımları `prepare` (yalıtım yamaları varsayılan olarak açık) ile yapar. Gerçek kayıtları korumak için önce ve sonra `Documents/TempoBlade` altındaki dosyaların özetini al.

Sürücü kalıbı (Play'e girmek domain reload yapar ve static durum kaybolur; komut satırı argümanları ise kalır, bu yüzden sürücü kendini argümanla tanır):

```csharp
// Assets/_Project/Scripts/Editor/... (örnek; adlar serbest)
[InitializeOnLoad]
public static class OrnekPlayDriver
{
    const string Flag = "-tbPlayDriver";
    static double t0;

    static OrnekPlayDriver()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += OnState;
        if (EditorApplication.isPlaying) Begin();      // reload sonrası zaten Play'deyiz
    }

    // -executeMethod OrnekPlayDriver.Start
    public static void Start()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gameplay.unity"); // kaydetmeden
        EditorApplication.EnterPlaymode();
    }

    static void OnState(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode) Begin();
    }

    static void Begin()
    {
        t0 = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup - t0 < 30) return;   // senaryo süresi
        EditorApplication.update -= Tick;
        AssetStudioCapture.Result("{\"step\":\"play\",\"ok\":true}");
        EditorApplication.Exit(0);                                    // -quit yok; çıkışı metot yapar
    }

    static bool HasArg(string a) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), a) >= 0;
}
```

Koşucuyla çağırma:

```bash
py -3 Tools/AssetStudio/unity/isolated.py run --method OrnekPlayDriver.Start --no-quit --timeout 600 --expect-result -- -tbPlayDriver
```

`--no-quit` olmadan Unity metot döner dönmez çıkar ve Play hiç başlamaz. Sürücü takılırsa zaman aşımı süreci öldürür (çıkış 3). Sürücü dosyasını kopyaya `sync --only` ile al; gerçek projeye geri gitmesi gerekmiyorsa `pull` zaten `.cs` dosyalarını izin listesinde tutmaz.

## Bilinen sınırlar

- Library canlı editörden kopyalanır. Açık editör kopyalama sırasında Library'ye yazarsa kopya tutarsız olabilir; Unity çoğunlukla bunu yeniden içe aktararak düzeltir. Sorun çıkarsa `prepare --force --no-library` ile Library'siz kur (ilk açılış uzun sürer).
- `pull` dosya içeriğine bakar, Unity referanslarını çözmez. GUID uyuşmazlığı ancak `.meta` çakışması olarak görünür (yukarıda).
- Koşucu aynı anda tek Unity koşusu içindir; kopya başka örnekte açıksa koşmaz.
