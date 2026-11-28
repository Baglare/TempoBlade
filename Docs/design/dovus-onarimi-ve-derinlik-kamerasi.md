# Build, dövüş onarımı, vuruş hissi ve derinlik kamerası

Güncelleme: 2026-11-28. Hepsi kodlandı; Roslyn ile `Assembly-CSharp` ve `Assembly-CSharp-Editor` 0 hata. **Unity'de oynanmadı.** Yeni shader'lar Unity'de henüz derlenmedi. Aşağıdaki test listesi kullanıcıdadır.

Kaynak: arkadaşa atılan v0.12 build'inde görülen sorunlar ve kullanıcının isteği.

## 1. Build

- Run sırası artık `Room_01 → Room_02 → Room_Boss` (Test Odası `Gameplay.unity` içindeki `RunManager.roomSequence`'tan çıkarıldı). Editörde fark edilmemesinin nedeni: `EditorTestFlow` editörde listeyi değiştiriyor.
- Menü **`TempoBlade/Build/Oyunu Derle`** (`Editor/TempoBuild.cs`): önce denetler, hata varsa build almaz.
  - Denetimler: sahne listesi, oda sırasında test odası ya da boş kayıt, eski arayüz kalıntısı, eksik script, kırık sprite, gerekli Resources varlıkları, tema fontlarında font verisi, layer'lar ve 3D renderer.
  - Build'de kaybolabilen shader varyantları için `Resources/ShaderKeep` malzemelerini oluşturur. Arena emisyonu, saydam gölge ve atılma izi çalışma anında `Shader.Find` ile kurulduğu için bunlar olmadan build editörden farklı görünebilir.
  - Sürüm `Builds/TempoBlade_vX.Y` klasörlerinden sıradaki; `bundleVersion` eşitlenir.
  - `TempoBlade/Build/On Kontrolu Calistir` yalnız denetler.
- **Build damgası** (`Core/BuildInfo.cs`): sürüm, tarih, git kısa hash. Ana menüde ve oyun durmuşken sol alt köşede yazar.

## 2. Vuruş güvenilirliği

Kök neden: hasar, silah menzilinden değil animasyondaki 3D kılıcın izdüşümünden geliyordu; pencere tuşa basınca açılıp 0.22 saniyede kapanıyordu. Yavaş silahta pencere kurulma pozunda bitiyordu. Yedek yay 20° idi.

- Hasar yetkisi silahın **menzil + yay**ına döndü. Yay açısı silah türünden (Kılıç 100°, Çift bıçak 70°, Büyük kılıç 140°, Mızrak 35°, Katana 110°, Tırpan 160°). Silahta `rangeProfile.arcDegrees` ile ezilebilir. Görünen yay aynı açıyı çizer.
- **Darbe gecikmesi** silah türünden (Çift bıçak 0.04, Kılıç 0.07, Büyük kılıç 0.18 sn). Animasyon darbe karesini bu ana hızlandırır.
- **Girdi tamponu** 0.18 sn: bekleme sırasında basılan saldırı kaybolmaz.
- **Nişan mıknatısı**: fare yönünün yakınındaki düşmana en çok 20° çevirir. **Adım**: hedef erişimin 0.9 birim dışındaysa kısa adım atar (dokunulmazlık vermez).
- **Iska**: ilk ıska komboyu sıfırlamaz; T0'da tempo cezası ×0.4.
- Eski davranış `PlayerCombat.trackedBladeIsAuthority` ile geri açılır.
- Ayarlar `Player.prefab` → `PlayerCombat` → "Vurus Guvenilirligi".

## 3. Düşman ölümü

Kök neden: `EnemyMelee.Update` ölümü kontrol etmiyordu; ölen düşman kovalamaya devam edip yeni saldırı başlatıyordu.

- `EnemyBase.Die` artık tek yerden kapatır: bileşen durur, collider'lar ve fizik kapanır, saldırı sırası yeri boşalır, yay, nişan çizgisi, büyü çemberi ve bağ çizgileri gizlenir.
- **Kesik ölümü** (`VFX/DeathSlice.cs`): model o pozda dondurulur, öldüren savuruşun açısına göre ikiye ayrılır, üst yarı kayıp düşer, ikisi veri kıymıklarına çözülür. Kenar rengi tarafa göre (insan açık cyan, şeytan kızıl). Bosslarda yok. `DeathSlice.Enabled` ile kapanır.

## 4. İlk dengeleme

| Ne | Eski | Yeni |
|---|---|---|
| Melee saldırı menzili | 3 | 2.1 |
| Caster hızı | 5.5 | 4.0 |
| Kamikaze yürüme hızı | 5 | 4.2 |
| Deadeye ok hızı | 50 | 34 |
| Starting Weapon menzili | 0.65 | 0.95 |
| Combo Dagger menzili | 0.35 | 0.55 |

Kural: kovalayan düşman oyuncu hızının (6) %85'ini, geri çekilen %70'ini geçmez; yakın dövüş menzili oyuncu erişimi + 0.2'yi geçmez. Oyunda ayarlanacak.

## 5. Vuruş hissi

| # | Madde | Ne yapıldı |
|---|---|---|
| 1 | Flash | `ModelHitFlash`: gövde 0.07 sn düz beyaz siluet, ardından bir kare vuruş yönünde kaymış cyan. Malzeme değiştirerek yapılır; ışığa ve dokuya bağlı değil. |
| 2 | Ses | `ProceduralSfx`: saldırı, ıska, isabet, ölüm, hasar alma, sersemleme, karşı vuruş, mermi sesleri kodda sentezlenir. Katalogdaki gerçek klip her zaman önce gelir. `HitMelody`: isabetler re minör pentatonikte tırmanır, tempo kademesi tınıyı değiştirir. Hasar alınca müzik kısa süre kısılır. |
| 3 | Parçacık | `HitSpray`: darbe yönünde saçılan kıvılcım çizgileri; insan sıcak çelik, şeytan mor-kızıl. |
| 4 | Knockback | `HitRecoil`: model vuruş yönünde savrulup yay gibi döner (yalnız görüntü). Ağır vuruşta `EnemyKnockback` ile 0.38 birim gerçek itme. |
| 5 | Shake + freeze | Hafif vuruşta dünya durmaz, yalnız iki gövdenin animasyonu 0.06 sn donar (`LocalFreeze`). Ağır vuruş, öldürme ve elit/boss vuruşu dünyayı durdurur. Derinlik kamerasında ağır vuruş ve öldürmede kamera darbe yönünde teper. |

Ayarlar `CombatFeedbackDirector` → "Vurus Tepkisi".

**Mermiler** (`VFX/Visual3D/ProjectileVisual3D.cs`): kodda üretilen 3D gövdeler, iz ve zemin parıltısı. Warlock: Lanet Rünü (mor kristal; aşırı yüklü atış kızıl ve büyük). Skirmisher: Kıymık (obsidyen bıçak, cyan kenar). Marksman: çelik arbalet oku, neon yok. Boss: Kızıl Hilal. Saptırılan mermi cyan olur. Kurulum gerekmez.

## 6. Derinlik kamerası

`VFX/Visual3D/IsoStage.cs`. Arena, 2D oyun katmanı ve 3D karakterler tek perspektif kamerada birleşir. 2D katman (yaylar, uyarılar, gölgeler, izler) bir dokuya çizilip eğik zemine serilir.

- Varsayılan: görüş açısı 24°, yakınlık 0.85, ek eğim 5°. T2 ve T3'te hafif yakınlaşır.
- Nişan zemin düzlemi üzerinden hesaplanır (`IsoView.ScreenToGameplay`).
- **Aç/kapa:** menü `TempoBlade/2.5D/Derinlik Kamerasi (perspektif)`; Play sırasında **F9** (editör ve geliştirme build'i). Kapalıyken eski üç katmanlı ortografik düzen çalışır.
- Ayarlar Play sırasında Hierarchy'deki "IsoStage (runtime)" nesnesinden denenir (kalıcı değil; beğenilen değer koda yazılır).

Yapılmayanlar ve bilinen sınırlar:
- Karakterlerin arenaya gerçek gölgesi yok (2D gölge lekeleri zemine yatıyor).
- Baş üstü 2D öğeler (hasar sayısı, uyarı işareti, sayaçlar) zemine yatar; karakterin arkasında kalabilir.
- İki yönlü ışık artık aynı kamerada; ışıklandırma eskisinden farklı görünebilir.

## 7. Test listesi

Unity penceresine dön, derleme bitsin, Console'da kırmızı hata ve shader hatası olmadığına bak.

1. **Vuruş:** Starting Weapon, Combo Dagger ve Test Weapon ile düşmana vur. Yay geniş mi, vuruş kaçıyor mu, adım ve mıknatıs rahatsız ediyor mu.
2. **Ölüm:** ölen düşman duruyor mu, yay ya da uyarı kalıyor mu; kesik ölümü okunuyor mu.
3. **His:** beyaz parlama, sesler, kıvılcım, git-gel, hafif ve ağır vuruş farkı.
4. **Mermiler:** dört düşmanın mermisi; saptırınca cyan.
5. **Kamera:** F9 ile aç/kapa karşılaştır. Nişan doğru mu, yay ve uyarılar düşmanla hizalı mı, Hub çalışıyor mu.
6. **Build:** `TempoBlade/Build/Oyunu Derle`; ilk oda Room 1, sol altta damga, ses ve efektler build'de de var.
