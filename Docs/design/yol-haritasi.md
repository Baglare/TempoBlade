# TempoBlade yol haritası

Güncelleme: 2026-12-02. **Durum: kullanıcı onayladı (2026-12-02); aşama 0 bitti. Aşama 1'i kullanıcı denedi ("Sorunsuz"). Aşama 2'yi kullanıcı denedi ("Sorunsuz"). Aşama 3, 4 ve 5 kodlandı ve izole kopyada test edildi; toplu denemeyi bekliyor.** Kullanıcı kararı (2026-12-02): aşamalar `unity_pull`'a tek tek eklenmez; kullanıcı denemeye hazır olduğunda birikenlerin hepsi birlikte eklenir. Her aşama bir öncekinin onayıyla başlar. Sıra kullanıcının 2026-12-02 yanıtlarına dayanır; "öneri" yazan maddeler asistanın fikridir.

## Kısa sıra

| # | Aşama | Sonunda ne olur | Senden gereken |
|---|---|---|---|
| 0 | Kural ve deneme kopyası | Koruma kuralı netleşir, biten düzeltmeler oynanır | Bitti (kullanıcı denedi: "Sorunsuz") |
| 1 | Kesin düzeltmeler | Tuzak bağı, küçülme, Test Weapon, çift satış | Bitti (kullanıcı denedi: "Sorunsuz") |
| 2 | Büyük temizlik | Sahne kalıntıları, savaş kodu, eski kayıt kodu | Bitti (kullanıcı denedi: "Sorunsuz") |
| 3 | Tehlikeler savunma sistemine | Tuzak ve patlamalar tek kurala bağlanır | Kodlandı; toplu denemede eklenecek |
| 4 | Dükkân, Demirci, İstatistikler | Üç pencere baştan tasarlanır | Kodlandı; toplu denemede eklenecek |
| 5 | Blender 1: dört düşman | Dasher, Caster, Kamikaze, Deadeye | Üretildi; toplu denemede eklenecek |
| 6 | Tempo Etkileri | Önsezi: Tempo geleceği gösterir | Yön seçildi; prototip adım adım |
| 7 | Ödüller ve kapılar | Mühürdarlar: koşu içi armağanlar, olgunluk, Tempo kadar görünen kapı | Kodlandı; deneme bekliyor |
| 8 | Blender 2: kalan üretim | Paket 1 (üç düşman), paket 2 (altı boss) ve paket 3 (beş silah, dilimde) üretildi; kalan: İblis Eli, Hub, odalar | Her paket için taslak ve üretim onayı |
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

## Aşama 2 — Büyük temizlik (bitti, 2026-12-02; kullanıcı denedi: "Sorunsuz")
**Yapılan:**
1. **Sahneler:** Gameplay ve dilim sahnesinden pasif `GameOverPanel`, eski can çubuğu (`HealthBar`, `PlayerHealthUI`; can zaten Tempo sayacında) ve hiçbir şey göstermeyen oda sayacı (`LevelCounter`, `LevelUI`); Hub'dan üç eski stat düğmesi ve `ShopUI`'ın boş metotları kalktı. Silme, sınırlı bir sahne aracıyla yapıldı: silinen nesnelere kalan bağlantı 0.
2. **Tuş yazıları:** Hub'daki "[E]" ipuçları sahnede sabitti; artık atanmış Etkileşim tuşundan yazılır. Ana menünün "Nasıl oynanır" metni ("CTRL - Geri Dash Perk", "Mause" gibi eski bilgiler) kaldırıldı; atanmış tuşlardan kurulur, Esc ile kapanır. Duraklatma ekranı aynı özeti kullanır.
3. **Eski kayıt dönüşümü (v0→v1→v2) ve `LegacyStatRefund` silindi.** v2'den eski kayıt artık taşınmaz: dosya `save.eski-v<N>-<tarih>.json` adıyla yanına alınır, yeni kayıt başlar, Hub'da bildirim çıkar. Bu, eski stat bonuslarını oyuncuya uygulayan `UpgradeConfigSO` koduyla **birlikte** silindi: yalnız dönüşüm silinseydi çok eski bir kayıtta eski bonuslar geri gelirdi. Yükseltme ayarının taban değerleri prefab ile aynıydı (100 can, ×1 hasar, ×1 Tempo); bugünkü kayıtlarda değişiklik yok.
4. **Eski ilerleme kayıt alanları ve türleri** (`bonus*`, `treeProgressions`, `unlockedSkillNodeIds`, `formAffinities`, `axisCommitments`, `coreProgressionState`, `CoreProgressionService`), `SkillTreeTesterSaveStore`, `Room_Test` ve arenası, kullanılmayan cüzdan/milestone yardımcıları silindi. Kaldırılan kayıt alanları yalnız sonraki kayıtlardan düşer.
5. **Ölü savaş kodu:** ajan taramasındaki adaylar bir araçla silindi. Araç her adı yorum ve metinler dışında bütün kodda (oyun, editör, test) aradı; ad yalnız kendi bildiriminde geçiyorsa sildi, yoksa atladı. 194 üye silindi, 15 aday atlandı. İlk yazımda ayrıştırıcı iki dosyada (varsayılan parametreli imzalar) sonraki kullanılan üyeleri de sildi; derleme yakaladı, iki dosya geri alınıp elle düzeltildi, silinen her bildirim hedef listeyle karşılaştırıldı.

**Bu turda yapılmayanlar (bilerek):**
- **Oynanışı değiştirebilecek "orta güvenli" adaylar:** veriyle hep nötr çalışan parry dalları, mermi delme/bölünme yolları, kullanılmayan geliştirici ayarları (`DevCodeParams` ile bağlı), `ParryIdentity`. Silinirlerse davranış ancak bugünkü veriyle aynı kalır; ayrı bir turda, testleriyle.
- Ajanın bir iddiası yanlıştı (oyuncu hasar değiştirici listesinin hiç okunmadığı); o aday dokunulmadı.
- `WeaponSO.upgradeProgression` ve milestone +3/+6 verisi: V1 dondurma listesindeki silah varlıklarında da yazılı; aşama 10'da.
- `SliceScaleGuard`: gerekip gerekmediği ölçülmedi.
- **Karar bekleyen:** 12 referanssız ganimet tablosu (oyun bunlar yerine kod varsayılanını kullanıyor) ve pact iskeleti (kayda ve ödül ağırlığı formülüne bağlı, davranışı yok).
- `Assets` altındaki eski YAML alanları: Unity prefab'ları açınca kendisi temizler; izole kopyada yeniden yazılan 8 prefab dala alındı.

**Test (son kod):** Omurga 421/421 (eski dönüşüm testleri kalktı), savaş 5133/5133. İzole Unity: aşama 1 senaryosu 34/34 (çok eski kayıt kenara alındı; zaten v3 olan kayda dokunulmadı), menüler 120/120, oyun akışı 71/71, odalar 138/138 (bir test odası eksik), dilim 26/26; hata 0, kullanıcı kayıtları aynı. İlk koşudaki üç kırmızı test varsayımıydı (deneme kaydını kullanıcı `unity_pull`'da v3'e geçirmişti). Build, gerçek ekran ve fare denenmedi.
**Deneme kopyası:** `d7b9235` `unity_pull`'a eklendi (100 dosya: 82 değişen, 18 silinen; yeni hâl önce geçici klasörde derlendi, sonra Unity dışı derleme 0 hata). Kopyada Unity'nin kendi eklediği üç varsayılan alan dışında fark yoktu; kayıt adı satırı korundu. Yedek: `D:/TempoBladeStudio/work/main/unity_pull_asama2_oncesi/` (iki kayıt klasörü dahil).

## Aşama 3 — Tehlikeler savunma sistemine (kodlandı, 2026-12-02; deneme kopyasına eklenmeyi bekliyor)
**Neden dışarıda kalmışlardı:** elit saldırılar Nisan'da yazıldı, yeni sistem 29 Kasım'da geldi. O geçişte yakın dövüş ve mermiler taşındı; tuzak ve patlamalar kapsamı küçük tutmak için bilerek bırakıldı (`combat-v3-dalgasi.md`, madde #10). Normal Kamikaze'nin patlaması zaten bağlıydı; dışarıda kalanlar üç elit saldırısıydı (kararsız çekirdek, patlayan mermi, tuzak bağı). "Boss hasarı ayrı yol kullanıyor" iddiası yanlış çıktı: boss aynı yolu kullanıyor.

**Kullanıcı kararı (2026-12-02):** ortak kural kabul; ek olarak bağı kılıçla kesmek (ödülsüz) kabul; "ters fitil" reddedildi.

| Tehlike | Dash | Parry | Kanlı Kabul / Gard |
|---|---|---|---|
| Patlama (kararsız çekirdek, patlayan mermi) | Halkada Dash'e başlayıp dışarı çıkmak kaçınmadır, ödül bir kez | Patlama anında halkadaysan söndürür | Çalışmaz |
| Tuzak bağı | İçinden Dash ile geçilir (kaçınma) | Yok | Yok |
| Tuzak bağı + kılıç | Kılıç savuruşu bağı keser; ödül yok | | |
| Zehir | Değişmedi | Değişmedi | Değişmedi |

Dash'siz halkanın dışında kalmak hasar almaz ama ödül de vermez. Bağ yalnız gerçek temasta yavaşlatır.

**Yapılan:**
1. `ThreatInfo.Hazard`: alan ağırlığında, Kamikaze patlamasıyla aynı bayraklar (Kanlı Kabul, Gard ve takas yok); Parry tehlikeye göre açılır.
2. `ThreatBridge.IssueHazard` / `ResolveHazard`: tehlike tehdidi halkasıyla açılır (Dash başlangıcı Kamikaze fitiliyle aynı yoldan işaretlenir), tek kararla çözülür: dışarıda kaçınma ya da sessiz kapanış; içeride Parry, Dash dokunulmazlığı, yoksa hasar.
3. Kararsız çekirdek patlamadan 0,8 sn önce tehdidi açar; kırılınca küçük halkayla yeniden açar; patlamadan yok olursa tehdit kapanır. Patlayan mermi aynı kuralla.
4. Tuzak bağı: temas bir tehlike tehdididir; oyuncunun kılıç savuruşu bir karede bağı tararsa bağ kesilir (`SweepGeometry`, `BladeSweep.GetSweptBlade`).

**Test (son kod):** derleme 0 hata. Omurga 421/421, savaş 5160/5160 (27 yeni: tehlike bayrakları, tek ödül, kılıç–bağ kesişimi). İzole Unity aşama 3 senaryosu (`-tbStage3`) 9/9, hata 0: patlama hasar verir; patlama anında Parry söndürür (Perfect, ödül bir kez); halkadan Dash ile çıkış kaçınma (ödül bir kez); Dash'siz dışarıda ödül yok; bağda Parry korumaz (hasar + yavaşlama); bağın içinden Dash ile geçiş hasarsız (son an kaçınması); kılıç bağı keser, ödül ve Tempo yok. Gerileme: aşama 1 34/34, menüler 120/120, oyun akışı 71/71, odalar 138/138, dilim 26/26; hata 0, kullanıcı kayıtları aynı.
- İlk koşulardaki kırmızılar testin kurulumuydu: odada sonradan doğan gerçek düşman denemelere karışıyordu; testim son an kaçınmasını saymıyordu.
- **Yan bulgu (düzeltilmedi):** çekirdek oyuncunun gövdesine değecek yerde doğunca Dash izinli olduğu hâlde başlamadı (oyuncu itildi). Oyunda çekirdek ölen elit Kamikaze'nin yerinde doğar; oyuncunun dibinde olabilir. Elitler gerçek odalara gelince (aşama 9) bakılmalı.

**Oyunda ne zaman görülür:** bu üç elit saldırısı bugün gerçek odalarda çıkmıyor; değişiklik oyunda aşama 9'da görünür. Şimdilik yalnız normal Tuzakçı'nın zehri var ve o değişmedi.
**Denenmeyen:** build, gerçek ekran, fare, Kanlı Kabul formunda patlama (hızlı testte kural doğrulandı), patlayan mermi Unity'de (aynı yolu kullanıyor, yalnız derlendi).

## Aşama 4 — Dükkân, Demirci, İstatistikler (kodlandı, 2026-12-02; toplu denemede eklenecek)
**Kullanıcı kararı (2026-12-02):** taslakların üçü de kabul ("Üçü de olur"). Taslak sayfası: `Docs/design/asama4-taslaklar.html` (tarayıcı taslağı).

**Yapılan:**
1. **Ortak çizim katmanı** (`UI/Atelier/AtelierKit.cs`, `AtelierStage.cs`): pencerenin solunda en-boy oranı korunan bir çizim sahnesi (çizgi, daire, halka, elmas, yazı), sağında kaydırılabilir kutu sütunu. Renkler oyunun temasından.
2. **Dükkân · Terazi** (`ShopUI.cs`): Al/Sat sekmesi kalktı. Tezgâhtan seçilen mal sağ kefeye gelir, kesedeki altın sol kefeye akar; heybeden seçilen eşya sol kefeye, tüccarın altını sağa. Denkse işlem olur; denk değilse terazi item tarafına eğilir, ibre kızarır, eksik altın yazar. Adet seçilir; silah tek adet. Stok katmanları: Her gün, Bugün, Özel, Silah rafı. İşlem kutusu sütunun en üstünde. Çatlak Ayna aynen bu pencerede.
3. **Demirci · Kırık hat** (`BlacksmithUI.cs`): silah iki parça; boşluk tutmama ihtimali (yüzdesi ve taban + taş dökümü yazar). Her Tavlama Taşı boşluğa oturur, parçalar yaklaşır; birleşince başarı kesin. "Döv" sonucu servis bir kez belirler, çizim onu oynatır (kaynama ya da geri sekme). Uyandırma kırığı altın rengi; yemin seçimi kutuda, seçili yemin kılıcın yüzüne kazınır. Tutmazsa ne gittiği kırığın altında yazar.
4. **İstatistik · Beden haritası** (`StatsPanel.cs`): can, Tempo (kalpte halka), altın (bu koşudaki dahil), hasar çarpanı, hasar, menzil ve saldırı aralığı kahramanın üstüne iğnelenir. Kılıcın boyu menzil, savuruş yayındaki çentikler saldırı hızı. Hub'da silah rafı: rafta seçilen silahın hayaleti (mor kesik çizgi) elde görünür, farklar yazar; kuşanınca değişen değerler parlar. Oyun içinde raf yok. Heybe listesi altta.
5. **Eski düzenler kalktı:** üç sahnede (Hub, Gameplay, dilim) eski pencerelerin 14 nesne kökü (262 sahne belgesi) ve bileşenlerdeki artık var olmayan alanlar silindi; silinenlere kalan bağlantı 0, sahnelere yeni belge eklenmedi.

**Test (son kod):** derleme 0 hata, editör dışı derleme 0 hata. Omurga 421/421, savaş 5160/5160. İzole Unity yeni aşama 4 senaryosu (`-tbStage4`) 17/17: sekmesiz dükkânda 3 adet alım, 2 adet satış, eksik altında eğik ve kapalı terazi; demircide taş, dövme ve taş harcanması; istatistikte hayalet, kuşanma ve kılıç boyunun menzil oranında değişmesi. Gerileme: aşama 1 36/36 (dükkân testi teraziye göre yeniden yazıldı), menüler 120/120 (üç pencerede Esc), oyun 71/71, odalar 138/138, dilim 26/26; hata 0, kullanıcı kayıtları aynı. Ekran görüntüleri 16:9 ve 16:10.
- İlk koşulardaki iki sorun: yeni dosyaların ilk içe aktarımı 400 sn'yi aştı (zaman aşımı, hata yok); kaydırma maskesi tam saydam olduğu için sağ sütun görünmüyordu (düzeltildi).
**Denenmeyen:** build, gerçek ekran, fareyle tıklama ve tekerlek, Kanlı/Karma form ve yemin seçimi (Efsanevi silah testte yoktu), uyandırma (tavanda silah testte yoktu), çok uzun eşya adları.

**Asistanın ilk fikirleri (taslaktan önce):**
- **Dükkân, terazi:** ürün listesi yerine büyük bir terazi. Altın bir kefede, eşya diğerinde; fiyatı kefenin eğimi gösterir. Silahlar tek rafta durur. Risk: fiyat okumak yavaşlayabilir; yanında sayı da yazılır.
- **Demirci, kırık hattı:** silah yatay bir kırık boyunca parçalara ayrılır. Her parça bir geliştirmedir ve başarı ihtimalini parçaların birbirine yaklaşması anlatır. Risk: ihtimal yanlış okunabilir; yüzde de yazılır.
- **İstatistikler, beden haritası:** sayılar listesi yerine kahraman ve üstüne dağılmış bilgiler. Değişen değer, etkilediği yerde parlar. Risk: az bilgiyle boş durabilir.


## Aşama 5 — Blender 1: dört düşman (üretildi, 2026-12-02; toplu denemede eklenecek)
**Kullanıcı kararı:** taslakların dördü de kabul ("Dördü de olur").

**Üretilen:**
1. Dört gövde tam üretimde (`Art/Generated/Characters/enemy_imp|warlock|skirmisher|marksman`): FBX, dokular, manifest; dördü de karakter denetiminden geçti. Görünen üçgen: 8,7 bin, 8,2 bin, 9,0 bin, 17,7 bin (mevcut gövdeler 15–21 bin). Yatay Göz'ün arbaleti fabrikaya eklenen `crossbow` silah türüyle el soketinde; Kapanan Halka'ya küçük bir pençe eklendi (klip çözücüsü sağ elde silah ister).
2. Katalog ve malzemeler: dilim kurucusu dört türü `CharacterVisualCatalog`'a ekledi; gövde giydirme veriyle çalıştığı için yeni görünüm açıkken bu dört tür oyunda yeni gövdeyi giyer.
3. Klipler (25, hepsi kabul eşiğinde): her türe bekleme, yürüme, koşu, darbe, sendeleme; Kâhin'e büyü (`bolt`) ve ağır büyü (`overcharge`), Yatay Göz'e nişanlı ve kontrol atışı, Kıymık Sırtlı'ya atış. Zamanlama `EnemyMoveLibrary`'den; duruşlar en yakın mevcut düşmanın tarifinden kopyalandı (ilk geçiş).

**Olmayan / ölçülmeyen:**
- **Kapanan Halka'nın fitil klibi** üç denemede kabul eşiğini geçmedi (dirsek sıçraması, dikey savuruş); kural gereği bırakıldı, fitilde ortak set oynar. Başarısız çıktı `work/asama5/basarisiz/`.
- **Fitil büyümesi yeni görünümde hiçbir modelde görünmez:** `Iso3DVisual` kök ölçeğini zaten iptal ediyor (ölçüm: ×1,5 kökte boy ×0,97). Uyarı yerdeki kırmızı çemberle sürüyor. Tasarımdaki kapanan halka bu uyarının yerine geçecek; ayrı iş.
- Kıymık Sırtlı'nın yana atılma ve kaçınma klibi yok (duruş olarak tanımlı hamleler; ortak setle). Performans koşusu yapılmadı; yalnız üçgen sayısı karşılaştırıldı. Pelerin-bacak teması ve köşeli yüzey ayrıca ölçülmedi.

**Test (son kod):** derleme 0 hata. İzole Unity yeni aşama 5 senaryosu (`-tbStage5`) 16/16: dört tür yeni gövdeyi giyer, aynalama boyu değiştirmez. Gerileme: oyun 71/71, odalar 138/138, dilim 26/26, menüler 120/120, aşama 1 36/36, aşama 3 9/9, aşama 4 17/17; hata 0, kullanıcı kayıtları aynı. İlk koşudaki iki kırmızı testin kendisiydi (genişletilen tür listesi ve büyüme beklentisi).

**Taslak notları (tarih sırası):** **Taslaklar** (tarifler `Tools/AssetStudio/specs/characters/enemy_imp|warlock|skirmisher|marksman.json`, `draft: true`; görüntüler `D:/TempoBladeStudio/work/asama5/`, Assets'e bir şey yazılmadı): her birinde mekanik gövdeye bağlı.
- **Kamikaze → Kapanan Halka:** küçük, şiş karınlı imp; obsidyen plakalar arasından öz sızar. Sırtında üstü açık bir halka: fitil yandıkça kapanır, tamamlandığı an patlar.
- **Caster → Başsız Kâhin:** başı yok; kıymık taçlı yakanın içinde havada bir öz küresi. Büyüde küre (başı) fırlar; küre yerinde değilse açıktadır.
- **Dasher → Kıymık Sırtlı:** kodda yana sıçrayan kaçak atıcı. Sırtında yelpaze gibi açılan kıymık boynuzlar mermilerdir; sayısı kalan cephaneyi gösterir. Başta tek kıvrık boynuz, öbür yan kırık kütük.
- **Deadeye → Yatay Göz:** kapalı miğferde tek yatay ışık yarığı; nişan alırken yarık, arbalet kolları ve nişan çizgisi tek çizgide birleşir. Kalça sadağı.
Gösterilen: ön/yan/arka, 4 oyun kamerası açısı, mevcut kliplerle hareket videosu (bu düşmanların kendi klipleri yok; Assassin, Melee ve Warden klipleri kullanıldı). Ölçülmeyen: pelerin-bacak teması, köşeli yüzey sorunu, performans.

Odalardaki 399 düşmanın %37'si yeni gövdeli. Bu paketle oran %84 olur (Dasher 64, Caster 46, Kamikaze 43, Deadeye 36).
1. Mevcut referanslarla (`ds-01`, `ds-02`) dört taslak; yeni ücretli çağrı yok.
2. **Onay kapısı:** taslaklar oyun kamerasından ve hareketli gösterilir.
3. Onaydan sonra üretim: gövde, iskelet, silah, animasyonlar, Unity bağlantısı, vuruş zamanı ve performans kontrolü.

Zorluklar: Kamikaze'nin şişkin gövdesi, Dasher'ın öne eğik duruşu, Deadeye'ın arbaleti, Caster'ın uzun cüppesi. Üretim öncesi kalite işi: Muhafız'daki köşeli yüzey sorunu yeni gövdelerde tekrarlanmamalı.

## Aşama 6 — Tempo Etkileri: Önsezi (yön seçildi, 2026-12-02; ilk adım kodlandı)
**Seçilen yön: Önsezi.** Tempo geleceği gösterir: kademe arttıkça düşmanın az sonraki saldırısı, ineceği yerde yarı saydam bir **hayalet** (darbe anındaki poz ve silah izi) olarak önceden görünür. Kullanıcı "Av Çevrilir"i (kaçan düşman kovalamak sıkıcı olabilir) ve salt Parry'e bağlı görüşü reddetti; her oyun tarzına somut kullanım istedi.
- Hayaletin önden gelişi: T0 yok, T1 0,15 sn, T2 0,3 sn, T3 0,5 sn + hamle zinciri. Hasar ×1 / 1,08 / 1,15 / 1,25 (denge sonra). Kendiliğinden can dolması kalkar.
- Her tarz: **Dash** hayaletin vuruş izinden geçerse düşmanın arkasında çıkar; **çarpışma** hayaletin silahına erken vurursa düşman sendeler; **saldırı** hayaletin yerine pusu vuruşu; **Parry / Kanlı Kabul** zamanlama kolaylığı.
- **Can:** hayaleti doğru okumak (hangi yolla olursa) eşit, az can verir; bir düşman saldırısı en çok bir kez (aşama 3'teki tek ödül kuralı).
- **T3 Kehanet:** bütün zincir görünür; bir hayalet mühürlenirse düşman o hamleyi yapmak zorunda kalır.
- **Yalan söyleyen hayalet yok** (kullanıcı kararı). Düellocu'nun sahte hamlesinde hayalet çıkmaz.
- Kalabalık riski prototipte denenir (eski uyarıyı soldurma ya da yalnız sana yönelenler). Zayıflama hissi şimdilik sorun değil (oyunu yalnız kullanıcı oynuyor); denge ileride.

**Menzil uyarıları (kullanıcı kararı):** saldırı menzili ve dolumu varsayılan olarak **görünmez**. Kalır: baş üstü uyarı barı, boss özel alan şekilleri (hangileri sonra seçilecek), tehlike nesneleri, Yatay Göz'ün nişan çizgisi (kızıl yerine temaya uygun renk), Kamikaze fitil çemberi (kapanan halka gelene kadar). Yeniden açma: Ayarlar > Oynanış > "Saldırı menzillerini göster" (varsayılan kapalı); ileride Önsezi ve perk.

**İlk adım (kodlandı):** `AttackRangeDisplay` (ayar + yalnız testte kalıcı olmayan geçersiz kılma); yer dilimi, dilimdeki zemin konisi ve kanal ışığının uyarı altında sönmesi bu anahtara bağlı; saldırı durumu (bakış, ekran koruması, analiz) aynen yazılır. Nişan çizgisi mor-beyaz, T3'te daha parlak. Sıradaki: hayalet ve Dash'le arkaya geçiş prototipi.
- **Test (son kod):** Omurga 421/421, savaş 5160/5160; izole Unity `-tbStage6` 11/11 (menzil varsayılan gizli, baş üstü uyarı kalır, ayarla açılır, nişan çizgisi tema renginde), dilim 26/26 (dilim testi çizimi ölçtüğü için menzili geçici zorlar), oyun 71/71, odalar 138/138, aşama 3 9/9 (üç koşu); kayıtlar aynı. Testler ayarı yazmaz (editörde PlayerPrefs kullanıcının kendi kaydıdır).
- **Dash hatası düzeltildi (aşama 3 yan bulgusu):** Dash, zaten değilen bir gövdeden uzaklaşırken de engel sayıyordu; düşmana ya da çekirdeğe yaslanmışken kaçılamıyordu. Artık değilen gövdeden uzaklaşan Dash engellenmez; gövdeye doğru Dash eskisi gibi durur (`PlayerController` gövde denetimi). Aşama 3 testindeki aralıklı kırmızı bundandı.

**Prototip 1: hayalet + Dash'le arkaya geçiş (kodlandı, 2026-12-02):** `OnseziSystem`. Ayarlar > Oynanış > "Önsezi (Tempo, deneme)" (varsayılan açık).
- Tempo T1+ iken vuruşuna kademe süresi kadar kalmış yakın dövüş saldırısı önceden görünür: düşmanın yarı saydam mor kopyası saldırı yönüne konur, vuruş izi mor çizilir (menzil ayarı kapalıyken alanı görmenin tek yolu). Süreler (deneme): T1 0,3 sn, T2 0,5 sn, T3 0,8 sn önce. Hayalet vuruşa yaklaştıkça belirginleşir; okunduğunda camgöbeğine döner.
- Hayaletin izinin içindeyken düşmana doğru atılan Dash, düşmanın 1,2 m arkasına yönlenir, gövdelerden geçer, hedefte durur (`PlayerController.PhaseDashTo`); süre, dokunulmazlık ve bekleme aynı. Okumak 3 can verir, aynı saldırı en çok bir kez.
- Henüz yok: çarpışma, pusu vuruşu, Parry/Kanlı Kabul kolaylığı, T3 Kehanet ve mühürleme, menzilli ve alan saldırıları (yalnız yakın dövüş yayı olanlar), kendiliğinden can dolmasının kalkması (T3'te 40/sn hâlâ var), hissiyat (yavaşlama, yankı). Hayalet pozu darbe pozu değil, hayaletin belirdiği anki poz.
- **Test (son kod):** izole Unity `-tbOnsezi` 10/10 (iki koşu): T0'da hayalet yok, T3'te vuruştan ~0,4–0,5 sn önce hayalet ve mor iz, Dash düşmanın 1,0–1,2 m arkasına geçer ve can verir, kapalıyken hiçbir şey çıkmaz. Gerileme (Önsezi açık): oyun 71/71 (üç koşu), dilim 26/26, odalar 138/138, menüler 120/120, aşama 3 9/9, aşama 5 16/16, aşama 6 11/11; Omurga 421, savaş 5160; kayıtlar aynı.
- Yolda bulunan, Önsezi'den bağımsız hata (düzeltildi): yeni görünüm tam bir düşmanın ölümü sırasında kapatılırsa gövdesi 'gösteriliyor' durumunda kalıyordu (aşama 5'ten beri Kamikaze patlamasıyla sık); parçalar zaten gizliydi, yalnız durum iner.

**Prototip 2: her tarzın okuması (kodlandı, 2026-12-02):**
- **Saldırı (pusu / erken çarpışma):** hayaleti görünen düşmana vurmak saldırısını keser (0,5 sn sendeleme; zırhlı ve süper zırhlı hamleler kendi kuralıyla direnir), vuruşa %35 ek hasar ve "ÖNSEZİ" yazısı.
- **Parry, Perfect Parry, Kanlı Kabul:** hayaleti görünen (ya da son 0,25 sn içinde görünmüş) saldırıyı karşılamak okuma sayılır.
- **Can:** her okuma 3 can, saldırı başına bir kez (Dash, saldırı ve savunma aynı ödül). **Önsezi açıkken Tempo kendiliğinden can doldurmaz** (bugünkü T3'te 40/sn kalktı); kapatınca eski hâline döner.
- Henüz yok: Parry penceresinin kolaylaşması (bugün yalnız ödül), T3 Kehanet ve mühürleme, menzilli/alan saldırıları, his efektleri, darbe pozu.
- **Test (son kod):** `-tbOnsezi` 13/13 (saldırı kesme, Parry okuması, pasif can açık +0 / kapalı +31 dahil); gerileme oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı.

**Prototip 3: T3 Kehanet (kodlandı, 2026-12-02):**
- **Zincir:** T3'te hamlesinin devamı olan (`followUpId`) düşmanda ikinci, daha soluk ve daha ileride bir hayalet görünür.
- **Mühür:** Etkileşim tuşu (varsayılan E; savaşta başka işi yok) fareye en yakın görünen hayaleti mühürler: düşman hedefini izlemeyi bırakır (nişan donar) ve sahte hamleyle iptal edemez; hayalet altına döner, "MÜHÜR" yazısı çıkar. Mühürler arası 3 sn bekleme. `EnemyBrain.SealCurrentMove`, `EnemyBrainCore.DropFeint`.
- Henüz yok: mühürün bir bedeli (bugün yalnız bekleme), tuşun ekranda gösterilmesi, zincirin ikiden uzun hamleleri, menzilli saldırılar.
- **Test (son kod):** `-tbOnsezi` 15/15 (zincir hayaleti, mühürde oyuncu 90° yer değiştirince nişan dönüşü 0,0°); gerileme oyun 71, dilim 26, odalar 138, menüler 120, aşama 3/5/6 temiz; Omurga 421, savaş 5160; kayıtlar aynı. Bir koşu boş bellek 8 GB'ın altında kaldığı için beklendi.

**Prototip 4: Parry kolaylığı, mühür bedeli, ipucu, his (kodlandı, 2026-12-02):**
- **Parry kolaylığı:** hayaleti görünen (ya da 0,25 sn önce görünmüş) saldırıda kusursuz Parry ve kusursuz Kanlı Kabul penceresi 0,06 sn uzar (temel 0,06 → 0,12). Perk ekinden ayrıdır, onun 0,03 tavanına sayılmaz. `OnseziSystem.PerfectBonus`.
- **Mühür bedeli:** mühür 6 Tempo harcar. T3 eşiği 90 olduğu için 96'nın altındaysan seni T2'ye düşürür (test: 93 → 87, T2). Risk: neredeyse her mühür T3'ü bitirebilir; değer denemedir.
- **İpucu:** mühür hazırken fareye en yakın mühürlenebilir hayaletin düşmanının üstünde "[E] Mühürle" yazar (tuş ayardan okunur). `OnseziHintView`, kapalıyken çizim yapmaz.
- **His:** bir saldırının hayaleti ilk belirdiğinde oyun 0,07 sn %55 hıza iner; en sık 0,6 sn'de bir; "Vuruş duraklaması" ayarıyla ölçeklenir, ayar 0 ise hiç olmaz.
- Henüz yok: menzilli/alan saldırılarının hayaleti, hayaletin darbe pozu, yankı/ses.

**Prototip 5: menzilli hayalet (kodlandı, 2026-12-02):** `OnseziSystem.Ranged.cs`, `EnemyBrain.TryForeseeShot`.
- **Hayalet mermi:** tek mermili atışta (Kâhin, Yatay Göz) hayalet düşman değil mermidir: atıştan önce namludan çıkar, nişan yolunda gerçek hızıyla uçar ve gerçek merminin kademe penceresi kadar önünden gider; arkasında soluk iz. Yelpaze/halka atışları ve alan saldırıları henüz yok.
- **Dash — atış yolu:** yolun üstündeyken atıcıya doğru Dash, aynı sürede atıcının dibine kadar uzar (en çok normal Dash'in 3 katı; gövdelerden geçer). Test: normal 3,5 m, giden 5,1 m, atıcıya 1,2 m.
- **Saldırı — önceden saptırma:** hayalet mermiye kılıç savurursan gerçek mermi namludan çıkar çıkmaz atıcıya geri döner. Atıcının kendisine vurmak yakın dövüşteki gibi keser.
- **Parry / Kanlı Kabul:** görülen atışın mermisinde (2 sn içinde) kusursuz pencere eki ve okuma. **Mühür:** atıcının nişanını dondurur.
- Kullanıcı kararı (2026-12-02): atış yolu Dash kalır ("Atış yolu yokken gerçekten zorluyor"); denge ileride mermileri hızlandırarak yapılacak.
- Riskler: hayalet mermi küçük ve soluk (ekran görüntüsünde zor seçiliyor); önceden saptırılan merminin tehdit kaydı açık kalıp süresi dolunca kapanıyor (ödül etkisi ölçülmedi).
- **Test (son kod):** `-tbOnsezi` 26/26 (hayalet mermi, önceden saptırma, atış yolu Dash dahil). Gerileme: oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı.

**Prototip 6: alan hayaleti (kodlandı, 2026-12-02; kullanıcı: "Hepsini yap bakalım madem"):** `OnseziSystem.Area.cs`.
- **Krater:** dairesi olan alan tehdidinde (Kapanan Halka fitili, Kararsız Çekirdek, boss sıçraması ve yer vuruşu, Berserker inişi) hayalet darbenin sonrasıdır: ineceği yerde zemin önceden kırık, mor, çatlaklı görünür; gerçek şekil ve büyüklükte. Bu saldırılarda düşmanın yakın dövüş hayaleti çıkmaz.
- **Kendi hayaletin:** krater bulunduğun yeri kapsıyorsa olduğun yerde yere yığılmış mor bir sen belirir; çıkınca kaybolur.
- **Gedik (saldırı, T2+):** darbe inerken (savuruşun darbe anı ±0,15 sn) kraterin içinden savurursan darbe sana işlemez, kraterde kılıç yönünde 70°'lik boşluk açılır. Krater başına tek deneme.
- **Merkez (Dash):** darbe anında Dash'le kraterin ortasındaysan (yarıçapın %35'i, en az 0,6 m; Dash sürüyor ya da 0,3 sn önce bitti) hasar yok; sıradaki savuruşun 2,4 m'lik alan dalgası olur (4 sn içinde).
- **Yutma (Kanlı Kabul):** görülen alan darbesi Kanlı Kabul penceresine gelirse hasarın yarısı Tempo'ya döner.
- **Mühür (T3):** boss sıçramasının iniş noktası olduğu yere çivilenir.
- **Boşluk izleri:** boss mermi halkası ve yelpazesinde mermiler değil aralarındaki güvenli boşluklar mor çizgi olur.
- Can: gedik, merkez, yutma alan saldırısı başına bir kez okuma. Düz kaçmak can vermez.
- Riskler: gedik iyi oyuncuda alan saldırılarını önemsizleştirebilir; kendi hayaletin görüntüde küçük bir mor leke kalıyor (figür seçilmiyor); boşluk izleri mermi yolu sanılabilir; krater + fitil çemberi kalabalık.
- **Test (son kod):** `-tbOnsezi` krater, kendi hayaletin, gedik (can 100→100), merkez, dalga, boss halkasında boşluk izi geçti. Ölçülmedi: yutma (Kanlı Kabul formu testte açılmadı), sıçrama mührü ve boss krateri (test boss'u sıçramadı), elde his. `-tbOnsezi` 36/36 (iki koşu). Gerileme: oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı. Aşama 5 testinde bir kez Kamikaze bekleme süresinde patladı (ölçüm rastlantısı); test düşmanları çağırır çağırmaz durduracak şekilde düzeltildi, 16/16.

**Prototip 7: darbe pozu ve yankı (kodlandı, 2026-12-02; kullanıcı: "İkisi birden"):** `OnseziSound.cs`.
- **Darbe pozu:** yakın dövüş hayaleti artık düşmanın vuruş anındaki pozunu gösterir: hayalet kurulurken uyarılı saldırının klibi darbe anına örneklenir (`EnemyAnimatorDriver.ForeseenClip`), yeni gövde aynı kareye eşitlenir, kopyalanır; Animator aynı karenin sonunda kendi pozunu geri yazar (görünen düşman değişmez). Test: poz kayması 0,107 m.
- **Yankı:** sesler kodla üretilir (dosya/servis yok), ana ses ayarına uyar. Hayalet belirince gelecek saldırının sesi önceden: yakın dövüşte ters savuruş, menzillide yükselen ince ses, alanda yükselen boğukluk. **Çakışma:** okunmamış saldırı hayaletin üstüne indiğinde hayalet kısa parlar ve cam gibi tık. **Okuma sesleri:** arkaya Dash/atış yolu, kesme, savunma ve yutma, önceden saptırma (ters çan), gedik, merkez, mühür; her biri ayrı.
- Riskler: ses sık çalabilir (kalabalık odada yankı üst üste); çan sesleri oyunun ses dünyasına uymayabilir; vuruş anı yanlış işaretli klipte hayalet yanlış pozu gösterir (her düşman ayrıca kontrol edilmedi).
- **Test (son kod):** `-tbOnsezi` darbe pozu, seslerin genliği, yankı/çakışma/okuma sesleri geçti. Ölçülmedi: seslerin kulağa nasıl geldiği (yalnız genlik ve çalınma sayısı ölçüldü), her düşmanın darbe pozu tek tek. Oyun kamerasında darbe pozlu hayalet mor bir bulut gibi görünüyor; pozun farkı ekran görüntüsünde gözle zor seçiliyor. `-tbOnsezi` 41/41 (iki koşu; T3 hayalet sayımındaki ölçüm yarışı düzeltildi). Gerileme: oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı.
- **Test (son kod):** `-tbOnsezi` 20/20 (yavaşlama, Parry penceresi eki, mühür ipucu hedefi, mühür bedeli dahil). Ölçülmedi: ipucu yazısının ekranda çizimi (test kopyasında OnGUI çizimi yakalanmadı; yalnız hedef seçimi doğrulandı), yavaşlamanın elde hissi. Gerileme: oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı.

### Önceki not (düşünme aşaması)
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

## Aşama 7 — Ödüller ve kapılar: Mühürdarlar (kodlandı, 2026-12-03)
**Kullanıcı kararları (2026-12-03):** asistanın ilk önerisi (kılıç hattına çatlak yerleştirme, okuma rengi, dövüşle artan nadirlik) değişti: ödüller "Hades mantığı mini bir God Bounty sistemi gibi", yalnız koşu içi; "doğrudan 6'lı" değil, "nadirlikle beraber artacak"; "runda ne kadar iyiysen o kadar iyi ödül gelsin mantığı olmasın"; "Tempo ne kadar görürse o kadar" kapı fikri kalır; "Doğrudan full kodla ya bu turda hepsini". 174 perklik yetenek ağacı kalıcıdır; Mühürdar armağanları ondan ayrıdır.

- **Mühürdarlar:** kapı mühürlerini vuran dört varlık; her birinin şekli ve adı var (renk yardımcı): **Çatlak Saat** (kum saati; zaman ve Tempo), **Kızıl Örs** (örs; ağırlık, gard kırma, sarsıntı), **Yankı Korosu** (üç halka; tekrar), **Dipsiz Kuyu** (iç içe daire; çekim ve alan). Her birinin dört armağanı, ayrıca iki ikiz mühür (**Dün**: Saat + Koro, **Ağır Kuyu**: Örs + Kuyu). Metinler `SealBoonCatalog`.
- **Damarlar:** armağanın çekirdeği var; nadirlik arttıkça yeni davranış eklenir: Sıradan çekirdek, Nadir +1, Destansı +2, Efsane +3 damar. Aynı armağan tekrar gelirse bir kademe güçlenir.
- **Nadirlik — olgunluk:** bir Mühürdar'ın kapısını görüp başka kapıyı seçersen onun sonraki teklifi bir kademe nadir gelir (en çok 3); ondan armağan alınca sıfırlanır. Küçük taban zar: %17 Nadir, %3 Destansı. Dövüş başarısına bağlı değil.
- **Kapı türleri:** Mühür (armağan), Derinleştirme (sahip olunan armağana damar), Altın, Nefes (can ya da maks can), Ön-Tempo (sonraki odaya T2'de girersin, ilk 15 sn Önsezi +0,2 sn). Her odada en az bir Mühür; Mühürdar aynı odada tekrar etmez. Eski "+hasar" ve sıfırlanan Tempo kazanımı ödülleri kaldırıldı (sınıf, varlık ve sahne listesi).
- **Tempo ne kadar görürse:** oda bittiğindeki kademe kapının uzaktan görünüşünü belirler: T0 yalnız tür ve genel mühür işareti, T1 Mühürdar ve işareti, T2 armağan, T3 nadirlik ve "elit olası" (sonraki odada elit dönüşümü açıksa). Kapıya 2,6 m yaklaşınca tam kart (ad, Mühürdar, nadirlik, damarlar) her kademede.
- **Akış:** ödül, kapının açtığı oda temizlenince verilir (mevcut kural); armağan kartı 4 sn görünür; oyun durunca sağda armağanlar ve olgunluk listelenir. Armağanlar perk kancalarına "ek davranış" olarak bağlanır (`PerkHooks.SetExtraBehaviours`); yeni koşuda silinir. Önsezi kapalıyken Erken Çan çıkmaz.
- Kodlanırken değişen ayrıntılar (tasarım metnine göre): Asılı An'ın 3. damarı düşman yavaşlatma yerine Önsezi +0,3 sn; Örs Dönüşü'nün 3. damarı "itiş sırasında gelen saldırılar da Parry" yerine "sonraki ilk darbe yarıya iner"; Koro Kalkanı'nın 3. damarı "Kanlı Kabul bedelsiz" yerine "halka varken Tempo düşmez"; Kuyu Ağzı'nın 3. damarı "alan darbesini geri fırlatır" yerine "kuyudaki düşmanlar %30 fazla hasar"; Ufuk'un 3. damarı "hayaletsiz saldıramaz" yerine "çekilenler 0,6 sn sersemler"; Erken Çan'ın 3. damarı "mühür Tempo harcamaz". Dükkân/Demirci odası kapısı yok (oda türü eksik).
- Riskler: 18 armağan birlikte çok güçlü olabilir (denge yok); çekim ve sarsıntılar kalabalık odada karmaşık görünebilir; olgunluk beklemeyi fazla ödüllendirebilir; kapı yazıları arayüz çizimi olduğu için test görüntüsüne düşmüyor.
- **Test:** `-tbMuhur`: katalog ve damar sayısı, kapı teklifleri, T0/T3 görüş metni ve işareti, yakın kart, olgunluk, ödül akışı, Derinleştirme, ikiz mühür, Ön-Tempo, 18 armağanın her biri (Dash ve üçlü kombo gerçek girdiyle; Parry, bitirici, öldürme, gard kırma ve Kanlı Kabul oyunun olay yoluyla), yeni koşuda sıfırlama. Ölçülmedi: kapı yazılarının ekranda görünüşü, denge ve elde his. Sonuç: `-tbMuhur` 41/41; gerileme Önsezi 41, oyun 71, dilim 26, odalar 138, menüler 120, aşama 1/3/4/5/6 36/9/17/16/11; Omurga 421, savaş 5160; kayıtlar aynı.

## Aşama 8 — Blender 2: kalan üretim
Her paket ayrı taslak ve üretim onayı ister. Öneri sırası:
1. **Kalan üç düşman:** Trapper, Resonator, WardenLinker (odalardaki 11 tür tamamlanır).
2. **Altı boss:** bugün aynı eski modeli paylaşıyorlar; her birine ayrı gövde ve hamle görünümü.
3. **Silahlar** (paket 3, dilimde üretildi): bugün 3 türde 4 silah vardı. Kalanlar: mızrak, katana, tırpan, savaş çekici, çift kılıç; ayrıca İblis Eli form silahı.
4. **Hub'ın yeni çevresi** (paket 4, "Duran Saniye", üretildi).
5. **Oda çeşitliliği:** 17 oda verisi yeni görünümde aynı yeri kullanıyor. Farklı arenalar ve kapı yerleşimleri gerekir.
6. **Berserker (Vahşi) ve Colossus (Dev):** veri ve prefab'ları git'e alındı (kullanıcı kararı 2026-12-03: "Commit'leyelim ve daha sonra modellerini vb. de tasarlamak için ileride detaylandırılacak olarak not alalım"). 29 Kasım'da `CombatOverhaulSetup` menüsüyle üretilmişlerdi, o zamandan beri izlenmeyen dosya olarak korunuyordu; koruma kuralı kaldırıldı. Kodları (`EnemyBerserker`, `EnemyColossus`, Combat V3 öfke kuralı) var ama hiçbir oda onları çıkarmıyor. İleride ayrıntılandırılacak: kimlik ve ad, V2 gövde ve klipler (aşama 5/8 hattıyla), hangi odalarda ve hangi Tempo'da çıkacakları, Dev'in bölgesel zırhının görünüşü.

### Paket 1 — kalan üç düşman (üretildi, 2026-12-03; toplu denemede eklenecek)
**Kullanıcı kararları:** taslak için "Üçünü de üret", üretim için "Üçünü üret". Tasarımlar asistanın önerisi.
- **Trapper → Dikişçi** (`enemy_stitcher`): kırık yıldızın çatlaklarını diken terzi. Yüzü üç çapraz dikişle kapatılmış yüksük başlı, ince uzun gövde; sırtında ortası ışıklı iplik, uçları altın bir makara; elinde balçaksız uzun iğne (fabrikaya `needle` silah türü eklendi: sap ucunda altın iğne deliği).
- **Resonator → Çatlak Çan** (`enemy_bell`): geniş, kısa çan cüppe, bacak görünmez; baş yerine diyapazon; göğüste ışıklı dikey çatlak ve ondan çıkan halkalar; elinde çan tokmağı. Gardsız, zırhsız. Başsız Kâhin'den (uzun, dar) siluetle ayrılır.
- **WardenLinker → Kilit Yüzlü** (`enemy_lockface`): kapüşon içinde yüz yerine ışıklı anahtar deliği; göğüste zincir bantlar ve kafesli fener-kalp; uzun palto, kolda sarmal zincir. Bağ çizgisi oyundaki mevcut görselle sürer.
- Gövdeler tam üretimde ve karakter denetiminden geçti; üçgen 10,6 bin, 9,7 bin, 15,7 bin. Taslak sonrası düzeltmeler: makara dik ve altın uçlu (ilk hâli hoparlör gibi okunuyordu), yüz dikişleri yüksüğün dışına alındı, çan kumaşı sertleştirildi (yürürken çarşaf gibi açılıyordu), göğüs halkaları gövdeye yaklaştırıldı, fener büyütüldü.
- **Klipler (20, hepsi kabul eşiğinde):** her türe bekleme, yürüme, koşu, darbe, sendeleme (duruşlar Suikastçı / Düellocu / Piyade tariflerinden). Saldırılar: Dikişçi iplik bağı (`tether`, atış), Çan ses patlaması (`sound_burst`, dönüş; kaynak Piyade soldan sağa savuruşu), Tempo bozan alan (büyü), toplanma (atış); Kilit Yüzlü bağ kurma (atış). Zamanlama `EnemyMoveLibrary` ve düşman kodundan.
- Beceri ve büyü klipleri kimliksizdir: oyun bu olaylarda klibi kimliksiz arar (`PlayUntelegraphed`), kimlikli klip orada eşleşmez. İlk üretimde bu yüzden dördü bulunmuyordu; test yakaladı, düzeltildi. Muhafız çağrısının animasyon olayı yok.
- Dilim kurucusunun sahne/ortam/ayar dosyalarına yazdığı değişiklikler alınmadı; yalnız gövde, klip, malzeme, set ve iki katalog alındı. Klip kataloğu aşama 5 kliplerini de içermiyordu, artık içeriyor.
- **Ölçülmeyen:** pelerin-bacak teması (aşama 5'teki gibi ölçülemedi), çan cüppesinin kendi yürüyüşünde açılması (yalnız Piyade yürüyüşüyle bakıldı), performans, elde his.
- **Test:** `-tbStage8`: üç tür yeni gövdeyi giyer, kendi V2 duruşları (4/4), beceri/büyü/dönüş klipleri sette bulunur, aynalama boyu değiştirmez.

### Paket 2 — altı boss (üretildi, 2026-12-03; toplu denemede eklenecek)
**Kullanıcı kararları:** "Paket 2 olsun"; Yankı'nın ilk hâli ("Kaymış Baskı") garip bulundu, yeniden yapıldı; Heroine ve Demon King'in Art Bible referansındaki kadar gösterişli olması istendi ("Dev boy olma şartı yok ... görünüş olarak kalitesini hissettirsinler"). Tasarımlar asistanın önerisi.
- **Büyük Şeytan** (`boss_greatdemon`, `Enemy_Boss`): kaya gövde, gövdede ve kollarda ışıklı faylar, omuzlarda kristal kümeleri, boynuzlara geçmiş zincir halkaları, göğüste açık pranga ve çapraz zincir kuşak. Silahı tek dev halkada biten zincir.
- **Yankı → Boş Kalıp** (`boss_echo`): boşluk gövde üzerine rastgele dizilmiş kare zırh karoları; bazılarının alt kenarı ışıklı. Kafası Büyük Şeytan'ın kalıbı ama boşluk renginde. Yankı, Şeytan'ın içi boş kopyası gibi okunur.
- **Demon King** (`boss_demonking`, ds-04 referansı): ince uzun obsidyen zırh, faylarından mor ışık; boynuzlar başın üstünde altın bir taç halkasına bağlanır, halkada sekiz dışa dönük diken. Yere kadar yıldızlı boşluk pelerini, omuzlarda sivri apoletler, kemik ve şarap şeritler. Elinde asa: tepesinde taç halkasının küçüğü (ilk taslakta silahsızdı; klip üreticisi savuruş çizgisini sağ eldeki silahtan aldığı için asa eklendi).
- **Heroine** (`boss_heroine`, ds-04 referansı): gümüş zırh, uzun düz beyaz saç, camgöbeği gözler ve yüz yarası (kahramanla karışmasın diye). Sırtında yırtık şarap pelerin, önü açık kemik cüppe, başın arkasında altın mühür halesi (dört büyük, dört küçük yıldız ışını), göğüste mor ışıklı mühür. 1,4 m kutsal kılıç.
- **Reddedilen Yarı: İblis / İnsan** (`boss_mirror_demon`, `boss_mirror_human`): kahramanın gövdesi, ters renklerle; yüz yerine düz ayna plakası, etrafında dönen boşluk kırıkları. İki form kahramanın form parçalarını taşır. Kılıç sağ elde (ilk taslakta solaktı; savuruş klipleri sağ ele göre).
- Gövdeler tam üretimde ve karakter denetiminden geçti. Üçgen: Büyük Şeytan 14,9 bin, Boş Kalıp 18,8 bin, Demon King 11,5 bin, Heroine 29,2 bin, Ayna İblis 36,2 bin, Ayna İnsan 36,9 bin. Üçü boss bütçesinin (25-40 bin) altında; yüzeyler düz yüzlü olduğu için şimdilik eksik görünmüyor.
- **Gövde seçimi:** altı boss aynı `EnemyBoss` sınıfını ve aynı prefab'ı paylaşır. Katalog artık önce düşman verisinin adına bakar (`Enemy_DemonKing` → DemonKing), yoksa sınıf adına (`CharacterVisualCatalogSO.EnemyFor`). Yeni gövde açılan türler listesine `EnemyBoss` eklendi.
- **Klipler (66, hepsi kabul eşiğinde):** her boss'a bekleme, yürüme, koşu, darbe, sendeleme; Demon King, Heroine ve Ayna İnsan'a ayrıca gard. Saldırılar hareket türüne göre: sağdan sola, soldan sağa, yukarıdan, saplama, yere vuruş; Büyük Şeytan, Boş Kalıp ve Ayna İnsan'a büyü. Boss saldırı kimlikleri çok çeşitli olduğu için (combo, echo_chain, riposte...) klipler kimliksizdir; set hareket türünden bulur. Ağır boss'lar Muhafız duruşunda, kılıçlılar Düellocu duruşunda.
- Üretimde yakalanan: kaynak saldırının ayak yerleri dar Piyade duruşundaydı, boss geniş durunca klip başında iki ayak birden havada kalıyordu; ayak yerleri boss'un duruşuna taşınıyor. Muhafız yere vuruşu kısa silah içindir, uzun kılıcı kaldıramadı; kılıçlılarda Düellocu'nun dikey inişi kullanılıyor. Düellocu saplaması boss boyunda uç hızı tepesini bir kare erken veriyordu; Piyade saplaması kullanılıyor.
- **Ölçülmeyen:** pelerin ve şeritlerin hareket içinde bacağa değmesi, Demon King pelerininin koşuda açılması, oyun kamerasında okunurluk ve boss'ların kendi profilleriyle (faz, çağırma, yankı) birlikte görünüşü, performans, elde his. Klipler boss'a özel değil, mevcut düşman hareketlerinin boss boyuna uyarlanması; boss'a özgü hamle görünümü sonraki iştir.
- **Test:** `-tbStage8b`: altı boss aynı prefab'tan kendi verisiyle doğar; her biri kendi gövdesini giyer (altısı farklı), kendi V2 duruşları (4/4), her saldırı hareketi (ve büyü) herhangi bir boss kimliğiyle kendi klibini bulur. İzole Unity'de 34/34; gerileme (aşama 8, Mühür, Önsezi, oyun, dilim, odalar, menüler, aşama 1/3/4/5/6) temiz, kayıtlar aynı.

### Paket 3 — beş silah (üretildi, 2026-12-03; yalnız dilimde)
**Kullanıcı kararları:** "Paket 3: silahlar"; hareket taslağından önce ikiz kılıç ve tırpanın daha gösterişli olması ve mızrağın savuruş değil saplama yapması istendi; hareket üretimi için "Evet, hareketlerle"; taslak sayfalarına onay. Mızrak genel olarak kısa göründü; kullanıcı bunun sonra çözülmesini kabul etti. Tasarımlar asistanın önerisi. İblis Eli form silahı bu pakette yok.
- **Mızrak → Önden Giden** (`spear_onden_giden`): obsidyen kristal uç, gövdeden bir ışık boşluğu kadar önde asılı. Erişim 1,10 m.
- **Katana → Son Çınlama** (`katana_son_cinlama`): hafif eğik obsidyen bıçak, sırtında ışık aralığıyla ayrılmış cam yankı bıçağı. Erişim 0,87 m.
- **Tırpan → Kalan İplik** (`scythe_kalan_iplik`): üç parçaya kırık hilal ağız, parçaları dikiş gibi geçen ışıklı iplik tutar.
- **Savaş çekici → Çöken Yıldız** (`warhammer_coken_yildiz`): altın bantlı obsidyen baş, çatlaklarından mor ışık, çevresinde başa çekilen kıymıklar.
- **Çift kılıç → Birbirini Arayan** (`dualswords_birbirini_arayan`): boyuna yarılmış tek kılıcın iki yarısı; biri mor, biri camgöbeği.
- **Klipler (47, hepsi kabul eşiğinde):** 35 duruş (her türe bekleme, koşu, depar, hızlı depar, atılma, darbe, gard) ve 12 saldırı. Mızrak yalnız saplar (üç kombo adımı da saplama). Katana orta gardda bekler; sağdan sola, soldan sağa ve saplama. Tırpan iki geniş yay ve 300 dereceye yakın dönüş. Çekiçte büyük kılıç savuruşunun ağır kopyası ve yere vuruş. Çift kılıç iki bıçakla saplama ve iki yön savuruş. Soldan sağa savuruşlar kol yerine gövde dönüşüyle yapılır.
- **Çözücü düzeltmesi:** iki elli tutuşta sol el hedefi tutuş noktasının yalnız eksen bileşenini kullanıyordu; başı eksen dışında olan silahlarda (tırpan, çekiç) sabit tutuş hatası veriyordu. Sol el artık tam tutuş noktasına gider; eksen üzerindeki silahlarda sonuç değişmez (büyük kılıç yeniden denendi).
- **Oyuna bağlantı:** yeni silahlar yalnız dilimin silah listesinde. Ortak kataloğa ve `WeaponDatabase`'e eklenmedi; köprü her biri için `Generated/Weapon_Gen_<id>` silah verisi kurar (şablonu farklı türdense kombo adımları boşaltılır, oyun türün varsayılan kombosunu kullanır) ve yalnız dilim kataloğuna giriş açar.
- **Bilinen sınırlar:** mızrak saplaması önden zayıf okunur; tırpan dönüşü tam tur değil büyük yay; çift kılıç saplamasında bıçaklar birleşmez, paralel saplar (aradaki boşluk 0,24 m). Silahların kendi efekt profili var ama içi boş (tür profilini miras alır).
- **Elde etme (geçici, kullanıcı kararı 2026-12-03):** asıl yollar sonra belirlenecek. Şimdilik beşi de dükkânın silah rafında, her biri 1 altın; `WeaponDatabase`'e eklendi. Satın alınan silah kayıttaki silah listesine girer; Hub'da I (İstatistikler) panelinin silah rafından seçilip kuşanılır, kuşanılan silah kayda yazılır ve oyunda kayıttan gelir. Silah verileri V1 klasörüne değil `ScriptableObjects/Weapons/GeneratedV2/` altına yazılır. Değerler (hasar, menzil, saldırı aralığı) başlangıç kılıcından; denge yapılmadı.
- **Efekt profilleri (altyapı):** her yeni türe (`spear`, `katana`, `scythe`, `warhammer`, `dualswords`) ve her silaha (`onden_giden`, `son_cinlama`, `kalan_iplik`, `coken_yildiz`, `birbirini_arayan`) kendi profili açıldı (`Tools/AssetStudio/specs/vfx/`). Silah profili şimdilik tür profilini, tür profili varsayılanı aynen miras alır; efektler sonra bu dosyalara yazılacak. Oyunda her silah kendi profilini seçer.
- **Ölçülmeyen:** oyun kamerasında okunurluk, elde his, denge (silah değerleri şablondan), performans.
- **Test:** dilim denemesi (`-tbSlicePlay`): her silah kendi duruşlarını ve tür saldırı kliplerini seçer (`turKlibiSeciliyor`), mızrak her kombo adımında saplar (`mizrakHerAdimdaSaplar`). Tam dilim denemesi 242 denetimden 239: yeni silahların hepsi geçti (silah, duruş, tür klibi, V2 saldırı klibi, kombo adımları). Kalan üç hata yeni silahlardan değil: büyük kılıçta ikinci kombo adımı başlamıyor (aşama 10'daki kapanan pencere kusuru, pencere açıkken basış alınmıyor) ve zemin titremesi ölçümünde bir parça ölçülemedi. Gerileme: derleme 0 hata, Omurga 421, savaş 5160; aşama 8b, 8, Önsezi, oyun, dilim, odalar, menüler, aşama 1/3/4/5/6 temiz, kayıtlar aynı. Mühür testinde Kuyu Ağzı yeni setlerle düşüyordu: hedef önceki adımın ölmekte olan gövdelerinin üstünde doğuyor, fizik onu kuyudan dışarı itiyordu. Test gövdeler kaybolana dek bekleyecek şekilde düzeltildi; iki koşuda 41/41.

### Paket 4 — Hub "Duran Saniye" (üretildi, 2026-12-03; yalnız editörde, F8)
**Kullanıcı kararları:** fikre onay ve kalıcı kural: "görüntü kalitesi bakımından savaş odalarıyla aynı temada olsun unutma bunu hiçbir zaman" (her yeni çevre savaş odalarının kitiyle, ışığıyla ve kalitesiyle aynı olmalı); üretim için "Evet, üret". Tasarım asistanın önerisi.
- **Fikir:** Hub, yıldızın kırıldığı anın donmuş hâli. Patlamanın merkezi arkada bir ışık yarığı; çevresinde havada asılı kalmış taş ve kristal parçaları. İstasyonlar bu donmuş anın içine kurulmuş: kalbin yarısı altın yarısı karanlık Nabız Çanı, Mühür Taşları, kristal alevli Demirci ocağı, Dükkân tezgâhı. Oyuncu ön taraftaki pusula yıldızında doğar; ana menüye dönüş ön kenardaki basamak halkasıdır.
- **Görünüş:** savaş odalarıyla aynı `astral_gothic` kiti, aynı zemin gölgelendiricisi ve ayarlar (kontrast, yansıma, sis, ön plan dalları). Yeni modüller: patlama merkezi, dört istasyon, üç donmuş levha, kristal kıymık. 263 örnek, yaklaşık 294 bin üçgen, 13 ışık, 110 hareketli parça. Zemin malzemesi Hub için ayrı bir kopya (`M_EnvFloor_hub_duran_saniye`): dilimin zemin malzemesi ve ortamı değişmedi.
- **Oyuna bağlantı:** sahne dosyası değişmedi. Hub açılınca (F8 açıksa) yeni ortam kurulur; eski arena ve istasyonların eski modelleri çizilmez, altı etkileşim ve doğuş noktası yeni istasyonların ön kenarına taşınır, eski duvarlar yerine yürünebilir alan ve istasyon engelleri çarpışır. Kapanınca hepsi eski yerine döner. Etkileşimler, dükkân/demirci akışı ve kayıt değişmedi.
- **Kamera:** eski Hub tek ekrana sığıyordu, kamerası sabitti (takipsiz Cinemachine). Yeni ortam 28 m genişliğinde; açıkken kameraya savaş sahnesindeki takip (aynı ölü bölge ve sönümleme) eklenir, kapanınca kaldırılır. Açı sakin açı (30°).
- **Donmuş an canlıdır:** her gün (kayıttaki `dayIndex`) parçalar merkezden biraz uzaklaşır, 30. günde 1,2 m. İnsan kalbi uyanmışsa (`humanHeartAwakened`) çanın altın yarısına sıcak bir ışık düşer, insan heykelinin ışığı güçlenir. Koşu başlarken an yaklaşık 1 saniyede çözülür: parçalar savrulur, yarık parlar, sonra sahne geçişi olur; ikinci basış ikinci koşu başlatmaz.
- **Üretimde değişen:** taslakta Nabız Çanı yıldızla patlama merkezinin arasında, orta eksendeydi. Oyunda çan ve kemeri, merkeze yürüyen oyuncuyu tamamen örtüyordu. Çan sağa, yarıktan Dükkân'a giden altın kanalın üstüne taşındı (kanal yarıktan çana, çandan Dükkân'a akar); yıldızdan yarığa giden yol açık. Ön kenarda kırık korkuluk yerine alçak kırık parapet (ilki ön planı 1,40 m kapatıyordu).
- **Bilinen sınırlar:** sağ taraf (çan, tezgâh, ağaç, heykel) soldan kalabalık. Çözülme anı merkez kadrajdayken okunuyor, uzaktan zayıf. Çan kemeri arkasındaki küçük bir alanı yine örter (varılacak bir yer değil). Yalnız editörde ve F8 ile; oyunun yapısı (build) eski Hub'ı gösterir.
- **Ölçülmeyen:** performans (294 bin üçgen; savaş odası bütçesine yakın), elde his, uzun oturumda gün ilerlemesinin fark edilirliği.
- **Test:** `-tbHub` (68 denetim): kapalıyken eski Hub aynen; F8 ile yeni ortam, eski arena ve duvarlar kapalı, zemin kırpması, sakin açı, astral ayarlar aynen; altı istasyon taşındı ve her birine yürünerek yetişilir, kamera her birini gösterir; dükkân yeni tezgâhta E ile açılır; sağ duvar, ön kenar ve çanın içi geçilmez; kamera yürüyüşü izler; F8 kapalı her şeyi geri verir (istasyonlar, duvarlar, arena, doğuş, kamera); 30. gün ve uyanmış kalp; çözülme başlar, sürerken Hub'da kalınır, en az 0,9 sn sonra tek koşu başlar.
- **Gerileme:** derleme 0 hata, Omurga 421, savaş 5160; aşama 8c, 8b, 8, oyun, menüler, odalar (139), aşama 1/3/4/5/6, Önsezi, dilim, Mühür temiz, kullanıcı kayıtları her koşuda aynı. Odalar testi artık Hub'ın kendi ortamıyla açılmasını ve savaş odasının iz bırakmamasını denetler (eskiden "Hub'da kapalı" beklerdi). Mühür testinde Kuyu Ağzı ara sıra düşüyordu (bu paketten bağımsız): hedef gerçek bir yakın dövüşçü (`EnemyMelee`) ve bazen kuyunun çekiminden hızlı yürüyerek yer değiştiriyordu. Hedef ölçüm boyunca sersemletiliyor; dört koşuda 41/41.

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

Tehlike kuralı 2026-12-02'de karara bağlandı (aşama 3). Pencere taslakları, loot/pact içeriği ve üretim paketleri kendi aşamalarında sorulur.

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
