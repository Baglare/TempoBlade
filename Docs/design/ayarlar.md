# Ayarlar ve Developer Ayarları

Güncelleme: 2026-11-27. Kullanıcı isteği: oyuncu ayarlarını genişletmek, Unity'den kolay ulaşılan bir developer ayarları sistemi kurmak (deneysel değişiklik + geri alma). Kodlandı; Roslyn 0 hata, Unity'de denenmedi, commit yok.

## 1. Oyuncu ayarları (oyundaki Ayarlar paneli)
Panel dört sekmeli (`UI/Theme/TempoSettingsPanel.cs`); değerler `TempoSettings` (PlayerPrefs) ve `TempoKeybinds` üzerinden anında uygulanır. Her sekmede "Varsayılana döndür" düğmesi var.

| Sekme | Ayarlar |
|---|---|
| Görüntü | Pencere modu (tam ekran / çerçevesiz pencere / pencere), çözünürlük (ekranın desteklediği listeden), dikey eşitleme, FPS sınırı (30–240 / sınırsız; VSync kapalıyken), grafik kalitesi |
| Ses | Ana ses, efekt sesleri, müzik (müzik sistemi henüz yok; değer hazır bekliyor), arka planda sessiz |
| Oynanış | Ekran sarsıntısı, ekran parlaması, vuruş duraklaması gücü, hasar sayıları, savaş yazıları, imleci pencerede tut, odak kaybında duraklat |
| Kontroller | Saldırı, parry, dash, infaz, yukarı/aşağı/sol/sağ (Input System yeniden atama), etkileşim, istatistikler, geri sıçrama, ek duraklatma tuşu |

Notlar:
- Editörde pencere modu ve çözünürlük uygulanmaz; oyun derlemesinde geçerlidir.
- Tuş atamaları PlayerPrefs'e kaydedilir ve her sahnede oyuncuya yeniden uygulanır. Ana menüde de düzenleyebilmek için `Resources/InputActionsHolder` gerekir (kurulum menüsü oluşturur).
- Kodda sabit duran tuşlar ayara bağlandı: hub etkileşimi (E), istatistik paneli (I), geri sıçrama (Ctrl), ek duraklatma (P). Hub'daki "[E] …" yazıları atanan tuşu gösterir. Esc ile duraklatma sabittir.
- Eski kayıtlı "Tam ekran" ayarı yeni pencere moduna çevrilir (açıksa çerçevesiz pencere).

## 2. Developer Ayarları (Unity penceresi)
Menü: **`TempoBlade/Developer Ayarlari`** (`Editor/DevSettingsWindow.cs`). Önce bir kez **`TempoBlade/Kurulum/Ayar Asset'lerini Kur`** (ya da penceredeki "Kurulum"); bu, eksik ayar dosyalarını `Resources` altında oluşturur.

### 2a. Neler var
| Kategori | Kaynak | Değişiklik nereye yazılır |
|---|---|---|
| Oyuncu: savaş, hareket ve dash | `Player.prefab` (PlayerCombat, PlayerController) | Prefab'a |
| Parry penceresi ve karşı saldırı | `Player.prefab` (ParrySystem) | Prefab'a |
| Tempo (eşikler, düşüş, mükemmel parry) | Sahnedeki TempoManager | `DevTuning` geçersiz kılması (açılışta uygulanır) |
| Kılıç çarpışması | `BladeClash` kod sabitleri | `DevTuning` geçersiz kılması |
| Düşman saldırı sırası | `EnemyAttackCoordinator` | `DevTuning` geçersiz kılması |
| Savaş kuralları, hissiyat, form | `CombatRules`, `GameFeel`, `HeroFormTuning` asset'leri | Asset'e |
| Düşman verileri (can, hasar, hız, menzil…) | Her `EnemySO` (örneğin "savaşçı" = `Enemy_Melee`) | Asset'e |
| Düşman davranışları | Her düşman prefab'ının bileşeni (tempo ayarları, elit ayarları, uyarı süreleri…) | Prefab'a |
| Bosslar | Her `BossProfileSO` (hamle ağırlıkları, uyarılar, yarıçaplar) | Asset'e |

- Veri dosyalarındaki ve prefab bileşenlerindeki **bütün sayısal ve açık/kapalı alanlar otomatik listelenir**; koda yeni alan eklendiğinde pencereye ayrıca eklemek gerekmez.
- Üstteki arama kutusu bütün kategorilerde arar (ör. "parry", "dodge", "Melee").
- "Kaynağı seç" ilgili asset'i ya da prefab'ı Project penceresinde gösterir.
- Play Mode'da değişiklik hem kaynağa yazılır hem canlı nesnelere uygulanır (oyuncu, sahnedeki aynı türden düşmanlar). Kod sabitleri için "Varsayılan" düğmesi kod değerine döndürür.
- Bütün değişiklikler Unity'nin geri alma (Ctrl+Z) sistemine kayıtlıdır.

### 2b. Deneysel mod
- "Deneysel modu başlat" → bir ayarı ilk kez değiştirdiğinde **eski değeri saklanır**. Değişen satır sarı görünür, yanında "eski: X" ve tek tek geri alma (↺) düğmesi çıkar.
- "Tümünü geri al" → deney boyunca değişen her ayar deney öncesine döner, deney kapanır.
- "Kalıcı yap" → değişiklikler kabul edilir, deney kapanır.
- Deney `Resources/DevTuning.asset` içinde saklanır; Unity kapanıp açılsa da sürer.

### 2c. Sınırlar
- Developer penceresi yalnız Unity editöründe var; oyun derlemesinde oyun içi bir developer menüsü yok. Kod sabitlerinin geçersiz kılmaları ise derlemede de uygulanır.
- Renk, metin, enum ve nesne referansı alanları pencerede listelenmez; onlar için "Kaynağı seç" ile Inspector kullanılır.
- Sahnedeki diğer nesnelerin (oda prefabları, yöneticilerin başka alanları) ayarları kapsamda değil.

## 3. Duraklatma paneli ve panel hatası (2026-11-27)
- **Yeni pause paneli** (`UI/Theme/TempoPausePanel.cs`): Eski sahne paneli yerine Esc ile açılır.
  - Solda "Nefes al." başlığı, oda / form / tempo / can bilgisi ve atanmış tuşların hatırlatması.
  - Sağda Devam et, Ayarlar, Kontroller (ayarları doğrudan Kontroller sekmesinde açar) ve Ana menü (iki tıklamayla onay).
  - Ayarlar içindeyken Esc yalnız ayarları kapatır, oyunu sürdürmez.
- **Hata düzeltmesi (kullanıcı bildirdi):** Karakter paneli ya da skill ağacı kapandıktan sonra karakter yürümüyordu; pause'u aç-kapa yapınca düzeliyordu.
  - Neden: Paneller oyun durumunu kendileri kaydedip geri yüklüyor ve üst üste açılıp kapanınca "duraklatılmış" durumu geri yazabiliyordu. Ayrıca kilitliyken gelen hareket girdisi sıfırda takılıyordu.
  - Düzeltme:
    - `Managers/GameStateGuard.cs`: Duraklatan hiçbir şey açık değilken oyun "duraklatılmış" kalırsa durumu düzeltir. **2026-12-02'de kaldırıldı:** hatayı sonradan onarıyordu ve Hub'ın `Menu` durumunda hız 0'ı görmüyordu. Artık hiçbir panel durumu saklamaz (`GamePause`, bkz. `Docs/AssetStudio/V2_SOZLESMESI.md` 1c).
    - Hareket kilidi kalkınca basılı tuş yeniden okunur (`PlayerController`).
    - Skill ağacı başka bir panelin duraklatmasını kapanırken geri yazmaz.
- **Kullanıcı kararı:** Savaşta karakter paneli ve skill ağacı açıkken yürünemez; hub'da ikisi de oyunu durdurmaz ve açıkken yürünebilir.
- **Grafik kalitesi (kullanıcı sorusu):** Altı kalite seviyesinin hepsi aynı URP ayar dosyasını kullanıyor. Bu yüzden görüntüyü asıl belirleyen ayarlar (çözünürlük ölçeği, kenar yumuşatma, gölge, HDR) seviyeye göre değişmiyor. Yalnız doku çözünürlüğü (en düşükte yarı), doku filtreleme ve parçacık bütçesi değişiyor; yani etkisi çok küçük. **Karar (kullanıcı, 2026-11-27): kurulsun.** Menü `TempoBlade/Kurulum/Grafik Kalitesi Seviyelerini Kur` (`Editor/QualityLevelsSetup.cs`):
  - `Assets/Settings/UniversalRP_Dusuk/_Orta/_Yuksek` kopyaları oluşturulur:

    | Seviye | Çözünürlük ölçeği | Kenar yumuşatma | HDR | Gölge | Ek ışık | Doku |
    |---|---|---|---|---|---|---|
    | Düşük | 0.75 | yok | kapalı | kapalı | 2 | yarı |
    | Orta | 1.0 | 2× | açık | 1024, 35 birim | 4 | tam |
    | Yüksek | 1.0 | 4× | açık | yumuşak 2048, 50 birim, 2 kademe | 8 | tam, en iyi filtre |

  - QualitySettings 6 seviyeden 3'e iner (Düşük, Orta, Yüksek), her seviye kendi URP dosyasına bağlanır; VSync seviyelerden kaldırılır (oyuncu ayarı yönetir); varsayılan Yüksek olur. Onay ister, Ctrl+Z ile geri alınır.
  - Not: Düşük seviyede HDR kapalı olduğu için neon parlamalar daha sönük görünür.
