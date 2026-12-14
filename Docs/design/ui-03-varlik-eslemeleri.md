# UI-03 varlık eşlemeleri (P5 / P7 / P8 / P10 / P12)

Tarih: 2026-12-14 · Dal: `feature/combat-v3` · Durum: **Aday** (oyun içi görsel kabul kullanıcıda)

Kalıcı kimlikler kodda tek yerdedir: `Assets/_Project/Scripts/UI/Kit/UIIconIds.cs` (saf). Yükleme `UIIconCatalog.cs` ile yapılır. Dosya bulunmazsa `null` döner ve her ekran kendi yer tutucusunu çizer (prosedürel glif, baş harf ya da metin). Yeni bir ikon gelince kod değişmez; dosyayı doğru adla klasöre koymak yeterlidir.

- **Klasör:** `Assets/_Project/Resources/UI/Icons/<kimlik>.png`
- **Yükleme:** `Resources.Load<Texture2D>` ve `Sprite.Create`. Projedeki PNG'ler Multiple diliminde içe aktarılır; bu tuzak bu yöntemle aşılır.
- **Kaynak teslim:** `Docs/UIReferences/Production/UI03_Icons/` (git dışı). `Entegrasyon.json` dosyasındaki `files[*].sha256` değerleri doğrulandı. 87/87 ikon eşleşti ve kopyalandı.
- **P19 çentik alternatifi (`tempo_notch`):** İsteğe bağlıdır ve **aktarılmadı**. Özgün `UI/TempoMeterV2/tempo_notch.png` olduğu gibi duruyor. Değiştirilip değiştirilmeyeceği kullanıcının kararıdır.

| Paket | Adet | Kimlik kuralı | Gerçek veri kaynağı | Okunduğu yer |
|---|---|---|---|---|
| P5 Malzeme | 24 | `p5_item_<itemId>` (`UIIconIds.Item`, `Sanitize`) | `ItemSO.itemId` (`ScriptableObjects/Items/Item_*.asset`). Öncelik `ItemSO.icon` alanında, yoksa P5 dosyası. | Dükkân stok satırları (`ShopUI.OfferIcon`), Envanter → Heybe satırları ve ayrıntı (`StatsPanel`) |
| P7 Savaş eylemi | 5 + 1 | `p7_action_vurus / atilma / savusturma / carpisma / es`; Vurgu için `p7_action_vurgu` | `ComboNote` ve `ComboPatternTracker.OnAccent` | Ölçü kalıp kartlarının nota ikonları ve Vurgu parlaması (`OlcuNabizHUD`) |
| P8 Nabız jetonu | 11 | `p8_pulse_<PulseTokenId küçük harf>` | `PulseTokenId` (Es, Kivilcim, Yarik, Patlama, Kanatma, Yanki, Aclik, Nefes, Durus, Okuma, Sogukkanlilik) | Nabız halkaları (`OlcuNabizHUD`). Dosya yoksa metin glifi (`PulseTokens.Glyph`). |
| P10 Yemin | 40 | `p10_oath_<OathOption.id>` | 14 kit, 40 yemin (`WeaponKitCatalog`, 12 `*KitDef` ve iki eski `WeaponKitSO`) | Demirci → Yemin listesi: etkin, aday ve kilitli durumlar (`BlacksmithUI.RebuildOath`) |
| P12 Mühür | 6 | `p12_seal_<treeId>` (dash, parry, cadence, overdrive, human, demon) | `SkillTreeIds` | Altı Mühür seçici kartları (`SkillTreePanel`). Dosya yoksa `PerkGlyphFactory.Emblem`. |

## Kodsuz bekleyen kancalar

Bu yuvalar hazırdır ama bu turda dosyası yoktur ya da kullanılmamıştır.

- **P6 Silah ikonları:** `WeaponSO.icon` alanı Dükkân silah rafında ve Envanter'de okunur. Üretim yapılmadı.
- **P5 ikonu Demirci taş seçiminde:** taş satırı ikon göstermez. `AtelierKit.Chip(..., icon, initials)` bunu tek satırla sağlayabilir, ancak bu turda yapılmadı.
- **174 perk glifi:** prosedürel olarak kalır (`PerkGlyphFactory`). Ayrı bir ikon paketi beklenmiyor.

## Doğrulama

- `Tools/UIHarness`: P7 Es, P12 ve kimlik temizliği denetimleri geçti.
- `Entegrasyon.json` ile kimlik listesi karşılaştırıldı. Kod tarafından üretilen her kimliğin bir dosyası var. Yemin kimlikleri `*KitDef` sabitleriyle örnek olarak denetlendi (`AnneninKilici`, `BabaninBoynuzu`, `dagger`, `sword`).
- Oyun içinde ikonların gerçek boyda okunabilirliği **denetlenmedi**: Unity Play açılmadı. Bu, kullanıcının elle kabulüne kalıyor.
