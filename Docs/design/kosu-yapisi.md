# Koşu yapısı (Dalga 2, Hat 2A — 2026-12-04)

Ana koşunun oda düzeni, elit odaları, yer tutucu boss'lar, arena nesnelerinin akışa yerleşimi ve süre hesabı. Kalıp kullanıcı onaylıdır (hikaye-temeli.md bölüm 8); oda içerikleri, sayılar ve süre tahmini asistan önerisidir, oynanışta ölçülmedi.

Kod: `RunLayout` (saf; kalıp, denetim, süre tahmini), `RouteChapterSO.commonRooms`, `RouteFlow.ApplyCommonSection` / `IsFormChoiceRoom`. Veri: `Resources/RouteChapter.asset`, `ScriptableObjects/Rooms/`, `ScriptableObjects/Enemies/YerTutucu/`, `ScriptableObjects/Bosses/Boss_YerTutucu_*`. Varlıkları yazan betik: `Tools/Balance/kosu_yapisi_uygula.py` (tekrar çalıştırılabilir, GUID'leri korur).

## Kalıp

| Bölüm | Odalar | Sonda |
|---|---|---|
| Ortak A | 3 savaş | mini boss |
| Ortak B | 2 savaş + 1 elit | ilk büyük boss |
| Ortak C | 2 savaş | Büyük Şeytan → **form seçimi** |
| Rota I | 2 savaş | rota bossu |
| Rota II | 2 savaş + 1 elit | ebeveyn bossu → **ikinci seçim** |
| Son | ("öldür" ise) öbür ebeveyn | Reddedilen Yarı |

Toplam: bırak dalı 19 oda, öldür dalı 20 oda. Son boss'a kadar 4 (bırak) ya da 5 (öldür) boss; mini boss bu sayıya girmez.

**Ortak bölüm artık veride.** `RouteChapterSO.commonRooms` ana koşunun form seçimine kadarki 11 odasıdır; `RunManager.Awake` içinde `RouteFlow.ApplyCommonSection` sahnedeki `roomSequence`'i bu listeyle değiştirir. Gameplay sahnesine dokunulmadı. Liste yalnız sahne listesinde Büyük Şeytan odası varsa uygulanır, dilimde (`SaveSandbox.Active`) uygulanmaz; editör test akışı (`EditorTestFlow`) sonradan çalıştığı için yine önceliklidir. Form seçimi yalnız `formChoiceBossRoom`'dan sonra açılır; mini boss ve ilk büyük boss açmaz. `TempoBuild` ön kontrolü ortak bölümü denetler: test odası yok, her odanın prefab'ı var, son oda form seçimi odası.

### Oda listesi

| # | Oda | Ad | Arena | Tür | İçerik |
|---|---|---|---|---|---|
| A1 | Room_03 | Kırık Eşik | devrik (kırık) | savaş, kolay | Piyade, Kıymık Sırtlı, Başsız Kâhin; 2. dalgada Kapanan Halka |
| A2 | Room_04 | Fay Geçidi | fay (kırık) | savaş, kolay | Piyade, Kapanan Halka, Yatay Göz; Suikastçı |
| A3 | Room_01 | (mevcut) | meydan (kırık) | savaş | mevcut |
| A4 | Room_MiniBoss | Boş Kalıp | boş kalıp | **mini boss** | Örs Parçası (3A) |
| B1 | Room_02 | (mevcut) | devrik (kırık) | savaş | mevcut |
| B2 | Room_05 | Yıldız Meydanı II | meydan (kırık) | savaş | Muhafız, Düellocu, Dikişçi dahil karma |
| B3 | Room_Elite_Ortak | Fay Yarığı: Elit | fay (kırık) | **elit** | elit Düellocu; elit Kapanan Halka |
| B4 | Room_Boss_Ilk | Yıldız Meydanı: Saniye Bekçisi | meydan (kırık) | **ilk büyük boss** | ön dalga + Saniye Bekçisi (yer tutucu) |
| C1 | Room_06 | Devrik Avlu | devrik (kırık) | savaş | olası elit Piyade; Muhafız + Kilit Yüzlü |
| C2 | Room_07 | Fay Kıyısı | fay (kırık) | savaş, zor | olası elit Düellocu ×2 |
| C3 | Room_Boss | (mevcut) | zincir kuyusu | **Büyük Şeytan** | form seçimi |

İnsan rotası (Şeytan Kalesi): Route_Human_01, Route_Human_02 (Kıymık Sırtlı grubu olası elit), **Room_Boss_Komutan** (taht salonu; Kralın Komutanı), Route_Human_03, Route_Human_04 (olası elit Başsız Kâhin), **Route_Human_Elite** (elit Başsız Kâhin; elit Suikastçı) → Demon King.

İblis rotası (İnsan Krallığı): Route_Demon_01, Route_Demon_02 (Yatay Göz grubu olası elit), **Room_Boss_Sovalye** (saray avlusu; Heroine'in Şövalyesi), Route_Demon_03, Route_Demon_04 (olası elit Yatay Göz), **Route_Demon_Elite** (elit Dikişçi; elit Muhafız) → Heroine.

Olası elit şansı 0,3. Rota elitleri, kahramanın kendi tarafındaki düşmanları karşı tarafa çeviren `RouteEnemySubstitution`'dan sonra da elit kalsın diye karşı taraftan seçildi.

## Elitler

- Denge-1-tur bandı: elit, standardın ×1,8'i. Çalışma anında can = profil × V3 sınıf çarpanı (`EnemyClassTuning.healthMultiplierV3[Elite] = 1,15`). 11 elit profilinin `healthMultiplier`'ı 1,55'e çekildi: 1,55 × 1,15 = 1,78. Hasar çarpanları değişmedi.
- Elit odası: iki dalga, her dalgada bir zorunlu elit (yoğunluk katmanının "dalga başına yaklaşık bir elit" bütçesine uyar).
- **Aşama 3 tehlike kuralları akışta görünür:** her elit odası bir tehlike kuralını sahneye taşır. Ortak B'de elit Kapanan Halka (kararsız çekirdek), insan rotasında elit Başsız Kâhin (patlayan mermi), iblis rotasında elit Dikişçi (tuzak bağı). Koşu her iki rotada da üç kuraldan ikisini mutlaka gösterir.

## Yer tutucu boss'lar

**Hepsi açıkça yer tutucudur:** görünen adın sonunda "(yer tutucu)" yazar, veri `Enemies/YerTutucu/` klasöründedir, profil adları `Boss_YerTutucu_*`'dır. Mevcut boss gövdelerini kendi ad, can ve hasarlarıyla kullanırlar. Gövde `EnemySO.bodyStandIn` alanından gelir: `CharacterVisualCatalogSO.EnemyFor` önce veri adını, sonra bu alanı, en son sınıf adını dener. Ganimet tablosu boş, altın can/25. Gerçekleri 3A (mini boss) ve 3F (büyük boss'lar) yapar. Mini boss 3A'da gerçek oldu: Örs Parçası (`ors-muhur.md`); aşağıdaki tabloda yer tutucunun ilk değerleri durur.

| Rol | Ad | Gövde | Can | Kılıç vuruşu (×23,3) | Hasar | Hamleler |
|---|---|---|---|---|---|---|
| Mini boss | Kırık Kalıp | Büyük Şeytan'ın Yankısı | 700 | 30 (mini band 25–35) | 17 | Yankı profili |
| İlk büyük boss | Saniye Bekçisi | varsayılan Boss gövdesi | 950 | 41 (alt uç) | 19 | faz 1 Kombo, Gecikmeli Vuruş, Yer Vuruşu; faz 2 (%60) Sıçrama, Mermi Halkası, Gecikmeli Vuruş; faz 2 bekleme ×0,75 |
| İnsan rota bossu | Kralın Komutanı | Demon King | 1150 | 49 | 21 | Demon King profili |
| İblis rota bossu | Heroine'in Şövalyesi | Heroine | 1100 | 47 | 21 | Heroine profili |

Mini boss verisinde sınıf MiniBoss'tur (ganimet rolü `LootDefaults`'ta artık boss'tan önce bakılır). Gövdesi `EnemyBoss` olduğu için savaşta Boss sınıfında çalışır: levha %6 vurur, boss sersemleme kuralları geçerlidir. Bu bilerek yapıldı; 700 canlı düşmana levhanın %45'i fazla gelirdi.

## Arena nesneleri ve akış

Arena verisi (`Tools/AssetStudio/specs/environments`):

| Arena | Levha | Kristal | Yarık | Kosuda |
|---|---|---|---|---|
| meydan (kırık) | 3 | 2 | var | A3, B2, B4 (ilk büyük boss), insan rotası 3 |
| meydan (bütün) | 3 | 2 | var | iblis rotası 3 |
| devrik (kırık) | 2 | 2 | yok | A1, B1, C1, insan rotası 2 ve 4 |
| devrik (bütün) | 2 | 1 | yok | iblis rotası 2 ve 4 |
| fay (kırık) | 2 | 1 | var | A2, B3 (elit), C2, insan rotası 1 ve elit |
| fay (bütün) | 1 | 1 | var | iblis rotası 1 ve elit |
| boş kalıp | 0 | 2 | yok | mini boss |
| taht salonu / saray avlusu | 1 / 2 | 2 / 1 | yok | rota bossları |
| zincir kuyusu | 2 | 0 | yok | Büyük Şeytan |

- **Ortak A nesneleri sırayla tanıtır:** devrik (levha ve kristal, yarık yok) → fay (yarık) → meydan (üçü birden, en çok levha). Oyuncu ilk mini boss'a gelmeden üç nesneyi ayrı ayrı görmüş olur.
- **Elit odaları fay arenasındadır:** yarık var, levha meydandakinden az (kırıkta 2, bütünde 1). Levha elite canının %45'ini vurduğu için meydan gibi levhası bol bir arena eliti kolayca yarılatırdı; fayda bu bir fırsat olarak kalır. Bu seçim `eliteFalls` yanıtından bağımsız çalışır: elitler yarığa düşmezse yarık, oyuncu ile menzilli elit arasında bir engel olur; düşerse ağır vuruşla kazanılan bir ödül olur.
- **Mini boss levhasız arenada:** boş kalıpta yalnız iki kristal siper var. Mini boss'un mermisi artık siperde söndüğü için kristaller orada gerçek sığınak olur.
- Rota bossları efendilerinin salonunda dövüşür. Bu salonlarda levha boss'a %6 vurur, yarık yok. Nesneler orada ön dalgayı ve siperi etkiler.

**Karar (kullanıcı, 2026-12-04):** elitler yarığa düşer, ama önce tutunur. Elitler tutunarak düşer (kullanıcı kararı 2026-12-04): kenarda ağır darbe alan elit hemen düşmez, `eliteTeeterSeconds` (1,1 sn) boyunca kenarda tutunup sendeler; yerinde sabit ve sersemdir. Bu sürede gelen ikinci bir birincil vuruş (ağır olması ya da yarığa bakması gerekmez; aynı savuruşun ilk 0,18 sn'deki isabetleri sayılmaz) onu düşürür. Gelmezse elit toparlanır ve yarıktan geri itilir. Yarık böylece fay arenasında ağır vuruşla açılıp ikinci vuruşla kazanılan bir ödül olur.

## Boss mermisi düzeltmesi

`BossProjectile`, katı engeli "Environment" katmanıyla tanıyordu. Bu katman projede yok (`LayerMask.NameToLayer` −1 döner); Astral arena duvarları ve engelleri Default katmanında olduğundan boss mermisi duvarlardan geçiyordu. Mermi artık `Projectile` ile aynı kuralı kullanır:

- Yarık (`ProjectilePassThrough`) geçirir.
- Canlı duvar yalnız saptırılmış mermiyi keser.
- Environment katmanı (varsa) engeldir.
- Tetikler, Player/Enemy etiketi, `IDamageable`, öbür mermiler, düşman ya da oyuncu alt nesneleri engel değildir.
- Geri kalan katı collider engeldir.

Katman eklenmedi; "Environment" adını kullanan başka yerler (Hub duvarları, gard perk'leri, kamera maskeleri) etkilenirdi.

**Boss zorluğu değişir:** mermi kalıpları (halka, yelpaze) artık siperde ve duvarda söner. Kristal ve sütun arkası gerçek bir sığınak olur, duvar dibinde durmak güvenli hale gelir. Mermi boss'ları biraz kolaylaşır.

## Süre hesabı

Usta oyuncu için oda başına tahmin (dakika):

| Oda türü | En az | En çok | Gerekçe |
|---|---|---|---|
| Savaş | 0,9 | 1,2 | 2 dalga, yaklaşık 15 düşman |
| Elit | 1,2 | 1,6 | savaş + iki elit |
| Mini boss | 1,0 | 1,5 | yaklaşık 30 vuruş |
| Boss | 1,5 | 2,5 | 40–60 vuruş + fazlar |

Bunlara eklenenler:
- Oda arası (kapı, ödül, yükleme): 0,15–0,25 dk.
- Koşu başı Hub: 1–2 dk.
- İlk oynayış: savaş süreleri ×2. Geçiş ve Hub çarpılmaz.

| Oyuncu | Bırak (19 oda) | Öldür (20 oda) | Hedef |
|---|---|---|---|
| Usta | 24,5–36,9 dk | 26,2–39,7 dk | 20–30 dk |
| İlk oynayış | 45,3–67,3 dk | 48,5–72,6 dk | 40–70 dk |

Örnek, usta alt sınır (bırak): Hub 1 + 11 savaş × 0,9 + 2 elit × 1,2 + mini boss 1,0 + 5 boss × 1,5 + 18 geçiş × 0,15 = **24,5 dk**.

İlk oynayış tahmini hedefin içinde; öldür dalının üst ucu 70'i 2,6 dk aşıyor. Usta tahmininin alt yarısı hedefin içinde, üst ucu 30'u aşıyor. Hesap `RunLayout.Estimate`'tedir; harness elle hesabı denetler.

**Çelişki:** denge-1-tur usta oyuncuda boss başına 2–3 dk hedefliyor. Bu tabloda boss 1,5–2,5 dk sayıldı. Boss 2–3 dk sürerse usta koşusu (bırak) 27–39,4 dk olur ve 20–30 hedefini ancak alt ucunda tutturur.

## Özgün ve riskli fikirler

- **Rota bossu efendisinin provasıdır.** Kralın Komutanı, Demon King'in gövdesini, hamle havuzunu ve taht salonunu ödünç alır; Heroine'in Şövalyesi de Heroine'inkileri. Oyuncu ebeveyn bossuna gelmeden onun hamle dilini daha zayıf bir elden öğrenir; ebeveyn savaşı tanıdık ama daha ağır gelir. *Risk:* aynı gövde ve arena iki kez görülür, "aynı boss iki kere" hissi verebilir. Yer tutucu olduğu için 3F bu fikri tutar ya da bırakır.
- **İlk büyük boss kendi salonunda değil, Yıldız Meydanı'nda.** Oyuncunun üç kez savaştığı tanıdık meydanda, levha ve yarığın yanında çıkar. Boss'un ilk dalgası meydanın nesnelerini harcatır; boss gelince arena "kullanılmış" olur. *Risk:* boss savaşı tanıdık zeminde sıradan görünebilir. Levha boss'a %6 vurduğu için nesneler boss'u değil yalnız ön dalgayı etkiler.

## Doğrulama

- `bash Tools/compile-check.sh`: iki derleme birimi 0 hata.
- `bash Tools/OmurgaHarness/run.sh`: 588/0. Yeni gruplar 27–30: kalıp, süre (elle hesap), elit ×1,8, rota verisinin kalıba uyması, yer tutucu adları ve vuruş bantları.
- `bash Tools/OverhaulHarness/run.sh`: 5298/0. Boss profili sayımı "6 kalıcı + 4 yer tutucu" olarak ayrıldı; yer tutucu hamle setleri de mevcut hamle doğrulamasından geçiyor.
- İzole Unity (kopya, test kaydı `TempoBlade_AstralTest`, kullanıcı kayıtları her koşuda aynı kaldı):
  - `-tbKosu` (`AstralGameplayPlaytest.Kosu.cs`, koşu h2a-kosu3): **127/127**, 0 hata. Denetlenenler:
    - Ortak bölüm veriden geliyor ve kalıba uyuyor; 11 oda sırayla oynanıyor.
    - Form seçimi mini boss ve ilk büyük boss sonrası açılmıyor, Büyük Şeytan sonrası açılıyor.
    - Seçim, rota odalarını ve ebeveyni sırayla ekliyor; iki rotanın 12 odası oynanıyor.
    - Dört yer tutucu boss doğru ad, can ve ödünç gövdeyle doğuyor (BossEcho, Boss, DemonKing, Heroine).
    - Üç elit odasının her birinde iki elit var.
    - Boss mermisi arena duvarında sönüyor, yarıktan geçiyor.
  - `-tbRooms` (bütün odalar, yeni 14 oda ve bütün boss odaları dahil): **216/216**. Aşama 3: **9/9**. Dilim: **26/26**. V1: 25/26; düşen tek denetim bilinen `isoStageIzoleUrun`.
  - Makinede editör test akışı (`EditorTestFlow`) açık. Kullanıcı ayarı olduğu için değiştirilmedi; senaryo ortak bölümü aynı yoldan yeniden uyguluyor.
  - İlk koşuda (h2a-kosu1) mini boss odasından sonra oyun zamanı durdu. Teşhisli iki koşuda bu tekrarlanmadı; neden bulunamadı.

## Açık konular

1. ~~Elitler yarığa düşsün mü~~ Karar verildi: tutunarak düşer (yukarıda). Oyunda denenince tutunma süresi (1,1 sn) ayarlanabilir.
2. Süre ölçülmedi (3E). Usta hedefini kesin tutturmak gerekirse Ortak A'yı 2 savaşa indirmek yaklaşık 1 dk kazandırır. Asıl belirleyici boss süresidir.
3. ~~Mini boss sistemi kullanılacak mı~~ 3A'da kaldırıldı: kullanılmıyordu; mini boss odası dalgalarla oynanır (`ors-muhur.md` §3).
4. İlk büyük boss varsayılan Boss gövdesinde ve bu gövde Büyük Şeytan'ınkiyle aynı. Ortak bölümde aynı görünüş iki kez çıkıyor; 3F'ye kadar bilinen bir açık.
5. Arena tekrarları: 11 ortak odada üç oda arenası dönüyor (devrik ×3, fay ×3, meydan ×3). Yeni arena gelene kadar tekrar hissedilebilir.
6. Elit odalarında levha az ama var; levha elite canının %45'ini vurur. Elit odasında bu bilinçli bir fırsat, ama elit ölüm süresini oynanış ölçümüyle denetlemek gerekir.
