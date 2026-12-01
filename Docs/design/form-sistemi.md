# Form sistemi: İnsan ve İblis

Durum: **tasarım taslağı, onaylandı (2026-11-26).** Kod yazılmadı. Sayılar ilk öneridir ve oynanarak ayarlanacak.

## 1. Amaç

Kahraman yarı insan yarı iblistir. Hikâyede büyük bir şeytan bossunu tek başına yenerken kim olacağını seçer:

- **İnsan, "Kırık Boynuz":** Herkesin önünde boynuzlarını kırar. Rotası şeytan kalesine, babası Demon King'e çıkar.
- **İblis, "Kana Teslim":** Kanına teslim olur. Rotası insan krallığına, annesi Heroine'e çıkar.

Bu seçim yalnız görünüşü ya da hikâyeyi değil, **oynanışın kendisini** değiştirmeli. İki form neredeyse iki ayrı oyun gibi hissettirmeli.

- İnsan teması: **kontrol, zamanlama, dayanıklılık.**
- İblis teması: **risk, öfke, akış.**

## 2. Temel kararlar (kullanıcı, 2026-11-26)

| Konu | Karar |
|---|---|
| Seçim sıklığı | Kayıt başına bir kez. İleride nadir bir değişim eşyasıyla değiştirilebilir. |
| Oynanış farkı | Radikal: vuruş, dash, parry, çarpışma, tempo ve iyileşme forma göre farklı çalışır. |
| Skill ağacı | Form, T3 perklerini açar. İnsan ve İblis farklı T3 perkleri açar. |
| Düşmanlar | Rotaya göre taraf: İnsan rotasında çoğunlukla şeytanlar, İblis rotasında çoğunlukla insanlar. |

## 3. Form durumları

| Durum | Ne zaman | Oynanış |
|---|---|---|
| **Karma** (`None`) | Seçimden önce | Bugünkü oynanış: parry, çarpışma, dash ve kombo olduğu gibi. Tempo yükseldikçe görünüş iblisleşir. |
| **İnsan** (`Human`) | İnsan seçildikten sonra | Bölüm 4'teki İnsan sütunu |
| **İblis** (`Demon`) | İblis seçildikten sonra | Bölüm 4'teki İblis sütunu |

Karma durum bir "öğrenme" evresidir: oyuncu iki tarafın araçlarını da tadar, sonra birinden vazgeçer.

## 4. Eylemlerin forma göre davranışı

| Eylem | İnsan: Kırık Boynuz | İblis: Kana Teslim |
|---|---|---|
| **Vuruş** | Ritimli 3'lü kombo. Doğru anda basılan vuruş "ritim vuruşu" olur ve ekstra hasar verir. Erken basmak kombonun ritmini bozar. | Sonu olmayan zincir kombo; bastıkça hızlanır. T2'den itibaren her vuruş can çalar. |
| **Dash** | **Adım:** kısa mesafe, uzun dokunulmazlık. Saldırıdan son anda kaçılırsa zaman kısa süre yavaşlar ve karşı saldırı penceresi açılır. | **Gölge Atılması:** düşmanların içinden geçer, geçtiği herkese hasar verir. Dokunulmazlık kısa, bekleme süresi tempo yükseldikçe kısalır. |
| **Parry** | Geniş pencere (+%20). Mükemmel parry otomatik karşı vuruş (riposte) yapar; mermi nişanlanan yöne geri yollanır. | **Parry yok.** Aynı tuş **Kanlı Kabul** olur: darbeyi bile bile yersin, hasarın yarısını alırsın, kalan yarısı tempoya ve bir sonraki vuruşun hasarına eklenir. |
| **Çarpışma** | Zayıflar: daha az tempo verir ama gard kırma etkisi kalır. Ana araç parry'dir. | Ana silah: düşmanı savurur, zincir çarpışmada her temas hasar verir. |
| **Tempo** | Yavaş düşer (%40 daha yavaş), hasar alınca yarı ceza. T3 hasar çarpanı 1.7×. T3'e geç çıkılır, orada uzun kalınır. | %30 daha hızlı dolar, 1.5× hızlı düşer, hasar cezası 1.5×. T3 hasar çarpanı 2.4×. T0'da **Açlık**: hasar %20 azalır. |
| **Can** | Normal iyileşme (tempo kademesine bağlı yenilenme dahil). | İyileşmenin çoğu can çalmadan gelir; tempo yenilenmesi yarıya iner. |
| **İnfaz (T3)** | Tek hedefe temiz infaz; infazdan sonra tempo düşmez. | Alan infazı: kan patlaması çevredeki düşmanlara da hasar verir. |

### Tasarım notları
- İblis'te parry'nin tamamen kalkması bilinçli ve cesur bir karar. Oynanınca çok sert gelirse yedek plan: "parry var ama dar pencereli ve karşı vuruşsuz".
- Parry'lenemez kızıl uyarılı ağır saldırılar iki formda da kuralı korur. İnsan bunlardan Adım ile kaçar, İblis Kanlı Kabul ile yer.
- Karşılaştırma ölçütü: aynı odayı iki formla oynayan oyuncu "farklı bir silah kullandım" demeli, "aynı silah biraz güçlendi" dememeli.

## 5. Skill ağacı: forma bağlı T3 bölgeleri

Dört eksenin (Ritim, Dash, Aşırı Yük, Parry) her birine iki T3 bölgesi eklenir:

| Eksen | İnsan bölgesi (örnek yön) | İblis bölgesi (örnek yön) |
|---|---|---|
| Ritim (Cadence) | Ritim vuruşu penceresi ve hasarı | Zincir kombo hızlanması ve can çalma |
| Dash | Son anda kaçma, zaman yavaşlaması | Gölge Atılması hasarı, bekleme süresi |
| Aşırı Yük (Overdrive) | T3'te kalma süresi, ceza azaltma | T3 patlaması, Açlık'ı hafifletme |
| Parry | Riposte, mermi geri yollama | Kanlı Kabul'ün dönüşüm oranı ve hasar bonusu |

Her bölgeye 3-5 düğüm. Seçilmeyen formun bölgesi görünür ama kilitli kalır; oyuncu öbür yolu görüp merak etsin.

## 6. Değişim eşyası (sonraki aşama)

- Ad önerisi: **Çatlak Ayna.**
- Nadir eşya; tüccar ya da demirciden çok yüksek bedelle alınır.
- Formu öbür tarafa çevirir. Eski formun T3 düğümleri sıfırlanır, harcanan puanlar geri verilir.
- İlk sürümde yok; önce kayıt başına tek seçim oynanıp denenir.

## 7. Run yapısı

- **İlk seçimden önce:** Ortak bölüm → büyük şeytan bossu → **form seçimi** → rotaya özel bölüm → ebeveyn bossu → son boss.
- **Seçim yapılmış kayıtta (öneri, onay bekliyor):** Büyük şeytan bossu "yankı" olarak döner, seçim ekranı çıkmaz, run doğrudan seçilen rotaya geçer.
- Düşman tarafları (önceki öneri): İnsan düşmanlar Melee, Duelist, Deadeye, Trapper, Warden, WardenLinker; şeytan düşmanlar Caster, Kamikaze, Assassin, Dasher, Resonator ve yeni Demon Soldier. İnsan rotası çoğunlukla şeytanlarla, İblis rotası çoğunlukla insanlarla savaşır.

## 8. Görsel (önceden onaylı)

- Kılıç tempo sayacı formu gösterir (`TempoBladeMeterUI.SetForm`): İnsan kırık boynuz, gümüş, yalnız cyan; İblis boynuz ve kanat hep açık, kızıl halka, T3'te kızıla akan bıçak.
- Form seçim ekranı Claude Design tuvalinde onaylı: "Boynuzu kır" / "Kanına teslim ol", geri alınamaz uyarısı.

## 9. Koddaki bağlantı noktaları (uygulama için)

Bu liste kod okumasıyla çıkarıldı; uygulamada doğrulanmalı.

> **2026-12-02:** Bu bölümde ve 10. bölümde geçen eksen sistemi (`AxisProgressionManager`, `FormOverlaySO`, `*PerkController`, `HeroFormT3Setup`, `HeroFormEffectKeys`, `SkillTreePanelUI`, form T3 düğümleri) koddan silindi. Yerini v1.1 beceri ağacı aldı. Anlatım tarihçe olarak duruyor.

| Parça | Mevcut kod | Yapılacak |
|---|---|---|
| Form durumu | `TempoBladeForm {None, Human, Demon}` yalnız `TempoBladeMeterUI` içinde | Oyun genelinde tek kaynak (örneğin `FormManager`); kalıcı kayda yazılır, değişince olay yayınlar. |
| T3 kapıları | `FormOverlaySO` ve `AxisProgressionManager.IsFormGatePassed` hazır, affinity kayıtta saklanıyor; FormOverlay asset'i ve T3 düğümü yok | Tek bir `FormOverlaySO` (pozitif = İnsan, negatif = İblis). Seçimde affinity ±max yapılır, T3 düğümlerine `regionTag` verilir. |
| Tempo farkları | `TempoManager` çarpanları sabit kodlu; Overdrive/Cadence için çarpan ayar yöntemleri var | Forma göre kazanç, düşüş, ceza ve T3 çarpanı. |
| Vuruş | `PlayerCombat` | Ritim vuruşu (İnsan) ve sonsuz zincir + can çalma (İblis). |
| Dash | `PlayerController`, `DashPerkController` | Adım ve Gölge Atılması. |
| Parry / Kanlı Kabul | `PlayerCombat` parry, `ParryBladeGuard`, `ParryPerkController` | İblis'te parry tuşunu Kanlı Kabul'e yönlendirme. |
| Çarpışma | `BladeClash` (ayarlar static alan) | Forma göre tempo, savurma ve zincir hasarı. |
| İnfaz | `PlayerFinisherController`, `FinisherSO` | Forma göre tek hedef ya da alan. |

## 10. Önerilen uygulama sırası

1. Form durumu ve kayıt; sayaç bağlantısı; geçici seçim (test menüsü). **Yapıldı (2026-11-26, Roslyn 0 hata, Unity'de denenmedi):** `Core/HeroForm.cs` (`TempoBladeForm` enum'u buraya taşındı + `HeroFormState`: `Current`, `SetForm`, `OnFormChanged`), `SaveData.heroForm` (metin, eski kayıtta "None"), `TempoBladeMeterUI.followHeroForm`, menü `TempoBlade/Form (Test)/` (yalnız Play Mode).
2. Tempo farkları. **Yapıldı:** tüm sayılar `ScriptableObjects_Data/HeroFormTuningSO.cs` içinde (`HeroFormProfile`; Karma profili bugünkü oynanışı birebir korur). Asset yoksa kod varsayılanları çalışır; ayarlamak için `TempoBlade/Form (Test)/Ayar Asset'ini Olustur veya Sec` → `Resources/HeroFormTuning.asset`. `TempoManager`: kazanç, düşüş, hasar cezası, kademe hasar çarpanı, can yenilenmesi forma göre.
3. Kanlı Kabul ve riposte. **Yapıldı:** `Player/HeroFormController.cs` (oyuncuya çalışma anında eklenir, prefab değişmez). İblis'te parry tuşu Kanlı Kabul açar (`PlayerController.OnParry`), `PlayerCombat.TakeDamage` hasarı emer ve tempo cezasını atlar. İnsan'da yakın dövüş parry'si riposte yapar; parry penceresi `ParrySystem.externalWindowMultiplier` ile genişler.
4. Dash, vuruş, çarpışma, infaz. **Yapıldı:** İnsan formunun kendi dash dokunulmazlığı (`PlayerController.GrantFormInvulnerability`, perk bayrağından bağımsız), son anda kaçış (uyarısı bitmek üzere olan yakın düşman → zaman yavaşlar + karşı saldırı bonusu), ritim vuruşu (kombo penceresinin son yarısı). İblis'te dash düşmanların içinden geçer ve temasla hasar verir, bekleme süresi tempoyla kısalır, kombo son adımdan sonra başa döner ve her turda hızlanır, can çalma (T2+). Çarpışma (`BladeClash`) forma göre tempo/denge/savurma/can hasarı. İnfaz: İnsan'da tempo sıfırlanmaz ama **T2 başına iner** (aksi halde T3 infazı arka arkaya yapılabilirdi; tasarımdaki "tempo düşmez" yerine), İblis'te kan patlaması.
5. Seçim ekranı. **Yapıldı:** `UI/FormChoiceUI.cs`. Boss odası temizlenince form seçilmemişse açılır (`RoomManager.RoomCleared` → `FinishRoomCleared`), iki tıklamayla onay, kayda yazar. Seçim yapılmış kayıtta ekran çıkmaz (boss "yankı" içeriği yok).
6. T3 düğümleri. **Yapıldı (asset'ler Unity'de menüyle üretilecek):** `Editor/HeroFormT3Setup.cs`, menü `TempoBlade/Skill Tree/Form T3 Asset'lerini Olustur`: `Data/SkillTree_Form/` altında `hero_form` FormOverlay'i ve 4 eksen × (3 İnsan + 3 İblis) = 24 düğüm; her eksenin T2 odak düğümünden zincir, rütbe 9/10/11 (tier 3'ün varsayılan rütbesi 12, en yüksek rütbe 11 olduğu için). Etkiler yüzde StatModifier: `HeroFormEffectKeys` → `HeroFormTuning.Active` etkin profili. Kapı: `AxisProgressionManager.SyncHeroFormAffinity` (İnsan +1, İblis −1); öbür formun açık T3 düğümleri build'e girmez. Arayüz yerleri `SkillTreePanelUI` (İnsan sol sütun, İblis 4. sütun, 8–10. satır).
7. Düşman tarafları. **Yapıldı (asset'ler menüyle atanacak):** `EnemySO.faction` + `routeCounterpart`, `Core/RouteEnemySubstitution.cs` (form seçilmişse kahramanın kendi tarafındaki düşman %75 olasılıkla karşılığına döner; boss odası hariç; değişen düşman elit doğmaz). Menü `TempoBlade/Form (Test)/Dusman Taraflarini Ata` (yalnız boş alanları doldurur). Demon Soldier **yapılmadı** (yeni model gerekir).
7b. Rota bölümü. **Yapıldı (2026-11-27, kullanıcı kararları: yankı bossu, ikinci seçim, son boss = öbür form, rota başına 3 oda + boss):**
   - Akış: ortak bölüm (`RunManager.roomSequence`) → büyük şeytan (`Room_Boss`; form seçilmiş kayıtta `Room_BossEcho`, yarı canlı) → rota başına 3 oda → ebeveyn bossu → **ikinci seçim** (diğerini de öldür / bırak) → [öldürülürse diğer ebeveyn bossu + "zaman durdu" metni] → son boss (kahramanın öbür formu) → son metni (form × seçim = 4 son) → run biter.
   - Kod: `ScriptableObjects_Data/RouteChapterSO.cs` (veri + metinler), `Core/RouteFlow.cs` (akış), `RunManager` run'a özgü rota uzantısı (`AppendRouteRoom`, `TotalRoomCount`, `routeSecondChoice`; `ResetRunData` temizler), `UI/StoryPanelUI.cs` (iki tıkla onaylı seçim ve metin paneli), `RoomManager.RoomCleared` → `RouteFlow.HandleRoomCleared`.
   - Asset'ler: menü `TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur` → `ScriptableObjects/Enemies/Route/` (5 boss verisi), `ScriptableObjects/Rooms/Route/` (11 oda), `Resources/RouteChapter.asset`. Var olanlara dokunmaz. Asset yoksa rota kapalı, run eskisi gibi biter.
   - İnsan rotası: Şeytan Kalesi I–III (şeytan düşmanlar) → Demon King → [Heroine] → Reddedilen Yarı: İblis. İblis rotası: İnsan Krallığı I–III (insan düşmanlar) → Heroine (insan muhafızlarla) → [Demon King] → Reddedilen Yarı: İnsan.
   - **Yer tutucu:** Bütün bosslar mevcut `EnemyBoss` prefab'ı ve yapay zekâsıdır; yalnız ad, can, hasar, hız farklı. Kendi modelleri, saldırıları ve son bossun kahramanın form fiillerini kullanması sonraki iş. Hikâye metinleri taslaktır (kullanıcının hikâyesinden yazıldı), `RouteChapter.asset` içinden düzenlenir. Diyaloglar tek panel; diyalog sistemi yok.
8. Değişim eşyası. **Yapıldı (2026-11-27):** `Core/HeroFormSwap.cs` + hub dükkanında "Çatlak Ayna" kartı (`ShopUI`, kodla kurulur; iki tıklamayla onay). Bedel 600 altın (`HeroFormTuningSO.crackedMirrorGoldCost`). Eski formun açık T3 düğümleri kapanır, perk puanları iade edilir (`AxisProgressionManager.ReleaseFormT3Nodes`). Form seçilmemişse kullanılamaz. Demirci kaynağı istemiyor; yalnız altın.

### Bilinçli eksikler
- ~~Erken basma cezası~~ **eklendi (2026-11-27):** İnsan'da kombo penceresinin ilk %20'sinde basılan vuruş %20 eksik hasar verir ("ERKEN").
- ~~Mermi geri yollama~~ **eklendi:** İnsan'da parry perk olmadan da mermi saptırır (`ParrySystem.CanDeflectProjectiles`).
- Kanlı Kabul'e kızıl, nabız atan halka eklendi (`VFX/BloodAcceptAura.cs`; darbe emilince parlar). Karakter animasyonu yok.
- Seçim ekranı düz uGUI; Claude Design'daki onaylı tasarıma göre görsel cila sonra.

### Test listesi (kullanıcı kararı: testler en sona)
Hazırlık (bir kez): `TempoBlade/Skill Tree/Form T3 Asset'lerini Olustur` ve `TempoBlade/Form (Test)/Dusman Taraflarini Ata` menülerini çalıştır.
1. Karma: Play, form seçmeden eski oynanış aynı mı (tempo, parry, dash, kombo).
2. `Form (Test)/Iblis yap`: sayaç değişiyor mu; parry tuşu "KANLI KABUL" yazıyor ve darbe yarı hasar veriyor mu; dash düşman içinden geçip hasar veriyor mu; kombo bitmeden dönüyor mu; T2+ vuruşta can geliyor mu; infazda kan patlaması.
3. `Form (Test)/Insan yap`: parry'de "RİPOSTE"; uyarısı bitmek üzere olan düşmana dash'te "SON AN!" ve yavaşlama; kombo penceresinin sonunda "RİTİM"; dash'te hasar almama; infaz sonrası tempo T2'de.
4. Play'den çık-gir: form korunuyor mu. `Secimi sifirla`.
5. Boss odasını temizle (Karma): seçim ekranı açılıyor, iki tıklamayla seçiliyor, sonra run normal bitiyor mu.
6. Skill ağacı: T3 düğümleri her eksende görünüyor mu, yalnız kendi formunun düğümleri açılabiliyor mu.
7. Form seçilmiş kayıtta odalarda karşı taraf düşmanları ağırlıkta mı.
8. Hub dükkanı: "Catlak Ayna" kartı görünüyor mu; altın yetince iki tıklamayla form değişiyor, sayaç güncelleniyor, eski formun T3 düğümleri iade ediliyor mu.
9. İnsan: mermiyi parry'leyince geri gidiyor mu; kombo penceresinin hemen başında basınca "ERKEN" çıkıyor mu. İblis: Kanlı Kabul'de kızıl halka görünüyor mu.
10. Rota (önce `TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur`): Karma kayıtla boss → form seç → run bitmeden Şeytan Kalesi/İnsan Krallığı odaları geliyor mu; ebeveyn bossundan sonra seçim paneli; "öldür" → diğer ebeveyn + "zaman durdu" → son boss; "bırak" → "zaman durdu" → son boss; son metni sonra run sonu ekranı.
11. Form seçilmiş kayıtla yeni run: büyük şeytan yerine yankı (yarı can), seçim ekranı yok, ardından rota.
12. Bosslar (önce `TempoBlade/Rota/Boss Profillerini Olustur ve Bagla`): her bossun giriş repliği, hamle çeşitliliği (yer işaretleri, gard, zincir, çağırma), 2. faz geçişi; ayna bossta "OKUYOR" yazısı, yankı kombosu, İnsan gölgesinde Adım. İzleme: `TempoBlade/Savas Okuyucu`.
13. Hissiyat: duraklamalar fazla mı (`GameFeel.hitStopMultiplier`), ekran kenarları ve "Ekran parlaması" ayarı.
14. Ayarlar paneli (önce `TempoBlade/Kurulum/Ayar Asset'lerini Kur`): dört sekme, her ayar anında etki ediyor mu; tuş atama (oyun içi ve ana menüde), varsayılana dönme; editörde değil derlemede çözünürlük/pencere modu.
15. Developer Ayarları (`TempoBlade/Developer Ayarlari`): değer değiştirince oyunda etkisi; deneysel mod (sarı satır, ↺, tümünü geri al, kalıcı yap); Play Mode'da canlı uygulama.
16. Panel hatası: savaşta karakter paneli / skill ağacı açıkken yürünemiyor, kapatınca hemen yürünüyor mu (W'ye basılıyken kapatınca da). Hub'da ikisi açıkken yürünebiliyor mu.
17. Yeni pause paneli: Esc ile açılıyor mu, oda/form/tempo/can ve tuş bilgisi doğru mu; Ayarlar ve Kontroller içinden Esc pause'u kapatmadan geri dönüyor mu; Ana menü iki tıklama istiyor mu.
18. Hissiyat 2. tur: öldürme patlaması ve enerji parçacıkları, seri öldürme yazıları, iyileşme parıltısı, hasar glitch'i, can çubuğu parlaması.
20. Grafik kalitesi (önce `TempoBlade/Kurulum/Grafik Kalitesi Seviyelerini Kur`): Ayarlar > Görüntü'de Düşük/Orta/Yüksek arasında belirgin fark (keskinlik, gölge, kenar yumuşatma) var mı; VSync ayarı kaliteden bağımsız mı.
19. 2.5D yapılar(önce `TempoBlade/2.5D/8 - Portal ve Hub Yapilarini Bagla`, hub yapıları için Hub sahnesi açıkken): portallar, ödül kapısı, demirci, dükkân doğru yerde, doğru boyda ve kameraya dönük mü; ödül/kilit simgeleri görünüyor mu.

## 11. Açık sorular

- ~~Yankı bossu, ikinci seçim, son boss biçimi~~: kullanıcı 2026-11-27'de karara bağladı (bkz. 7b).
- Bossların kendi modelleri/saldırıları ve son bossun form fiillerini kullanması nasıl olacak?
- Görülen sonlar kayda yazılsın mı (ör. galeri)?
