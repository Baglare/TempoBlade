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
| Ana menü · dört oranda görünüm | BLOCKED | Görüntü alınamadı, elle bakılmalı |
| Altı Mühür · dört oran | PASS | Galeri 06 |
| Perk Ağacı · yan adlar ve damga | PASS | Galeri 06 |
| Perk Ağacı · alttaki evre yazısı, 21:9 sol panel | BLOCKED | 2. koşuda kusurluydu; düzeltme derlendi, ekranda görülmedi |
| Dükkân · dört oran | PASS | Galeri 05. Satıcı düzeltmesi Malzemeler sekmesinde görüldü |
| Demirci · dört oran | PASS | Galeri 05. Düzeltme Döv sekmesinde görüldü; öteki sekmeler aynı satırı kullanır |
| Envanter · Edge önizlemesi ve dört oran | PASS | Galeri 03, 04 |
| Kalıp Defteri, TempoPedia, Nabız, diyalog · dört oran | PASS | Ölçüm ve kare incelemesi |
| Karar, Yansıma, son ekranları · dört oran | PASS | Galeri 02 |
| Form seçimi · 16:9, 16:10, 5:4 | PASS | 2. koşu kareleri |
| Form seçimi · 21:9 | BLOCKED | Önceki hizalamaya dönüldü; son kodla yeniden çekilmedi |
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
| Normal oyuna dönüş · kendiliğinden yeniden açılır | FAIL | İki koşuda görülmedi; neden kanıtlanmadı, elle denenmeli |
| Gamepad · yön tuşuyla odak | PASS | |
| Gamepad · tam destek | BLOCKED | UI-K14 kararıyla ertelendi; B geri kapatmıyor |
| Fiziksel fareyle bütün düğmeler | MANUEL | Developer Mode faresi daha önce kabul edildi |
| İki rotayı baştan sona elle oynama | MANUEL | |

## 3. Teknik

| Madde | Durum | Kanıt ya da kalan |
|---|---|---|
| Oyun, editör ve yayın derlemesi | PASS | 0 hata, son kod |
| Arayüz kural testleri | PASS | 142/142 |
| Kayıt parmak izi ve test profili yalıtımı | PASS | İki koşu |
| Developer Mode yayında yok | PASS | Derlenen dosya tarandı; yayın build'i denenmedi |
| Arayüz maliyeti ölçümü | PASS | Savaşta fark gürültü içinde |
| S22 · en az 60 FPS | BLOCKED | Editörde P50 21,3 ms; build ölçümü gerekir |
| Windows build ve smoke | BLOCKED | Onay bekliyor, tahmini 4–6 dk |

## 4. M/K kayıtlarından arayüz maddeleri

| Kayıt | Durum | Not |
|---|---|---|
| M01 Eğitim anlatımı | MANUEL | Ayaz ekranı çalışıyor; yeterince açıklayıcı mı, sen karar ver |
| M06 Boss can barı | MANUEL | Uygulandı, dört oranda çakışma yok |
| M10 Can ve Tempo ayrımı | MANUEL | Can ayrı göstergede |
| M13 Ayarlar | MANUEL | Düzen geçti; her ayarın etkisi elle görülmeli |
| M14 Ana menü | MANUEL | Uygulandı; dört oranda görünüm açık |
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
