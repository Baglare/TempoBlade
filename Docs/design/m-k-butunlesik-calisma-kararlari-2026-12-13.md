# TempoBlade — M/K bütünleşik çalışma kararları

**Tarih:** 2026-12-13 | **Dal:** `feature/combat-v3` | **Referans:** `2b1ce96b29e0a6832a2e297d8390511188eadfb6`
**Statü:** Kullanıcının beş turda seçtiği 22 çalışma/tasarım kararı. Bu belge kodlama, asset üretimi, denge uygulaması, test başarısı veya merge izni değildir.

## 1. Onaylanan kararlar

| ID | Seçim | Karar |
|---|---|---|
| S01 | A | Sorunlu düşman ve testlerde kök neden araştırılır; yalnız doğrulanan hatalar düzeltilir. |
| S02 | B | M05: önce boss davranışları doğrulanır/düzeltilir, sonra gerçek savaşlarla denge değerlendirilir. |
| S03 | B | M18/K20: stat, animasyon, hareket ve özgün kit birlikte değerlendirilir. |
| S04 | B | M19: rol bazlı hareket, savaş davranışı ve katkı geri bildirimi birlikte iyileştirilir. |
| S05 | A | M23/K30/K33: mevcut ekonomi ve koşu değerleri korunur; Developer Mode sonrası ölçülüp değerlendirilir. |
| S06 | A | M09: önce işlevsel test altyapısı, sonra nihai görsel arayüz. |
| S07 | A | K08.1: Örs Dönüşü sersemletmesi 0,4 sn olarak korunur ve oynanışta test edilir; dirençler korunur. |
| S08 | A | K08.2: oyuncuya ait dolaylı öldürmede uygun öldürme Tempo ödülü verilir; istismar ve mükerrer ödül engellenir. O04 mevcut raporda kapalıdır; karar uygulama gerektirir. |
| S09 | A | K34: yoldaş öldürmesinde uygun öldürme ödülleri tam verilir (altın, ganimet, uygun XP/Tempo); oyuncunun yapmadığı saldırı, savunma, Ölçü vb. için sahte eylem ödülü yok. |
| S10 | C | M22/K24: mevcut anında satın alma/çift tıklama korunur; isteğe bağlı ayrı planlama modunda taslak, onay öncesi geri alma ve toplu onay. Gerçek maliyet, ağaç puanı ve önkoşullar korunur. Planlama modu onay öncesi harcama yapmaz. |
| S11 | B | K20: Dikilitaş Boyun Eğmez, başarılı Clash zinciriyle saldırı sonrası toparlanma avantajı sağlar; bir ıskayı affetme yorumu yerine bu yön tercih edildi. Eşik ve süre açık. |
| S12 | A | K20: Fay Hattı, T2 ve üzerindeki her uygun ağır isabette artçı oluşturur; nihai denge sayıları açık. |
| S13 | B | K20: İkiz Kıymık İkiz Geçiş, konum değiştirme ve dokunulmazlık sağlar. S19 kapsamı geçerlidir; duvar sınırı korunur. |
| S14 | A | K20: Çöken Yıldız Sarsıntı, gard darbelerinde de tetiklenebilir. |
| S15 | A | K20: Annenin Kılıcı ve Babanın Boynuzu mevcut kit prototipleri korunur, Developer Mode sonrası oynanarak değerlendirilir. |
| S16 | C | M23: toplam geçen koşu süresi ve aktif oynanış süresi ayrı ölçülür. Pause, yükleme, menü ve sayaç sınırları uygulama öncesi açık tanımlanır. |
| S17 | B | K23: Developer Mode'da ilgili rastgelelik kaynakları kontrol edilir, eylemler kaydedilip tekrar oynatılır; normal oyunun rastgelelik davranışı korunur. Tam deterministik fizik garantisi yok. |
| S18 | A | K35: Elyra'nın mevcut görev odası konumu korunur, görsel üretim aşamasında iyileştirilir; gerçek görev akışı manuel doğrulanır. |
| S19 | A | S13: İkiz Geçiş dokunulmazlığı yalnızca konum değiştirme süresinde; hazırlık, saldırı ve toparlanmaya yayılmaz. Gerçek zaman sınırları uygulamada doğrulanır. |
| S20 | A | K11: koşuyu askıya alma/sürdürme özelliği ertelenmeye devam eder. |
| S21 | A | M09: normal savaş sırasında yalnızca salt okunur inceleme; mutasyonlu bağımsız test profiline geçiş güvenli noktalarda. Normal kayıt yalıtımı mutasyondan önce zorunlu. Güvenli nokta ve çıkış akışı uygulama öncesi belirlenir. |
| S22 | B | K48/K50: asgari kararlı 60 FPS (16,67 ms), optimizasyon hedefi 120 FPS (8,33 ms). Donanım, çözünürlük, kalite ve ölçüm senaryosu raporlanır; hedef henüz sağlanmış sayılmaz. |

## 2. M01–M23 izleme grupları

- **UI/kullanılabilirlik (10):** M01, M06, M10, M13, M14, M15, M16, M20, M21, M22. Çözüm yönü tasarlandı; runtime uygulaması ve kabul açık. M22 için S10 yeni karardır; eski şartnamedeki zorunlu yeni toplu onay/undo eklememe sınırı yalnız bu isteğe bağlı planlama modu için güncellenmiştir.
- **Görsel/işitsel üretim (7):** M02, M04, M07, M08, M11, M12, M17. Gerçek asset, klip, VFX/SFX ve lisans/kabul işleri açık; M12, M18/K49 ile eşgüdümlü.
- **Teknik/oynanış (5):** M03, M05, M18, M19, M23. Kök neden, ölçüm ve davranış kabulü açık.
- **Developer Mode (1):** M09. Altı önceki tasarım kararı ve beş UI konsepti korunur; S06, S17, S21 ve S22 yeni çalışma kararlarıdır.

## 3. Kanıt ve açık konular

K kapanış raporu geçmişte Omurga 2579/0, Overhaul 7056/0 ve 18 Unity Play Mode senaryosu başarılı bildirdi; insan gözüyle kabul yapılmadı. Bu belgede yeni test çalıştırılmadı. K01–K63 ve M01–M23 ayrı kalır; 86 kayıt, 86 hata değildir.

- M03 Tuzakçı takılması: kullanıcı gözlemi, kök neden açık.
- K13/K14/M05: Şövalye 30 sn/18 eylem/0 isabet; Heroine 30 sn/0 eylem (iki örnekte); İnsan rotası eliti değişken. Pasif oyuncu ölçümü, gerçek davranış ve test düzeneği ayrılmalı.
- M19: Elyra bıçak testi bir kez kaldı, sonraki iki geçiş kök nedeni kanıtlamadı. Fay Hattı kit testi kalışı ve Dikilitaş'ın bir isabetsiz saldırısı da yeniden üretim ister.
- K49/M12/M18: İğne ve İkiz Kıymık 3. adım yaklaşık 240 ms, 4. adım yaklaşık 50 ms erken görsel darbe; Babanın Boynuzu kılıç klibi kullanıyor. Mekanik saati sırf klibe uydurma.
- K20: 283 ilk parametre, kit/Yemin adları, Birbirini Arayan ek adımı, Doğum Pençesi form öncesi Yemin gücü ve ebeveyn prototipleri nihai denge kabulü değil. S11–S15/S19 yalnız belirtilen davranışları belirler.
- K12/K16: 92 kombinasyon sınırlı kapsam, bütün armağanların yapay yığını normal oynanış değil; perk/Ölçü/Nabız/yoldaş/boss/form eksik. Kanıtsız denge değişikliği yok.
- K30/K33: +8 ortanca, düello 0,07/koşu, Overdrive/T2 öldürme XP'si, Doğum Pençesi Ham Demir, bazı RNG kaynakları; ölçüm gözlemleri, kesin hata değil. S05/S16/S17 geçerli.
- K15 geniş refactoring yok; K22 eski kayıt göçü manuel kabul; K24 ve K59 önceki 0,35 sn kararları korunur. K60 başlangıç eşikleri ve Mühürlü sıfır eşiğinin anlamı doğrulanır. K48/K50 ölçüm, K52 ekran oranları/yayın kabulü, K53 ticari lisanslar (BGM, Parry, Mixamo, MPFB, kalan ikonlar) açık; lisanssız paketler geri gelmez.
- K04/K05/K08/K18/K20/K22/K24–K28/K34/K35/K42/K43/K43.2/K49/K52/K55–K57/K59/K60 ve diğer raporlanmış manuel kabuller kaynak raporlardaki ayrıntılarıyla takip edilir. Bu liste eski kabul kayıtlarını silmez.

## 4. Çalışma sırası ve yetki

Genel M/K sınıflandırması ve 22 karar tamamlandı; uygulama, kök neden doğrulaması ve manuel kabul tamamlanmadı.

Sıradaki adım: **Developer Mode işlevsel altyapısının salt okunur mevcut kod/gap analizi.** Önerilen üretim sırası: işlevsel Developer Mode, doğrulanmış teknik hataların çözümü (acil/doğrudan doğrulanabilir hatalar beklemek zorunda değil), ortak UI altyapısı, UI assetleri ve ekranlar, karakter/çevre/animasyon/VFX/SFX, bütünleşik dengeleme, polish/optimizasyon/yayın hazırlığı. Bu sıra uygulama paketlerinin kendiliğinden başlatılması değildir. Tek bütünleşik plan, ayrı doğrulanabilir paketler; yeni kodlama için açık kullanıcı yetkisi gerekir. Main'e merge yok.

Developer Mode: F12 benzeri erişim, normal kaydın geçici kopyası veya bağımsız profil, gerçek odalar, geçici runtime override ve isteğe bağlı dışa aktarma, panel + ayrı Asset Lab, restart/seed/eylem kaydı/replay. S21 güvenli geçiş, release kilidi ve gerçek kayıt/asset izolasyonu zorunlu. Mevcut EditorTestFlow, SaveSandbox, Asset Studio, telemetri ve test altyapısı incelenir; görsel konseptler çalışma kanıtı değildir.

## 5. Kaynaklar

- [M01–M23 manuel bulgular](manuel-oynanis-bulgulari-2026-12-07.md)
- [K nihai durum](kaynak-kod-inceleme-nihai-durum-2026-12-09.md)
- [K çözüm durumu ve manuel kabuller](kaynak-kod-inceleme-cozum-durumu-2026-12-08.md)
- [K son kararlar](kaynak-kod-inceleme-son-kararlar-2026-12-09.md)
- [Developer Mode altı onaylı tercih](developer-mode-tasarim-kararlari-2026-12-07.md)
- [Faz 1–3 bütünleşik UI şartnamesi](ui-faz-1-3-butunlesik-sartname-2026-12-12.md)

Bu belge önceki kaynaklarda yalnız S01–S22 ile açıkça değişen kararlar için önceliklidir. Diğer mekanik ve tasarım kararları korunur. Görsel arşiv bu commit kapsamında değildir.
