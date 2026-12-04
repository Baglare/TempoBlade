# Denge 1. tur (Dalga 1, Hat A — 2026-12-04)

Durum: değerler yazıldı (dal `hat-a/denge-silah-kimligi`). Sayılar hesapla bulundu; otomatik Unity gerilemeleri geçti (aşağıda), oyunda elle denenmedi.

## İlke
Denge sayı listesiyle değil **kaç vuruşta ölür** tablosuyla tutulur (`yol-haritasi.md` 1A). Ölçü: başlangıç kılıcı (Yetim Çelik) T0'da Piyade'yi (100 can) 5 vuruşta öldürür. Silahların saniyelik hasarı ölçünün ±%20 bandındadır; silahı ayıran şey hasar değil vuruş sayısı, erişim, yay ve ritimdir (1B Silah Kimliği).

## Hesap nasıl yapılır
`Tools/Balance/denge_hesap.py` sayıları elle tutmaz, oyunun verisinden okur: silah varlıkları, `WeaponCombatDefinitions.cs` (tür ritmi, toparlanma, menzil, yay, darbe gecikmesi), `WeaponComboDefaults.cs` (tür kombosu), `CombatCoreRules.cs`, `Player.prefab` (savuruş), `HeroFormTuning.asset` (Tempo kademesi çarpanları), düşman varlıkları, düşman prefab'ları ve `EnemyMoveLibrary.cs` (hamle çarpanları).

```
py -3 Tools/Balance/denge_hesap.py                  # bugünkü tablo
py -3 Tools/Balance/denge_hesap.py --eski 2c4df09   # eski değerlerle yan yana (bu belgedeki tablo)
py -3 Tools/Balance/denge_hesap.py --denetle        # hedef dışı değer varsa çıkış 1
```

Seçilen değerler `Tools/Balance/denge_1_tur_uygula.py` içinde yazılıdır (tekrar çalıştırmak aynı sonucu verir).

**Model** (`PlayerCombat.BeginAttackAction` ile aynı): adım süresi = max(ritim, hazırlık + etkin + en kısa toparlanma × geçiş oranı); ritim = max(adımın bekleme süresi, silahın saldırı aralığı) × tür bekleme çarpanı × tür toparlanma çarpanı. Kombo baştan, kusursuz basışla, hepsi isabet ederek döner. **Vuruş = hasar anı**: çok vuruşlu adımın her darbesi ayrı sayılır (ekrandaki hasar sayısı); "Tuş" sütunu kaç kez saldırıya basıldığıdır. Hesaba girmeyenler: kombo bitirişi (finisher), Karşılık Gücü, perk'ler, form adım bonusu, yükseltme seviyesi, Tempo'nun hareket hızı etkisi (saldırı hızını değiştirmez).

**Tempo kademesi:** hasar çarpanı `HeroFormTuning` formsuz profilinden: T0 ×1, T1 ×1,2, T2 ×1,5, T3 ×2. İnsan formu ×1 / 1,2 / 1,45 / 1,7, İblis formu ×0,8 / 1,25 / 1,65 / 2,4 (tabloda yok; form sonrası vuruş sayıları bunlarla yeniden hesaplanabilir).

## Kullanıcı kararları (2026-12-04)
- **Dayanıklı moblar: gard artsın** ("Gard artsın"). Can neredeyse aynı (kılıçla 7 vuruş), gard ~×1,6 ve daha hızlı dolar. Önden kör vuran gardı 5–7 vuruşta kırar, kırılınca kısa süre açıktır; arkadan dolanan ya da gardı kıran (Parry, ağır silah) doğrudan cana vurur.
  - Muhafız: can 130 → 150, gard 90 → 145 (yenilenme 30 → 48/sn), önden can payı ×0,10 aynı.
  - Düellocu: can 145 aynı, gard 52,5 → 125 (`blocksToBreakGuard` 3 → 5, blok başına 17,5 → 25 = kılıç 20 × gard çarpanı 1,25; yenilenme 22 → 35/sn).
- **Boss'lar: hasar ve can birlikte** ("Hasar ve can birlikte"). Boss vuruşu 15–30, boss kılıçla 40–60 vuruşta ölür. Taban hasar boss sırasına göre 19–23 (eski 45–58,5), can 950–1350.

## Silah kimlikleri (bu turda verilen)
Beş yeni silah ve iki dilim kılıcı başlangıç kılıcının kopyasıydı; İkiz Kıymık İğne'nin kopyasıydı. Her biri hedef vuruş sayısında kalıp kendi ritmini aldı:
- **Yetim Çelik** (kılıç, 20 / 0,50 sn): ölçü.
- **Fay Hattı** (kılıç, 21 / 0,55 sn, menzil 1,05): biraz ağır ve uzun; saniyelik hasar %95.
- **Kırık Akor** (kılıç, 19 / 0,43 sn, menzil 0,90): kısa, hızlı ritim; %105.
- **İğne** (hançer, 17,5 / 0,40 sn): en yakın, en hızlı; 8 vuruş, %110 (yakınlık riski karşılığı).
- **İkiz Kıymık** (hançer, 20 / 0,60 sn, menzil 0,70): İğne'den ağır ve uzun; 8 vuruş, %104.
- **Birbirini Arayan** (çift kılıç, 22 / 0,50 sn, menzil 0,75): 7 vuruş, %110.
- **Son Çınlama** (katana, 20 / 0,54 sn, menzil 1,0): kılıçla aynı vuruş, %100; fazlası tür karşılık çarpanından (×1,05) gelir.
- **Önden Giden** (mızrak, 19 / 0,49 sn, menzil 1,20): en uzun erişim (2,56), dar yay (35°); %90.
- **Kalan İplik** (tırpan, 24 / 0,63 sn): 4 vuruş, 160° yay; tek hedefte %86 (çok hedef karşılığı).
- **Dikilitaş** (büyük kılıç, 150 → 30 / 1,10 → 0,80 sn): her mobu tek vuruşta öldürmüyor; Piyade'ye 3 vuruş (T1'den itibaren 2); %95.
- **Çöken Yıldız** (çekiç, 44 / 1,24 sn, menzil 0,85): en yavaş, 2 vuruş; %90 (gard baskısı karşılığı).

**Yükseltme artışları:** her silaha aynı düz artış ekleniyordu (+1…+5 hasar, −0,01…−0,05 sn). Bu hızlı silahı orantısız büyütürdü (yeni tabanlarla +15'te toplam +42,5 hasar: İğne ×3,4, çekiç ×2). Artık başlangıç kılıcının dizisi silahın hasarına (20'ye göre) ve saldırı aralığına (0,5'e göre) oranlanır; Yetim Çelik'in dizisi değişmedi.

## Düşman hasarı
Sınıflar (oyuncu canı 100): ağır/alan tehdidi (kızıl) 18–25; itme ve kalkan vuruşu gibi hafif hamleler 6–8; diğer hamleler 10–14; boss 15–30. "Hesaplanan en iyi taban" sütunu, hamle çarpanlarına göre en çok hamleyi bandına sokan tabandır; seçilen değerler ona yuvarlandı.

Kod değişiklikleri (sayılar ve tek kaynak):
- **Suikastçı ve Düellocu** hasarı `EnemySO.damage` yerine prefab'daki ayrı bir alandan (`attackDamage` 22, `damage` 16) okuyordu; veri dosyasındaki değer (10, 18) ölüydü. İkisi de artık `EnemySO.damage` okur; prefab alanları kaldırıldı.
- Muhafız'ın itme (`shove`) ve kalkan vuruşu (`shield_bash`) çarpanı 0,6 / 0,7 → 0,5 (taban 15 olunca hafif bantta kalsın diye). Ceza vuruşu 16 → 20, çarpma 11 → 18 (prefab).
- Kapanan Halka patlaması 28 → 22, Çatlak Çan ses patlaması 5 → 7 (prefab).

## Tablolar (eski → yeni)

Referans: Yetim Çelik T0 saniyelik hasarı **47,3**; bant ±%20 = 37,9–56,8. Piyade canı 100. Tempo kademesi hasar çarpanları (formsuz): T0 ×1,00, T1 ×1,20, T2 ×1,50, T3 ×2,00.

### Silahlar

| Silah | Tür | Hasar | Aralık (sn) | Erişim | Yay | Kombo çarpanları | Döngü (sn) | Sn. hasar T0 | Bant | Piyade T0 / T1 / T2 / T3 (vuruş) | Tuş (T0) | Hedef |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Fay Hattı | Kılıç | 15 → **21** | 0,50 → **0,55** | 1,95 → **2,05** | 100° | 1,00 · 1,05 · 1,50 | 1,65 | 35,5 → **45,2** | ✓ 95% | 6 / 5 / 4 / 3 → **5 / 4 / 3 / 3** | 5 | 5 ✓ |
| Kırık Akor | Kılıç | 15 → **19** | 0,50 → **0,43** | 1,95 → **1,90** | 100° | 1,00 · 1,05 · 1,50 | 1,36 | 35,5 → **49,6** | ✓ 105% | 6 / 5 / 4 / 3 → **5 / 4 / 3 / 3** | 5 | 5 ✓ |
| Yetim Çelik | Kılıç | 15 → **20** | 0,50 | 1,95 | 100° | 1,00 · 1,05 · 1,50 | 1,50 | 35,5 → **47,3** | ✓ 100% | 6 / 5 / 4 / 3 → **5 / 4 / 3 / 3** | 5 | 5 ✓ |
| İkiz Kıymık | Hançer | 35 → **20** | 0,20 → **0,60** | 1,48 → **1,62** | 70° | 1,00 · 1,20 · 2,20×5 · 1,50ᵃ | 2,40 | 114,2 → **49,3** | ✓ 104% | 4 / 3 / 2 / 2 → **8 / 7 / 5 / 3** | 4 | 8 ✓ |
| İğne | Hançer | 35 → **17,5** | 0,20 → **0,40** | 1,48 | 70° | 1,00 · 1,20 · 2,20×5 · 1,50ᵃ | 1,98 | 114,2 → **52,1** | ✓ 110% | 4 / 3 / 2 / 2 → **8 / 8 / 6 / 4** | 4 | 8 ✓ |
| Dikilitaş | Büyük kılıç | 150 → **30** | 1,10 → **0,80** | 2,16 | 140° | 1,25 · 1,80 | 2,04 | 163,2 → **44,9** | ✓ 95% | 1 / 1 / 1 / 1 → **3 / 2 / 2 / 2** | 3 | 2–3 ✓ |
| Önden Giden | Mızrak | 15 → **19** | 0,50 → **0,49** | 2,26 → **2,56** | 35° | 1,00 · 1,05 · 1,45 | 1,56 | 33,2 → **42,6** | ✓ 90% | 6 / 6 / 4 / 3 → **5 / 4 / 4 / 3** | 5 | 5 ✓ |
| Son Çınlama | Katana | 15 → **20** | 0,50 → **0,54** | 2,03 → **2,08** | 110° | 1,00 · 1,10 · 1,45 | 1,49 | 38,5 → **47,6** | ✓ 100% | 6 / 5 / 4 / 3 → **5 / 4 / 3 / 3** | 5 | 5 ✓ |
| Kalan İplik | Tırpan | 15 → **24** | 0,50 → **0,63** | 2,15 → **2,20** | 160° | 1,00 · 1,10 · 1,50 | 2,12 | 30 → **40,7** | ✓ 86% | 6 / 5 / 4 / 3 → **4 / 3 / 3 / 2** | 4 | 4 ✓ |
| Çöken Yıldız | Çekiç | 15 → **44** | 0,50 → **1,24** | 2,11 → **2,00** | 140° | 1,25 · 1,80 | 3,16 | 25,6 → **42,5** | ✓ 90% | 5 / 4 / 4 / 3 → **2 / 2 / 2 / 1** | 2 | 2 ✓ |
| Birbirini Arayan | Çift kılıç | 15 → **22** | 0,50 | 1,86 → **1,67** | 70° | 0,80 · 0,80 · 0,85 · 1,60×3 | 1,71 | 35,5 → **52** | ✓ 110% | 10 / 8 / 7 / 5 → **7 / 6 / 5 / 3** | 5 | 7 ✓ |

ᵃ atılma vuruşu. Erişim = attackOffset + tür ofseti + menzil × tür menzil çarpanı. Vuruş = hasar anı (çok vuruşlu adımın her darbesi ayrı), Tuş = kaç kez saldırıya basıldı.

### Moblar: kılıçla kaç vuruş (Yetim Çelik)

| Mob | Veri | Rol | Can | Gard | T0 | T1 | T2 | T3 | Hedef (T0) |
|---|---|---|---|---|---|---|---|---|---|
| Suikastçı | `Enemy_Assassin` | Kalabalık | 60 | — | 4 → **3** | 3 | 2 | 2 | 2–3 ✓ |
| Kıymık Sırtlı | `Enemy_Dasher` | Kalabalık | 70 | — | 5 → **3** | 3 | 3 | 2 | 2–3 ✓ |
| Kapanan Halka | `Enemy_Kamikaze` | Kalabalık | 70 | — | 5 → **3** | 3 | 3 | 2 | 2–3 ✓ |
| Çatlak Çan | `Enemy_Resonator` | Standart | 80 | — | 5 → **4** | 3 | 3 | 2 | 4–5 ✓ |
| Yatay Göz | `Enemy_Deadeye` | Standart | 85 | — | 6 → **4** | 3 | 3 | 3 | 4–5 ✓ |
| Kilit Yüzlü | `Enemy_WardenLinker` | Standart | 85 | — | 6 → **4** | 3 | 3 | 3 | 4–5 ✓ |
| Başsız Kâhin | `Enemy_Caster` | Standart | 95 | — | 6 → **5** | 4 | 3 | 3 | 4–5 ✓ |
| Piyade | `Enemy_Melee` | Standart | 100 | — | 6 → **5** | 4 | 3 | 3 | 4–5 ✓ |
| Dikişçi | `Enemy_Trapper` | Standart | 100 | — | 6 → **5** | 4 | 3 | 3 | 4–5 ✓ |
| Düellocu | `Enemy_Duelist` | Dayanıklı | 145 | 125 (önden can ×0,15, kılıç 5 vuruşta kırar) | 9 → **7** | 6 | 5 | 4 | 7–9 ✓ |
| Muhafız | `Enemy_Warden` | Dayanıklı | 130 → **150** | 145 (önden can ×0,10, kılıç 7 vuruşta kırar) | 8 → **7** | 6 | 5 | 4 | 7–9 ✓ |
| Vahşi | `Enemy_Berserker` | Ağır (Dalga 3) | 150 | — | 9 → **7** | 6 | 5 | 4 | — ✓ |
| Dev | `Enemy_Colossus` | Ağır (Dalga 3) | 320 | — | 19 → **14** | 12 | 10 | 7 | — ✓ |
| Büyük Şeytanın Yankısı | `Enemy_BossEcho` | Boss | 250 → **950** | — | 15 → **41** | 34 | 27 | 21 | 40–60 ✓ |
| The Tempo Warden | `Enemy_Boss` | Boss | 500 → **1100** | — | 29 → **47** | 39 | 32 | 24 | 40–60 ✓ |
| Heroine | `Enemy_Heroine` | Boss | 700 → **1150** | — | 40 → **49** | 41 | 33 | 25 | 40–60 ✓ |
| Demon King | `Enemy_DemonKing` | Boss | 800 → **1250** | — | 46 → **54** | 45 | 36 | 27 | 40–60 ✓ |
| Reddedilen Yarı: İblis | `Enemy_ShadowDemon` | Boss | 1000 → **1350** | — | 57 → **58** | 48 | 39 | 29 | 40–60 ✓ |
| Reddedilen Yarı: İnsan | `Enemy_ShadowHuman` | Boss | 1000 → **1350** | — | 57 → **58** | 48 | 39 | 29 | 40–60 ✓ |

### Düşman hasarı (oyuncu canı 100)

Sınıf: ağır/alan tehdidi (kızıl, Parry'lenmez) = ağır 18–25; hafif tehdit ve çarpan < 0,75 (itme, kalkan vuruşu) = hafif 6–8; diğer hafif tehdit = normal 10–14; boss 15–30. Değer ekranda yuvarlandığı haliyle denetlenir. Taban = `EnemySO.damage` (Kapanan Halka patlaması ve Çatlak Çan ses patlaması prefab alanından, Muhafız ceza ve çarpma vuruşu prefab alanından).

| Mob | Taban | Hesaplanan en iyi taban | Hafif | Normal | Ağır / boss | Hedef dışı |
|---|---|---|---|---|---|---|
| Suikastçı | 10 → **12** | 12 (5/5 hamle bantta) | — | 9,6–14,4 | — | — |
| Kıymık Sırtlı | 15 → **12** | 12 (1/1 hamle bantta) | — | 12 | — | — |
| Kapanan Halka | 10 | — | — | — | 22 | — |
| Çatlak Çan | 10 | — | 7 | — | — | — |
| Yatay Göz | 22 → **12** | 12 (3/3 hamle bantta) | — | 9,6–12 | — | — |
| Kilit Yüzlü | 10 | — | — | — | — | — |
| Başsız Kâhin | 22 → **14** | 14,4 (2/2 hamle bantta) | — | 14 | 18,9 | — |
| Piyade | 15 → **11** | 10,9 (5/5 hamle bantta) | — | 9,9–12,6 | — | — |
| Dikişçi | 10 | — | — | — | — | — |
| Düellocu | 18 → **12** | 12 (11/11 hamle bantta) | — | 9,6–14,4 | 19,2 | — |
| Muhafız | 10 → **15** | 16,9 (7/7 hamle bantta) | 7,5 | — | 18–20 | — |
| Vahşi | 16 → **18** (3D) | 17,9 (8/8 hamle bantta) | — | — | 18–23,4 | — (çarpanlar 3D'de sıkıştırıldı: `vahsi-dev.md` bölüm 4) |
| Dev | 22 → **14** | 13,5 (2/2 hamle bantta) | — | — | 18,2–23,8 | — |
| Büyük Şeytanın Yankısı | 45 → **19** | 22,5 (5/5 hamle bantta) | — | — | 19–24,7 | — |
| The Tempo Warden | 45 → **20** | 22,5 (8/8 hamle bantta) | — | — | 20–26 | — |
| Heroine | 51,8 → **21** | 22,5 (9/9 hamle bantta) | — | — | 21–25,2 | — |
| Demon King | 54 → **22** | 22,5 (12/12 hamle bantta) | — | — | 22–28,6 | — |
| Reddedilen Yarı: İblis | 58,5 → **23** | 22,5 (11/11 hamle bantta) | — | — | 23–29,9 | — |
| Reddedilen Yarı: İnsan | 54 → **23** | 22,5 (10/10 hamle bantta) | — | — | 23 | — |

### Hedef dışı

- yok

## Doğrulama (2026-12-04)

- `py -3 Tools/Balance/denge_hesap.py --denetle`: hedef dışı yok (Vahşi bilinen açığı 3D'de kapandı, `vahsi-dev.md` bölüm 4).
- Derleme (`Tools/compile-check.sh`) 0 hata; OverhaulHarness ve OmurgaHarness yeşil.
- İzole Unity kopyasında (kayıt klasörü `TempoBlade_AstralTest`, kullanıcı kayıtları dokunulmadı):
  - V1 gerilemesi: 26 kontrolden 25'i geçti. Kalan `isoStageIzoleUrun` ürün adında "Izole" arar; test koşucusu kullanıcının kaydına dokunmamak için ürün adını `TempoBlade_AstralTest` yapar, bu kontrol o ortamda kendini atlar. Denge değişikliğiyle ilgisi yok.
  - Oynanış + Muhafız: 71/71. Oynanış + bütün odalar: 139/139. Derleme hatası, shader hatası, istisna yok.

## Bilinen açıklar
- **Vahşi (Berserker) kapandı (3D, 2026-12-04):** eski çarpanlar (zincir ×1 / ×1 / ×1,6, hücum ×0,9) tek tabanla bantlara sığmıyordu; şimdi zincir ×1 / ×1,1 / ×1,3, hücum ×1, taban 18; 8/8 hamle bantta. Ayrıntı `vahsi-dev.md` bölüm 4.
- **Dikişçi ve Kilit Yüzlü**'nün doğrudan hasarlı hamlesi yok (bağ, çağrı); tabloda boş.
- **Elitler** (standardın ×1,8'i) ve mini boss'lar bu turda yok (2A / 3E). Elit profillerinin can/hasar çarpanları değişmedi; elit düşman bu yüzden yeni tabanların üstüne aynı çarpanı alır.
- Boss'ların faz geçişleri, boss gardı ve kalkanları hesaba girmedi; 40–60 vuruş saf can üzerinden. Boss süresi oyunda ölçülmedi (hedef usta oyuncuda 2–3 dk).
- Model kusursuz basış varsayar; gerçek oyunda ıskalama, Dash ve savunma aralıkları saniyelik hasarı düşürür (her silah için farklı oranda: dar yaylı mızrak ve yakın hançer daha çok ıskalar).
- Oda değiştiricileri (`encounterHealthMultiplier`), kalabalık dalga çarpanı (can ×0,8) ve düello odası (×1,25) tabloda yok.
- Hiçbir değer oyunda elle denenmedi (his, ölüm süresi, boss süresi).
