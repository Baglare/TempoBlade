# Savaş Okuyucu: oyuncunun savaş biçimi analizi

Durum: **kodlandı (2026-11-27), Roslyn 0 hata, Unity'de oynanmadı, commit yok.** Deneysel; sayılar ilk tahmin.
Amaç: Ayna boss (Reddedilen Yarı) oyuncuyu tanısın. Sonra aynı sistem küçültülüp bütün oyuna yayılabilsin.
Kullanıcı kararı: ayna boss **run içi ve kalıcı profili karışık** kullanır.

## 1. Mimari

```
Oyuncu olayları ──┐
Düşman uyarıları ─┼─► PlayerStyleAnalyzer ──► RunProfile (hızlı) ─┐
Örnekleme 0.25 sn ┘                         └► PersistentProfile ──┼─► PlayerStyleReport ──► ayna boss / oyun geneli
                                               (kayıtta, yavaş)    ┘   (karıştırılmış)
```

| Dosya | Görev |
|---|---|
| `Analysis/PlayerStyleTypes.cs` | Veri türleri: eylem/tepki/kaçış yönü, unutan histogram, hareketli ortalama, profil, alışkanlık modeli, kayıtlı kombo |
| `Analysis/PlayerStyleAnalyzer.cs` | Dinleyici ve çözümleyici. Kendiliğinden oluşur, sahneler arası yaşar, oynanışı değiştirmez |
| `Analysis/PlayerStyleReport.cs` | Karıştırma, arketipler, karşı taktikler, tahminler, laf sokma |
| `Editor/PlayerStyleWindow.cs` | Menü `TempoBlade/Savas Okuyucu`: Play Mode'da canlı izleme, kalıcı profili sıfırlama |

Düşman koduna dokunulmadı. Uyarılar her karede `EnemyAttackTelegraph` üzerinden izleniyor. Oyuncu tarafında yalnız `HeroFormController.OnFormAction` olayı eklendi. Kalıcı profil `SaveData.playerStyle` alanında; eski kayıtta bu alan yoksa boş profille başlanır.

## 2. Ne ölçülüyor

### 2a. Tehdit-tepki çözümleyici (sistemin kalbi)
Oyuncuya 6 birimden yakın her düşman uyarısı bir **soru** sayılır. Soru, darbe anından 0.3 sn sonra kapanır ve şunlar kaydedilir:
- **İlk cevap:** parry, normal blok, mükemmel parry, dash, üzerine vurma, çarpışma, Kanlı Kabul, tepkisiz hasar, ya da hiçbiri (düşman ıskaladı). Ağır (kızıl) saldırılar ayrıca sayılır.
- **Tepki süresi:** uyarı başlangıcından ilk cevaba kadar geçen süre.
- **Zamanlama:** parry ve dash'in darbe anına göre zamanı (eksi değer erken demek).
- **Kaçış yönü:** tehditten uzağa, tehdide doğru, sola ya da sağa.
- **Sonuç:** hasar alındı mı?

### 2b. Eylem, konum, ritim
- Eylem dağılımı: vuruş, parry, dash, çarpışma, Kanlı Kabul, infaz, bekleme.
- En yakın düşmana mesafe (5 aralık), çevresinde dönme yönü, hareket payı.
- Vuruş aralığının ortalaması ve sapması: düzenli vuran oyuncunun bir "ritmi" vardır.
- Kombo uzunluğu.
- **Cezalandırma oranı:** başarılı bir savunmadan sonraki 0.9 sn içinde saldırıyor mu?
- Hasar alma oranı, düşük canla dash eğilimi, T3'te geçen zaman.

### 2c. Alışkanlık modeli
Son iki eyleme bakarak bir sonrakini tahmin eden bir model (ikinci dereceden Markov, eski sayımlar zamanla unutulur). Buradan iki değer çıkar:
- **Tahmin edilebilirlik:** 0 rastgele, 1 tamamen tahmin edilebilir.
- **Muhtemel sonraki eylem** ve olasılığı.

### 2d. İki hızlı öğrenme ve karıştırma
- Her ölçü iki profile birlikte yazılır. Run profili hızlı öğrenir (α 0.12) ve her yeni run'da sıfırlanır. Kalıcı profil yavaş öğrenir (α 0.03) ve kayıtta durur.
- Rapor ikisini karıştırır: `run ağırlığı = run'daki tehdit sayısı / (tehdit sayısı + 20)`. Run başında oyuncu kalıcı alışkanlıklarıyla tanınır; run ilerledikçe bugünkü oynayışı ağır basar.

## 3. Çıktılar

**Arketipler (0–1):** Savunmacı, Dansçı, Saldırgan, Mesafeci, Çarpışmacı, Fırsatçı, ve baskın olanı.

**Karşı taktik ağırlıkları (ayna boss bunlara göre seçim yapar):**

| Taktik | Neye karşı |
|---|---|
| Gecikmeli vuruş | Erken parry ya da erken dash |
| Yanıltma | Tahmin edilebilir savunma |
| Kaçışı kovala (+ kaçış yönü eğilimi) | Dash'le kaçma; yön eğilimiyle oraya nişan alır |
| Alan saldırısı | Yana kaçma |
| Atılma | Uzak durma |
| Ritim kırıcı | Düzenli vuruş ritmi: boşluklara vurur |
| Zırhlı devam / yem | Savunmadan hemen sonra saldıran fırsatçı |
| Kızıl ağır vuruş | Çarpışmacı (kızıl saldırılar parry'lenemez) |
| Kesintisiz baskı | Yavaş tepki veren, sık hasar alan |

**Ölçümler:** "SENİ OKUYOR" göstergesi (alışkanlık × tahmin edilebilirlik), zorlanma, tepki süresi, parry erkenliği, sıradaki uyarıya muhtemel cevap, muhtemel sonraki eylem.

## 4. Deneysel fikirler

Yapılanlar:
- **Yankı kombosu:** Run'ın en çok hasar veren 5 vuruş zinciri, hedefe göre yönleriyle kaydediliyor (`BestCombos`). Ayna boss bunları oyuncuya kendi kombosu olarak geri oynatabilir.
- **Laf sokma:** Ayna boss dövüş başında baskın tarza göre bir cümle kurar. Örneğin "Hep sola kaçıyorsun. Ben de oradayım."
- **"Seni okuyor" göstergesi:** Oyuncu aynı tepkiyi çok tekrarlarsa yükselir.

Henüz yapılmayanlar:
- **Adil okuma:** Ayna boss bir karşı taktiği kullanacağı zaman küçük bir işaret versin: göz parlaması, "okuyor" titreşimi. Oyuncu okunduğunu görsün ve değişebilsin; bu, ezberi bozmaya teşvik eder.
- **Alışkanlık yorgunluğu:** Bir taktik dövüş içinde tekrarlandıkça bossun ona karşı ağırlığı artar. Oyuncu tarzını değiştirdikçe boss geride kalır; bu da başarıyı ödüllendirir.
- **Faz tersine çevirme:** Bossun ikinci fazı, oyuncunun en az kullandığı yanıtı zorlayan saldırılarla gelsin. Örneğin hiç parry yapmayana parry'lenmesi zorunlu bir saldırı.
- **Gölge hayaleti:** Yankı kombosunun konumları da kaydedilip son bossa yarı saydam bir "geçmiş sen" hayaleti olarak eşlik edebilir.
- **Run sonu karnesi:** Run özeti ekranında "Bu run'da 62 uyarının %48'ini parry'ledin, tepki süren 0.31 sn" gibi satırlar ve arketip rozeti.

## 5. Oyun geneline yayma (küçültülmüş sürüm)

Sistem zaten bütün oyun boyunca kayıt tutuyor. Küçültülmüş kullanım, raporun birkaç sayısını hafif ağırlıkla okumak demek:

| Kullanım | Okunan değer | Etki (öneri) |
|---|---|---|
| Elit düşmanlar | `delayedStrike`, `dodgeSideBias` | Erken parry'leyen oyuncuya bazen 0.1 sn gecikmeli vurur, kaçış yönüne biraz önden nişan alır (en çok %20 olasılık) |
| Duelist | `parryEarliness` | Okuma penceresi (T2) oyuncunun erkenliğine göre ayarlanır |
| Oda yönetmeni | arketip | Oda dalgalarında oyuncunun tarzına hafif meydan okuyan düşman karışımı (Dansçıya Trapper, Mesafeciye Dasher) |
| Adaptif zorluk | `struggle` | Zorlanan oyuncuda saldırı sırası sınırı geçici olarak 1 azalır, uyarı süresi biraz uzar |
| Skill ağacı ipucu | arketip | Oyuncunun tarzına uygun eksen önerisi |
| Hikâye | arketip | Ebeveyn bossların son sözlerinde oyuncunun tarzına küçük gönderme |

Kural: Oyun geneli kullanımlar düşük ağırlıklı kalmalı. Oyuncu "oyun beni cezalandırıyor" diye değil, "dünya bana tepki veriyor" diye hissetmeli. Ayna boss ise tam ağırlıkla oynar.

## 6. Bilinen sınırlar
- Uzak saldırı tehditleri (mermiler) tehdit olarak sayılmıyor; yalnız mermi parry'si eylem olarak geçiyor. `EnemyAimTelegraph` eklenebilir.
- Kayıt yeniden yüklenir ya da silinirse çözümleyici kayıttaki profili benimser (eski profili silinmiş kaydın üstüne yazmaz).
- Ayna bossun bu raporu gerçekten kullanması 5. aşamada (boss saldırıları) yapılacak. Şimdilik rapor ve izleme penceresi var.
