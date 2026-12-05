# Yazı masası 2: kadro, yoldaşlar ve boss'lar

Durum: **yazı masası Dalga 2 (2026-12-04), kullanıcı kararları işlendi (2026-12-05).** Kod yok. On açık karar cevaplandı (§7.1). Heroine faz 3 kullanıcının tarifine göre yeniden yazıldı; ikinci turun beş kararı da cevaplandı (§7.2, 2026-12-05). Yazı masası 2'de açık karar kalmadı. Kullanıcı kararı olarak işaretlenmeyen her şey asistanın önerisidir. Sayılar ilk öneridir ve oynanarak ayarlanır.

Dayandığı kararlar: `hikaye-temeli.md` (çekirdek, beş NPC, iki romantizm adayı, üç yoldaş, diyalogların üç kategorisi, boss düzeni), `iliski-sistemi.md` (bağ, kademeler, koruma anı, yoldaş seviyesi, kırgınlık), `kosu-yapisi.md` (oda düzeni, yer tutucu boss'lar), `boss-saldirilari.md` (boss hamle havuzu), Aşama 7 (Mühürdarlar).

Yeni mekanik bütçesi: kullanıcı fazla yeni mekanikten çekiniyor ("en sonunda elimizde patlamasın"). Bu yüzden her tasarımın yanında **"Yeni mi?"** satırı var: mevcut sistemle yapılabilenler ayrı, gerçekten yeni olanlar ayrı yazıldı. Gerçekten yeni olan parça sayısı belgenin sonunda toplanır.

---

## 1. NPC kadrosu

**Kullanıcı kararı (2026-12-05):** kadro, yarım kalan işler ve görevler uygun; Ebe'nin yaşlanması ve Silahtar'ın donmuş eli kalır. Silahtar Demirci olur, Kılıç Ustası ayrı NPC'dir. Böylece kadro **altı NPC** olur (üçü yoldaş, üçü Hub'da: Ebe, Silahtar, Kılıç Ustası). Kılıç Ustası'nın kimliği yeni öneridir (§1.7).

Altı NPC'nin hepsi doğumun olduğu saniyede donmuştu (§2 `hikaye-temeli.md`). Her biri için: kim, ses, o saniyede, istediği, İnsan ve İblis'e bakışı, Hub'da açtığı, taşıdığı gerçek, kişisel görev (üç adım), kırgınlık nedenleri, örnek satırlar ve altın sahne başlıkları.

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

**Kişisel görev — "Adsız kayıt":** (1) TempoPedia'nın ilk sayfasının boş olduğunu fark etmek (oyuncu bir koşuda 10 sayfa açınca gümüş konuşma). (2) Heroine'in o gece sana verdiği adı bulmak: ebeveyn boss'larından birinin üçüncü fazındaki saniye anında söylenir (§4). Ad **Edge** (kullanıcı kararı 2026-12-05; `HikayeAdlari.Kahraman`). İlk söylenişte `HikayeOlaylari.AdSoylendi` ateşlenir (`Dalga3Kopru`). (3) Adı kayda yazdırmak. Kayıt yazılınca Ebe bir sonraki ölümde seni tutmaz: ilk kez kendin doğarsın (yeniden doğuş sahnesi bir kez değişir) ve Ebe'nin yaşlanması durur.

**Kırgınlık:** Ebe kırılmaz. Bunun yerine **yorulur:** son 3 günde 6'dan çok ölüm olursa gündelik satırları kısalır, bir gümüş konuşma gelir ("Biraz yavaş öl. Ellerim titriyor."). Bağ düşmez, kapı kapanmaz. Tek istisna kural; Ebe'nin rolüne uygun olduğu için.

**Örnek satırlar:**
- Gündelik: "Kanın taze. Otur biraz." / "Bu sayfayı geçen sefer de açmıştın. Unutmuşsun." / "İki kalp, tek nefes. Hâlâ duyuyorum."
- Gümüş tetikleri: ilk ölüm, 10. ölüm, aynı boss'a üçüncü yenilgi, ilk TempoPedia "Dene", form seçimi, Ebe'nin ilk beyaz saçı.
- Altın: Tanıdık ("Yine doğdun."), Güven (ilk tutuşun anlatımı), Yakınlık (yaşlandığını itirafı), Bağlılık (adının yazılışı).

### 1.2 Silahtar — kapıyı tutan el

| | |
|---|---|
| Rol | Demirci (silah geliştirme, Uyandırma). Yoldaş değil. Kılıç Ustası ayrı NPC (kullanıcı kararı 2026-12-05, §1.7). |
| Ses | Gür, kısa, emir verir gibi; şefkatini işle gösterir, sözle değil. |
| O saniyede | Heroine'in arkasında doğum odasının kapısını tutuyordu, sarayın muhafızları kapıya yükleniyordu. |
| Yarım kalan iş | **Sağ eli hâlâ kapının pervazında, saniyede donmuş.** Kapıyı bırakmadı. Tek elle döver. |
| İstediği | Heroine'in kaçabildiğini kendi gözüyle bilmek. |
| İnsan / İblis'e bakışı | İnsan'a sadık ama krallığa değil: "Ben taca değil, o kadına yemin ettim." İblis'e öfkeli, ama Lilith'in duraksamasını öğrenince çatlar. |

**Taşıdığı gerçek:** kapı hâlâ kapalı çünkü Silahtar tutuyor. Elini çekerse doğum odası saniyeden çözülür. Bu, Hub'ın donmuş merkezini Silahtar'ın bedeniyle bağlar.

**Kişisel görev — "Pervaz":** (1) Demircinin neden hep aynı yerde durduğunu sormak. (2) İblis rotasında Heroine'in Şövalyesi'ni yenmek: şövalye o gece kapının öbür tarafındaki muhafızdı (§4.3). Yenilince Silahtar'a bir gümüş haber gelir: Heroine kaçabilmişti. (3) Bağlılık sahnesinde Silahtar elini çekip çekmeme kararını sana sorar. **Çeker** dersen Hub'ın merkez ışığı bir kademe açılır, Silahtar iki elle dövmeye başlar (Demirci başarı desteği +%5, tek mekanik etki; ilişki savaş gücünü etkilemez kuralına uymak için **silah geliştirme** üzerinde, yoldaşta değil). **Bırakma** dersen o eli bir eşya olarak doğduğun odaya bırakır: demir eldiveni.
- **Kullanıcı kararı (2026-12-05): Demirci bonusu kalır.** Bonus silah geliştirmede durur, yoldaşta değil. Risk hâlâ geçerli: "ilişki güç verir" gibi okunabilir; bu yüzden bonus küçük (+%5) ve tek kalır.

**Kırgınlık:** Demirci başarısızlığından sonra Uyandırma'yı aynı gün üç kez zorlamak ("Demiri dinlemiyorsun."); Heroine'i öldür kararı (yalnız Silahtar'da, ağır kırgınlık: barışma isteği o koşuda Annenin Kılıcı'nı getirmektir, §4.4).

**Örnek satırlar:**
- Gündelik: "Ağır mı? Ağır olmalı." / "Tek elle de olur. Bak." / "Kapıya yaslanma. Hâlâ tutuyorum."
- Altın: Tanıdık, Güven (o gecenin anlatımı), Yakınlık ("Kaçabildi mi?"), Bağlılık (eli çekmek ya da bırakmak).

### 1.3 Elyra — yoldaş, insan romantizm adayı

`hikaye-temeli.md` §4'teki kimlik korunur (hafif, alaycı, sıcak, durmadan konuşan; o saniyede saraydan yıldız haritasını çalıyordu).

| | |
|---|---|
| Yarım kalan iş | **Yıldız haritası.** Haritayı çaldı ama hiç açamadı: saniyede donmuştu. Harita, saniyenin dünyada nerede açıldığını gösteriyor. |
| İstediği | Kaybettiği yirmi yılı sormamak; ânı yaşamak. Ama haritayı açınca kendi evinin artık nerede olduğunu da görecek. |
| Kişisel görev — "Harita" | (1) Bir koşuda Elyra çağrılı oda bitince bir harita parçası düşer (Ortak A–B). (2) Haritanın gösterdiği yer: Elyra'nın doğduğu mahalle, artık İblis rotasının bir savaş odası. O odayı Elyra çağrılıyken bitirmek. (3) Haritayı açmak: Elyra'nın ailesinin yirmi yıl önce taşındığını öğrenir, ilk kez susar. Bağlılık. |
| Kırgınlık | Yirmi yılı alay konusu yapmak (diyalog seçimi); onu art arda üç odada çağırıp her seferinde düşürmek; Lilith'in duraksamasını Elyra'ya sormadan Lilith'e söylemek (Elyra bunu kendi kozu olarak taşır). |

**Örnek satırlar:**
- Gündelik: "Ben arkadayım. Her zaman arkadayım. Yani: önden git." / "O kılıç kimin? Senin mi? Kesin mi?" / "Saniye diyorlar. Benim için yirmi yıl bir göz kırpması. Kötü bir göz kırpması."
- Savaşta (kısa, tekrar eden): "Gördüm!" (işaretlediğin düşmana yüklenince), "Sırtın açık!" (arkandan gelen saldırıda), "Bu benimdi." (son vuruş onunsa).
- Altın: Tanıdık (çalarken yakalanma), Güven (ilk koruma anı), Yakınlık (dostluk / romantizm seçimi), Bağlılık (harita).

### 1.4 Lilith — yoldaş, şeytan romantizm adayı

`hikaye-temeli.md` §4 ve `iliski-sistemi.md` §10 korunur (ağır, az konuşan, kuru, suçluluk taşıyan; bebeği almak üzereydi ve duraksadı).

| | |
|---|---|
| Yarım kalan iş | **Kınına girmemiş hançer.** O gece hançeri çekmişti; ne vurdu ne geri soktu. |
| Kişisel görev — "Emir" | (1) Demon King'in o geceki emrinin kâğıdını aramak: İnsan rotasında Kralın Komutanı'nın düşürdüğü mühürlü kâğıt (§4.2). (2) Kâğıdı okumak: emir "bebeği getir" değil, **"bebeği koru"** idi. Lilith duraksadığında emre ihanet değil, emre uymuştu, ama bunu bilmiyordu. (3) Hançeri kınına sokmak. |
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
- **Elyra ↔ Lilith:** gerilim (`hikaye-temeli.md` §4). Elyra Lilith'in duraksamasının tek tanığı.
- **Ozan ↔ herkes:** şarkıda her NPC'den bir dize var; dize geri geldikçe o NPC'nin gümüşü açılır ("O dize benim hakkımdaymış.").
- **Silahtar ↔ Lilith:** kapının iki tarafı. Silahtar Lilith'in o gece içeri giren olduğunu bilir. Emir gerçeği öğrenilince (1.4 adım 2) aralarında bir altın sahne açılır: tek altın sahne iki NPC'nin arasında, kahraman izler.

### 1.7 Kılıç Ustası: Ayaz, sekiz formu bilen

Kullanıcı kararları (2026-12-05): Kılıç Ustası ayrı NPC; aşağıdaki kimlik ve "Ayaz" adı uygun.

| | |
|---|---|
| Rol | Eğitim ve İmza (`game-design-bible-v1.0.md` Hub rolleri). Hub'daki Eğitim Alanı'nda durur; imza hamlelerini öğretir. Yoldaş değil. |
| Ses | Sayarak konuşur. Kısa, kesin, hiç övmez; bir kez överse Hub susar. |
| O saniyede | Sarayın talim avlusunda, gece yarısı. Heroine'le her gece buluştukları saatte onu bekliyordu, ama Heroine o gece doğuruyordu. Ayaz bir formun ortasında donmuş. |
| Yarım kalan iş | **Dokuz Ay.** Heroine'le gebelik boyunca birlikte bir form dizisi kurdular: her ay bir form. Sekizini birlikte buldular. Dokuzuncuyu Heroine "bebek gelince" getirecekti. Ayaz hâlâ dokuzuncuyu bekliyor. |
| İstediği | Dizinin sonunu görmek. Heroine'in nasıl bittiğini öğrenmek. |
| İnsan / İblis'e bakışı | "Kılıç taraf bilmez. Tutan bilir." |

**Taşıdığı gerçek:** Heroine'in faz 3 saldırı zinciri (§4.4) bu dizidir. Ayaz'ın Eğitim Alanı'nda sana yavaşça gösterdiği formlar, annenin seninle dövüşürken kullandığı formların ta kendisi. Eğitimi yapan oyuncu faz 3'te formları tanır. Dokuzuncu form saldırı değil: Heroine'in kılıcı yere saplayıp açıklık verdiği andır. Ayaz bunu hiç bilmedi.

**Kişisel görev — "Dokuzuncu":** (1) Eğitim Alanı'nda ilk formları öğrenmek. Ayaz formları sana yavaşça saldırarak gösterir; her formu bir kez Parry'leyince ya da kaçınca bir sonraki açılır (eğitim ilerlemesi, güç değil). (2) Heroine'in faz 3'ünü bir kez görmek: İblis rotasında ya da öldür dalında öbür ebeveyn olarak. (3) Ayaz'a dokuzuncuyu anlatmak. Bağlılık sahnesinde Ayaz kılıcını ilk kez yere bırakır: "Dokuzuncu form saldırı değilmiş." Sahnedir, mekanik ödül yok.

**Kırgınlık:** Heroine'i açıklıkta öldürmek, yani dokuzuncu ayın cümlesini kesmek (§4.4 "Pencere"): "Sözünü kestin. Formu kestin." Barışma isteği: Eğitim Alanı'nda sekiz formu art arda, hiç vurulmadan geçmek.

**Örnek satırlar:**
- Gündelik: "Bir. Yine bir. Sayamıyorsan duyamazsın." / "Ayağın geç, kılıcın erken. İkisi aynı yerde buluşmalı." / "Sekiz form biliyorum. Dokuzuncuyu o getirecekti."
- Altın: Tanıdık (ilk form), Güven (Dokuz Ay'ın hikâyesi), Yakınlık (sekizinci formu, Heroine'in son bulduğunu göstermesi), Bağlılık (dokuzuncu).

**Yeni mi?** Eğitim Alanı Hub yapısı bible'da var; kodda yoksa 3C/Hub işi olur. Formları öğreten yavaş saldırılar, Heroine faz 3 zincirinin düşük hızlı hâlidir: aynı veri, iki yerde.

**Yeni mi?** (§1 geneli) Hayır: hepsi `iliski-sistemi.md` veri modeline ve diyalog kategorilerine oturur. Yeni olan yalnız Ebe'nin yaşlanma görünümü (sanat), Ozan'ın son dizesinin sona bağlanması (son verisi zaten var) ve Kılıç Ustası'nın eğitim formları.

---

## 2. Yoldaş kuralları

`hikaye-temeli.md` §5 (roller, açılış eksenleri, çağırma) ve `iliski-sistemi.md` §5–§7 (koruma anı, yaralanma, yoldaş seviyesi, kırgınlık) geçerli. Burada eksik kalanlar.

### 2.1 Çağırma
- Savaş odasına giden kapıda "çağır" işareti. Kapı kartında yoldaşın küçük yüzü; yaralıysa sargılı ve sönük.
- Koşu başına 1 çağrı (yoldaş seviyesi 3'te 2). Mini boss ve boss odalarına da çağrılabilir.
- Çağrı odanın sonuna kadar sürer, sonraki odaya geçmez. **Öneri:** çağrıyı harcamadan önceki odaları hatırlayan küçük bir satır: Elyra kapıda "Ben burada beklerim, biri çağırırsa..." der. Bu bir hatırlatma, mekanik değil.

### 2.2 Yaralanma
- Yoldaşın canı biterse düşer, ölmez, 2 gün yaralıdır (seviye 4'te 1 gün). Yaralı yoldaş Hub'da sargıyla oturur.
- **Kullanıcı kararı (2026-12-05): yerden kaldırma eklenmez** ("havası kaçacak"). Düşen yoldaş odadan çekilir. Aşağıdaki öneri kayıt için duruyor.
- ~~**Öneri:**~~ (reddedildi) düşen yoldaş odadan çekilmez; yerde kalır ve oyuncu yanına gelip 1,5 sn durursa ayağa kalkar (canının %30'uyla). Bu süre içinde oyuncu savunmasızdır. Kaldırılan yoldaş o gün yaralı sayılmaz.
  - Neden: "Korumaya çalışırken ölmek" kullanıcının istediği bir senaryo. Kaldırma, korumanın en dolu hâli: oyuncu riski bilerek alır.
  - **Yeni mi?** Evet, küçük bir yeni etkileşim (yerdeki yoldaşa yaklaşıp tutmak). Risk: kalabalık odada oyuncu ölüm tuzağına çekilir; bu zaten §5.4 fedakâr ölümün ta kendisi.

### 2.3 İmza hamleleri (yoldaş seviyesi 5)
| Yoldaş | İmza hamlesi | Ne zaman |
|---|---|---|
| Elyra | **"Ödünç":** son vurduğun düşmanın elindeki mermiyi ya da tuzağı çalar, bir sonraki saldırısında ona geri atar. | Düşman menzilli bir saldırıya hazırlanırken; 20 sn'de bir |
| Lilith | **"Duraksama":** bitirmek üzereyken bir an durur; o an içinde senin vuruşun gelirse ikiniz birlikte bitirirsiniz (çift bitirici, iki kat Tempo). | Sersemlemiş düşman + senin yakınında olman |
| Ozan | **"Son nota":** Tempo kademen düşmek üzereyken bir kez düşüşü 3 sn durdurur. | Koşu başına 1 |

- Lilith'in imzası adını taşıyan bir mekanik; hikâyedeki duraksamayı savaşa çevirir. Oyuncu ona zaman tanımayı öğrenir.
- **Yeni mi?** Üçü de yeni davranış ama yoldaş sistemine zaten gelecek (3C). Yeni oyuncu mekaniği değiller: oyuncunun yeni tuşu ya da kuralı yok.

### 2.4 Boss'ların yoldaşa davranışı
Her boss için bir satır `§3` ve `§4`'te ("Yoldaşa"). Genel kural: boss yoldaşa ancak kimliği uygunsa yönelir; yoldaşa yönelen her saldırı açık bir işaret taşır (koruma anı fırsatı).

---

## 3. Mini boss ve elitler

### 3.1 Mini boss: Örs Parçası (Ortak A sonu; yer tutucu "Kırık Kalıp"ın yerini alır)

**Kullanıcı kararı (2026-12-05): tutuyor, üretilecek (3A).**

**Kim:** Kızıl Örs Mühürdarı'nın (yıldızın kalbi) çatlayıp düşmüş bir parçası. Bir kalp gibi atar, ama kendi ritmi yok: vurulan her darbeyi **döver ve geri verir.**

**Ana fikir (özgün, riskli): senin komboların onun saldırısıdır.**
- Örs, kendisine indirdiğin ardışık isabetleri sayar (en çok 6). Kombon bittiğinde ya da 1 sn vurmazsan **aynı sayıda çekiç darbesini, senin vurduğun ritimle** sana geri verir.
- Üç hızlı vuruş vurduysan üç hızlı darbe gelir; ağır bir tek vuruş vurduysan tek, ağır, yavaş bir darbe gelir.
- Geri gelen darbeler Parry'lenebilir ve senin ritminde geldikleri için **okunabilirler.** Hepsini Perfect Parry'lersen Örs sendeler ve bir sonraki kombonun ilk iki vuruşunu saymaz.
- Faz 2 (%50): Örs ısınır; geri verdiği darbe sayısı **+1** (en çok 7). Fazladan gelen darbe hep sonda, kızıl (Parry'lenemez): kaçmak gerekir.

**Ne öğretir:** oyunun özü olan "Tempo = iki kalbin aynı ritmi". Oyuncu açgözlü kombo yaparsa uzun bir zincir yer; ölçülü vurursa kısa, okunabilir bir zincir. Mini boss oyuncuya ritmini aynada gösterir.

**Yeni mi?** Yarı yeni. İsabet sayacı ve zamanlamaları kaydetmek yeni; darbelerin kendisi mevcut "Kombo / Kılıç zinciri" hamlesinin parametreli hâli. Yankı kombosundan farkı: Yankı en güçlü kombonu **hareketleriyle** oynatır (anı), Örs yalnız **sayını ve ritmini** döver (şimdi).

**Risk:** saldırgan oyuncuyu cezalandırıyor gibi gelebilir. Önlem: geri gelen zincir her zaman Parry'lenebilir (son kızıl hariç) ve tam Parry sendeleme ödülü verir. Okunmazsa ilk fikirlerden atılacak olan budur.

**Yoldaşa:** Örs yalnız kendisine vuranı sayar. Elyra uzaktan vurursa onun isabetleri de sayılır ve geri verilen darbe Elyra'ya gider: Elyra'yı koruma anı burada doğal olarak çıkar.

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

**Kullanıcı kararı (2026-12-05): A (Mühürlü elit).** B şimdilik yapılmaz. A, Aşama 7'nin (Mühürdarlar) kodunu ve elit sistemini birbirine bağlıyor.

---

## 4. Boss'lar

**Kullanıcı kararları (2026-12-05):** Saniye Bekçisi uygun. Komutan "dövüşmez, komuta eder", Şövalye "çemberden çıkmaz" uygun; üç yeni boss'un da kendi modeli olur. Ebeveynlerde: Heroine faz 3 yeniden yazıldı, Demon King faz 2 uygun, öldür dalında öbür ebeveyn faz 1'siz gelir; ikisi de "çok daha epik" olacak (§4.4).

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

**Kim:** o gece Lilith'e emri veren komutan. Mühürlü emir kâğıdı onda (Lilith'in görevi, §1.4).

**Ana fikir: emir zinciri.**
- Komutan arenanın gerisinde durur, kendisi yalnız kısa bir savunma kombosu yapar. Asıl saldırı **emirleridir:** yere bir işaret koyar ("Kuşat!", "Kes!", "Geri!") ve odadaki askerleri o emre göre hareket eder. Askerler mevcut düşmanlardır (çağırma hamlesi + düşman yapay zekâsının toplanma noktası).
- **Emri kır:** Komutan emir verirken (uyarı süresi) onu Parry'ler ya da gardını kırarsan emir iptal olur ve askerler 1,5 sn şaşırır.
- Faz 2 (%50): Komutan askerlerinin kalanını kendi muhafızına çeker ve yakın dövüşe iner: burada Demon King'in hamlelerinin **yarı hızlı, daha disiplinli** bir hâli. Bu faz kısa.
- Düşünce: Demon King "halkını koruyan hükümdar"; Komutan o halkı **kullanan** asker. Aynı gövdeden zıt bir anlam.

**Yoldaşa:** Komutan'ın emirlerinden biri "Yanındakini al!": askerler önce yoldaşa yüklenir. Koruma anı üretir, ama emir açıkça işaretlidir.

**Ölüm:** emir kâğıdını düşürür (Lilith'in görevi adım 1).

**Yeni mi?** Emir işareti ve askerlerin bir noktaya yönelmesi yeni yapay zekâ davranışı (3D'nin "oyuncuyu kenara sıkıştırma" işiyle aynı altyapı olabilir; 3D'ye bağlı).

**Gövde:** yer tutucu Demon King gövdesi; önerim kendi modeli (daha ince, zırhlı, bayrak taşıyan).

### 4.3 İblis rota bossu: Heroine'in Şövalyesi (Rota I sonu, İblis rotası)

**Kim:** o gece doğum odasının kapısının **öbür tarafındaki** saray muhafızı; Silahtar'ın kardeş gibi yetiştiği eski silah arkadaşı. Taca sadık kaldı, Silahtar kadına. Yirmi yıl sonra hâlâ kapıyı arıyor.

**Ana fikir: çember.**
- Şövalye arenada bir çemberin (kapının izi) içinde durur ve **asla dışına çıkmaz.** Dışarıdan sana mesafeli saldırılar yapar (kalkan fırlatma, yer dalgası, mermi yelpazesi).
- Çemberin içi onun alanıdır: içeride hızlı ve ölümcüldür (Heroine'in zincirlerinin kısa hâli, gard ve karşılık). Onu yenmek için **içeri girmen** gerekir. Dışarıda kalan oyuncu sonsuz bir mesafe dövüşüne sıkışır.
- Faz 2 (%50): çember daralır; Şövalye "kapıyı" savunur gibi daha da az hareket eder ama gardı kırılınca çemberden bir adım dışarı tökezler: tek açık an.
- Düşünce: Heroine hızlı ve okuyan, kaçan bir kahraman; Şövalyesi kımıldamayan bir duvar. Aynı gövde, zıt bir beden dili.

**Yoldaşa:** yoldaşa ancak çembere girerse saldırır. Elyra dışarıdan atış yapar ve dokunulmaz kalır; Lilith çembere girer ve risk alır. Bu, yoldaş seçimine anlam verir.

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
- ~~Faz 3: senin silahınla~~ **reddedildi** (kullanıcı 2026-12-05: "neden benim silahımla gelsin ki?").
- **Faz 3 — Dokuz Ay (kullanıcının tarifi; ayrıntılar, çapalar, ay tekrarı ve cümle taslakları kullanıcı onaylı 2026-12-05):** Heroine bohçayı beşiğin yanına bırakır ve **kendi kılıcını, Annenin Kılıcı'nı** çeker. Dövüşün sonunda bu kılıç bize kalır.
  - **Kullanıcının istediği:** aşırı hızlı, gösterişli; bir alandan bir alana gidip duran saldırılar. Uyarıdan çok kısa süre sonra üstüne atlayıp atlayıp duran, farklı farklı hızlı saldırılar; adrenalin. Her saldırıda bebeği hakkında, gitgide daha duygusal bir şey söyler. Oyuncu her saldırıyı Parry'leyince, kaçınca ya da çarpışmayı kazanınca sonunda hızlı ve alansal saldırıları tükenir ve **büyük bir açıklık** verir. Açıklıkta öldürürsen bir şey olur, öldürmezsen başka bir şey.
  - **Yapı (öneri):** zincir, Heroine'le Kılıç Ustası Ayaz'ın gebelik boyunca kurduğu form dizisidir (§1.7): her ay bir form. **Sekiz form saldırıdır; dokuzuncu ay açıklıktır.**
  - **Çapalar:** donmuş doğum odasında beş çapa var: Silahtar'ın tuttuğu kapı, pencere, beşik, yatak, Ebe'nin donmuş elleri. Heroine her formdan sonra bir çapaya sıçrar, bir an durur, uyarı verir ve oradan sana atılır. "Bir alandan bir alana gidip durma" budur. Hangi çapa, cümlesinin anısına göre seçilir.
  - **Uyarı:** kılıcında kısa bir parıltı ve cümlesinin ilk kelimeleri. Vuruş, adil uyarı alt sınırından (`CombatRules.FairWindup`) hemen sonra gelir. Formlar arası bekleme her formda kısalır (1,4 sn'den 0,6 sn'ye).

  | Ay | Form (hızlı saldırı) | Cümle (taslak, gitgide kırılır) |
  |---|---|---|
  | 1 | Uzak çapadan tek atılma kesiği | "İlk ay seni bilmiyordum. Yalnız yoruluyordum." |
  | 2 | Havadan dikey iniş, küçük yer halkası | "İkinci ay sabahları kılıcımı tutamadım." |
  | 3 | İçinden geçip dönen ikili kesik | "Üçüncü ay kimseye söylemedim. Ona bile." |
  | 4 | Üçlü hızlı zincir | "Dördüncü ay kıpırdadın. Savaş masasında güldüm." |
  | 5 | Gecikmeli vuruş: durur, sonra vurur | "Beşinci ay sana ad aradım... hepsi silah adıydı." |
  | 6 | Arenanın yarısını süpüren geniş yay (alan) | "Altıncı ay zırhım kapanmadı. Ben de çıkardım." |
  | 7 | Vuruş + 0,3 sn sonra yankısı, iki ayrı çapadan | "Yedinci ay öğrendim: ikisi de seni istiyordu." |
  | 8 | Çapaya dönmeden art arda dört atlayış (0,45 sn arayla) | "Sekizinci ay... kaçacak yer aradım. Senin için. Senin için!" |
  | 9 | **Açıklık:** kılıcı yere saplar, bohçaya bakarak diz çöker | "Dokuzuncu ay geldin. Ve ben seni bir kez bile..." |

  - **Başarı:** bir form, oyuncuyu vuramadan biterse sayılır (Parry, Kusursuz Parry, kaçış ya da kazanılan çarpışma). Vurulursan o ay **tekrarlanır:** Heroine cümleyi baştan, daha kırık söyler ("Dördüncü ay... dördüncü ay kıpırdadın."). Sınır yok; sınırı oyuncunun canı koyar.
  - **Can:** faz 3'te formlar sırasında Heroine'in canı düşmez; can çubuğunun yerinde dokuz çentik ilerler. Bütün kalan can açıklıktadır.
  - **Pencere (açıklık), 3,5 sn:** bkz. aşağıdaki "Pencere" kuralı. Bu sürede canı yalnız **ağır darbeyle** düşer (yarıktaki ağır darbe eşiği, `RiftRules.heavyPressure01`). Kazara bir hafif vuruşla öldürülemez; öldürmek bilinçli bir karar olur.
  - **Açıklıkta öldürürsen:** dokuzuncu cümle kelimenin ortasında kesilir. Heroine bohçaya doğru düşer. Annenin Kılıcı yere düşer, sen alırsın. Öldür dalı **kendiliğinden** seçilir, ayrıca menü gelmez. Öbür ebeveyn (faz 1'siz) gelir ve ilk cümlesi bunu bilir: "Sözünü bile bitirtmedin."
  - **Açıklık geçerse:** Heroine cümlesini bitirir ("...bir kez bile tutamadım. Al. Artık senin."), kılıcı yerden çeker, kabzası sana dönük ayaklarının dibine bırakır. Sonra mevcut ikinci seçim (bırak / öldür) gelir. Bırak dersen kılıç hediyedir; öldür dersen, sessiz bir son.
  - **Annenin Kılıcı:** kılıç türü, mevcut kahraman kılıç hamleleriyle oynanır. Gücü iki yolda da aynıdır (ahlaki seçim güç vermez). Fark görünüm ve sayfadadır: "Verilen" sürümünün kabzasına bohçanın ışık şeridi sarılıdır; "Alınan" sürümünde şerit yoktur. Silahın kendi özellikleri 3F/silah tasarımında açık.
  - **Kamera:** çapalar ekranın dışında kalırsa uyarı görünmez (elit tutunma ekran görüntüsünde aynı sorunu yaşadık). Faz 3'te kamera tüm odayı alacak kadar açılır ya da oda bu boyutta kurulur.
  - **Yeni mi?** Çapalar arası sıçrama, 3D'nin `EnemyFieldPoints` noktalarıyla kurulabilir. Form zinciri, hamle havuzundan sıralı bir kuyruk. Yankı, Mühürlü elitin Yankı mühürüyle aynı. Yeni olan tek boss kuralı: formlar boyunca can kilidi ve sondaki Pencere.
  - **Risk:** (1) Pencere seçimi menüsüz yapar; kombo akışındaki oyuncu kazara öldür dalına düşebilir (önlem: yalnız ağır darbe, net cümle). (2) Tekrarlarla zincir uzayabilir; temiz geçiş ~30 sn. (3) Çok hızlı atılmalar kamerada okunmazsa haksız gelir.
- **Yoldaşa:** Faz 1'de Heroine kahramanın yanındakini önce dener (`iliski-sistemi.md` §5.7). Faz 2'de yoldaşa hiç saldırmaz: o gece de kimseye saldırmadı, kaçtı. Faz 3'te bütün formlar sana; bebeğiyle konuşuyor. Pencere'de yoldaş saldırmaz, karar senin. Lilith hançerini indirir.

**Demon King (İnsan rotası ebeveyni):**
- **Faz 1 — Taht salonu:** mevcut kimlik (gard, kombo, kızıl yer vuruşu, çağırma).
- **Faz 2 — Saniyede donmuş halk (özgün, riskli):** arena, doğum odasına giden saray yolu olur; yolda o gece donmuş **şeytan halkı** heykel gibi duruyor. Demon King halkına asla vurmaz: saldırıları donmuş halkın etrafından dolanır, alan saldırıları onların bulunduğu yerde boşluk bırakır.
  - Oyuncu donmuş halkın arkasına saklanabilir; Demon King orada vuramaz. **Ama her saklanış sayılır:** faz 2'yi halkın arkasına hiç saklanmadan geçersen saniye anındaki cümle değişir ("Onlara dokunmadın." / "Onları kalkan yaptın."). Ödül ya da ceza yok; yalnız söz ve ebeveyn kararı sonrası bir gümüş.
  - Risk: ahlaki seçim "doğru oynama" baskısı gibi gelebilir. Önlem: güç farkı yok; yalnız söz.
- **Saniye anı:** "Halkım için. Senin için bile." + adın (İnsan rotasında adı Demon King söyler: o gece emrin ikinci satırında adın yazılıydı).
- Faz 2: **kullanıcı onaylı (2026-12-05).**
- **Faz 3 — Beş Yük (kullanıcı onaylı 2026-12-05, dövüş içinde açılan yarıkla birlikte):** Heroine'in tam tersi. O hızlı ve çok; Demon King az ve devasa. Kendi boynuzunu kırar (Kırık Boynuz formunun yankısı); gard ve çağırma biter. Taşıdığı beş yükü tek tek **yere atar.** Her yük tek, devasa bir vuruştur, adını söyler ve vurduğu yerde **doğum odasının zemini yarığa açılır** (Paket 5 yarığı, bu kez dövüşün içinde açılır). Oda her yükte küçülür.

  | Yük | Vuruş | Cümle (taslak) |
  |---|---|---|
  | 1 | Kızıl yer vuruşu, önündeki şeridi yarar (kaç) | "Taht. Senden önce oturduğum." |
  | 2 | Ağır kılıç baskısı: çarpışma. Kazanırsan geri itilir; kaybedersen sen geri itilirsin | "Halk. Bana emanet edilen." |
  | 3 | Odanın yarısını kesen kızıl yay (kaç) | "Emir. O gece verdiğim." |
  | 4 | İki elle çarpışma, daha uzun | "Boynuz. Kendi kırdığım." |
  | 5 | Havaya kalkıp merkeze iniş, ortayı yarar (kaç) | "Sen. Taşıyamadığım tek şey." |

  - Elinde atacak yük kalmayınca son kalan zemin parçasında, yarığın kıyısında diz çöker: **Pencere** (aşağıda).
  - **Açıklıkta öldürürsen:** ağır darbe onu kıyıdan iter; Demon King son zemin parçasıyla birlikte yarığa düşer. Boss'ların yarığa düşmediği kuralının tek, sahnelenmiş istisnası budur. Cümlesi kesilir; öldür dalı kendiliğinden seçilir.
  - **Açıklık geçerse:** kıyıdan kendisi geri çekilir, kırık boynuzunu sana uzatır: "Yükü bırakmayı bilmiyordum. Sen bil." Sonra mevcut ikinci seçim gelir.
  - **Düşen silah:** **kullanıcı kararı (2026-12-05): düşürür.** Çalışma adı "Babanın Boynuzu", Annenin Kılıcı'nın eşi; Kırık Boynuz formuna yakınlığı nedeniyle ad ve silah türü 3F'de silah tasarımıyla kesinleşir. Annenin Kılıcı gibi iki sürümü var (verilen / alınan), gücü aynı.
  - **Yeni mi?** Yarık mevcut (Paket 5, elit tutunma); yeni olan yarığın dövüş sırasında vuruşun düştüğü yerde açılması. Çarpışma mevcut.
  - **Risk:** küçülen oda ile devasa vuruşlar haksız hissettirebilir. Önlem: yalnız vuruşun düştüğü şerit yarılır, kızıl çizgiyle önceden gösterilir, en küçük zemin oyuncunun rahat kaçacağı kadar kalır. Öbür ebeveyn dövüşü ayrı arenada, sağlam zeminde başlar.
- **Yoldaşa:** Demon King yoldaşa saldırmaz, **ona emir verir:** Lilith çağrılıysa faz 3'te bir kez durur ve 2 sn saldırmaz (eski efendisinin sesi). Lilith'in kırgınlık nedeni "Demon King'i öldür" kararı burada anlam kazanır.

**Pencere (iki ebeveynin ortak kuralı; kullanıcı onaylı 2026-12-05, menüsüz):** Faz 3, oyuncu zinciri hasarsız geçince bir açıklıkla biter: 3,5 sn. Bu sürede ebeveynin canı yalnız ağır darbeyle düşer ve kalan can iki-üç ağır darbelik ayarlanır.
- Açıklıkta öldürmek: cümle kesilir, ebeveynin eşyası "alınır", öldür dalı menüsüz seçilir.
- Açıklık geçerse: cümle tamamlanır, eşya "verilir", ardından mevcut bırak / öldür seçimi gelir.
- Neden: kullanıcının "o sürede öldürürsek farklı, öldüremezsek farklı" isteği. Karar bir menüde değil, kılıcı indirip indirmemekte verilir.
- Öbür ebeveynin (öldür dalı) Pencere'si dalı değiştirmez; yalnız son cümleyi, Ozan'ın son dizesini ve eşyanın sürümünü değiştirir. Dört son ve son metinleri aynı kalır.

**Öbür ebeveyn (öldür dalı):** **kullanıcı onaylı (2026-12-05).** Süreyi şişirmemek için **faz 1 atlanır.** Öbür ebeveyn doğrudan faz 2'den başlar: eşinin öldüğünü bilir. Saniye anındaki cümle değişir.

**Süre:** üç fazlı ebeveyn tek fazlıdan ~1–1,5 dk uzun. Öldür dalı + faz 1'siz öbür ebeveyn ile usta koşu üst sınırı ~+2 dk. 3E'de oda sayısıyla dengelenir (`kosu-yapisi.md` zaten hedefi aştığını söylüyor).

**Yeni mi?** Arena değişimi faz geçişinde oda yeniden kurma (yeni, 3F); saniye anı (Bekçi'nin donmasıyla aynı altyapı); faz 2'lerin kuralları (bohça sekmesi, donmuş halk boşluğu) ebeveyne özel küçük kurallar; faz 3'lerin can kilidi ve Pencere (iki ebeveyn için tek kural); Demon King faz 3'te dövüş içinde açılan yarık. Heroine faz 3 artık kendi gövdesine Heroine hamleleri ister (kahraman kliplerini eşleme işi kalktı); sekiz form için yeni klipler 3F'de Blender hattıyla üretilir.

---

## 5. Yeni mekanik bütçesi (özet)

| Parça | Yeni oyuncu kuralı mı? | Yeni kod/üretim |
|---|---|---|
| NPC kadrosu, görevler, kırgınlık | Hayır | Diyalog verisi (3C) |
| Ebe'nin yaşlanması | Hayır | Üç Hub görünümü (sanat) |
| ~~Yoldaşı yerden kaldırma~~ | reddedildi (2026-12-05) | — |
| Kılıç Ustası eğitim formları | Hayır (Parry/kaçış) | Eğitim Alanı, Heroine formlarının yavaş hâli (3C) |
| Yoldaş imza hamleleri | Hayır (yoldaş davranışı) | 3C |
| Örs Parçası: kombonu geri verir | **Evet** | İsabet sayacı + parametreli zincir (3A) |
| Mühürlü elit | Hayır (mevcut etkiler) | Son armağan → elit mührü bağlantısı |
| Saniye Bekçisi: ritim + donan alan | **Evet, bir an** | Ritim zamanlayıcı, mermi dondurma (3F) |
| Komutan: emir zinciri | Hayır (Parry zaten var) | Askerlerin emir noktasına yönelmesi (3D/3F) |
| Şövalye: çember | Hayır | Boss'un alana bağlanması (3F) |
| Ebeveynler: arena değişimi, saniye anı, faz kuralları | Biri: Pencere (iki ebeveyn) | Arena geçişi, saniye anı, Heroine'in sekiz form klibi, dövüş içinde açılan yarık (3F) |

Oyuncunun öğrenmesi gereken gerçekten yeni kural: **üç** (Örs'ün geri vermesi, Bekçi'nin donan alanı, ebeveynlerin Pencere'si). Yerden kaldırma reddedildi; "senin silahınla" fikri yerine Pencere geldi. Geri kalanı mevcut kuralların yeni yüzü.

## 6. En riskli fikirler (tutmazsa ilk atılacaklar)
Kullanıcı Örs'ü, saklanma sayacını, Ebe'nin yaşlanmasını ve "koru" emrini onayladı (2026-12-05); riskleri kayıtta kalır. "Senin silahınla" fikri reddedildi.
1. **Örs Parçası** saldırganlığı cezalandırıyor gibi gelebilir (onaylı; oynanınca bakılır).
2. **Pencere** öldür / bırak seçimini menüsüz yapar; kazara öldürme riski (onaylı; önlem yalnız ağır darbe).
3. **Demon King faz 3'te küçülen zemin** haksız hissettirebilir (onaylı; oynanınca bakılır).
4. **Demon King faz 2'deki saklanma sayacı** "doğru oynama" baskısı gibi gelebilir (onaylı).
5. **Ebe'nin yaşlanması** suçluluk baskısı yaratabilir (onaylı).
6. **Demon King'in emri "koru"** iki ebeveyni de yumuşatma riski taşıyor; emrin ikinci satırı (kalbini getir) bunu dengeler (onaylı).

## 7. Kararlar

### 7.1 Cevaplanan kararlar (kullanıcı, 2026-12-05)
| # | Soru | Karar |
|---|---|---|
| 1 | NPC kadrosu, Ebe'nin yaşlanması, Silahtar'ın eli | Uygun. Kılıç Ustası ayrı olunca **altı NPC**. |
| 2 | Silahtar Demirci mi, Kılıç Ustası ayrı mı? | Silahtar Demirci; **Kılıç Ustası ayrı NPC.** |
| 3 | Demirci bonusu | **Kalsın.** |
| 4 | Yoldaşı yerden kaldırma | **Eklenmesin** ("havası kaçacak"). |
| 5 | Örs Parçası | **Evet.** |
| 6 | Yeni elit | **A (Mühürlü).** |
| 7 | Saniye Bekçisi | **Evet.** |
| 8 | Komutan, Şövalye, kendi modelleri | **Hepsine evet.** |
| 9 | Ebeveynler | Heroine faz 3 senin silahınla **hayır:** Annenin Kılıcı'yla gelsin, en sonunda onu biz alalım. Faz 3 çok hızlı, alandan alana, her saldırıda gitgide duygusallaşan sözler, hepsi savuşturulunca büyük açıklık; açıklıkta öldürmek ile öldürememek farklı sonuç. Aynı epiklik Demon King'de de olsun. Demon King faz 2 **uygun.** Öbür ebeveynin faz 1'siz gelmesi **uygun.** |
| 10 | Emrin "bebeği koru... ve kalbini getir" olması | **Evet.** |

### 7.2 İkinci tur kararları (kullanıcı, 2026-12-05)
| # | Soru | Karar |
|---|---|---|
| 1 | Heroine faz 3 "Dokuz Ay": sekiz form + açıklık, çapalar, ay tekrarı, cümle taslakları | **Uygun.** |
| 2 | Pencere: açıklıkta öldürmek öldür dalını menüsüz mü seçsin? | **Menüsüz.** |
| 3 | Demon King faz 3 "Beş Yük" ve dövüş içinde açılan yarık | **Uygun.** |
| 4 | Kılıç Ustası Ayaz, Heroine'in hocası; ad | **Uygun.** |
| 5 | Demon King silah düşürsün mü? | **Düşürsün.** Çalışma adı "Babanın Boynuzu"; ad ve tür 3F'de kesinleşir. |

Kalan riskler §6'da; oynanınca ilk bakılacaklar Pencere'de kazara öldürme ve Beş Yük'te küçülen zemin.
