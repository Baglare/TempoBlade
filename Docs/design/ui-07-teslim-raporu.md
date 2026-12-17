# UI-07 · Bütünleşik Kabul ve Son Cila

17 Aralık 2026 · `feature/combat-v3` · taban `19953957` · main'e birleştirilmedi

**Sonuç.** Denetimde bulunan arayüz kusurları düzeltildi. Windows test build'i alındı, kısa smoke geçti. Developer Mode'dan normal oyuna dönüş build'de çalışıyor. Build'de iki kusur ölçüldü: 21:9 ana menüde Edge'in başı kesikti (sonradan düzeltildi, ekranda görülmedi), kare süresi 60 FPS'i kararlı tutmuyor (bölüm 6). Nihai kabul sana ait.

Madde madde durum: [kabul matrisi](ui-nihai-kabul-matrisi.md).

## 1. Bulunan ve düzeltilen kusurlar

| Kusur | Nedeni | Düzeltme | Kanıt |
|---|---|---|---|
| **Envanter'de Edge düz mor siluetti** | Önizleme sahnesi dünyadan 20.000 birim aşağıda kuruluyor. Edge'in yeni malzemesi dünya sisini uyguluyor ve sis orada tam doyuyordu. | Sis yalnız önizleme kamerası çizerken kapatılıyor, hemen geri veriliyor. | [03](ui-07-galeri/03-envanter-edge-once-sonra.jpg) |
| **Developer Mode'daki beyaz dikdörtgen** | Doğduğu karede temizlenen kukla sahnede kalıyor, varsayılan beyaz görseliyle çiziliyordu. | Kukla doğrudan kaldırılıyor. | Denetim: kalan kukla 0 |
| Hikâye başlıkları 21:9 ve 5:4'te yüze biniyordu | Sanat ortadan büyüyor, başlık sabit sahnede kalıyordu. | Geniş oranda sanat üstten hizalanıyor, dar oranda başlık ekranın üstüne çıkıyor. | [01](ui-07-galeri/01-hikaye-once-sonra.jpg), [02](ui-07-galeri/02-hikaye-oranlar.jpg) |
| Altı Mühür kartları 5:4'te ekrandan taşıyordu | Sabit genişlik | Kart grubu genişliğe sığıyor. | [06](ui-07-galeri/06-alti-muhur-oranlar.jpg) |
| Perk Ağacı'nda yan adlar kesiliyor, sürüm damgası ipucuna biniyordu | Boyut değişince yeniden sığdırma yoktu. Damga, zamanı durduran her pencerede açılıyordu. | Yeniden sığdırma eklendi. Damga yalnız ana menüde ve duraklatmada. | [06](ui-07-galeri/06-alti-muhur-oranlar.jpg) |
| Dükkân'da satıcı 5:4'te tezgâhtan kopuyordu | Satıcı üste, tezgâh alta bağlıydı. | Sergi alanının boyu sınırlandı. | [05](ui-07-galeri/05-dukkan-demirci.jpg) |
| "Kuşan" düğmesi 21:9'da kesikti | Sağ sütun taşıyordu. | Silah grafiği gerektiği kadar kısalıyor. | [03](ui-07-galeri/03-envanter-edge-once-sonra.jpg) |
| Demirci ve Envanter satırlarının sonu kesiliyordu | Dar sütun | Yazı en çok 11 birime kadar küçülüyor. | [04](ui-07-galeri/04-envanter-oranlar.jpg), [05](ui-07-galeri/05-dukkan-demirci.jpg) |
| Kapı yazıları HUD'a binebiliyordu | Yalnız kapının yerine bakılıyordu. | Yazı HUD alanlarından kaçıyor. | [08](ui-07-galeri/08-kapi-yazilari.jpg) |
| Azaltılmış harekette kalp, Tempo, Demirci, mühür ve Ayaz şeridi oynamayı sürdürüyordu | Ayar okunmuyordu. | Beş yer de ayara bağlandı. | Hareket denetimi (Ayaz şeridi yalnız derlendi) |
| Developer Mode açıkken bazı kısayollar oyuna geçebiliyordu | Arayüz tuşları girdi kilidine bakmıyordu. | Kilide bağlandı. | Girdi denetimi |

Boss adının arkasına okunurluk gölgesi eklendi. 16:9 yerleşimi iki yer dışında korunuyor: Perk Ağacı mührü alttaki yazıya yer açmak için biraz küçüldü, duraklatma dışındaki pencerelerde sürüm damgası kalktı.

Hiçbir yerden kullanılmayan iki arayüz betiği silindi: `FloatingTitle`, `ResponsiveSplitLayout`. Yeni sanat üretilmedi; mekanik, ekonomi, hikâye ve kayıt şeması değişmedi.

## 2. Gerçek oyun akışında denenenler

- **Hikâye.** UI-05'te yalnız önizlemeyle görülen iki sona gerçek kararlarla ulaşıldı: İnsan + Öldür → "Kimsenin çocuğu", İblis + Bırak → "Varis". Koşu bir kez bitti, Esc sonu geçmedi, Hub temiz açıldı ([10](ui-07-galeri/10-gercek-sonlar.jpg)). Odalara atlandı ve düşmanlar test hasarıyla düşürüldü; baştan sona elle oynanmadı.
- **Ayaz.** Eğitimde 37 metre hareket edildi. Üst şerit karakterleri en uzun 0,12 sn örttü, konuşma balonu şeride hiç binmedi ([09](ui-07-galeri/09-ayaz.jpg)).
- **Kapılar.** 8 karede 24 yazı ölçüldü, HUD ile çakışma yok.
- **HUD.** Savaşta ve iki boss'ta dört oranda çakışma yok ([07](ui-07-galeri/07-hud-boss-oranlar.jpg)).
- **Girdi.** Pencere açıkken saldırı ve yürüme oyuna geçmedi, ikinci pencere açılmadı, Esc katmanları sırayla kapattı, klavye odağı doğru ilerledi.
- **Kayıt.** Gerçek kaydın parmak izi iki koşuda da değişmedi. Yayın derlemesinde Developer Mode türleri yok.

## 3. Performans

**Koşullar:** Unity editöründe Play, 1920×1080, kalite Yüksek, dikey eşitleme kapalı, i7-13700H, RTX 4060 Laptop, 32 GB, D3D11. Savaşta 3 hareketsiz düşman, koşul başına 500 kare.

| Savaş | Kare P50 / P95 (ms) | GPU P50 / P95 (ms) | Arayüz çizim hazırlığı P50 / P95 (ms) |
|---|---|---|---|
| Arayüz açık | 21,33 / 25,13 | 4,80 / 5,50 | 0,167 / 0,246 |
| Arayüz kapalı | 21,57 / 26,98 | 4,77 / 5,96 | 0,117 / 0,180 |

| Ekran (250 kare) | Kare P50 / P95 (ms) | Arayüz çizim hazırlığı P50 / P95 (ms) |
|---|---|---|
| Hub, pencere yok | 29,3 / 38,9 | 0,07 / 0,09 |
| Dükkân | 27,6 / 33,3 | 0,21 / 0,33 |
| Demirci | 28,5 / 35,8 | 0,33 / 0,53 |
| Envanter | 34,5 / 40,3 | 0,12 / 0,19 |
| Perk Ağacı | 28,9 / 36,0 | 1,01 / 1,44 |

- Savaşta arayüzün kare süresine etkisi ölçüm gürültüsünden ayırt edilemedi. Arayüz kaynaklı bir darboğaz görünmüyor.
- En pahalı ekran Perk Ağacı. Envanter'in kare süresi en yüksek; içinde ikinci bir 3B kamera çalışıyor.
- **S22 (en az 60 FPS) editör sayılarıyla değerlendirilemez;** editörün kendi yükünü de içerir. Build ölçümü bölüm 7'dedir.
- Ölçüm ilk koşudan; sonraki yerleşim düzeltmelerinden sonra tekrarlanmadı.

## 4. Doğrulama

| Kontrol | Sonuç |
|---|---|
| Derleme (oyun ve editör) | 0 hata, son kod |
| Yayın tanımlarıyla derleme | 0 hata, son kod |
| Arayüz kural testleri | 142/142, son kod |
| 1. Unity koşusu (441 sn) | 378 denetimin 359'u geçti, çalışma hatası 0 |
| 2. koşu, hedefli düzeltme (156 sn) | 105 denetimin 99'u geçti, çalışma hatası 0 |

- **Süre:** toplam yaklaşık 10 dakika. 5 dakikalık hedef aşıldı, üst sınıra gelindiği için Unity yeniden açılmadı.
- **İkinci koşuda kalan 6 denetim:** 4'ü ana menünün görüntüsünün alınamaması, 2'si ekran dışındaki Hub etiketinin kusur sayılması. İkisi de test betiğinin sorunu. Betik düzeltildi ama yeniden koşulmadı.
- İki koşu da dönüş adımı tamamlanmadan süre sınırında kapatıldı.
- Koşular ayrı Windows masaüstünde ve izole kopyada yapıldı; her birinden önce kopya eşitlendi.

## 5. Önceden duran fare düzeltmesi

Çalışma alanında, UI-07'den önce yapılmış ve commit edilmemiş bir Developer Mode fare düzeltmesi vardı (fiziksel tıklamanın bir kez işlenmesi ve fare tanısı). Korundu ve ayrı commit edildi.

## 6. Açık kalanlar

1. **21:9 ana menüde Edge'in başı üstten kesiliyor** ([12](ui-07-galeri/12-build-oranlar.jpg)). Build'de ilk kez görüldü. Build'den sonra düzeltildi: sanat üstten hizalanıyor, fazlalık alttan kırpılıyor. Düzeltme yalnız derlendi; bölüm 7'deki build'de yok, ekranda görülmedi.
2. **60 FPS kararlı değil.** Build'de savaş odasında P50 11,93 ms, P95 26,99 ms. Ayrıntı bölüm 7'de.
3. **Editörde** normal oyuna dönüşün Play'i kendiliğinden yeniden açması hâlâ doğrulanmadı. Build'de doğrulandı.
4. **Gamepad:** yön tuşu odağı taşıyor, B geri kapatmıyor. Tam destek UI-K14 kararıyla ertelenmiş durumda.
5. **21:9 Demirci'de** Silah Kimliği kutusu sol sütunda kaydırılarak görülüyor.
6. Perk Ağacı'nın sağ panelinde "10 Beceri Puanı" ikinci satıra bölünüyor, "Puanı" sözcüğü satır başına düşüyor. Küçük kusur, bırakıldı.

## 7. Windows test build'i

**Dosya:** `D:\TempoBladeStudio\build\ui07_test\TempoBlade_AstralTest.exe` · kod `b22e8edc` · 1,7 GB

Tek build alındı, hata yok. Unity açılışıyla birlikte 361 sn sürdü; bunun 269 sn'si build. Önceki build'lerden uzundu. Bu bir test build'idir: F12 paneli içindedir, yayın build'i alınmadı. Kaydı `Belgeler\TempoBlade_AstralTest` klasöründedir, asıl kaydına dokunmaz.

| Denetim | Sonuç |
|---|---|
| Kısa smoke (22 sn): menü, Hub, savaş odası, kayıt yalıtımı | Geçti, hata 0 |
| F12 paneli açılır, beş kategori tıklamayla seçilir | Geçti, 5/5 |
| Bir tık bir kez işlenir (Duraklat / Sürdür) | Geçti, 4/4 |
| Normal oyuna dönüş: düğmeye basılır, oyun kapanır ve kendiliğinden yeni süreçte açılır | Geçti ([13](ui-07-galeri/13-build-f12-donus.jpg)) |
| Yeni süreç: test bayrağı yok, yalıtım kapalı, kayıt aynı, Hub normal kayıtla açılır | Geçti |
| Perk Ağacı'nın alt yazısı ve 21:9 sol paneli, 21:9 form seçimi | Kareler incelendi, düzgün ([12](ui-07-galeri/12-build-oranlar.jpg)) |
| Gerçek kayıt dosyaların (`Belgeler\TempoBlade`) | Önce ve sonra aynı |

**Sınırlar**
- Tıklamalar sanal fare aygıtıyla yapıldı. Build'de elindeki fiziksel fare denenmedi.
- Oyun ayrı bir masaüstünde çalıştı, ekranına ve odağına dokunmadı.
- **Kare süresi:** 1920×1080, Yüksek, dikey eşitleme kapalı, RTX 4060 Laptop, D3D12, 6 düşman, 8 sn, 556 kare: P50 11,93, P95 26,99, P99 42,62 ms. Kısa tek örnektir; ayrı masaüstü ve oda açılışı süreyi uzatmış olabilir. Donan Saniye'nin ölçüm sırasında oyunu bir süre durdurup durdurmadığı denetlenmedi.
- Smoke raporundaki `fps=10000` geçersizdir: o an Donan Saniye oyunu durdurmuştu.

**2. Unity koşusunda kalan 6 denetim, build'de:**

| Denetim | Sonuç |
|---|---|
| Ana menü görüntüsü · 16:9, 16:10, 5:4 | Alındı, düzgün |
| Ana menü görüntüsü · 21:9 | Alındı, **kusurlu**: Edge'in başı kesik |
| Envanter yazıları · Silahlar ve İstatistikler, 16:9 | Geçti. Ekran dışındaki Hub etiketi bilerek sayılmadı |

## 8. Senin bakman gerekenler

Test build'ini aç ve:

1. **F12 → Genel → "Bağımsız test profili"** düğmesine kendi farenle bas, sonra "Test oturumunu kapat ve normal oyuna dön"e bas. Oyun kapanıp kendiliğinden açılmalı.
2. **Envanter:** Edge dokulu ve canlı mı?
3. **Perk Ağacı:** adlar ve alttaki yazı rahat okunuyor mu?
4. **Ayarlar:** pencere kipini ve çözünürlüğü değiştir.
5. **Akıcılık:** kalabalık bir savaşta takılma hissediyor musun?
6. **Azaltılmış hareket:** açıp bir savaş ve Ayaz eğitimi oyna.
7. Hikâye, HUD ve boss ekranlarının son görünümüne karar ver.
