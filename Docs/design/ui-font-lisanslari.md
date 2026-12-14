# UI font lisans kaydı (UI-K03)

Tarih: 2026-12-14 · Dal: `feature/combat-v3`

Bütün UI fontları **SIL Open Font License 1.1** altındadır: ticari oyunda kullanım, gömme ve dağıtım serbesttir; font dosyası tek başına satılamaz, değiştirilmiş sürüm aynı adla dağıtılamaz. Lisans metinleri fontların yanında, `Assets/_Project/Resources/Fonts/OFL-*.txt` olarak build'e girer.

| Font | Dosya | Rol | Telif satırı | Kaynak | İndirme |
|---|---|---|---|---|---|
| Inter | `Inter.ttf` | Gövde, etiket, sayı (UI-K03) | Copyright 2020 The Inter Project Authors | github.com/rsms/inter | önceden projede |
| Chakra Petch Bold | `ChakraPetch-Bold.ttf` | Eski başlık (mevcut ekranlar, UI-03'te geçiş) | OFL-ChakraPetch.txt | Google Fonts | önceden projede |
| Cinzel (değişken, wght) | `Cinzel.ttf` + statik `SDF/Cinzel SDF.asset` | Başlık (G01, seçildi) | Copyright 2020 The Cinzel Project Authors (github.com/NDISCOVER/Cinzel) | github.com/google/fonts `ofl/cinzel/Cinzel[wght].ttf` | 2026-12-14, kullanıcı onayıyla |

Grenze Gotisch adaydı; G01'de Cinzel seçildiği için UI-02B'de font ve lisans dosyası projeden kaldırıldı.

## Türkçe glif denetimi

Fontların `cmap` tablosu tek tek okundu (UI-02'de Grenze dahil dört font); aşağıdaki karakterlerin tümü mevcut üç fontta var:

`İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü â î û Â Î Û ’ “ ” … — –`

Kod kodlama noktası sayıları: Cinzel 368, Inter 2850, Chakra Petch Bold 726.

Cinzel statik TMP varlığı (UI-02B): `TempoBlade/UI/Cinzel Statik TMP Üret` menüsü (`CinzelFontAssetBuilder`), 72 pt örnek, SDFAA, 1024×1024 atlas, karakter seti ASCII + `TurkishCase.GlyphSet` + `—–·×’‘“”…•«»°₺`. Üretimde 128 glif atlasa girdi; Cinzel'de olmayan tek karakter `₺`'dir (TMP gerekirse yedek fonta düşer). Varlık lisansı fontla aynıdır (OFL 1.1, `OFL-Cinzel.txt`).

Cinzel yalnız büyük harf tasarımıdır (küçük harfler küçük büyük harf olarak çizilir). Bu yüzden başlık rolü metni Türkçe kurallarla büyük harfe çevirir (`TurkishCase.Upper`: i → İ, ı → I); `ToUpper()` kullanılmaz.

## Kullanım ve seçim

- Başlık fontu Cinzel'dir (`TempoUITheme.TitleFontName`, G01); aday seçimi ve galeri `F` tuşu kaldırıldı.
- `Resources/Fonts/SDF/<ad> SDF` statik varlığı varsa önce o kullanılır (Cinzel için var). Inter ve Chakra Petch çalışma anında dinamik TMP varlığına çevrilir ve Türkçe karakter seti önceden atlasa eklenir.
- Art Bible §11'in eski tipografi kararı UI için UI-K03 yönüyle güncellenecek; bu güncelleme kesin font seçiminden sonra Art Bible'a işlenir.
