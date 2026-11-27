# Boss saldırıları

Güncelleme: 2026-11-27. Yol haritası 5. aşama. Kodlandı; Roslyn 0 hata, Unity'de oynanmadı, commit yok. Hamle seçimleri ve sayılar ilk taslak; kullanıcı değiştirebilir (profil asset'lerinden).

## 1. Sistem
- **Boss profili** (`ScriptableObjects_Data/BossProfileSO.cs`): adı, giriş/2. faz/ölüm replikleri, 2. faz eşiği, fazlara göre ağırlıklı hamle listesi ve ayna ayarları. `EnemySO.bossProfile` ile bağlanır. **Profil yoksa boss eski davranışını birebir sürdürür.**
- **Hamle kütüphanesi** (`Enemy/EnemyBoss.Moves.cs`, `EnemyBoss`'un kısmi sınıfı): Ağırlıklı seçim yapılır. Mesafeye uymayan ve bekleme süresi dolmamış hamleler elenir; aynı hamle arka arkaya gelme ihtimali düşüktür.
- **Ortak kurallar:** Bütün vuruşlar ortak yollardan geçer: uyarı (`TelegraphAttack`), hasar (`EnemyPlayerHitUtility`: parry, dash dokunulmazlığı, çarpışma), adil uyarı alt sınırı (`CombatRules.FairWindup`), baskı ölçeklemesi. Bu yüzden Savaş Okuyucu boss saldırılarını da tehdit olarak sayar.
- **Yer işareti** (`VFX/BossGroundMarker.cs`): Alan saldırısı için yerde dolan daire. Kızıl = parry'lenemez, mor = normal.
- Hamle sırasında boss sersemlemeye karşı zırhlıdır (eski kombo ve atılmada olduğu gibi). Parry ve denge kırılması hamleyi keser.

## 2. Hamleler

| Hamle | Ne yapar | Karşılık |
|---|---|---|
| Kombo (eski) | 3 vuruş, sonuncusu kızıl | Parry / son vuruşta kaç |
| Atılma (eski) | Uzun mesafeli hücum | Yana kaç |
| Mermi halkası (eski) | 360° mermi | Aralardan geç / saptır |
| Mermi yelpazesi | Oyuncuya doğru 3–5 mermi | Saptır (İnsan) / yana kaç |
| Yer vuruşu | Bossun çevresinde kızıl alan | Alandan çık |
| Sıçrayıp ezme | Oyuncunun üstüne iner; ayna boss kaçış yönüne önden nişan alır | İşaret dolmadan çık |
| Çağırma | Yardımcı düşman çağırır (boss ölünce ödülsüz ölürler) | Önce yardımcıları ya da bossu hedefle |
| Gard | Önden gelen vuruşları bloklar, vurulursa karşılık atılması yapar; 3. blokta kırılır ve 0.8 sn açık kalır | Bekle ya da 3 vuruşla kır |
| Gecikmeli vuruş | Uyarı biter, vurmaz, duraksar, yeniden kısa uyarıyla vurur | Erken parry'leme |
| Kılıç zinciri | 3–6 hızlı vuruş, sonuncusu kızıl olabilir | Ritmi oku |
| Kanlı Kabul duruşu | Vuruşların yarısını emer, sonra güçlenmiş kızıl atılma | Duruş bitene kadar bekle |
| Gölge atılması | Oyuncunun içinden geçer, temasta vurur | Zamanında kaç |
| Yankı kombosu | Oyuncunun bu run'daki en güçlü kombosunu, kaçışlarıyla birlikte geri oynatır | Kendi kombonu tanı |

## 3. Bosslar

| Boss | Kimlik | 1. faz | 2. faz |
|---|---|---|---|
| **Büyük Şeytan** (`Enemy_Boss`) | Ham güç | Kombo, atılma, kızıl yer vuruşu, Kamikaze çağırma | Uzak durur: mermi halkası, mermi yelpazesi, sıçrayıp ezme, Kamikaze |
| **Büyük Şeytanın Yankısı** | Anı, kısa ve hızlı | Kombo, atılma, yer vuruşu | Mermi halkası, yelpaze (bekleme ×0.7) |
| **Demon King** | Halkını koruyan hükümdar | Gard, kombo, kızıl yer vuruşu, Assassin/Caster çağırma, gecikmeli vuruş | Yakın dövüş: yer vuruşu, sıçrayıp ezme, 4'lü zincir, Assassin, gard |
| **Heroine** | Eski kahraman, hızlı ve okuyan | 5'li zincir, gard, gecikmeli vuruş, atılma | 6'lı zincir, gecikmeli vuruş, sıçrama, Duelist/Deadeye muhafızlar |
| **Reddedilen Yarı: İblis** (İnsan rotası sonu) | Ayna, İblis fiilleri | Zincir, gölge atılması, Kanlı Kabul, sıçrama, gecikmeli vuruş, yankı kombosu | Gölge atılması, zincir, yankı ağırlıklı |
| **Reddedilen Yarı: İnsan** (İblis rotası sonu) | Ayna, İnsan fiilleri | Gard + riposte, gecikmeli vuruş, zincir, atılma, yankı; oyuncu yakında saldırınca **Adım** (kısa dokunulmaz yan adım) | Gard, gecikmeli vuruş, kızıl son vuruşlu zincir, yankı, yelpaze |

Replikler (taslak, profil asset'lerinden düzenlenir):
- Büyük Şeytan: "Ya seni ben yaparım ya da sen beni."
- Demon King: "Halkım için. Senin için bile."
- Heroine: "Seni kimsenin silahı olma diye kaçırdım."
- Ayna bosslar: Giriş repliğini Savaş Okuyucu'nun laf sokmasından alır.

## 4. Ayna boss nasıl uyum sağlar
- **Hamle ağırlıkları:** Raporun karşı taktikleri hamle ağırlıklarını değiştirir (`mirrorAdaptStrength`, varsayılan 2):
  - erken parry'leyen → gecikmeli vuruş
  - kaçan → sıçrayıp ezme ve gölge atılması
  - yana kaçan → yer vuruşu
  - uzak duran → atılma ve mermi
  - fırsatçı → gard ve Kanlı Kabul
  - çarpışmacı → kızıl son vuruşlar
  - düzenli vuran → düzensiz bekleme aralıkları
- **Yön tahmini:** Sıçrayıp ezme, oyuncunun kaçış yönü eğilimine göre önden nişan alır.
- **Adil okuma:** Karşı taktik güçlüyse boss "OKUYOR" yazısıyla bunu belli eder.
- **Güncel kalma:** Rapor 5 saniyede bir yenilenir; boss dövüş içinde oyuncunun değişen tarzını izler.

## 5. Kurulum
1. `TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur` (boss verileri ve odalar)
2. `TempoBlade/Rota/Boss Profillerini Olustur ve Bagla` → `ScriptableObjects/Bosses/` içinde 6 profil; boss verilerinin boş `bossProfile` alanına bağlanır.

## 6. Sınırlar
- Bütün bosslar hâlâ aynı `EnemyBoss` prefab'ını, modelini ve animasyonlarını kullanıyor. Hamleler sprite rengi, uyarı yayı ve yer işaretiyle okunuyor; kendi modelleri ve animasyonları 2.5D hattında ayrı iş.
- Gard her yönden bloklar (yön kontrolü yok). Kanlı Kabul duruşu `BloodAcceptAura`'yı yeniden kullanıyor.
- Büyük Şeytan'a da profil veriliyor; eski davranış isteniyorsa `Enemy_Boss` verisinde `bossProfile` boş bırakılmalı.
