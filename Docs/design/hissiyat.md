# Hissiyat (game feel)

Güncelleme: 2026-11-27. Yol haritası 4. aşama. Kodlandı; Roslyn 0 hata, Unity'de oynanmadı, commit yok.

## 1. En büyük bulgu: vuruş duraklaması hiç çalışmıyordu
`HitStopManager` hiçbir sahnede ya da prefab'da yoktu ve kodla da oluşturulmuyordu. Bu yüzden vuruş, parry, çarpışma, boss, infaz ve son anda kaçış duraklamalarının hepsi boşa gidiyordu. Artık yönetici kendiliğinden oluşuyor; **bu duraklamalar oyunda ilk kez hissedilecek.** Fazla gelirse tek ayardan kısılır: `GameFeelSO.hitStopMultiplier` (0 = kapalı).

## 2. Zaman ölçeği yöneticisi (`Managers/HitStopManager.cs`)
- İstekler üst üste binebiliyor; aktif olanların en yavaşı uygulanıyor, biri bitince diğerleri sürüyor. Eskiden tek bir sayaç vardı ve her duraklama oyun hızını zorla 1'e döndürüyordu; örneğin son anda kaçışın 0.4 sn'lik yavaşlaması ilk vuruşta kesiliyordu.
- Duraklatmaya saygı gösteriyor: oyun hızı 0 iken (duraklatma, modal pencere) dokunmuyor.
- Tempo kademesi değişince hızı 1'e çeken satır kaldırıldı (`TempoManager.ApplyGlobalSpeed`).
- İnfazın kendi yavaşlatması yöneticiye bağlandı.
- API aynı kaldı (`PlayHitStop`, `PlayHeavyHitStop`); yeni olan `RequestSlowMotion(ölçek, süre)`.

## 3. Ayarlar
- `ScriptableObjects_Data/GameFeelSO.cs`: Bütün süreler, renkler ve şiddetler burada. Menü `TempoBlade/Hissiyat/Ayar Asset'ini Olustur veya Sec` → `Resources/GameFeel.asset`. Asset yoksa kod varsayılanları kullanılır.
- Oyuncu ayarlarına **"Ekran parlaması"** kaydırıcısı eklendi (0 = kapalı); ışığa duyarlı oyuncular için. Mevcut "Ekran sarsıntısı" ayarı da `GameFeel.shakeMultiplier` ile çarpılıyor.

## 4. Eklenen anlar (`VFX/GameFeelDirector.cs`)
Kendiliğinden oluşan bir ekran kenarı katmanı (HUD'un üstünde, modal pencerelerin altında):

| An | Geri bildirim |
|---|---|
| Hasar alma | Kırmızı ekran kenarı (darbe büyüklüğüne göre). Sarsıntı artık darbenin can yüzdesine bağlı (eskiden her darbe 6). Canın %15'inden büyük darbede kısa duraklama |
| Düşük can (%30 altı) | Kenarda hızlanan kırmızı nabız |
| Kanlı Kabul | Normal hasardan ayrı mor-kızıl kenar (kırmızı hasar kenarı çıkmaz) |
| Mükemmel parry | Cyan kenar + 0.14 sn yavaş çekim |
| Normal parry / mermi saptırma | Hafif beyaz / cyan kenar |
| Riposte, son anda kaçış (İnsan) | Gümüş kenar |
| Karşı saldırı vuruşu | Ek kısa duraklama + mor kenar |
| Düşmanı öldüren vuruş | Ek kısa duraklama + hafif sarsıntı |
| Odadaki son düşman | 0.45 sn yavaş çekim |
| Tempo kademesi yükselişi | Kademe renginde kenar (T1 cyan, T2 mor, T3 kızıl) |
| Hasarla kademe düşüşü | Gri kenar + "TEMPO ↓" yazısı |

Vuruşun kendi geri bildirimi (düşman parlaması, darbe efekti, kılıç izi, sınıfa göre duraklama ve sarsıntı) `CombatFeedbackDirector`'da duruyor; yeni yönetici onun üstüne ekliyor.

## 5. Türkçeleştirme
Ekran yazılarında kalan İngilizceler Türkçeye çevrildi (kullanıcı kuralı):
- Parry ve karşı saldırı: KUSURSUZ PARRY!, SAPTIRMA!, BOŞA, PARRY / DASH KARŞILIĞI!
- Düşman durumları: SERSEM!, SENDELEDİ!, GARD KIRILDI!, KIRILDI!, GARD, ZIRH
- İnfaz ve boss: İNFAZ!, BOŞA!, 2. AŞAMA!, BOSS YENİLDİ!
- Resonator ve WardenLinker: TOPLANIN!, STATİK, PATLAMA!, DORUK, RİTİM ŞOKU, BAĞLANDI, MUHAFIZ!
- Diğerleri: AKIŞ YANKISI, KAÇIŞ!, SAPTIRMA İSABETİ!
- Oda sonu özeti: ODA ÖZETİ, DEVAM, Eğilim.

Skill ağacında ASCII yazılmış Türkçe başlıklar ("AGAC SECIMI") gibi yerler kaldı (ayrı küçük iş).

## 6. Kalanlar (sonraki hissiyat turları)
- **Ses katmanları:** kesik + et + metal; mükemmel parry'de keskin ses, son anda kaçışta ses kesilmesi. Ses varlıkları gerekiyor.
- **Kahramanın sendeleme animasyonu** ve can çubuğunun sarsılması (sayaç bileşeni).
- **Dash izleri form rengiyle:** gümüş ya da kızıl hayalet iz; şu an eski sprite izi 3D modelde görünmüyor olabilir.
- **Tempo kademesine göre müzik katmanı.**
- Testte birlikte ayarlanacaklar: duraklamalar artık gerçekten çalıştığı için toplam "durma" fazla gelebilir. İlk ayar noktası `hitStopMultiplier`, sonra `CombatFeedbackDirector` içindeki sınıf süreleri.

## 7. İkinci tur (2026-11-27, kullanıcı: "öldürme, iyileşme, hasar alma hissiyatı zayıf")
Kodlandı; Roslyn 0 hata, oynanmadı. Ayarlar `GameFeelSO` içinde "Ölüm, iyileşme, hasar alma" başlığında.
- **Öldürme** (`VFX/FeelBurst.cs`, `EnemyBase.OnAnyEnemyKilled`):
  - Düşmanın tarafına göre renkli patlama (şeytan kızıl-mor, insan cyan-gümüş, diğerleri mor), genişleyen halka, kıymıklar. Elitte ×1.4, mini bossta ×1.8, bossta ×2.4.
  - Ölen düşmandan kahramana kavisli uçan enerji parçacıkları.
  - Seri öldürme (1.2 sn içinde): "ÇİFTE!", "ÜÇLÜ!", "KATLİAM!" yazıları; 3. öldürmeden sonra kısa yavaşlama ve renkli kenar.
  - Boss ölümü: 0.7 sn yavaş çekim, büyük ekran kenarı, güçlü sarsıntı.
- **İyileşme:**
  - Kahramanın çevresinden yükselen yeşil-cyan parıltı, can çubuğu parlaması, yeterince büyükse yeşil ekran kenarı.
  - Can çalma gibi küçük iyileşmeler 0.3 sn boyunca toplanıp tek efekt olarak gösterilir; ekran sürekli yanıp sönmez.
- **Hasar alma:**
  - Kahramanın üstünde kızıl kıymık patlaması.
  - Büyük kırmızı "-N" sayısı (düşmana verilen sarı sayılardan ayrı).
  - Can çubuğunda kızıl parlama ve kılıç sayacının sarsılması.
  - Canın %8'inden büyük darbede cyber-glitch bantları (ekran parlaması ayarına uyar).
- **Düşük can:** Can %30'un altına inince sayaçtaki can şeridi kızıl-yeşil arasında nabız atar (ekran kenarı nabzına ek).
- Oda başında can kayıttan yüklenirken hasar/iyileşme efekti tetiklenmez.
