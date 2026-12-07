# TempoBlade — Genel değerlendirme (2026-12-07)

Dayanak: feature/combat-v3 / e351a765635241f929f6039549e1ecc6f6657d28; [manuel bulgular](manuel-oynanis-bulgulari-2026-12-07.md) ve kaynak kod incelemeleri [I](kaynak-kod-inceleme-2026-12-07.md), [II](kaynak-kod-inceleme-2-2026-12-07.md), [III](kaynak-kod-inceleme-3-2026-12-07.md), [IV](kaynak-kod-inceleme-4-2026-12-07.md), [V](kaynak-kod-inceleme-5-2026-12-07.md), [VI](kaynak-kod-inceleme-6-2026-12-07.md).

Bu belge sentez ve tartışma notudur. 23 manuel + 63 teknik kayıt = 86 kayıt; hepsi hata değil ve bazılarının kökü ortak. Yeni test, tam kaynak denetimi, gerçek Unity oynanışı, performans ölçümü veya ticari tahmin değildir. Yerel çalışma ağacı doğrulanmadı. Yol haritası, kod, asset, sayısal denge ve uygulama sırası değişmez.

## Genel kanaat
- Bütünleşik alfa olarak değerlendirilebilir; cilalanmış beta/yayın adayı değil. Bu resmi sürüm etiketi değil, danışman kanaati.
- En güçlü ayırt edici fikir: savaş ritmi, gerçek zamanlı yönlü Parry/Clash, Tempo, Ölçü/Vurgu, iki form ve oyuncu alışkanlıklarına uyarlanan Ayna Boss'un birlikte çalışması. Ritim oyunu gibi zorunlu müzikal vuruş zamanlaması vaat edilmemeli.
- Savaşın derinliği güçlü, öğrenilebilirlik zayıf. Normal savaş zorluğu kullanıcıya göre makul, ikinci boss'a yaklaşık 10 dk ve yarım saatte bir XP ağacı 10–11 kullanıcı gözlemleri; genel denge hükmü değil. Şimdilik XP veya genel zorluk değiştirilmez.
- Build çeşitliliği tasarımda güçlü, uygulamada silah kitlerinin paylaşılması (K20), temel stat/erişim benzerliği (M18), iptal/ödül sözleşmeleri (K04/K17/K19/K08) ve bilgi eksikliği nedeniyle henüz kanıtlanmadı. 174 perk çokluğu kalite ölçütü değildir.
- Astral Fracture belirgin sanat kimliği hedefliyor; mevcut kaliteyi kullanıcının olumlu izlenimi ve eksik animasyon/efekt/ses bulguları birlikte temsil eder. Gerçek güncel ekran/video bu sentezde görülmedi. Silüet, temas, tehdidi okuma ve ses kimliği, efekt miktarından önemli.
- Hikâye ve ilişkilerin avantajı koşular arasında anlatısal devamlılık ve farklı karakter sesleri; erişilemeyen görevler ve seçim tutarsızlıkları (K35–K43) mevcut içeriğin değerini düşürüyor. Yeni NPC/hikâye sistemi gerekmez.
- Tekrar oynanabilirlik için farklı silah/form/uzmanlaşma/armağan kararlarının gerçekten farklı savaşlar doğurması, mevcut oda varyasyonu ve boss çeşitliliğinin çalışması gerekli. Sabit ana rota tek başına kusur değil. İçerik ömrü, gerçek koşu süresi ve ileri seviye ekonomi henüz ölçülmedi.

## Karşılaştırma referansları
- Hades/Hades II: koşu armağanları, karakter temelli anlatı, sürekli gelişim. Öğrenme: kararları anlaşılır sunma, döngü içi anlatı. https://store.steampowered.com/app/1145360/Hades/ ve https://store.steampowered.com/app/1145350/Hades_II/
- Curse of the Dead Gods: karanlık izometrik aksiyon ve disiplinli savaş. Öğrenme: tehdit okunabilirliği, zamanlama, savunma tatmini. https://store.steampowered.com/app/1123770/Curse_of_the_Dead_Gods/
- Dead Cells: türler arası farklı silah davranışları ve rota tercihleri. Öğrenme: silahın oynanış kararlarını değiştirmesi, sadece stat değişimi değil. https://motiontwin.com/presskit/
- Sifu: doğrudan roguelite rakibi değil; savaş ustalığı, animasyon ve tepki referansı. https://store.steampowered.com/app/2138710/Sifu/
Bunlar kalite eşitliği veya rakiplerden üstünlük iddiası değil; tasarım karşılaştırması. Satış/adet/gelir tahmini yok.

## Tartışma çerçevesi (uygulama emri değil)
1. Oyuncu savaşın temel dilini okuyabiliyor mu? Tempo/can, tutorial, Ölçü/Nabız, ortak koşu paneli, perk/ölüm ekranı. M01/M10/M15/M16/M21, K57/K59/K60.
2. Silahlar ve formlar ayrı oynanış kimliği yaratıyor mu? M18, K20; mevcut yetenekleri tamamla, yeni mekanik yok.
3. Güvenilir mekanik sözleşmeler: iptal/taahhüt, ikincil hasar, ödül, kayıt, görev erişilebilirliği. Ortak kökleri grupla; geniş refactoring yok.
4. Developer Mode yalıtımı ve doğru test başarısı (K44/K45/K51); normal profil ve test verileri ayrı. Mevcut test/telemetri altyapısını kullan.
5. Görsel/işitsel savaş hissi ve sahne okunabilirliği: animasyon, model, temas, SFX, glitch, boss/yoldaş/tehlike. Mevcut üretim hattı kullanılır.
6. Koşu süreleri, tekrar oynanabilirlik, ekonomi ve performans yalnız gerçek örneklerle değerlendirilir. Önce ölç, sonra değişiklik düşün.
Bunlar önem alanlarıdır, kesin iş sırası veya yeni dalga değil. K53 kullanıcı kararı uyarınca aktif iş değil, yayın öncesi not; lisans sorunu tespit edilmiş değil. Kullanıcının mevcut mekanikleri cilalama ve büyük refactoring yapmama kararı geçerlidir.

## Oyuncu doğrulaması
Yeni oyuncu: öğretici yardımıyla temel savaş, can/Tempo, bir Ölçü/Vurgu ve armağan seçimini dış açıklama olmadan anlayabilmeli. Tekrar oynayan: farklı silah/form/build tercihinin hissedilir etkisi ve adil boss davranışı. Deneyimli: Ayna'nın uyarlanmasını fark edebilmeli, sistem kombinasyonları tutarlı olmalı. Bunlar önerilen nitel kriterler; hedef süre/başarı yüzdesi henüz onaylanmadı.

## Ticari konumlandırma
Öneri: savaş ritmini kendi eylemleriyle oluşturan ve düşmanların alışkanlıklarına yanıt verdiği karanlık fantastik aksiyon roguelite. Tanıtımda önce gerçek savaş, form farkı ve Ayna uyarlanması gösterilmeli; perk sayısı veya jargon satış vaadi olmamalı. Görsel olarak güçlü bir dikey kesit ve bağımsız kullanıcı testleri yapılmadan ticari başarı veya yayın tarihi öngörülmez.
