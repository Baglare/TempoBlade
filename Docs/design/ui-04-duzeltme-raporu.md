# UI-04 düzeltme raporu (2026-12-16)

Kapsam: kullanıcının saydığı dört kusur. Yeni sanat, mekanik, denge ve kayıt değişikliği yok. Görsel kabul kullanıcıdadır.

| # | Kusur | Çözüm | Önce / sonra |
|---|---|---|---|
| 1 | Yan duvarda P33 kemeri ince çizgi | Yan duvar kemerinin yalnız görseli kameraya 45° döner ve duvara gömülmemek için yaklaşık 0,66 m içeri gelir. Arka ve çapraz duvar kemerleri aynı kalır. | [yan duvar](ui-04-duzeltme-galeri/1a_yan_duvar_uzak.jpg), [arka duvar](ui-04-duzeltme-galeri/1b_arka_duvar_uzak.jpg) |
| 2 | Kapı adları armağan kartıyla çakışıyor | Kartın altına denk gelen kapı adı, kart açıkken (4 sn) gizlenir; sonra yumuşakça geri gelir. Çakışmayan adlar görünür kalır. | [armağan](ui-04-duzeltme-galeri/2_armagan.jpg) |
| 3 | Yakın kart kemeri ve oyuncuyu örtüyor | Kart, 16 aday yerden kemeri, oyuncuyu, HUD'u ve diğer kartları en az örteni seçer; küçük kamera hareketinde yer değiştirmez. | [yan duvar](ui-04-duzeltme-galeri/3a_kart_yan_duvar.jpg), [arka duvar](ui-04-duzeltme-galeri/3b_kart_arka_duvar.jpg) |
| 4 | TempoPedia'da uzun yazı yarım | Okuma alanı 652'den 700 birime çıktı, kenarları yumuşadı. Sığmayan sayfada mürekkep kaydırma çubuğu ve "PgDn" ipucu görünür. Tekerlek, sürükleme, PgUp/PgDn ve Home/End çalışır. | [sayfa başı](ui-04-duzeltme-galeri/4a_tempopedia.jpg), [sayfa sonu](ui-04-duzeltme-galeri/4b_tempopedia_sonu.jpg) |

## Doğrulama

- İki derleme birimi: 0 hata. UIHarness: 131 geçti, 0 kaldı (6 yeni).
- Tek izole Unity koşusu (`-tbUI04Duzeltme`), 81 sn: **29/30**.
- TempoPedia'nın 40 sayfası (24'ü uzun) sonuna kadar kaydırıldı; hepsinde son yazı görünür alanda.
- Gerçek kayıt parmak izi değişmedi. Mevcut 224 denetime dokunulmadı; bu turda yeniden çalıştırılmadılar.

**Kalan tek denetim:** `kapi:yerVeTetikAyni:yan`. Yan kapının tetiği 1,30 × 1,90 yerine 1,44 × 2,11 ölçüldü. İki eksende de oran 1,11. Kapılar açılırken 0,4 sn süren bir büyüme animasyonu oynatır (en çok 1,20 kat) ve denetim kapı açılır açılmaz ölçtü; neden büyük olasılıkla budur. `RewardDoor`, `AstralRoom` ve arena verisi bu turda değişmedi. Arka duvarda aynı denetim geçti. Ölçüm animasyonun sonrasına alındı ve derlendi, ancak tek koşu sınırı nedeniyle **Unity'de yeniden çalıştırılmadı**.

## Karelerde kalanlar

- Fay odasında iki yan kapı birbirine yakın: öndeki kemer arkadakinin bir bölümünü ve madalyonunu örtüyor. Kapı yerleri değişmediği için böyle bırakıldı.
- Arka duvarda sağdaki kapıya yaklaşınca soldaki kapının adı can çubuğunun üstüne gelebiliyor (3b). Kapsam dışı olduğu için değiştirilmedi.

Çalıştırılmadı: Windows build, uzun koşu, 16:9 dışı oranlar, gamepad ile kaydırma, çubuğu fareyle sürükleme.
