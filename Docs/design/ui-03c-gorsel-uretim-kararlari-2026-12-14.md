# UI-03C — Ekranlara özgü sanat üretimi

Tarih: 2026-12-14 · Dal: feature/combat-v3 · Başlangıç: dd2fd3f0ba802a58fe756f7d969f3625467e0df6

Kaynaklar: [UI-03B teslimi](ui-03b-teslim-raporu.md), [Faz 1–3 şartnamesi](ui-faz-1-3-butunlesik-sartname-2026-12-12.md), [UI görsel kararları](ui-gorsel-kabul-kararlari-2026-12-14.md). Yerel karşılaştırmalar: Docs/UIReferences/karsilastirma/ui03b/. Kullanıcı UI-03C ara paketine geçilmesini onayladı.

Teknik altyapı ve 3B önizleme yönü kabul; ayarlar/duraklatma, ikonlar ve Tempo/boss sanat yönü için olumlu statik değerlendirme. Dükkân, Demirci, Envanter, Altı Mühür ve Perk Ağacı görsel kabulü açık. Statik değerlendirme canlı kabul yerine geçmez.

| Paket | Üretim yönü |
|---|---|
| P20 | Altı fiziksel kırık obsidyen mühür; gerçek altı ağaç ve mevcut P12 amblemleri. |
| P21 | Modüler üç parçalı obsidyen mühür zemini, durum katmanları, gerçek uzmanlaşma amblemleri ve astral damar maskeleri; 174 mevcut perk glifi korunur. |
| P22 | Demirci taş halkası, örs, sekmelere özgü Döv/Uyandır/Yemin dekor ve efekt katmanları. |
| P23 | Dükkân premium terazi, vitrin ve modüler dekor; yeni tüccar karakteri sonraki karakter üretiminde. |
| P24 | Envanter karakter platformu ve dekor; canlı Edge ve silah RenderTexture korunur. |
| P25 | Ekrana özgü sakin atmosfer, metin ve veri alanlarını kapatmayan katmanlar. |

P20–P25 bu ara paket için yeni takip kodlarıdır. Kesin parça sayısı, ölçü ve adlar gerçek konsept ve mevcut UI yerleşimiyle belirlenir. P19 yeni metal çentik varsayılanı önerisi UI-03C kapsamında uygulanır, eski dosya geri dönüş için korunur. Dolu/boş/düşük bütçe canlı okunurluğu açık.

Astra önce referanslarla aday modüler kit üretir; Assets dışında saklar, yerleşim/kırpma/alfa/katman sözleşmesi ve karşılaştırma katalogları teslim eder. Mevcut ücretsiz üretim yöntemi; Gemini entegrasyonu bu işin önkoşulu değildir. Ücretli API yalnız ayrı açık bütçe onayıyla.

Claude sonra gerçek runtime kompozisyonuna entegre eder. Büyük başlıklar, baskın CTA, daha iyi alan kullanımı, radar sayısal farklar, gerçek altın simgesi/TMP fallback, doğru durum ve nadirlik ayrımı. Demirci Yemin sekmesinde Döv olasılığı gibi ilgisiz bilgiler bulunmaz. Konseptteki kuşanılmış camgöbeği/seçim altın ayrımı uygulanır. S10, K24, gerçek veriler, kayıt izolasyonu, 3B önizleme yaşam döngüsü korunur. Yeni oyun mekaniği veya denge, nihai karakter/silah modelleri ve tüccar üretimi, UI-04 başlangıcı yok.

Kabul: aynı 12 konsept karşılaştırması, gerçek runtime ekranları ve P19 çentik durumları; Developer Mode UI Kabul / izole profil. Otomatik doğrulama hedefi 5 dk, kesin üst sınır 10 dk (toplam); tek kısa toplu yakalama, yalnız somut hata varsa tekrar. Uzun harness/soak/build yok. Kullanıcı gerçek kayıt ve yerel değişiklikleri korunur; main merge yok. Bu karar belgesi uygulama veya görsel kabul kanıtı değildir.
