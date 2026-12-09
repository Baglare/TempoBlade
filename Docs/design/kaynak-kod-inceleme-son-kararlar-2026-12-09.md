# TempoBlade — Son inceleme kararları (2026-12-09)

Dayanak: [çözüm durumu](kaynak-kod-inceleme-cozum-durumu-2026-12-08.md), [beş tur kararları](kaynak-kod-inceleme-acik-kararlar-2026-12-08.md). Taban: feature/combat-v3, 54efbe70ff8d68a5a0c53de5ef8cdc110f22927d. Kullanıcı son incelemede K08.1 C, K08.2 C, K34 A ve diğer değerler A seçeneklerini açıkça onayladı. Yalnızca tasarım kaydı; uygulanmış veya oynanışta kabul edilmiş sayılmaz.

## K08.1 — Örs Dönüşü
Duvar çarpması ikincil hasar olarak kalır; kısa, açıkça tanımlanmış sersemletme eklenir. Yeni birincil saldırı, gard/denge kırılma ödülü veya kontrolsüz tetik zinciri üretmez. Mevcut boss/elit dirençleri ve kontrol sınırlamaları korunur. Kesin sersemletme süresi henüz onaylanmadı; mevcut tepki süreleri üzerinden dar kapsamlı öneri ve test sun, kesin denge değerini oynanış değerlendirmesinden önce kullanıcı kararı sayma.

## K08.2 — Dolaylı öldürme
Oyuncuya ait dolaylı hasarla öldürülen düşman, mevcut uygun öldürme XP ve Tempo ödüllerini de verir; altın/ganimet korunur. Her ölüm tek kez çözülür. Dolaylı hasar yeni silah saldırısı, isabet, kombo, savunma başarısı veya kırılma olgusu değildir. Öldürme ödülünün verilmesi ile perk/armağan tetiklerinin yetkilendirilmesi ayrılır. Son Söz gibi bilinçli zincirler yalnız kendi tanımlı sınırları içinde çalışır; kendiliğinden sınırsız tekrar, mükerrer XP/Tempo/ganimet ve sahte ağaç ilerlemesi yok. Mevcut XP/Tempo tutarları ve ödül uygunluk kuralları korunur; yeni çarpan oluşturulmaz.

## K34 — Sahiplik
- Doğrudan oyuncu saldırısı: oyuncu.
- Oyuncuya ait armağan, Önsezi, Nabız ve diğer dolaylı etkiler: oyuncu.
- Oyuncunun nedensel olarak tetiklediği çevresel tehlike (ör. düşmanı yarığa itme): oyuncu; nesnenin kendisi hasar kaynağı olarak ayrı kalabilir. Son temasın tek başına yeterli olup olmadığı mevcut kurallar ve olay kökü ile doğrulanır; herhangi bir geçmiş oyuncu temasını sınırsız krediye dönüştürme.
- Çağrılmış yoldaşın öldürmesi: yoldaş destekli oyuncu ödülü. Yoldaşın katkısı kaybolmaz, oyuncunun yapmadığı Parry, Ölçü veya silah saldırısı XP'si üretilmez; mevcut ortak öldürme/çalınan öldürme ayrımı korunur.
- Düşmanın kendiliğinden ölümü: oyuncuya otomatik kredi yok.
Sahiplik, ödül ve tetik politikalarını birbirine karıştırma. Son oda/son düşman, gecikmeli ölüm, çevre/yoldaş ortak katkısı ve zincirleme ölümde tekil ödül ve kayıt sırası test edilir. Belirsiz sahiplik veya XP dağıtım kurallarını raporla; keyfi ödül oranı ekleme.

## Diğer değerler — kabul
- K60: Er 3; Atılgan, Büyücü, Kor, Kızıl, Nişancı, Suikastçı, Örs 2; Muhafız 1 doğru karşılık eşiği mevcut başlangıç değerleri olarak kabul. Mühürlü 0 eşiğinin anlamı ve yanlışlıkla otomatik öğrenilmiş sayılma riski ayrıca doğrulanır; anlamı belirsizse karar açık kalır. Pedia Dene alıştırması gerçek savaşta öğrenilmiş sayılmaz.
- K59: 0,35 sn giriş koruması kabul; mevcut manuel/otomatik ilerleme korunur. K24: 0,35 sn çift tık kabul, plan kipinde satın alma yok; anında satın alma korunur.
- K42: eski kayıt göçünde yalnız kanıtlanabilen romantik kırgınlıklar sayılır; aynı gün belirsizliği oyuncu aleyhine yorumlanmaz. Ayrılık geri açılmaz.
- K43.2: ilk geçerli son korunur; beş dize sonradan toplanırsa diyalog metni görev sırasıyla uyumlu hale getirilir. İlk sonun kilidi değişmez.
- K25: seed şimdilik günlükte ve EncounterSeedPin üzerinden; gelecekte Developer Mode'da görünür yapılması hedeflenir. Yeni arayüz veya Developer Mode uygulaması bu turun kapsamında değil.
- K05: ek karar A ve mevcut görsel ayrım korunur. Görünmeyen Önsezi ödülleri, kısa yavaşlama ve ses/ödül işaretlerinin hissi manuel kabulde incelenir.

## Sınırlar ve kabul
K35 özel görev odası ayrı tasarım olarak açık; K20/K22 ve diğer ertelenen işler kendiliğinden açılmaz. Yeni mekanik, geniş refactoring, keyfi denge değişikliği, merge yok. Önceki düzeltmeler ve kayıt yalıtımı korunur. Hedefli regresyon, derleme, iki harness ve ilgili Unity Play Mode senaryoları çalıştırılır; değişikliklerin build/smoke etkisi değerlendirilir, önceki sürümden taşınan kanıt açıkça belirtilir. Otomatik doğrulama ile gerçek manuel oynanış kabulü ayrı tutulur. Sonuçlar çözüm durumu belgesine yazılır. Tamamlanmamış tasarım kararları ve doğrulanmamış davranışlar açık kalır.

Bu commit yalnızca tasarım belgesi; oyun kodu, assetler, denge ve yol haritası değişmedi.
