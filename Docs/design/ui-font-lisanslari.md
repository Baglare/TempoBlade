# UI font lisans kaydı (UI-K03)

Tarih: 2026-12-14 · Dal: `feature/combat-v3`

Bütün UI fontları **SIL Open Font License 1.1** altındadır: ticari oyunda kullanım, gömme ve dağıtım serbesttir; font dosyası tek başına satılamaz, değiştirilmiş sürüm aynı adla dağıtılamaz. Lisans metinleri fontların yanında, `Assets/_Project/Resources/Fonts/OFL-*.txt` olarak build'e girer.

| Font | Dosya | Rol | Telif satırı | Kaynak | İndirme |
|---|---|---|---|---|---|
| Inter | `Inter.ttf` | Gövde, etiket, sayı (UI-K03) | Copyright 2020 The Inter Project Authors | github.com/rsms/inter | önceden projede |
| Chakra Petch Bold | `ChakraPetch-Bold.ttf` | Eski başlık (mevcut ekranlar, UI-03'te geçiş) | OFL-ChakraPetch.txt | Google Fonts | önceden projede |
| Cinzel (değişken, wght) | `Cinzel.ttf` | Serif başlık adayı A | Copyright 2020 The Cinzel Project Authors (github.com/NDISCOVER/Cinzel) | github.com/google/fonts `ofl/cinzel/Cinzel[wght].ttf` | 2026-12-14, kullanıcı onayıyla |
| Grenze Gotisch (değişken, wght) | `GrenzeGotisch.ttf` | Serif başlık adayı B | Copyright 2020 The Grenze Gotisch Project Authors (github.com/Omnibus-Type/Grenze-Gotisch) | github.com/google/fonts `ofl/grenzegotisch/GrenzeGotisch[wght].ttf` | 2026-12-14, kullanıcı onayıyla |

## Türkçe glif denetimi

Fontların `cmap` tablosu tek tek okundu; aşağıdaki karakterlerin tümü dört fontta da var:

`İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü â î û Â Î Û ’ “ ” … — –`

Kod kodlama noktası sayıları: Cinzel 368, Grenze Gotisch 644, Inter 2850, Chakra Petch Bold 726.

Cinzel yalnız büyük harf tasarımıdır (küçük harfler küçük büyük harf olarak çizilir). Bu yüzden başlık rolü metni Türkçe kurallarla büyük harfe çevirir (`TurkishCase.Upper`: i → İ, ı → I); `ToUpper()` kullanılmaz.

## Kullanım ve seçim

- Başlık fontu `TempoUITheme.TitleFont` ile seçilir (varsayılan Cinzel). Galeride `F` tuşu iki adayı değiştirir; karşılaştırma görüntüleri `Docs/design/ui-02-galeri/`. **Kesin seçim kullanıcının görsel kabulüdür**; seçilmeyen aday kabulden sonra projeden kaldırılır.
- Fontlar çalışma anında dinamik TMP varlığına çevrilir ve Türkçe karakter seti önceden atlasa eklenir. Statik SDF varlığı `Resources/Fonts/SDF/<ad> SDF` adıyla konursa önce o kullanılır (kabulden sonra, build boyutu ve ilk kare maliyeti için önerilir).
- Art Bible §11'in eski tipografi kararı UI için UI-K03 yönüyle güncellenecek; bu güncelleme kesin font seçiminden sonra Art Bible'a işlenir.
