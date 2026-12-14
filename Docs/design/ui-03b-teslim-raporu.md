# UI-03B: Eksik uygulamalar ve görsel kabul paketi: teslim raporu

Başlangıç `c069d27d` · dal `feature/combat-v3` · main'e merge yok · UI-04 başlatılmadı.
Ekonomi, denge ve gerçek kayıt değişmedi. Yeni görsel ya da 3B model üretilmedi; P19 çentiği Astra'nın
hazır adayıdır (`CleanAssets/.../P19/adaylar/tempo_notch__v02.png`).

## 1. Ortak 3B önizleme altyapısı

| Parça | Dosya | Ne yapar |
|---|---|---|
| Kaynak sözleşmesi | `Scripts/UI/Preview/UIPreviewSources.cs` | `IUIPreviewSource` (`Key`, `Build`, `IsWeapon`). `Hero(weapon)` ve `Weapon(weapon)` iki kaynak. |
| Görüntüleyici | `Scripts/UI/Preview/UIModelPreview.cs` | RawImage + kendi RenderTexture'ı; uzak sahne, yalnız `Visual3D` katmanını gören kamera, menzili sınırlı üç ışık (anahtar, dolgu, form renginde kenar). Otomatik kadraj, sürükleyerek döndürme, sürükleme yoksa yavaş dönüş (Azaltılmış hareket açıkken dönmez). |

- **Gerçek model:** Edge, oyundaki canlı kahraman Animator'unun kopyasıdır (`Hero.fbx`, mevcut malzemeler). Silah, oyunun kendi `HeroWeaponSocket.Refresh` yoluyla takılır. Demirci ve Dükkân silahı `WeaponVisualCatalogSO` modelidir. İkiz silahlarda ana ve yan parça birlikte gelir.
- **Aday silah gerçek kuşanmayı değiştirmez:** kopyanın soketinde `combat = null` ayarlıdır. Yakalamada `ui:adayKusanmaDegistirmez` denetimi geçti: aday İkiz Kıymık önizlemede, elde hâlâ Starting Weapon, kayıttaki `equippedWeaponName` aynı.
- **Nihai modelle değişim:** `UIPreviewSources.HeroModelOverride` / `WeaponModelOverride` kancaları. Nihai prefab gelince tek satırla bağlanır; ekran kodu değişmez.
- **Temizlik:** panel kapanınca (`OnDisable` / `OnDestroy`) kamera, ışıklar, model ve RenderTexture yok edilir. Yakalamada `ui:kaynaklarBirakildi` geçti: açıkken 2 önizleme vardı, kapanınca 0 kaldı.
- **Bağlandığı yerler:** Envanter Silahlar ve İstatistikler (Edge + kuşanılan ya da aday silah), Demirci (örs üzerinde silah), Dükkân silah sekmesi (vitrin).

## 2. UI-03 eksikleri ve konsept yerleşimi

Ortak kabuk `AtelierKit.BuildShell(..., AtelierColumns)` artık konseptlerdeki üç sütunu kurar: başlık, ortada sekmeler, sağda kese; altında sahne | liste | ayrıntı. Eski iki sütunlu kabuk kaldırıldı.

- **Dükkân (05/06):**
  - Sekmeler Malzemeler / Silahlar / Sat.
  - Solda vitrin: malzemenin büyük ikonu ya da 3B silah. Altında kantar (konseptteki satıcı görseli yerine bilinçli seçim; terazi alışverişin dengesini gösterir).
  - Ortada tezgâh, sağda ayrıntı, işlem ve karşılaştırma.
  - **Seçili ve kuşanılan ayrı:** satır rozetleri SEÇİLİ (mor), KUŞANILMIŞ (camgöbeği), SENDE (soluk). Karşılaştırma etiketleri "seçili: X" ve "kuşanılmış: Y". Seçim kenarı geçici, rozet kalıcı durumdur.
- **Demirci (07/08/09):**
  - Sekmeler Döv / Uyandır / Yemin. Açılış sekmesi silahın gerçek sonraki adımından gelir: seviye sınırındaki silah Uyandır'da açılır, yanlış sekmede açıklama gösterilir.
  - Solda sahip olunan silahlar, ortada örs üzerinde 3B silah ve kırık hat.
  - Sağda ad, "+1 → +2", sonraki değerler, bedel, olasılık dökümü (temel + taş = nihai) ve eylem.
  - **Taş ve malzeme satırlarında P5 ikonları:** Tavlama Taşı adımlayıcısı, gereken malzemeler, Örs Parçası.
- **Envanter (10/11/12):**
  - Silahlar: canlı Edge ("Form", "Kuşanılmış / Aday", "sürükle · döndür"), KUŞANILMIŞ / ADAY rozetli raf, karşılaştırma radarı ve Kuşan.
  - Heybe: solda arama, sıralama ve gerçek kategori süzgeci; ortada ikon ızgarası; sağda büyük ikonlu ayrıntı.
  - İstatistikler: Edge, karakter tablosu ve hasar dökümü, Altı Mühür özeti (P12) ve Savaş Kimliği.
  - Eski çöp adam çizimi kaldırıldı. `BladeLength` / `SwingTicks` ölçüsü testler için korundu.
- **Altı Mühür (01):**
  - Mühür kartın sol yarısını doldurur: numara merkezde, P12 simgesi üst parçada.
  - Sağda ad, ayırıcı, Seviye x / 25, ağaç renginde ◆ Beceri Puanı, Uzmanlaşma etiketi ve değeri.
  - "Yeni erişim" ve "Kilitli" hap rozetleri; numara kutusu sol üstte; odakta altın kenar.
  - Altta tuş kapaklı ipucu şeridi.
- **Kutu dili:** atölye kutularındaki metal alt çerçeve, kısa kutularda kenarlarını metnin üstüne taşırıyordu. Kutular artık ince levha (obsidyen dolgu, soluk kenar); metal çerçeve sütunlarda kaldı.

## 3. P19 metal çentik karşılaştırması

- Orijinal `tempo_notch.png` yerinde duruyor. Aday `Resources/UI/TempoMeterV2/tempo_notch_p19.png` olarak eklendi (aynı tuval ve kırpma).
- `TempoMeterV2Layer.SetP19Notch(bool)` açık sayaçlarda anında değiştirir. Kayda yazılmaz, varsayılan eski çentik.
- Developer Mode > UI Kabul > "Eski ↔ yeni" ile elle karşılaştırılır.
- Galeride `15_p19_eski`, `16_p19_yeni` ve 3× büyütülmüş `18_p19_eski_yeni_yakin`.
- Kalıcı seçim kullanıcı kararıdır.

## 4. Görsel kabul ortamı

- **Developer Mode "UI Kabul" kategorisi** (`DevUIAcceptanceCategory` + `UIAcceptanceKit`):
  - Test oturumunda tek düğmeyle kabul profili kurar:
    - 24.000 altın, her eşyadan ×9;
    - bugünkü silah rafı dışındaki silahlar, rafta satın alınabilir adaylar kalır;
    - bir silah seviye sınırında;
    - dört ağaçta Skill XP.
  - Her ekranı gerçek `Open` yoluyla açar: Dükkân ×2, Demirci ×3, Envanter ×3, Altı Mühür ve Perk Ağacı.
  - Profil değiştiren her adım `DevSession.Mutable` kapısından geçer; gerçek kayda yazan yol yoktur.
- **Toplu yakalama** (`-tbUI03B`, `AstralGameplayPlaytest.UI03B.cs`):
  - İzole kopyada çalışır; kayıt klasörü ayrıdır. Üstüne Developer Mode bağımsız test profili gelir.
  - Ekranlar aynı kit ile açılır. HUD kareleri oyun görüntüsü ile ekran tuvallerinin bindirmesidir.
  - Son koşu: **33/33 denetim, 70 sn.** Gerçek kayıt parmak izi değişmedi (`ui:gercekKayitDokunulmadi`).

Galeri `Docs/design/ui-03b-galeri/`:

| No | Görüntüler |
|---|---|
| 01–03 | Duraklatma, Ayarlar, Kontroller |
| 04–05 | Altı Mühür, Perk Ağacı |
| 06–07 | Dükkân malzeme, Dükkân silah |
| 08–10 | Demirci Döv, Uyandır, Yemin |
| 11–13 | Envanter Silahlar, Heybe, İstatistikler |
| 14 | Normal HUD |
| 15–16, 18 | P19 eski, yeni ve yakın karşılaştırma |
| 17 | Boss HUD |

**Konsept ve uygulama yan yana** (12 sayfa): `Docs/UIReferences/karsilastirma/ui03b/`. Bunlar yereldir, git dışıdır; konseptler depoya girmesin diye.

## 5. Eksikler ve doğrulanmayanlar

- **"Gerçek form":**
  - Kahramanın İnsan ve İblis için ayrı bir modeli ya da malzeme takımı yok. Önizleme canlı görünümün kopyasıdır.
  - Form, kenar ışığının rengi (İnsan altın, İblis kızıl, Karma mor) ve "Form:" etiketiyle gösterilir.
  - Kabul profilinde form seçilmemiş, bu yüzden görüntülerde "Karma".
- **Katalog boşluğu:** `WeaponVisualCatalogSO` tür varsayılanı kapalı. Kaydı olmayan silahlar oyundaki eski kılıçla görünür; önizleme bunu durum metniyle söyler. Yeni model üretilmedi.
- **Fareyle döndürme ve gerçek ekran:**
  - Sürükleme kodu yazıldı ama batch kipinde fare yok, elle denenmedi.
  - Panel görüntüleri geçici kameraya çizilir; arkalarında oyun yok.
  - Developer Mode IMGUI kategorisinin kendisi görüntülenmedi.
- **Normal HUD karesi:** düşman oyuncuya vururken çekildi. Kırmızı hasar örtüsü ve oda çatlak efektleri karede; HUD yine de okunuyor. Boss karesi temiz.
- **Konseptten bilinçli sapmalar:**
  - Dükkânda satıcı görseli yerine kantar.
  - Heybe süzgeci konseptin sabit sekmeleri yerine gerçek eşya kategorilerinden gelir (Cevherler / Özler gibi kategoriler veride yok).
  - Perk Ağacı (02) bu turda yeniden düzenlenmedi.
- **Yakalama turları:** tek tur hedeflendi, üç koşu yapıldı.
  1. F8 koşuyu başlatmadı; HUD kareleri Hub'da kaldı.
  2. Tempo kademe geçiş efekti karedeydi; senaryo bitti işareti eksikti.
  3. Son koşu galeridir. Toplam yaklaşık 5 dakika.
- **Çalıştırılmayanlar:** `-tbMenus` ve diğer harness'ler, build, performans, elle Play. Derleme 0 hata, UIHarness 113/113.
- **Galeri boyutu:** 18 PNG, yaklaşık 16 MB.
