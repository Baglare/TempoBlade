# K20: silah kitlerinin başlangıç değerleri (2026-12-09)

Bu belge `Assets/_Project/Scripts/Player/Kits/Defs/*KitDef.cs` dosyalarından üretildi; kaynak koddur, bu dosya okuma kolaylığıdır. Bütün sayılar, adlar ve Yemin metinleri **ilk uygulama değeridir, nihai denge kabulü değildir**. Gerekçe sütunu kodda değerin yanında yazan dayanaktır. Yetim Çelik (Kanon) ve İğne (Sök) kitleri değiştirilmedi; değerleri `WeaponKitSO` varlıklarındadır ve burada yoktur.

## AnneninKilici (danışman taslağı)

- Akort: **Sakınan El** · Ses: **Astral Karşılık** · Aktif: **Koruyan Yay** (bekleme 12 sn) · Açlık: **Sürdürülen Yemin**
- Yeminler: Kalkan Yemini (Parry), Ninni (Cadence), Siper (Dash)
- Sabitler: MythicMinChain = 3, SesMaxTargets = 2

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 1.2 | Karsilik penceresi (sn) = Yetim Celik Parry Yemini penceresi 1.2. |
| `akort_counter_bonus` | 0.4 | Parry / Clash karsiligi ek ikincil hasari (isabetin payi) = Igne Ses yansimasi 0.4. |
| `akort_perfect_bonus` | 0.6 | Perfect Parry karsiligi ek hasari (isabetin payi): zor savunma daha cok; Yetim Celik Akort denge payi 0.6 ile ayni olcek. |
| `ses_min_tier` | 2 | Ses kademe esigi (T2): yuksek Tempo. |
| `ses_line_length` | 3.5 | Astral hamle uzunlugu (birim), karsilik verilen rakipten ileri. |
| `ses_line_half_width` | 0.45 | Astral hamle yari genisligi (birim): dar, hassas. |
| `ses_damage` | 0.35 | Astral hamle hasari (karsilik isabetinin payi) = Yetim Celik Ses dalgasi 0.35. |
| `ses_max_targets` | SesMaxTargets | Astral hamlenin en cok ek rakibi (sinirli). |
| `ability_range` | 3.2 | Koruyan Yay kosulu: bu yaricapta canli rakip yoksa yetenek calismaz. |
| `ability_windup` | 0.3 | Hazirlik (sn): kontrollu, Fay Kirilmasindan kisa; hasar iptal eder. |
| `ability_thrust_length` | 3.2 | Duz hamle uzunlugu (birim). |
| `ability_thrust_half_width` | 0.5 | Duz hamle yari genisligi (birim). |
| `ability_thrust_damage` | 0.7 | Duz hamle hasari (taban vurus x). |
| `ability_arc_delay` | 0.22 | Hamleden yaya gecis (sn). |
| `ability_arc_range` | 2.6 | Yay erisimi (birim). |
| `ability_arc_deg` | 100 | Yay acisi (derece): orta yay, genis alan degil. |
| `ability_arc_damage` | 0.6 | Yay hasari (taban vurus x). Iki parcanin toplami 1.3 (Kanon ~1.8, Sok degisken); ayni rakibe ikisi de inebilir. |
| `mythic_min_chain` | MythicMinChain | Aclik esigi: art arda uc savunma-karsilik. |
| `mythic_bonus_mult` | 1.5 | Aclikta karsilik ek hasar carpani. |
| `mythic_window_bonus` | 0.4 | Aclikta pencereye eklenen sure (sn). |
| `mythic_chain_timeout` | 8 | Zincir zaman asimi (sn): son karsiliktan bu yana. Sonsuz surdurme yok. |
| `oath_parry_stability` | 1 | Kalkan Yemini: Perfect Parry karsiliginin ek denge hasari (isabetin payi). Ikincil hasar gard/denge kirmaz. |
| `oath_parry_window_bonus` | 0.4 | Kalkan Yemini: Perfect Parry penceresine eklenen sure (sn). |
| `oath_cadence_mult` | 1.6 | Ninni: Vurgu olan karsilik isabetinin ek hasar carpani. |
| `oath_dash_bonus` | 0.25 | Siper: Dash ile acilan pencerenin karsilik payi (Parry'den dusuk: kacinma daha kolay). |

## BabaninBoynuzu (danışman taslağı)

- Akort: **Baskı** · Ses: **Boynuz Darbesi** · Aktif: **Kök Salış** (bekleme 13 sn) · Açlık: **Ocak**
- Yeminler: Kor (Overdrive), Siper (Parry), Ata Ezgisi (Cadence)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_cap` | 3 | Rakip basina en cok Baski yuku. Uc agir isabet, cekic kombosunun agir adim sayisiyla olculebilir bir hedef. Ilk deger. |
| `akort_life` | 5 | Baski yukunun omru (sn), her eklemede tazelenir. Igne dikisi 4 sn; agir silah yavas oldugu icin biraz uzun. Ilk deger. |
| `akort_gain` | 1 | Bir agir isabetin ya da kazanilan Clash'in ekledigi yuk. |
| `akort_per_stack` | 0.15 | Agir isabette hedefteki yuk basina ek hasar, silah vurus hasarinin orani. Dolu yukte 0,45: Yetim Celik akort denge 0,6 ve Igne Ses 0,4 bandinda. Ilk deger. |
| `ses_min_tier` | 2 | Boynuz Darbesi'nin acildigi en dusuk Tempo kademesi (mevcut kitlerle ayni). |
| `ses_delay` | 0.3 | Yuk dolduktan sonra darbeye gecikme (sn): okunur agir vurus. Ilk deger. |
| `ses_burst` | 0.9 | Yuku dolan rakibe darbe hasari, silah vurus hasarinin orani (Igne Mekik 0,8 civari). Ilk deger. |
| `ses_splash` | 0.45 | Darbenin ardindaki rakiplere tasan hasar orani. Ilk deger. |
| `ses_splash_range` | 2 | Tasma konisinin erisimi (hedefin ardinda). |
| `ses_splash_arc` | 70 | Tasma konisinin acisi (derece): dar, itici boynuz darbesi. |
| `ses_splash_max` | 2 | Tasmanin en cok vurdugu rakip: sinirli ikincil darbe. |
| `ability_windup` | 0.55 | Hazirlik (sn). Yalniz Dash bozar; hasar almak bozmaz (agir taahhut: darbe gelir ama sen de yersin). Mekanik sure. Ilk deger. |
| `ability_radius` | 2 | Oyuncunun cevresindeki bicme alani (yakin alan). Ilk deger. |
| `ability_damage` | 1.2 | Bicme hasari, silah vurus hasarinin orani: Yildiz Dususu'nden dusuk cunku yuk de verir. Ilk deger. |
| `ability_stacks` | 1 | Bicmenin her rakibe ekledigi Baski. |
| `ability_max_targets` | 6 | Bicmenin en cok vurdugu rakip. |
| `mythic_min_tier` | 2 | Ocak icin gereken en dusuk Tempo kademesi (yuksek Tempo sarti). |
| `mythic_min_streak` | 2 | Ocak icin gereken ardisik gercek agir saldiri isabeti (iska ya da hasar sifirlar). Tek isabet yetmez: surdurulen taahhut. Ilk deger. |
| `mythic_gain` | 2 | Ocak acikken agir isabetin ekledigi yuk. |
| `mythic_cap_bonus` | 1 | Ocak acikken yuk ust sinirina eklenen. |
| `oath_kor_tier` | 3 | Kor'un calistigi Tempo kademesi (Overdrive ekseni). |
| `oath_kor_mult` | 1.5 | Kor: yuk basina ek hasar carpani. Ilk deger. |
| `oath_siper_stacks` | 1 | Siper: Kusursuz Parry'nin karsilanan rakibe ekledigi yuk. |

## BirbiriniArayan

- Akort: **Uyum** · Ses: **Düet** · Aktif: **Karşılıklı Dans** (bekleme 12 sn) · Açlık: **Sonsuz Düet**
- Yeminler: Kesintisiz (Cadence), Adım Adım (Dash), Karşı Ezgi (Parry)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_gap` | 2.5 | Eylemler arasi en uzun sure (sn): cekirdekteki cesitli eylem zinciri (VariedChainTracker 3 sn) biraz siki. |
| `akort_max_steps` | 4 | Uyum ust siniri: dort ayri eylem turu (isabet, Parry, Dash, Clash). |
| `akort_per_step` | 0.08 | Basamak basina gecis isabeti payi; tavan 4 x 0,08 = 0,32 (Yanki 0,35'in alti, surekli bakim ister). |
| `ses_min_tier` | 2 | Mevcut iki kitte Ses T2'de acilir. |
| `ses_duet` | 0.40 | Ikinci kilic payi; Igne T2 yansimasi 0,4 ile ayni (kombo basina bir kez). |
| `ses_seek_radius` | 2.2 | Ikinci kilicin baska dusman aradigi yaricap (m, hedef cevresi): yakin, genis alan degil. |
| `ability_cuts` | 4 | Kesik sayisi (ust sinir). |
| `ability_interval` | 0.12 | Kesikler arasi sure (sn): hizli dizi; toplam ~0,36 sn. |
| `ability_range` | 2.4 | Kesik yayinin erisimi (m): cift kilic erisimi + adim. |
| `ability_arc` | 70 | Kesik yayi (derece): hancerden genis, tek kesik genis alan degil. |
| `ability_side_angle` | 35 | Kesiklerin nisandan sapmasi (derece, saga/sola donusumlu): yonlu dans. |
| `ability_damage` | 0.35 | Kesik basina silah hasari orani; tek hedefe en cok 4 x 0,35 = 1,4 (Kanon 3 x 0,6 = 1,8 alti). |
| `ability_front_arc` | 180 | Etkinlestirme sarti: onundeki yarim dairede (bu yayda, erisimde) dusman olmali. |
| `mythic_steps` | 4 | Aclik esigi: Uyum tavanda. |
| `oath_dash_step` | 2 | Adim Adim: Dash gecisi iki basamak (tavan yine 4). |
| `oath_parry_duet` | 0.40 | Karsi Ezgi: Parry basina ikinci kilic payi (silah hasari orani, tehdit kokune bir kez). |

## CokenYildiz

- Akort: **Çatlak** · Ses: **Sarsıntı** · Aktif: **Yıldız Düşüşü** (bekleme 14 sn) · Açlık: **Enkaz**
- Yeminler: Çöküş (Overdrive), Kalkan Kıran (Parry), Dövüm (Cadence)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `catlak_damage` | 0.35 | Kirik hedefe isabetin ek hasari, isabet hasarinin orani. Igne Ses yansitmasi 0,4 civari; kirik hedefin kendi hasar carpani bunu zaten buyuttugu icin biraz alti. Ilk deger. |
| `ses_min_tier` | 2 | Sarsinti'nin acildigi en dusuk Tempo kademesi (mevcut kitlerle ayni). |
| `ses_radius` | 2 | Sarsinti halkasinin yaricapi (vurulan hedefin cevresi). Ilk deger. |
| `ses_max_targets` | 4 | Sarsinti'nin etkiledigi en cok cevre rakip: sinirli cevresel baski. |
| `ses_stability` | 0.9 | Cevre rakiplere denge baskisi, isabet hasarinin orani (cekic denge kimligi; ikincil denge kirmaz, en alt %5'te durur). Ilk deger. |
| `ses_health` | 0.2 | Cevre rakiplere kucuk can hasari, isabet hasarinin orani (Yetim Celik Ses dalgasi 0,35'in alti: asil is denge). Ilk deger. |
| `ability_windup` | 0.6 | Hazirlik (sn): cekicin en agir taahhudu; Dash ya da hasar dusurur. Mekanik sure, klibe uydurulmaz. Ilk deger. |
| `ability_offset` | 2.2 | Darbe noktasinin oyuncunun onundeki uzakligi. Ilk deger. |
| `ability_radius` | 2.2 | Darbe alaninin yaricapi. Ilk deger. |
| `ability_damage` | 1.5 | Darbe hasari, silah vurus hasarinin orani (Kanon toplami 1,8'in alti; tek anda alan). Ilk deger. |
| `ability_broken_mult` | 1.5 | Savunmasi kirik rakibe darbe carpani (Catlak kimligi). Ilk deger. |
| `ability_max_targets` | 6 | Darbenin en cok vurdugu rakip. |
| `ability_reach_margin` | 0.6 | Etkinlestirmede hedef aranan ek pay (hedef yoksa bekleme harcanmaz). |
| `enkaz_window` | 10 | Enkaz acligi: iki kirilma arasindaki en uzun sure (sn). Kirilma seyrek oldugu icin genis. Ilk deger. |
| `enkaz_delay` | 0.2 | Kirilmadan sok dalgasina gecikme (sn): okunur bir an. Ilk deger. |
| `enkaz_radius` | 2.4 | Sok dalgasinin yaricapi. Ilk deger. |
| `enkaz_damage` | 0.7 | Sok dalgasi hasari, silah vurus hasarinin orani (Igne Mekik 0,8'in alti). Ilk deger. |
| `enkaz_stability` | 0.5 | Sok dalgasinin denge baskisi, silah vurus hasarinin orani (kirmaz). Ilk deger. |
| `enkaz_max_targets` | 4 | Sok dalgasinin en cok vurdugu rakip (kirilan hedefin kendisi haric). |
| `oath_cokus_tier` | 3 | Cokus'un calistigi Tempo kademesi (Overdrive ekseni). |
| `oath_cokus_mult` | 1.6 | Cokus: Catlak carpani. Ilk deger. |
| `oath_kalkan_mult` | 1.5 | Kalkan Kiran: Parry baskisinin kirdigi hedefte Catlak carpani. Ilk deger. |

## Dikilitas

- Akort: **Hüküm** · Ses: **Sarsılmaz** · Aktif: **Gök Yarığı** (bekleme 14 sn) · Açlık: **Boyun Eğmez**
- Yeminler: Göğüs Geren (Parry), Hükümdar (Overdrive), Ferman (Cadence)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `hukum_window` | 2.5 | Clash'ten sonra hukmun bir saldiriya baglanma suresi (sn). Igne'nin 1,5 sn bag penceresinden uzun: buyuk kilic yavas, Clash sonrasi geri savrulma var. Ilk deger, olculecek. |
| `hukum_damage` | 0.6 | Hukumlu isabetin ek hasari, silah vurus hasarinin orani. Kanon tekrari 0,6 ile ayni; Clash kazanmak tek basina zor bir sart. Ilk deger. |
| `hukum_overwhelm_power` | 1.5 | Ezici Clash zaferinin hukum gucu (normal zafer 1). Ezici band daha dar zamanlama ister. Ilk deger. |
| `hukum_bound_max` | 3 | Hukmu tasiyan saldirinin savurus sonu gelmezse (iptal) hukmun dusme suresi (sn): en uzun buyuk kilic savurusundan uzun, sizinti olmasin. |
| `hukum_max_targets` | 3 | Hukumlu saldirinin ek hasar verdigi en cok rakip: genis savurus kalabaliga hukum dagitir ama sinirsiz degil. |
| `ses_min_tier` | 2 | Sarsilmaz'in acildigi en dusuk Tempo kademesi (Yetim Celik ve Igne Ses'i de 2. kademe). |
| `ses_stability` | 0.8 | Hukumlu isabetin dengeye ek baskisi, isabet hasarinin orani (Yetim Celik akort denge 0,6; agir silah biraz fazla). Ikincil denge hasari kirmaz. Ilk deger. |
| `ses_heavy_mult` | 1.35 | Hukumlu AGIR vurusun hukum carpani (agir taahhut odulu). Ilk deger. |
| `gok_windup` | 0.5 | Hazirlik (sn). Dash ya da hasar hazirligi dusurur: taahhut riski. Mekanik sure, klibe uydurulmaz. Ilk deger. |
| `gok_range` | 3.4 | Yarigin erisimi (dunya birimi): buyuk kilicin uzun erisimi. Ilk deger. |
| `gok_arc` | 150 | Yarigin yay acisi (derece): genis savurus kimligi. Yetim Celik Ses dalgasi 120. |
| `gok_damage` | 1.4 | Yarigin hasari, silah vurus hasarinin orani. Kanon'un 3 x 0,6 toplamindan az ama tek anda ve genis. Ilk deger. |
| `gok_max_targets` | 6 | Yarigin en cok vurdugu rakip. |
| `gok_verdict_mult` | 1.5 | Bekleyen hukmu yutan yarigin carpani (hukum gucuyle carpilir). Ilk deger. |
| `mythic_chain` | 2 | Boyun Egmez icin gereken ardisik kazanilan Clash sayisi. Clash nadir oldugu icin 2. Ilk deger. |
| `mythic_chain_window` | 6 | Iki Clash zaferi arasindaki en uzun sure (sn); asilirsa zincir kopar. Ilk deger. |
| `mythic_power` | 1.3 | Boyun Egmez acikken hukum gucu carpani. Ilk deger. |
| `oath_parry_power` | 1 | Goguste Geren: Kusursuz Parry'nin kurdugu hukmun gucu (Clash zaferine esit; zincire girmez). |
| `oath_hukumdar_tier` | 3 | Hukumdar'in calistigi Tempo kademesi (Overdrive ekseni: en yuksek Tempo). |
| `oath_hukumdar_share` | 0.6 | Hukumdar: ardindaki rakiplere tasinan hukum payi. Ilk deger. |
| `oath_hukumdar_length` | 2.5 | Hukumdar cizgisinin hedefin ardindaki uzunlugu. |
| `oath_hukumdar_width` | 0.6 | Hukumdar cizgisinin yari genisligi. |
| `oath_hukumdar_max` | 3 | Hukumdar'in tasidigi en cok ek rakip. |
| `oath_ferman_power` | 0.6 | Ferman: Olcu kalibinin kurdugu hukmun gucu (Clash'ten kolay elde edildigi icin dusuk). Ilk deger. |

## DogumPencesi

- Akort: **Kanın Çağrısı** · Ses: **Taşan Doğa** · Aktif: **Koparış** (bekleme 12 sn) · Açlık: **Doğum Hakkı**
- Yeminler: İçgüdü (Overdrive), Sıçrayış (Dash), Kanla Karşılık (Demon)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 1.2 | Iki yakin isabet arasinda en cok 1,2 sn: Yetim Celik Soz Kesmem penceresi; pencenin hizli adimina gore. |
| `akort_max_chain` | 4 | Zincir siniri 4: en fazla 4 x %15 = %60 ek denge hasari (Yetim Celik akort_stability_bonus 0,6 ile ayni tavan). |
| `akort_close_range` | 1.8 | Yakin isabet: temas noktasi oyuncudan en cok 1,8 birim (pence erisimi kisa; uzantilar sayilmaz). |
| `akort_stability_per_step` | 0.15 | Basamak basina vurus hasarinin %15'i ek denge hasari (ikincil; gard/denge kiramaz ama denge birikimine yazar). |
| `ses_min_tier` | 2 | Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri. |
| `ses_min_chain` | 2 | Uzanti icin zincir en az 2: once yakinda kan cagrilmali. |
| `ses_reach` | 2.4 | Uzanti erisimi (birim): kisa pencenin disina tasan astral uzanti; Yanki 2,2 ile ayni bant. |
| `ses_damage` | 0.30 | Uzantidaki diger dusmanlara vurus hasarinin %30'u (Yanki 0,35'in biraz alti; saldiri basina bir). |
| `ses_arc_human` | 40 | Insan formunda uzanti yayi 40 derece: muhurlu, dar ve istikrarli. |
| `ses_arc_partial` | 70 | Form oncesinde uzanti yayi 70 derece: kismi donusum. |
| `ses_arc_demon` | 110 | Iblis formunda uzanti yayi 110 derece: acik donusum, genis ve dalgali (Yanki 120 dereceden dar). |
| `ability_range` | 1.8 | Hedef arama erisimi (birim): yakin baski silahi; Kanin Cagrisi yakin esigiyle ayni. |
| `ability_arc` | 100 | Hedef arama yayi (derece): nisanin onundeki en yakin dusman. |
| `ability_windup` | 0.25 | Hazirlik (sn): kisa ve saldirgan; hasar alinirsa pence bosa iner. Klibe uydurulmaz. |
| `ability_reach_slack` | 1.5 | Hazirlik bitince hedef en cok erisimin 1,5 kati uzakta olabilir (kacan hedefe yine de iner, cok uzaga degil). |
| `ability_damage` | 1.2 | Hedefe silah hasarinin %120'si: tek hedef yetenegi; hat/alan yeteneklerinin hedef basi degerinden yuksek. |
| `ability_per_chain` | 0.1 | Tuketilen zincir basamagi basina +%10 (4 basamakta +%40; Dogum Hakki'nda 6'da +%60). |
| `ability_stability` | 2.0 | Silah hasarinin 2 kati ek denge hasari: pencenin yuksek denge hasari kimligi (ikincil; kirma yetkisi yok). |
| `ability_human_focus` | 0.5 | Insan formunda odak: +%50 tek hedef hasari (alan yok). |
| `ability_partial_share` | 0.5 | Form oncesinde odak ve sicramanin yarisi (kismi donusum). |
| `ability_splash_radius` | 1.8 | Iblis sicramasinin hedef cevresindeki yaricapi (birim). |
| `ability_splash_damage` | 0.5 | Iblis sicramasi: cevredeki dusmanlara silah hasarinin %50'si (Igne Sok payi 0,5 ile ayni). |
| `ability_splash_max` | 4 | Sicrama en cok 4 dusmana (sinirli ikincil alan). |
| `mythic_min_tier` | 2 | Yuksek Tempo esigi T2. |
| `mythic_hold` | 4.0 | Esikte kesintisiz 4 sn: surdurme sarti (bir anlik tirmanis yetmez). |
| `mythic_max_chain` | 6 | Aciksa zincir siniri 6. |
| `mythic_bonus` | 0.2 | Aciksa her gercek isabete vurus hasarinin %20'si ek ikincil hasar (dusman basina saldiri basina bir). |
| `oath_overdrive_tier` | 3 | Icgudu: zirve kademesi T3. |
| `oath_overdrive_loss` | 1 | Icgudu: T3'te iska zinciri sondurmez, 1 basamak dusurur. |
| `oath_dash_window` | 1.0 | Sicrayis: kacinmadan sonra yakin isabet icin pencere (sn); pence hizli oldugu icin kisa. |
| `oath_dash_steps` | 1 | Sicrayis: zincire eklenen fazladan basamak. |
| `oath_demon_window` | 1.5 | Kanla Karsilik: Kanli Kabul'den sonra isabet penceresi (sn). |
| `oath_demon_return` | 0.5 | Kanla Karsilik: silah hasarinin %50'si ek hasar (Igne Sok payi 0,5 ile ayni). |

## FayHatti

- Akort: **Fay Baskısı** · Ses: **Artçı** · Aktif: **Fay Kırılması** (bekleme 14 sn) · Açlık: **Kırık Zemin**
- Yeminler: Derin Fay (Overdrive), Ölçülü Kırık (Cadence), Fay Bekçisi (Parry)
- Sabitler: MaxPressure = 4, OverdriveExtraPressure = 2, MythicMinPressure = 3, SesMinPressure = 2

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 1.4 | Ardisik isabetler arasi en uzun ara (sn). Igne'nin dikis baglama penceresi 1.5 sn; tek hedefte biraz daha dar. |
| `akort_max_pressure` | MaxPressure | Baski ust siniri. Dort kombo adimi: tam zincirde baski dolar, sonsuz buyumez. |
| `akort_per_pressure` | 0.06 | Baski basina ek ikincil hasar (isabetin payi). Tam baskida 0.24 ~ Igne Akort yansimasi 0.25. |
| `akort_stability_per_pressure` | 0.15 | Baski basina ek denge hasari (isabetin payi). Tam baskida 0.6 = Yetim Celik Akort denge bonusu. |
| `ses_min_tier` | 2 | Ses kademe esigi (T2). Tablo: T2/T3'te bir sonraki agir isabet. |
| `ses_min_pressure` | SesMinPressure | Artci hazirligi icin en az baski. Iki ardisik isabet: tek vurusla kurulmasin. |
| `ses_heavy_bonus` | 0.35 | T2 artci ek hasari (agir isabetin payi) = Yetim Celik Ses dalgasi 0.35. |
| `ses_heavy_bonus_t3` | 0.5 | T3 artci ek hasari = Igne'nin en yuksek yansima payi 0.5. |
| `ses_heavy_stability` | 0.6 | Artci denge hasari (isabetin payi) = Yetim Celik Akort denge bonusu. |
| `ability_windup` | 0.5 | Fay Kirilmasi hazirligi (sn): uzun ve taahhutlu; Dash ya da hasar iptal eder. |
| `ability_length` | 6 | Yarik uzunlugu (birim). Uzun dogrusal kesik. |
| `ability_half_width` | 0.55 | Yarik yari genisligi (birim). Dar: genis alan silahi degil. |
| `ability_damage` | 1.1 | Yarigin her rakibe ikincil hasari (taban vurus x). Kanon tekrar toplami ~1.8; tek kesik oldugu icin daha dusuk. |
| `ability_per_pressure` | 0.25 | Fay hedefinin bosaltilan baski basina ek hasari (taban vurus x). Tam baskida +1.0. |
| `ability_max_targets` | 6 | Yarigin vurdugu en cok rakip (sinirsiz cok hedef olmasin). |
| `mythic_min_pressure` | MythicMinPressure | Aclik esigi: baski uc ve ustu (tam zincirin cogu). |
| `mythic_heavy_bonus` | 0.3 | Aclikta agir isabetin ek hasari (isabetin payi). T3 artciyla toplami 0.8 ~ Igne Mekik 0.8. |
| `mythic_heavy_stability` | 0.8 | Aclikta agir isabetin ek denge hasari (isabetin payi). Ikincil hasar gard/denge kirmaz. |
| `oath_overdrive_extra_pressure` | OverdriveExtraPressure | Derin Fay: baski sinirina eklenen basamak. |
| `oath_cadence_accent_gain` | 2 | Olculu Kirik: Vurgu isabetinin baski artisi (normal 1). |
| `oath_parry_gain` | 1 | Fay Bekcisi: fay hedefinin saldirisini savusturmanin baski artisi (tehdit basina bir). |

## IkizKiymik

- Akort: **Kıymık Payı** · Ses: **Takip** · Aktif: **İkiz Geçiş** (bekleme 12 sn) · Açlık: **Kesintisiz Kıymık**
- Yeminler: Uzun Adım (Dash), Çift Nota (Cadence), Taşkın Kıymık (Overdrive)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 1.2 | Kacinmadan sonra isabet penceresi. Igne'nin 1,5 sn dikis baglama penceresinden kisa: tek, yakin bir isabeti hedefler; cift bicak saldirisi bu surede rahat cikar. |
| `akort_near_range` | 2.2 | Yakin isabet siniri (oyuncu-hedef, m). Cift bicak erisimi + saldiri adimi; Dash'le uzaklasip uzaktan vurmayi saymaz. |
| `akort_bonus` | 0.30 | Ikiz ek hasar payi. Igne Akort yansimasi 0,25 (cok hedef); burada tek hedef ve gercek kacinma sarti oldugu icin biraz ustu. |
| `akort_lastmoment_mult` | 1.5 | Son an kacinmasi (LastMomentDodge) daha dar zamanlama: pay x1,5 (0,45). Tempo ekonomisindeki son an odul farkiyla ayni yonde. |
| `ses_min_tier` | 2 | Mevcut iki kitte Ses T2'de acilir (Yetim Celik Yanki, Igne Gergin Ip). |
| `ses_follow_delay` | 0.18 | Takip darbesinin gecikmesi: ayri bir ikinci bicak olarak hissedilsin, birincil vurusla ust uste binmesin. |
| `ses_follow` | 0.35 | Takip payi; Yetim Celik Yanki dalgasi 0,35 ile ayni butce (tek hedef). |
| `ability_range` | 4 | Hedef arama menzili (m): Dash mesafesi civari; uzak hedefe isinlanma degil. |
| `ability_cone` | 90 | Nisan konisi (derece): hedef niyet edilen yonden secilir. |
| `ability_behind` | 1.2 | Hedefin arkasina cikis mesafesi (m); duvara carparsa kisalir. |
| `ability_line_half_width` | 0.6 | Gecis yolundaki kesigin yari genisligi (m): yol uzerindeki dusmanlar. |
| `ability_damage` | 0.6 | Kesik basina silah hasari orani. Yetim Celik Kanon tekrari 0,6; iki kesik toplam 1,2. |
| `ability_second_delay` | 0.15 | Ikinci kesigin gecikmesi; bu arada hasar alinirsa duser (taahhut riski). |
| `mythic_pairs` | 2 | Aclik icin art arda kacinma-isabet cifti: iki basarili okuma. |
| `mythic_gap` | 3 | Ciftler arasi en uzun sure (sn): VariedChainTracker'in 3 sn araligiyla ayni olcek. |
| `mythic_charges` | 2 | Aclik acikken bir kacinmanin ikizleyebildigi isabet (ust sinir). |
| `oath_dash_window_mult` | 1.5 | Uzun Adim: pencere x1,5 (1,8 sn). |
| `oath_dash_range_mult` | 1.6 | Uzun Adim: yakinlik siniri x1,6 (~3,5 m): Dash'in ardindan bir adim daha uzaga. |
| `oath_cadence_accent_bonus` | 0.25 | Cift Nota: vurgu isabetinde paya eklenen puan (0,30 -> 0,55). |
| `oath_overdrive_tier` | 3 | Taskin Kiymik T3'te calisir (Overdrive ekseni). |
| `oath_overdrive_radius` | 2.5 | Taskin Kiymik sicrama yaricapi (m). |
| `oath_overdrive_share` | 0.30 | Taskin Kiymik sicrama payi: ikiz payiyla ayni (tek ek hedef). |

## KalanIplik

- Akort: **Hasat** · Ses: **Ölüm Çemberi** · Aktif: **Kaderin Makası** (bekleme 14 sn) · Açlık: **Kaçınılmaz Son**
- Yeminler: Gezgin Biçici (Dash), Son Hasat (Cadence), Kara Tırpan (Overdrive)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `harvest_per_extra` | 0.12 | Ilk hedeften sonraki her hedef icin vurus hasarinin %12'si: uc hedefte %24 (Igne Akort yansitmasi %25 ile ayni bant); tek hedefte 0, tirpanin tek hedef zaafi korunur. |
| `harvest_cap_extra` | 3 | En cok 3 ek hedef sayilir (en fazla %36): sinirsiz carpan yok. |
| `ses_min_tier` | 2 | Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri. |
| `ses_min_targets` | 3 | Cember icin savurusun en az 3 dusmani bicmesi: kalabalik silahi kalabalikta odullenir. |
| `ses_delay` | 0.25 | Ikinci kesigin gecikmesi (sn): ana savurustan ayri okunsun; Kanon tekrarinin 1,5 sn'sinden cok kisa. |
| `ses_radius` | 2.4 | Cember yaricapi (birim): Yetim Celik Yanki 2,2 birim; tam daire oldugu icin benzer erisim. |
| `ses_damage` | 0.30 | Cemberdeki her dusmana silah hasarinin %30'u: Yanki dalgasi 0,35'in biraz altinda (daha cok hedef alir). |
| `ses_max_targets` | 6 | Cember en cok 6 dusmani keser (sinirli ikincil genis kesik). |
| `ability_windup` | 0.4 | Hazirlik (sn): agir tirpan taahhudu; Dash ya da hasar kesigi dusurur. Klibe uydurulmaz. |
| `ability_gap` | 0.2 | Iki agiz arasindaki sure (sn): once on, sonra arka yarim daire. |
| `ability_radius` | 3.0 | Bicme yaricapi (birim): normal tirpan erisiminin biraz ustu. |
| `ability_damage` | 0.8 | Hedef basina silah hasarinin %80'i: Igne Mekik 0,8 ile ayni. |
| `ability_per_extra` | 0.1 | Erisimdeki her ek dusman icin +%10: kalabalikta buyur, tek hedefte buyumez. |
| `ability_extra_cap` | 4 | En cok 4 ek dusman sayilir (en fazla %120): sinirli. |
| `mythic_need` | 2 | Zincire sayilan savurus en az 2 farkli dusmana gercek isabet etmeli (coklu isabet sarti). |
| `mythic_chain` | 3 | Acilma: art arda 3 coklu isabetli savurus. |
| `mythic_window` | 3.0 | Iki coklu savurus arasinda en cok 3 sn; asilirsa yalniz Mitik guc kapanir. |
| `mythic_chain_cap` | 8 | Zincir sayaci ust siniri (gosterim ve tasma korumasi; etkiyi buyutmez). |
| `mythic_thread_life` | 3.0 | Ipligin omru (sn): her yeni bicim yeniler; sonsuz zincir yok. |
| `mythic_thread_max` | 5 | En cok 5 iplikli dusman. |
| `mythic_thread_damage` | 0.4 | Iplikli dusman silahla oldurulunce kalan ipliklilere silah hasarinin %40'i. Bu hasar ikincildir; onun oldurmesi (IndirectKill) iplik tetiklemez. |
| `oath_dash_window` | 1.5 | Gezgin Bicici: kacinmadan sonra savurusun baslamasi icin pencere (sn). |
| `oath_dash_mult` | 1.75 | Gezgin Bicici: tek savurusluk Hasat carpani (uc hedefte %24 -> %42). |
| `oath_cadence_cap` | 5 | Son Hasat: vurgulu savurusta sayilan en cok ek hedef (3 -> 5). |
| `oath_overdrive_tier` | 3 | Kara Tirpan: zirve kademesi T3. |
| `oath_overdrive_threshold` | 2 | Kara Tirpan: T3'te cember icin gereken hedef (3 -> 2). |
| `oath_overdrive_radius_mult` | 1.25 | Kara Tirpan: T3'te cember yaricapi carpani (2,4 -> 3,0). |

## KirikAkor

- Akort: **Ayrık Ses** · Ses: **Kırık Geçiş** · Aktif: **Kırık Beste** (bekleme 13 sn) · Açlık: **Tekrarsız Beste**
- Yeminler: Uzun Beste (Cadence), Kayan Akor (Dash), Taşkın Akor (Overdrive)
- Sabitler: MaxDistinct = 3, CadenceExtraDistinct = 2, MythicMinDistinct = 3, AbilityBaseCuts = 3, AbilityMaxCuts = 5

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 6 | Beste penceresi (sn): iki kalip tamamlama arasi en uzun ara. Kalip 2-4 nota surdugu icin Igne dikisinin (4 sn) ustunde. |
| `akort_max_distinct` | MaxDistinct | Bestedeki farkli kalip ust siniri. Uc: erken acilan kalip sayisi icinde ulasilabilir. |
| `akort_per_distinct` | 0.15 | Farkli kalip basina vurgu isabetine ek ikincil hasar (payi). Uc kalipta 0.45; vurgu seyrek oldugu icin Yetim Celik Ses 0.35'in biraz ustu. |
| `ses_min_tier` | 2 | Ses kademe esigi (T2): yuksek Tempo. |
| `ses_cut_range` | 2.6 | Kirik Gecis kesik erisimi (birim). Yetim Celik Ses dalgasi 2.2'den biraz uzun, daha dar. |
| `ses_cut_arc` | 80 | Kirik Gecis kesik yayi (derece). Yetim Celik dalgasi 120; sinirli tek kesik. |
| `ses_cut_damage` | 0.4 | Kesik hasari (vurgu isabetinin payi) = Igne Ses yansimasi 0.4. |
| `ses_cut_max_targets` | 3 | Kesigin vurdugu en cok rakip (sinirli). |
| `ses_cut_cooldown` | 1.5 | Kesikler arasi en kisa sure (sn): sinirli ek kesik. |
| `ability_range` | 3.2 | Kirik Beste kosulu: bu yaricapta canli rakip yoksa yetenek calismaz, bekleme harcanmaz. |
| `ability_cut_range` | 2.8 | Her kesigin erisimi (birim). |
| `ability_cut_arc` | 100 | Her kesigin yayi (derece). Orta yay; dizi yonu etkinlestirmede kilitlenir. |
| `ability_cut_damage` | 0.45 | Kesik basina ikincil hasar (taban vurus x). Uc kesik 1.35, bes kesik 2.25 (Kanon 3 x 0.6 = 1.8 cevresinde). |
| `ability_cut_swing` | 25 | Kesikler arasi aci kaymasi (derece, sirayla sag/sol): kirik dizi gorunumu. |
| `ability_base_cuts` | AbilityBaseCuts | Taban kesik sayisi. |
| `ability_max_cuts` | AbilityMaxCuts | En cok kesik (taban + bestedeki ek farkli kalip basina bir). |
| `ability_delay_1` | 0.15 | Ilk kesik gecikmesi (sn). Duzensiz ritim: kisa-uzun-kisa-uzun. |
| `ability_gap_1` | 0.4 | 1->2 kesik arasi (sn). |
| `ability_gap_2` | 0.2 | 2->3 kesik arasi (sn). |
| `ability_gap_3` | 0.55 | 3->4 kesik arasi (sn). |
| `ability_gap_4` | 0.25 | 4->5 kesik arasi (sn). |
| `mythic_min_distinct` | MythicMinDistinct | Aclik esigi: tekrarsiz uc farkli kalip. |
| `mythic_cut_mult` | 1.3 | Aclikta Kirik Gecis hasar carpani. |
| `oath_cadence_extra_distinct` | CadenceExtraDistinct | Uzun Beste: farkli kalip sinirina eklenen basamak. |
| `oath_dash_extend` | 2 | Kayan Akor: gercek kacinmanin besteyi uzattigi sure (sn; en cok kacinma anina kadar, sonsuz uzatma yok). |
| `oath_overdrive_cut_mult` | 1.6 | Taskin Akor: Kirik Gecis hasar carpani. |
| `oath_overdrive_extra_targets` | 2 | Taskin Akor: Kirik Gecisin ek hedef sayisi. |

## OndenGiden

- Akort: **Uç Nokta** · Ses: **Ufuk** · Aktif: **Ufku Delen** (bekleme 13 sn) · Açlık: **Dokunulmaz Mesafe**
- Yeminler: İleri Hat (Dash), Sınır (Parry), Ölçülü Adım (Cadence)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `tip_zone` | 0.30 | Uc bolgesi: erisimin son %30'u. Tasarim notundaki temsili %25'ten biraz genis, cunku olcu temas noktasi (collider'in oyuncuya en yakin yuzeyi) uzerinden yapilir; govde merkezi daha ileride kalir. |
| `tip_bonus` | 0.30 | Uc isabeti ek ikincil hasari (vurus hasarinin %30'u). Tasarim notundaki temsili x1,30 ile ayni; Igne Akort yansitmasi %25 ile ayni bantta (her isabette degil, yalniz uc isabetinde). |
| `ses_min_tier` | 2 | Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri. |
| `ses_line_length` | 2.5 | Ufuk saplamasinin vurulan dusmanin ardindaki uzunlugu (birim). Yetim Celik Yanki dalgasi 2,2 birim; dogrusal ve dar oldugu icin biraz uzun. |
| `ses_line_half_width` | 0.35 | Ufuk hattinin yari genisligi: tek sira dusmani deler, yan siralari almaz (mizrak alan silahi degil). |
| `ses_line_damage` | 0.35 | Ufuk hattindaki diger dusmanlara vurus hasarinin %35'i: Yetim Celik Yanki dalgasi ses_wave_damage 0,35 ile ayni. |
| `ability_windup` | 0.35 | Hazirlik (sn): taahhut riski; Dash ya da hasar saplamayi dusurur. Klibe uydurulmaz. |
| `ability_length` | 6.0 | Saplama hatti uzunlugu (birim): normal erisimin yaklasik iki kati; 'ufku delen' uzun dogrusal erisim. |
| `ability_half_width` | 0.45 | Hat yari genisligi: dar cok hedefli; Ufuk'tan biraz genis ki hareketli sira tutulabilsin. |
| `ability_damage` | 0.9 | Hedef basina silah hasarinin %90'i: Igne Mekik 0,8 ve Kanon tekrar 0,6 arasinda ust bant, cunku hat dar ve nisan gerektirir. |
| `ability_tip_zone` | 0.35 | Hattin uzak %35'i uc sayilir (Uc Nokta kimligi yetenege de tasinir). |
| `ability_tip_mult` | 1.6 | Hattin ucundaki hedefe carpan: mesafe ustaligi odulu (0,9 x 1,6 = 1,44 silah hasari). |
| `ability_max_targets` | 5 | Hatta en cok 5 hedef (yakindan uzaga): sinirsiz delme yok. |
| `mythic_chain` | 3 | Acilma: art arda 3 uc isabetli saldiri (Yetim Celik Bitmeyen Olcu 6 akort; uc isabeti daha zor oldugu icin yarisi). |
| `mythic_window` | 2.5 | Iki uc isabeti arasinda en cok 2,5 sn: mizragin daha yavas adim suresine gore Igne dikis penceresinden (1,5) uzun. |
| `mythic_tip_bonus` | 0.55 | Aciksa Uc Nokta bonusu %55 (Igne Ses yansitmasi 0,4 ile Mekik 0,8 arasinda). |
| `mythic_chain_cap` | 8 | Zincir sayaci ust siniri (gosterim ve tasma korumasi; etkiyi buyutmez). |
| `oath_dash_window` | 1.2 | Ileri Hat: kacinmadan sonra saldirinin baslamasi icin pencere; Yetim Celik Soz Kesmem penceresi 1,2 ile ayni. |
| `oath_dash_tip_zone` | 0.55 | Ileri Hat: tek saldirilik genis uc bolgesi (%55); kacinip one cikan oyuncu yarim erisimden de uc sayar. |
| `oath_parry_window` | 1.5 | Sinir: Parry'den sonra uc isabeti icin pencere; Igne dikis baglanti penceresi 1,5 ile ayni. |
| `oath_parry_stability` | 1.0 | Sinir: vurus hasarinin 1 kati ek denge hasari; Igne Teyel oath_teyel_stability 1,0 ile ayni. |
| `oath_cadence_length_mult` | 1.5 | Olculu Adim: vurgulu Ufuk saplamasinin uzunluk carpani (2,5 -> 3,75 birim). |

## SonCinlama

- Akort: **Kusursuz An** · Ses: **Geciken Çınlama** · Aktif: **Tek Çizgi** (bekleme 13 sn) · Açlık: **Zamanın Dışında**
- Yeminler: Sessizlik (Parry), Son Nota (Cadence), Taşkın Çınlama (Overdrive)

| Parametre | Değer | Gerekçe |
|---|---|---|
| `akort_window` | 1.5 | Cinlama suresi: cekirdekteki Parry/Clash acikligi (OpeningTracker.window 1,5 sn) ile ayni pencere. |
| `akort_bonus` | 0.40 | Karsilik ek hasar payi. En dar tetik (Perfect Parry / kazanilan Clash + yeni saldiri, tek hedef, tek isabet): Igne 0,25 ve Yanki 0,35'in ustu. |
| `akort_mark_cap` | 8 | Ayni anda cinlayan en cok dusman (en eski duser): bellek ve istismar siniri. |
| `ses_min_tier` | 2 | Mevcut iki kitte Ses T2'de acilir. |
| `ses_delay` | 0.45 | Cinlamanin gecikmesi: ayri, okunur bir ikinci kesik; hasar alinirsa duser (risk). |
| `ses_echo` | 0.30 | Gecikmeli kesik payi (tek hedef). Yanki 0,35'in biraz alti: zaten akort payi yuksek. |
| `ability_windup` | 0.12 | Hazirlik (sn): Dash ya da hasar kesigi dusurur; katana taahhudu. Klip suresine uydurulmaz. |
| `ability_length` | 3.2 | Kesik uzunlugu (m): orta-uzun katana erisiminin yaklasik iki kati, dar. |
| `ability_half_width` | 0.35 | Kesigin yari genisligi (m): dar, hassas; genis alan degil. |
| `ability_damage` | 1.2 | Hedef basina silah hasari orani. Az hedefe yogun: Igne Mekik 0,8 (cok hedef) ustu, Kanon toplami 1,8 alti. |
| `ability_max_targets` | 2 | Kesigin vurdugu en cok dusman (en yakindan): dar cizgi kalabaligi bicmez. |
| `ability_marked_mult` | 1.5 | Cinlayan dusmana Tek Cizgi carpani: karsilik okumasi odullendirilir. Isareti tuketmez. |
| `mythic_chain` | 3 | Aclik icin art arda karsilik isabeti. |
| `mythic_gap` | 4 | Karsiliklar arasi en uzun sure (sn): dusman saldiri temposuna (2-4 sn) gore. |
| `mythic_chain_cap` | 9 | Zincir sayacinin ust siniri (guc sabit; sayac sonsuz buyumez). |
| `mythic_bonus` | 0.25 | Aclik acikken karsilik payina eklenen puan (0,40 -> 0,65). |
| `oath_parry_window_mult` | 2 | Sessizlik: cinlama x2 (3 sn). |
| `oath_parry_stability` | 0.8 | Sessizlik: karsilik isabetinde vurus hasarinin 0,8'i denge hasari (ikincil; gard/denge kirmaz). |
| `oath_cadence_window` | 1 | Son Nota: kalip tamamlaninca cinlama suresi (sn); savunma kaynakli cinlamadan kisa. |
| `oath_overdrive_tier` | 3 | Taskin Cinlama T3'te calisir. |
| `oath_overdrive_hits` | 2 | Taskin Cinlama: bir cinlamanin yettigi karsilik isabeti (ust sinir). |

