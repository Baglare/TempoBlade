# Yazı masası 2: kadro, yoldaşlar ve boss'lar

Durum: **taslak, yazı masası Dalga 2 (2026-12-04).** Kod yok. Bu belgedeki her şey asistanın önerisidir; kullanıcı kararı olarak işaretlenen satırlar dışında hepsi onay bekler. Sayılar ilk öneridir ve oynanarak ayarlanır.

Dayandığı kararlar: `hikaye-temeli.md` (çekirdek, beş NPC, iki romantizm adayı, üç yoldaş, diyalogların üç kategorisi, boss düzeni), `iliski-sistemi.md` (bağ, kademeler, koruma anı, yoldaş seviyesi, kırgınlık), `kosu-yapisi.md` (oda düzeni, yer tutucu boss'lar), `boss-saldirilari.md` (boss hamle havuzu), Aşama 7 (Mühürdarlar).

Yeni mekanik bütçesi: kullanıcı fazla yeni mekanikten çekiniyor ("en sonunda elimizde patlamasın"). Bu yüzden her tasarımın yanında **"Yeni mi?"** satırı var: mevcut sistemle yapılabilenler ayrı, gerçekten yeni olanlar ayrı yazıldı. Gerçekten yeni olan parça sayısı belgenin sonunda toplanır.

---

## 1. NPC kadrosu

Beş NPC, hepsi doğumun olduğu saniyede donmuştu (§2 `hikaye-temeli.md`). Her biri için: kim, ses, o saniyede, istediği, İnsan ve İblis'e bakışı, Hub'da açtığı, taşıdığı gerçek, kişisel görev (üç adım), kırgınlık nedenleri, örnek satırlar ve altın sahne başlıkları.

**Ortak kural (öneri):** her NPC'nin bir **yarım kalan işi** var; o saniyede elindeydi ve bitiremedi. Kişisel görev o işi bitirmektir. Bağlılık'ta bıraktığı eşya da o işin parçasıdır (`iliski-sistemi.md` §8). Böylece beş görev aynı kalıptan çıkar ama beş ayrı şey anlatır.

### 1.1 Ebe — "Yine doğdun. Ben yine tuttum."

| | |
|---|---|
| Rol | Arşivci. TempoPedia onun kayıt defteri. Yoldaş değil. |
| Ses | Yavaş, kısa cümleler, hiç acele etmeyen bir şefkat. Şakası kuru ve nadir. |
| O saniyede | Bebeği tutuyordu. İki kalbin ilk vuruşunu duyan tek kişi. |
| Yarım kalan iş | Doğum kaydını yazacaktı; kalemi kâğıda değmişti. Kayıtta adın yok. |
| İstediği | Seni bir kez, tutmak zorunda kalmadan görmek. |
| İnsan / İblis'e bakışı | İkisine de aynı uzaklıkta: "Bebek ikisini de bilmez. Ben de unutmaya çalıştım." |

**Taşıdığı gerçek (riskli öneri):** saniyenin içinde **yalnız Ebe yaşlanır.** Her yeniden doğuşta seni o tutar ve her tutuş ona bir gün ekler. Saniyede donan herkes yirmi yıl önceki yaşındadır; Ebe ise `dayIndex` kadar yaşlanmıştır. Oyuncu bunu ancak geç fark eder: Ebe'nin saçındaki beyazlar gün geçtikçe artar (Hub'da üç görünüm: 1–10, 11–30, 31+ gün).
- Kazandırdığı: ölüm cezasız bir döngü olmaktan çıkar; birinin bedelini ödediği bir şey olur. Ama oyuncu cezalandırılmaz: sayı, oyun gücüne dokunmaz.
- Risk: bazı oyuncular bunu suçluluk baskısı olarak okuyabilir. Bu yüzden Ebe asla sitem etmez; "Ben seçtim" der. Üç görünüm sanat işi ister (Blender).

**Kişisel görev — "Adsız kayıt":** (1) TempoPedia'nın ilk sayfasının boş olduğunu fark etmek (oyuncu bir koşuda 10 sayfa açınca gümüş konuşma). (2) Heroine'in o gece sana verdiği adı bulmak: ebeveyn boss'larından birinin üçüncü fazındaki saniye anında söylenir (§4). (3) Adı kayda yazdırmak. Kayıt yazılınca Ebe bir sonraki ölümde seni tutmaz: ilk kez kendin doğarsın (yeniden doğuş sahnesi bir kez değişir) ve Ebe'nin yaşlanması durur.

**Kırgınlık:** Ebe kırılmaz. Bunun yerine **yorulur:** son 3 günde 6'dan çok ölüm olursa gündelik satırları kısalır, bir gümüş konuşma gelir ("Biraz yavaş öl. Ellerim titriyor."). Bağ düşmez, kapı kapanmaz. Tek istisna kural; Ebe'nin rolüne uygun olduğu için.

**Örnek satırlar:**
- Gündelik: "Kanın taze. Otur biraz." / "Bu sayfayı geçen sefer de açmıştın. Unutmuşsun." / "İki kalp, tek nefes. Hâlâ duyuyorum."
- Gümüş tetikleri: ilk ölüm, 10. ölüm, aynı boss'a üçüncü yenilgi, ilk TempoPedia "Dene", form seçimi, Ebe'nin ilk beyaz saçı.
- Altın: Tanıdık ("Yine doğdun."), Güven (ilk tutuşun anlatımı), Yakınlık (yaşlandığını itirafı), Bağlılık (adının yazılışı).

### 1.2 Silahtar — kapıyı tutan el

| | |
|---|---|
| Rol | Demirci (silah geliştirme, Uyandırma). Yoldaş değil. Kılıç Ustası rolü ayrı kalır (açık karar). |
| Ses | Gür, kısa, emir verir gibi; şefkatini işle gösterir, sözle değil. |
| O saniyede | Heroine'in arkasında doğum odasının kapısını tutuyordu, sarayın muhafızları kapıya yükleniyordu. |
| Yarım kalan iş | **Sağ eli hâlâ kapının pervazında, saniyede donmuş.** Kapıyı bırakmadı. Tek elle döver. |
| İstediği | Heroine'in kaçabildiğini kendi gözüyle bilmek. |
| İnsan / İblis'e bakışı | İnsan'a sadık ama krallığa değil: "Ben taca değil, o kadına yemin ettim." İblis'e öfkeli, ama Veşa'nın duraksamasını öğrenince çatlar. |

**Taşıdığı gerçek:** kapı hâlâ kapalı çünkü Silahtar tutuyor. Elini çekerse doğum odası saniyeden çözülür. Bu, Hub'ın donmuş merkezini Silahtar'ın bedeniyle bağlar.

**Kişisel görev — "Pervaz":** (1) Demircinin neden hep aynı yerde durduğunu sormak. (2) İblis rotasında Heroine'in Şövalyesi'ni yenmek: şövalye o gece kapının öbür tarafındaki muhafızdı (§4.3). Yenilince Silahtar'a bir gümüş haber gelir: Heroine kaçabilmişti. (3) Bağlılık sahnesinde Silahtar elini çekip çekmeme kararını sana sorar. **Çeker** dersen Hub'ın merkez ışığı bir kademe açılır, Silahtar iki elle dövmeye başlar (Demirci başarı desteği +%5, tek mekanik etki; ilişki savaş gücünü etkilemez kuralına uymak için **silah geliştirme** üzerinde, yoldaşta değil). **Bırakma** dersen o eli bir eşya olarak doğduğun odaya bırakır: demir eldiveni.
- Risk: Demirci bonusu "ilişki güç verir" gibi okunabilir. Önerim bonusu kaldırmak ve yalnız sahneyi bırakmak; yazdım ki karar senin olsun.

**Kırgınlık:** Demirci başarısızlığından sonra Uyandırma'yı aynı gün üç kez zorlamak ("Demiri dinlemiyorsun."); Heroine'i öldür kararı (yalnız Silahtar'da, ağır kırgınlık: barışma isteği o koşuda Heroine'in kılıcını getirmektir).

**Örnek satırlar:**
- Gündelik: "Ağır mı? Ağır olmalı." / "Tek elle de olur. Bak." / "Kapıya yaslanma. Hâlâ tutuyorum."
- Altın: Tanıdık, Güven (o gecenin anlatımı), Yakınlık ("Kaçabildi mi?"), Bağlılık (eli çekmek ya da bırakmak).

### 1.3 Nare — yoldaş, insan romantizm adayı

`hikaye-temeli.md` §4'teki kimlik korunur (hafif, alaycı, sıcak, durmadan konuşan; o saniyede saraydan yıldız haritasını çalıyordu).

| | |
|---|---|
| Yarım kalan iş | **Yıldız haritası.** Haritayı çaldı ama hiç açamadı: saniyede donmuştu. Harita, saniyenin dünyada nerede açıldığını gösteriyor. |
| İstediği | Kaybettiği yirmi yılı sormamak; ânı yaşamak. Ama haritayı açınca kendi evinin artık nerede olduğunu da görecek. |
| Kişisel görev — "Harita" | (1) Bir koşuda Nare çağrılı oda bitince bir harita parçası düşer (Ortak A–B). (2) Haritanın gösterdiği yer: Nare'nin doğduğu mahalle, artık İblis rotasının bir savaş odası. O odayı Nare çağrılıyken bitirmek. (3) Haritayı açmak: Nare'nin ailesinin yirmi yıl önce taşındığını öğrenir, ilk kez susar. Bağlılık. |
| Kırgınlık | Yirmi yılı alay konusu yapmak (diyalog seçimi); onu art arda üç odada çağırıp her seferinde düşürmek; Veşa'nın duraksamasını Nare'ye sormadan Veşa'ya söylemek (Nare bunu kendi kozu olarak taşır). |

**Örnek satırlar:**
- Gündelik: "Ben arkadayım. Her zaman arkadayım. Yani: önden git." / "O kılıç kimin? Senin mi? Kesin mi?" / "Saniye diyorlar. Benim için yirmi yıl bir göz kırpması. Kötü bir göz kırpması."
- Savaşta (kısa, tekrar eden): "Gördüm!" (işaretlediğin düşmana yüklenince), "Sırtın açık!" (arkandan gelen saldırıda), "Bu benimdi." (son vuruş onunsa).
- Altın: Tanıdık (çalarken yakalanma), Güven (ilk koruma anı), Yakınlık (dostluk / romantizm seçimi), Bağlılık (harita).

### 1.4 Veşa — yoldaş, şeytan romantizm adayı

`hikaye-temeli.md` §4 ve `iliski-sistemi.md` §10 korunur (ağır, az konuşan, kuru, suçluluk taşıyan; bebeği almak üzereydi ve duraksadı).

| | |
|---|---|
| Yarım kalan iş | **Kınına girmemiş hançer.** O gece hançeri çekmişti; ne vurdu ne geri soktu. |
| Kişisel görev — "Emir" | (1) Demon King'in o geceki emrinin kâğıdını aramak: İnsan rotasında Kralın Komutanı'nın düşürdüğü mühürlü kâğıt (§4.2). (2) Kâğıdı okumak: emir "bebeği getir" değil, **"bebeği koru"** idi. Veşa duraksadığında emre ihanet değil, emre uymuştu, ama bunu bilmiyordu. (3) Hançeri kınına sokmak. |
| Kırgınlık | Ona yalan söylemek (diyalog seçimi, görünür biçimde işaretli); Demon King'i öldür kararı (ağır); onu bitirici olarak çağırıp hiç sersemlemiş düşman bırakmamak üç oda üst üste ("Beni süs diye mi getirdin?"). |

**Taşıdığı gerçek (riskli):** Demon King'in o gece bebeği kaçırmak değil korumak istediği. Bu, İnsan rotasında oyuncunun "kötü" bildiği ebeveyni sarsar. Heroine yalan söylemedi ama tüm gerçeği de bilmiyordu.
- Risk: iki ebeveyn de "aslında iyiydi" olursa çatışma yumuşar. Bu yüzden Demon King'in koruması **seni silah olarak kullanmak için** korumaktı; emrin ikinci satırı bunu söyler ("...ve kalbini bana getir, yıldız onunla atar."). İkisi de seni bir şey için istedi; Heroine seni hiçbir şey olmaman için kaçırdı. Çatışma korunur.

**Örnek satırlar:**
- Gündelik: "..." (yalnız başını sallar, ilk günlerde gerçekten satır yok) / "Ayakta mısın. İyi." / "Gölge sıcak. Sen de dene."
- Savaşta: hiçbir şey söylemez. Yalnız bitirdiğinde tek bir hece: "Bitti."
- Altın: Tanıdık (form seçiminden sonra), Güven ("Neden önüme geçtin?"), Yakınlık (dostluk / romantizm), Bağlılık (hançer kınında).

### 1.5 Ozan — yoldaş, hafif destek

| | |
|---|---|
| Ses | Neşeli ama bir tık hüzünlü; cümlelerini ritimle kurar, bazen sözünü ezgiyle bitirir. |
| O saniyede | Saray avlusunda bir şarkının tam ortasındaydı; son dizeyi söylemek için nefes almıştı. |
| Yarım kalan iş | **Şarkının sonu.** Son dizeyi hatırlamıyor; ancak koşular ilerledikçe parça parça geri geliyor. |
| İstediği | Şarkıyı bitirmek. Ama bitince saniyeden çıkacağını sezer; korkar. |
| İnsan / İblis'e bakışı | İkisine de şarkı yazmıştı; hangisinin daha iyi dinleyici olduğunu tartışır. |
| Kişisel görev — "Son dize" | (1) Her boss yenilgisinden sonra şarkıdan bir dize geri gelir (toplam 5 dize). (2) Ozan son dizeyi bulmak için seninle aynı koşuda **son boss'a kadar** çağrılmalı (bir kez yeter). (3) Son dize, oyuncunun o güne dek gördüğü sona göre değişir: **şarkının sonu oyunun sonuyla yazılır** (dört son, dört son dize). |
| Kırgınlık | Şarkısını dinlemeden geçmek (Hub'da çalarken üç gün üst üste konuşmadan çıkmak); onu "yalnız Tempo için" çağırıp hiç kendi odasını vermemek yok (ilke gereği güç kırgınlık sebebi olmaz). Ozan zor kırılır; kırılınca şarkısı mola verir: Hub müziğinden onun ezgisi çıkar. |

**Örnek satırlar:**
- Gündelik: "Bir, iki... yok, sen hep üçüncüde giriyorsun." / "Bugün kimseye şarkı yazmadım. Yarın sana yazarım." / "Saniye mi? Bir notadan uzun değil."
- Savaşta: kısa ezgi sesleri; Tempo kademesi yükselince bir nota yukarı çıkar (ses katmanıyla, 2C altyapısı).
- Altın: Tanıdık (ilk şarkı), Güven, Yakınlık (korktuğunu itirafı), Bağlılık (son dize).

### 1.6 NPC'ler arası (gümüş, Güven'den sonra Hub'da görünür)
- **Ebe ↔ Silahtar:** ikisi de o odadaydı; Ebe Silahtar'ın elinin donduğunu gördü. Silahtar Ebe'nin yaşlandığını görür ve ilk kez "bırakmayı" düşünür.
- **Nare ↔ Veşa:** gerilim (`hikaye-temeli.md` §4). Nare Veşa'nın duraksamasının tek tanığı.
- **Ozan ↔ herkes:** şarkıda her NPC'den bir dize var; dize geri geldikçe o NPC'nin gümüşü açılır ("O dize benim hakkımdaymış.").
- **Silahtar ↔ Veşa:** kapının iki tarafı. Silahtar Veşa'nın o gece içeri giren olduğunu bilir. Emir gerçeği öğrenilince (1.4 adım 2) aralarında bir altın sahne açılır: tek altın sahne iki NPC'nin arasında, kahraman izler.

**Yeni mi?** Hayır: hepsi `iliski-sistemi.md` veri modeline ve diyalog kategorilerine oturur. Yeni olan yalnız Ebe'nin yaşlanma görünümü (sanat) ve Ozan'ın son dizesinin sona bağlanması (son verisi zaten var).

---

## 2. Yoldaş kuralları

`hikaye-temeli.md` §5 (roller, açılış eksenleri, çağırma) ve `iliski-sistemi.md` §5–§7 (koruma anı, yaralanma, yoldaş seviyesi, kırgınlık) geçerli. Burada eksik kalanlar.

### 2.1 Çağırma
- Savaş odasına giden kapıda "çağır" işareti. Kapı kartında yoldaşın küçük yüzü; yaralıysa sargılı ve sönük.
- Koşu başına 1 çağrı (yoldaş seviyesi 3'te 2). Mini boss ve boss odalarına da çağrılabilir.
- Çağrı odanın sonuna kadar sürer, sonraki odaya geçmez. **Öneri:** çağrıyı harcamadan önceki odaları hatırlayan küçük bir satır: Nare kapıda "Ben burada beklerim, biri çağırırsa..." der. Bu bir hatırlatma, mekanik değil.

### 2.2 Yaralanma
- Yoldaşın canı biterse düşer, ölmez, 2 gün yaralıdır (seviye 4'te 1 gün). Yaralı yoldaş Hub'da sargıyla oturur.
- **Öneri:** düşen yoldaş odadan çekilmez; yerde kalır ve oyuncu yanına gelip 1,5 sn durursa ayağa kalkar (canının %30'uyla). Bu süre içinde oyuncu savunmasızdır. Kaldırılan yoldaş o gün yaralı sayılmaz.
  - Neden: "Korumaya çalışırken ölmek" kullanıcının istediği bir senaryo. Kaldırma, korumanın en dolu hâli: oyuncu riski bilerek alır.
  - **Yeni mi?** Evet, küçük bir yeni etkileşim (yerdeki yoldaşa yaklaşıp tutmak). Risk: kalabalık odada oyuncu ölüm tuzağına çekilir; bu zaten §5.4 fedakâr ölümün ta kendisi.

### 2.3 İmza hamleleri (yoldaş seviyesi 5)
| Yoldaş | İmza hamlesi | Ne zaman |
|---|---|---|
| Nare | **"Ödünç":** son vurduğun düşmanın elindeki mermiyi ya da tuzağı çalar, bir sonraki saldırısında ona geri atar. | Düşman menzilli bir saldırıya hazırlanırken; 20 sn'de bir |
| Veşa | **"Duraksama":** bitirmek üzereyken bir an durur; o an içinde senin vuruşun gelirse ikiniz birlikte bitirirsiniz (çift bitirici, iki kat Tempo). | Sersemlemiş düşman + senin yakınında olman |
| Ozan | **"Son nota":** Tempo kademen düşmek üzereyken bir kez düşüşü 3 sn durdurur. | Koşu başına 1 |

- Veşa'nın imzası adını taşıyan bir mekanik; hikâyedeki duraksamayı savaşa çevirir. Oyuncu ona zaman tanımayı öğrenir.
- **Yeni mi?** Üçü de yeni davranış ama yoldaş sistemine zaten gelecek (3C). Yeni oyuncu mekaniği değiller: oyuncunun yeni tuşu ya da kuralı yok.

### 2.4 Boss'ların yoldaşa davranışı
Her boss için bir satır `§3` ve `§4`'te ("Yoldaşa"). Genel kural: boss yoldaşa ancak kimliği uygunsa yönelir; yoldaşa yönelen her saldırı açık bir işaret taşır (koruma anı fırsatı).

---

## 3. Mini boss ve elitler

### 3.1 Mini boss: Örs Parçası (Ortak A sonu; yer tutucu "Kırık Kalıp"ın yerini alır)

**Kim:** Kızıl Örs Mühürdarı'nın (yıldızın kalbi) çatlayıp düşmüş bir parçası. Bir kalp gibi atar, ama kendi ritmi yok: vurulan her darbeyi **döver ve geri verir.**

**Ana fikir (özgün, riskli): senin komboların onun saldırısıdır.**
- Örs, kendisine indirdiğin ardışık isabetleri sayar (en çok 6). Kombon bittiğinde ya da 1 sn vurmazsan **aynı sayıda çekiç darbesini, senin vurduğun ritimle** sana geri verir.
- Üç hızlı vuruş vurduysan üç hızlı darbe gelir; ağır bir tek vuruş vurduysan tek, ağır, yavaş bir darbe gelir.
- Geri gelen darbeler Parry'lenebilir ve senin ritminde geldikleri için **okunabilirler.** Hepsini Perfect Parry'lersen Örs sendeler ve bir sonraki kombonun ilk iki vuruşunu saymaz.
- Faz 2 (%50): Örs ısınır; geri verdiği darbe sayısı **+1** (en çok 7). Fazladan gelen darbe hep sonda, kızıl (Parry'lenemez): kaçmak gerekir.

**Ne öğretir:** oyunun özü olan "Tempo = iki kalbin aynı ritmi". Oyuncu açgözlü kombo yaparsa uzun bir zincir yer; ölçülü vurursa kısa, okunabilir bir zincir. Mini boss oyuncuya ritmini aynada gösterir.

**Yeni mi?** Yarı yeni. İsabet sayacı ve zamanlamaları kaydetmek yeni; darbelerin kendisi mevcut "Kombo / Kılıç zinciri" hamlesinin parametreli hâli. Yankı kombosundan farkı: Yankı en güçlü kombonu **hareketleriyle** oynatır (anı), Örs yalnız **sayını ve ritmini** döver (şimdi).

**Risk:** saldırgan oyuncuyu cezalandırıyor gibi gelebilir. Önlem: geri gelen zincir her zaman Parry'lenebilir (son kızıl hariç) ve tam Parry sendeleme ödülü verir. Okunmazsa ilk fikirlerden atılacak olan budur.

**Yoldaşa:** Örs yalnız kendisine vuranı sayar. Nare uzaktan vurursa onun isabetleri de sayılır ve geri verilen darbe Nare'ye gider: Nare'yi koruma anı burada doğal olarak çıkar.

**Gövde:** Kızıl Örs'ün örs biçimi + kalp atışı ışığı. Blender'da yeni model (3A).

### 3.2 Yeni elitler: iki öneri

11 elit profili var (her normal düşmanın elit sürümü). Kullanıcı isteği "yeni elitler". İki öneri; ikisi de mevcut sistemlerin üstüne kurulur.

**A) Mühürlü elit (önerim):** Mühürdarlar'ın armağanı oyuncuya veriliyor; **mühürlü elit, en son aldığın armağanın Mühürdarı'nın mührünü taşır** ve onun etkisini sana karşı kullanır.
| Son aldığın armağanın Mühürdarı | Elitin mührü |
|---|---|
| Çatlak Saat | Elitin hazırlıkları 0,2 sn kısalır (zaman ona akar) |
| Kızıl Örs | Elitin gard kırması ve sarsıntısı ×1,4 |
| Yankı Korosu | Elitin her üçüncü saldırısı 0,5 sn sonra bir yankıyla tekrar eder |
| Dipsiz Kuyu | Elit hazırlanırken seni hafifçe kendine çeker |
- Ne kazandırır: seçimin dünyaya geri döner; armağanın bedeli olur ama gücün elinden alınmaz.
- **Yeni mi?** Dört etkinin üçü mevcut elit mekaniklerinin ya da Mühürdar armağanlarının ters yönü. Yeni olan yalnız "son armağanı oku, elite tak" bağlantısı.
- Risk: dört etki dört ayrı şey öğretir. Önlem: mühür elitin üstünde Mühürdar'ın şekliyle (kum saati, örs, üç halka, iç içe daire) görünür; TempoPedia sayfası açılır.

**B) Nabız Eşi:** iki elit, tek can çubuğu. Biri saldırınca öbürü tam 0,5 sn sonra saldırır (bir kalp atışının iki vuruşu: "güm-güm"). Birini Perfect Parry'lersen ikisi de sendeler.
- Ne kazandırır: "iki kalp" temasını düşmana taşır; oyuncu ritmi duymayı öğrenir.
- **Yeni mi?** Ortak can ve eşli zamanlama yeni.
- Risk: alan hasarı ortak canı çok hızlı eritir.

Önerim: **A** şimdi, B ileride. A, Aşama 7'nin (Mühürdarlar) kodunu ve elit sistemini birbirine bağlıyor; B ayrı bir yapı istiyor.

---

## 4. Boss'lar

Düzen (`kosu-yapisi.md`): Ortak B sonu ilk büyük boss; Ortak C sonu Büyük Şeytan (form seçimi); Rota I sonu rota bossu; Rota II sonu ebeveyn bossu; öldür dalında öbür ebeveyn; son boss Reddedilen Yarı.

### 4.1 İlk büyük boss: Saniye Bekçisi (Ortak B sonu)

Kullanıcı ilkesi: ebeveyn değil, "daha zayıf ama güçlü".

**Kim:** yıldızın saat ibresi. Saniye durunca yıldız, saniye kapalı kalsın diye bir bekçi yarattı. Bekçi kahramanı "doğduğu yere" geri götürmek ister: "Daha doğmadın. Geri dön." Kahraman onun için hatalı bir an.

**Ana fikir: tamamen ritimli boss.**
- **Faz 1 — Metronom:** her saldırısı görünür bir vuruşa oturur. Arenanın ortasında ibre döner; ibre tik attığında Bekçi vurur. Saldırılar mevcut havuzdan (kombo, gecikmeli vuruş, yer vuruşu) ama zamanlamaları hep aynı ritimde. Oyuncu ritmi duyunca boss kolaylaşır. "Daha zayıf" kısmı bu: okunabilir.
- **Faz 2 — Çatlak saat (%60):** ritim aksar: bir vuruş atlanır, bir vuruş çift gelir. Gecikmeli vuruş artık ritmin "atlanan" yerine oturur. Oyuncu faz 1'de öğrendiği ritmi şimdi bozuk hâliyle okur.
- **Faz geçişi — Donan alan (özgün):** Bekçi mermi halkası atar, sonra **saniyeyi durdurur:** mermiler havada 1,2 sn donar, oyuncu hareket edebilir. Bekçi donmuş mermi alanını yarım tur döndürür ve zaman geri akar. Oyuncu donma sırasında tüm alanı görür ve boşluğu seçer. "Güçlü" kısmı bu: tek ama unutulmaz bir an.

**Yeni mi?**
- Ritme kilitli zamanlama: hamle havuzunun bekleme sürelerini sabit bir ritimden seçmek (küçük yeni kod).
- Donan alan: mermilerin hareketini kısa süre durdurmak (yeni ama tek davranış). Görsel dili Hub'ın donmuş anı ve 3B'deki "donan saniye" önerisiyle aynı.

**Yoldaşa:** Bekçi yoldaşları "saniyeye ait olmayan" görür ve hiç hedef almaz; ama donan alandaki mermiler yoldaşa da çarpar. Koruma anı: donma sırasında yoldaşın önüne geçmek.

**Risk:** ritimli boss müzikle uyumlu olmazsa (müzik 2C'de genel) ritim duyulmaz. Bekçinin kendi tik sesi şart (ses işi).

**Gövde:** 2A, yer tutucu olarak Büyük Şeytan'ın gövdesini verdi. Önerim kendi modeli: ince, uzun, kolu ibre olan bir saat bekçisi (3F, Blender).

### 4.2 İnsan rota bossu: Kralın Komutanı (Rota I sonu, İnsan rotası)

2A riski: gövdesi Demon King'in, "aynı boss iki kez" gibi gelebilir. Öneri bunu tasarımla çözer: **Komutan dövüşmez, komuta eder.**

**Kim:** o gece Veşa'ya emri veren komutan. Mühürlü emir kâğıdı onda (Veşa'nın görevi, §1.4).

**Ana fikir: emir zinciri.**
- Komutan arenanın gerisinde durur, kendisi yalnız kısa bir savunma kombosu yapar. Asıl saldırı **emirleridir:** yere bir işaret koyar ("Kuşat!", "Kes!", "Geri!") ve odadaki askerleri o emre göre hareket eder. Askerler mevcut düşmanlardır (çağırma hamlesi + düşman yapay zekâsının toplanma noktası).
- **Emri kır:** Komutan emir verirken (uyarı süresi) onu Parry'ler ya da gardını kırarsan emir iptal olur ve askerler 1,5 sn şaşırır.
- Faz 2 (%50): Komutan askerlerinin kalanını kendi muhafızına çeker ve yakın dövüşe iner: burada Demon King'in hamlelerinin **yarı hızlı, daha disiplinli** bir hâli. Bu faz kısa.
- Düşünce: Demon King "halkını koruyan hükümdar"; Komutan o halkı **kullanan** asker. Aynı gövdeden zıt bir anlam.

**Yoldaşa:** Komutan'ın emirlerinden biri "Yanındakini al!": askerler önce yoldaşa yüklenir. Koruma anı üretir, ama emir açıkça işaretlidir.

**Ölüm:** emir kâğıdını düşürür (Veşa'nın görevi adım 1).

**Yeni mi?** Emir işareti ve askerlerin bir noktaya yönelmesi yeni yapay zekâ davranışı (3D'nin "oyuncuyu kenara sıkıştırma" işiyle aynı altyapı olabilir; 3D'ye bağlı).

**Gövde:** yer tutucu Demon King gövdesi; önerim kendi modeli (daha ince, zırhlı, bayrak taşıyan).

### 4.3 İblis rota bossu: Heroine'in Şövalyesi (Rota I sonu, İblis rotası)

**Kim:** o gece doğum odasının kapısının **öbür tarafındaki** saray muhafızı; Silahtar'ın kardeş gibi yetiştiği eski silah arkadaşı. Taca sadık kaldı, Silahtar kadına. Yirmi yıl sonra hâlâ kapıyı arıyor.

**Ana fikir: çember.**
- Şövalye arenada bir çemberin (kapının izi) içinde durur ve **asla dışına çıkmaz.** Dışarıdan sana mesafeli saldırılar yapar (kalkan fırlatma, yer dalgası, mermi yelpazesi).
- Çemberin içi onun alanıdır: içeride hızlı ve ölümcüldür (Heroine'in zincirlerinin kısa hâli, gard ve karşılık). Onu yenmek için **içeri girmen** gerekir. Dışarıda kalan oyuncu sonsuz bir mesafe dövüşüne sıkışır.
- Faz 2 (%50): çember daralır; Şövalye "kapıyı" savunur gibi daha da az hareket eder ama gardı kırılınca çemberden bir adım dışarı tökezler: tek açık an.
- Düşünce: Heroine hızlı ve okuyan, kaçan bir kahraman; Şövalyesi kımıldamayan bir duvar. Aynı gövde, zıt bir beden dili.

**Yoldaşa:** yoldaşa ancak çembere girerse saldırır. Nare dışarıdan atış yapar ve dokunulmaz kalır; Veşa çembere girer ve risk alır. Bu, yoldaş seçimine anlam verir.

**Ölüm:** son sözü Silahtar'a dairdir ("Kapıyı hâlâ tutuyor mu?"). Silahtar'ın görevi adım 2.

**Yeni mi?** Çember sınırı (boss'un bir alana bağlı kalması) yeni ama küçük bir hareket kuralı. Diğer her şey mevcut hamleler.

### 4.4 Ebeveyn boss'ları: epik şemalar

Kullanıcı ilkesi: ebeveyn boss'ları daha epik. Yön (`hikaye-temeli.md` §8): üç faz, fazlar arasında arena değişimi, dövüşün ortasında saniyenin bir an durması ve o gecenin bir cümlesi.

**Ortak iskelet:**
| Faz | Arena | Ne |
|---|---|---|
| 1 | Kendi salonu (taht salonu / saray avlusu) | Mevcut kimliği (`boss-saldirilari.md`), tam güçte |
| 2 | **O gece** — doğum odasına giden yol | Ebeveyn o geceyi yeniden yaşar; dövüşün kuralı değişir |
| Saniye anı | Doğum odası, donmuş | Zaman durur, ebeveyn tek cümle söyler; Ebe'nin görevi için **adın** burada söylenir (yalnız ilk kez) |
| 3 | Doğum odası | Son biçim |

**Heroine (İblis rotası ebeveyni):**
- **Faz 1 — Saray avlusu:** mevcut kimlik (zincir, gard, gecikmeli vuruş, atılma).
- **Faz 2 — Kaçış koridoru:** arena uzun dar bir koridora döner. Heroine o gece kaçar gibi **geri çekilerek** dövüşür; kolunda ışıktan bir bohça (bebek) var. Gard kullanamaz, tek elle dövüşür: kısa kesikler, tekmeler, koridoru kapatan yer dalgaları. **Senin vuruşların bohçaya değmez:** bohçaya gelecek vuruş sekip boşa gider. Oyuncu o gecenin peşindeki muhafızların yerine geçer. Ağır an: kahraman kendi bebekliğinin peşindedir.
- **Saniye anı:** "Seni kimsenin silahı olma diye kaçırdım." + adın.
- **Faz 3 — Doğum odası (özgün, riskli):** Heroine bohçayı yere bırakır ve **senin silahını alır.** Elindeki silah oyuncunun o an kuşandığı silah türüne döner ve senin hamle setinle dövüşür (kılıç, büyük kılıç, ikili kılıç, mızrak...). Olmak istemediği şeye, silaha, dönüşür.
  - Yeni mi? Kahraman hamle klipleri (Hero_*) Heroine gövdesine uyarsa yalnız eşleme işi; uymazsa beş silah için klip üretimi (ağır). Önce iskelet uyumu denenmeli (3F'nin ilk adımı).
  - Risk: oyuncunun kendi hamleleri düşmanda hızlı gelirse haksız hissettirir; Heroine'in faz 3 hızı oyuncununkinin ×0,85'i.
- **Yoldaşa:** Heroine kahramanın yanındakini önce dener (`iliski-sistemi.md` §5.7). Faz 2'de yoldaşa hiç saldırmaz: o gece de kimseye saldırmadı, kaçtı.

**Demon King (İnsan rotası ebeveyni):**
- **Faz 1 — Taht salonu:** mevcut kimlik (gard, kombo, kızıl yer vuruşu, çağırma).
- **Faz 2 — Saniyede donmuş halk (özgün, riskli):** arena, doğum odasına giden saray yolu olur; yolda o gece donmuş **şeytan halkı** heykel gibi duruyor. Demon King halkına asla vurmaz: saldırıları donmuş halkın etrafından dolanır, alan saldırıları onların bulunduğu yerde boşluk bırakır.
  - Oyuncu donmuş halkın arkasına saklanabilir; Demon King orada vuramaz. **Ama her saklanış sayılır:** faz 2'yi halkın arkasına hiç saklanmadan geçersen saniye anındaki cümle değişir ("Onlara dokunmadın." / "Onları kalkan yaptın."). Ödül ya da ceza yok; yalnız söz ve ebeveyn kararı sonrası bir gümüş.
  - Risk: ahlaki seçim "doğru oynama" baskısı gibi gelebilir. Önlem: güç farkı yok; yalnız söz.
- **Saniye anı:** "Halkım için. Senin için bile." + adın (İnsan rotasında adı Demon King söyler: o gece emrin ikinci satırında adın yazılıydı).
- **Faz 3 — Kırık boynuz:** Demon King kendi boynuzunu kırar (Kırık Boynuz formunun yankısı). Gard ve çağırma biter; her saldırısı kızıl ama yavaş, devasa. Saf güç, uzun açıklıklar.
- **Yoldaşa:** Demon King yoldaşa saldırmaz, **ona emir verir:** Veşa çağrılıysa faz 3'te bir kez durur ve 2 sn saldırmaz (eski efendisinin sesi). Veşa'nın kırgınlık nedeni "Demon King'i öldür" kararı burada anlam kazanır.

**Öbür ebeveyn (öldür dalı):** süreyi şişirmemek için **faz 1 atlanır.** Öbür ebeveyn doğrudan faz 2'den başlar: eşinin öldüğünü bilir. Saniye anındaki cümle değişir.

**Süre:** üç fazlı ebeveyn tek fazlıdan ~1–1,5 dk uzun. Öldür dalı + faz 1'siz öbür ebeveyn ile usta koşu üst sınırı ~+2 dk. 3E'de oda sayısıyla dengelenir (`kosu-yapisi.md` zaten hedefi aştığını söylüyor).

**Yeni mi?** Arena değişimi faz geçişinde oda yeniden kurma (yeni, 3F); saniye anı (Bekçi'nin donmasıyla aynı altyapı); faz 2'lerin kuralları (bohça sekmesi, donmuş halk boşluğu) ebeveyne özel küçük kurallar; Heroine faz 3 klip eşlemesi.

---

## 5. Yeni mekanik bütçesi (özet)

| Parça | Yeni oyuncu kuralı mı? | Yeni kod/üretim |
|---|---|---|
| NPC kadrosu, görevler, kırgınlık | Hayır | Diyalog verisi (3C) |
| Ebe'nin yaşlanması | Hayır | Üç Hub görünümü (sanat) |
| Yoldaşı yerden kaldırma | **Evet, küçük** | Etkileşim (3C) |
| Yoldaş imza hamleleri | Hayır (yoldaş davranışı) | 3C |
| Örs Parçası: kombonu geri verir | **Evet** | İsabet sayacı + parametreli zincir (3A) |
| Mühürlü elit | Hayır (mevcut etkiler) | Son armağan → elit mührü bağlantısı |
| Saniye Bekçisi: ritim + donan alan | **Evet, bir an** | Ritim zamanlayıcı, mermi dondurma (3F) |
| Komutan: emir zinciri | Hayır (Parry zaten var) | Askerlerin emir noktasına yönelmesi (3D/3F) |
| Şövalye: çember | Hayır | Boss'un alana bağlanması (3F) |
| Ebeveynler: arena değişimi, saniye anı, faz kuralları | Biri: Heroine faz 3 | Arena geçişi, saniye anı, klip eşleme (3F) |

Oyuncunun öğrenmesi gereken gerçekten yeni kural: **dört** (yoldaşı kaldırma, Örs'ün geri vermesi, Bekçi'nin donan alanı, Heroine'in senin silahınla dövüşmesi). Geri kalanı mevcut kuralların yeni yüzü.

## 6. En riskli beş fikir (tutmazsa ilk atılacaklar)
1. **Örs Parçası** saldırganlığı cezalandırıyor gibi gelebilir.
2. **Heroine faz 3** klip uyumu ağır üretim isteyebilir; uymazsa tek silah türüyle sınırlanır.
3. **Demon King faz 2'deki saklanma sayacı** "doğru oynama" baskısı gibi gelebilir.
4. **Ebe'nin yaşlanması** suçluluk baskısı yaratabilir.
5. **Demon King'in emri "koru"** iki ebeveyni de yumuşatma riski taşıyor; emrin ikinci satırı (kalbini getir) bunu dengelemeli.

## 7. Açık kararlar (kullanıcıya)
1. NPC kadrosu (§1): beş NPC, yarım kalan işler ve görevler uygun mu? Özellikle Ebe'nin yaşlanması ve Silahtar'ın donmuş eli.
2. Silahtar Demirci mi olsun; Kılıç Ustası ayrı bir NPC mi kalsın?
3. Silahtar'ın elini çekince gelen Demirci bonusu kalsın mı, yalnız sahne mi?
4. Yoldaşı yerden kaldırma (§2.2) eklensin mi?
5. Örs Parçası (§3.1) mini boss fikri tutuyor mu?
6. Yeni elit: A (Mühürlü), B (Nabız Eşi) ya da ikisi?
7. Saniye Bekçisi (§4.1) ritimli boss + donan alan uygun mu?
8. Rota boss'ları (§4.2, §4.3): Komutan "dövüşmez, komuta eder", Şövalye "çemberden çıkmaz" uygun mu? Kendi modelleri olsun mu (önerim evet)?
9. Ebeveynler (§4.4): Heroine faz 3 senin silahınla; Demon King faz 2 donmuş halk ve saklanma sayacı; öldür dalında öbür ebeveynin faz 1'siz gelmesi uygun mu?
10. Demon King'in o geceki emrinin "bebeği koru... ve kalbini getir" olması (§1.4) uygun mu?
