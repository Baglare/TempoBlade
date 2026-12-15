# UI-03C: Premium ekran kompozisyonu: teslim raporu

Başlangıç `dd2fd3f0` (karar `eee2290e`) · dal `feature/combat-v3` · main'e merge yok · UI-04 başlatılmadı.
Oyun mekaniği, ekonomi, gerçek kayıt ve nihai 3B modeller değişmedi. Sanat Astra'nın onaylı P20–P25 paketidir.
106 PNG SHA-256 ile `Entegrasyon.json` ve CleanAssets'e karşı doğrulanarak `Resources/UI/ScreenArt/P20…P25/` altına alındı.

## 1. Ortak altyapı

| Parça | Dosya | Ne yapar |
|---|---|---|
| Ekran sanatı yükleyici | `Scripts/UI/Kit/UIScreenArt.cs` | `Get/Has/Layer/LayerByWidth`: Texture2D + `Sprite.Create` (Multiple dilim tuzağı yok), önbellekli, raycast'siz katman. `Backdrop(ekran)`: P25 arka plan + üst/alt gölge + sis şeridi + ekran başına süs (sarmaşık, zincir, harabe). |
| Atölye atmosferi | `AtelierKit.Atmosphere` | Demirci, Dükkân, Envanter kabuğunun arkasına P25 sahnesini koyar. Kese P23 altın yığını ikonunu kullanır. |
| Önizleme kadrajı | `UIModelPreview.FeetToBottom` | İsteğe bağlı: boyuna göre çerçeveler ve ayakları alanın alt kenarına basar (Envanter kaidesi). Demirci/Dükkân eski kadrajda kalır. |

Sanat bulunmazsa her ekran eski prosedürel çizime düşer.

## 2. Ekranlar

- **Altı Mühür:**
  - Her kart P20 taş mühür: iz (wake), taş, damar ve amblem katmanları; seviye 46 pt.
  - **Durum katmanları:**
    - Kilitli mühür gri taş ve P21 kilit.
    - Puanı ya da yeni erişimi olan mühürde damarlar parlak, diğerlerinde soluk.
    - Odaktaki mühürde iz açık.
  - Veri gerçek: seviye, beceri puanı, uzmanlaşma.
- **Perk Ağacı:**
  - Prosedürel bant ve sektör yayları yerine P21 modüler taş zemin: çapa halkası, çekirdek, sektör başına taş ve damar.
  - Damar parlaklığı seçilen dala göre: seçili 0,85, kararsız 0,40, kapalı form 0,08.
  - Uzmanlaşma simgesi etiketin üstünde.
  - **Düğüm çerçeveleri ve durum katmanları:** P21 düğüm, alınmış, alınabilir kenar, planlı, kilit (kilitli ya da ön koşulu eksik düğümde rün gizlenir), seçili halkası. Favori sağ üstte, plan iğnesi sol üstte.
  - Yakınlaştırma, kaydırma, süzgeçler, favori, S10 plan kipi ve K24 çift tıkla satın alma kodlarına dokunulmadı. Kabul turunda yalnız Perk Ağacı ekranı açıldı (05); etkileşimler ayrıca denenmedi.
- **Demirci (`AtelierForge.cs`):**
  - P22 kompozisyonu gerçek 3B silahın çevresinde kuruldu: yıldız halkası (8 yay ve ışıkları), örs ve iş levhası, kızgın yüz, kıvılcımlar.
  - Silah halkanın ortasındaki `Center` yuvasında.
  - **Üç ayrı kompozisyon:**
    - **Döv:** örs, amber ışık.
    - **Uyandır:** sunak, uyanış çemberi ve üç kristal; yaylar 20 px dışa açılır, camgöbeği ışık.
    - **Yemin:** sunak, kazıma çemberi ve gerçek yemin ikonlu üç yuva; mor ışık.
  - Yemin sekmesinde Döv olasılık satırları yok.
  - **Sonuca bağlı animasyon:** `forge.Strike(başarılı, uyandırma)` gerçek işlem sonucundan çağrılır: başarıda altın, başarısızlıkta kızıl titreşim; kıvılcımlar ve uyanış dönüşü de buna bağlı.
- **Dükkân:**
  - P23 kantarı sözleşmedeki pivotlarla kuruldu (direk, kol, kancalar, kefeler, parıltı).
  - Eğim gerçek fiyat ve bakiyeden gelir, en çok ±8°. Para kefesinde tutara göre büyüyen P23 altın yığını ve tutar etiketi var.
  - Raf, kaide ve mumlar sahneye eklendi.
  - Kuşanılmış camgöbeği, seçili altın.
  - Belirgin SATIN AL ve "Alımdan sonra" bakiyesi. Yetmeyince "210 ALTIN EKSİK" yazar ve bakiye kırmızı görünür (18).
- **Envanter:**
  - Edge P24 kaidesinin üstünde, büyük; ayakları kaide yüzeyine basar.
  - Form rengine boyanan ayak halkası, P24 değer çizgisi ve altında kuşanılmış/aday etiketi.
  - Heybe kategorileri 40 px kompakt satır; ızgara geniş. P24 heybe ve vitrin arkalıkları ikonların arkasında.
  - İstatistikler'de Altı Mühür satırları P24 madalyonlu (çerçeve 50, ikon 32, Cinzel seviye).

## 3. Ortak cila (sanattan bağımsız kısım, aynı turda)

- Cinzel başlıklar. Belirgin birincil eylem butonu (`AtelierKit.Act`) ve ikincil buton (`SecondaryAct`). Tutar etiketi (`Amount`).
- **Glif düzeltmesi:** Cinzel'in yedek zincirinin başına Inter çalışma atlası eklendi (Türkçe harfler ve semboller). Oyundan çıkınca eski zincir geri yüklenir. Kalıp Defteri'nde `▸` yerine `›` kullanıldı.
- **Altın ikonu:** P23 altın yığını; sanat yoksa eski para ikonu.
- **Silah Kimliği radarı:** değer ve fark sayıları okunur boyda (`WeaponIdentityChart/Box`).
- **P19 metal çentik varsayılan** (`TempoMeterV2Layer.notchFile`). Eski dosya yedek olarak duruyor (kare 15 ve 16).
- Normal durumda ek neon yok. Parlama yalnız seçili, odakta ya da işlem anında.

## 4. Doğrulama

- `bash Tools/compile-check.sh`: iki derleme birimi 0 hata (son değişiklikten sonra).
- **İzole UI Kabul:** `-tbGameplayLook -tbUI03B`, son koşu 74,5 sn, 38/38 kontrol, 0 hata. Kopya `D:/TempoBladeStudio`, gerçek kayıt yalıtılmış.
  - UI-03B'nin 33 kontrolü korundu.
  - Yeni kontroller düşük bütçe (`ui:dusukButce`) ve kantar eğimi (`ui:teraziEgik`).
- **Galeri:** `Docs/design/ui-03c-galeri/` (19 kare; 18 ve 19 düşük bütçe Dükkân ve Demirci).
- **12 konsept karşılaştırması:** `Docs/UIReferences/karsilastirma/ui03c/*__karsilastirma.jpg`. Yereldir, git dışıdır; solda konsept, sağda UI-03C karesi.
- **Durum kapsamı:**
  - Dolu: 24.000 altın, 24 çeşit malzeme.
  - Düşük bütçe: 40 altın.
  - Boş/kilitli: Altı Mühür'de İnsan ve İblis 0 seviye kilitli, "Bugün özel bir mal yok".
  - Ayrı bir boş heybe karesi alınmadı.
- **Görsel incelemede bulunup düzeltilen:**
  - Envanter'de Edge kaidenin üstünde havada duruyordu. Kadraj artık ayakları kaideye basıyor.
  - Aday etiketi değer çizgisine biniyordu; çizginin altına alındı.
  - Heybe kategorileri alanı doldurmak için uzuyordu; kompakt yapıldı.

### Kabul turu donması (çözüldü)

İlk yakalama denemeleri oyunun ilk karesinde zaman aşımına düştü. Sorun kodda değil, başlatma komutundaydı. Senaryo yalnız `-tbGameplayLook` bayrağıyla başlar (`AstralGameplayPlaytest.cs:46`); denemelerde yalnız `-tbUI03B` verilmişti.

Tanı sırasında şunlar yapıldı:
- Geçici işaretler eklendi; hepsi kaldırıldı.
- Kopyaya değişiklikler olmadan HEAD kodu konup taban koşusu yapıldı.
- Kullanıcı onayıyla izole kopyanın `Library` önbelleği sıfırlandı (yeniden içe aktarma 280 sn).

Doğru komut:

```
py -3 Tools/AssetStudio/unity/isolated.py run --method AstralGameplayPlaytest.StartBatch --no-quit --expect-result -- -tbGameplayLook -tbUI03B
```

## 5. Çalıştırılmayanlar ve sınırlar

- **Çalıştırılmayanlar:** tam harness, uzun test, soak, Windows build.
- **Elle denenmedi:**
  - Perk Ağacı'nda yakınlaştırma, kaydırma, süzgeç, favori, S10 plan ve K24 çift tıklama. Kod yolları değişmedi.
  - Demirci'de gerçek dövme ya da uyandırma sırasında `Strike` animasyonu (yakalama yalnız durgun sekmeleri çeker).
- **HUD kareleri (14, 16, 17) kırmızı tonlu:** canlı dövüşte oyuncu hasar alıyor (Can 54 ve 41) ve hasar ekran efekti görünüyor. HUD'da yalnız P19 çentik varsayılanı değişti; ton UI-03C'den gelmiyor.
- **Dükkân vitrini:** Dikilitaş 3B modeli kaidenin içinden geçiyor. Model ölçeği nihai 3B modele bağlı; nihai modeller kapsam dışı.
