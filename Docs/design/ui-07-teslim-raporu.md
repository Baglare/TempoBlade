# UI-07 · Bütünleşik Kabul ve Son Cila

17 Aralık 2026 · `feature/combat-v3` · taban `19953957` · main'e birleştirilmedi

**Sonuç.** Denetimde bulunan arayüz kusurları düzeltildi. Altı kalem ekranda henüz görülmedi ya da ölçülemedi (bölüm 6). Windows build alınmadı, onayını bekliyor. Nihai kabul sana ait.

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
- **S22 (en az 60 FPS) bu ölçümle kanıtlanmadı.** Editör sayıları 16,67 ms'nin üstünde, ancak editörün kendi yükünü de içeriyor. Karar için build ölçümü gerekir.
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

1. **Normal oyuna dönüş.** Developer Mode'dan çıkışta kayıt korunuyor ve Play kapanıyor. Ancak editörün kendiliğinden yeniden Play'e girmesi iki koşuda da görülmedi; ikincisinde yaklaşık 40 sn beklendi. Aynı akış 14 Aralık'ta geçmişti. Neden, testin görünmeyen masaüstünde editörün beklemeye geçmesi olabilir; kanıtlanmadı. Elle denemen gerekiyor.
2. **Son koşudan sonraki üç düzeltme ekranda görülmedi,** yalnız derlendi:
   - Perk Ağacı'nın altındaki "Damarlar canlanıyor" yazısına yer açılması. Galerideki karede yazı hâlâ kesik.
   - Aynı ekranın sol panelinin 21:9'da plakaya sığması.
   - Form seçiminde 21:9 sanatının önceki ortalı hâline dönmesi. [11](ui-07-galeri/11-hub-menu-oranlar.jpg) bu hizalamayı gösterir.
3. **Ana menünün** dört orandaki görüntüsü alınamadı. Yazı taşması ölçümü geçti.
4. **Gamepad:** yön tuşu odağı taşıyor, B geri kapatmıyor. Tam destek UI-K14 kararıyla ertelenmiş durumda.
5. **21:9 Demirci'de** Silah Kimliği kutusu sol sütunda kaydırılarak görülüyor.
6. **Windows build, smoke ve build içi performans** çalıştırılmadı.

## 7. Build hazırlığı

Çalışma anında adıyla aranan oyun shader'ları `Resources` altında ya da koruma listesinde. Build aracı eksik koruma malzemesini kendisi oluşturur. D: sürücüsünde 387 GB boş yer var.

| Adım | Tahmini süre |
|---|---|
| Kopyayı eşitleme ve Unity'nin açılıp derlemesi | 2–3 dk |
| Test build'i (önceki altı build 34–60 sn) | yaklaşık 1 dk |
| Kısa smoke | yaklaşık 1 dk |
| **Toplam** | **yaklaşık 4–6 dk** |

Build yaklaşık 1,1 GB yer tutar. Shader önbelleği yenilenirse süre uzayabilir. Plan: izole kopyada `AstralPlayerBuild.BuildWindows` `-tbTestBuild` ile çalışır, çıkan oyun `-tbSmoke` ile kendini sınayıp kapanır. Bu bir test build'idir; yayın build'i ayrı alınır.

## 8. Senin bakman gerekenler

1. Envanter'i aç: Edge dokulu ve canlı mı?
2. Perk Ağacı'nı aç: alttaki yazı tam okunuyor mu?
3. F12 → test oturumu → "Normal oyuna dön": oyun kendiliğinden yeniden açılıyor mu?
4. Ayarlar'da pencere kipini ve çözünürlüğü değiştir, ana menüye bak.
5. Azaltılmış hareketi açıp bir savaş oyna.
