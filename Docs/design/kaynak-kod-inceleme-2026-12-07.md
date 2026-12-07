# TempoBlade — Kaynak kod incelemesi ve geliştirme ilkeleri (2026-12-07)

İncelenen kod: `feature/combat-v3` / `c3a6749cf6afde093126bd7dcc3d6be914894821`. İlk statik inceleme, tüm 582 C# dosyasının kapsamlı denetimi veya Unity oynanış testi değildir. Bulgular uygulama talimatı değildir. Manuel kullanıcı bulguları ayrı belgede: [manuel-oynanis-bulgulari-2026-12-07.md](manuel-oynanis-bulgulari-2026-12-07.md).

## Kullanıcının kesinleştirdiği ilkeler
- Şu anda yeni oyun mekanikleri eklenmeyecek; mevcut mekanikler törpülenecek, anlaşılır hale getirilecek, cilalanacak ve geliştirilecek. Öğrenme yükü zaten yüksek.
- Büyük sınıflar için sırf boyut/temizlik gerekçesiyle geniş çaplı refactoring yapılmayacak. Yaklaşık altı ay önce böyle bir girişimde oyun bozulmuştu. Gerekli düzeltmeler dar kapsamlı ve davranış koruyucu olmalı.
- Developer Mode kapsamlı senaryo testleri ve sistem kombinasyonları için geliştirilebilir; normal kayıt ve ilerleme ayrı tutulmalı.
- Bulgular ve seçenekler tartışılacak; henüz yeni dalga, iş sırası, kesin çözüm veya uygulama komutu yok.
- Önsezi kayıtları eğer oyuncu analizi için gerekliyse anlamlı özet saklanarak geçici birikim temizlenebilir. İncelemede ayrı sistemler olduğu görüldü; Savaş Okuyucu/NPC hafızası korunmalı. Önsezi'nin çalışma kayıtlarının yaşam döngüsü riski olarak kaydedildi.

## İlk inceleme bulguları
Bağlantılar incelenen commit'e sabitlenmiştir. **Kod bulgusu** gözlenen davranışın kaynakta mevcut olduğunu ifade eder; hata senaryosu Unity'de yeniden üretilmemiştir. **Risk** olası etkidir. **Fırsat** onay bekleyen iyileştirme önerisidir.

| ID | Tür | Bulgu ve olası çözüm |
|---|---|---|
| K01 | Kod bulgusu | Önsezi menzilli preDeflect işareti düşmana bağlı; iptal edilen atıştan sonra işaret bir sonraki atışı bloke edebilir veya yanlış atışa taşınabilir. Saldırı/tehdit kimliği ve iptal yaşam döngüsüne bağlanması önerilir. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/AstralSlice/OnseziSystem.Ranged.cs#L190-L222) |
| K02 | Risk | Yakın/menzilli Önsezi ödülleri sahip ve yaklaşık zaman üzerinden eşleşiyor; zincir ve mermi örtüşmelerinde yanlış ilişkilendirme mümkün. ThreatLedger kimliğini kullanmak değerlendirilmeli. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/AstralSlice/OnseziSystem.cs#L269-L394) |
| K03 | Risk | Kalıcı OnseziSystem içindeki seenAt/rewarded, shotSeenAt/shotAt/shotRewarded/preDeflect ve areaRewarded gibi koleksiyonlar uzun oturumlarda birikebilir. Görsel kayıtlar temizleniyor ancak geçmişin aynı yaşam döngüsünde temizlendiği görülmedi. PlayerStyleAnalyzer ayrı, koşu ve kalıcı profilleri zaten saklıyor; IliskiService ayrı hikâye/ilişki olaylarını tutuyor; bu geçici referansları save'e yazma gereği tespit edilmedi. Tehdit kapanınca/oda sonunda güvenli temizleme, gerekirse yalnız istatistik özetleme ve uzun oturum ölçümü. [Önsezi](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/AstralSlice/OnseziSystem.cs#L132-L202), [Savaş Okuyucu](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Analysis/PlayerStyleAnalyzer.cs#L108-L167) |
| K04 | Kod bulgusu | OnAttackStarted hazırlıkta yayınlanırken Önsezi Gedik/Merkez mekanik sonuçları ve bazı armağanlar hemen uygulanıyor; erken iptalde geri alma yok. Mekanik etkiyi taahhüt/temasa taşıma, görsel ön bildirimi ayrı tutma önerilir. [Alan](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/AstralSlice/OnseziSystem.Area.cs#L218-L254), [Saldırı](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Player/PlayerCombat.cs#L579-L629) |
| K05 | Tasarım riski | Önsezi ayarı yalnız görüntüyü değil pasif can yenilemesini ve Mühürdar teklif havuzunu değiştiriyor. Prototip ayarını normal oyun kurallarından ayırmak, görsel erişilebilirliği bağımsız tutmak tartışılmalı. |
| K06 | Kod bulgusu | SealBoonRun.SyncBehaviours bütün armağan davranışlarını yeniden yaratıyor; mevcut sayaçlar, bekleyen etkiler ve bazı cooldown'lar kaybolabilir. Yalnız değişen davranışı güncellemek; oda/koşu yaşam döngüsü açık olmalı. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Progression/SealBoons/SealBoonRun.cs#L88-L135) |
| K07 | Açık tasarım | Grant tekrar armağanda nadirlik artırabilir, normal teklif havuzu sahip olunanı dışlıyor. Derinleştirme mevcut. Bu kasıtlı olabilir; tekrar armağan alma isteniyor mu netleştirilmeden değişiklik yok. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Progression/SealBoons/SealBoonRun.cs#L261-L285) |
| K08 | Risk | Önsezi ve Mühürdar ek hasarları yer yer TakeDamage kullanırken mevcut TakeSecondaryDamage yolu farklı düşman tepkileri sağlar. Her etkinin açık hasar kökeni/tepki politikası ve ödül sınırları tanımlanmalı; her ek hasarı körlemesine ikincil yapmak yok. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Enemy/EnemyBase.cs#L316-L363) |
| K09 | Kod bulgusu | SaveMigrations daha yeni save sürümünü reddetmiyor; eski build yeni alanları düşürerek kaydedebilir. Desteklenmeyen ileri sürüme yazma koruması. [Kod](https://github.com/Baglare/TempoBlade/blob/c3a6749cf6afde093126bd7dcc3d6be914894821/Assets/_Project/Scripts/Managers/Save/SaveMigrations.cs) |
| K10 | Risk | RunResourceBankService.DepositAllToPersistent ara Save yapıyor; EndRun diğer sonuçları işleyip tekrar Save yapıyor. Kesintide kısmi ilerleme mümkün. Run bitişinin tek tutarlı işlemi olarak ele alınması önerilir. |
| K11 | Fırsat (beklemede) | Uzun koşular için oda sonunda askıya al/devam et; mevcut RunManager aktif koşu verisini bellekte tutuyor. Yeni özellik olduğundan mevcut cilalama önceliğinde uygulanmayacak. |
| K12 | Fırsat | Mevcut build sinerjilerini derinleştirme ve doğrulama; yeni ağaç/armağan/mekanik eklememek. |
| K13 | Fırsat | Boss faz süreleri, saldırı repertuvarı, iptaller, hasar kaynağı, gard/denge ve oyuncu hatası telemetrisi; mevcut boss denge tartışmasına veri sağlamak. |
| K14 | Fırsat | Mevcut CombatDirector/EncounterRoles üzerinden düşman kombinasyonlarının taktiksel uyumunu geliştirmek; yeni büyük sistem eklemek değil. |
| K15 | İzleme | PlayerCombat/EnemyBrain/SkillTreePanel gibi büyük dosyalarda yeni sorumluluk birikimini takip etmek. Kullanıcı kararı: geniş refactoring yok. |
| K16 | Fırsat | Developer Mode ve otomatik kombinasyon/istismar testleri: perk, form, silah, Vurgu/Nabız, Mühürdar, yoldaş, boss fazı. Tekil harness sonuçları bütün etkileşimlerin kanıtı değil. |

## Korunacak mimari
ActionResolver, ThreatLedger, CombatFact, DefenseBudget, PerkHooks, SaveSandbox, GamePause/HitStopManager, BossScript ve Asset Studio'nun mevcut sözleşmeleri. Yeni sistemler bu sözleşmelerle uyumlu olmalı. Büyük çaplı yeniden yazım önerilmiyor.

## Statü
Sadece inceleme ve karar kaydı. Kod, asset, denge ve yol haritası değişikliği yok. Çözüm önerileri kullanıcı onayı olmadan kesinleşmiş sayılmaz.
