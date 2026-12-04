# TempoPedia: Ebe'nin Defteri (Dalga 2, Hat 2B)

Durum: 2026-12-04. Çerçeve ve ilk içerik yazıldı; erişim yeri ve görsel dil kullanıcı kararını bekliyor (aşağıda "Açık kararlar").
Kaynaklar: `yol-haritasi.md` (2B, 3B), `hikaye-temeli.md`, `geri-bildirim-dili.md`, `silah-kimligi.md`.

## Ne yapar, ne yapmaz

- Defter **yeni oyun kuralı eklemez**. Yalnız olanı anlatır: düşmanı, silahı, mekaniği, dünyayı.
- Sayfalar **yaşandıkça yazılır**. Okunacak bir ansiklopedi değil; Ebe'nin, oyuncunun her doğuşunu izleyip tuttuğu kayıt.
- Eğitim de defterin içindedir: bazı sayfalarda **Dene** düğmesi vardır, donmuş andan (Hub) bir yankı çağırır.

## Özgün fikir: yazılmamış satır bir izdir

Kilitli satır gri bir "???" kutusu değildir. Sayfada, yazılacak satırın yerinde **bir iz** durur ve oyuncu her ilgili şeyi yaşadıkça iz dolar.
Sayı yine yanındadır ("yenildi 12 / 15"), ama göz önce izi okur. Üç aday dil var (kullanıcı seçecek):

| Dil | Kilitli satır | Sayfanın başı | Risk |
|---|---|---|---|
| **Nabız** | Düz bir kalp çizgisi; her sayaç adımı çizgiye bir vuruş ekler. | Sayfanın kendi nabzı: yazılan / görünen satır. | Kalp/nabız motifi oyunda zaten çok (Nabız Odası, Tempo); defter de aynı şeyi söylerse motif aşınabilir. |
| **Kırık** | Sayfada kapalı bir çatlak; yaşadıkça soldan sağa açılır. | Aynı çatlak, sayfa doldukça açık. | Çatlak zaten "zaaf" anlamında kullanılıyor (Silah Kimliği'nin kızıl çatlağı); iki anlam çakışabilir. |
| **Mürekkep** | Boş mürekkep noktaları; her adım bir nokta doldurur. | Noktalar. | En sakin ve okunur olan; ama en az "bu oyuna ait" olan da bu. |

Görüntüler: `Docs/AssetStudio/onizleme/tempopedia/secenek_0_nabiz.png`, `secenek_1_kirik.png`, `secenek_2_murekkep.png`.

İkinci özgün parça: **ölüm de öğretir.** Bir düşman seni öldürünce Ebe onun sayfasına bir kenar notu düşer (`Kenar` sesi, solda ince çizgi).
Bu satırlar yazılana kadar hiç görünmez: oyuncuya "öl de açılsın" hedefi koymaz. Sınırlıdır (varsayılan 2): zorlanan oyuncuya yardımdır, ölüm ödül olmaz.

## Sayaçlar ve eşikler

Hepsi mevcut olaylardan beslenir; yeni olay yok (`UI/TempoPedia/TempoPediaBook.cs`).

| Anahtar | Kaynak |
|---|---|
| `seen:<düşman>` | `EnemyBase.ActiveEnemies` taraması (0,25 sn). Düşman sayfası ilk karşılaşmada açılır. |
| `kill:<düşman>` | `EnemyBase.OnAnyEnemyKilled` (yarığa düşen de bu yoldan ölür). Eğitim kuklası, yankı ve ilerleme saymayan düşman sayılmaz. |
| `parry`, `parry.perfect`, `dodge`, `dodge.lastmoment`, `clash`, `blood`, `deflect`, `doublebreak` | Dövüş olgu yolu (`CombatCore` olguları). Yalnız birincil olgu sayılır (tek tehdit, tek sayı); çifte kırılma her zaman ikincildir, o sayılır. |
| `onsezi` | `OnseziSystem.Reads` artışı. Duyuru ayarı "Kapalı" olsa da sayar. |
| `tier.t3` | Tempo kademesi T3'e çıkış anı. |
| `death:<düşman>`, `deaths` | Son hasar olgusunun sahibi + koşunun ölümle bitmesi (`EconomyManager.OnRunEnded`). Ölümcül darbe 6 sn'den eskiyse ya da kaynak belirsizse (yarık, bilinmeyen) hiçbir düşmana yazılmaz. |
| `runs` | Eski kayıttan taşınır. |

Eşikler veridedir: `Resources/TempoPedia/TempoPediaAyar.asset` → `killTiers` (öneri 5/15/30), `deathHintCap` (2), `deathBlameSeconds` (6). Varlık yoksa aynı varsayılanlar.
Düşman sayfası kademeleri: 1 "seni nasıl okur", 2 "zaaf ve karşılık", 3 "hikâye". Bazı satırlar başka sayaçla açılır (Düellocu: 10 Kusursuz Parry; Rezonatör: 10 Önsezi).

"Dene" sırasında (Hub) olgular yalnız alıştırmaya gider; defterin genel sayaçları Hub'da birikmez.
Yeni satır yazılınca oyunda tek duyuru servisinden "DEFTERE YAZILDI · SAYFA" geçer (`CombatCallout`, `Lesson` türü, aynı yazı bütçesi); Hub'da ve koşu sonunda duyuru yoktur, defter rozetle işaretlenir.

## Bölümler ve yazılan sayfalar

- **Düşmanlar (13):** Er, Düellocu, Suikastçı, Atılgan, Nişancı, Büyücü, Kor, Tuzakçı, Rezonatör, Muhafız, Bağlayıcı, Vahşi, Dev. Her biri: açık satır, üç kademe, iki ölüm notu.
- **Boss'lar (6):** Büyük Şeytan, Büyük Şeytan'ın Yankısı, Demon King, Heroine, Reddedilen Yarı: İblis, Reddedilen Yarı: İnsan. Yenilgi sayısıyla (1/3/5) açılan satırlar ve ölüm notları.
- **Silahlar:** "Silah Kimliği" (altı eksenin anlamı) + silah listesinden çalışma anında kurulan her silahın sayfası (açılmış silahlar; açıklama + Silah Kimliği çizelgesi).
- **Mühürdarlar:** genel sayfa + dört Mühürdar (ilk armağanında açılır); sayfada tanınan armağanlar listelenir (yalnız eline geçenler).
- **Mekanikler:** Tempo, Önsezi, Parry, Kusursuz Parry, Saptırma, Dash, Çarpışma, Gard ve Denge, Kızıl Uyarı, Formlar. Baştan açık; bağlam ipuçları sayaçla eklenir.
- **Dünya:** Duran Saniye, Ebe, Yeniden Doğuş (ilk ölümden sonra), Yıldız. Dil "Doğduğun saniye" anlatısıdır.

Metinler `UI/TempoPedia/TempoPediaCatalog.cs` içindedir. Gemini kullanılmadı; metinler elle yazıldı.

## Dene (eğitim çerçevesi)

- Yalnız Hub'da. Düğme pencereyi kapatır, donmuş andan bir **yankı** çağırır: alıştırmanın düşman türünün hasarsız kopyası (EnemySO klonu, hasar 0 → eğitim kuklası sınıfı; XP, ödül, defter sayacı yok).
- Üstte şerit: "DENE · TEMEL SAVAŞ · PARRY", hedef, "x / n". Yankı ölürse 1,2 sn sonra yeniden kurulur. Esc bırakır (kayda bir şey yazmaz).
- Hedef dolunca alıştırma kayda yazılır, sıradaki açılır. Alıştırmalar sıralıdır.
- Örnekler (Temel Savaş): **Parry** (3 Parry; Kusursuz da sayılır) → **Dash** (2 Dash) → **Kusursuz Parry** (1 Kusursuz Parry). Yankı: Er.
- Kod: `Scripts/Hub/TempoPediaTrials.cs`; alıştırma verisi katalogda (`PediaTrial`).

## Erişim

Şimdilik Hub'da **Ebe'nin kürsüsü** (yer tutucu): yürünebilir alanın sol alt köşesinde nabızla soluyan mor halka ve açık defter (`Scripts/Hub/TempoPediaStation.cs`, sahne dosyası değişmez, çalışma anında kurulur). `[E] Ebe'nin Defteri`; aynı tuş ya da Esc kapatır. Pencere oyunu durdurur (Hub'da da: tıklarken kılıç savrulmasın).
Ebe NPC'si 3C'de gelince kürsü onun yanına taşınır.

## Kayıt

`SaveData.pedia` (`TempoPediaSaveState`, şema 1): sayaçlar, bayraklar, okunan satırlar, biten alıştırmalar, son ölüm hamleleri.
Eski kayıtta alan yoktur: yükleme sırasında boş durum kurulur ve **bir kez** geriye dönük doldurulur (şema kapılı): öğrenme sayaçlarından Parry/Kusursuz/Saptırma/Çarpışma (kaybedilen ve ezilen hariç)/Önsezi, açık silahlar, seçili form, oynanmış koşu sayısı, "Büyük Şeytan görüldü". Kayıt sürümü değişmedi.
Sınır: öğrenme sayaçları en çok 20'de durduğu için geriye dönük sayılar da en çok o kadardır.

## Açık kararlar (kullanıcıya soruldu)

1. Erişim yeri: Hub kürsüsü mü, kısayol tuşu mu, duraklatma menüsü mü (ya da birkaçı)?
2. Görsel dil: Nabız / Kırık / Mürekkep.
3. Oyun duraklatılmışken (koşu içinde) defter açılabilsin mi? Şimdilik hayır: yalnız Hub (`TempoPediaPanel.AllowOutsideHub`).

## 3B'ye kalanlar

- Bütün alıştırma izleri (Temel Savaş dışındakiler: silah başına, düşman başına, Önsezi, Saptırma için mermili yankı).
- Yankının kendine ait görünüşü (şimdi düşmanın kendisi; "hayalet" malzemesi yok).
- Düşman/boss sayfalarına ölüm hamlesine göre ayrışan notlar (hamle kaydı tutuluyor: `deathMoves`; metinler henüz hamleye göre ayrışmıyor).
- Ebe NPC'si ve kürsünün yeri (3C ile).

## Bilinen boşluklar

- Kürsü ve defter simgesi yer tutucu çizimdir.
- "Demon King" ve "Heroine" sayfa adları verideki adlardır; Türkçe adları henüz yok.
- Yankının (hasar 0 kopya) kendi davranışını sürdürdüğü varsayılır; uzun süre içinde nasıl davrandığı yalnız otomatik testteki kısa süreyle denendi.
- Boss sayfaları Hub'dan denenmedi (Hub'da boss yok); açılma kuralları harness'te denendi.

## Doğrulama

- `Tools/OmurgaHarness` (TempoPediaTests: eşikler, ölüm ipuçları, alıştırma sırası, kayıt göçü, katalog kuralları).
- İzole Unity: `TempoPediaShowcase` (`-tbTempoPedia`), rapor `Docs/AssetStudio/raporlar/tempopedia-2b.json`.
