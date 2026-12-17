# CH-R07 · Harici karakter inceleme ve düzenleme

Bu araçlar Lilith için tek bir denetimli pilot çalıştırır. Tripo H2.5 girdisinin ticari lisansı doğrulanmadı. Kaynak, ara dosya, model, doku, görüntü ve videoları Git dışında, yalnızca yerel araştırmada tutun. Canlı varlıkları, adayları veya katalogları değiştirmeyin.

## Kapsam

- `audit.py` Blender'da iki biçimi açar, ağ ve UV ölçümlerini yazar. Ham girdinin birer üçgen ağ ve birer UV katmanı içeren tek bir FBX ve GLB olması beklenir. Blender'ın GLB okumasında giriş köşeleri birleştirilir. Sonuçta dikişler korunur. Sınır kenarı sayılarını doğrudan karşılaştırmayın.
- `prepare.py` eş merkezli nokta kümelerini ve üçgen sayılarını karşılaştırır. GLB'nin gömülü basecolor, rm ve normal haritalarını kullanır. Bağlı bölgeleri seçer, sınırları yumuşatır, UV köşelerini korur ve nötr poza taşır. Konum kontrolü, iki dosyanın tüm indekslerinin ve dokularının eşit olduğunu kanıtlamaz.
- `model.py` yerel CH-R06 düzenlenebilir kaynağını açar. Yüz, el, silah, ortak iskelet ve bazı UV bölgelerini yeniden kullanır. Saç, kuyruk kumaşı, göğüslük ve çizme bölgelerini dış ağdan alır. Parçaları ağırlıklandırır ve ayrı silahları dışa aktarır. Yüzdeki düzenlenebilir alt bölme Blender'a özgüdür.
- `verify_glb.py` üç çıktıdaki gerçek üçgenleri, indisleri, teğetleri, UV'leri, ağırlıkları ve doku bağlantılarını inceler. `--repair` yalnız işaretlenmiş araştırma çıktılarındaki çökmüş UV ve teğetleri yerinde düzeltir. Dosyayı dağıtmadan önce denetimi bayraksız tekrarlayın.
- `run_lab.py` ayrı Unity kopyasına geçici senaryo ve karşılaştırma girdileri koyar. `LilithR07.cs` gerçek oyun kamerasını ve Asset Lab'i kullanır. `Wire.shader` tel kafesi çizer. `video.py` beş klibin örneklerini sessiz H.264 olarak kodlar.

## Yerel çalışma

Depo kökünde PowerShell kullanın. Blender 5.3.1, Cycles OptiX, Python 3, NumPy, SciPy, Pillow, FFmpeg (drawtext ve libx264), Georgia ve Segoe UI gerekir. Unity kopyası 6000.6.5f1, ayrı ürün ve kayıt adı TempoBlade_AstralTest, önceden hazırlanmış StudioReview/Lilith_R06 ile aynı proje kodunu kullanmalıdır. Editör kapalı olmalıdır. CH-R05 FBX ve dokuları, CH-R06 Blender kaynağı ve dokuları, AstralV2 ve NPC klipleri yerelde bulunmalıdır. Git tek başına bu araştırma girdilerini taşımaz.

`TB_BLENDER`, `TB_SOURCE`, `TB_OUTPUT`, `TB_LAB` ortam değişkenlerine sırasıyla Blender yürütülebilir dosyasını, ham kaynak klasörünü, depo ve girdi dışında yeni bir hedefi ve ayrı Unity kökünü verin. Gerekiyorsa `TB_UNITY` ile Unity.exe yolunu ayarlayın. Geçerli oturumda doğrulamalar açık olmalıdır.

```powershell
$ErrorActionPreference = 'Stop'
$t = (Resolve-Path 'Tools/AssetStudio/blender/lilith_r07').Path
$homeCodex = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
$runner = Join-Path $homeCodex 'tools/isolated-test.py'
$src = (Resolve-Path -LiteralPath $env:TB_SOURCE).Path
$out = [IO.Path]::GetFullPath($env:TB_OUTPUT)
if (Test-Path -LiteralPath $out) { throw 'Yeni hedef gerekli' }
New-Item -ItemType Directory -Path $out | Out-Null
function Invoke-LilithStep {
    py -3 @args
    if ($LASTEXITCODE) { throw "Adım başarısız ($LASTEXITCODE)" }
}
function Invoke-LilithBlender($step, $script, [string[]]$params) {
    Invoke-LilithStep $runner --log "$out/$step.log" --cwd (Get-Location).Path --timeout 240 '--' $env:TB_BLENDER -b --factory-startup -t 8 --python-exit-code 1 -P "$t/$script" -- @params
}
Invoke-LilithBlender raw audit.py @($src,$out,'raw','video')
Invoke-LilithStep "$t/prepare.py" $src $out
Invoke-LilithBlender model model.py @($out)
Invoke-LilithStep "$t/verify_glb.py" $out --repair
Invoke-LilithStep "$t/verify_glb.py" $out
Invoke-LilithBlender final audit.py @($out,$out,'final','video')
Invoke-LilithStep "$t/run_lab.py" $src $out $env:TB_LAB
Invoke-LilithStep "$t/video.py" $out
foreach ($stage in 'raw','final') {
    ffmpeg -loglevel error -n -framerate 12 -i "$out/$stage%02d.png" -c:v libx264 -pix_fmt yuv420p -crf 16 "$out/$stage.mp4"
    if ($LASTEXITCODE) { throw 'Dönüş kodlanamadı' }
}
```

Koşum sonunda izolasyon çıktısını, GPU adını, Unity raporunu ve görüntüleri ayrıca inceleyin. Kare süresi örnekleri Editör içindir. Çözünürlük için rapordaki gerçek ekran değerini kullanın. Ham kaynak iskeletsiz olduğundan aynı kamerada adım karşılaştırması yaklaşık kalır. NPC bekleyiş ve konuşma klipleri ile üç Generic önizleme kopyası kullanılır. Humanoid aktarımında kol ve omurga hatası gözlendi. Canlı Animator uyumluluğu açık.

## Başka bir kaynağa uyarlama

Ağ denetimi, doku paketleme, bağlı bölge seçimi, silah çerçeveleri, klip örnekleme ve kamera karşılaştırması tekrar kullanılabilir. Her girdinin lisansını, eksenini, pozunu, ölçeğini, parça sayısını ve kanal düzenini doğrulayın. Bölge eşikleri, anatomik işaretler, yüz UV'si, yardımcı kemikler ve kıyafet kesimleri Lilith'e özgüdür. Başka poz ya da karakterde bunları elle yeniden belirleyin. Otomatik retopoloji veya seri üretim yapılmaz.

Karakter için sabit üçgen eşiği yoktur. Sayımı, malzeme ve ağırlık kontrollerini, görsel incelemeyi ve sahne ölçümünü koruyun. Optimizasyon kararlarını hedef donanımdaki ölçüme bağlayın.
