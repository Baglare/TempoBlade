# TempoBlade yol haritası

Güncelleme: 2026-12-04. **Durum: düzen kabul edildi, kullanıcı soruları yanıtladı (2026-12-04; kararlar aşağıda). Dalga 1'in kod hatları bitti ve `feature/astral-fracture-slice`'a birleştirildi (2026-12-04; `65a2a42` A, `e66afe8` B, `c4a98ca` C). Birleşik hâlde derleme 0 hata, harness 5209/5209 ve 526/526, izole Unity: odalar 156, Aşama 4 24, 1C 32, dilim 26, Muhafız 71 kontrolün hepsi geçti; V1 gerilemesi 25/26 (düşen tek kontrol test kayıt adından, bilinen). Oyunda elle denenmedi; `unity_pull`'a eklenmedi. Yazı masası 1 bitti (`hikaye-temeli.md`, `iliski-sistemi.md`). Dalga 2'nin dört hattı bitti ve birleştirildi (2026-12-04; `1cc7b6a4` 2C, `c7f564c7` 2B, `ca283d6c` 2A, `75fbae01` 2D). Birleşik hâlde derleme 0 hata, harness 5353/5353 ve 826/826; izole Unity: dilim 32, oyun 71, odalar 216, koşu 127, Parry 2D 26, ses 39, TempoPedia 66, 1C 32, Hub 72, Aşama 3 9, menüler 120 kontrolün hepsi geçti; V1 25/26 (bilinen). Hub senaryosu 2B kürsüsünü yedinci istasyon olarak denetleyecek şekilde güncellendi (`3d56e6ac`). Oyunda elle denenmedi; `unity_pull`'a eklenmedi.** Aşama 0–8'in kayıtları aşağıda, "Biten ve süren aşamaların kaydı" bölümünde aynen duruyor. Yeni düzen, kullanıcının 2026-12-04 isteklerini (silah bilgisi, TempoPedia, denge, eğitim, ekran yazıları, hikâye temeli, boss sayısı, bağlamsal animasyon, ses) ve paralel geliştirme isteğini ekler. "Öneri" yazan her şey asistanın fikridir.

## Düzen: dalgalar ve hatlar

- **Dalga:** birlikte başlayıp birlikte denenen iş grubu. Sen her dalganın sonunda birikenleri `unity_pull`'da topluca denersin (2026-12-02 kararı sürer).
- **Hat:** bir dalganın içinde ayrı bir oturumda, kendi git worktree'sinde, kendi dosyalarıyla ilerleyen iş. İki hat aynı dosyaya dokunmaz.
- **Entegrasyon:** hatlar biter bitmez bu ana oturum onları sırayla `feature/astral-fracture-slice`'a birleştirir, tam gerilemeyi koşar, sonra deneme kopyasına ekler (kopya kapalıyken, yedekle, senin onayınla).
- **Tek Unity kopyası:** izole Unity kopyası bir tane ve 8 GB boş bellek ister. Hatlar kod, belge ve Blender işini aynı anda yapar; Unity testleri sıraya girer. İkinci kopya açılmaz (karar ve gerekçe: "Paralel çalışma ve model seçimi").
- **Sıcak dosyalar** (yalnız sahibi olan hat dokunur): `PlayerCombat.cs`, `CombatFeedbackDirector.cs`, `DamagePopupManager`, `Hub.unity`, `Gameplay.unity`, `WeaponDatabase.asset`, `SaveManager.cs`, `RoomManager.cs`.

## Kısa sıra

| Dalga | Hat | İş | Sahip olduğu dosyalar | Bekler |
|---|---|---|---|---|
| 0 | — | Birikenleri dene (aşama 7 ve 8 `unity_pull`'da yok) | — | Senin hazır olman; hatları durdurmaz |
| 1 | 1A | **Denge 1. tur** (silahlar + moblar) | `ScriptableObjects/Weapons`, `Enemies`, `CombatCoreRules` değerleri | — |
| 1 | 1B | **Silah Kimliği** (altı eksenli çizelge; dükkân, raf, demirci) | yeni `UI/WeaponIdentity`, `ShopUI`, `StatsPanel`, `BlacksmithUI` | — (veriden hesaplar, 1A'yı kendiliğinden yansıtır) |
| 1 | 1C | **Geri bildirim dili + ses altyapısı** (yazı bütçesi, tek duyuru servisi, ses katmanları) | `DamagePopupManager`, `CombatFeedbackDirector`, `Managers/Audio*`, yeni `CombatCallout` | — |
| 1 | 1D | **Blender: Paket 5 oda çeşitliliği** | `Tools/AssetStudio`, `Art/Generated/Environments`, oda arena prefab'ları | — |
| 1 | Masa | **Yazı masası:** hikâye temeli, koşu yapısı (oda kuralları kullanıcı kararıyla şimdilik yok) | yalnız `Docs/design` | Senin kararların |
| 2 | 2A | **Koşu yapısı + elitler** (form öncesi 2–3 boss, son boss öncesi daha çok) | `RunManager`, `RouteFlow`, `RoomManager`, oda verileri | Masa kararı, 1D |
| 2 | 2B | **TempoPedia + Eğitim çerçevesi** | yeni `UI/Codex`, Hub eğitim alanı | 1C |
| 2 | 2C | **Ses içeriği** (parry, dash, vuruş, müzik) | `Audio` varlıkları, ses kataloğu | 1C |
| 2 | 2D | **Blender: bağlamsal parry animasyonları + İblis Eli** | `CombatAnimationLibrary`, `HeroAnimatorDriver`, Asset Studio tarifleri | — |
| 2 | Masa | NPC kimlikleri, mini boss, yeni elit, ilk büyük boss, iki rota bossu ve ebeveynlerin epik şemaları | `Docs/design` | Hikâye temeli |
| 3 | 3A | **Mini boss'lar** (model, hamle, oda) | yeni düşman verileri, boss/elit profilleri | 2A, Masa |
| 3 | 3F | **Yeni boss'lar + epik ebeveynler** (ilk büyük boss, iki rota bossu; Heroine ve Demon King'e üç faz, arena değişimi, savaş içi saniye anı) | boss profilleri, `EnemyBoss` hamleleri, Blender | 2A, Masa |
| 3 | 3B | **Bağlamsal eğitim** (ilk karşılaşma anları) + TempoPedia içeriği | `UI/Codex`, eğitim tetikleri | 2B; mekaniklerin oturması |
| 3 | 3C | **NPC'ler, ilişki ve üç yoldaş** (Elyra arkadan hasar, Ozan hafif destek, Lilith bitirici; Hub saldırı tuşu kuralı dahil) | Hub NPC kodu, Hub çevresi | Masa |
| 3 | 3D | **Vahşi (Berserker) ve Dev (Colossus)** + yarık için düşman yapay zekâsı | iki düşmanın modeli, düşman hareket kodu | 1D |
| 3 | 3E | **Denge 2. tur** (elit, mini boss, boss, koşu süresi) | denge verileri | 3A |
| 4 | — | **Yayın hazırlığı** (eski aşama 10; tek hat, sıralı) | hepsi | Hepsi |
| Çok sonra | — | "Tanık" | — | — |

## Bağımlılıklar
- 1B silah değerlerini elle yazmaz, veriden hesaplar: 1A ile aynı anda yürür, denge değişince çizelge kendiliğinden güncellenir.
- 2B (TempoPedia ve eğitim) 1C'nin duyuru servisini kullanır; eğitim yazıları da aynı yazı bütçesine bağlıdır.
- 3B en sona yakın: mekanikler değişirken yazılan eğitim çabuk eskir.
- 2A ve 3A, Masa'daki koşu yapısı kararına bağlı. 3E, mini boss'lar ve elitler gelmeden yapılmaz.
- 2D'nin animasyon eşleşmesi mevcut çarpışma altyapısının (`animasyon-altyapisi.md`) uzantısıdır; kodu küçük, işi Blender'da.

## Dalga 0 — Birikenleri dene
Kayda göre `unity_pull`'da aşama 6'ya kadar her şey var (aşama 3–6, 2026-12-02'de "Evet, ekle" ile eklendi). Eksik olan: aşama 7 (Mühürdarlar) ve aşama 8'in dört paketi. Eklemek için kopya kapalı olmalı; ekleme hatların çalışmasını durdurmaz.

## Dalga 1

### 1A — Denge 1. tur (bitti, 2026-12-04)
**Sonuç:** kullanıcı kararları "dayanıklı moblarda gard artsın" (Muhafız gard 90→145, Düellocu 52,5→125) ve "boss'ta hasar ve can birlikte" (can 950–1350, hasar tabanı 19–23). Ayrıntı `denge-1-tur.md`, hesap `Tools/Balance/`. Vahşi bantlara sığmıyor (3D/3E); elit ve boss fazları 3E.
**Bulunan (veriden okundu):** Dikilitaş 150 hasar / 1,1 sn; normal moblarda en yüksek can 145 (Düellocu). Yani büyük kılıç her normal mobu T0'da tek vuruşta öldürüyor, T3'te ×2 ile 300. Hançer 35 / 0,2 sn ≈ saniyede 175 hasar; başlangıç kılıcı 15 / 0,5 sn ≈ 30. Beş yeni silah başlangıç kılıcının kopyası.
**İlke (öneri):** denge sayı listesiyle değil, **kaç vuruşta ölür** tablosuyla tutulur. Silahlar arasında saniyelik hasar ±%20 bandında kalır; silahın kimliği hasardan değil Silah Kimliği eksenlerinden gelir.

| Hedef (T0, Piyade 100 can) | Vuruş | Not |
|---|---|---|
| Kılıç (Yetim Çelik, Fay Hattı, Kırık Akor) | 5 | ölçü silahı |
| Hançer, İkiz Kıymık | 8 | hızlı, yakın |
| Çift kılıç | 7 | hızlı, iki bıçak |
| Katana | 5 | kusursuz zamanlamada fazla |
| Mızrak | 5 | uzun erişim, dar yay |
| Tırpan | 4 | geniş yay, çok hedef |
| Büyük kılıç (Dikilitaş) | 2–3 | uzun taahhüt |
| Çekiç | 2 | en yavaş, gard baskısı |

| Mob rolü | Kılıçla vuruş | Örnek |
|---|---|---|
| Kalabalık | 2–3 | Kapanan Halka, Suikastçı, Kıymık Sırtlı |
| Standart | 4–5 | Piyade, Kâhin, Yatay Göz, Dikişçi, Çatlak Çan, Kilit Yüzlü |
| Dayanıklı | 7–9 (asıl yolu gard mekaniği) | Muhafız, Düellocu |
| Elit | standardın ×1,8'i | aşama 9 |
| Boss | 40–60 (fazlarla) | altı boss |

Düşman hasarı (oyuncu 100 can): hafif 6–8, normal 10–14, kızıl/ağır 18–25, boss 15–30. Hedef: dikkatsiz oyuncu yaklaşık 8–10 hatada ölür. Bu bir ilk tahmindir; 3E'de koşu süresine göre ayarlanır.
**Hatta sorulacak:** dayanıklı mobların süngerleşmesi istenmiyorsa can yerine gard mı artsın?

### 1B — Silah Kimliği (bitti, 2026-12-04)
**Sonuç:** dükkân, istatistik rafı ve demircide; en zayıf eksende kızıl "zaaf çatlağı" (riskli dokunuş, süs gibi algılanırsa kalkar). Ayrıntı `silah-kimligi.md`.
Altı eksen (kullanıcının kaydettiği çizelge): **Hız, Erişim, Clash, Gard baskısı, Alan kontrolü, Akıcılık.** Değerler elle girilmez, silah verisinden hesaplanır:
- Hız: saldırı aralığı + hazırlık süresi. Erişim: menzil (kılıç boyu). Clash: çarpışma gücü ve ağırlık. Gard baskısı: gard baskısı çarpanı. Alan kontrolü: savuruş yayı × hedef sayısı. Akıcılık: kombo penceresi, toparlanma ve geçiş bedelleri.
- **Nerede:** Dükkân terazisinde seçilen mal ile kuşanılı silah iki çokgen olarak üst üste (ekran görüntüsündeki mavi/kızıl); İstatistik rafında hayalet silahla aynı; Demirci'de yükseltmenin çokgeni nereden büyüttüğü. Altında tek cümlelik kimlik ve zaaf (örnek: Katana, "hatalı zamanlama ciddi açıklık").
- Risk: altı eksen yeni oyuncuya fazla gelebilir; eksenlerin adı TempoPedia'da açıklanır.

### 1C — Geri bildirim dili ve ses altyapısı (bitti, 2026-12-04)
**Sonuç:** 66 çağrı tek servisten (`UI/Callout`); kullanıcı kararları: yazı tipi Chakra Petch Medium, eşik 5 tam yazı / 15 işaret, KUSURSUZ bıçağa kazınır. Ayarlarda Savaş yazıları (Tam / Öğrenince sustur / Kapalı) ve 3 yeni ses kaydırıcısı. Açık: zemine serili yazılar küçük boyda pikselli ve modelin arkasında kalabiliyor; düşman yazıları eski yükseklikte. Ayrıntı ve 2C ses listesi `geri-bildirim-dili.md`.
**Bulunan:** 66 yerden ekrana yazı basılıyor ("KUSURSUZ PARRY!", "ÇAKIŞMA!", "GARD KIRILDI!", "ÖNSEZİ"...), hepsi büyük ve ayrı ayrı. Ses tarafında katalog tabanlı `AudioManager` (32 olay), kodla ses üreten `ProceduralSfx` ve toplam 6 ses dosyası var.
**Fikir — "öğrenince susan yazı":** her ekran yazısı tek bir duyuru servisinden geçer ve sayaç tutar. Bir anı ilk 3 kez tam yazı (oyunun yazı tipinde, küçük), sonraki ~10 kez küçük bir işaret, sonra yalnız ses ve görüntü. Ayarlar: Tam / Öğrenince sustur / Kapalı. Ekranda aynı anda en çok iki yazı, önceliğe göre.
- Kusursuz Parry'nin kimliği yazıdan sese ve şekle geçer: tiz bir "çat", bıçak boyunca kısa beyaz kırık çizgi, kısa duraklama. Normal Parry daha boğuk ve kısa. Böylece yazı kalkınca da anlaşılır.
- Ses altyapısı: katmanlı olaylar (Parry / Kusursuz / saptırma ayrı), aynı sesin her seferinde biraz farklı çalması, ses sınırı ve öncelik, müziği kısa süre bastırma, ses grupları ve ayarları.
- Risk: sayaç kayda yazılır; yeni kayıtta yazılar yeniden görünür (istenen davranış).

### 1D — Paket 5: oda çeşitliliği (bitti, 2026-12-04)
**Sonuç:** arena aileleri, kapı düzenleri ve üç arena nesnesi (levha, kristal siper, yarık); kurallar ve sayılar `paket5-arena-nesneleri.md`. Açık: düşmanlar engelin etrafından dolaşamıyor (3D'ye).
Eski plandaki gibi: 17 oda yeni görünümde aynı yeri kullanıyor; farklı arenalar ve kapı yerleşimleri. Kalıcı kural: her çevre savaş odalarıyla aynı tema ve kalitede. **Hatta sorulacak:** taslak paketini onaylaman.

### Yazı masası — Dalga 1
Ana oturumda seninle konuşarak yazılır, kod yok.
1. **Hikâye temeli (öneri):** "Herkes o saniyede bir şey yapıyordu." Hub, yıldızın kırıldığı donmuş an. Her NPC o anda donmuş, bir işi yarım kalmış biri ya da bir şeydir. Koşular ilerledikçe (`dayIndex`) ve seçimlerine göre o iş tamamlanır; NPC'nin açtığı şey hikâyesinin parçasıdır, menü düğmesi değil. Her NPC için şablon: o saniyede ne yapıyordu, ne istiyor, İnsan ve İblis'e nasıl bakıyor, Hub'da neyi açıyor, hangi gerçeği taşıyor. İlk aday grup: dört Mühürdar.
2. **Koşu yapısı:** form seçiminden önce 2–3 boss, son boss'tan önce daha fazla. Mini boss'ların ve elitlerin bu akıştaki yeri. **Süre hedefi (kullanıcı, 2026-12-04):** baştan sona ölmeden ilk oynayışlarda en az 40–70 dk; güçlenip alıştıktan sonra 20–30 dk. Kaba hesap (öneri): usta oyuncuda savaş odası 1–1,5 dk, boss 2–3 dk, Hub/dükkân/kapı arası ~3 dk → 12–16 savaş odası + 5–7 boss savaşı (mini boss dahil). Yeni oyuncuda oda ve boss süresi yaklaşık iki katına çıkar ve 40–70 dk'ya düşer. 1A'nın vuruş tablosu bu sürelere göre denetlenir.
3. **Oda kuralları: şimdilik yok (kullanıcı kararı, 2026-12-04).** "Aşırı farklı mekanik oluşmaya başladı ... en sonunda elimizde patlamasın diye şimdilik dokunmayalım kural işlerine." Önceki öneri (Mühürdar kapısının sonraki odaya kural getirmesi) `hikaye-temeli.md` §8'de kayıtlı.
4. **NPC çeşitleri:** yalnız hizmet veren (Demirci tarzı) değil; romantik ilişki adayı, savaş yoldaşı, gezgin, gizemli NPC gibi çeşitli karakterler (kullanıcı, 2026-12-04). Çerçeve zaten GDD v1.0 §9'da var: olay tabanlı konuşmalar, gizli ilişki ilerlemesi (yabancı → tanıdık → güven → yakınlık → bağlılık), isteğe bağlı romantizm, forma kişiliğe göre tepki, belirli bir odaya çağrılan ve ölmeyip yaralanan savaş yoldaşı. Yoldaşı bekleyen dört pasif perk var (P29, H07, H11, H13).
**Sonuç (2026-12-04):** "Doğduğun saniye" çekirdeği onaylandı ("okey, uyarlanırsa"); diyalog "bol olsun ama vurucu kısımları da olsun"; romantizm iki aday, biri insan biri şeytan, tonları zıt; yoldaş için kullanıcı fikir istedi; oda kuralları şimdilik yok. Uyarlama, NPC çekirdeği, iki aday (Elyra, Lilith), üç yoldaş seçeneği ve diyalog sayıları `hikaye-temeli.md`'de; uyarlama, adaylar ve yoldaş seçeneği onay bekliyor.

## Dalga 2

### 2A — Koşu yapısı ve elitler
Masa kararına göre form seçiminden önceki boss'lar ve son boss öncesi bölüm kurulur; elitler gerçek odalara dengeli eklenir (eski aşama 9'un ilk yarısı). Aşama 3'teki tehlike kuralları ve "çekirdek dibinde doğunca Dash başlamıyor" yan bulgusu burada oyunda görünür hâle gelir.
- **1D'den gelen arena nesneleri (kullanıcı isteği, 2026-12-04):** zincirden düşen levha (tehlike uyarısı + aşama 3 tehlike kuralı), kılıçla kırılan kristal siper, ağır vuruşla yarığa itilen düşman (boss'lar hariç). 1D'de yalnız `AstralSlice` altında, F8 kapısının arkasında ve Tempo/ödül vermeden kuruldu. 2A'da yerleşimleri koşu akışına ve elit odalarına göre dengelenir; elit ve mini boss'ların yarığa düşüp düşmeyeceği burada kararlaştırılır (veride `AstralArenaCatalog.rift.eliteFalls`, şimdilik düşmez).
- **Önceden kalan hata (1D'de bulundu):** projede `Environment` katmanı yok; `BossProjectile` yalnız ona baktığı için boss mermileri duvar ve siperlerden geçiyor. Boss savaşları burada elden geçerken düzeltilir; düzeltme boss zorluğunu değiştirir, denenmeli.
- **Durum (Hat 2A, 2026-12-04):** Koşu kalıbı veride ve kodda kuruldu. Ortak bölüm `RouteChapterSO.commonRooms`'ta, rota kalıbı `RunLayout`'ta. Dört yer tutucu boss kuruldu: mini boss, ilk büyük boss ve iki rota bossu. Elitler ×1,8'e çekildi ve üç elit odası eklendi. Nesneler akışa göre yerleşti. `BossProjectile` artık duvar ve siperde sönüyor. Süre hesabı yapıldı. Ayrıntılar ve açık konular `kosu-yapisi.md`'de. Bekleyen karar: `eliteFalls`. "Çekirdek dibinde doğunca Dash başlamıyor" yan bulgusuna bu hatta dokunulmadı.

### 2B — TempoPedia ve eğitim çerçevesi
- **Durum (Hat 2B, 2026-12-04):** Ebe'nin Defteri kuruldu: sayaçla açılan satırlar, sınırlı ölüm ipucu, Dene alıştırmaları, kayıt göçü. Erişim yalnız Hub'daki yer tutucu kürsü (Mürekkep görünüm); Ebe NPC'si 3C'de gelince kürsü onun yanına taşınır. Ayrıntı `tempopedia.md`. Dene yankısına gerçek tuşla Parry denemesi yapılmadı.
**Kullanıcı kararı (2026-12-04):** TempoPedia yapılacak: oyun hakkında türlü bilgi ve yerine göre ipuçları; mob ipuçları örneğin bir mobu belli sayıda öldürünce açılır. Eğitim önerisi kabul ("Eğitim önerisi bana okey").
- **Sayfalar yaşadıkça yazılır:** düşman sayfası ilk karşılaşmada açılır (ad, görünüş, tek satır). Sonraki satırlar sayaçla açılır. Öneri (sayılar deneme): 5 öldürme → "seni nasıl okur" (örnek: Düellocu tahmin edilebilir saldırıyı savuşturur); 15 öldürme → zaafı ve en iyi karşılık; 30 öldürme → hikâye satırı. Parry, Clash ya da Önsezi okuması gibi başka sayaçlar da satır açabilir.
- **Ölüm de öğretir (öneri):** bir mob seni öldürdüğünde o mobun sayfasına bir ipucu daha düşer ("Seni öldüren hamle: ..."). Zorlanan oyuncu, kazanan oyuncudan önce yardım alır. Risk: ölüm ödül gibi hissedilebilir; ipucu sayısı sınırlı tutulur.
- **İçerik:** düşmanlar, boss'lar (yenildikçe), silahlar (Silah Kimliği çizelgesi ve eksenlerin anlamı), Mühürdarlar ve armağanları, mekanikler (Parry bağlamı, Tempo, Önsezi, formlar), dünya ve NPC'ler.
- **Hikâyede yeri (öneri):** TempoPedia'yı GDD'deki Arşivci NPC'si tutar; kitap ona aittir ve yeni sayfalar onun Hub'daki konuşmalarıyla da açılabilir.
- **Eğitim TempoPedia'nın içindedir:** kategoriler (Temel Savaş — vuruş, Parry, Dash, çarpışma; Tempo ve Önsezi; Formlar; Mühürdarlar...) sayfalarda "Dene" düğmesidir. Dene, Hub'da donmuş andan bir yankı kopyası çağırır ve kısa bir alıştırma verir ("3 kez Parry"). Sıra sıra açılır, önüne bir anda dökülmez.
- Risk: oyuncu kitabı hiç açmayabilir; bu yüzden 3B'deki bağlamsal anlar zorunlu temelleri taşır.

### 2C — Ses içeriği
1C altyapısının üstüne sesler: Kusursuz Parry'de tiz, normal Parry'de daha az yoğun çat; yeni Dash sesi; vuruş katmanları (kesik + et + metal); Tempo kademe geçişleri; müzik katmanları (`tempoblade-uyarlanabilir-muzik` notu); 1D arena nesnelerinin sesleri ve isteğe bağlı duyuruları (liste `paket5-arena-nesneleri.md`: levha çatırtısı ve çarpması, kristal çınlaması ve kırılması, yarık düşüşü). **Hatta sorulacak:** seslerin kaynağı (kodla üretim, ücretsiz kütüphane, yapay zekâ üretimi, kendi kaydın) ve bütçe.
- **Durum (Hat 2C, 2026-12-04):** Parry/Kusursuz, Odak, Dash, vuruş katmanları, Tempo kademe, arena nesneleri ve müzik vuruş katmanı eklendi; kaynak ve lisans kaydı `ses-kaynaklari.md`, örnek dinlemeler `Docs/design/ses-ornekleri/`. Oyunda kulakla denenmedi.

### 2D — Bağlamsal parry animasyonları ve İblis Eli
27 Kasım'da kurulan altyapı kahramanın silah türüyle düşman saldırısını çarpışmada eşleştiriyor. Bu hat aynı eşleşmeyi Parry, Kusursuz Parry, saptırma ve Kanlı Kabul'e genişletir: kahraman düşmandan düşmana, saldırının yönüne ve ağırlığına göre farklı Parry hareketine girer. Klipler V2 fabrikasında "önce bıçak" yöntemiyle üretilir. İblis Eli form silahı da bu hatta. **Hatta sorulacak:** hangi düşman/saldırı çiftlerinden başlanacağı.
- **Durum (Hat 2D, 2026-12-04):** Dört saldırı ailesi, klasik karşılama, bütün silahlar. Klip yalnız görseldir (karar B): kural sayılarına, kök harekete ve kolidere dokunmaz, her girdi keser; Kusursuz'da temas pozundan başlar. 47 karşılama klibi dilimde; mızrağın 5 ve çift kılıcın 2 karşılaması kabulü geçmedi, orada genel Parry oynar. İblis Eli "Doğum Pençesi" modeli ve 16 klibiyle dilimde, dükkânda 1 altın; efekt varlıkları üretilmedi. Ayrıntı `parry-animasyonlari.md`. Sıradan Parry, Kanlı Kabul ve ağır zincir oyunda tetiklenmedi.

### Yazı masası — Dalga 2
**Durum (2026-12-05):** on karar cevaplandı (`yazi-masasi-2.md` §7.1): altı NPC (Kılıç Ustası ayrı, Silahtar Demirci, Demirci bonusu kalır), yoldaşı yerden kaldırma yok, Örs Parçası evet, Mühürlü elit (A), Saniye Bekçisi evet, Komutan ve Şövalye evet ve kendi modelleriyle, Demon King faz 2 ve emir evet, öldür dalında öbür ebeveyn faz 1'siz. Heroine faz 3 kullanıcının tarifiyle yeniden yazıldı: Annenin Kılıcı'yla "Dokuz Ay" zinciri ve Pencere. İkinci tur da onaylandı (§7.2): Dokuz Ay, menüsüz Pencere, Demon King faz 3 "Beş Yük", Kılıç Ustası Ayaz, Demon King de silah düşürür (çalışma adı "Babanın Boynuzu"). Yazı masası 2 kapandı; üretim Dalga 3 hatlarında (3A, 3F, 3C). 

NPC kadrosu ve kimlikleri (`hikaye-temeli.md` şablonuyla), ilişki olayları (tek gizli ilişki, romantizm dalı; savaş ilişkiyi etkiler, ilişki savaşı etkilemez), diyalog kategorileri (gündelik tekrar eden, gümüş hikâye, altın özel), üç yoldaşın kuralları (çağırma, yoldaş seviyesi, yaralanma), mini boss'lar, yeni elitler, ilk büyük boss (ebeveyn değil, "daha zayıf ama güçlü"), iki rota bossu ve ebeveynlerin epik şemaları (kullanıcı kararı, 2026-12-04).

## Dalga 3
- **3A Mini boss'lar:** Masa tasarımları Blender hattı ve boss hamle sistemiyle (eski aşama 9'un ikinci yarısı).
- **3A durumu (2026-12-05): bitti ve birleştirildi** (`ba7cfe6d`, dal `hat-3a/mini-boss-elit`; ayrıntı, sınırlar ve 3 açık karar `ors-muhur.md`). Örs Parçası mini bossu kendi gövdesiyle (`enemy_anvil`): sayaca göre zincir, kalp ve ışıklarla okunan ritim, tam Kusursuz Parry'de sendeleme, faz 2 kızıl darbe. Mühürlü elit (A): son Mühürdar armağanı bir Melee elite Saat, Örs, Koro (yankı: `StrikeEcho`) ya da Kuyu mührü olarak geçer; TempoPedia sayfası. Eski mini boss sistemi (`MiniBossRoomController` ve üç kardeşi) kaldırıldı. Derleme 0 hata, harness 5356 ve 949; izole Unity: orsmuhur 43/43 (iki koşu), oyun 71, odalar 219. Oyunda elle denenmedi; `unity_pull`'a eklenmedi.
- **3B Bağlamsal eğitim (öneri — "donan saniye"):** yeni bir tehdit ilk kez belirdiğinde dünya kısa bir an durur (Hub'ın donmuş anının aynı dili), tehdidin işareti vurgulanır, tek satırlık kart çıkar, sonra devam. İlk koşularda en çok ~10 an; atlanabilir, ayardan kapatılır. Her an TempoPedia'da bir sayfa ve "Dene" açar. Risk: akışı bölebilir; sayı küçük tutulur.
- **3B durumu (Hat 3B, 2026-12-05): bitti ve birleştirildi** (`d9e7e624`, dal `hat-3b/donan-saniye`; ayrıntı `donan-saniye.md`). On an (Er, Atılgan, Büyücü, Kor, Kızıl Uyarı, Nişancı, Suikastçı, Örs kızılı, Muhafız, Mühürlü elit) tehdit defterinden tetiklenir; mercek, mürekkep halkası, durmuş ibre ve kart; 2,8 sn, atlanır (tuş/Esc), çözülerek döner; ilk 5 koşu, koşu başına 4, toplam 10, 25 sn aralık; eski kayıtta bilinen tehdit gösterilmez. Ayarlar → Oyun: aç/kapa ve "Yeniden göster". Her an defterde kenar notu ve yedi yeni "Donan Saniye" Dene alıştırması (Mühürlü elitinki yok). Harness 1675/0 ve 5356; izole yeni kip `donansaniye` 49, oyun 71, koşu 125, TempoPedia 66, menüler 122, odalar 219 kontrolün hepsi geçti (odalar üçüncü koşuda; ilk ikisinde yük altında zaman ölçümleri düştü, 3B'ye dokunmaz). Oyunda elle denenmedi; süre, sayılar ve çözülme açık karar.
- **3C NPC'ler, ilişkiler ve üç yoldaş:** NPC'ler Hub'da (gündelik / gümüş / altın konuşma), ilişki sistemi (`iliski-sistemi.md`: anıyla açılan kademeler, koruma anı, korurken ölme, borç, kırgınlık, yoldaş seviyesi), üç yoldaş (yapay zekâ sırası Ozan → Elyra → Lilith) ve dört pasif yoldaş perkinin (P29, H07, H11, H13) açılması. Hub'daki saldırı tuşu kuralı da burada. İki hatta bölünür: NPC/ilişki/diyalog ve yoldaş savaşı.
- **3C durumu (Hat 3C, 2026-12-05; birleştirildi `7b493eec`):** altı NPC Hub'da (yer tutucu gövdeler), veri tabanlı diyalog (gündelik/gümüş/altın), ilişki kayıtta; Eğitim Alanı (sekiz yer tutucu Heroine formu); kapı kartıyla yoldaş çağrısı, Elyra/Lilith/Ozan rolleri ve 5. seviye imzaları, düşme ve yara günü; boss arayüzü `ICompanionTarget`/`CompanionRoster`, hikâye olayları `HikayeOlaylari`. Yoldaş hasarı tehdit alanından (çatışma modeli, yorum). Ayrıntı ve açık kararlar `iliski-uygulama.md`. İzole Unity: ilişki 112, hub 72, oyun 71, koşu 127, TempoPedia 66; Omurga 1283, Overhaul 5353. Kullanıcı kararı (2026-12-05): Hub'da saldırı tuşu yalnız Eğitim halkasında vurur; çatışma modeli kalır. P29/H11 perk'leri açık; oyunda elle denenmedi.
- **3G durumu (Hat 3G NPC görünümü, 2026-12-05; birleştirildi `85c99079`, dal `hat-3g/npc-gorunum`):** altı NPC'nin yer tutucu ilkel gövdeleri kaldırıldı; karakter fabrikasından kullanıcının seçtiği tasarımlar (Ebe "Dinleyen", Silahtar "Yarım Muhafız", Ayaz "Sekiz Kın", Elyra ve Lilith referans görsellerinden, Ozan "Herkesin Yaması") ve yeni `anim_npc.py` ile 22 klip (Hub bekleme/konuşma, yoldaş savaş duruşu, atış/bitiriş/şarkı, koşu, düşüş). Unity'de `AstralNpcBridge` → `NpcModel` prefab'ları; Hub'da konuşma klibi, Ebe'nin saçı ve eğilmesi, yaralı yoldaş çöker, Silahtar'ın Pervaz'ı; savaşta koşu/yön/eylem klipleri. Harness 1457 ve 5356; izole ilişki 135, hub 72, oyun 71, menüler 122. Ayrıntı `iliski-uygulama.md` §8. Oyunda elle denenmedi.
- **3D durumu (2026-12-04): bitti ve birleştirildi** (`d82e08d9`; ayrıntı ve 7 açık karar `vahsi-dev.md`). Zemberek (Vahşi) ve Kıyıcı (Dev) gövdeleri, 17 klip, Vahşi denge açığı kapandı, bütün düşmanlar için yarık zekâsı (dolaşma, kenar dikkati, oyuncuyu açık taraftan sıkıştırma, `Rally` emir noktası altyapısı). Birleşik hâlde derleme 0 hata, harness 5353 ve 889; izole Unity: Vahşi/Dev 36, dilim 32, oyun 71, odalar 219, koşu 127, Parry 2D 26, ses 39, TempoPedia 66, 1C 32, Hub 72, Aşama 3 9, menüler 120; V1 25/26 (bilinen). Parry 2D testi saldırı yönünü bir kare geç okuduğu için düşen kontrol düzeltildi (oyun kodu değişmedi). Oyunda elle denenmedi; `unity_pull`'a eklenmedi.
- **3D kararları (kullanıcı, 2026-12-05):** oyundaki adlar Zemberek ve Kıyıcı; Zemberek kenarı görmez (fırsat); Kıyıcı tutunması 1,1 sn; sıkıştırma gücü aynı (Play'de denenince bakılır); kurma anahtarı zincirde ve öfkede hızlanır, açıklıkta durur (`IVisualSpinRate`); Room_07 kalır; vurmadan önce yer değiştirme 1,2 → 0,6 sn. Ayrıntı `vahsi-dev.md` §11.
- **3D Vahşi ve Dev:** iki düşmanın kimliği, modeli, klipleri ve hangi odada çıkacakları. (Oda kuralları 2026-12-04 kullanıcı kararıyla çıkarıldı.)
- **3D'ye ek — Yarık ve düşman yapay zekâsı (kullanıcı isteği, 2026-12-04, ayrı iş):** düşmanların yarığı tanıması (kendiliğinden düşmemesi, kenarda dikkatli davranması, oyuncuyu kenara sıkıştırması gibi) düşman yapay zekâsı değişikliği gerektirirse 1D'de yapılmaz; burada ayrı iş olarak ele alınır.
- **3F Yeni boss'lar ve epik ebeveynler (kullanıcı isteği, 2026-12-04):** son boss'a kadar 4–5 boss; ilk büyük boss ebeveyn değil. Koşu düzeni ve yön önerisi `hikaye-temeli.md` §8. 3A ile aynı Blender hattını paylaşır; sıralı ya da iki hatta bölünür.
- **3F durumu (2026-12-05): bitti ve birleştirildi** (`00d713d3`, dal `hat-3f/bosslar`; ayrıntı `bosslar-3f.md`). Boss sahne altyapısı (arena değişimi, saniye anı, menüsüz Pencere), Saniye Bekçisi, Heroine (Dokuz Ay) ve Demon King (Beş Yük) ile silahları, Kralın Komutanı ve Heroine'in Şövalyesi; Bekçi, Komutan ve Şövalye kendi gövdeleriyle. Harness 997/0; izole bosslar 132, koşu 127, oyun 71, odalar 219, vahşi/dev 36. Oyunda elle denenmedi; Demon King silahının adı/türü açık karar.
- **Dalga 3 entegrasyonu (ana oturum, 2026-12-05): 3C, 3A ve 3F birleştirildi** (`7b493eec`, `ba7cfe6d`, `00d713d3`; bağlantılar `ddb0c26d`). Eğitim Alanı Heroine'in Dokuz Ay zincirini okur (tek kaynak, 3C'nin geçici listesi kaldırıldı); Heroine'in 7. ay yankısı 3A'nın `StrikeEcho`'suyla (kendi tehdidi ve adil uyarısı); `Dalga3Kopru` boss olaylarını 3C'nin hikâye olaylarına bağlar (Şövalye, emir kâğıdı, Heroine faz 3, Pencere'de/ebeveyn öldürme) ve Komutan'ın "Yanındakini al!" emrine yoldaşı verir. Entegrasyonda bulunan ve düzeltilen: Hub'a dönen oyuncu eski doğuşta Eğitim halkasının içinde doğuyor, Hub dövüş durumunda başlıyordu (`e2812b2d`); Hub ipuçlarında bozuk Türkçe harfler (`79fa13b8`); 3A'nın kaldırdığı mini boss alanını 3C okuyordu. Tam izole gerileme iki kopyada paralel: bosslar 140, odalar 219, ilişki 112, Örs/Mühür 43, koşu 125, menüler 122, oyun 71, Hub 72, Parry 2D 26, ses 39, 1C 32, TempoPedia 66, Aşama 3 9, dilim 32, Vahşi/Dev 37; V1 25/26 (bilinen). Sıkıştırma testindeki açık taraf payı dört düşmanla çeyreklik adımlarla değiştiği için eşitlikte düşüyordu; asıl ölçüt (ortalama kayma ≥ 0,2) korunarak gevşetildi (`4d42c872`). Harness 1454 ve 5356. Açık: boss'ların yoldaşa özel davranışları (§3–§4 "Yoldaşa") yalnız kanca; oyunda elle denenmedi; `unity_pull`'a eklenmedi.
- **Dalga 3 kararları (kullanıcı, 2026-12-05):** kahramanın adı **Edge** (saniye anında ilk söylenişte Ebe'nin "Adsız kayıt" görevi ilerler); romantizm adayları **Elyra** (insan, eski Nare) ve **Lilith** (iblis, eski Veşa), eski kayıt kimlikleri taşınır; Babanın Boynuzu savaş çekici, Çöken Yıldız değerleriyle; Örs/Mühür oranları ve kızıl ×1,3 kalır, kalbin ritmi artık sesle de verilir (`AnvilHeartSound`), Örs klipleri ayrı iş.
- **3B ve 3G entegrasyonu (ana oturum, 2026-12-05):** iki dal çakışmasız birleşti (`d9e7e624`, `85c99079`). Derleme 0 hata; Omurga 1675, Overhaul 5356. Tam izole gerileme iki kopyada paralel: bosslar 131, odalar 219, koşu 125, oyun 71, Vahşi/Dev 37, Örs/Mühür 52, Aşama 3 9, ilişki 135, Hub 72, menüler 122, donan saniye 49, TempoPedia 66, ses 39, Parry 2D 26, 1C 32, dilim 32; görünüm kataloğu dilim build'iyle aynı; V1 25/26 (bilinen `isoStageIzoleUrun`). Örs/Mühür ilk koşuda iki kontrolde düştü (sayaç ve Kusursuz Parry denemesi, iki Unity yük altındayken tıklama zamanlaması); iki kopyada yeniden koşuda 52/52: kırılgan test olarak izlenir. Oyunda elle denenmedi; `unity_pull`'a eklenmedi.
- **Deneme kopyasına aktarıldı (kullanıcı: "Evet, aktar", 2026-12-05):** `unity_pull` `abb0ef2` → `8b2ac104` (yalnız Assets): 166 değişen, 2422 yeni, 27 silinen; izole test dosyaları (`AstralGameplayPlaytest*.cs`, 15) girmedi. Kopyada menüyle kurulmuş eski Berserker/Colossus verisi (`151f1659` sürümü) güncellendi. Önizlemede yeni hâl 0 hatayla derlendi; yazmadan sonra beklenmeyen değişiklik 0, kayıt adı `TempoBlade_Izole` korundu, iki kayıt klasörü aynı. Kopya pencere açmadan içe aktarıldı (72 sn, derleme 0 hata, dosya yeniden yazılmadı). Yedek `work/main/unity_pull_dalga3_oncesi/`, betik `work/main/deneme_dalga3.py`. Elle deneme bekleniyor.
- **3E Denge 2. tur:** elit, mini boss, boss ve hedef koşu süresi.

## Dalga 4 — Yayın hazırlığı (eski aşama 10)
1. Yeni görünüm build'e girer; F8 ve eski görünüm kalkar (V1 koruma kuralının sonu). **Yarısı yapıldı (2026-12-05):** yeni görünüm oyun build'inde çalışıyor ve varsayılan; F8 eski görünüme geçirir. Varlıklar build'de `AstralAssetRegistry` (Resources) üzerinden yüklenir; Astral pipeline URP ayıklamasına `AstralBuild` etiketiyle girer. Build: `work/entegre/build-a.sh ÇIKTI` (A kopyası, kayıt klasörü `TempoBlade_Studio`), duman testi `-tbSmoke DOSYA` (menü → hub → oda, gizli masaüstünde 0 hata). Kalan: F8 ve eski görünümün kaldırılması.
2. Performans: oda açılışı, uzun oynanış, build, GPU skinning kararı.
3. Bilinen kusurlar: büyük kılıçta kapanan kombo penceresi, köşede sıkışma, çaprazda 15° sapma, nişanı dönmeden saldıran düşman, kare sıçraması, ayak kayması, T4 okunurluğu ve diğerleri.
4. Senin onayınla ana projeye geçiş (önce commit'siz kullanıcı değişiklikleri, ayrı kopyada birleştirme denemesi, kayıt yedeği, build). **Yapıldı (2026-12-07, kullanıcı: "ana projeye de alabilir misin"):** ana projenin `feature/combat-v3` dalı `1b6e93c3`'ten bu dala ileri sarıldı (çakışmasız). Commit'siz 28 girdinin 11'i dalda zaten vardı; kalanlar (düşman prefab'larındaki Unity alanları, KnowledgeCompiler temizliği, yazı tipi) yeniden uygulandı, Deadeye'de iki taraf da korundu. Yedek `work/main/ana_proje_oncesi_20261207/` (dosyalar, patch'ler, kayıt klasörü), eski uç `yedek/combat-v3-20261207`. Başsız içe aktarma 0 hata; eksik klasör meta'ları commit'lendi, ikinci açılışta dosya değişmedi.

## Açık kararlar
- **2A'dan:** ~~elitler yarığa düşsün mü~~ karar verildi: tutunarak düşer (`eliteTeeterSeconds` 1,1 sn; ikinci vuruş düşürür, gelmezse elit toparlanır); usta koşu tahmini 24,5–40 dk, hedef 20–30 dk (3E); ilk büyük boss Büyük Şeytan'la aynı gövdede; rota boss'ları efendilerinin gövdesini kullanıyor ("aynı boss iki kez" riski); ilk koşu testinde mini boss sonrası bir kez oyun zamanı dondu, tekrarlanmadı.
- **2D'den:** mızrak ve çift kılıç karşılamaları için başka üretim yolu; İblis Eli efekt varlıkları.
- Mob saldırı sırası sınırları oyunda denenip ayarlanacak.
- Boss saldırı fikirleri onay bekliyor.
- Yeni silahların asıl elde ediliş yolu (şimdilik 1 altın).
- Silah Kimliği: hızlı üç silahın (İğne, İkiz Kıymık, Birbirini Arayan) çizelgeleri birbirine çok yakın; Katana verideki geniş yay yüzünden "Geniş yay" anlatılıyor. Kimlikleri ayrışsın isteniyorsa veri değişir (3E ya da ayrı küçük iş).
- Tempo Etkileri'nin kalan sorusu: Önsezi açıkken eski hasar/hız çarpanlarının yeri.

## Kararlar (kullanıcı, 2026-12-04)
- TempoPedia yapılacak; mob ipuçları öldürme sayısıyla açılabilir (2B).
- NPC'ler çeşitli olacak: romantik ilişki adayları ve savaş yoldaşı dahil (Masa, 3C).
- Koşu süresi: ilk oynayışlarda ölmeden en az 40–70 dk, alışınca 20–30 dk (Masa, 1A, 3E).
- Eğitim önerisi kabul (2B, 3B).
- Yazı masası (2026-12-04): "Doğduğun saniye" uyarlanarak kabul; diyalog bol ve vurucu, üç kategori (gündelik tekrar eden / gümüş hikâye / altın özel); romantizm iki zıt aday (insan + şeytan); üç yoldaş: arkadan hasar, Lilith, hafif destek; ilk büyük boss ebeveyn değil, ebeveynler epik, son boss'a kadar 4–5 boss; oda kuralları şimdilik yok. Ayrıntı `hikaye-temeli.md`.
- Paralellik: zaman, Claude Max kullanım hızı ve bilgisayarın küçük işler için boş kalmasını dengeleyen en mantıklı düzen (aşağıda). Gemini Neon alt ajan olarak kullanılabilir.

## Paralel çalışma ve model seçimi (öneri)
**Makine (kullanıcı beyanı):** RTX 4060 Laptop, i7-13700H, 32 GB RAM, ~300 GB boş disk.
- **Aynı anda en çok 4 oturum:** bu ana oturum (entegrasyon, test sırası, yazı masası) + 2 kod hattı + 1 Blender hattı. Dalga 1'de: Oturum A = 1A sonra 1B (aynı alan: silah verisi); Oturum B = 1C; Oturum C = 1D (Blender).
- **Unity tek kopya, sırayla:** Unity batch koşusu ve başsız Blender birlikte bellek ister; tek Unity koşusu ile 32 GB'ta senin küçük işlerin (tarayıcı, başka bir yapay zekâyla yazı) rahat kalır. İkinci izole kopya açılmaz; gerekirse Dalga 2'de bekleme süresi ölçülüp yeniden düşünülür.
- **Neden daha fazla değil:** her oturum bağlamını kendisi yeniden kurar; dört oturumdan sonra kullanım hakkı hızla erir ve birleştirme çakışması artar.

| İş türü | Model | Düşünme düzeyi |
|---|---|---|
| Özgün tasarım: hikâye temeli, NPC kadrosu, mini boss, TempoPedia ve eğitim tasarımı | Fable 5.2 | high (xhigh yalnız gerçekten tıkanınca) |
| Zor kod: savaş çekirdeği, koşu yapısı, entegrasyon/birleştirme, zor hata | Opus 5.5 | high; çok dosyalı büyük değişiklik ve inatçı hata xhigh |
| Normal özellik kodu: UI paneli, veri bağlama, TempoPedia sayfaları | Opus 5.5 | medium |
| Bilinen akışın tekrarı: Blender paketinde yeni düşman, klip, test koşusu | Sonnet 5.5 | medium |
| Küçük işler: durum sorusu, belge özeti, yazım düzeltme, dosya düzeni | Sonnet 5.5 low ya da Haiku 5.5 | low |
| Toplu metin ve ikinci görüş: TempoPedia metin taslakları, diyalog varyantları, denge tablosu karşı tahmini, shader | Gemini Neon (alt ajan, `gemini-4-neon-high`) | Claude çıktıyı okuyup inceler |

Fable 5.2'nin API fiyatı Opus 5.5'in iki katı; Max kullanım hakkını da daha hızlı tüketmesi beklenir (kesin oran bilinmiyor). Bu yüzden yalnız tasarım ve karar oturumlarında kullanılır, kod hatlarında kullanılmaz.

## Sorulara cevaplar (2026-12-04, koddan doğrulandı)
- **Düşmanlar Parry yapabiliyor mu?** Evet. Düellocu (normal ve elit) Parry ve Kusursuz Parry yapar ("SAVUŞTURDU" / "KUSURSUZ SAVUŞTURMA"). Karar zar değil: ne kadar tahmin edilebilir saldırdığın (okuma) ya da ne kadar saldırı yığdığın (yük). Kusursuz Parry yalnız okumayla gelir. Kılıç ustası, disiplinli ve vahşi boss kimlikleri de Parry yapar. Piyade ve Muhafız bloklar, Suikastçı sıyrılır, Vahşi zırhla karşılık verir. Kod: `CombatCoreRules.cs` (`EnemyDefenseRules`, `BossRules`), `AttackPressure.cs` (`EnemyDefenseChoice`).
- **"Saldırıdan sonra Parry yavaş, yalnız Parry'ye odaklanınca seri":** var (combat overhaul dalgası). Son 0,45 sn içinde saldırı, Dash ya da sendeleme yoksa Parry "odaklanmış": hazırlık ×0,75, bekleme ×0,8. Saldırıdan Parry'ye geçiş: hazırlık ×1,4, bekleme ×1,2. Dash sırasında: ×1 ve ×1,6. Taban: hazırlık 0,10 sn, bekleme 1,2 sn.
- **Benzerleri:** Kusursuz Parry toparlanmayı keser ve hemen yeniden Parry'ye izin verir; başarılı savunma toparlanmayı kısaltır; boşa ya da yanlış yöne Parry'nin cezası perk ile kısalmaz ve kısa süre Gard'ı da kilitler; Dash sırasında saldırının toparlanması ×1,35; yüksek Tempo'da Parry penceresi daralır (bilinçli zorluk); Önsezi hayaleti görünen saldırıda kusursuz pencere +0,06 sn.
- Bu kuralların hissedilip hissedilmediği oyunda ölçülmedi. Kullanıcının bile emin olamaması, oyuncunun da görmeyeceğinin işareti: 1C ve 2B'de "odaklanmış" durumun küçük bir görsel/işitsel işareti olmalı (öneri).

---

# Biten ve süren aşamaların kaydı (2026-12-02 / 03)

Aşağıdaki aşama 0–8 kayıtları yazıldıkları günün durumudur. Aşama 9 ve 10'un içeriği yukarıdaki dalgalara taşındı.

| # | Aşama | Durum |
|---|---|---|
| 0 | Kural ve deneme kopyası | Bitti (kullanıcı denedi: "Sorunsuz") |
| 1 | Kesin düzeltmeler | Bitti (kullanıcı denedi: "Sorunsuz") |
| 2 | Büyük temizlik | Bitti (kullanıcı denedi: "Sorunsuz") |
| 3 | Tehlikeler savunma sistemine | Kodlandı; `unity_pull`'da |
| 4 | Dükkân, Demirci, İstatistikler | Kodlandı; `unity_pull`'da |
| 5 | Blender 1: dört düşman | Üretildi; `unity_pull`'da |
| 6 | Tempo Etkileri: Önsezi | Prototip 7'ye kadar; `unity_pull`'da |
| 7 | Ödüller ve kapılar: Mühürdarlar | Kodlandı; `unity_pull`'da yok |
| 8 | Blender 2 | Paket 1–4 üretildi; `unity_pull`'da yok. Paket 5 → 1D, İblis Eli → 2D, Vahşi/Dev → 3D |
| 9 | Elitler ve mini boss'lar | 2A ve 3A'ya taşındı |
| 10 | Yayın hazırlığı | Dalga 4'e taşındı |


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

**Prototip 1: hayalet + Dash'le arkaya geçiş (kodlandı, 2026-12-02):** `OnseziSystem`. Ayarlar > Oynanış > "Önsezi (Tempo, deneme)" (varsayılan açık). 2026-12-09'dan beri satırın adı "Önsezi hayaletlerini göster": yalnız hayalet ve mor iz çizimini kapatır, okuma kuralları ayardan bağımsızdır (K05).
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
