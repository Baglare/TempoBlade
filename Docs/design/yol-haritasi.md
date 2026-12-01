# TempoBlade yol haritası

Güncelleme: 2026-12-02. **Durum: kullanıcı onayladı (2026-12-02); aşama 0 bitti. Aşama 1 `unity_pull`'da, kullanıcının denemesi bekleniyor.** Her aşama bir öncekinin onayıyla başlar. Sıra kullanıcının 2026-12-02 yanıtlarına dayanır; "öneri" yazan maddeler asistanın fikridir.

## Kısa sıra

| # | Aşama | Sonunda ne olur | Senden gereken |
|---|---|---|---|
| 0 | Kural ve deneme kopyası | Koruma kuralı netleşir, biten düzeltmeler oynanır | Bitti (kullanıcı denedi: "Sorunsuz") |
| 1 | Kesin düzeltmeler | Tuzak bağı, küçülme, Test Weapon, çift satış | `unity_pull`'da deneme |
| 2 | Büyük temizlik | Sahne kalıntıları, savaş kodu, eski kayıt kodu | Deneme onayı (kararlar tamam) |
| 3 | Tehlikeler savunma sistemine | Tuzak ve patlamalar tek kurala bağlanır | Kural tablosuna onay |
| 4 | Dükkân, Demirci, İstatistikler | Üç pencere baştan tasarlanır | Taslak seçimi |
| 5 | Blender 1: dört düşman | Dasher, Caster, Kamikaze, Deadeye | Önce taslak, sonra üretim onayı |
| 6 | Tempo Etkileri | Tempo'nun ne verdiği birlikte düşünülür; kod yok | Yön kararı; uygulama ayrı onay |
| 7 | Ödüller ve kapılar | Geçici ödüllerin yerine gerçek sistem | Tasarım onayı |
| 8 | Blender 2: kalan üretim | Kalan düşmanlar, boss'lar, silahlar, Hub, odalar | Her paket için taslak ve üretim onayı |
| 9 | Elitler ve mini boss'lar | Gerçek odalarda elit ve mini boss | Tasarım onayı |
| 10 | Yayın hazırlığı | Yeni görünüm build'de, hız ve ana projeye geçiş | Ana proje ve birleştirme onayı |
| Sonra | NPC'ler ve Hub yaşamı | Hub'da saldırı tuşu kuralı da burada | Zamanı gelince |
| Çok daha sonra | "Tanık" (av ve avcı fikri) | Şimdilik yok; ileride yeniden konuşulur | Zamanı gelince |

**Her aşamanın çıkış kapısı:** derleme 0 hata, hızlı testler, izole kopyada ilgili Unity testleri, görüntü kontrolü ve yerel commit. Testler arka planda koşar, programlarını kapattırmaz. Deneme kopyasına ekleme, kopya kapalıyken ve senin onayınla yapılır; `unity_pull`'da oynaman her aşamanın son onayıdır. Aşamalar sırayla biter; biri onaylanmadan sonrakinin oynanışı değişmez. Ana projeye ekleme, birleştirme ve push ayrı onay ister.

## Bağımlılıklar

- Aşama 1, aşama 2'den önce: Test Weapon taşınırken yeni bir kayıt adımı (v2 → v3) gerekir.
- Aşama 1, aşama 4'ten önce: yeni Dükkân tek satış yolunun üstüne kurulur.
- Aşama 1'deki küçülme, aşama 5'ten önce biter: yeni modellerin vurulabilir alanı sabit olmalı.
- Aşama 3, aşama 5 ve 9'dan önce: Kamikaze ve Caster'ın elit saldırıları ortak kuralla gelir.
- Aşama 5, aşama 9'dan önce: elit ve mini boss'lar yeni modeller üstüne kurulur.
- Aşama 7 kullanıcı kararıyla şimdiki işlerden sonradır. Sıra onaylandı: Blender 1 → Tempo Etkileri → ödüller ve kapılar.
- Aşama 6, aşama 7'den önce: Tempo ödülünün ne vereceği, Tempo'nun ne yaptığına bağlıdır.

---

## Aşama 0 — Kural ve deneme kopyası
1. **Yapıldı:** koruma kuralı yazılı olduğu dört yerde güncellendi.
2. **Yapıldı:** `e569afe` deneme kopyasına eklendi (329 dosya: 33 değişen, 4 yeni, 292 silinen). Dört test ya da ölçüm dosyası eklenmedi; üçünde yalnız yorum değişmişti, biri izole kopyanın testidir. Kopya Unity dışında 0 hatayla derlendi; Kullanıcı denedi: "Sorunsuz". Yedek: `D:/TempoBladeStudio/work/main/unity_pull_modern_oncesi/` (iki kayıt klasörü dahil).

**Bitti sayılır:** kullanıcı mağaza, demirci, Esc ve ölüm ekranını `unity_pull`'da dener.

## Aşama 1 — Kesin düzeltmeler (kodlandı, 2026-12-02; kullanıcı denemesi bekleniyor)
1. **Yavaşlatma:** dış yavaşlatmalar artık oyuncuda ve süreli tutulur (`TimedSlows`, `PlayerController.ApplyExternalSlow`). Üst üste binenler yine çarpılır, süreler aynıdır. **Hata yalnız elit bağda değildi:** normal tuzaklar da aynı yolu kullanıyordu. Oda temizlenince tuzaklar silindiği için, son düşman oyuncu yavaşlamışken ölürse yavaşlama sonraki odaya kadar kalabiliyordu.
2. **Küçülme kaldırıldı:** `TempoEnemyEffect`, ayarları ve kullanılmayan düşman kaplaması silindi. Düşmanın çarpışma kutusu her kademede aynı; dengeye etkisi, yüksek Tempo'da vurmanın kolaylaşmasıdır. `SliceScaleGuard` duruyor: aynalanan modellerde de iş görüyor, gerekli olup olmadığı aşama 2'de ölçülecek.
3. **Test Weapon yerine Dikilitaş:** eski varlık ve bütün bağlantıları kalktı. İki silahın oynanış değerleri aynı (karşılaştırıldı; Dikilitaş'ta yalnız boş bir V3 hareket bloğu fazladan var). Oyuncu prefab'ının yedek silahı Yetim Çelik oldu. `possibleWeaponDrop` 20 varlıktan ve koddan kalktı. Asset Studio'nun büyük kılıç şablonu da Dikilitaş.
   - **Kayıt v3:** sahiplik, kuşanma, seviye, uzmanlaşma ve ilerleme satırı (nadirlik, yemin, sayaçlar) taşınır. İki ad birden varsa yüksek ilerleme kalır. Özel stoktan silah çıktığı için o günkü özel alım kaydı da yeni yuvaya taşınır. Oyun geçişten önce `save.v2.bak.json` yedeğini kendisi alır.
   - **Geri dönüş:** v3 kaydı eski bir sürümde açılırsa Dikilitaş o sürümde bulunmaz. `unity_pull` ile eski deneme build'i aynı kayıt klasörünü kullanır.
4. **Tek satış yolu:** satılan silahların tek listesi `Resources/ShopStock` içindeki `weapons`; eşya da silah da yalnız `ShopDayService.TryBuy` ile alınır. Özel stok artık yalnız eşya satar, `ShopUI.weaponsForSale` kalktı. Altın yetmeyince silah tezgâhı artık sessiz kalmaz, nedenini yazar.

**Önce saklanan:** kullanıcının commit'siz `Player.prefab`, `Hub.unity` ve `Gameplay.unity` sürümleri değiştirilmeden `66a4cd7`'ye alındı; temiz kopyadaki "eksik script" nedeni de kalktı.

**Test (son kod):** Omurga 489/489, savaş 5133/5133. İzole Unity: aşama 1 senaryosu (`-tbStage1`) 50/50, menüler 120/120, oyun akışı 71/71, odalar 142/142, dilim 26/26; hepsinde hata 0. Üç gerçek kaydın **kopyası** oyunun kendi yükleme koduyla açıldı; iki v2 kayıtta silah adı, sürüm, bildirim ve özel alım yuvası dışında fark 0 satır. Gerçek kayıtlar değişmedi. Yavaşlama gerçek koşu hızıyla ölçüldü: tuzakta 0,5, bağda 0,6, kaynak yok edilip süre dolunca 1. İlk dört koşunun (`s1a`–`s1d`) kırmızıları testteki ölçüm ve kurulum hatalarıydı; kayıtları duruyor.
**Deneme kopyası:** `1619106` `unity_pull`'a eklendi (52 dosya: 46 değişen, 2 yeni, 4 silinen; Unity dışı derleme 0 hata, Unity'de henüz açılmadı). Kopyanın `FOLDER_NAME = "TempoBlade_Izole"` satırı korundu: `SaveManager.cs` düz kopyalanırsa kopya asıl kaydı açar. Kopyadaki eski dilim testinden yalnız silinen sınıfı kullanan satırlar çıktı. Yedek: `D:/TempoBladeStudio/work/main/unity_pull_asama1_oncesi/` (iki kayıt klasörü dahil).
**Denenmeyen:** build, gerçek ekran, fareyle tıklama, uzun oynanış, büyük kılıcın denge hissi ve dilimin tam testindeki ölçek koruması ile büyük kılıç bölümleri (ikisi de güncellendi, yalnız derlendi).

## Aşama 2 — Büyük temizlik
1. **Sahneler (izin verildi):** pasif `GameOverPanel`, çift can göstergesi, üç eski stat düğmesi ve boş metotları. Önce bağlantı, sonra kod silinir. Can göstergesinin hangisi kalacak: `TempoBladeMeter` (öneri). Ayrıca bulunan `LevelUI`, sabit "[E]" ipuçları ve ana menünün eski yardım metni açık izin kapsamında değildi; yeni koruma kuralıyla bu aşamaya girer.
2. **Yapıldı (`66a4cd7`, aşama 1):** kullanıcının `Player.prefab`, `Hub.unity` ve `Gameplay.unity` sürümleri olduğu gibi commit'lendi; temizlik onun üstünde yapılır.
3. **Savaş kodu (tam yetki verildi):** etkisiz geliştirici ayarları, `ParrySystem` kalıntıları, okunmayan düşman ve ayar alanları, eski form ayarları, kullanılmayan geri bildirim, Tempo ve mermi kodları. Önce bunlara bağlı testler taşınır. Önceki "dengeyi elle oynayana kadar değiştirme" kararı geçerlidir; aşama 1 ve 3'teki değişiklikler ayrıca gösterilir. Tempo değerleri ve infaz kodu, etkisiz görünse bile aşama 6'ya kadar silinmez.
4. **İlerleme kodu:** eski stat yükseltme kalıntısı, kullanılmayan silah yükseltme tipleri, yanlış yorumlar, `Room_Test`. Boş bağlanan loot tabloları ve pact iskeleti için önce "içerik mi olacak, silinecek mi" kararı gerekir. Elit varlıkları aşama 9'da kullanılacağı için silinmez.
5. **"Kalsın" denenler:** aşağıdaki tabloya göre.

| Parça | Ne işe yarar | Öneri |
|---|---|---|
| Eski kayıt dönüşümü (`SaveMigrations` v0→v1→v2, `LegacyStatRefund`) | Çok eski kayıtları bugünkü biçime çevirir. Güncel kayıtların ikisi de v2; yalnız otomatik yedek (`save.v0.bak.json`) eski. | **v0–v2 adımlarını sil (onaylandı).** Önce yedek ayrı yere kopyalanır. Eski sürümlü dosya yüklenirse üstüne yazılmaz, uyarı verilir. Silinince eski yedek oyunda açılamaz. |
| Kayıt sürümü sistemi ve güvenli yazma (`SaveFileIO`) | Kaydı bozmadan yazar, gelecekteki değişiklikleri taşır. | **Kalsın.** Test Weapon'un taşınması da bunu kullanır. |
| Savaş yavaşlatması (`HitStopManager`) | Vuruştaki anlık duraklama ve yavaş çekim. Eski değil, oyunun hissi. | **Kalsın.** |
| `SkillTreeTesterSaveStore` | Eski beceri ağacı denemesinin kaydı. Oyun kullanmıyor; yalnız test güvenlik denetimi adını okuyor. | **Sil** (test denetimiyle birlikte). `skill_tree_tester.json` kullanıcı dosyası olarak durur. |
| `SaveSandbox` | Dilim denemesinin gerçek kayda yazmasını engeller. | Dilim sahnesi durdukça **kalsın**, sonra birlikte değerlendir. |

## Aşama 3 — Tehlikeler savunma sistemine
**Neden dışarıda kaldılar:** elit saldırılar Nisan'da yazıldı, yeni sistem 29 Kasım'da geldi. O geçişte yakın dövüş ve mermiler taşındı; tuzak ve patlamalar kapsamı küçük tutmak için bilerek bırakıldı (`combat-v3-dalgasi.md`, madde #10). Bugün bunlardan yalnız Dash dokunulmazlığıyla kaçılır; Parry ve Kanlı Kabul işlemez. Normal odalarda yalnız Tuzakçı'nın zehri görülür. Üç elit saldırısı (tuzak bağı, kararsız çekirdek, patlayan mermi) gerçek odalarda çıkmıyor.

Öneri: hepsini kılıç saldırısı gibi parry'lenebilir yapmak yerine "tehlike" adlı ayrı bir tür.

| Tehlike | Dash | Parry | Kanlı Kabul |
|---|---|---|---|
| Patlama (çekirdek, mermi) | kaçar, ödül verir | yalnız patlama anında tam zamanlı | çalışır |
| Tuzak bağı | içinden geçilebilir | yok | yalnız hasarı emer |
| Zehir | yalnız ilk temas | yok | yok |

Ödüller tek olaydan bir kez verilir. Boss hasarının ayrı yol kullandığı iddiası önce doğrulanır. Hazır testlere ve izole Unity testine her tehlike eklenir.

## Aşama 4 — Dükkân, Demirci, İstatistikler
Önce çalışan ve boyutu küçük taslaklar kullanıcıya gösterilir; seçimden sonra üçü birlikte tamamlanır. Asistanın ilk fikirleri:
- **Dükkân, terazi:** ürün listesi yerine büyük bir terazi. Altın bir kefede, eşya diğerinde; fiyatı kefenin eğimi gösterir. Silahlar tek rafta durur. Risk: fiyat okumak yavaşlayabilir; yanında sayı da yazılır.
- **Demirci, kırık hattı:** silah yatay bir kırık boyunca parçalara ayrılır. Her parça bir geliştirmedir ve başarı ihtimalini parçaların birbirine yaklaşması anlatır. Risk: ihtimal yanlış okunabilir; yüzde de yazılır.
- **İstatistikler, beden haritası:** sayılar listesi yerine kahraman ve üstüne dağılmış bilgiler. Değişen değer, etkilediği yerde parlar. Risk: az bilgiyle boş durabilir.

Klavye, fare, uzun Türkçe metin, 16:9 ve 16:10 denenir. İki eski pencere düzeni kalmaz.

## Aşama 5 — Blender 1: dört düşman
Odalardaki 399 düşmanın %37'si yeni gövdeli. Bu paketle oran %84 olur (Dasher 64, Caster 46, Kamikaze 43, Deadeye 36).
1. Mevcut referanslarla (`ds-01`, `ds-02`) dört taslak; yeni ücretli çağrı yok.
2. **Onay kapısı:** taslaklar oyun kamerasından ve hareketli gösterilir.
3. Onaydan sonra üretim: gövde, iskelet, silah, animasyonlar, Unity bağlantısı, vuruş zamanı ve performans kontrolü.

Zorluklar: Kamikaze'nin şişkin gövdesi, Dasher'ın öne eğik duruşu, Deadeye'ın arbaleti, Caster'ın uzun cüppesi. Üretim öncesi kalite işi: Muhafız'daki köşeli yüzey sorunu yeni gövdelerde tekrarlanmamalı.

## Aşama 6 — Tempo Etkileri (düşünme konusu)
Kullanıcı (2026-12-02): "şu anki Tempo Etkileri de garip. Ne verdiğini ben bile hatırlamıyorum." Bu aşamada önce birlikte düşünülür. Kod, ancak seçilen yön ayrıca onaylanınca değişir; o zamana kadar değerler aynı kalır.

**Bugünkü durum** (2026-12-02, kod ve kayıtlı ayarlar okundu; Unity'de ölçülmedi; perk ve silah etkileri hariç):

| | T0 | T1 | T2 | T3 |
|---|---|---|---|---|
| Gereken Tempo | 0 | 34 | 67 | 90 |
| Hasar, form seçilmeden | ×1 | ×1,2 | ×1,5 | ×2 |
| Hasar, İnsan | ×1 | ×1,2 | ×1,45 | ×1,7 |
| Hasar, İblis | ×0,8 | ×1,25 | ×1,65 | ×2,4 |
| Yürüme hızı | ×1 | ×1,1 | ×1,25 | ×1,5 |
| Saniyede can, formsuz ve İnsan | 0 | 2 | 8 | 40 |
| Saniyede can, İblis | 0 | 1 | 4 | 20 |
| Son kazançtan sonra düşüşün başlaması | 4 sn | 2,8 sn | 1,9 sn | 1,1 sn |
| Çarpışma gücü (normal) | ×1 | ×1,05 | ×1,12 | ×1,2 |
| Düşman baskısına katkı | 0 | +0,15 | +0,35 | +0,60 |

- **Başka etkiler:** İblis'te Dash beklemesi kademeyle ×1 / ×0,85 / ×0,7 / ×0,55 olur ve T2'den sonra %8 can çalma açılır. Bazı silah, perk ve ganimet kuralları da Tempo'ya bakar. Hasar alınca Tempo düşer; T3'te formsuz oyuncu T2'ye iner (perk ve form azaltabilir).
- **T4:** normal bir Tempo eşiği değildir. Taşkın uzmanlığıyla T3 üstünde açılan geçici bir durumdur.
- **Düşmanlar:** toplam baskı (oda ve elitlik dahil) arttıkça daha sık saldırır ve hızlanırlar. Türlerin ayrıca kendi kademe tepkileri var: bazıları güçlenir, bazıları T3'te açık verir. Ortak bir fikir yok.

**Garip görünenler:**
1. **Can yenilenmesi:** can 100 iken T3'te saniyede 40 can yaklaşık 2,5 saniyede doldurur (iyileşmeyi değiştiren perkler hariç). Tempo'nun en güçlü etkisi hasar değil, bu olabilir.
2. **Eşikler:** sahnelerdeki değer 34/67/90, kod varsayılanı ve belgeler 40/70/90. Oyun sahnedekini kullanır.
3. **Çarpışma zamanı:** kademeyle daralan süreler (0,16–0,07 sn) etkisiz, çünkü hesap en az 0,25 sn kullanıyor.
4. **İnfaz:** hiçbir silaha infaz verisi bağlı değil; T3 infazı kodun silah türüne göre kurduğu varsayılanla çalışıyor (koddan okundu, oyunda denenmedi). Sıfırlayan infazdan sonra formsuz oyuncu ve İblis T0'a, İnsan T2'nin başına iner.
5. **Amaç:** Tempo aynı anda hasar, hız, can ve zorluk veriyor; hepsini bağlayan tek bir fikir görünmüyor.

**Konuşulacaklar:** Tempo'nun tek cümlelik görevi; her kademenin açtığı şey (yalnız sayı mı, yeni bir davranış mı); can yenilenmesinin yeri; form farkları; riskin ve düşman tepkisinin ne olacağı; T4 ve infaz; oyuncunun bunları nasıl göreceği. Önce birkaç özgün yön riskleriyle sunulur, seçilen yön küçük bir denemeyle sınanır.

## Aşama 7 — Ödüller ve kapılar
Bugünkü ödüller geçicidir ve bu aşamaya kadar **değişmez**. Bu yüzden sıfırlanan Tempo ödülü de ayrıca düzeltilmez. Burada birlikte tasarlanır: ödül türleri, koşu boyunca kalıcılık, nadirlik ve ağırlık, kapının seçimi nasıl anlattığı, kırılan mühürle ilişkisi ve ekonomi. Önce özgün tasarım, onaydan sonra kod.

## Aşama 8 — Blender 2: kalan üretim
Her paket ayrı taslak ve üretim onayı ister. Öneri sırası:
1. **Kalan üç düşman:** Trapper, Resonator, WardenLinker (odalardaki 11 tür tamamlanır).
2. **Altı boss:** bugün aynı eski modeli paylaşıyorlar; her birine ayrı gövde ve hamle görünümü.
3. **Silahlar:** bugün 3 türde 4 silah var. Kalanlar: mızrak, katana, tırpan, savaş çekici, çift kılıç; ayrıca İblis Eli form silahı.
4. **Hub'ın yeni çevresi.**
5. **Oda çeşitliliği:** 17 oda verisi yeni görünümde aynı yeri kullanıyor. Farklı arenalar ve kapı yerleşimleri gerekir.
6. **Berserker ve Colossus:** bugünkü odalarda yok; önce oyunda olup olmayacakları kararlaştırılır.

## Aşama 9 — Elitler ve mini boss'lar
Test dışı 14 oda dosyasındaki 125 düşman satırının hepsi "yalnız normal" (60'ında ayar yazılı değil, varsayılan da budur) ve hiçbirinde elit profili yok. Elit yalnız test akışındaki 2 satırda var. Önce elitler gerçek odalara dengeli eklenir, sonra mini boss'lar tasarlanır (kimlik, hamle, ödül, oda). Modeller aşama 5 ve 8 hattıyla yapılır.

## Aşama 10 — Yayın hazırlığı
1. **Yeni görünümü asıl görünüm yap:** bugün yalnız Unity editöründe ve F8 ile açılıyor. Build desteği eklenir, sonra F8 geçişi ve eski görünüm kaldırılır. Bu, V1 varlıklarını koruma kuralının da sonudur.
2. **Performans:** oda açılışı, uzun oynanış ve build ölçülür. GPU skinning bugün yalnız `unity_pull`'da açık; ana oyun için ayrı karar gerekir. Kapalı hızlı kod (`opt2`) ayrıca doğrulanmadan açılmaz.
3. **Bilinen kusurlar:** çaprazda 15° model sapması, büyük kılıçta kapanan kombo penceresi, nişanı dönmeden saldıran düşman, fizik ve kare farkından sıçrama, köşede sıkışma, ayak kayması, T4 okunurluğu, eski düşmanların koyuluğu, sahne kapanırken kalan ses nesnesi. Oynanışı bozan erkene alınır. Kalan inceleme bulguları (ilk Hub ziyareti ve ortak yönetici nesnesi) burada doğrulanır; Hub'daki saldırı tuşu kuralı NPC işine bırakılır.
4. **Ana projeye geçiş:** önce `.gitignore` dahil commit'lenmemiş kullanıcı değişiklikleri commit'lenir, dal durumu yeniden kontrol edilir ve birleştirme önce ayrı bir kopyada denenir. Sonra kayıt yedeği, ana proje testi ve build gelir.

## Çok daha sonra — "Tanık"
Kullanıcı kararı (2026-12-02): şimdilik gelmiyor, çok daha ileride düşünülecek. Deneme planı ve kodu yok; aşama 6 da bu fikre bağlı değildir. Hatırlatma için fikir (asistan önerisi): düşmanlar arkadaşlarının nasıl öldüğünü hatırlar, düşük Tempo'da bunu oyuncuya karşı kullanır, yüksek Tempo'da o hareketten çekinir. Gölgeler de kimin av olduğunu gösterir.

## Koruma kuralı
**Nereden geldi:** kullanıcının 2026-11-30 mesajında "korumalı dosyaları koru" yazıyordu, dosya listesi yoktu. Listeyi asistan çıkardı. Gerekçesi, ana projedeki commit'lenmemiş sahne ve prefab değişikliklerini ezmemekti. Yeni kural 2026-12-02'de onaylandı. Geçerli metin tek yerde: `Docs/AssetStudio/V2_SOZLESMESI.md`, bölüm 0. V1 varlıklarını koruyan bölüm 4b, aşama 10'a kadar ayrıca sürer.

## Kararlar
**Karara bağlananlar (2026-12-02):** küçülme kalkıyor; Test Weapon'un yerine Dikilitaş geliyor ve ilerleme ona taşınıyor; eski kayıt dönüşümü yedekten sonra siliniyor; koruma kuralı değişti; sıra Blender 1 → Tempo Etkileri → ödüller ve kapılar; "Tanık" çok daha ileriye kaldı.

Tehlike tablosu, pencere taslakları, loot/pact içeriği ve üretim paketleri kendi aşamalarında sorulur.

---

# Geçmiş aşamalar (2026-11-27 ve 28 kayıtları; güncel plan değildir)

Aşağıdaki durumlar yazıldıkları güne aittir, sonraki dalgalar bir kısmını değiştirdi.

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
