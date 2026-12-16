# UI-05 nihai düzeltme: Ayaz eğitimi

Tarih: 2026-12-16 · Dal: `feature/combat-v3` · Başlangıç: `423ae58c`

**Sonuç: 31/31 denetim geçti. Ayaz, Yankı, oyuncu ve konuşma balonu iki kamera konumunda da açıkta.**

## Neden oluyordu

Üstteki üç kutu ekranın yaklaşık dörtte birini kaplıyordu. Hub kamerası oyuncuyu ölü bölgeyle izler; oyuncu güneyden gelince karakterler ekranın en üstünde kalır ve panelin arkasına düşer. İlk rapordaki "kamera üst sınıra dayanıyor" açıklaması yanlıştı, sabit bir sınır yok.

## Ne değişti

- **Panel:** üç büyük kutunun yerini tek ince şerit aldı. Savunma, form adı, sekiz elmas, "Öğrenilen n / 8", temiz seri ve "Eğitimi bırak" aynı şeritte.
- **Panelin yeri:** şerit üstte durur; orada bir karakteri örtecekse form cümlesinin hemen üstüne iner.
- **Balon:** eğitim sırasında Ayaz'ın üstüne, sağına ya da soluna geçer; şeride, cümleye ve karakterlere binmez. Eğitim dışında yerleşimi aynı.

Eğitim mekaniği, karakter konumları, kamera ve diğer ekranlar değişmedi.

## Kareler (`ui-05-galeri/`)

| Kamera | Önce | Sonra |
|---|---|---|
| Üst sınır | `25_ayaz_ustSinir_once.png` | `25_ayaz_ustSinir_sonra.png` |
| Normal (oyuncu ortada) | `25_ayaz_normal_once.png` | `25_ayaz_normal_sonra.png` |

Dört kare de aynı koşudan. "Önce" kareleri `423ae58c` göstergesinin geçici bir kopyasıyla çekildi; kopya projede yok. Oyuncu yerleştirildi, Yankı sersemletildi, dört form doğrudan savunulmuş sayıldı.

## Doğrulama

| Koşu | Süre | Sonuç |
|---|---|---|
| 1 | 61 sn | 28/31; normal kamera konumu senaryoda yanlıştı |
| 2 | 35 sn | Başlamadı; Unity'nin IL Post Processor yardımcısı açılmadı |
| 3 | 47 sn | **31/31** |

İki derleme birimi 0 hata. 2. koşudaki hata 900 günlüğün yalnız birinde görüldü; ön kontrolde yardımcı program sorunsuz açıldı, kök nedeni bilinmiyor. Önceki kabul denetimleri duruyor, yeniden koşulmadı.

## Sınırlar

- Şerit alttayken eğitime katılmayan Ebe'nin bir bölümünü örtebiliyor (normal kamera karesi).
- Gerçek dövüş sırasında şeridin yer değiştirmesi elle denenmedi; denetimler iki sabit konumda yapıldı.
- 16:9 dışındaki ekran oranlarında kare alınmadı.

Kabul: `-tbGameplayLook -tbUI05 -tbUI05Ayaz -tbDonanSaniye`
