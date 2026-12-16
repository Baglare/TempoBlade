# UI-06 · Developer Mode

16 Aralık 2026 · feature/combat-v3 · taban a6398bf0

**Sonuç** — İzole Unity kabulünde 44/44 denetim geçti. Beş görüntü doğrudan Game View'dan alındı. Kullanıcının görsel kabulü bekliyor.

## Ekranlar

[UI yol haritası](ui-uygulama-analizi-ve-yol-haritasi.md) 66–70, [bütünleşik şartname](ui-faz-1-3-butunlesik-sartname-2026-12-12.md) §5.5, UI-K08 ve [M/K devri](m-k-uretime-devir-kararlari-2026-12-14.md) S39 esas alındı. IMGUI, DevSession ve mevcut komut sahipleri korundu. Obsidian Astral renkleri ve UI kitinin ölçüleri kullanıldı. Yeni sanat üretilmedi.

| Unity karesi | Denetçi ve sahne |
|---|---|
| [Genel](ui-06-galeri/01-genel.png) | Hub, bağımsız profil, yalıtım, dönüş, kimlik ve M/K senaryoları. Yerel yollar isteğe bağlı açılır. |
| [Karakter ve Savaş](ui-06-galeri/02-karakter-savas.png) | Savaş → Denge. Özgün, uygulanan, canlı ve bekleyen değerler ile gerçek çarpışma geometrisi. |
| [Düşman ve Karşılaşma](ui-06-galeri/03-dusman-karsilasma.png) | Canlı düşman, tehdit ve süreyle orantılı evreler. Etkin hamle yoksa katalog örneği işaretlenir. Görüntüdeki 420/160/550 ms tanım verisidir. |
| [İlerleme ve Dünya](ui-06-galeri/04-ilerleme-dunya.png) | Hub, Demirci, örnek zarla masrafsız önizleme. Gerçek sabit zar işlemi ayrı tutuldu. |
| [Telemetri ve görsel hata ayıklama](ui-06-galeri/05-telemetri.png) | Son 10 saniyenin unscaled kare süreleri, P50/P95/P99, en uzun kare, CPU/GPU ve Unity sayaçları. |

Sahnenin ortası etkileşime açık. Üstte zaman, solda dokuz kategori, sağda kaydırılabilir denetçi, altta kategori ve metin süzgeçleri var. UI Kabul ayrıca erişilebilir. Olay listesi son 60 eşleşmeyi gösterir. Dosyaya yazma tüm tamponu içerir. Olay kaydı deterministik tekrar garantisi vermez.

Ölçülemeyen sayaçlar “Ölçülemedi” gösterir. Gfx Used Memory Unity'nin grafik belleği sayacıdır. Fiziksel VRAM tüketimi bu veriden çıkarılamaz. Editör, sahne geçişi ve yakalama yükü ölçümlere dahildir. Üst özet saniyede dört kez güncellenir. Anlık değerler denetçiden farklı olabilir.

## Hedefli doğrulama

- Unity 6000.6.5f1 Roslyn ve Bee yanıt dosyalarıyla Assembly-CSharp ve Assembly-CSharp-Editor sıfır hata. Yayın tanımlarıyla derleme sıfır hata. DLL taramasında yayın kontrol betiğinin aradığı geliştirici türleri ve TestBuildAssetRegistrySO yok.
- Her koşudan önce Tools/AssetStudio/unity/isolated.py sync --no-delete ile eşitleme, sıfır çakışma. Ayrı Windows masaüstü, TempoBlade_AstralTest ürün ve kayıt adı, RTX 4060 Laptop GPU, D3D11. Gerçek IMGUI için yalnız izole editörde AstralGameplayPlaytest.StartUI06 ve -tbUI06 kullanıldı.
- İlk koşu 77 sn, 42/42. Uzun etiket, yol görünürlüğü, tablo hizası, hız vurgusu ve olay satırları düzeltildi. Son koşu 89 sn, 44/44, sıfır çalışma zamanı hatası. İki Unity süreci toplam 166 sn. Son senaryo 34,4 sn sürdü.
- Sanal F12, dokuz kategori ve UI Kabul seçimi, kayıt üzerinden metin ve kategori filtresi, 8 kayıtlı senaryo, 796 denge satırı, Hub'dan koşu başlatma, gerçek düşman ve kukla, duraklatma, 1 ve 10 kare, sürdürme, beş hız ve yüzdelik sırası denetlendi. S39 sonrası ek liste boş. Editör taramasız veritabanı ve ebeveyn kümesinde 16 kimlik eksiksiz. İkiz Kıymık erişilebilir.
- Normal incelemede hız ve duraklatma reddedildi. Bağımsız oturumda SaveManager yalıtıldı. İzole kopyanın normal kayıt parmak izi girişte ve çıkış kontrolünde aynıydı. Kullanıcının asıl profiline test uygulanmadı.

## Kalan sınırlar

- Beş kare 1920×1080. Sol ve sağ panel bazı HUD öğelerini örtebilir. Oyun alanında 02, 03 ve 05 karelerinde açık renkli dikdörtgen görünüyor. Kaynağı belirlenmedi. 05'te gerçek eğitim mesajı açık. Karelere rötuş yapılmadı.
- İlk koşuda odak değişmedi. İkincide başka süreç odağı değiştirdi. Test süreci hiç ön plana geçmedi ve giriş masaüstü değişmedi. Kesintisiz odak korunumu ikinci koşuda doğrulanamadı.
- Senaryo kategori seçimini ve çoğu komutu doğrudan kod üzerinden sınar. Her düğmenin fareyle kullanımı, tüm M/K senaryoları, farklı çözünürlükler, gerçek yayın çalıştırması ve performans hedefi doğrulanmadı. Önceki kabul yolları korundu. Uzun harness, soak, Windows build ve önbellek temizliği yapılmadı.
- Galeri Git kapsamındadır. Onaylı arşivle yan yana beş JPG, mevcut dışlama kuralına göre yerel `Docs/UIReferences/karsilastirma/ui06/` klasöründedir.
