# İlişki sistemi ve savaş içi bağ

Durum: **tasarım taslağı, yazı masası (2026-12-04).** Kod yok. Sayılar ilk öneridir ve oynanarak ayarlanır.

Kullanıcı kararları:
- Hikâye temeli, iki romantizm adayı (Elyra, Lilith), üç yoldaş (Elyra arkadan hasar, Ozan hafif destek, Lilith bitirici), açılış düzenleri ve "tek sistem, iki kural" önerisi: **"Hepsine okeyim."**
- "Savaş içi ilişki geliştirme sisteminin kurallarını da iyi yazalım tabii ki. Korumaya çalışırken ölmek de yaşanılabilecek bir senaryo sonuçta. İlişki sistemini de lütfen iyi yazalım."
- Önceki tur: diyaloglar üç kategoride (gündelik tekrar eden, gümüş hikâye, altın özel).

Bu belgede kullanıcı kararı olarak işaretlenmeyen her kural asistanın önerisidir.

İlgili belgeler: `hikaye-temeli.md` (NPC'ler, yoldaşlar, diyalog kategorileri), `game-design-bible-v1.0.md` §9.2, §9.4, §9.5, `combat-v3-tasarim.md` (P29, H07, H11, H13).

---

## 1. Dört ilke

1. **Puan kapıyı açmaz, anı açar.** Bağ puanı bir kademenin eşiğine gelir ama geçişi yapmaz. Her kademe geçişi, o NPC'yle yaşanmış belirli türde bir **anı** ve onun açtığı bir altın sahne ister. Böylece ilişki tekrarlanan konuşmayla ya da tek bir odayı tekrar tekrar oynayarak ilerletilemez.
2. **Savaş ilişkiyi etkiler, ilişki savaşı etkilemez.** Yoldaşın gücü ayrı bir **yoldaş seviyesinden** gelir (§6). Romantizm ve dostluk güç satın alma aracı değildir.
3. **NPC'ler sayı değil anı hatırlar.** Önemli olaylar NPC'nin hafızasına kayıt olarak düşer: ne oldu, hangi düşman, hangi oda, hangi gün. Gümüş ve altın konuşmalar bu kayıtları anar ("O Düellocu'nun önüne geçtiğin gün..."). Bu, "bazıları yerinde olsun" isteğinin mekanizmasıdır.
4. **Bağ zamanla erimez.** Bir NPC'yle uzun süre ilgilenmemek ceza değildir. Yalnız onun hakkında söylenecek bir şeyler birikir ("özlem" gündelik satırları). İlişkiyi geri götüren tek şey kırgınlıktır (§7) ve o da onarılabilir.

---

## 2. Veri

Her NPC için (kayıtta, koşudan bağımsız, kalıcı):

| Alan | Ne |
|---|---|
| `bag` | Gizli bağ puanı, 0–100. Oyuncuya sayı olarak hiç gösterilmez. |
| `kademe` | Yabancı, Tanıdık, Güven, Yakınlık, Bağlılık |
| `yol` | Dostluk ya da Romantizm (yalnız iki aday; Yakınlık'ta seçilir) |
| `anilar` | Son 24 anı kaydı (tür, gün, düşman türü, oda, kısa bağlam). Eskiler silinir ama "kademe anıları" kalıcıdır. |
| `bekleyen` | Sırada bekleyen gümüş ve altın konuşmalar |
| `kirginlik` | Yok ya da etkin (nedeniyle birlikte) |
| `gunlukKonusma` | Bugün söz kaynağından bağ alındı mı |
| `soz` | Verilmiş ve tutulmamış sözler |

Her yoldaş için ayrıca:

| Alan | Ne |
|---|---|
| `yoldasSeviye` | 1–5 (§6) |
| `yoldasDeneyim` | Seviye ilerlemesi |
| `yaraliGun` | Kaç gün daha savaşamaz |
| `dususSayaci` | Son 5 günde kaç kez düştü (kırgınlık için) |

Kayıt mevcut `SaveManager` göçü ile eklenir; eski kayıtlarda her NPC Yabancı ve 0 başlar.

---

## 3. Kademeler ve kapılar

Eşikler (öneri): Tanıdık 10, Güven 30, Yakınlık 60, Bağlılık 100. Eşiğe gelen bağ orada durur; fazlası **taşmaz, birikmez.** Geçiş, aşağıdaki anı yaşandığında açılan altın sahneyle olur.

| Geçiş | Eşik | Gereken anı (biri yeter) | Açılan |
|---|---|---|---|
| Yabancı → Tanıdık | 10 | İlk tanışma sahnesi | Gündelik konuşma havuzu, NPC'nin Hub hizmeti |
| Tanıdık → Güven | 30 | **Yoldaş:** bir koruma anı ya da "beni kurtardı" anı. **Yoldaş olmayan:** kişisel görevin ilk adımı. | Kişisel görev, NPC'nin geçmişine dair gümüşler |
| Güven → Yakınlık | 60 | Kişisel görevin ikinci adımı **ve** savaşta ya da Hub'da yaşanmış bir "ağır an" (§5.4 Fedakâr ölüm, §5.5 Senin için düştü, ya da görevdeki bir seçim) | Altın sahne: **dostluk mu, romantizm mi** (yalnız Elyra ve Lilith) |
| Yakınlık → Bağlılık | 100 | Kişisel görevin sonu: "O saniyede ne yapıyordum" itirafı ve yarım kalan işin tamamlanması | Hub değişimi (§8), son altın sahne, ebeveyn boss'u ve sonlarda NPC'ye özgü satırlar |

**Romantizm kuralları:**
- Yakınlık'taki altın sahnede romantizm seçilmezse dostluk yolu sürer. Dostluk yolunun Bağlılık sahnesi de tamdır, kesilmiş bir romantizm değildir.
- **Aynı anda tek romantizm.** Biriyle romantizm yolunu seçtiğinde öbürüyle romantizm kapanır ama ilişki sürer. Öbürünün dostluk yolu açık kalır.
- Elyra ile Lilith arasındaki gerilim romantizme göre değişir: biri seçilince öbürünün ona bir gümüş konuşması açılır. Kıskançlık mekaniği yoktur; bağ düşmez.
- Romantizm bir kez ve yalnız bir altın sahneyle bitirilebilir ("ayrılık"). Geri alınamaz; o NPC ile dostluk sürer.

### 3.1 Romantizm ile dostluğun ayrımı
Kullanıcı isteği (2026-12-04): "Romantizmi de dikkatli ayırt ettir ya lütfen." Aşağıdakiler bunun kurallarıdır (öneri).

1. **Romantizm kazara başlamaz.** Yalnız oyuncunun açık seçimiyle başlar. Romantik diyalog seçenekleri görünür bir işaret taşır (öneri: seçeneğin yanında yarım bir yıldız). İşaretsiz hiçbir seçenek romantizme götürmez; nazik ya da sıcak bir cevap dostluk sayılır.
2. **Seçim tek tık değil, bir sahnedir.** Yakınlık altın sahnesinde oyuncu romantik seçeneği seçer, NPC karşılık verir ve oyuncuya ikinci bir cevap sorulur ("geri çekil" ya da "kal"). Yanlışlıkla seçilmiş bir romantizm aynı sahnede geri alınabilir.
3. **Öncesi ipucu, bağ değil.** Güven kademesinde yalnız iki adayda 1–2 "gerilim" gümüş satırı çıkar. Oyuncunun ilgisiz cevabı hiçbir şeyi kapatmaz, yalnız o satırı bitirir.
4. **Dostluk eksik romantizm değildir.** Yakınlık'tan sonra iki yol ayrı yazılır: her yolun 2–3 kendine özgü altın sahnesi var. Aynı sahne yolun etiketini değiştirerek tekrar kullanılmaz. Dostluk yolunun Bağlılık sahnesi de kendi doruğudur.
5. **İkinci şans bir kez.** Yakınlık'ta dostluk seçildiyse romantizm Bağlılık'a geçişteki altın sahnede bir kez daha sorulur, sonra kapanır.
6. **İki adayın romantizmi birbirine benzemez:**

| | Elyra | Lilith |
|---|---|---|
| Nasıl söyler | Açıkça ve hızlı söyler, hemen ardından şakaya vurur | Söylemez, gösterir; tek cümlelik itiraf, uzun sessizlik |
| Hub'da | Yanına oturur, eşyalarını "ödünç alır", koşudan dönüşünü kapıda bekler | Arkanda durur, nöbet tutar gibi; Hub'a dönüşünde yalnız başını eğer |
| Korkusu | Yeniden donmak, bir saniyede her şeyi kaybetmek | Yine duraksamak; bu kez yanlış yönde |
| Kırılma anı | Yirmi yılın acısını ilk kez şakasız söylediği an | Duraksamasının nedenini söylediği an |
| Savaşta (güç değişmez) | Seni kurtarınca romantizme özgü satır; fedakâr ölüm tepkisi ayrı yazılır | Romantizmde bitirme hamlesinden sonra kısa bir bakış; fedakâr ölüm tepkisi ayrı yazılır |

7. **Hikâyede yeri:** romantizm partnerinin ebeveyn boss dövüşündeki saniye anında ve dört sonun metninde kısa, ona özgü bir satırı olur. Dostluk yolundaki NPC'nin de satırı vardır ama farklı yazılır.
8. **Bitiş:** oyuncu romantizmi bir altın sahneyle bitirebilir. NPC de bitirebilir: romantizm sürerken aynı NPC'yle **iki kez** kırgınlık yaşanırsa ikinci barışma sahnesi bir ayrılık sahnesine döner ve dostluk sürer. (Risk: oyuncu bunu ceza gibi hissedebilir; kırgınlık nedenleri açık ve önceden sezilebilir olmalı.)
9. **Ton sınırı:** yakınlık sahneleri jest ve imayla anlatılır; açık içerik yok.

**Form seçimi** kademeyi düşürmez. NPC'nin kişiliğine göre bir gümüş ya da altın sahne açar. Lilith Kırık Boynuz'da geçici bir **soğukluk** durumuna girer: bağ almaya devam eder ama bir sonraki kademe sahnesi, Lilith'in Kırık Boynuz'u anladığı ayrı bir altın sahneden sonra gelir. Bu bir ceza değil, ilişkinin dönemecidir.

---

## 4. Söz kaynağı (Hub)

| Olay | Bağ | Sınır |
|---|---|---|
| Gündelik konuşma | +1 | Günde bir (yeniden doğuş başına) |
| Gümüş konuşmada uygun seçim | +3 | Her gümüş bir kez |
| Gümüş konuşmada NPC'nin sevmediği seçim | −2 | Her gümüş bir kez |
| Kişisel görev adımı | +8 | Her adım bir kez |
| Söz tutmak | +5 | |
| Söz bozmak | Kırgınlık (§7) | |
| Koşudan getirilen, NPC'ye uygun eşya (nadir) | +3 | Günde bir, NPC başına |

Seçimlerde iyi ya da kötü cevap yoktur. Seçim NPC'nin kişiliğine uyar ya da uymaz. Elyra yalana gülüp geçer; Lilith için yalan kırgınlık sebebidir.

---

## 5. Savaş kaynağı: kurallar

Bu bölüm yalnız çağrılan yoldaşın bulunduğu odada geçerlidir.

### 5.1 Temel olaylar

| Olay | Tanım | Bağ | Yoldaş deneyimi | Sınır |
|---|---|---|---|---|
| Çağrı | Kapıda yoldaşı seçip odaya girmek | +1 | — | Koşu başına bir |
| Birlikte bitirilen oda | Yoldaş odanın sonuna kadar ayakta kaldı | +1 | +1 | Koşu başına 3 |
| Birlikte öldürme | Aynı düşmana 3 sn içinde ikiniz de vurdunuz ve düşman öldü | — | +0,2 | Oda başına 5 |

### 5.2 Koruma anı: tanım

Koruma anı, **yoldaşa yönelen gerçek bir saldırının senin müdahalenle ona ulaşmamasıdır.** "Gerçek" demek: saldırının hedefi yoldaştı, isabet çizgisinde yoldaş vardı ve saldırı kesilmeseydi ona değecekti. Mevcut savaş çekirdeği bunu zaten ölçüyor: tehdit kimliği, hedef ve vuruş kutusu (`ThreatBridge`, `EnemyPlayerHitUtility`). Yoldaş da bir hedef olarak bu yola girer.

Sayılan müdahaleler:

| Müdahale | Nasıl |
|---|---|
| Araya girip Parry ya da Clash | Saldırıyı yoldaşın önünde savuşturmak ya da çarpışmak |
| Üstlenmek (H07 Fedakârlık) | Darbenin bir kısmını üstüne almak |
| Önleyici vuruş | Saldırının hazırlık penceresinde saldıranı sersemletmek, gardını kırmak ya da öldürmek |
| Çekmek (P29 Meydan Okuma) | Yoldaşa kilitlenmiş düşmanın ilgisini kendine çekmek |
| Kritik koruma (H13 Merhamet) | Kritik candaki yoldaşa gelen ağır saldırıyı karşılamak |

Değerler: koruma +2 bağ, kritik candaki yoldaş için +3. **Oda başına en çok 3, koşu başına en çok 6 koruma sayılır.** Aynı düşmanın aynı saldırısı bir kez sayılır.

**Okunurluk (zorunlu):** yoldaşa yönelen saldırı, oyuncuya yönelenden ayrı bir işaret taşır. Öneri: düşmanın hazırlık işaretinin yoldaş tarafında ince bir yay. Oyuncu korumayı göremezse bu sistem yalnız rastlantıya döner. Bu işaret 1C'nin duyuru servisinden değil, düşmanın kendi hazırlık görselinden gelir; ekrana yazı eklemez.

### 5.3 "Beni kurtardı" anı

Ters yön: **yoldaş seni kurtarır.** Sana yönelen gerçek bir saldırı, yoldaşın müdahalesiyle sana ulaşmaz ya da canın %25'in altındayken yoldaş saldıranı bitirir.
- Elyra: hazırlık penceresindeki düşmanı bıçakla düşürür.
- Lilith: sersemlemiş saldıranı bitirir.
- Ozan: şarkının Önsezi kıpırtısı tam o saldırıda açılır (bu bir koruma değildir; Ozan'ın anısı "şarkım seni gördü" olarak düşer ve bağ vermez, yalnız gümüş konuşma açar).

Bağ +3; anı kaydı "seni kurtardı" olarak düşer. Sınır: oda başına bir, koşu başına üç. Bu anı Güven kapısını açabilir.

### 5.4 Korumaya çalışırken ölmek (kullanıcının sorusu)

**Fedakâr ölüm:** oyuncu, yoldaşı korurken ölürse bu ilişkinin en ağır anılarından biridir.

Tanım: oyuncunun ölümü şu durumlardan birinde olursa fedakâr sayılır:
- Seni öldüren darbe, yoldaşa yönelmişken senin araya girmenle sana gelen darbeydi (araya girme, üstlenme ya da çekme).
- Ölümünden önceki 4 saniye içinde en az bir koruma anı yaşadın ve o sırada yoldaşın kritik candaydı.

Sonuç:
- Koşu biter (ölüm her zamanki gibidir; ödül ya da ceza değişmez).
- Bağ +10 (eşikteki tavanı aşmaz). Ayrıca fedakâr ölüm, Güven → Yakınlık kapısının istediği "ağır an" anısı sayılır.
- **Kademe başına bir kez.** Aynı kademede ikinci fedakâr ölüm bağ vermez; anı yine düşer, NPC bunu hatırlar ve tepkisi değişir.
- Yeniden doğuşta o NPC'nin bekleyen altın sahnesi açılır. Tepki kişiliğe göredir:
  - **Elyra:** öfkeli ve korkmuş. "Ölmen gerekmiyordu. Bir daha yaparsan seni ben öldürürüm." İkinci kez olursa susar ve ağlar; bu gümüş satırdır.
  - **Lilith:** önce tek kelime: "Neden?" Altın sahnede duraksamasıyla bağ kurar: "Ben o gece duraksadım. Sen hiç duraksamadın."
  - **Ozan:** şarkısına bir dize ekler. O dize sonraki koşularda şarkısında çalar.
- **Kötüye kullanım önlemi:** fedakâr ölüm kademe başına bir kez bağ verir ve kendi başına kademe atlatmaz; eşik puanı yine gerekir (+10 bunun bir kısmını karşılar). Bilerek ölmek ilişkiyi hızlandırmaz, yalnız bir anı bırakır.
- **Yan sonuç:** fedakâr ölümde yoldaş ayakta kalmışsa yaralanmaz. Yoldaş da düşmüşse ikisi de yaralı sayılmaz, bunun yerine "birlikte düştük" anısı oluşur.

### 5.5 Yoldaş senin için düşerse

Yoldaşın canı biter ve onu düşüren darbe sana yönelmişken yoldaşın araya girmesiyle ona gelmişse:
- Yoldaş düşer ve 2 gün yaralıdır.
- Bağ +5 ve **borç** anısı düşer. Sonraki Hub dönüşünde gümüş konuşma açılır; borcu ödemek için kısa bir kişisel istek gelir (bir sonraki koşuda belirli bir şey getirmek ya da yapmak).
- Kademe başına bir kez sayılır. Bu anı da Güven → Yakınlık "ağır an" kapısını açabilir.

### 5.6 Yoldaş başka nedenle düşerse

- Yoldaş 2 gün yaralıdır. Bağ düşmez.
- Yaralı yoldaş Hub'da görünür (yaralı duruş, sargı) ve çağrılamaz. İlk düşüşü bir gümüş konuşma açar.
- **Tekrar eden düşüş:** son 5 günde 3. kez düşerse kırgınlık başlar: "Beni hep öne atıyorsun." (§7)
- H11 Güven Veren Varlık açıksa yoldaş sendelemeden daha hızlı toparlanır; düşme olasılığı azalır.

### 5.7 Sınırlar ve dürüstlük

- Dost ateşi yok: oyuncunun saldırıları yoldaşa değmez.
- Bütün savaş bağı sınırları gün değil **koşu** başınadır; hızlı ölüp yeniden başlamak sınırları sıfırlar ama koşu başına bağ zaten küçüktür (en çok ~1 + 3 + 6 + 3 ≈ 13).
- Boss odaları: yoldaş çağrılabilir. Boss'un hedefleme kuralı yoldaşı ancak boss'un kimliği uygunsa seçer (ör. Heroine kahramanın yanındakini önce dener). Bu, boss tasarımlarında (3F) ayrıca kararlaştırılır.

---

## 6. Yoldaş seviyesi (savaş gücü)

Yoldaşın gücü ilişkiden değil, bu seviyeden gelir.

| Seviye | Deneyim | Açılan |
|---|---|---|
| 1 | 0 | Temel davranış |
| 2 | 4 | Rolün ikinci hamlesi (Elyra: delici atış; Lilith: ikinci bitirme; Ozan: ikinci şarkı) |
| 3 | 10 | Koşu başına ikinci çağrı (aynı ya da başka yoldaş) |
| 4 | 18 | Daha az yaralanma süresi (1 gün) |
| 5 | 30 | Rolün imza hamlesi (yoldaşın kendi "vurucu anı"; tasarımı 3C'de) |

Deneyim kaynakları: birlikte bitirilen oda +1, birlikte öldürme +0,2, korumada hayatta kalmak +0,5. Bağ kademesi yoldaş seviyesini kilitlemez, açmaz.

Dört pasif perk yoldaş sistemiyle çalışır: P29 (ilgiyi kendine çek), H07 (üstlen), H11 (yoldaş hızlı toparlanır), H13 (kritik yoldaşı koru, küçük iyileşme). Dördü de koruma anına sayılır; ilişki onları güçlendirmez.

---

## 7. Kırgınlık ve barışma

Kırgınlık, ilişkiyi geri götüren tek durumdur. Etkin olduğu sürece:
- Söz ve savaş kaynağından bağ gelmez.
- Bekleyen kademe sahnesi açılmaz.
- Gündelik konuşmalar soğuk havuza geçer.
- Yoldaş yine çağrılabilir; savaş gücü değişmez (ilke 2).

| Neden | Örnek |
|---|---|
| Söz bozmak | Kişisel görevde verilen sözü tutmadan görevi kapatmak |
| Kişiliğe ağır ters seçim | Lilith'e yalan; Elyra'nın yirmi yılını alay konusu yapmak |
| Tekrar eden düşüş | Yoldaşın son 5 günde 3 kez düşmesi |
| Hikâye kararı | NPC'nin değerine ters düşen ebeveyn kararı (yalnız ilgili NPC'de; ör. Lilith ve Demon King) |

**Barışma:** kırgınlık bir gümüş konuşmayla başlar ve ona bağlı küçük bir barışma isteğiyle biter: bir koşuda belirli bir şeyi yapmak ya da onu bir odada korumak (bir koruma anı). Barışma sahnesi altındır ve kırgınlık anısı NPC'nin hafızasında kalır; sonraki konuşmalar onu anabilir.

---

## 8. Hub'da görünen ilişki

Sayı gösterilmez. İlişki Hub'da görünür:
- **Tanıdık:** NPC adınla seslenir.
- **Güven:** NPC Hub'da kendi köşesinden çıkar, öbür NPC'lerle konuşur (NPC'ler arası gümüşler).
- **Yakınlık:** kahraman Hub'a döndüğünde NPC yanına gelir; romantizm yolunda selam değişir.
- **Bağlılık:** NPC, kahramanın doğduğu odaya (Hub'ın donmuş merkezi) kendi yarım kalan işinden bir eşya bırakır. Elyra'nın yıldız haritası, Lilith'in kınına sokulmamış hançeri, Ozan'ın bitmiş şarkısının kâğıdı. Üçü de oradaysa Duran Saniye'nin merkez ışığı değişir.
- **Yaralı yoldaş:** sargıyla oturur, çağrılamaz, konuşmaları kısalır.

---

## 9. Diyalog bağlantısı

Kategoriler `hikaye-temeli.md` §7'de. İlişki sistemiyle bağı:
- **Gündelik:** kademeye ve duruma göre havuz (Tanıdık, Güven, Yakınlık, romantizm, kırgın, yaralı). Anı kaydından küçük değişken satırlar ("dünkü Muhafız").
- **Gümüş:** anılarla tetiklenir: koruma, kurtarma, düşüş, form seçimi, aynı boss'a yenilgi.
- **Altın:** kademe geçişleri, fedakâr ölüm, borç, romantizm seçimi, barışma, Bağlılık.
- **Sıra:** önce altın, sonra gümüş, en yeni olay önce. Bir Hub dönüşünde bir NPC'de en çok bir altın oynar.

---

## 10. Örnek akış: Lilith

1. Büyük Şeytan, form seçimi (Kana Teslim). Lilith açılır, tanışma sahnesi: Tanıdık.
2. Üç koşuda çağrı, birlikte bitirilen odalar, iki koruma anı → bağ 30. Bir Düellocu'nun Lilith'e yönelen saplamasını Parry'lemek "koruma" anısı olarak düşmüştü → Güven altın sahnesi: "Neden önüme geçtin? Ben senin için duraksamadım bile... ya da duraksadım."
3. Kişisel görev: o gece Demon King'in verdiği emrin kâğıdını bulmak. İki adım.
4. Bir boss odasında Lilith kritik canda; kahraman Demon King'in komutanının darbesini üstlenir ve ölür → fedakâr ölüm. Yeniden doğuşta altın sahne: "Ben o gece duraksadım. Sen hiç duraksamadın." Dostluk ya da romantizm seçimi.
5. Görevin sonu ve itiraf → Bağlılık. Hançer doğduğun odaya bırakılır.

---

## 11. Uygulama notları (3C için)

- Yoldaşlar düşman hedefleme sistemine bir hedef olarak girer; `CombatDirector` ve `EncounterRoles` saldırı sırası sınırlarına yoldaşı da katar.
- Koruma tespiti yeni bir olay katmanıdır: tehdit kimliği (`ThreatBridge`), hedef ve isabet çizgisi ile oyuncunun müdahale sonucu tek bir `CompanionGuardEvent`'te birleşir. Harness testleri: koruma sayılır ya da sayılmaz durumları, sınırlar, fedakâr ölüm penceresi, borç.
- Kayıt: `SaveManager` göçü; ilişki verisi koşudan bağımsızdır, yoldaş yarası gün sayacına (`dayIndex`, `RunEndRules`) bağlıdır.
- Diyalog verisi ScriptableObject ya da tablo; toplu taslaklar Gemini ile, altınlar elle.

---

## 12. Riskler

- **Koruma tespiti hatalı sayabilir:** yoldaşa değmeyecek bir saldırıyı koruma sayarsa sistem ucuzlar; gerçek korumayı kaçırırsa oyuncu haksızlık hisseder. Harness ile tek tek denetlenmeli.
- **Okunurluk:** yoldaşa yönelen saldırının işareti kalabalık odada kaybolabilir.
- **Fedakâr ölüm cazibesi:** sınırlar konmasına rağmen bazı oyuncular ölümü ilişki aracı olarak görebilir. Bağ etkisi küçük tutuldu; ağırlık anıda ve sahnede.
- **İçerik yükü:** üç yoldaş + iki romantizm yolu + kırgınlık ve borç sahneleri ciddi yazım işi. Altın sahne sayısı NPC başına 4–6 sınırında tutulmalı.
- **"Süs" algısı:** ilişki savaş gücünü etkilemediği için önemsiz görünebilir; Hub değişimleri ve anıyı anan konuşmalar bunu taşımalı.

## 13. Açık sorular (3C'ye kadar)
- Eşik sayıları ve koşu başına bağ sınırı oynanarak ayarlanacak.
- Boss'ların yoldaşa saldırma kuralları (3F).
- Kırgınlık nedenleri listesi NPC'lerin kişilikleri yazılınca kesinleşir (Dalga 2 yazı masası).
