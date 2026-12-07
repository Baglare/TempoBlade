# TempoBlade — Developer Mode tasarım kararları

Tarih: 2026-12-07. Kullanıcı tarafından seçilen tercihler. Dayanak: [manuel bulgular M09](manuel-oynanis-bulgulari-2026-12-07.md), [genel değerlendirme](genel-degerlendirme-2026-12-07.md), [teknik inceleme V](kaynak-kod-inceleme-5-2026-12-07.md).

## Kesinleşen altı karar
1. Erişim oyun içinde F12 benzeri geliştirici kısayoluyla; ana menüde ayrı Developer Mode düğmesi istenmiyor. Kesin tuş ve çakışma kontrolü uygulama öncesi belirlenebilir.
2. Hem normal oyuncu kaydının geçici kopyası, hem tamamen bağımsız test profili kullanılabilmeli.
3. Sandbox savaşları mevcut oyun odalarından birinde yapılmalı; ayrı sade sandbox arenası istenmiyor. Mevcut arena seçimi mümkün.
4. Canlı denge değişiklikleri geçici kalmalı, isteğe bağlı dosyaya dışa aktarılabilmeli; gerçek assetlere otomatik yazılmamalı.
5. Asset Lab hem Developer Mode panelinden hem ayrı laboratuvar sahnesinden erişilebilir. Bu sahne ayrı sandbox savaş arenası değildir.
6. Karşılaşma yeniden başlatma, build ve rastgelelik tohumu yanında geliştirici amaçlı eylem kaydı ve tekrar oynatma isteniyor.

## Kapsam çerçevesi
Önceki görüşmede önerilen kapsam: karakter/can/gard/Tempo/form; silah türü, seviye, nadirlik, Yemin ve canlı denge; düşman/elit/Mühürlü elit, saldırı ve sayı; boss ve mevcut fazları (Dokuz Ay, Beş Yük, Pencere dahil); perk, uzmanlaşma, Ölçü/Vurgu, Nabız; Mühürdar ve olgunluk; NPC, ilişki, yoldaş ve hikâye; mevcut oda/arena/rota; model/animasyon/VFX/SFX laboratuvarı; performans, tehdit, Savaş Okuyucu ve olay analizi. Birlikte saklanabilen test build'leri, tek tık yeniden başlatma ve varsayılanlara dönme. Detaylı panel tasarımı ve her kontrolün aralığı henüz kesinleşmiş değil.

## Güvenlik ve teknik kabul önerileri
- Normal oturumdan geliştiriciye girerken mutasyondan önce yalıtım: gerçek kayıt yalnız okunarak kopyalanır, test profilindeki ilerleme gerçek kayda geri yazılmaz. İki seçenek de normal kayıttan bağımsızdır. Çıkışta normal oturumun devamı/yeniden yüklenmesi ayrıntısı uygulama öncesi kararlaştırılır.
- Test değişiklikleri runtime geçici override; dışa aktarımda orijinal ve test değerleri, varlık/parametre kimliği, sürüm ve profil bulunması önerilir. JSON/Markdown biçimi kesinleşmedi.
- Tekrar oynatma geliştirici hata üretimi içindir, oyuncuya yeni replay mekaniği değildir. Başlangıç profili, oda, build, seed, sürüm ve zamanlı giriş/eylem kaydı; gerçek tekrar üretilebilirlik doğrulanmalı. Unity fizik/zamanlama ve RNG farklarından dolayı tam deterministik replay garanti edilmez. Mevcut telemetri ve test altyapısı kullanılmalı; gerekirse kapsam kademeli doğrulanır.
- K44/K45/K51: normal kayıt, başarımlar ve yayın build'ine debug müdahaleleri sızmamalı; smoke/benchmark yalıtımı ve başarı sözleşmeleri korunmalı. F12 yalnız geliştirici/test build'inde etkin olmalı.
- Mevcut EditorTestFlow, ayarlar, SaveSandbox, Asset Studio ve performans altyapıları incelenerek kullanılmalı; paralel büyük mimari kurulmamalı.

## Statü
Altı tercih onaylıdır; kapsam ayrıntıları ve teknik kabul önerileri tartışma çerçevesidir. Henüz uygulama dalgası, öncelik sırası veya Claude promptu yok. Kod, asset, denge ve yol haritası değişmedi.
