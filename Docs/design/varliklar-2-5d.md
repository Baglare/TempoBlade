# 2.5D yapılar: portallar, kapılar, demirci, dükkân

> Üretim hattı kaydıdır. Görünüş kuralları için `Docs/ArtBible/AstralFracture/ART_BIBLE.md` geçerlidir.

Güncelleme: 2026-11-27. Kullanıcı isteği: portal, demirci vb. yapıları 2.5D ve temaya uygun varlıklara çevirmek. Kodlandı ve modeller üretildi; Unity'de bağlanmadı ve oynanmadı, commit yok.

## 1. Üretim hattı
- **Model betiği:** `ArtSource/Props/props_builder.py`. Blender'ı arka planda çalıştırır ve açık Blender oturumuna dokunmaz:
  `D:\SteamLibrary\steamapps\common\Blender\blender.exe -b --factory-startup -P ArtSource/Props/props_builder.py`
  Çıktılar: `Assets/_Project/Art/Models/Props/*.fbx` (6 model) ve `ArtSource/Props/props.blend`.
- **Ölçü ve yön:** 1 Blender birimi = 1 oyun birimi, zemin z=0, ön yüz -Y.
- **Malzemeler:** Adları `TB_*`. Unity tarafı bu adlara göre kendi URP malzemelerini kurar (`Art/Materials/Props`); adında "Glow" geçenler ışık yayar.
- **Unity bağlantısı:** menü **`TempoBlade/2.5D/8 - Portal ve Hub Yapilarini Bagla`** (`Editor/PropModelSetup.cs`).
  - `Door.prefab` ve `ExitPortal.prefab`'a "Visual3D" ekler (model, renkli nokta ışık, canlandırma) ve prefab'ları kaydeder.
  - Hub sahnesi açıksa `StartPortal`, `GoToMainMenuPortal`, `Blacksmith` ve `UpgradeTable` nesnelerine de ekler. Sahne kaydedilmez, kaydetmek sana kalır.
  - Tekrar çalıştırılabilir. Geri almak için Visual3D'yi silmek yeterli.
- **Canlandırma** (`VFX/Visual3D/PropAnimator.cs`): Portal enerji yüzeyi ("Swirl") döner, ışık yayan malzemeler ve nokta ışık yavaşça nabız atar.

## 2. Modeller (palet: siyah/grafit taş, mor-cyan enerji, kızıl tehlike)

| Model | Nerede | Ne var | Üçgen |
|---|---|---|---|
| `Portal_Run` | Hub: savaşa başla | Taş kemer, mor enerji yüzeyi + cyan çekirdek, rün şeritleri, kızıl boynuzlu altın taç | ~1.480 |
| `Portal_Menu` | Hub: ana menü | Aynı kemer, sönük gümüş-cyan, demir boynuzlar | ~1.480 |
| `Portal_Exit` | Oda çıkışı | Cyan ağırlıklı kemer, taçsız | ~1.440 |
| `Door_Reward` | Ödül kapısı | Taş sütunlar ve dikenler, demir bantlı ahşap kanatlar, mor rün ve yarık. Ödül ve kilit simgeleri 2D olarak görünür kalır | ~750 |
| `Blacksmith` | Hub: demirci | Taş ocak, kızıl korlar, baca, örs ve kızgın bıçak, çekiç, su fıçısı | ~650 |
| `Shop` | Hub: dükkân | Mor tenteli tezgâh, sandıklar, iksirler, kılıç, cyan fener, gözleri parlayan kukuletalı tüccar | ~850 |

## 3. Sınırlar
- Modeller betikle üretilmiş, sade (low-poly) yapılar; boyalı doku yok. Görünüş renk, ışık ve biçimle taşınıyor.
- Ödül kapısının kilitli/açık durumu modelde ayrıca gösterilmiyor; 2D kilit simgesi sürüyor.
- Hub'da başka 2D dekor (duvarlar vb.) varsa kapsam dışında; arena kiti (`TempoBlade/2.5D/6`) zemini ve duvarları kuruyor.
