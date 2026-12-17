# UI nihai kabul matrisi

17 Aralık 2026 · `feature/combat-v3` · ayrıntı: [UI-07 raporu](ui-07-teslim-raporu.md)

- **PASS:** ölçüldü ya da gerçek Unity karesinde görüldü.
- **FAIL:** denendi, beklenen sonuç alınmadı.
- **BLOCKED:** süre sınırı, onay ya da karar nedeniyle çalıştırılamadı.
- **MANUEL:** senin gözün ya da elin gerekiyor. Otomatik kapatılmadı.

PASS teknik doğrulamadır; kullanıcı kabulü yerine geçmez.

## 1. Görsel bütünlük

| Madde | Durum | Kanıt ya da kalan |
|---|---|---|
| Hub, duraklatma, ayarlar, kontroller · dört oran | PASS | Galeri 11, yazı taşması ölçümü |
| Ana menü · dört oranda yazı taşması | PASS | Ölçüm |
| Ana menü · 16:9, 16:10, 5:4 görünüm | PASS | Build kareleri, galeri 12 |
| Ana menü · 21:9 görünüm | BLOCKED | Build karesinde Edge'in başı kesikti; düzeltme derlendi, ekranda görülmedi |
| Altı Mühür · dört oran | PASS | Galeri 06 |
| Perk Ağacı · yan adlar ve damga | PASS | Galeri 06 |
| Perk Ağacı · alttaki evre yazısı, 21:9 sol panel | PASS | Build kareleri, galeri 12 |
| Dükkân · dört oran | PASS | Galeri 05. Satıcı düzeltmesi Malzemeler sekmesinde görüldü |
| Demirci · dört oran | PASS | Galeri 05. Düzeltme Döv sekmesinde görüldü; öteki sekmeler aynı satırı kullanır |
| Envanter · Edge önizlemesi ve dört oran | PASS | Galeri 03, 04. 16:9 yazıları build'de yeniden ölçüldü |
| Kalıp Defteri, TempoPedia, Nabız, diyalog · dört oran | PASS | Ölçüm ve kare incelemesi |
| Karar, Yansıma, son ekranları · dört oran | PASS | Galeri 02 |
| Form seçimi · 16:9, 16:10, 5:4 | PASS | 2. koşu kareleri |
| Form seçimi · 21:9 | PASS | Build karesi, galeri 12 |
| Savaş ve boss HUD'u · dört oran | PASS | Galeri 07, çakışma yok |
| Kapı yazıları HUD'a binmez | PASS | 24 yazı, 8 kare |
| Ayaz şeridi hareket sırasında | PASS | En uzun örtme 0,12 sn |
| Beyaz dikdörtgen | PASS | Kalan kukla 0 |
| Azaltılmış hareket · HUD, Demirci, Perk Ağacı | PASS | Hareket eden öğe yok |
| Azaltılmış hareketin oyundaki hissi, Ayaz şeridi | MANUEL | Ayaz şeridi yalnız derlendi |
| Bütün ekranların nihai görünümü | MANUEL | |

## 2. İşlev

| Madde | Durum | Kanıt ya da kalan |
|---|---|---|
| Ana menü → Hub → hizmetler → koşu → savaş → son → Hub | PASS | Adımlar denendi; odalara atlandı |
| "Kimsenin çocuğu" ve "Varis" gerçek karardan | PASS | Galeri 10 |
| Koşu bir kez biter, Esc sonu geçmez | PASS | |
| Pencere açıkken girdi oyuna geçmez | PASS | |
| Esc katmanları, modal, klavye odağı | PASS | |
| Developer Mode açıkken girdi tutulur, kapanınca döner | PASS | 2. koşu |
| Normal oyuna dönüş · kayıt korunur, Play kapanır | PASS | Parmak izi aynı |
| Normal oyuna dönüş · build'de kendiliğinden yeniden açılır | PASS | Yeni süreç, normal kayıt, galeri 13 |
| Normal oyuna dönüş · editörde Play yeniden açılır | FAIL | İki koşuda görülmedi; neden kanıtlanmadı |
| F12 · bir tık bir kez işlenir, build | PASS | Sanal fareyle 5/5 ve 4/4 |
| Gamepad · yön tuşuyla odak | PASS | |
| Gamepad · tam destek | BLOCKED | UI-K14 kararıyla ertelendi; B geri kapatmıyor |
| Fiziksel fareyle bütün düğmeler | MANUEL | Developer Mode faresi editörde kabul edildi; build'de denenmedi |
| İki rotayı baştan sona elle oynama | MANUEL | |

## 3. Teknik

| Madde | Durum | Kanıt ya da kalan |
|---|---|---|
| Oyun, editör ve yayın derlemesi | PASS | 0 hata, son kod |
| Arayüz kural testleri | PASS | 142/142 |
| Kayıt parmak izi ve test profili yalıtımı | PASS | İki koşu |
| Developer Mode yayında yok | PASS | Yayın tanımlarıyla derlenen dosya tarandı; yayın build'i alınmadı |
| Arayüz maliyeti ölçümü | PASS | Savaşta fark gürültü içinde |
| S22 · en az 60 FPS, kararlı | FAIL | Build: P50 11,93, P95 26,99 ms. Kısa tek örnek |
| Windows test build'i ve kısa smoke | PASS | `b22e8edc`, hata 0 |
| Yayın build'i | BLOCKED | Bu aşamada istenmedi |

## 4. M/K kayıtlarından arayüz maddeleri

| Kayıt | Durum | Not |
|---|---|---|
| M01 Eğitim anlatımı | MANUEL | Ayaz ekranı çalışıyor; yeterince açıklayıcı mı, sen karar ver |
| M06 Boss can barı | MANUEL | Uygulandı, dört oranda çakışma yok |
| M10 Can ve Tempo ayrımı | MANUEL | Can ayrı göstergede |
| M13 Ayarlar | MANUEL | Düzen geçti; her ayarın etkisi elle görülmeli |
| M14 Ana menü | MANUEL | Uygulandı; 21:9 kadraj düzeltmesi ekranda görülmeli |
| M15 Ölçü ve Vurgu | MANUEL | Uygulandı; anlaşılırlık senin kararın |
| M16 Kalp ve Nabız | MANUEL | Uygulandı; anlaşılırlık senin kararın |
| M20 Ebe'nin Defteri adı | MANUEL | Ekran denetlendi, ad onayı sende |
| M21 Perk Ağacı yoğunluğu | MANUEL | Okunurluk senin kararın |
| M22 Çift tık ve plan modu | MANUEL | UI-03'te uygulandı ve sınandı; UI-07'de yeniden koşulmadı |
| K52 Ekran oranları | PASS | Yukarıda açık yazılan ekranlar dışında |
| K52 Pencere geçişi, sürüm numarası | MANUEL | Sürüm numarası kararı senin |
| K53 Varlık lisansları | BLOCKED | BGM, Parry sesi, Mixamo, MPFB, ödül ikonları doğrulanmadı |
| K55 Pencere kipi ve çözünürlük değişimi | MANUEL | |
| K56 Tuş yeniden atama | MANUEL | |
| S39 Developer Mode listesi | PASS | UI-06'da kapandı |

Karakter, silah, animasyon, çevre ve denge kayıtları bu aşamaya alınmadı.
