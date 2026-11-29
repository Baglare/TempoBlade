# Combat Overhaul dalgası 2

Güncelleme: 2026-11-29. Dal: `feature/combat-overhaul-2` (`feature/combat-overhaul` üstünden), paket başına commit, push yok.

İlk dalganın belgesi: [combat-overhaul-dalgasi.md](combat-overhaul-dalgasi.md). Tasarım kaynağı: [skill-tree-ve-combat-overhaul-v1.1.md](skill-tree-ve-combat-overhaul-v1.1.md).

**Durum:** kodlandı. Unity'nin derleyicisiyle 0 hata, konsol denemeleri geçiyor (bölüm 7). **Hiçbir şey Unity'de oynanmadı.** İlk dalga da oynanmadan üstüne kuruldu.

## 1. Kullanıcı kararı (2026-11-29)

İlk dalga bitince bir sonraki dalgaya onay beklemeden geçilsin. Kapsamı asistan belirledi ve bildirdi: yeni model, klip ya da yeni tasarım kararı gerektirmeyen "kapsam dışı" maddeler.

## 2. Kalan 12 uzmanlaşma (60 perk)

174 perk'in **171'i çalışıyor**. Pasif kalan üçü (D28, P29, H11) gizli tuzak ve yoldaş gerektiriyor.

İlk sayılar [perk-sayi-taslagi-gemini-2.md](perk-sayi-taslagi-gemini-2.md) taslağından; fiilen uygulanan değerler `PerkRegistry.Guard.cs` ve `PerkRegistry.Edge.cs` içinde.

| Dal | Nasıl çalışıyor (özet) |
|---|---|
| **Hayalet** (Dash) | Gerçek kaçınma, Dash'in başladığı yerde suret bırakır; henüz taahhüt etmemiş düşman saldırıları surete nişan alabilir (normal düşman her zaman, elit %50, boss asla). Dash'e yeniden basınca surete dönülür; yeni dokunulmazlık yok. Ustalıkta üç suret. |
| **Yarık** (Dash) | Dash iz bırakır; izdeki düşman konumlanırken yavaşlar. İzlerin kesişimi çekim noktası olur; ağır düşman ve boss çekilmez, denge baskısı alır. Üç izin kapattığı bölge çöker. |
| **Düellocu** (Parry) | Kusursuz Parry, düşmanın bir yanında açıklık açar (hangi yan: nişanın yattığı taraf). Beklenirse bir sonraki saldırının uyarısı belirginleşir (zamanlama aynı). Açıklıktan vurmak aynı saldırının kısa süre yeniden seçilmesini engeller. Üç farklı saldırıya karşılık zayıflık verir. İblis'te tetikleyici Kanlı Kabul ve çarpışma. |
| **Ayna** (Parry) | Kusursuz Parry mermiyi saklar (yakın dövüşte enerji parçası üretir); her saldırı bir tanesini salar. Farklı kaynaklar birleşir. Saklanan mermi gelen mermiyi durdurabilir. Ustalıkta beş kapasite ve salvo. |
| **Muhafız** (İnsan) | Gerçek saldırıyı karşılamak o noktada tek bir Sığınak açar (%25 hasar azaltma, üst üste binmez). İlk ağır darbede ek koruma ve savrulmama. Ustalık: Sığınak içindeki ölümcül darbede hayatta kalma, run başına bir kez. |
| **Arındırıcı** (İnsan) | Kalp tetiklenmesi hareket kilidi ve yavaşlatmayı temizler. Gard kırma, düşmanın dış güçlendirmesini (Rally, koruyucu bağ) keser ve bir süre geri almasını engeller. Ustalık: biriken enerjiyle zincirleme arındırma dalgası; bossta denge hasarı. |
| **Bestekâr** (Cadence) | Vurgu'nun son notası sonraki kalıbın başı olur. Hub'da alternatif nota dizisi seçilir (Kalıp Defteri). Tek yanlış nota bağışlanır, Vurgu zayıf çıkar. Ustalık: Hub'da üç kalıp sıraya dizilir, sırayla ve isabetle icra edilirse son Vurgu güçlenir. |
| **Rezonans** (Cadence) | Es adımı sonraki jetona küçük güç taşır. Kusursuz savunma halka yönünü çevirir. Uyumlu art arda jetonlar birleşik etki verir. Ustalık: tam turda gerçekten ateşlenen jetonlara göre sonuç. |
| **Taşkın** (Overdrive) | Azami Tempo üstündeki geçerli kazanç taşkın enerjisine döner; enerji arttıkça verilen ve alınan hasar artar, iyileşme azalır. R ile tahliye. Ustalık: **T4**, R basılı tutularak girilir; 7 sn, gerçek darbe bitirir ve Tempo'yu 55'e indirir, 25 sn kilit. |
| **Tahakküm** (Overdrive) | Yüksek Tempo'da oyuncunun çevresinde baskı alanı; içindeki düşmanın denge yenilenmesi yavaşlar, küçük düşmanlar karar vermeden önce duraksayabilir. Gard kırma baskıyı yayar (zincir yok). Ustalık: T3 sürdükçe alan genişler, direktör bir saldırgan eksik gönderir. |
| **Yutucu** (İblis) | Gardı kırıp karşı vuruş indirince düşmanın özü alınır; taşınırken tipe özgü özellik, F ile tüketilince anlık etki. İki farklı öz taşınır; ustalıkta F basılı tutularak melez güce birleşir. |
| **Başkalaşım** (İblis) | İblis eylemleri üç aileden (savunma, saldırı, hareket) enerji biriktirir; baskın aile dönüşümü belirler (histerezisli, titremez). Kemik Kabuk kontrol direnci, Yırtıcı Uzuvlar gerçek erişim artışı, Gölge Damarları geçiş hızı verir. Ustalık: İlkel İblis. |

### T4 hakkında

T4, `TempoManager`'daki 40 / 70 / 90 tablosuna eklenen yeni bir eşik **değil**; T3'ün üstünde geçici bir durumdur (`TempoManager.Tier4Active`, `EffectiveTierIndex`). Hasar ×1,3, denge ×1,4, alınan hasar ×1,25, toparlanma ×0,8, hazırlık yalnız ×0,92 (taban korunur). Kılıç sayacı ve bıçak parlaması T4'ü gösterir; neon efektleri T3'te kalır. Yeni müzik yok.

### Yetenek tuşları (uzmanlaşmaya göre)

| Tuş | Hazne | Taşkın | Kan Ayini | Yutucu | Başkalaşım |
|---|---|---|---|---|---|
| R kısa | Rezervi boşalt | Tahliye | | | |
| R uzun | İkinci Zirve | T4 | | | |
| F kısa | | | Kan Adağı | Özü sindir | İlkel İblis |
| F uzun | | | Kızıl Ahit | Özleri birleştir | |

## 3. Geçici içerik: kullanıcının gözden geçirmesi gerekenler

Belge yalnız örnek verdiği için bu tablolar asistan ve alt ajan tasarımıdır. Kodda "geçici" olarak işaretli; veri olarak `EdgeRules` dosyalarında durur ve kolayca değiştirilir.

### Öz tablosu (Yutucu)

| Düşman | Taşınırken | Tüketilince |
|---|---|---|
| Melee | Denge hasarı +%12 | Sonraki vuruş denge ×1,5 |
| Duelist | Kendi Parry ya da çarpışmandan sonraki ilk vuruş gard kırar (8 sn) | Parry beklemesinin %50'si iade |
| Warden | Ağır sendeleme ×0,6 | 3 sn %30 hasar azaltma |
| Assassin | Son anda kaçınma, saldıranın sonraki izlemesini 0,25 sn keser | Dash beklemesinin %60'ı iade |
| Dasher | Hareket +%8 | Dash beklemesi alt sınıra kadar iade |
| Deadeye | Parry penceresi +%12 | Sonraki saldırı erişimi +0,5 |
| Caster | Sonraki çarpışma 7 m koni dalga atar | 4,5 m darbe |
| Kamikaze | Hasar +%12, alınan hasar +%8 | 3,5 m patlama |
| Trapper | Vurgu yakındakileri yavaşlatır | 3 sn hareket +%15 |
| Resonator | Kalp jetonu gücü +%15 | 3 sn Tempo düşüşü durur |
| WardenLinker | %10 hasar azaltma | 8 can |
| Berserker | Can çalma ×1,3, hasar +%6 | 12 can |
| Colossus | Savrulma ×0,6, denge +%8 | Sonraki vuruş denge ×1,8 |
| Boss, 1. evre | Hasar +%12, denge +%12 | 10 can, sonraki vuruş denge ×1,25 |
| Boss, 2. evre | Hasar +%10, %10 hasar azaltma | 3 sn %25 hasar azaltma |

Aileler: **Siper** (Warden, WardenLinker, Colossus), **Kılıç** (Melee, Duelist, Berserker), **Çevik** (Assassin, Dasher, Kamikaze), **Gizem** (Caster, Deadeye, Trapper, Resonator), **Hükümdar** (boss evreleri).

### Melez tablosu (Tanrıların Sofrası)

| Çift | Melez |
|---|---|
| Siper + Kılıç | Demir Pençe: hasar +%20, %15 azaltma, karşı vuruş gard kırar |
| Siper + Çevik | Gölge Kalkan: hareket +%10, son anda kaçınma 2 sn %25 azaltma |
| Siper + Gizem | Mühür Duvarı: %20 azaltma, çarpışma dalga atar |
| Kılıç + Çevik | Kan Rüzgârı: hasar +%15, can çalma ×1,2, kaçınma izlemeyi keser |
| Kılıç + Gizem | Yarık Ses: denge +%20, Vurgu hilal dalga atar |
| Çevik + Gizem | Fısıltı Ağı: hareket +%10, Vurgu yakındakileri yavaşlatır |
| Aynı aileden iki tip | Yoğun Öz: hasar +%10, denge +%10, %10 azaltma |
| Hükümdar + herhangi | Taç: hasar +%20, denge +%20, %15 azaltma ve öbür ailenin imzası |

İki boss evresinin özü de birleşir (Taç); tekli boss yolu budur.

### Diğer geçici içerikler

- **Armoni (C16):** 10 satırlık uyumlu jeton çifti tablosu.
- **Prizma (P16):** 3×3 mermi birleşim tablosu.
- **Çift Yorum (C07):** alternatif kalıplar kural tabanlı üretilir (aynı uzunluk, V ile biter, en az bir nota farklı, başka kalıbın kopyası değil, zorluk ağırlığı orijinalden düşük değil). İki notalı ortak kalıplar alternatif almaz.
- **Başkalaşım bedeni:** mevcut kahraman modelinin kemiklerine eklenen basit parçalar ve renk tonu (`VFX/Visual3D/HeroMutationPlaceholder.cs`). Kemik eksenleri tahmini. Erişim artışı gerçektir ve vuruş yayına yansır. Asıl beden işi sanat dalgasına kalır.

## 4. Bütün düşmanlar ortak beyinde

Dasher, Deadeye, Kamikaze, WardenLinker, Warden'ın berserk kipi ve bosslar artık `EnemyBrain` üzerinde. Uyarlayıcı kalmadı; perk'lerin düşman tarafı etkileri (suret, duraksama, yavaşlatma, izleme kesme) hepsinde geçerli.

- **Dasher:** vuruşu yutan %45'lik zar kalktı. Yerine görünür bir sıyrılma hamlesi var: yalnız oyuncunun saldırısı hazırlık evresindeyken seçilir, bekleme süresi 2,4 sn, kendi saldırısı sırasında yapılmaz.
- **WardenLinker:** canlı çağrı sınırı eklendi (linker başına 1, oda başına 2).
- **Deadeye:** kontrol atışı artık uyarısız değil (0,3 sn hazırlık). Nişan çizgisi izleme sınırını gösterir, sonra kilitlenir.
- **Kamikaze:** fitilin ilk yarısında sersemletilirse söner (eskiden sersemken de patlıyordu).
- **Warden berserk hücumu:** 0,4 sn uyarı kazandı; yönü ve mesafesi taahhütte sabitlenir (eskiden her kare yeniden nişan alıyordu).
- **Bosslar:** hamle listesi `BossProfileSO`'dan kurulur; altı profil asset'i değişmedi. Çok adımlı hamlelerin her adımı kendi uyarısını ve tehdit kimliğini alır. Yer vuruşu ve sıçrama yalnız kaçınılır; atılmalar çarpışılır; kombo sonu ağırdır. Vuruş başına 0,1 sn'lik eski irkilme kalktı (art arda vurarak bossu kilitlemek mümkündü). Gövde temas hasarı kalktı; kombo ve zincir vuruşları kılıç savuruşu.
- **Düello karşılaşması:** normal odanın ilk dalgasında, iki oda temizlendikten sonra %8 olasılıkla (ya da oda listeye yazılmışsa her zaman) tek bir elit düşman (Duelist, Warden, Berserker ya da Assassin; can ×1,25) gelir. Dalganın altını ona yazılır.

## 5. XP, Çapraz Nabız, Gizli Sinerjiler

**Yeni XP kaynakları:** tehlikeli alandan kaçınma (Dash 15), kaçış sonrası karşı saldırı (Dash 6), Kanlı Kabul sonrası karşılık (Parry 14), ritim vuruşunu kaçırma (İnsan −2; yalnız gerçek bir düşmana inen vuruşta), Dash ile tuzağa yakalanma (Dash −3), düşman müdahalesiyle zincir kaybı (İblis −3). Riposte otomatik olduğu ve ıskalanamadığı için "başarısız Riposte" cezası yok. İmza ve yoldaş kaynakları yok (sistemleri yok).

**Oynanışı değiştiren yan etki:** İblis zinciri artık yenen her gerçek darbede kopar. İkinci ıskayla kombo sıfırlanması ise artık ceza değil, nötr bir olgudur.

**Çapraz Nabız:** iki kalp de açıkken, 1,2 sn içinde iki kalbin doğal tetiklenmesi küçük bir ortak etki verir. 6 sn bekleme; Tempo ya da XP üretmez.

| | İblis saldırı jetonu | İblis iyileşme jetonu | İblis tempo jetonu |
|---|---|---|---|
| İnsan savunma (Duruş, Okuma) | Sarsıntı: hedefe %5 denge | Kabuk: 3 sn %8 azaltma | Kabuk |
| İnsan iyileşme (Nefes) | Kan Bağı: %2,5 can | yok | yok |
| İnsan tempo (Soğukkanlılık) | Sükûnet: 1,5 sn Tempo düşüşü durur | yok | yok |

Boş hücreler bilinçli: iyileşme ya da Tempo döngüsü oluşmasın.

**Gizli Sinerjiler** (iki dalın da Büyük ya da Ustalık perk'i etkinken çalışır; ilk tetiklenişte keşfedilir, kayda yazılır, mühür seçici ekranında listelenir):

| Sinerji | Tetik | Etki |
|---|---|---|
| Kırık Yansıma (Hayalet + Ayna) | Hayalet Takası'ndan sonra 1,5 sn içinde salınan Ayna mermisi | Boşaltılan noktadan ateşlenir, hasar ×1,15 |
| Mekânsal Çarpışma (Yarık + Çelik) | Çekim noktasının içinde kaybedilmemiş çarpışma | Nokta tüketilir, merkezinde denge dalgası |
| Saf Yansıma (Ayna + Arındırıcı) | Güçlendirilmiş bir düşmanın mermisini savuşturup geri yansıtmak | İsabet ettiği hedefin dış güçlendirmesini keser |
| Yabancı Ritim (Yutucu + Rezonans) | Taşınan özün ailesiyle uyumlu İblis jetonu ateşlenince | Aileye göre küçük etki |
| Saklı İrade (Hazne + Azim) | İrade harcanınca | 4 rezerv harcar, o darbenin Tempo kaybını yarıya indirir |

## 6. Kapsam dışı kalanlar

Kullanıcı kararı ya da asset gerektirdiği için girilmedi:

- Başkalaşım'ın gerçek bedeni (model).
- Yemin kataloğu, İmza, yoldaş sistemi, diğer altı silahın içeriği: belgede yalnız örnekleri var.
- Ayna boss'un kalıcı hafızası (mevcut Savaş Okuyucu kullanımı sürüyor).
- 174 illüstrasyon, 90 ön izleme, animasyon üretim hattı, eşli animasyonlar, kamera yenilemesi, kontrolcü desteği.
- D28, P29, H11 perk'leri.

## 7. Doğrulama

```bash
bash Tools/compile-check.sh
bash Tools/OverhaulHarness/run.sh
bash Tools/OmurgaHarness/run.sh
```

Son sayılar (2026-11-29, oynanış öncesi denetimden sonra): derleme iki birimde 0 hata; `OverhaulHarness` 3188/3188; `OmurgaHarness` 432/432.

İnceleme: Codex (gpt-6.2-sol, salt okunur) bu dalgada iki tur inceledi, 29 bulgu; hepsi düzeltildi ve denemeleri eklendi (iki dalgada toplam beş tur, 69 bulgu). En önemlileri: Ayna'nın ikincil mermilerinin birincil ödül üretmesi, hasar azaltmalarının %75 tavanını aşması, gecikmeli boss vuruşunun sahte adımının düşük kare hızında gerçek hasar vermesi, kesilen hamlenin ertelenmiş darbesinin inmesi, atılma yönünün taahhütten sonra değişmesi, Kamikaze'nin alan dışından Parry ödülü vermesi. Gemini Neon (gemini-4-neon-high) 60 perk için sayı taslağı yazdı.

**Çalıştırılmayan:** Unity Play Mode, derleme (build), gerçek `JsonUtility` ile kayıt gidiş-dönüşü, kare sırası, bütün görsel ve işitsel sonuçlar.

## 8. İlk oynamada bakılacak riskler (ajan raporlarından)

- **Bosslar:** en çok değişen yer. Sıçramada takılma ya da kısa düşme; kombo vuruşlarının yana kaçan oyuncuyu ıskalaması; gecikmeli vuruşun "aldatmaca" yerine "takılma" gibi okunması; gard duruşunda karşı vuruşun ilk bloktan hemen sonra gelmesi; bossun artık hiç irkilmemesi.
- **Dasher'ın sıyrılması** yavaş silahlara karşı "önceden biliyor" gibi görünebilir.
- **Hayalet Takası** istenen bir Dash'i yutabilir.
- **Ayna** her saldırıda mermi saldığı için beşe ulaşmak pasif oyunu teşvik edebilir.
- ~~**Suret + Yarık çekimi**~~ geçersiz madde: Hayalet ve Yarık aynı Dash ağacının birbirini dışlayan uzmanlaşmalarıdır; ikisinin Büyük ve Ustalık perk'leri aynı anda etkin olamaz (satın alma, yükleme doğrulaması ve denemelerle korunur). Yarık ile alınabilen D13 Hafif Suret bir Yan perk'tir; hedef alınabilen suret üretmez.
- **T4 + Aşırı Isınma** birlikte hasarı yaklaşık 1,7 katına çıkarır (alınan hasarı da).
- **Bestekâr** perk'leri birlikte Vurgu'ları ucuzlatabilir.
- **Gard kıran özler** (Duelist özü, Demir Pençe) Duelist ve Warden dövüşlerini önemsizleştirebilir.
- **Kanlı Kabul + karşı vuruş** İblis formunda Parry ağacını hızlı besler (her seferinde 14 XP).
- **Saf Yansıma** nadiren tetiklenebilir (Resonator ile menzilli düşman aynı odada olmalı).

## 8b. Beşinci inceleme turu kararları (9b7a45e incelemesi)

- **Sahte hamle** (bossun gecikmeli vuruşu, Düellocu aldatmacası) artık durum makinesinde zamanlı: iptal anı geçildiyse, aynı karede taahhüt anı da geçilmiş olsa önce iptal gelir. Hiçbir kare hızında sahte adım vurmaz; asıl `delayed_strike` kendi tam uyarısıyla gelir.
- **Kesilen hamlenin ertelenmiş takas darbesi düşer** (faz geçişi, sersemleme, parry tepkisi, ölüm). Sonuç: normal düşmanın vuruşu takas penceresindeyken oyuncunun darbesi onu sendeletirse düşmanın darbesi inmez (oyuncu takası kazanır). Süper zırhlı taahhütlü hamle sendelemediği için onun darbesi iner.
- **Boss halkası ve yelpazesi:** hazırlıkta tek hamle kaydı açılır. Her mermi ayrı kaçınılır ve ayrı saptırılır, ayrı hasar verir; ama hepsi hamlenin kökünü paylaşır: bir yelpazenin ilk savunma başarısı birincil olgu (ödül), sonrakiler ikincil olgu (ödülsüz). Hamle verisi `parryable = false` derse prefab ne derse desin mermi saptırılamaz; varsayılan veri saptırmaya izin verir (eski davranış korunur).
- **Uçan boss mermileri:** sersemlemede uçmaya devam eder, boss ölünce ve faz geçişinde söner.
- **Gard duruşu** yana geçilebilen bir duruştur: görünen bakış ve gard yayı ikisi de taahhütte donan nişandan gelir; duruş boyunca oyuncuyu izlemez.
- **Alan dışına Dash ile çıkış** kaçınmadır (Dash 15 XP, `AreaDodge`): Dash'e alanın içinde başlayıp darbe inerken dışarıda olmak. Baştan beri dışarıda durmak ya da yürüyerek çıkmak ödül vermez.
- **Dash ile tuzağa yakalanma** cezası yakalanma anında, tuzak teması başına bir kez karar verilir; zehir vuruşları ve sonraki Dash'ler ceza üretmez.
- **Perk davranışları yeni run'da yeniden kurulur** (`PerkBehaviour.OnRunStarted`): önceki run'ın bekleme ve kilit damgaları taşınmaz.
- **WardenLinker çağrısı sınırlı:** bağcı başına 1, odada 2 canlı çağrılmış muhafız (prefab ayarı).

## 8c. Oynanış testi öncesi denetim (2026-11-29)

- **Savunulabilirlik çizelgesi** (`Enemy/Brain/StrikeFairness.cs`): yeni bir yakın dövüş saldırısı, son ve planlı darbelerle birlikte hata yapmayan, perk'siz bir oyuncunun Dash ve Parry (İblis'te Kanlı Kabul) ile hepsine cevap verebildiği ana kadar **başlamayı** erteler. Uyarı, etkin evre, bekleme, hasar ve menzil değişmez. Zincir baş hamlede birlikte planlanır; tek başına savunulamayan zincirin (İblis'te 5–6 vuruşluk boss zincirleri) kalan adımları sıraları gelince sorulur. Model oyuncunun o anki bekleme süresini okumaz: boşa giden Parry cezalı kalır. Yürüyerek kaçma ve çarpışma modele girmez (ek seçenektir).
- **Geçmiş seçim:** inmiş (ya da tuşuna basılmış olabilecek) darbelerde oyuncunun seçebileceği her geçerli cevaptan sonra devam savunulabilir olmalıdır; henüz cevaplanmamış darbelerde tek plan yeter. Bu darbelerde 0,05 sn kare kayması payı istenir. 2,5 sn bekleyen saldırı ve yarım kalmış dizi önceliklidir.
- **Benzetim** (`PrePlayAuditTests.cs`, 3 form × 3 oda × 40 tohum × 40 sn; hata yapmayan ama geri dönemeyen oyuncu): savunulamayan darbe her senaryoda 0. Kuralsız karışık odada formsuz 1.215, İnsan 1.193, İblis 643. Saldırı sayısı karışık odada %8–11, boss + üç destekçide yaklaşık %28–40 azalıyor. En uzun bekleme 5,5 sn. İblis'te boss + destekçide zincir içi duraksama 2,8 sn'ye çıkabiliyor; boss dizisi 3 sn'de düşer. Benzetim hareketi, menzili ve mermileri içermez.
- **Sınırları:** mermiler girmez (uçuş süresi belirsiz, uzak saldırganlar sıra beklemez); darbe anı etkin evrenin başı sayılır, uzun atılmalarda gerçek temas daha geç olabilir; durdurulamaz Kamikaze zincir fitili beklemez ama darbesi yazılır.
- **Parry bağlamı:** kodda Parry hiçbir zaman "normal" bağlamda başlamaz; Odaklanmış, Geçişli ya da Birleşiktir. Sayılar değişmedi.
- **Tahakküm:** saldırgan sınırı en az 1 kalır. Azaltma yüzünden bütün yerleri muaf saldırganlar (boss, uzak) doldurursa 2,5 sn bekleyen düşman için perk'siz sınır geçerlidir.
- **Zincir muafiyeti:** kira tutarken zincire devam eden muaf düşman (Deadeye'ın yankı atışı) artık bütçeye takılmaz.
- **Perk kalıntısı:** perk seti yeniden kurulunca bekletilen bekleme iadesi silinir; başka kayıt aynı perk'lerle yüklense de davranışlar yeniden kurulur.
- **XP:** belge ve kod yorumundaki 5, 15 ve 20. seviye toplamları düzeltildi (formül değişmedi); yüklemede seviye ve XP uzlaştırılır.
- **Görüş hattı:** öndeki düşmanın gövdesi arkadakinin (bossun da) yakın dövüşünü artık kesmez; yakın dövüş kararını yalnız sabit engel (duvar, dekor) keser. Mermi eskisi gibi açık görüş ister (`UtilityBrain.SightAllows`, `EnemyLineOfSightUtility.HasSolidLineOfSight`). Süre, hasar ve menzil değişmedi.
- **Boss çağırması:** çağrılan düşman yalnız odanın içinde doğar (bossa kadar arada sabit engel yok, gövde duvara girmeden sığıyor). Önce eski rastgele nokta, olmazsa aynı 2–3,2 birimlik halkadaki sabit noktalar denenir (`SummonPlacement`). Hiç yer yoksa hamle seçilmez; doğmayan düşman çağırma sınırından yer harcamaz. Sayı, sınır ve bekleme değişmedi.
- **NeonScreen:** shader `_MainTex` bildirmiyordu; sprite'sız `Image` bu dokuyu okuduğu için hata veriyordu. Özellik eklendi, efekt dokuyu kullanmaz ve çizim kodu değişmedi.
- **İzole Play Mode ölçümü** (3 form × 4 düzen × 30 sn, tek koşu; oyuncu yürümez, canı doldurulur, oda yoğunluğu düşman sayısını azaltır): kural açıkken dokuz boss senaryosunda bossun toplam saldırısı 88'den 149'a çıktı; düzeltmeden önce 0'a düşen senaryolar vardı, sonra her birinde 15–18. Savunma planı olmayan 3 sn'lik pencere kural kapalıyken 9, açıkken 0. Beklerken düşen boss dizisi görülmedi. Konumlar koşudan koşuya değiştiği için sayılar denge ölçüsü değildir.
- **İlk oynamada bakılacak:** kalabalıkta ve destekçili bosslarda tempo fazla düşüyor mu, İblis'te uzun boss zincirlerinin sonu duraksıyor ya da kayboluyor mu?

## 9. Ek test maddeleri

İlk dalganın 29 maddelik listesine ek:

30. Bir boss dövüşü baştan sona: her hamlenin uyarısı var mı, uyarıdan sonra yön değiştiriyor mu, evre geçişinde takılıyor mu, öldükten sonra oda temizleniyor mu?
31. Dasher'a vurmaya çalış: sıyrılması görünür ve adil mi?
32. Kamikaze'yi fitilin başında sersemlet: sönüyor mu?
33. Bir Dash dalı (Hayalet): suret çıkıyor, düşman ona saldırıyor, Dash'e yeniden basınca dönülüyor mu? İstemeden dönüş oluyor mu?
34. Taşkın: Tempo doluyken taşkın çubuğu sayacın ucundan uzuyor mu; R ile tahliye, R basılı tutunca T4; darbe yiyince T4 bitiyor mu?
35. Yutucu: gard kır, karşı vuruş indir; öz geliyor mu, F ile tüketiliyor, iki özle F basılı tutunca birleşiyor mu?
36. Başkalaşım: yer tutucu parçalar kabul edilebilir mi, erişim artışı vuruş yayıyla uyuşuyor mu?
37. Kalıp Defteri (Hub, K): Bestekâr alınmışken alternatif kalıp ve üçlü beste seçilebiliyor, kaydediliyor mu?
38. İki kalp de açıkken Parry + ardından vuruş: "ÇAPRAZ NABIZ" yazısı çıkıyor mu?
39. Bir sinerji çifti (ör. Hazne + Azim) alınmışken tetikle: "GİZLİ SİNERJİ KEŞFEDİLDİ" çıkıyor, mühür ekranındaki listeye giriyor mu?
40. Birkaç oda oyna: arada tek elitli "DÜELLO" dalgası geliyor mu?
