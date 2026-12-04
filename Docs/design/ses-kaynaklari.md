# Ses kaynakları ve lisans kaydı (Hat 2C)

Son güncelleme: 2026-12-04. Bu dosya oyundaki her ses dosyasının nereden geldiğini ve hangi
lisansla kullanıldığını kaydeder. Yeni bir ses eklendiğinde buraya bir satır eklenir.
Lisansı belirsiz ses oyuna girmez.

## Üretim yolu

Bütün 2C sesleri `Tools/SesUretim/sentez.py` ile kodda üretilir (numpy/scipy, ffmpeg libvorbis q5,
mono 44,1 kHz). Rastgelelik sabit tohumludur: aynı komut aynı dosyayı verir. `.meta` GUID'leri
dosya yolundan türetilir ve var olan meta korunur, yani yeniden üretim kataloğu bozmaz.

```
py -3 Tools/SesUretim/sentez.py oyun          # oyundaki dosyaları yazar
py -3 Tools/SesUretim/sentez.py ornek [grup]  # Docs/design/ses-ornekleri altına dinleme örnekleri
```

## Dış kaynaklı dosyalar

| Dosya | Kaynak | Lisans |
|---|---|---|
| `Tools/SesUretim/kaynak/PerfectParryVFX.wav` | Projeye 18d8fa50 (2026-04-18, "Add audio cue system and VFX sounds") ile girdi; eski yeri `Assets/_Project/Audio/VFX/`. | Kullanıcı onayı, 2026-12-04: "Lisansını ben onaylıyorum lisanslı ayarlamıştık zamanında." |
| `Tools/SesUretim/kaynak/ParryVFX.wav` | Aynı commit, aynı eski yer. | Aynı kullanıcı onayı. |

Bu iki dosya artık oyunda doğrudan çalmaz; Parry seslerinin kaynağıdır. Oyuna girmedikleri için
`Assets/` dışına taşındılar.

`Assets/_Project/Audio/VFX/4-Dash-VFX.wav` kaldırıldı (yerine kodla üretilen Dash geldi).

## Kaynaktan türetilen dosyalar (Parry)

Hepsi `Assets/_Project/Audio/Sfx/Parry/` altında. Lisans: yukarıdaki kaynağın lisansı.

| Dosya | Türetme |
|---|---|
| `PerfectParry_Body.ogg` | PerfectParryVFX: başlangıca kırpılmış (6 ms önce), 0,83 s, +2 yarıton, 3 kHz üstü +4 dB |
| `PerfectParry_Crack.ogg` | PerfectParryVFX'in ilk 70 ms'i, gövdeden yaklaşık dört yarıton tiz, 3,5 kHz yüksek geçiren |
| `PerfectParry_Ring.ogg` | PerfectParryVFX'in 3,6–4,3 kHz bandı |
| `Parry_Body.ogg` | ParryVFX: −1 yarıton, 3,2 kHz alçak geçiren, 2 kHz üstü −3 dB, 0,45 s |
| `Parry_Thud.ogg` | ParryVFX'in 260 Hz altı |

## Kodla üretilen dosyalar (dış örnek yok, proje malı)

Bu dosyalarda hiçbir dış ses örneği kullanılmadı; tamamı `sentez.py` içindeki sentezden çıkar.
Lisans: projenin kendisi.

- `Sfx/Parry/Focus_Tin_01-02.ogg`, `Focus_Start_01-02.ogg`
- `Sfx/Dash/Dash_01-04.ogg`
- `Sfx/Hit/Hit_Flesh_01-04.ogg`, `Hit_Cut_01-04.ogg`, `Hit_Metal_01-03.ogg`
- `Sfx/Tempo/TierUp_T1.ogg`, `TierUp_T2.ogg`, `TierUp_T3.ogg`, `TierDown.ogg`
  (T3, `PerfectParry_Crack` türetmesini de içerir; o parça yukarıdaki lisansa bağlıdır)
- `Sfx/Arena/Slab_Crack.ogg`, `Slab_Impact_01-02.ogg`, `Crystal_Hit_01-02.ogg`, `Crystal_Shatter.ogg`, `Rift_Fall.ogg`
- `Resources/Audio/Music/Katman/Perc_Tick.ogg`, `Perc_Pulse.ogg`
- `Resources/Audio/Music/Katman/BGM_BladeInMotion_vurus.txt`: müzik parçasından çıkarılmış vuruş
  zamanları (ses değil, ölçüm verisi; 503 vuruş, yaklaşık 166 BPM)

Dinleme örnekleri (`Docs/design/ses-ornekleri/`) yukarıdaki dosyalardan ve mevcut savaş
müziğinden kurulur; yalnız karşılaştırma içindir, oyuna girmez.

## Kullanıcı kararları (2026-12-04)

- Kaynak: yalnız kodla üretim; ücretli hizmet ya da indirme yok.
- Arena olayları: yazı yok, yalnız ses.
- Müzik: kodla ince katman (mevcut savaş müziğinin vuruşuna oturan tik ve nabız; T1'den başlar).
- Dash: "B: hava yırtığı".
- Parry: önce tamamen sentez denendi; kullanıcı "cam gibi" buldu. Ölçüm: eski Parry'nin enerjisinin
  %56–66'sı 150 Hz altında, spektral düzlüğü yaklaşık 0,3; sentez sürümlerde alt bas yoktu ve düzlük
  sıfıra yakındı. Kullanıcı eski klipleri düzenlemeyi istedi ve "G2: anında vuruş" sürümünü seçti.
- Geri kalan her ses aynı karakterde: ağır, alt bası olan, pürüzlü; astral ya da camımsı değil.
  Seçimler asistana bırakıldı ("en kötü sonra değiştiririz").

## Hat 3F: boss sesleri (2026-12-05)

Kaynak: yalnız kodla üretim (`Tools/SesUretim/sentez.py`; `clock_tick`, `second_freeze`, `rift_open`). Lisans sorunu yok.

| Dosya | Olay | Not |
|---|---|---|
| `Audio/Sfx/Boss/Clock_Tick.ogg`, `Clock_Tock.ogg` | BossClockTick (60) | Saniye Bekçisi'nin ibresi; tik/tak iki perde. Saniye anının bitişinde de bir kez çalar. |
| `Audio/Sfx/Boss/Second_Freeze.ogg` | BossSecondFreeze (61) | Saniye anı ve donan alan: alçalan, boğuk zaman durması. |
| `Audio/Sfx/Boss/Rift_Open.ogg` | BossRiftOpen (62) | Demon King'in dövüş içi yarığı. |

## Henüz kodla yer tutucu kalanlar

Kataloğunda klip olmayan olaylar `ProceduralSfx` ile çalar: Deflect/Ping, ParryStart, ParryFail,
Clash, Enemy* olayları ve diğerleri. Bunlar 2C'nin sonraki dalgasına kalır.
