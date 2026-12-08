# TempoBlade — Kaynak kod incelemesi: açık tasarım kararları (2026-12-08)

Dayanak: [çözüm durumu](kaynak-kod-inceleme-cozum-durumu-2026-12-08.md), [inceleme I](kaynak-kod-inceleme-2026-12-07.md), [II](kaynak-kod-inceleme-2-2026-12-07.md), [III](kaynak-kod-inceleme-3-2026-12-07.md), [IV](kaynak-kod-inceleme-4-2026-12-07.md), [V](kaynak-kod-inceleme-5-2026-12-07.md), [VI](kaynak-kod-inceleme-6-2026-12-07.md), [manuel bulgular](manuel-oynanis-bulgulari-2026-12-07.md), [Developer Mode kararları](developer-mode-tasarim-kararlari-2026-12-07.md). Taban: feature/combat-v3, 02fb57bd5ff1c1c767a06e781cc4e5d81c857900. Kullanıcı beş turdaki seçenekleri açıkça seçti. Bu belge karar kaydıdır; uygulama/oynanış kabulü değildir.

## Tur 1 — Savaş
- K05 B: Önsezi görsel tercihi ile oyun kuralları ayrı. Görsel tercih pasif can yenilemesini veya Mühürdar teklif havuzunu değiştirmemeli; ayrı oyun modu yok.
- K07 A: sahip olunan armağan normal Mühür teklifinde yeniden çıkmaz; nadirlik artışının normal yolu Derinleştirme. İkiz mühür tek parça kalır. Grant'in tekrar çağrılması örtük yükseltmeye dönüşmemeli; çağıranları denetle, özel test/kurulum yollarını bozma.
- K08 C: hasar kaynakları etki bazında sınıflandırılır; bütün ek hasarlar körlemesine ikincil yapılmaz. Merkez dalgası ikincil; mevcut Nabız kanama/yankı/patlama politikası korunur. Gerçek ana silah saldırıları ve Ölçü bitiricisinin ana darbesi birincil. Mühürdar etkileri ve diğer özel hasarlar için amaç, kaynak sahipliği, gard/denge/tepki, tetik ve ödül sınırları açıkça yazılır. İkincil hasar yeni bir oyuncu saldırısı üretmemeli; istem dışı zincirler, mükerrer ödül ve kayıp ganimet önlenmeli. Sayısal denge değişikliği yok; belirsiz etkiler raporlanır. K34 sahiplik riskini bu doğrulamada göz önünde tut.
- K18 B: Ters Nabız yönü koşu içi oda geçişlerinde korunur; yeni koşu ileri yönle başlar. Head, dinlenme, ziyaret maskesi, tur ve iki kalbin bağımsız durumu korunur.

## Tur 2 — Koşu
- K25 B: karşılaşma varyasyonları koşuya özgü, yeniden üretilebilir tohum kullanır. Aynı seed ve aynı koşullar aynı karşılaşma planını verir; farklı koşular değişebilir. Hikâye, boss ve form/ebeveyn sırası korunur. Seed test/tekrar üretim için kaydedilebilir olmalı; bu tam fiziksel replay garantisi değildir.
- K26 A: Mühür, Derinleştirme, Altın ve Nefes oda temizlenince; Ön-Tempo girişte verilir. Kapıda kazanma koşulu anlaşılır gösterilir. Ödül erken/çift verilmez.
- K28 B: geçerli Mühür teklifi garantisi korunur, çoklu kapıda konumu rastgele değişir; tek kapı ve geçerli armağan bulunamaması için mevcut uygun fallback korunur. Olgunluk ve teklif olasılıkları değiştirilmez.

## Tur 3 — NPC
- K35 D: Elyra'nın mahallesi özel görev odası olacak. Yeni oda, mimari, erişim, karşılaşma ve rota entegrasyonu ayrı tasarım konusu; mevcut rastgele odaya geçici bağlama yapılmaz. Görev henüz çözüldü sayılmaz. İki formun erişimi hedeflenir; kesin yöntem açık.
- K42 B: romantizm öncesindeki kırgınlıklar anı olarak korunur, romantik ayrılık sayacı ayrı tutulur. Kalıcı ayrılık kuralı korunur. Eski kayıtlar için mümkünse kanıtlı geçmişten güvenli geçiş; bilinmeyen geçmişi uydurma veya mevcut ayrılık durumunu geri açma yok.
- K43 B: Ozan'ın görevi, herhangi bir odada çağırılmasına değil son boss odasında gerçekten bulunmasına ve koşunun geçerli sonla bitmesine bağlı. Bir odalık çağrı sistemi korunur; bütün koşuda yoldaş zorunluluğu yok.
- K43.2 B: ilk geçerli görev sonu/son dize kalıcıdır; daha sonraki sonlar bunu değiştirmez, diğer hikâye sonlarının görülme kaydı devam eder. Dize parçalarının önce/sonra toplanması ve eski kayıtlar doğrulanmalı. Ozan'ın savaşta düşmesi için ek bir sağ kalma şartı kararlaştırılmadı.

## Tur 4 — Oyuncu deneyimi
- K24 A: anında satın alma korunur; taslak build, geri alma veya toplu uygulama geliştirilmeyecek. M22'nin kaydetmeden önce geri alma kısmı bu son tercihle geçersiz. M22'nin çift tıklama ile perk açma isteği bağımsız olarak korunur; mevcut satın alma/doğrulama kurallarına bağlanır.
- K59 C: varsayılan manuel eğitim ilerlemesi, isteğe bağlı otomatik ilerleme. Metin yazılırken ilk bilinçli devam girdisi metni tamamlar, sonraki ayrı bilinçli girdi kapatır; basılı savaş girdisi yanlışlıkla atlamamalı. Otomatik modda okunabilir süre korunmalı; tekrar öğretim seçeneği kalmalı.
- K60 C: karşılaşıldı, gösterildi ve öğrenildi ayrı anlamlar. Öğrenme gerçek geçerli mekanik başarısına dayanır, yalnız düşman öldürme sayısına değil. Otomatik eğitim sınırları korunur; öğrenilmemiş veya sonradan karşılaşılan mekanikler için isteğe bağlı bağlamsal yardım mevcut eğitim/Pedia altyapısından erişilebilir. Mekanik bazındaki kesin başarı eşikleri henüz seçilmedi; güvenli öneri/testlerle raporlanacak.

## Tur 5 — Teknik
- K51 C: smoke testi Developer Mode test altyapısına dahil edilir ve normal yayın build'inden ayrılır. Komut satırı otomasyonu test build'lerinde UI açmadan çalışır. Mevcut sandbox, gerçek kayıt parmak izi ve çıkış kodu sözleşmesi korunur. Developer Mode'un tamamının uygulanması bu düzeltme paketinin önkoşulu değildir; test/yayın ayrımı mevcut altyapıyla yapılır.
- Teknik açıklar A: K04 hazırlıkta çalışan Mühürdar etkilerinin istem dışı ödüllerini incele ve düzelt; K09 ileri sürüm kaydının silinmesini de engelle; K10/K31/K40 son ganimet/altın/XP ve bitiş kayıt sırasını doğrula, kanıtlı hataları dar kapsamda düzelt. K32 eski istatistiklere göç yok; K41 kanıtsız anı onarımı yok; K55 yerel çözünürlük; K56 çakışmada ret korunur. Unity'nin ürettiği üç eksik .meta dosyası commit edilir.
- Unity doğrulaması B: kararların uygulanması ardından çözüm durumundaki sekiz açık Play Mode test grubu, yeni kararların regresyonları ve build/smoke ayrımı toplu doğrulanır. Harness, Unity ve manuel kabul ayrı raporlanır.

## Uygulama sınırı
K27/K38 dahil mevcut düzeltmeler korunur. Yeni mekanik, yeni geniş refactoring, keyfî denge değişikliği, yeni dalga veya merge talimatı yok. K35 ayrı tasarım/uygulama işi olarak açık kalır; özel odanın ayrıntıları henüz onaylanmadı. K20/K22 ve diğer ölçüm/içerik işleri bu karar paketiyle otomatik açılmaz. Uygulama sonrası çözüm durumunda her bulgunun gerçek durumu (kod, test, Unity, manuel kabul, bekleyen karar) ayrı güncellenir.

Yalnızca tasarım belgesi; bu commit oyun kodunu, assetleri, dengeyi ve yol haritasını değiştirmez.
