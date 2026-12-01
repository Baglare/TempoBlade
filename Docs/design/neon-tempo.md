# Neon Tempo

> Bu belge oyundaki **mevcut** neon sistemini anlatır. Sanat yönü için tek kaynak `Docs/ArtBible/AstralFracture/ART_BIBLE.md` belgesidir: güçlü glitch yalnız olayla tetiklenir, savaş alanındaki T3 kızıl değildir. Vertical Slice bu sistemi kendi katmanıyla değiştirir; oyunun geri kalanına dilim onayından sonra bakılacaktır.

## Amaç

Oyun düşük tempoda sakin görünür; tempo yükseldikçe giderek daha neon ve glitch'li olur. T3 / maksimum tempoda efektler yoğundur. Sistem yalnızca görseldir: oynanış değerlerine, zaman ölçeğine, çarpışmalara dokunmaz. Tasarım teması: karanlık fantezi × siber-glitch (palet `#0A0A0A #292929 #8B5CF6 #22D3EE #EF4444`).

## Yoğunluk eğrisi

`TempoNeonDirector` tempodan 0..1 arası bir yoğunluk üretir (parçalı doğrusal). Yükselirken hızlı (~6/s), düşerken yavaş (~2.5/s) yumuşatılır. Sonuç oyuncu ayarı (`NeonEffects`) ile çarpılır.

| Tempo | Yoğunluk | Görünüm |
|---|---|---|
| 0 | 0.00 | Hiçbir şey |
| T1 başlangıcı (40) | 0.10 | Hafif parıltı, silik tarama çizgileri |
| T2 başlangıcı (70) | 0.35 | Görünür glitch dilimleri, renk ayrışması, düşmanlar değişmeye başlar |
| T3 başlangıcı (90) | 0.70 | Güçlü parıltı, sık glitch sıçramaları, bozulmuş düşmanlar, nabız gibi atan neon çerçeve |
| Maksimum (100) | 1.00 | Tam yoğunluk |

Kademe renkleri (ana / ikincil): T0 gri-mor / gri, T1 camgöbeği / mor, T2 mor / camgöbeği, T3 kızıl / mor. Geçişler yumuşakça karışır.

Ek sinyaller: **burst** (kademe atlayınca kısa vurgu, ~0.5 sn'de söner; kademe düşünce küçük), **glitch** (rastgele 0.06–0.22 sn'lik sıçramalar; yoğunluk 0.3'ün altında yok, 0.5'te ~2.5 sn'de bir, 1.0'da ~0.5 sn'de bir; oyuncu hasar alınca da tetiklenir).

## Katmanlar

- **Ekran katmanı:** `TempoNeonDirector` tam ekran, raycast'siz bir `Image` ile `TempoNeonScreen` shader'ını çizer (sortingOrder -50: karakter katmanının üstü, HUD'un altı). Yoğunluk, burst ve glitch sıfıra yakınken ve shader yokken kapalıdır.
- **Post-processing:** Yalnızca oynanışta (sahnede `TempoManager` varken) çalışan global, çalışma zamanında üretilen bir Volume (Bloom, Chromatic Aberration, Vignette, Color Adjustments, Lens Distortion, Film Grain). Parametreler yoğunluk/burst/glitch'ten her kare sürülür. Ana kameranın `renderPostProcessing` değeri yalnızca oynanışta açılır, çıkışta eski değerine döner. Menü ve Hub etkilenmez. Diske Volume asset'i yazılmaz.
- **Karakter birleştirme shader'ı (`TempoNeonComposite`):** 3B karakterlerin RenderTexture'ını gösteren RawImage'a (`Iso3DCamera`) atanır; parıltı, renk ayrışması ve glitch kayması ekler. Shader bulunamazsa varsayılan materyal kalır, saniyede bir yeniden denenir.
- **Düşman kabukları:** Düşmanlar ve kahraman, mesh'ini kopyalayan ek bir neon kabuk (additive) alır; tempo arttıkça kabuğun gücü ve "veri bozulması" artar. (`Assets/_Project/Scripts/VFX/Neon/TempoNeonCharacters.cs`, başka bir çalışmada yazıldı.)
- **Işıklar:** Arena ve karakter ışıkları kademe renginde atar. (`Assets/_Project/Scripts/VFX/Neon/TempoNeonLights.cs`, başka bir çalışmada yazıldı.)

## Global shader değişkenleri

Her kare, unscaled zamanla (hit-stop sırasında da akar) yazılır. Hiçbiri ayarlı değilken (edit modu) tüm shader'lar nötr/görünmez çalışmalıdır.

| Değişken | Tür | Anlamı |
|---|---|---|
| `_TempoNeonParams` | float4 | x yoğunluk (ayar ile çarpılmış), y kademe 0..3, z burst, w glitch |
| `_TempoNeonColor` | float4 | Ana kademe rengi |
| `_TempoNeonColor2` | float4 | İkincil vurgu rengi |
| `_TempoNeonTime` | float | Unscaled zaman (sn) |

C# tarafı: `TempoNeon.Intensity / Tier / Burst / Glitch / Color / Color2 / SettingMultiplier`, `TempoNeon.Kick(float)`, `TempoNeon.LoadShader(string)`, `TempoNeon.OnTierShift`.

## Oyuncu ayarı

Ayarlar > "Neon ve glitch efektleri" kaydırıcısı (`TempoSettings.NeonEffects`, PlayerPrefs `TempoBlade.NeonEffects`, 0..1, varsayılan 1). Işığa duyarlı oyuncular için tüm neon/glitch efektlerinin gücünü ölçekler; 0'da efektler kapanır. Varsayılana döndürme listesine eklidir. Tam ekran beyaz strobe yoktur; parlamalar kısa, renkli ve yoğunlukla ölçeklidir.

## Dosyalar

- `Assets/_Project/Scripts/VFX/Neon/TempoNeonDirector.cs` (`TempoNeon` statik API + yönetici)
- `Assets/_Project/Scripts/VFX/Neon/TempoNeonCharacters.cs`, `TempoNeonLights.cs`
- `Assets/_Project/Resources/Shaders/TempoNeonComposite.shader`, `TempoNeonScreen.shader`, `TempoNeonShell.shader`
- `Assets/_Project/Scripts/VFX/Visual3D/Iso3DCamera.cs` (birleştirme materyali ataması)
- `Assets/_Project/Scripts/UI/Theme/TempoSettings.cs`, `TempoSettingsPanel.cs`

## Doğrulama

Roslyn derlemesi yapılır. Unity'de henüz oynanmadı; shader derlemesi ve görsel ayarlar Unity açılınca doğrulanır.
