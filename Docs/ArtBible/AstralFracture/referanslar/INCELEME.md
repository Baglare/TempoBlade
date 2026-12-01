# Referans görseller — inceleme notları

Tarih: 2026-11-30. Üretim: 34 görsel, 34 başarılı, başarısız çağrı yok. Gerçek harcama **1,6484 USD** (plan tavanı 2,80; kesin tavan 7,50). Yeniden üretim yapılmadı. Tam liste, prompt'lar ve görsel başına maliyet: `KATALOG.md`; kayıt: `ledger.json`.

**Güncelleme (Art Bible v0.3):** aşağıdaki hükümler v0.2 kurallarına göre yazılmıştır. `sl-09` nadirlik merdiveni yalnız kırılma kanalını gösterir; nadirlik artık işçilik, silüet, malzeme, animasyon ve VFX ile birlikte anlatılır. `kr-01` kahramanın hedef tasarımıdır.

Bu görseller sanat hedefidir, model değildir. Ölçü ve oranlar için Art Bible ve üretim tarifleri bağlayıcıdır.

## Gözle incelenenler (16 / 34)

| Görsel | Hüküm | Not |
|---|---|---|
| `karakter/kr-01-kahraman-model-sheet` | kullanılır | ön/yan/arka aynı ölçekte; boynuzlar küçük, kemik atkı ve iç etek okunurluk bayrağı olarak çalışıyor; sırtta dört köşeli yıldız |
| `karakter/kr-03-kahraman-iblis-formu` | kullanılır | tam boynuz, etek ayrı kıymıklara bölünmüş, göğüste ışık dikişi; kahraman kr-01 ile aynı |
| `karakter/kr-04-tempo-kademeleri` | kullanılır | dört kademe aynı poz ve ölçekte; son kademe kızılsız, mor + camgöbeği |
| `karakter/kr-05-baskalasim-aileleri` | kullanılır | Kemik Kabuk, ışıktan uzuv, astral boşluk gövde; üçü de ayrı silüet |
| `silah/sl-01-kilic` | kullanılır | dört görünüm; eğik fay hatları, kırık hale balçak. Prosedürel "Fay Hattı" ile aynı dil |
| `silah/sl-03-buyuk-kilic` | kullanılır, bir sapma | uç paramparça, serbest kristaller. Sapma: kabza sargısı şarap kırmızısı ve balçakta camgöbeği taşlar çıkmış; tarifte koyu sargı var |
| `silah/sl-09-nadirlik-merdiveni` | kullanılır | beş seviye tek satırda; Art Bible 4.3 tablosunun görsel karşılığı |
| `dusman/ds-01-insan-fraksiyonu` | kullanılır, bir sapma | yedi ayrı silüet. Sapma: miğfer vizörlerinde mor ışık var; kurala göre insan tarafında ışık yalnız bir kabın içinde olmalı |
| `dusman/ds-02-iblis-fraksiyonu` | kullanılır | altı silüet; kırık haleler, boşluk gövdeli suikastçı, eklemleri yarık Dev |
| `mimari/mm-02-kit-kirik` | kullanılır | parçalar ayrı ayrı ve üç görünümde; modüler modelleme için doğrudan işe yarar |
| `animasyon/an-01-kilic-rtl` | kısmen | beş poz okunuyor; ancak silah uzun kılıç değil kısa bir bıçak çıkmış ve kurulum pozu yatay kesişten çok yukarıdan vuruşa benziyor. Duruş ve kumaş gecikmesi için kullanılır, bıçak yolu için kullanılmaz |
| `vfx/vf-01-savunma-vfx` | kısmen | dört efekt biçimi doğru (kapanan halka, kırık çizgi, kare izleri, içe çöken halka). Karakter kahramanımız değil (referans verilmemişti); yalnız efekt biçimi için |
| `vfx/vf-03-arena-tempo` | kullanılır | aynı arena sakin ve zirve; merkez iki panelde de boş ve okunur |
| `silah/sl-10-tutuslar` | kısmen | model istenenden fazlasını çizdi: üstte bizim kahramanımız olmayan bir karakter ve bir varlık panosu var. Yalnız alt sıradaki dört tutuş yakın çekimi kullanılır (tek el çekiç tutuşu, iki el aralıklı, çift hançer, mızrak sapı); bunlar el soketi tanımı için doğru referans |
| `dusman/ds-04-boss-heroine-demonking` | kullanılır | Heroine bütün hale ve altın mühürlerle "en mühürlü varlık"; Demon King'de boynuzlar tam halka taç, pelerin astral boşluk. Ölçek için insan silüeti var |
| `mimari/mm-04-hub-plan` | kullanılır | dairesel avlu, ortada kırık halkalı dev kristal, yedi yapı ayırt ediliyor (demirci, nabız odası, cephanelik, eğitim alanı, arşiv, dükkân, kapı); orta alan boş |

Kalan 18 görsel (İnsan formu, diğer yedi silah türü, elit, Dev anatomisi, materyal panoları, mühürlü kit, zemin, ışık kapları, iki animasyon sayfası, savunma pozları, glitch ölçekleri) **gözle incelenmedi**; kullanmadan önce bakılmalı.

## Genel gözlemler

- Tutarlılık yüksek: aynı kahraman referansı verilen beş karakter sayfasında yüz, saç ve kostüm korunmuş.
- Model "metin yok" kuralına uydu; incelenen sayfalarda yazı ya da etiket yok.
- Görseller Art Bible'ın izin verdiğinden daha fazla ayrıntı ve ışık taşıyor. Oyun kamerasında karakter 80–190 piksel boyundadır; modelleme sırasında yalnız büyük biçimler ve ışık imzası alınmalı.
- Animasyon sayfaları poz fikri verir, zamanlama ve bıçak yolu vermez. Bunların kaynağı hamle tarifleridir (`Tools/AssetStudio/specs/moves/`).
