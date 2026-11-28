# TempoBlade geliştirme yol haritası

Güncelleme: 2026-11-27. Sıra kullanıcının kararıdır. Testler en sona bırakıldı (kullanıcı kararı); her aşama yalnız derleme denetimiyle ilerler.

| Sıra | Aşama | Durum |
|---|---|---|
| 1 | Form sistemi (İnsan / İblis) | Kodlandı, oynanmadı. Ayrıntı: [form-sistemi.md](form-sistemi.md) |
| 2 | Rota bölümü (yankı, 3 oda + ebeveyn, ikinci seçim, son boss, 4 son) | Kodlandı, oynanmadı. Bosslar yer tutucu |
| 3 | **Yapay zekâ gözden geçirmesi** | 3a, 3b, 3c kodlandı; kalanlar testte ölçülecek |
| 4 | **Hissiyat (game feel)** | İlk tur kodlandı ([hissiyat.md](hissiyat.md)); ses/animasyon kaldı |
| 5 | **Boss saldırıları** | Kodlandı ([boss-saldirilari.md](boss-saldirilari.md)); modeller ayrı iş |
| 5b | Ayarlar paneli ve Developer Ayarları (kullanıcı isteği 2026-11-27) | Kodlandı ([ayarlar.md](ayarlar.md)) |
| 5c | Panel yürüme hatası, yeni pause paneli, hissiyat 2. tur, 2.5D yapılar (kullanıcı isteği 2026-11-27) | Kodlandı; modeller üretildi ([varliklar-2-5d.md](varliklar-2-5d.md), [hissiyat.md](hissiyat.md) §7) |
| 6 | Testler ve düzeltmeler, ardından commit | En son |
| 7 | **Omurga dalgası** (Game Design Bible v1.0: kayıt sürümleme, Ölçü v2, nadirlik / +15 / Uyandırma, eşya ve ganimet, stat satışsız dükkân ve gün, Nabız Odası ve iki kalp; kullanıcı isteği 2026-11-28) | Kodlandı, oynanmadı. Ayrıntı ve test listesi: [omurga-dalgasi.md](omurga-dalgasi.md) |

Boss saldırıları baştan akılda tutulur: 3. ve 4. aşamada yazılan her ortak parça (saldırı sırası, uyarı dili, vuruş geri bildirimi) bossların da kullanacağı biçimde kurulur.

## 3. Yapay zekâ gözden geçirmesi

### 3a. Mob yapay zekâları
Mevcut durum (kod okuması): 12 düşman türü, her biri kendi sınıfında (`Enemy/Enemy*.cs`, toplam ~9.8k satır), ortak taban `EnemyBase`. Düşmanlar arasında saldırı sırası yok; hepsi aynı anda saldırabilir.

Yapılacaklar:
- Her türün davranışını tek tabloda çıkar: yaklaşma, saldırı, uyarı süresi, bekleme, kaçış; zayıf ve güçlü yanları.
- **Saldırı sırası (attack token):** Aynı anda en çok N düşman yakın dövüş saldırısı yapsın; diğerleri çevrede dolaşsın ya da pozisyon alsın. N tempoya göre artabilir. Bosslar ve elitler kendi önceliğini alır.
- Rol tutarlılığı: insan ve şeytan tarafı (form rotası) aynı role farklı his versin. Örneğin Melee disiplinli, Assassin sinsi olsun.
- Okunabilirlik: her saldırının uyarısı var mı, uyarı süreleri adil mi; kızıl (parry'lenemez) ve mor (normal) dil tutarlı mı.
- Sıkışma ve yol bulma hataları, ölürken ya da sersemken saldırı gibi sorunlar (bir kısmı 2026-11-26'da düzeltildi).

### 3a — durum (2026-11-27)
**Saldırı sırası yapıldı** (Roslyn 0 hata, Unity'de oynanmadı, commit yok): `Enemy/EnemyAttackCoordinator.cs`. Aynı anda yakın dövüş saldırganı T0–T1'de 2, T2–T3'te 3. **Uzak saldırganlar sıraya girmez** (kullanıcı kararı 2026-11-27: şimdilik hep saldırabilsinler; `RangedSlotsEnabled = false`, bağlantı kodu yerinde). Elit +1, boss sıra dışı. Yer süreli kiralanır (saldırı bitince bırakılır, sersemleme ya da ölümde süre dolunca boşalır). Sırası gelmeyen Melee, menzilin biraz dışında oyuncunun çevresinde yan yan dolaşır. Duelist gard mesafesini korur, Assassin görünmez izlemeyi sürdürür, uzak saldırganlar konum almaya devam eder. Sınırlar ve kapatma anahtarı `EnemyAttackCoordinator` içindeki statik alanlarda.

**Envanter (kod okuması):**

| Düşman | Taraf | Rol | Saldırı sırası |
|---|---|---|---|
| Melee | İnsan | 1–3 vuruşlu kombo; elitte kızıl Rend | Yakın |
| Duelist | İnsan | Gard/blok, T2 okuma penceresi, T3 düello duruşu; elitte gard borcu, yarma | Yakın |
| Deadeye | İnsan | Keskin nişancı (5.5–14 birim), nişan kilidi, yer değiştirme | Uzak |
| Trapper | İnsan | Hızlı dolaşıp tuzak bırakır, tempoyla akıllanır | Yok (alan kontrolü) |
| Warden | İnsan | Tank/koruyucu; yakına gelene ceza, öfkeli hücum | Yok (yakına gelmenin bedeli bilinçli) |
| WardenLinker | İnsan | Destek: muhafız bağı, Warden çağırma | Yok |
| Assassin | Şeytan | Görünmez izleme, arkadan vuruş, T3 ceza penceresi | Yakın |
| Caster | Şeytan | Büyü (8 birim), geri çekilme, taktik konum | Uzak |
| Dasher | Şeytan | 4–7 birimde ateş + atılma, kaçış dash'i | Atılma yakın, ateş uzak |
| Kamikaze | Şeytan | Koşup patlar; mükemmel parry iptal eder | Yok (bilinçli baskı) |
| Resonator | Şeytan | Destek: toplanma darbesi, tempo bozucu | Yok |
| Boss | Şeytan | Büyük şeytan (yankı ve rota bossları da bu sınıf) | Sıra dışı |

**3a'da kalanlar:** Her türün uyarı sürelerinin ve bekleme sürelerinin oyunla denenip adil olup olmadığına bakılması (testte), insan ve şeytan rol farkını belirginleştirme, Warden/Linker/Resonator destek davranışlarının sıra sistemiyle uyumu.

### 3b. Ayna boss yapay zekâsı (oyuncunun savaş biçimini öğrenen)
Son boss "reddedilen yarı", oyuncunun bu run'daki (ve isteğe bağlı olarak önceki run'lardaki) savaş biçimini yansıtmalı.

Elde olan: `Managers/CombatTelemetryHub.cs` zaten vuruş, parry, mükemmel parry, dash, karşı saldırı, alınan hasar ve dash ile kaçılan tehditleri kaydediyor.

Yapılacaklar:
- **Oyuncu profili:** Telemetriden özet çıkar: saldırı / parry / dash / çarpışma oranları, ortalama mesafe, kombo uzunluğu, mükemmel parry oranı, en çok kullanılan T3 düğümleri, tercih edilen yön.
- **Ayna davranışı:** Boss bu profile göre ağırlıklı seçim yapar. Oyuncu çok parry'liyorsa boss yanıltma ve gecikmeli vuruş kullanır; çok dash atıyorsa alan saldırıları; uzak duruyorsa mesafe kapatma.
- **Öbür formun fiilleri:** Boss, oyuncunun reddettiği formun fiillerini kullanır: İnsan aynası riposte ve Adım, İblis aynası Kanlı Kabul ve Gölge Atılması. Bunun için `HeroFormProfile` ayarları düşman tarafında da okunabilir olmalı.
- **Karar (kullanıcı, 2026-11-27):** run içi ve kalıcı profil karışık. Kullanıcı sistemi daha detaylı istedi ve deneysel fikirlere açık; sonra küçültülüp bütün oyuna yayılabilir.
- **Durum:** Savaş Okuyucu kodlandı (Roslyn 0 hata, oynanmadı). Ayrıntı: [savas-okuyucu.md](savas-okuyucu.md). Ayna bossun bu raporu kullanması 5. aşamada.

### 3c. Genel savaş kuralları yapay zekâsı
Her düşmanın ayrı ayrı uyguladığı ortak kurallar tek yerde toplansın:
- Hasar penceresi, sersemleme ve itilme kuralları, parry/çarpışma tepkileri, tempo kademesine göre düşman hızlanması.
- Zorluk ayarı: tempo, oda zorluğu ve elitlik tek bir "baskı" değeriyle düşman saldırganlığını belirlesin.
- Kod tekrarını azalt: ortak davranışlar `EnemyBase` ya da küçük ortak bileşenlerde olsun (savaş arayüzleri ve fizik sorgu sözleşmesi korunur).

### 3c — durum (2026-11-27)
**Yapıldı** (Roslyn 0 hata, oynanmadı): `CombatRulesSO`. Tek baskı değeri (tempo + oda zorluğu + karşılaşma + elit), bekleme süresi ve hız ölçekleme, yüksek baskıda +1 yakın dövüş yeri, Savaş Okuyucu'ya dayalı adaptif rahatlama, adil uyarı alt sınırı (elit Rend'in uyarı/vuruş uyuşmazlığı düzeltildi), merkezi parry sersemlemesi. Kural kitabı ve bulunan tutarsızlıklar: [savas-kurallari.md](savas-kurallari.md).

## 4. Hissiyat (game feel)

Mevcut durum: `CombatFeedbackDirector` (vuruş duraklaması, kamera sarsıntısı, düşman parlaması, darbe efekti), `HitStopManager`, `CameraShakeManager`, form efektleri.

**Bilinen sorun (kod okuması):** `HitStopManager` her duraklamadan sonra oyun hızını zorla 1'e döndürüyor ve tek bir duraklama çalıştırabiliyor. Parry, çarpışma, Kanlı Kabul ve son anda kaçış yavaşlatmaları birbirini kesebilir; duraklatma menüsüyle çakışma riski var. Hissiyat çalışmasının ilk işi bunu öncelikli ve üst üste binebilen bir zaman ölçeği yöneticisine çevirmek.

Yapılacaklar:
- **Vuruş:** Darbe anında kısa duraklama ağırlığa göre (hafif / ağır / son vuruş), yönlü itilme, düşman sendeleme animasyonu, kılıç izi ve kıvılcım, ses katmanları (kesik + et + metal).
- **Parry:** Normal, mükemmel ve mermi saptırma için ayrı an: zaman yavaşlaması, ekran kenarında parlama, keskin "tınn" sesi, düşmanın geri savrulması. İnsan riposte'si için ayrı vurgu.
- **Hasar alma:** Kısa kırmızı ekran kenarı, kahramanın sendelemesi, can çubuğu sarsılması, tempo düşüşünün görsel ve sesli bildirimi. İblis'in Kanlı Kabul'ü ile normal hasar alma birbirinden net ayrılsın.
- **Dash / Gölge Atılması / Adım:** Hayalet iz, form rengi (gümüş / kızıl), son anda kaçışta ses kesilmesi.
- **Tempo kademesi geçişleri:** T1–T3'e çıkış ve düşüşte sayaç, müzik katmanı ve ekran efekti.
- Ayar: tüm şiddetler tek bir ayar dosyasında toplansın (erişilebilirlik için sarsıntı ve yanıp sönme azaltılabilir).

### 4 — durum (2026-11-27)
**İlk tur yapıldı** (Roslyn 0 hata, oynanmadı). Vuruş duraklaması yöneticisi hiçbir sahnede olmadığı için şimdiye kadar hiç çalışmıyordu; artık kendiliğinden oluşuyor ve istekler üst üste binebiliyor. Ekran kenarı geri bildirimleri eklendi: hasar, düşük can, Kanlı Kabul, parry, riposte, öldürme, son düşman, tempo kademesi. Oyuncu ayarına "Ekran parlaması" eklendi, ekran yazıları Türkçeleştirildi. **Karar (kullanıcı):** Parry penceresinin yüksek tempoda daralması bilinçli bir zorluk olarak kalıyor. Ayrıntı: [hissiyat.md](hissiyat.md).

## 5. Boss saldırıları

### 5 — durum (2026-11-27)
**Yapıldı** (Roslyn 0 hata, oynanmadı): profil tabanlı hamle sistemi (13 hamle), 6 boss profili ve ayna bossun Savaş Okuyucu'ya göre uyumu. Aşağıdaki taslak tablo yerine güncel tablo [boss-saldirilari.md](boss-saldirilari.md) içinde.

3. ve 4. aşamanın üzerine kurulur. Mevcut bosslar `EnemyBoss` prefab'ının stat kopyaları (yer tutucu).

| Boss | Kimlik | Saldırı fikirleri (taslak, kullanıcı onayı gerekir) |
|---|---|---|
| Büyük Şeytan (+ yankı) | Ham güç | Mevcut kombo, alan vuruşu, çağrılan yardımcılar; yankı daha kısa ve hızlı |
| Demon King | Halkını koruyan hükümdar | Kalkanlı savunma, muhafız çağırma, kızıl ağır saldırılar, faz geçişinde gerçeği anlatma |
| Heroine | Eski kahraman | Hızlı kılıç zinciri, parry'leyen savunma, kraliyet muhafızlarıyla birlikte |
| Reddedilen Yarı | Ayna | 3b'deki oyuncu profili + öbür formun fiilleri |

Her boss için: model ve animasyon (2.5D hattı), saldırı listesi ve uyarı dili, fazlar, ölüm/diyalog anı.

## Açık kararlar
- Mob saldırı sırası sınırları: öneri uygulandı (yakın 2/2/3/3, uzak 2/2/2/3); oyunda denenip ayarlanacak.
- Boss saldırı fikirleri (tablodaki taslak) onaylanacak.
