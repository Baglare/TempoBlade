# TempoBlade — M/K bütünleşik teknik iyileştirme ve doğrulama raporu

Tarih: 2026-12-14. Dal: `feature/combat-v3`, başlangıç `6aa68b37` (main'e birleştirilmedi). Dayanak: [M/K çalışma kararları S01–S22](m-k-butunlesik-calisma-kararlari-2026-12-13.md), [Developer Mode teslim raporu](developer-mode-teslim-raporu-2026-12-14.md), [nihai inceleme durumu](kaynak-kod-inceleme-nihai-durum-2026-12-09.md), [çözüm durumu](kaynak-kod-inceleme-cozum-durumu-2026-12-08.md), [manuel bulgular](manuel-oynanis-bulgulari-2026-12-07.md), [UI şartnamesi](ui-faz-1-3-butunlesik-sartname-2026-12-12.md).

**Okuma kuralı.** "Play doğrulandı" izole Unity kopyasında (ayrı masaüstü, gerçek kayıt yalıtılmış) otomatik Play Mode senaryosu demektir; insan gözüyle kabul değildir. Senaryonun geçmesi sorunun çözüldüğü anlamına gelmez: her satırda neyin ölçüldüğü ve neyin ölçülmediği yazılıdır. Hiçbir denge sayısı (boss canı/hasarı, ekonomi oranları, kit parametreleri) ölçümsüz değiştirilmedi. Yeni açılan her sayı "ilk değer"dir.

## 1. Özet

- **Düzeltilen gerçek hatalar (kök nedeni kanıtlı):** Tuzakçı kendi tuzağının yanında takılma (M03), Şövalye isabet vermeme (K13), Heroine saldırıya başlamama (K13), Demon King faz 2 engele girme/titreme ve Bekçi donmuş alanının yarık içinde kalması (M05), ağır silahlarda kombonun hiç ilerlememesi (M18), bildirilen darbe anının mekanik temastan 60–70 ms sapması (K49), Elyra'nın menzil dışına bıçak atması ve Lilith bitirişinin gard/zırh yüzünden öldürmemesi (M19), Lilith birlikte bitirişinin çift ödül vermesi (S09), tekrar oynatmanın başlangıçta sapması (K23; kalan sapma fizik/AI kaynaklı), senaryolardan sonra düşmanları silen sonda sızıntısı, Developer Mode'un test build'inde silah/kukla eksikliği, senaryolar arası durum sızıntısı ve Asset Lab avatar hatası (M09).
- **Uygulanan kararlar:** S07, S08, S09, S11, S12, S13, S14, S15, S16, S17, S18, S19, S20, S21 (ayrıntı bölüm 3). S05 gereği ekonomi değişmedi, yalnız ölçüldü.
- **Kapsam dışı bırakılan:** 70 UI konsepti, M22/S10 planlama modu, nihai model/animasyon/VFX/SFX, 120 FPS optimizasyonu (yalnız gerileme kontrolü), K11 (S20), K15 geniş refactoring.
- **En önemli açık kararlar:** bölüm 8.

## 2. K ve M durum tablosu

Dayanaklar: nihai K durumu (2026-12-09), çözüm durumu (2026-12-08), manuel bulgular (2026-12-07), M/K çalışma kararları S01–S22 (2026-12-13, yeni karar önceliklidir), Developer Mode teslim raporu (2026-12-14) ve bu oturumun sonuçları. **Hiçbir kayıt kullanıcı tarafından insan gözüyle kabul edilmiş değildir.** "Play doğrulandı" izole Unity Play Mode otomasyonu demektir. "Kodda çözüldü, manuel kabul bekliyor" önceki turlarda kodlanmış, bu oturumda değiştirilmemiş kayıtlardır; kaynakta "manuel gerekmez" yazanlar da kullanıcı onayı almış sayılmaz. Kalan sütunundaki "(kaynak)" ibaresi kaynak belgenin kendi notudur.

### K01–K63 (alt kayıtlar K08.1, K08.2, K43.2 dahil)

| Kayıt | Kısa konu | Güncel durum | Bu oturumda | Kalan (manuel kabul / karar / asset) |
|---|---|---|---|---|
| K01 | Önceden saptırma işareti atışa bağlı | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K02 | Okuma, tehdit ve mermi kimliği eşleşmesi | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K03 | Önsezi geçmişi budanır | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K04 | Hazırlıkta değil taahhütte uygulanan etkiler | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek tuş zamanlamasıyla iptal elle denenmedi |
| K05 | Önsezi ayarı yalnız görüntü tercihi | Kodda çözüldü, manuel kabul bekliyor | — | Hayalet kapalıyken ödülün hissi |
| K06 | Değişmeyen armağan davranışı yeniden yaratılmaz | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K07 | Tekrar verilen armağan yükselmez | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K08 | Ek hasar sınıflandırması, Örs duvarı, dolaylı öldürme ödülü | Bu oturumda düzeltildi (Play doğrulandı) | Dolaylı öldürme O04 öldürme Tempo'su (S08), aynı kök bir kez; Play geçti | Kıvılcım/Ağırlaşma/Kütle hissi manuel kabul bekliyor |
| K08.1 | Örs Dönüşü duvar sersemletmesi 0,4 sn | Kodda çözüldü, manuel kabul bekliyor | S07: 0,4 sn korundu. T3'te düşman çarpanıyla 0,54 sn: tasarım sorusu | Süre ve his manuel kabulü; T3 0,54 sn kararı |
| K08.2 | Oyuncuya ait dolaylı öldürme ödülü | Bu oturumda düzeltildi (Play doğrulandı) | S08: Tempo ödülü eklendi, mükerrer yok; Play geçti | Armağan/dalga/Nabız ölümü hissi manuel kabul |
| K09 | İleri sürüm kaydı korunur | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K10 | Koşu sonunda tek kayıt | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K11 | Koşuyu askıya alma ve devam | Ertelendi | S20: erteleme sürüyor | Yeni özellik; kullanıcı kararı olmadan başlanmaz |
| K12 | Sistemler arası etkileşim matrisi | Bu oturumda düzeltildi (yalnız kod/harness) | Harness'e sahiplik/ödül satırları (silah, yansıyan mermi, kit, armağan, yoldaş, boss) | Perk/Ölçü/Nabız/form tam Play kapsamı yok; denge kararı sizde |
| K13 | Boss faz, saldırı ve baskı ölçümü | Bu oturumda düzeltildi (Play doğrulandı) | Şövalye (mermi/çeşme, atış hattı) ve Heroine (Fountain engeli) kök nedenleri düzeltildi. Play (dokunulmaz olmayan oyuncu): Şövalye 30 sn'de 10 isabet, faz 2'de 5; Heroine 28 hazırlık, 18 isabet | Faz 2 küçülen çemberde pasif oyuncuya hat yok: tasarım sorusu; Şövalye yer çarpmasını erişim dışında taahhüt ediyor (ort. 8,46 / 7,38); insan oynanışı ölçülmedi |
| K14 | Düşman rolü, konum ve karşılaşma ölçümü | Tasarım/karar bekliyor | İnsan rotası eliti eylemsizliği oyun hatası değil, angajman kuralı | Mühürlü odada dalga doğunca bütün oda saldırsın mı: karar |
| K15 | Büyük sınıfların sorumluluk envanteri | Ertelendi | Geniş refactoring yapılmadı | Envanter çıkarıldı; refactoring kararı sizde |
| K16 | Riskli kombinasyon ve istismar taraması | Bu oturumda düzeltildi (yalnız kod/harness) | Harness'e sahiplik/ödül satırları eklendi | Zincir kanıtı yok; yüksek oran denge kararı; perk/Ölçü/Nabız eksik |
| K17 | İnsan çakışması taahhütte uygulanır | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K18 | Nabız yönü oda geçişinde korunur | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek koşuda manuel kabul |
| K19 | İptal edilen vurguda Bestekâr hakları geri alınır | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K20 | Bütün silahlar için kit | Bu oturumda düzeltildi (Play doğrulandı) | S11 Dikilitaş (Clash zinciri toparlanma ×0,8), S12 Fay Hattı, S13/S19 İkiz Geçiş 0,12 sn, S14 Sarsıntı gardda; S15 prototip korundu; Play geçti | Bütün sayı/adlar ilk değer, denge kabulü yok; Fay Hattı eski kalışı yakalanamadı; his kabulü |
| K21 | Analiz sıfırlama kalıcı | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K22 | Kalıcı silah kimliği ve kayıt göçü | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek eski kayıtla açılış (önce yedek); manuel kabul |
| K23 | Tohumla yeniden oynatma | Bu oturumda kısmen düzeltildi (Play) | Başlangıç sapmasının üç kök nedeni düzeltildi (aygıt kapatma sırası, sızan tıklama, dalga doğmadan başlama). Play: başlangıç durumu aynı, ilk 3 olgu eşleşiyor | Sonraki sapma fizik/AI kaynaklı (S17 garanti yok); düşman doğma konumu tohuma bağlı değil |
| K24 | Skill Tree çift tıkla satın alma | Kodda çözüldü, manuel kabul bekliyor | 0,35 sn korundu (kod okuması) | Hız ve yanlışlıkla satın alma manuel kabul; S10 planlama modu ayrı (M22) |
| K25 | Koşuya özgü karşılaşma tohumu | Kodda çözüldü, manuel kabul bekliyor | — | İki koşuda farklı oda kurulumu manuel kabul |
| K26 | Ödül oda temizlenince | Kodda çözüldü, manuel kabul bekliyor | — | Altın kapısı tutarı alınanla aynı mı manuel kabul |
| K27 | İkiz mühür etiketi | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K28 | Mühür kapısının yeri rastgele | Kodda çözüldü, manuel kabul bekliyor | — | Kapı yer değiştirmesi manuel kabul |
| K29 | Uyandırma taş sayısı | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K30 | Ekonomi erişim eğrisi | Ölçüldü, karar bekliyor | Simülasyon + Play: düello 0,07 (sim) / 0,09 (Play plan) koşu başı, yalnız Room_07; +8 ortanca 5. koşu (sim) | İnsan oynanışı ölçülmedi; oran değişikliği kararı (S05) |
| K31 | Ölüm sırası: önce ödül, sonra oda | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K32 | "Ulaşılan oda" bir fazla yazılmaz | Kodda çözüldü, manuel kabul bekliyor | — | Eski kayıtlara göç yok (karar) |
| K33 | Malzeme, XP ve fırsat ölçümü | Ölçüldü, karar bekliyor | Yalnız ölçüm; Doğum Pençesi Ham Demir, Overdrive XP yalnız T2+ | Beş ekonomi gözlemi için karar; insan oynanışı ölçülmedi |
| K34 | Öldürmenin sahibi | Bu oturumda düzeltildi (Play doğrulandı) | S09: yoldaş öldürmesi altın, ganimet, XP, Tempo bir kez; sahte eylem XP'si yok; Play geçti | Yoldaşın tam öldürme ödülü fazla mı: manuel kabul |
| K35 | Elyra'nın mahallesi görev odası | Bu oturumda düzeltildi (Play doğrulandı) | Görev iki formda ve tekrarda doğru (Play); oda konumu korundu (S18) | Nihai sanat/oda iyileştirmesi; gerçek görev akışı manuel doğrulama |
| K36 | Esc ile kapanan sahne görülmüş sayılır | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K37 | Seçilemeyen romantik seçenek gizli | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K38 | Ebe yorgunluk penceresi 10 gün | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K39 | Ozan kırgınlığı koruma anında affedilir | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K40 | Birlikte öldürme kararı olgudan sonra | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K41 | Kademe kapısı anısı budanmaz | Kodda çözüldü, manuel kabul bekliyor | — | Eski kayıt onarımı yok (karar) |
| K42 | Romantik ayrılık sayacı ayrı | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek koşuda ilişki akışı manuel kabul |
| K43 | Ozan son boss odasında; ilk geçerli son kalıcı | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek koşuda Ozan görevi manuel kabul |
| K43.2 | İlk geçerli son kalır; beşinci dize sırası | Kodda çözüldü, manuel kabul bekliyor | — | Beş dizeden önce görev sonu kaydında konuşma metni manuel kabul |
| K44 | Smoke testi kayıt sandbox'ında | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K45 | Smoke başarı koşulu adım adım | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K46 | Uyarı halkaları tek malzeme | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K47 | AstralLook ölü kayıtları atar | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K48 | Kalabalık sahnede CPU, animasyon, kemik takibi | Ölçüldü, karar bekliyor | — | Tek makine ölçümü; S22: 60 FPS asgari, 120 hedef henüz sağlanmadı; optimizasyon yok |
| K49 | Mekanik – görsel temas sapması | Bu oturumda düzeltildi (Play doğrulandı) | Darbe anı ilk temasa alındı: bildirilen−gerçek ort. 8 ms (n=63); İğne/İkiz 4. adım Δ 68/67 → −2/−5 ms. Build ile editör farkının nedeni bulundu: build AstralHeroSet, editör HeroSet klip setini oynatıyor; kayıtta etiketli | Build klip setinde 3. adım görsel 178 / mekanik 396 ms (klip kısa, asset); Babanın Boynuzu kendi klibi yok; his manuel kabul |
| K50 | Soğuk açılış, oda geçişi, RAM / VRAM | Ölçüldü, karar bekliyor | — | Tek makine ölçümü; süreç VRAM'i ölçülemedi; S22 hedefleri sağlanmış sayılmaz |
| K51 | Smoke yalnız test build'inde | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K52 | Yayın adayı denetimi | Kodda çözüldü, manuel kabul bekliyor | — | 21:9/16:10/5:4 yerleşim, pencere geçişi, sürüm numarası kararı (M13 ile) |
| K53 | Varlık kaynağı ve lisans envanteri | Asset işi | — | BGM, Parry sesi, Mixamo, MPFB, ödül ikonları lisansı doğrulanmadı; kilit simgesi boş |
| K54 | "Sıfırla" yalnız açık sekme | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K55 | Sıfırlamada açık varsayılanlar | Kodda çözüldü, manuel kabul bekliyor | — | Gerçek pencere kipi/çözünürlük değişimi manuel kabul |
| K56 | Çakışan tuş ataması reddedilir | Kodda çözüldü, manuel kabul bekliyor | — | Etkileşimli yeniden atama manuel kabul |
| K57 | Ters Nabız'da doğru jeton | Kodda çözüldü, manuel kabul bekliyor | — | Parlamanın doğru yuvada görünmesi manuel kabul |
| K58 | Savaşın Yankıları anlık görüntüden okur | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K59 | Bilgi anında elle ilerleme | Kodda çözüldü, manuel kabul bekliyor | 0,35 sn korundu (kod okuması) | Elle ilerleme hissi, yanlışlıkla atlama manuel kabul |
| K60 | Karşılaşıldı / gösterildi / öğrenildi | Kodda çözüldü, manuel kabul bekliyor | Eşikler korundu (kod okuması) | Eşikler ilk değer; Pedia satırı okunabilirliği manuel kabul |
| K61 | sealSeen sınırda temizlenir | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K62 | Son hasar bağlamı sınırda temizlenir | Kodda çözüldü, manuel kabul bekliyor | — | Manuel gerekmez (kaynak) |
| K63 | Alıştırma yalnız kendi yankısını sayar | Kodda çözüldü, manuel kabul bekliyor | — | Hub'da gerçek Parry ile bir deneme önerilir |

K özeti:
- Kodda çözüldü, manuel kabul bekliyor: 48
- Bu oturumda düzeltildi (Play doğrulandı): 7
- Bu oturumda kısmen düzeltildi (Play): 1
- Bu oturumda düzeltildi (yalnız kod/harness): 2
- Ölçüldü, karar bekliyor: 4
- Açık (yeniden üretilemedi): 0
- Tasarım/karar bekliyor: 1
- Ertelendi: 2
- Asset işi: 1
- Kapsam dışı (UI işi): 0
- Toplam: 66

### M01–M23

| Kayıt | Kısa konu | Güncel durum | Bu oturumda | Kalan (manuel kabul / karar / asset) |
|---|---|---|---|---|
| M01 | Tutorial yeterince açıklamıyor | Kapsam dışı (UI işi) | — | Çözüm yönü var; runtime uygulaması ve kabul açık |
| M02 | Tuzak düz kare görünüyor | Asset işi | — | Tuzak modeli/VFX asset'i ve gerçek alanla uyumlu sınır |
| M03 | Tuzakçı tuzak üzerinde takılıyor | Bu oturumda düzeltildi (Play doğrulandı) | 4 kök neden düzeltildi (tuzak içinden ışın, yarık görüşü, yarık süzgeci, ilerleme tabanlı takılma algısı). Play: Room_01 tohum 303/304/305, 75/75/149 canlı örnek, takılma 0 (305'te iki doğal ikinci dalga Tuzakçısı) | Doğal Tuzakçılı uzun koşu ve insan gözlemi açık |
| M04 | Moblar arası bağ düz dikdörtgen | Asset işi | — | Düşman kimliği doğrulaması ve tematik bağ VFX'i |
| M05 | Mini boss/boss çok kolay | Bu oturumda düzeltildi (Play doğrulandı) | Demon King faz 2 engel girmesi/titreme ve Bekçi alanı yarık içinde düzeltildi; Örs, Yankı'da hata yok; denge değişmedi | Gerçek savaşlarla denge değerlendirmesi (S02) açık |
| M06 | Boss can barı | Kapsam dışı (UI işi) | — | Taslaklar ve runtime uygulaması açık |
| M07 | İlk mini boss görselleri kötü | Asset işi | — | Gövde, çekiç, klip, efekt asset'leri |
| M08 | Parry dışındaki sesler kötü | Asset işi | — | SFX envanteri, üretim ve lisans |
| M09 | Developer Mode | Bu oturumda düzeltildi (Play ve build doğrulandı) | Test build'inde 16 silah + gerçek kukla, İkiz Kıymık build'de ölçüldü; senaryo yalıtımı, durmuş senaryo bildirimi, bağımsız Elyra senaryosu, Asset Lab avatarı; senaryolar arası düşman silen sızıntı düzeltildi | Nihai görsel arayüz (S06); build'de Esc/an akışı denenmedi; manuel kabul |
| M10 | Tempo barında can anlaşılmıyor | Kapsam dışı (UI işi) | — | Çözüm seçenekleri ve runtime uygulaması açık |
| M11 | Glitch efektleri zayıf | Asset işi | — | Gerçek glitch VFX seti |
| M12 | Animasyon çalışmaları | Asset işi | K49 ölçümü: İğne/İkiz 3. adım klibi, Babanın Boynuzu klibi eksik | Eksik klip listesi ve üretim; M18/K49 ile eşgüdüm |
| M13 | Settings işlevleri ve düzen | Kapsam dışı (UI işi) | — | UI → etki → kayıt incelemesi; K52 manuel kabulü açık |
| M14 | Ana menü yetersiz | Kapsam dışı (UI işi) | — | Konsept, çizim ve yerleşim kullanıcı onayı |
| M15 | Ölçü/Vurgu kombo durumu anlaşılmıyor | Kapsam dışı (UI işi) | — | Kalıp/ilerleme HUD'ı tasarım ve uygulama |
| M16 | İnsan/İblis kalp işlevi açıklayıcı değil | Kapsam dışı (UI işi) | — | Nabız HUD taslakları ve uygulama |
| M17 | Ölçü kombolarına özel efekt | Asset işi | — | Kombo savuruş izi VFX'i; renk/yoğunluk kararı |
| M18 | Silah kimlikleri birbirine yakın | Bu oturumda düzeltildi (Play doğrulandı) | Ağır silahlarda kombo penceresi sonraki saldırıdan önce kapanıyordu; düzeltildi, 16 silahın hepsi sarıyor (Play) | Mızrak mekanik olarak kısa/yavaş değil; Kıymık=Birbirini Arayan arketip kararı; klip/silüet asset'leri |
| M19 | Yoldaşlar mekanik, işlevsiz görünüyor | Bu oturumda düzeltildi (Play doğrulandı) | Rol konumu, Elyra menzil dışı atış, Lilith bitirişi, çift ödül düzeltildi (Play) | Görünüm/model/animasyon asset'leri; geri bildirim ve manuel kabul; eski Elyra kalışı kök nedeni kanıtsız |
| M20 | Ebe'nin Defteri adı | Kapsam dışı (UI işi) | — | "Ebe'nin Defteri — TempoPedia" adlandırma uygulaması |
| M21 | Skill Tree çok yazı, karmaşık | Kapsam dışı (UI işi) | — | Kısa açıklama, tipografi, ikon; ölüm sonrası özet |
| M22 | Perk çift tık ve geri alma | Kapsam dışı (UI işi) | — | S10: isteğe bağlı planlama modu (taslak, geri alma, toplu onay) uygulanmadı |
| M23 | Koşu süresi kısa olabilir | Ölçüldü, karar bekliyor | Otomasyon (-tbMKEkonomi 95/95): 11 oda toplam ≈76–78 sn, aktif ≈76–77 sn (anında ölüm tabanı); simülasyon formülü ayrı | İnsan oynanışı ölçülmedi; toplam/aktif ayrımı (S16) hazır; karar |

M özeti:
- Kodda çözüldü, manuel kabul bekliyor: 0
- Bu oturumda düzeltildi (Play doğrulandı): 5
- Bu oturumda düzeltildi (yalnız kod/harness): 0
- Ölçüldü, karar bekliyor: 1
- Açık (yeniden üretilemedi): 0
- Tasarım/karar bekliyor: 0
- Ertelendi: 0
- Asset işi: 7
- Kapsam dışı (UI işi): 10
- Toplam: 23

## 3. Kök nedenler, düzeltmeler ve uygulanan kararlar

### 3.1 Düşmanlar ve bosslar (M03, M05, K13, K14)

| Konu | Kök neden (kanıt) | Düzeltme | Dosyalar |
|---|---|---|---|
| M03 Tuzakçı takılması | (1) Tuzakçı kendi tuzak tetikleyicisinin içindeyken tek ışın ilk isabette tuzağı görüyor, duvar arkası/yarık üstü adayı "açık" sayıyordu. (2) Görüş kontrolü yarıkları yok sayıyordu. (3) Yarık bandı süzgeci yoktu. (4) Takılma algısı kare hareketine bakıyordu, hedefe ilerlemeye değil: yerinde titreyen Tuzakçı "hareket ediyor" sayılıyordu. | Gövde yolu için katı engel ışını (`HasClearBodyPath`), yarık temkin bandı, ilerleme tabanlı bekçi (`GoalProgressWatch`), tohumlu yedek aday, 0,5 sn yeniden seçme sınırı. | `EnemyTrapper.cs`, yeni `Enemy/Brain/EnemyRouteRules.cs`, `EnemyLineOfSightUtility.cs` |
| K13 Şövalye isabet vermiyor | Yelpaze mermisi odadaki çeşmeye çarpıyor; `ForcedNextMove` görüş kuralını atlıyor; yer çarpması erişimi 5,5, oyuncunun durduğu mesafe 6–7,8. Ek olarak Developer Mode sondası mermi isabetlerini saymıyordu (eski "0 isabet" kısmen ölçüm hatasıydı). | Mermi yalnız açık atış hattından; yoksa çember içinde hattı olan en yakın noktaya yürür, hat bulunamazsa yelpazeyi atlar. Sonda artık oyuncuya hasar olgusunu (mermiler dahil) sayar. | `KnightScript.cs`, `EnemyBoss.Script.cs`, `BossProjectile.cs`, `DevInvestigations.cs` |
| K13 Heroine saldırmıyor | `boss_saray_avlusu` odasında `Fountain_Frozen` engeli doğma noktası ile oyuncu arasında; yerel yönlendirme engelde takılıyor, en uzun hamle 7,1 erişimle hiç başlamıyor. | `EnemyBoss.ApproachGoal` engelde dolaşma (`DetourRules`). | `EnemyBoss.cs`, `EnemyRouteRules.cs` |
| K14 İnsan rotası eliti eylemsiz | Hata değil: angajman yalnız mesafeyle başlıyor; pasif oyuncuya uzak elit beklemede kalıyor, ikinci dalga ilk dalga temizlenmeden gelmiyor. | Kod değişmedi. | — |
| M05 Demon King faz 2 | Yan adım engellere giriyor ve tohumsuz rastgele titriyordu. | Tohumlu, açık tarafa yan adım; engelde durur. | `DemonKingScript.cs` |
| M05 İlk Büyük Boss (Bekçi) | Donmuş alanın merkezi yarık engeli içinde; boss yarık arkasında takılıyor. | Sağlam zemin seçimi, tohumlu donmuş alan boşlukları, dolaşma. | `SecondKeeperScript.cs`, `EnemyBoss.cs` |
| M05 Örs mini boss, Yankı | Hata bulunmadı. | — | — |

Boss canı ve hasarı değiştirilmedi (S02). Denge değerlendirmesi gerçek savaşlarla yapılacak.

### 3.2 Silahlar ve savaş (M18, K20, K49)

| Konu | Kök neden | Düzeltme |
|---|---|---|
| M18 Ağır silahlarda kombo ilerlemiyor (Savaş Çekici: Çöken Yıldız, Babanın Boynuzu; Büyük Kılıç: Dikilitaş) | Kombo penceresi, sonraki saldırı yasal hale gelmeden kapanıyordu. 3. adıma hiç geçilemiyordu. | Pencere en az "sonraki saldırının yasal olduğu an + 0,18 sn tampon" kadar açık kalır (`WeaponContactTiming.ComboWindow`, `PlayerCombat`). |
| K49 Bildirilen darbe anı ile mekanik temas | Bildirilen an "savuruşun yarısı"ydı; gerçek ilk temas yayın başında. İğne/İkiz 4. adımda fark 68–69 ms. | Bildirilen an ilk mekanik temas (`WeaponContactTiming.ExpectedContact`), Developer Mode ölçümü aynı formülü kullanır. |
| K49 Ölçüm aracı | Asset Lab, kombo adımı tanımlı olmayan silahta boş kalıyordu; Babanın Boynuzu 2. adım ölçülemiyordu. | Varsayılan kombo tablosuna düşer (`DevContactTiming`). |
| Mızrak "kısa/yavaş" algısı | Mekanik değil: erişim 2,56 (en uzun), yay 35° (en dar). Algı görsel/klip kaynaklı olabilir. | Kod değişmedi; bölüm 8 karar. |
| Tek/çift kılıç ayrımı | İğne/İkiz Kıymık (DualBlades) ile Birbirini Arayan (DualSwords) arketip tabloları aynı. | Kod değişmedi; bölüm 8 karar. |

Kit kararları (bütün sayılar ilk değer):

| Karar | Uygulama | Açık sayı |
|---|---|---|
| S11 Dikilitaş Boyun Eğmez | "Bir ıskayı affet" yorumu kaldırıldı. Başarılı Clash zinciri (Mitik katman) açıkken saldırı toparlanması kısalır. | `mythic_recovery_mult` 0,8 |
| S12 Fay Hattı | Her uygun T2+ ağır isabette Artçı; tek seferlik hazırlık kaldırıldı. | Artçı sayıları değişmedi |
| S13/S19 İkiz Geçiş | Gerçek yer değiştirme süresi boyunca dokunulmazlık; hazırlık, saldırı ve toparlanmaya yayılmaz. Duvar sınırı korundu. | `ability_travel_time` 0,12 sn |
| S14 Çöken Yıldız Sarsıntı | Gard darbesinde Sarsıntı hasar 0 ile ölçeklendiği için etkisizdi; artık savunma öncesi hasar taban alınır, aktif blokta da çalışır. | Taban: savunma öncesi tam hasar |
| S15 | Annenin Kılıcı ve Babanın Boynuzu prototipleri korundu. | — |

283 kit parametresi nihai sayılmadı; geniş denge yapılmadı.

### 3.3 Yoldaşlar (M19, K34, K35)

| Konu | Kök neden | Düzeltme |
|---|---|---|
| Rol hareketi | Üç yoldaş aynı takip mantığıyla oyuncunun yanında yığılıyordu. | Rol bazlı konum (`CompanionPositioning`): Elyra arkada mesafe tutar, Lilith kanatta, Ozan tehditten uzak. Sabitler ilk değer. |
| Elyra bıçağı | Menzil dışı hedefe atıyordu; bıçak boşa gidiyordu. | Hedef seçimi menzil içinde (`CompanionAgent.ElyraTarget`). |
| Lilith bitirişi | Bitiriş hasarı gard/zırh indiriminden geçince düşman ölmüyordu. | Bitiriş öldürme hesabını tamamlar. |
| Lilith birlikte bitirme | İki İnfaz olgusu = çift ödül. | Tek İnfaz olgusu (S09). |
| Elyra görevi (K35) | — | İki formda ve tekrarda Play'de doğru; oda konumu korundu (S18). |

### 3.4 Ödüller (K08, K12, K16, K34)

- **S07:** Örs Dönüşü duvar sersemletmesi 0,4 sn korundu. T3'te düşman sınıfının ortak sersemletme çarpanı (×1,35) yüzünden 0,54 sn oluyor; bu bir tasarım sorusu (bölüm 8).
- **S08:** Oyuncuya ait dolaylı öldürme (arena nesnesi, yansıyan mermi, Örs duvarı vb.) O04 öldürme Tempo'su verir; aynı kökten gelen öldürmeler bir kez (`KillCreditRules.GrantsKillTempo`, son 8 kök belleği).
- **S09:** Yoldaş öldürmesi altın, ganimet, uygun XP ve öldürme Tempo'sunu bir kez verir. Oyuncunun yapmadığı Parry, Ölçü, savunma veya silah XP'si verilmez.
- Ödül, sahiplik ve eylem tetikleyicileri ayrı: `IndirectKill` olgusu yalnız O04'ü ve öldürme XP'sini tetikler; `Kill` dinleyen diğer perk/armağanlar tetiklenmez (kendi kendini besleyen zincir yok).
- **K12/K16:** Harness'e sahiplik/ödül satırları eklendi (silah, yansıyan mermi, kit/Yemin, armağan, Nabız/Önsezi/perk, arena nesnesi, Elyra/Lilith, boss kendi patlaması). Perk/Ölçü/Nabız/form birleşimlerinin tam Play kapsamı yok. Yapay "bütün armağanlar" yığını normal denge sayılmadı.

### 3.5 Developer Mode eksikleri (M09)

| Eksik | Kök neden | Düzeltme |
|---|---|---|
| Test build'inde bütün silahlar, İkiz Kıymık, kukla | Silah listesi yalnız `WeaponDatabase`'den geliyordu; İkiz Kıymık, Fay Hattı, Kırık Akor yalnız AstralSlice sahnesinde. Kukla editör yoluyla yükleniyordu. | `TestBuildAssetRegistrySO` + `Resources/TestBuildAssets.asset`: 16 silah ve gerçek `Enemy_Dummy` build'de. |
| K49 editör/build karşılaştırması | Ölçüm hangi klip setiyle yapıldığını yazmıyordu. | Kayıtta hedef ve klip seti etiketi; önce kütüphane girdisi. |
| Gerçek kukla / yedek düşman | Kukla bulunamayınca sessizce sıradan düşmana düşüyordu. | Gerçek kukla öncelikli; yedek kullanılırsa durum satırında yazılır. |
| Elyra senaryosu önceki odaya bağlı | Senaryo önceki boss/oda durumunu devralıyordu. | Kendi Room_01'ini tohum 1319 ile taze kurar. |
| Bekleme durumunda sessiz durma | Donan Saniye, form seçimi, hikâye paneli senaryoyu durduruyordu. | Senaryo bekçisi: Donan Saniye kapatılır, diğerleri "durdu: neden" olarak bildirilir. Form seçimi ve hikâye paneli otomatik geçilmez (bilerek). |
| Tekrar başlangıç sapması (K23) | Canlı aygıtlar sahne yüklemesinden sonra kapatılıyordu; kayıt sonundaki tıklama yeni koşuya sızıyordu; gerçek odada tekrar, dalga doğmadan başlıyordu. | Aygıtlar yeniden yüklemeden önce kapatılır; tekrar, düşman listesi kayıttakiyle eşleşene kadar (en çok 5 sn) girdi vermeden bekler. Kalan sapma fizik/AI ve tohuma bağlı olmayan doğma konumundan (S17). |
| Asset Lab avatar | Kemik zinciri yanlış kökten okunuyordu ("Spine ... Head'in atası değil"); kol pozu ölçülmüyordu. | Humanoid avatar doğrulaması, sağ kol pozu ölçümü (64,5°). |
| Senaryolar arası sızıntı | Tohum, ekipman, geçici denge değerleri ve dokunulmazlık bir senaryodan ötekine kalıyordu. | `DevScenarioBaseline` / `DevScenarioKit` her senaryodan önce ve sonra temizler. |
| Senaryodan sonra düşmanların silinmesi | Şövalye ve Heroine sondaları durdurulunca yalnız bayrakları kapanıyor, kare aboneliği sürüyordu; boss yokken her karede boss dışı düşmanları siliyordu (sonraki odalarda Tuzakçı doğar doğmaz yok oluyor, Elyra'nın hedefi kalmıyordu). | Sondalar durunca abonelikten çıkar; bütün sonda kare işleyicileri etkin değilse çalışmaz. |
| Düşman ve boss sondalarında dokunulmaz oyuncu | Önceki karakter adımı test dokunulmazlığını açık bırakıyordu; Şövalye "0 isabet" ölçümü kısmen bundandı. | Düşman senaryoları oyuncuyu dokunulmaz yapmaz, canı %70'in altına inince doldurur; durum satırı "oyuncu dokunulmaz: evet/hayır" yazar. |

Kayıt yalıtımı, PlayerPrefs koruması ve yayın build'inde erişim yasağı aynen sürüyor (bölüm 5).

### 3.6 Ekonomi ve koşu süresi (K30, K33, M23)

Yalnız ölçüm; hiçbir oran değişmedi (S05). Ayrıntı ve insan ölçüm protokolü: [ekonomi-kosu-olcumu.md](olcum-verileri/mk-20261214/ekonomi-kosu-olcumu.md).

- **Simülasyon (Unity'siz, 200 tohum × 25 koşu):** düello 0,07/koşu, yalnız `Room_07`; başlangıç silahı 5. koşudan itibaren ortanca +8 (25. koşuda p90 +11); Doğum Pençesi tür malzemesi Ham Demir (varsayılan dal, bilinçli tablo girdisi yok); Overdrive öldürme XP'si yalnız T2+ (`SkillXpLedger.cs:135`). 12-09 kaydıyla 21 senaryodan yalnız Dikilitaş farklı (asset değişikliği `601389e0`).
- **Otomasyon (Play, `-tbMKEkonomi` 95/95; oyuncu pasif, düşmanlar ikincil hasarla anında ölür):** gerçek 11 odalık bölümde toplam ≈76–78 sn, aktif ≈76–77 sn, boss aktif ≈21–23 sn; öldürme altını 1604–1695 (kapı ödülü yok); Overdrive XP T0'da 0, T2'de 2229 (ölüm başına 19,1); düello planı 100 tohumda 0,09/koşu (yalnız Room_07, simülasyonla tutarlı); Doğum Pençesi `ham_demir`. Bunlar otomasyon tabanıdır, insan süresi değildir.
- **İnsan oynanışı:** ölçülmedi. Süre sütunları simülasyonda formül sabitidir (`RunLayout.Estimate`), ölçüm değildir.
- **Kalan K kabulleri:** K60 eşikleri (Er 3, diğerleri 2, Muhafız 1, Mühürlü 0 = hiç "öğrenilmez"), K24/K59 0,35 sn korunuyor. K22 manuel (gerçek eski kayıtla). K11 ertelendi (S20).

## 4. Önce / sonra ölçümleri

Aynı koşul: aynı izole Unity kopyası, `-tbDevMode` senaryosu, eski kod (`6aa68b37` + yalnız ölçüm sondası) ile yeni kod. "Önce" kopyası ayrı bir worktree'den kuruldu.

| Ölçüm | Önce | Sonra |
|---|---|---|
| K49 İğne 4. adım (bildirilen − gerçek temas) | 68 ms | −2 ms |
| K49 İkiz Kıymık 4. adım | 67 ms | −5 ms |
| K49 İğne/İkiz 3. adım | 1 / 9 ms | −3 / 5 ms |
| K49 Babanın Boynuzu 2. adım | ölçülemedi (örnek yok) | ölçüldü |
| K49 bütün silahlar, ortalama (MKSilah, n=63) | — | 8 ms |
| K49 İğne 3./4. adım, test build'i | İkiz Kıymık ölçülemiyordu (build'de yoktu); İğne Δ −211 / 0 | İkiz Kıymık ölçüldü. İğne Δ −218 / −44, İkiz −208 / −33: build AstralHeroSet klip setini oynatıyor (editör HeroSet); fark klipten, asset ihtiyacı |
| M18 komboyu sonuna kadar saran silah | ağır üç silah 3. adıma geçemiyor (kod okuması + Play) | 16/16 |
| S11 Dikilitaş saldırı aralığı, Clash zinciri açık | 1,020 sn | 0,901 sn |
| K13 Heroine hazırlık (-tbDevMode, 9 sn) | 5 | 5 (kısa pencere; 30 sn ölçüm aşağıda) |
| K13 Heroine (MKDusman, 30 sn) | — | 28 hazırlık, 18 isabet, en yakın 0,8 |
| K13 Şövalye isabet (MKDusman, duran oyuncu, 30 sn, 8,5 mesafe) | — | 10; faz 2'de 5 |
| K13 Şövalye (-tbDevMode, 9 sn) | 0 isabet, 0 hasar olgusu (o koşuda oyuncu önceki adımdan dokunulmaz kalmıştı: ölçüm geçersiz) | oyuncu dokunulmaz değil: 2 hasar olgusu (30), 4 yer çarpması erişim dışında taahhüt |
| M03 Tuzakçı takılma (-tbDevMode, zorlanmış doğum, 12 sn) | 30 örnek, takılma 0 | 32 örnek, takılma 0 |
| M03 Tuzakçı (MKDusman, Room_01 303/304/305, 20 sn) | — | 75/75/149 canlı örnek, takılma 0 |
| M05 Demon King faz 2 engelde gövde | — | 0 / 2912 kare |
| M19 Elyra (-tbDevMode) | "Elyra sahadan çekildi" | 9 atış, 9 isabet, 38 hasar |
| K23 tekrar (MKDev, kukla odası) | 1. olguda sapma (AttackWhiffed) | başlangıç durumu aynı; bir koşuda 21/21 aynı, son koşuda ilk 3 olgu aynı, 4.'de sapma (fizik/AI) |
| K23 tekrar (-tbDevMode, gerçek oda) | 1. olguda sapma; başlangıçta düşman 1 → 0 | düşman listesi eşleşti (0,12 sn bekleme), konum farklı (-5,0,-1,9 → -7,7,1,1); 2. olguda sapma |

## 5. Test sonuçları

### 5.1 Unity'siz

| Kontrol | Sonuç |
|---|---|
| `Tools/compile-check.sh` (Assembly-CSharp, Assembly-CSharp-Editor) | 0 / 0 hata |
| `Tools/OmurgaHarness/run.sh` | 2657 geçti / 0 (başlangıç 2623/0) |
| `Tools/OverhaulHarness/run.sh` | 7195 geçti / 0 |
| `Tools/release-compile-check.sh` (yayın tanımları) | 0 hata; Developer Mode türleri yayın DLL'inde yok |
| `Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25` | 21/21 tekrarlanabilir; yalnız Dikilitaş farklı (beklenen) |

### 5.2 İzole Unity Play Mode (yeni kod)

| Senaryo | Sonuç | Not |
|---|---|---|
| `-tbMKDev` | 35/35 | Developer Mode eksikleri, tekrar, yalıtım, avatar, Tuzakçı taraması (60 örnek), Elyra (6 bıçak) |
| `-tbMKDusman` | 26/26 | Tuzakçı, Şövalye, Heroine, elit, Bekçi, Demon King; gerçek kayıt değişmedi |
| `-tbMKSilah` | 34/34 | 16 silah kombo, K49, S11–S14, S19 |
| `-tbMKYoldas` | 45/45 | Rol konumu, Elyra, Lilith, S08/S09, Örs, K35 |
| `-tbMKEkonomi` | 95/95 | Gerçek 11 odalık bölüm, üç koşu, düello taraması, silah eğrisi |
| `-tbDevMode` (önceki teslim senaryosu) | faz 1 70/70, faz 2 9/9 | Önce de 70/70 + 9/9 |

### 5.3 Build ve kayıt

| Kontrol | Sonuç |
|---|---|
| Test build (`-tbTestBuild`), `-tbDev bagimsiz -tbDevCheck`, ayrı masaüstü | ok, 0 hata: yalıtım, panel, Hub, gerçek oda; Hub 88 FPS, oda 90 FPS ortalama (vsync açık, p50 13,89 ms); İğne ve İkiz Kıymık K49 build'de ölçüldü (gerçek kukla, klip seti AstralHeroSet_DualBlades); gerçek kayıt DEĞİŞMEDİ, engellenen PlayerPrefs yazımı 0 |
| Yayın build'i: Developer Mode türleri yok, `-tbDev` yok sayılır | DLL'de `DevModeRoot`, `DevScenarios`, `DevLabAvatar`, `DevInputReplay` yok (test build'inde var); 40 sn çalıştı, günlükte DevMode satırı 0, denetim dosyası oluşmadı. `TestBuildAssetRegistrySO` veri sınıfı her iki build'de var (erişim yolu yok, bölüm 8) |
| Gerçek `Documents/TempoBlade` ve üç HKCU anahtarı parmak izi (iş başı / bütün koşu ve build'lerden sonra) | 50/50 satır aynı |

Çalıştırılmayanlar: insan oynanışı; 120 FPS ölçümü (S22; yalnız gerileme gözü); gerçek eski kayıtla K22 açılışı; perk/Ölçü/Nabız/form birleşimlerinin tam Play kapsamı; doğal Tuzakçılı uzun koşu.

## 6. Manuel kabul gerekenler (öncelik sırasıyla)

1. **Ağır silah komboları (M18):** Savaş Çekici ve Büyük Kılıç ile üç adımı ard arda basın; 3. adımın gelmesi ve aralarda "yutulan" tık olmaması. Tampon 0,18 sn ilk değer.
2. **Darbe hissi (K49):** İğne ve İkiz Kıymık 3./4. adım; ses/hitstop ile kılıcın görsel teması örtüşüyor mu. 3. adım klibi kısa (asset).
3. **Boss savaşları (K13/M05):** Şövalye mermi yelpazesi ve faz 2 çemberi; Heroine yaklaşma; Demon King faz 2 yan adımı; Bekçi donmuş alanı. Zorluk hissi ve açıklıklar.
4. **Tuzakçı (M03):** Tuzakçılı doğal odada birkaç koşu; tuzak yanında titreme/donma.
5. **Yoldaşlar (M19):** Elyra arkada mesafe, Lilith kanat ve bitiriş, Ozan geride; yoldaş öldürmesinin ödülü fazla mı (K34).
6. **Kitler:** Dikilitaş Clash zinciri sonrası toparlanma, Fay Hattı her ağır isabette Artçı, İkiz Geçiş dokunulmazlığı, Çöken Yıldız gardda Sarsıntı.
7. **Örs Dönüşü (K08.1):** 0,4 sn hissi; T3'te 0,54 sn.
8. **Developer Mode (M09):** test build'inde F12 paneli, silah listesi, kukla, senaryo düğmeleri, Esc/an akışı.
9. **Elyra görevi (K35):** gerçek görev akışı iki formda.
10. Önceki turlardan manuel bekleyen K kayıtları: tablodaki "manuel kabul" sütunu.

## 7. Denge kararları (ölçüm var, karar sizde)

- `mythic_recovery_mult` 0,8 (S11), `ability_travel_time` 0,12 sn (S13), Sarsıntı tabanı (S14), kombo tamponu 0,18 sn, yoldaş konum sabitleri: ilk değer.
- Boss canı/hasarı: davranış düzeltildi, sayı değişmedi; gerçek savaş ölçümünden sonra (S02).
- Ekonomi: düello 0,07/koşu çok seyrek mi; +8'e 5. koşuda ulaşmak hızlı mı; Doğum Pençesi'nin Ham Demir kullanması bilinçli mi; Overdrive öldürme XP'sinin yalnız T2+ olması.
- Yoldaşın tam öldürme ödülü (S09 uygulandı): gerçek koşuda oranı fazla mı.
- Doğum Pençesi en düşük saniyelik hasar; Tempo kademesi saldırı hızını değiştirmiyor; Birbirini Arayan bitirişi hiç ağır değil.

## 8. Açık tasarım soruları

1. **Örs T3 süresi (K08.1):** düşman sersemletme çarpanı T3'te 0,4 → 0,54 sn yapıyor. S07 "0,4 sn" derken bu çarpan muaf mı tutulmalı?
2. **Şövalye faz 2 (K13):** küçülen çemberde girişte duran pasif oyuncuya atış hattı yok. Çember dışına atış mı, yoksa oyuncuyu içeri çekmek mi?
3. **Elit angajmanı (K14):** mühürlü odada dalga doğunca bütün oda saldırıya mı geçsin, yoksa mesafe kuralı mı kalsın?
4. **Lilith birlikte bitirme:** S09 gereği tek İnfaz yapıldı; eski ilişki tasarım notunda çift ödül yazıyordu (güncellendi). Onay.
5. **İkiz Geçiş Savunma Bütçesi:** geçiş, Savunma Bütçesi'nde Dash sayılıyor (`ThreatBridge.TryDodge`). Ayrı sayılmalı mı?
6. **Çift kılıç ayrımı (M18):** DualBlades ve DualSwords arketip tabloları aynı; ayrışma stat'ta mı, kitte mi?
7. **Mızrak (M18):** mekanik olarak en uzun erişim ve en dar yay; "kısa/yavaş" algısı klipten mi?
8. **Üç silahın yeri:** İkiz Kıymık, Fay Hattı, Kırık Akor yalnız AstralSlice sahnesinde; `WeaponDatabase`/dükkânda yok. Ana oyuna girecekler mi?
9. **Yayın build'inde test verisi:** `TestBuildAssets` kaydı yayın build'inde de veri olarak bulunuyor (erişim yolu yok). Yayın öncesi build ön kontrolüyle dışarıda bırakılsın mı?
10. **İlk Büyük Boss (Bekçi) faz 2 geri çekilmesi:** otomasyonla doğrulanmadı; elle bakılmalı.
11. **LeapSlam engelde kısa düşüyor:** adil kabul edildi; onay.

## 9. Sonraki UI aşaması için teknik gereksinimler

UI şartnamesi 5.4–5.6, 6 ve 7'ye ek olarak bu işin ortaya çıkardıkları:

- **Veri kaynağı tek:** HUD ve paneller oyun durumunu yalnız olay/olgu ile okur (`TempoManager.OnTierChanged`, `PlayerCombat.On*`, `CombatCore.Facts`). Bu işte eklenen olgular: `IndirectKill.killCredit` (sahiplik), kit olayları (Artçı, Sarsıntı, İkiz Geçiş başlangıç/bitiş `PlayerController.IsRelocating`), yoldaş öldürme sahipliği. UI bunlardan ödül/yoldaş katkısı geri bildirimi kurabilir; oynanış koduna UI bağımlılığı eklenmez.
- **Darbe anı:** ses/VFX/hitstop için `WeaponContactTiming.ExpectedContact` tek kaynaktır; UI veya VFX kendi gecikmesini tanımlamaz.
- **Boss barı (M06):** faz geçişleri ve gerçek can olgudan; boss betiklerinde yeni durum alanları (`DetouringNow`, `HoldsPosition`, `SideSteps`) yalnız teşhis içindir, UI'ya bağlanmaz.
- **Yoldaş geri bildirimi (M19):** rol konumu ve öldürme sahipliği hazır; görünür katkı göstergesi UI işidir.
- **Developer Mode nihai görünüm (S06):** işlevsel IMGUI korunur; nihai arayüz aynı `DevScenarios` / `DevScenarioApi` girişlerini çağırmalı, senaryo mantığı UI'ya taşınmaz.
- **İkon kütüphanesi:** 16 silah ikonu eksik; İkiz Kıymık, Fay Hattı, Kırık Akor dahil edilecekse 19.
- **Asenkron geri çağırma iptali, profil ölçümü (S22) ve 21:9/16:10/5:4 yerleşimi (K52)** şartnamedeki gibi açık.

## 10. Model / animasyon / VFX / SFX ihtiyaç envanteri

Mekanik yanlış kliplere göre bükülmedi; aşağıdaki liste ölçümden gelir. Bu işte yeni animasyon üretilmedi.

### 10.1 Animasyon (oyuncu)

Ana oyunun kahraman setlerinde yalnız Sword, DualBlades, Greatsword var (slice kütüphanesinde daha fazlası). Hedef darbe anı (T) = kombo adımının mekanik ilk teması; klip [0,75·T, 8·T] oynatma aralığında kalmalı.

| Silah türü | Adım başına hedef darbe anı | Not |
|---|---|---|
| Sword | 138 / 138 / 218 ms | |
| Katana | 119 / 119 / 175 ms | |
| Spear | 122 / 122 / 185 ms | itme (thrust) klipleri |
| Scythe | 239 / 239 / 316 ms | bitiriş dönüş (spin) |
| DemonHand | 201 / 201 / 283 ms | bitiriş yere vuruş (slam) |
| WarHammer | 314 / 409 ms | sağdan sola + yere vuruş |
| Greatsword | 314 / 409 ms | |
| DualSwords | 67 / 67 / 76 / 101 ms | |
| İğne / İkiz Kıymık 3. adım | çoklu vuruş, T 390 ms, 420 ms'de 5 vuruş | klibin darbe anı ≥ 293 ms olmalı (şimdiki ~134 ms) |
| İğne / İkiz Kıymık 4. adım | atılma vuruşu, darbe ~165–220 ms | |
| Babanın Boynuzu | kendi klibi yok (genel Hero_Slash1/3) | boynuz silahı görsel katalog girdisi ve klip seti |

### 10.2 Model

- Babanın Boynuzu silah modeli (boynuz).
- Kılıçlar şimdilik Fay Hattı tür varsayılan görselini kullanıyor; silah başına model.
- Yoldaş (Elyra/Lilith/Ozan) nihai model ve animasyon (M19).
- İlk mini boss gövdesi, çekiç, klip (M07); tuzak modeli (M02).

### 10.3 VFX

- İkiz Geçiş 0,12 sn yer değiştirme izi / ardıl görüntü.
- Fay Hattı Artçı, Çöken Yıldız gard darbesi Sarsıntı (isteğe bağlı).
- Tuzak alanı sınırı (M02), moblar arası bağ (M04), glitch seti (M11), Ölçü kombo izi (M17).

### 10.4 SFX

- Gard darbesi Sarsıntı sesi (isteğe bağlı), İkiz Geçiş sesi.
- Parry dışındaki ses seti (M08). Kullanıcının Parry sesi ve müziği korunur.
- Lisans envanteri (K53): BGM, Parry sesi, Mixamo, MPFB, ödül ikonları doğrulanmadı.

## 11. Nasıl çalıştırılır

```bash
bash Tools/compile-check.sh
bash Tools/OmurgaHarness/run.sh
bash Tools/OverhaulHarness/run.sh
bash Tools/release-compile-check.sh
bash Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25
```

Play senaryoları (izole kopyada, ayrı masaüstü): `py -3 Tools/AssetStudio/unity/isolated.py run --method AstralGameplayPlaytest.StartBatch --no-quit --expect-result -- -tbGameplayLook -tbMKDev` (aynı biçimde `-tbMKDusman`, `-tbMKSilah`, `-tbMKYoldas`, `-tbMKEkonomi`, `-tbDevMode`). Sonuç: kopyadaki `Docs/AssetStudio/raporlar/gameplay-look.json`.

Paralel harness: `HARNESS_OUT=out-ad bash Tools/OmurgaHarness/run.sh` (yalnız klasör adı).
