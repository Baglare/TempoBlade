# Ekonomi, koşu süresi ve kalan K kabulleri: ölçüm özeti (2026-12-14)

> Bu belge **ölçüm** içindir. Ekonomi değeri, oran ya da denge değiştirilmedi (S05). Dört kaynak ayrı etiketlidir: **simülasyon** (Unity'siz, varsayımlı oyuncu), **otomasyon** (Play Mode, oyuncu pasif, düşman tek hamlede ölür), **pasif oyuncu** ve **insan oynanışı**. İnsan oynanışı bu belgeyi yazan ajan tarafından üretilemez: "ölçülmedi, elle oturum gerekir" (bölüm 5).
> Play Mode senaryosu (`-tbMKEkonomi`) 2026-12-14 izole Unity kopyasında çalıştırıldı: **95/95 satır geçti**. Sonuçlar bölüm 4.4; insan oynanışı ölçülmedi (bölüm 5).

## 1. Simülasyon (Tools/EkonomiOlcum)

Komut: `bash Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25` (bu belgenin sayıları). Ek duyarlılık: `--tohum 100 --kosu 20` çıktısı `sim-100x20/` altında.
Çıktı: `Docs/design/olcum-verileri/k30-k33/` (güncel 200×25 çalıştırma; `git diff` ile 12-09 kaydıyla karşılaştırılabilir).

### 1.1 Simülasyon hâlâ güncel koddan mı besleniyor

- Gerçek saf kaynaklar yolla derlenir (kopyalanmaz); `veri_cevir.py` her çalıştırmada varlık YAML'ını yeniden okur. Derleme 0 hata, tekrarlanabilirlik denetimi 21/21 `AYNI`, farklı tohum kümesi `FARKLI`.
- **12-09 kaydıyla karşılaştırma:** 21 senaryodan 20'si bayt bayt aynı sonuç verdi. Tek fark **Dikilitaş (Büyük Kılıç) senaryosu**: `Weapon_Gen_greatsword_dikilitas.asset` 12-09 sonrası (`601389e0`, K53 ekonomi düzeltmesi) değişti. Eski kayıttaki "Mitik 200/200 · 6/7/8. koşu" sonucu o eski anormal maliyet/şans verisinin ürünüydü; güncel veriyle Mitik **200/200 · koşu 9/16/20,6** (`erisim-egrisi.csv`). Eski Dikilitaş satırını kullanma.
- Simülasyonun **ayna** kısımları (Unity'ye bağlı yapıştırıcı akış: `EncounterDensityLayer.BuildRoomPlan/ApplyToWave/TryDuel`, `EliteSpawnLayer.ApplyConversion`, `RouteEnemySubstitution`, `SealBoonRun.RollOffer`, `GoldRewardSO.GrantReward`, `WeaponSO.GetUpgradeCost/GetSuccessRate`, `RouteFlow` oda sırası) elle yazılmış kopyadır ve derleyici onları denetlemez. Bu dosyaların son commit'i 12-09 (`137e1b2a`, `601389e0`, `71db7b55`); 12-09'dan sonra yalnız `6aa68b37` (Developer Mode) Core/Managers altına dokundu ve ekonomi mantığına dokunmadı. Çalışma ağacında bu dosyalarda değişiklik yok. **Sonuç: aynalar bugünkü koda göre güncel (kanıt: commit tarihleri), ama satır satır yeniden doğrulanmadı.**

### 1.2 Ödül ajanının sonraki değişiklikleri simülasyonu nasıl etkiler

Girdiler ve yeniden koşturma gereği:

| Değişiklik (rewards ajanı) | Simülasyonda nerede | Gerek |
|---|---|---|
| Yoldaş öldürmelerinin tam öldürme ödülü vermesi | Simülasyonda yoldaş yok; her öldürme oyuncunun (varsayım V3/V10). Kill XP `SkillXpLedger` (gerçek kaynak), kademe ≥ T2 | Gerçek `SkillXpLedger.cs`/`KillCredit.cs` derlenir; kural dosyası değişirse `run.sh` yeniden koşturulmalı. Yoldaşın **dahil olacağı öldürme sayısı** (V10: 4/8/30/45 isabet) simülasyonda modellenmez, sayılar yoldaş katkısını görmez |
| Oyuncu dolaylı öldürmesinin öldürme Tempo'su vermesi | `TempoEconomy.cs`, `KillCredit.cs` derlenir; savunma Tempo'su (`DefenseBudget`) V10'a bağlı | `TempoEconomy/KillCredit/CombatCoreRules` değiştiyse yeniden koş. Kill Tempo'su kademe dağılımını (V3, varsayım) değiştirir; V3 simülasyonda sabit olduğu için etkisi **görünmez** (Play'de otomasyon + elle ölçülür) |
| Altın/ganimet kuralları (`EnemyBase.Die`, `LootDefaults`, `LootBehaviourTracker`) | Altın: ayna (`Program.cs` EnemyBase 585-589 atfı); ganimet: gerçek `LootRoller/LootDefaults` | Bu dosyalar değişirse hem yeniden koş hem `Program.cs` aynası elle güncelle |

Yeniden koşturma komutu: `bash Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25` (~3 dk, Unity'siz).

### 1.3 Sayılar (simülasyon; V1-V14 varsayımlarıyla, insan ölçümü değil; ayrıntı `Docs/design/k30-k33-ekonomi-olcumu-2026-12-09.md`)

| Konu | Simülasyon sonucu | Kaynak dosya |
|---|---|---|
| Süre (sadece `RunLayout.Estimate` formül sabiti, ölçüm değil) | 19 odalık koşu usta ≈ 30,7 dk, yeni oyuncu ≈ 54,8 dk; ortak bölümün 11 odası usta 16, yeni 30 dk | `oda-egrisi-kosu1.csv` (`dakika_usta/yeni`) |
| Altın (öldürme, 1. koşu, 19 oda) | p50 3693 (p10 3343, p90 4120); yoğunluktan bağımsız. Kapı altını varsayıma (V7) bağlı | `kosu-egrisi.csv` |
| Toplam XP (temel, 1. koşu) | p50 ≈ 11 474 (V10 en belirleyici varsayım, mutlak değer gerçek değildir) | `kosu-egrisi.csv` |
| Silah seviyesi (Otomatik·karma·Starter) | 1. koşu sonu p50 5; 2. koşu 6; **5. koşudan itibaren p50 +8**; 25. koşuda p50 +8, p90 +11 | `kosu-egrisi.csv` |
| +8 sonrası ilerleme | Duraklama nedeni: tür malzemesi dükkânda yok / altın yetmez / Uyanış Özü yok (`kaynak-sayimlari.csv` `demirci_durus`). Starter için en sık: tür malzemesi (Kıvılcım Çeliği) dükkânda yok | `kaynak-sayimlari.csv` |
| Efsanevi + Yemin (Starter) | koşu p10/p50/p90 = 4/5/7; ~92-215 dk usta | `erisim-egrisi.csv` |
| Mitik (Starter) | 25 koşuda yalnız 31/200 ulaştı | `erisim-egrisi.csv` |
| **Düello sıklığı** | **0,07/koşu**; yalnız `Room_07` (ortak bölümün 10. odası). Kural: şans 0,08, en az 2 temizlenmiş oda, yalnız ilk dalga | `oda-egrisi-kosu1.csv` (10. oda `duello`), rapor A6 |
| **Doğum Pençesi tür malzemesi** | **Ham Demir** (`ItemIds.TypeMaterialFor`: `DemonHand` ve `Unknown` varsayılan dalı `HamDemir`; sekiz silah türü kendi malzemesini alır, `DemonHand` tablo dışı) | `ItemIds.cs:36-50`; sim: Doğum Pençesi senaryosunda `ham_demir_stok = tur_malzemesi_stok` |
| Doğum Pençesi seviye (25 koşu) | 1. koşu 5; 5. koşu +8 (p50); 25. koşu p90 +15 | `kosu-egrisi.csv` |
| Overdrive/T2 öldürme XP'si | Kural: `Kill` XP'si **yalnız Overdrive'a ve yalnız kademe ≥ T2'de** (`SkillXpLedger.cs:135`), dolaylı öldürme de `Kill` sayılır (`KillCredit.cs:110-113`). Simülasyon bunu kademe dağılımı varsayımıyla (V3: öldürme anında T0-T3) uygular; **gerçek kademe dağılımı insan oynanışı olmadan bilinmez** | rapor 1.3 |

`sim-100x20/` ile 200×25 karşılaştırması: 1. koşu altın p50 3730 / 3693, XP p50 11 445 / 11 474, silah p50 5 / 5 (duyarlılık düşük; tohum sayısı yeterli).

### 1.4 Simülasyonun söylemediği (Play/insan ile doldurulmalı)

Gerçek oda süresi, boss süresi, aktif oyun süresi, kapı yürüyüşü, gerçek Tempo kademe dağılımı, gerçek ölüm/yeniden deneme, yoldaş katkısı, perk çarpanlarının etkisi (V14: yok sayıldı). Süre sütunları simülasyonda `RunLayout.Estimate` sabitleridir.

## 2. S16: süre sınırları (Developer Mode `DevRunClockDriver.Boundaries`, aynen)

- **Toplam:** koşu başladığı andan (ilk oda görüldü) bitene kadar geçen gerçek zaman; duraklatma, yükleme, menü, ödül ve diyalog dahil.
- **Aktif:** yalnız oyun akarken (duraklatılmamış, modal yok, sahne yüklenmiyor, oyuncu canlı) geçen gerçek zaman. Hitstop / yavaş çekim gerçek zamanla sayılır.
- **Oda:** oda başladığı andan temizlendiği ana kadar; aktif ve toplam ayrı. Boss odaları ayrı toplanır (`BossActive()`).
- **Yükleme:** tek sahne yüklemesinden sonraki ilk kare (süre o karenin `unscaledDeltaTime`'ında). Hub→Gameplay geçişinin yüklemeden önceki kareleri Hub'da sayıldığı için toplamda yoktur.
- **Koşu sonu:** `GameOver` ya da Hub / ana menü yüklenmesi. Koşu saati senaryoda her `Hub` yüklemesinde kapanır, `StartRun` sonrası ilk odada yeniden başlar (`StartMidRun=false` beklenir).
- Otomasyon farkı: oyuncu kapıya yürümez; kapı geçişi `LevelManager.LoadNextLevel` ile yapılır (sahne yeniden yükleme ölçülür), kapı ödülü **seçilmez** (kapı altını/Mühür/Nefes dahil değil; simülasyondaki "kapı altını" bu yüzden Play altınından büyük çıkar).

## 3. S17: rastgelelik kaynakları (Developer Mode'da kontrol, normal oyun değişmez)

Senaryo yalnız mevcut kancaları kullanır: `RunManager.EncounterSeedPin` (karşılaşma tohumu; K25 ayrıntısı oda sırası ve dalga seçimi tohumdan bağımsız, yoğunluk/düello/kalabalık zarı tohumdan), `RoomRng.Begin(oda, sıra)` (K23 yeniden oynatma tohumu verildiğinde doğuş noktası/elit/rota zarları). **Kontrol edilmeyenler:** silah yükseltme zarı (oyun `System.Random`; Developer Mode `DevSmithDice` yalnız test oturumunda sabit zar verir, otomasyon bunu kullanmaz), ganimet zarı (`LootBehaviourTracker`, `RunRng.ReplaySeed` yalnız yeniden oynatmada), kapı teklif zarı. Bu nedenle Play'de ayrıntılar (malzeme sayısı, silah denemeleri) koşudan koşuya **değişebilir**; sabit olması beklenenler duello yerleşimi ve ilk düşman sayıları (aşağıda satır `ayniTohumAyni*`).

## 4. Play senaryosu `-tbMKEkonomi` ve doldurulacak satırlar

Dosya: `Assets/_Project/Scripts/Editor/AssetStudio/AstralGameplayPlaytest.MKEkonomi.cs` (komut satırı bayrağı `-tbMKEkonomi`, yalnız izole kopya + batchmode). Süre bütçesi ~7-8 dk (üç koşu + pasif örnek + silah eğrisi; `MkeBudgetSeconds = 450` sn sonra yeni koşu başlamaz ve satırı `butceAsildi` verir). Hiçbir ekonomi değeri değiştirilmez; yalnız izole test kaydı (Demirci eğrisi bölümünde kaynak verilir ve silah seviyesi artar) değişir. Başka ajanlar aynı anda düşman, silah ve ödül kodunu değiştirdiği için bu senaryo birleşmeden sonra koşturulmalıdır; ödül ajanının öldürme ödülü değişiklikleri (yoldaş tam ödül, dolaylı öldürme Tempo'su) ancak o zaman satırlara yansır.

**Akış:** her koşu: `RunManager.EncounterSeedPin=tohum` → Hub → `HubManager.StartRun` → 11 ortak oda, her odada oyunun kendi oda kurulumu (`RoomManager.StartRoom`) → düşmanlar sırayla `EnemyBase.TakeSecondaryDamage(100000, 0, oyuncu)` ile ölür (gerçek `Die`: altın, ganimet, oda dalgası; oyuncuya ait dolaylı öldürme: öldürme XP'si ve Tempo) → oda temizlenince `RoomManager.FinishRoomCleared` (`roomsCleared++`) → `LevelManager.LoadNextLevel` (kapı geçişinin yaptığı sahne yeniden yüklemesi) → sonraki oda. Her öldürmeden önce `TempoManager.SetTempoImmediate`: T0 koşusunda 0, T2 koşusunda `tier2Start+8`. Koşular: 1 = tohum 20261214 T0, 2 = aynı tohum T2 (aynı plan, kademe farkı XP'yi izole eder), 3 = tohum 20261215 T0. Düello için ayrıca 100 tohumluk plan taraması (oda kurmadan, `KosuDensityPlan`). Oyuncu `keepAlive` ile ölmez.

### 4.1 Sonuç satırları (JSON `checks` içinde ad önekleri; hepsi `ok:true` beklenir)

| Satır adı | Ne kanıtlar | Beklenen |
|---|---|---|
| `mke:oyunAcildi`, `mke:ortakBolum11Oda` | Rota verisi var, ortak bölüm 11 oda | true |
| `mke:duelloSikligiOlculdu` | Değer: 100 tohumda koşu başı düello dalgası ve en az bir düello olan koşu oranı | true (`value` metnini aşağıdaki tabloya kopyala) |
| `mke:dogumPencesiMalzemeKimligi` | `ItemIds.TypeMaterialFor(Doğum Pençesi türü)` kimliği | true; değer `HamDemir` beklenir (önceki gözlem) |
| `mke:kosuN(...):baslangic` | Her koşu `roomsCleared=0` ve `EncounterSeed` pinlenen tohumla | true |
| `mke:kosuN(...):kosuSaatiCalisiyor` | `DevRunClockDriver.Clock.Running`: Developer Mode saati normal oturumda `AlwaysTick` ile çalışıyor | **true olmalı**; false ise süre sütunları geçersiz, `DevModeRoot` AlwaysTick'i kontrol et |
| `mke:kosuN(...):odaK:<ad>:kuruldu` / `:temizlendi` | Her odanın kurulup temizlendiği | true (11 oda ×3 koşu) |
| `mke:kosuN(...):tumOdalarTemizlendi` | 11/11 oda | true |
| `mke:kosuN(...):saatAktifToplamdanBuyukDegil` | Aktif ≤ Toplam | true |
| `mke:kosuN(...):gercekOldurmeYolu` | Bütün ölümler `ikincil(oyuncu)` yolundan (sahipsiz `TakeDamage` yalnız boss kilidinde etiketlenir) | true; false ise boss senaryo kilidi ikincil hasarı yutmuş demektir, `oldurmeYolu` alanına bak |
| `mke:ayniTohumAyniDuello`, `mke:ayniTohumAyniIlkDusmanSayisi` | K25: aynı tohum iki kez = aynı düello yerleşimi ve ilk düşman sayısı | true |
| `mke:pasifOrnekOlculdu` | Pasif oyuncu örneğinde düşman var ve saldırı olgusu sayıldı | true |
| `mke:silahEgrisi:<silah>`, `mke:silahEgrisiHedefler` | Başlangıç silahı ve Doğum Pençesi için gerçek `TryUpgrade/TryAwaken` ile eğri | true |
| `mke:senaryoBitti` | Sona ulaşıldı | true |

### 4.2 Rapor alanları (doldurulacak tablolar; `report` JSON anahtarları)

**A. Süre (otomasyon: insan süresi DEĞİL).** Anahtar `mkeKosular[i]`:

| Alan | Koşu 1 (tohum A, T0) | Koşu 2 (tohum A, T2) | Koşu 3 (tohum B, T0) |
|---|---|---|---|
| `saatToplamSn` (DevRunClock Toplam) | | | |
| `saatAktifSn` | | | |
| `saatYuklemeSn` | | | |
| `saatDuraklatmaSn` | | | |
| `saatBossAktifSn` | | | |
| `otomasyonToplamGercekSn` (Hub yüklemesi dahil duvar saati) | | | |
| `kapiGecisiToplamSn(yukleme)` | | | |

Oda başına (`mkeKosular[i].odalar[k]`): `otomasyonGercekSn`, `oyunSn`, `saatOdaAktifSn`, `saatOdaToplamSn`, `ilkDusman`, `tepeDusman`, `olenDusman`. Boss odaları `tur` alanında `/boss` taşır. **Yorum kuralı:** otomasyon oda süresi = doğuş + dalga geçişi + ölüm bekleme tabanıdır; insan oda süresi bunun üstündedir (savaş süresi yok). Simülasyonun `RunLayout.Estimate` süreleriyle (11 oda usta 16 dk) karıştırma.

**B. Altın, XP, malzeme (otomasyon).** Anahtar `mkeKosular[i]`: `olumAltiniToplam`, `bankaAltinToplam(kapiOdulsuz)`, `kosuEnvanterToplam` (kimlik×adet), `overdriveXpToplam`, `tempoKademesineGoreXp` (T0 ve T2 olum başına Overdrive XP; beklenen: T0'da 0, T2'de >0 çünkü `Kill` XP'si ≥T2 sartli), `sinifaGore`. Oda başına: `bankaAltinDegisimi`, `kosuEnvanterDegisimi`, `overdriveXpDegisimi`. Simülasyonla karşılaştır: 19 odada p50 altın 3693 (kapı altını hariç öldürme altını; ortak bölümün 11 odası için `oda-egrisi-kosu1.csv` 11. satır: p50 1970 altın, 125 düşman, 3 elit).

**C. Demirci erişimi (otomasyon).** `mkeKosular[i].odalar[k]`: `demirciErisimiTumSilah(kosuDahil)` (kalıcı+koşu altın ve malzemeyle bir sonraki işlemi karşılayabilen silah sayısı), `demirciErisimiTumSilah(yalnizKalici)` (bugünkü Demirci: koşu envanteri koşu sonunda yatar), `demirciErisimiAyrinti` (başlangıç silahı ve Doğum Pençesi için gereken altın/malzeme ve yeter/yetmez).

**D. Düello sıklığı.** `mkeDuelloPlan` metni (100 tohum) ve `mkeKosular[i].duelloOdasi`; önceki 0,07/koşu (yalnız `Room_07`) ile karşılaştır. Not: plan taraması elit dönüşümü ve rota ikamesini katmaz (kendi zarları); düello kararı `TryDuel`'dedir.

**E. Silah ilerleme eğrisi (kural ölçümü, izole kayıt, gerçek zar).** `mkeSilahEgrisi[]` (başlangıç silahı + Doğum Pençesi): `deneme`, `basari`, `basarisiz`, `seviyeDusen`, `uyandirmaDenemesi`, **`ilkPlus8Deneme`** (+8'e ulaşma denemesi), `enYuksekSeviye`, `son`, `harcananAltin`, `harcananMalzeme`, `adimlar` (her denemenin sonucu). Bu ölçüm **kaynak edinmeyi** değil, kuralı ölçer (eksik altın/malzeme verilir). +8 sonrası ilerleme = `adimlar` dizisinin +8'den sonraki kısmı ve `uyandirmaDenemesi`. `mkeSilahTablosu` her silahın tür malzemesini, ilk işlem maliyetini ve taban şansını listeler; `mkeDogumPencesiMalzemesi` tek satır.

**F. Pasif oyuncu örneği.** `mkePasif`: oda, süre (20 sn), `ilkDusman`, `tepeDusman`, `ilkSaldiriSn`, `saldiriOlgusu`, `saldiriHizi(sn)`, `olgular`. Anlam: oyuncunun hiçbir şey yapmadığı ilk odada düşmanların saldırı başlatma hızı (K13/K14/M05 pasif oyuncu ölçümü için taban). Bu bir **oda süresi tabanı değildir**: pasif oyuncuda oda bitmez. "Düşman kaynaklı oda süresi tabanı" için A tablosundaki otomasyon oda süresi kullanılır (anında ölüm = doğuş+dalga geçişi tabanı). **Aracın sınırı:** sahipsiz/pasif oyuncu ölçümü Şövalye/Heroine'in gerçek eylem sayısını kanıtlamaz; o ayrı boss senaryosundadır (enemies ajanı).

### 4.3 Bilinen sınırlar

- Düşman ikincil hasarla öldüğü için silah isabet Tempo'su, Clash/Parry XP'si, `Kill` olgusu (perk/armağan tetikleri) **oluşmaz**; yalnız altın, ganimet, oda ilerlemesi ve dolaylı öldürme ödülü (öldürme XP'si, savunma Tempo'su) gelir (`IndirectKillCredit`). Overdrive Kill XP'si bu yolla gerçek kural uygulanarak ölçülür, ama silahın doğrudan `Kill` olgusu ile aynı ödül tutarını vermesi `KillCredit.cs:110-113` ile garanti edilir (dolaylı = XP için Kill).
- Kapı ödülü seçilmez (kapı altını, Mühür, Nefes yok). Ölüm, Hub dükkânı, perk satın alma ve form seçimi sonrası rota (iki rota) oynanmaz.
- Boss odalarında senaryo kilidi/faz geçişi ikincil hasarı yutarsa 4 denemeden sonra sahipsiz `TakeDamage` kullanılır ve `oldurmeYolu` alanında etiketlenir.
- Senaryo Hub'da bağımsız test oturumu açar (gerçek 11 odalık bölüm için; kayıt yalıtılır, silah eğrisi gerçek kaydı değiştirmez). Ek satırlar: `mke:testOturumu`, `mke:kosuN(...):gercekOrtakBolum`.

### 4.4 Sonuçlar (2026-12-14, izole kopya, otomasyon: insan süresi değil)

Koşu kurulumu: Hub'da bağımsız test oturumu, gerçek 11 odalık ortak bölüm. Makinede editör test akışı açık olduğu için (`EditorTestFlow`, kullanıcı ayarı, değiştirilmedi) senaryo `StartRun` ve düello taramasından önce oda sırasını ortak bölüme geri yazar (`mkeEditorTestAkisiEzildi`). Form seçildikten sonraki koşularda 11. oda oyunun kendi kuralıyla Büyük Şeytan yerine Yankısı'dır (`RouteFlow.ResolveRoom`). Boss odalarında 3 ölüm etiketli sahipsiz `TakeDamage` yolundan (senaryo kilidi), diğerleri oyuncuya ait ikincil hasar.

| Alan | Koşu 1 (20261214, T0) | Koşu 2 (20261214, T2) | Koşu 3 (20261215, T0) |
|---|---|---|---|
| Toplam (DevRunClock) | 78,1 sn | 76,4 sn | 76,2 sn |
| Aktif | 77,0 sn | 76,2 sn | 76,1 sn |
| Yükleme / Duraklatma | 0,1 / 1,0 sn | 0,1 / 0 sn | 0,1 / 0 sn |
| Boss aktif | 22,8 sn | 21,8 sn | 21,4 sn |
| Duvar saati (Hub dahil) / kapı geçişi | 80,9 / 4,4 sn | 78,9 / 4,7 sn | 78,8 / 4,5 sn |
| Ölüm (normal / elit / boss) | 121 (114 / 4 / 3) | 117 (113 / 1 / 3) | 117 (113 / 1 / 3) |
| Öldürme altını (kapı ödülü yok) | 1695 | 1604 | 1604 |
| Overdrive XP | 0 (T0) | 2229 (T2, ölüm başına 19,1) | 0 (T0) |
| Düello odası | 0 | 0 | 0 |
| Koşu envanteri | ham_demir×1, kıvılcım_çeliği×2, kızıl_cevher×1, örs_parçası×1, yoğun_demir×1 | delici_kristal×1, gölge_lifi×1, ham_demir×2, kıvılcım_çeliği×3, örs_parçası×1, ruh_ipliği×2, yankı_camı×1, yoğun_demir×1 | ham_demir×4, ikiz_öz×1, kıvılcım_çeliği×2, kızıl_cevher×1, örs_parçası×1 |
| Demirci erişimi (bölüm sonu) | 9 silah (koşu envanteri dahil) / 0 (yalnız kalıcı) | 9 / 0 | 9 / 0 |

- Oda süreleri otomasyon tabanıdır (doğuş + dalga geçişi + ölüm bekleme): normal oda 2,9–8,6 sn, İlk Büyük Boss 11,1–11,4 sn. İnsan oda süresi bunun üstündedir.
- Aynı tohum iki kez (koşu 1 ve 2): aynı düello yerleşimi ve aynı ilk düşman sayısı (K25). Ölüm farkı (121/117) 11. odadandır: koşu 1 Büyük Şeytan (5 ölüm), koşu 2 Yankısı (1 ölüm).
- **Düello (100 tohumluk plan taraması):** koşu başı 0,090, en az bir düello olan koşu 0,090, hepsi `Room_07`. Simülasyonun 0,07'siyle tutarlı.
- **Doğum Pençesi tür malzemesi:** `ham_demir` (DemonHand).
- **Silah eğrisi (kural ölçümü, izole kayıt, gerçek zar, kaynak sınırsız):** başlangıç silahı (Yetim Çelik) 250 denemede 25 başarı, ilk +8 17. denemede, en yüksek +10, son +8 Efsanevi, 3 uyandırma. Doğum Pençesi 250 denemede 22 başarı, ilk +8 46. denemede, son +8 Efsanevi. Bu ölçüm kaynak edinmeyi değil, yükseltme kuralının zar maliyetini gösterir.
- **Pasif oyuncu (Room_03, 20 sn):** tepe 6 düşman, oyuncuya hasar olgusu 13; saldırı olgusu sayacı 0 kaldı (sayacın dinlediği olgu türü pasif oyuncuda oluşmuyor; hasar olgusu esas alınmalı).

## 5. İnsan oynanışı (ölçülmedi: elle oturum gerekir)

Protokol (ilk kez oynayan ve usta ayrı oturum; her biri 2-3 koşu):
1. Developer Mode'da **Test oturumu** aç (Genel > Test oturumuna geç, bağımsız test profili), Telemetri > **Koşu saati** panelini aç, "Saati sıfırla"ya bas.
2. Hub'dan koşu başlat. **Koşu saatini el ile durdurma;** ölçüm "koşu ortasında başladı" notu görürsen koşuyu iptal et ve baştan başla.
3. Oyun boyunca duraklatma/menü/Hub dükkânı serbest (bu kutular saatte ayrı yazılır). Her 11 odalık ortak bölüm sonunda (Büyük Şeytan, form seçimi açılırken) paneli ekran görüntüsü al: **Toplam, Aktif, Yükleme, Duraklatma**, oda listesi (her oda aktif/toplam), Boss aktif.
4. Her odada not al: kapı seçimi, ölüm (varsa), düello oldu mu (odaya girişte "Düello" bildirimi), Demirci'de yapılan işlem.
5. Koşu sonunda (zafer/ölüm ekranı) Savaşın Yankıları raporundan altın, Overdrive/diğer XP, ganimeti yaz. Hub'da Demirci'ye git: başlangıç silahı ve Doğum Pençesi için işlem maliyeti ve "yetmiyor" nedeni (tür malzemesi/altın/Uyanış Özü) not et; seviye +8 sonrası kaç denemede ilerledi.
6. **En az:** ilk oynayan 3 koşu, usta 3 koşu; ortak bölüm 11 oda. Rapor tablosu: koşu, kişi türü (ilk/usta), Toplam, Aktif, boss aktif süreleri, ölüm sayısı, düello sayısı, altın (koşu sonu), toplam XP, +8'e ulaşılan koşu numarası.
7. Karar kuralı: otomasyon veya simülasyon sonucu **insan sonucunun yerine yazılmaz**; tablolar ayrı sütunlarda tutulur.

## 6. Kalan doğrulanabilir teknik K kabulleri

| K | Karar | Kod / harness / Play ile doğrulanabilir mi | Bu turda ne doğrulandı |
|---|---|---|---|
| **K60** başlangıç eşikleri | `DonanSaniyeOgrenmeEsik`: Er 3, Atılgan 2, Büyücü 2, Kör 2, Kızıl 2, Nişancı 2, Suikastçı 2, Örs 2, Muhafız 1, **Mühürlü 0** (`DonanSaniyeRules.cs:151-162`). Dosya notu: "kullanıcı onayı bekliyor, güvenli öneri" | Kod ile evet; Play `-tbDonanSaniye` (`ds:k60:*` satırları) mevcut. **Değerlerin kabulü kullanıcı kararıdır**, otomasyonla kanıtlanamaz | Kodu okudum. **Mühürlü sıfır eşiğinin anlamı:** `LearnThreshold` (`DonanSaniyeRules.cs:332-335`) denenecek alıştırma (Trial) yoksa ya da eşik ≤ 0 ise 0 döner; `Learned` yalnız `need > 0 && başarı ≥ need` iken true (`:344-348`). Yani Mühürlü an **hiçbir zaman "öğrenildi" olmaz**: başarı olgusu yok (bilgi anı), durum satırı "karşılaşıldı · gösterildi" der ve "öğrenildi" kısmını hiç yazmaz (`StatusLine` `need <= 0` dalı). Bu tasarım ifadesine uyar ("0 = ... öğrenildi sayılamaz"); "Mühürlü elit için öğrenme hiç gösterilmesin" ise kabul edilen davranış, aksi istenirse eşik yerine Mühürlü için ayrı bir kanıt (ör. mühürlü elit öldürme) tanımlanır. Çalıştırılmadı |
| **K24** Skill Tree çift tık 0,35 sn | Önceki karar korunur | Kod ile evet (sabit tek yerde); Play `-tbMenus` | `PerkDoubleClick.WindowSeconds = 0.35f` (`SkillTreeUiText.cs:247`), projede başka çift tık sabiti yok (yorum ve grep) |
| **K59** Bilgi anında elle ilerleme 0,35 sn | Önceki karar korunur | Kod ile evet; Play `-tbDonanSaniye` | `DonanSaniyeAyar.skipAfter = 0.35f` (`DonanSaniyeRules.cs:79`); K59 yazı süreleri ayrı (`typeStart 0.3`, `typeSeconds 0.55`). Değişiklik yok |
| **K22** eski kayıt göçü | Manuel kabul | Kısmen: harness (Omurga: kayıt göçü) ve `-tbIliski`/`-tbKosu` göç kuralını kodda doğrular; **gerçek eski kayıtla açılış yalnız elle** (önce yedek) | Kaynak rapor (`kaynak-kod-inceleme-nihai-durum` §4): 16 kimlik, SaveData v4 göçü yedekli ve tekrar çalıştırılabilir; bu turda kayıt koduna dokunulmadı. Manuel protokol kaynak raporun 403. satırında. Çalıştırılmadı |
| **K11** koşuyu askıya alma | S20: ertelenir | Kod ile "yok" denetlenebilir | Koşu askıya alma/sürdürme kodu yok (`SuspendRun`/`askıya` araması yalnız ilgisiz dosyalar buldu). Ertelemeye uygun; yeni özellik eklenmedi |
| **K15** geniş refactor yok | Kural | Diff boyutuyla | Bu ajanın değişiklikleri: bir Play dosyası (yalnız Editor), ölçüm çıktı klasörleri; `Tools/EkonomiOlcum` kodu değişmedi |

## 7. Bu turda üretilen dosyalar

- `Assets/_Project/Scripts/Editor/AssetStudio/AstralGameplayPlaytest.MKEkonomi.cs` (Play senaryosu).
- `Docs/design/olcum-verileri/k30-k33/*` (200×25 simülasyonun yeniden üretilmiş çıktısı; Dikilitaş dışında 12-09 ile aynı).
- `Docs/design/olcum-verileri/mk-20261214/sim-100x20/*` (100×20 duyarlılık), bu belge.
