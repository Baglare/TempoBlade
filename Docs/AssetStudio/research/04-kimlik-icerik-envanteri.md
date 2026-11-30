# 04 · Kimlik ve İçerik Envanteri (Art Bible kapsamı)

Tarih: 2026-11-30 · Dal: `feature/combat-v3` · Yöntem: salt okunur kaynak okuma (Docs, ScriptableObject YAML, C# sabitleri, Avenox notları, iki Astral Fracture konsepti görsel olarak incelendi). Unity açılmadı, kod çalıştırılmadı.

Etiketler: **DOĞRULANDI** = dosyada/kodda okundu (yol + satır/sembol verildi). **VARSAYIM** = çıkarım veya görsel yorum. **[K]** = kullanıcı kararı (kaynakta "kullanıcı" diye işaretli). **[A]** = asistan önerisi / asistanın verdiği karar.

Kısaltmalar: `SO` = `Assets/_Project/ScriptableObjects/`, `SC` = `Assets/_Project/Scripts/`, `KN` = `C:/AvenoxBrain/knowledge/concepts/`.

---

## 0. En önemli 10 bulgu (karar için)

1. **Astral Fracture hiçbir yerde kayıtlı bir karar değil**: yalnız `Docs/ArtBible/AstralFracture/README.md` (git'te izlenmiyor, `?? Docs/ArtBible/`) "kullanıcının onayladığı sanat yönü" diyor. Avenox notlarında, `Docs/DECISIONS.md`'de, `CLAUDE.md`'de "Astral" geçmiyor; `CLAUDE.md` "Sanat yönü" bölümü hâlâ eski yönü (dark fantasy × cyber-glitch) resmî sayıyor. DOĞRULANDI.
2. **Eski yönün tüm kod sabitleri canlı**: 5 renkli palet `SC/UI/Theme/TempoUITheme.cs:15-20`, sayaç `SC/UI/TempoBladeMeterUI.cs:38-45`, kahraman malzemeleri `SC/Editor/HeroModelSetup.cs:36-53`, tempo emisyonu `SC/VFX/Visual3D/TempoEmissionDriver.cs:22-27`, neon/glitch katmanı `Docs/design/neon-tempo.md`. Astral Fracture bunları "yeniden yorumlamalı", sıfırdan değiştirmemeli.
3. **Kızıl kuralı çatışması**: TEMEL BLOK "Crimson = danger only, never decorative" (`Docs/art/claude_design_promptlari.md:77`). Ama kod T3 kahraman emisyonunu kızıla çeviriyor (`TempoEmissionDriver.cs:25`), İblis sayaç halkası kızıl (`TempoBladeMeterUI.cs:369`), İblis skill ağacı `#DC2646` (`PerkGlyphFactory.cs:37`); Astral konseptlerinde (03, 05) bordo/magenta bayraklar ve yapraklar dekoratif kullanılıyor (VARSAYIM: görsel yorum).
4. **Boynuz sorunu**: Hikâyenin taşıyıcı görsel motifi boynuz ("Boynuzu kır"). Astral 03/05 konseptlerinde kahramanda görünür boynuz yok, kukuleta/beyaz saç var (VARSAYIM: görsel yorum). README "07 belirli bir bossun kesin tasarımı değildir" diyor; kahraman için böyle bir uyarı yok.
5. **Nadirlik renkleri iki yerde farklı**: `ShopUI.RarityColor` (`SC/UI/ShopUI.cs:545-555`) Efsanevi = altın `#FFD600`, Mitik = `#EF4444`; `LootPopup.ColorFor` (`SC/Progression/Loot/LootPopup.cs:34-44`) Efsanevi = `#EF4444`, Mitik = kızıl+beyaz %40. Kullanıcı onaylı bir nadirlik paleti yok.
6. **Düşman taraf dağılımı çelişkili kayıtlı**: `KN/tempoblade-hikaye-ve-gorsel-kimlik.md:29` "Onaylanmadı"; `KN/tempoblade-proje-durumu.md:160` "düşman dağılımı kullanıcı tarafından uygun bulundu". Kod `EnemySO.faction` olarak uygulamış (bkz. §3).
7. **Bütün bosslar tek model**: 6 boss/rota-boss verisi `Enemy_Boss.prefab` → `GreatDemon.fbx` kullanıyor (DOĞRULANDI, prefab guid eşlemesi). Heroine, Demon King, iki "Reddedilen Yarı" için model yok.
8. **Silah içeriği çok ince**: 3 `WeaponSO` (`Weapon_Starter`=Sword, `Weapon_Dagger`=DualBlades, `Weapon_Test`=Greatsword) + 2 kit. 8 türün 5'i için asset yok; kılıç modeli kahraman FBX'ine gömülü (`Hero_Blade` malzemesi). Kod 9. bir tür (`DemonHand` "İblis Eli") barındırıyor, Bible'da yok.
9. **Kamera ifadesi eskidi**: TEMEL BLOK "orthographic 45°/35°" (`claude_design_promptlari.md:66`); güncel varsayılan `IsoStage` tek **perspektif** kamera (`CLAUDE.md` mimari, `SC/VFX/Visual3D/IsoStage.cs`). 3D sanat ölçü/okunurluk kuralları perspektife göre yeniden yazılmalı.
10. **Başkalaşım = fiziksel beden değişimi** kararı (onaylı tasarım belgesi) Art Bible için en ağır model/rig kalemi: ortak iskelet + kemik zırh/pençe/gölge damar parçaları + hitbox eşleşmesi. Şu an yalnız ilkel küp/kapsül yer tutucu (`SC/VFX/Visual3D/HeroMutationPlaceholder.cs`).

---

## 1. Hikâye/dünya ve görsel kimlik kararları

### 1.1 Hikâye özeti — [K] 2026-11-26 (kaynak: `KN/tempoblade-hikaye-ve-gorsel-kimlik.md:10-20`)
- Kahraman yarı insan yarı iblis. Anne **Heroine** (efsanevi kahraman), baba **Demon King** (halkını koruyan hükümdar, canavar değil).
- Anne, partinin bütün şeytan soyunu (siviller, çocuklar) yok etmek istediğini görüp taraf değiştirdi; ikisi partiyi öldürdü. Çocuk doğdu; baba onu varis/silah istedi, anne reddedip insan krallığına kaçırdı ve gizledi.
- Kahraman boynuzları yüzünden dışlandı, avlandı; avare oldu, hem insan hem şeytan avladı.
- Form seçimi büyük şeytan bossunu tek başına yenerken: **İnsan** = herkesin önünde boynuzlarını kırar, şartlı kabul; **İblis** = dönüşüm paniğe yol açar, kendini savunurken katliam ("kanlı kopuş, sadizm değil").
- [K] 2026-11-27 rota kararları (`KN/...gorsel-kimlik.md:22-26`, `Docs/DECISIONS.md` 2026-11-27): seçilmiş kayıtta büyük şeytan "yankı" olarak döner; ebeveyn bossundan sonra **ikinci seçim** (diğerini öldür/bırak); son boss = kahramanın **öbür formu** (zaman durur); rota başına 3 oda + boss.
- Duygusal çekirdek: aidiyet, ihanet, silaha dönüştürülmek (`claude_design_promptlari.md:37`).
- [A] Hikâye metinleri (4 son, replikler) asistan taslağı: `KN/...gorsel-kimlik.md:40`, `Docs/design/boss-saldirilari.md:41-45`.

### 1.2 Görsel kimlik — kullanıcı onaylı
| Karar | Tarih | Kaynak | Durum |
|---|---|---|---|
| Dark fantasy + cyber-glitch; esin Arcane/Jinx neon-kaotik tekinsizlik | 2026-11-26 [K beyanı] | `KN/...gorsel-kimlik.md:43` | Astral Fracture ile yerinden edildi mi belirsiz (bkz. §8) |
| Palet `#0A0A0A #292929 #8B5CF6 #22D3EE #EF4444` ve anlamları | 2026-11-26 [K] | `KN/...gorsel-kimlik.md:44`; `claude_design_promptlari.md:47-54` | Kodda canlı |
| Tempo 0 İnsan (baskılanmış, renksiz) → T3 İblis (boynuz, parlayan göz, sadistik gülüş, kontrollü delilik) | 2026-11-26 [K] | `KN/...gorsel-kimlik.md:45` | Canlı |
| Yüksek tempoda düşman neon glitch **X gözler** | 2026-11-26 [K] | `KN/...gorsel-kimlik.md:46` | Kodda yok (VARSAYIM: `TempoNeonCharacters` kabuk var, X göz bulunmadı) |
| Claude Design stil panosu (5 artboard) | 2026-11-26 [K onay] | `KN/...gorsel-kimlik.md:49`; `claude_design_promptlari.md:84` `[x]` | Onaylı |
| Kılıç biçimli tempo sayacı + savaş HUD | 2026-11-26 [K onay; sayaç fikri kullanıcının eskizi] | `KN/...gorsel-kimlik.md:50-51` | Kodda (`TempoBladeMeterUI`) |
| Ekranlar: ana menü, form seçimi, duraklatma, mağaza, demirci, skill ağacı, run özeti | 2026-11-26 [K onay] | `KN/...gorsel-kimlik.md:52`; `claude_design_promptlari.md:241` | Onaylı tuval |
| 19 ikonluk set | 2026-11-26 [K onay] | `claude_design_promptlari.md:257` | Perk ikonları yok |
| 2.5D yöntemi A: canlı 3D model + sabit izometrik kamera, oynanış 2D | 2026-11-26 [K] | `KN/...gorsel-kimlik.md:55-59` | Uygulandı; kamera sonradan perspektif `IsoStage` |
| Konsept seçimleri (01 B, 02 İnsan A + Şeytan B, … 11 A) ve final 15 görsel | 2026-11-26 [K seçim] | `KN/...gorsel-kimlik.md:53`; `Docs/art/konseptler/*.png` (commit 151737c) | Eski yönün referansları |
| Skill Tree "Kırık Mühür + Yaşayan Damarlar"; İnsan gümüş/fildişi düzenli onarım, İblis kızıl/obsidyen çatlak | 2026-11-28 (onaylı v1.1) | `Docs/design/combat-v3-tasarim.md:708-718`; `skill-tree-ve-combat-overhaul-v1.1.md:394` | Kodda (`SC/UI/SkillTree/Seal*.cs`) |
| Skill Tree klasik takımyıldızı DEĞİL | 2026-11-28 [K] | `game-design-bible-v1.0.md:529` | |
| Başkalaşım gerçek beden değişimi, VFX ile ikame edilmez | onaylı | `skill-tree-ve-combat-overhaul-v1.1.md:715` | Yer tutucu |
| Modüler silah (gömülü kılıç ayrılır, socket/Grip Profile) | "kullanıcı özellikle istedi" | `combat-v3-tasarim.md:273` | Yapılmadı |
| **Astral Fracture** (karanlık asil astral gotik, obsidyen/koyu metal, seçici mor/camgöbeği, olay temelli glitch, kırmızı kritik tehdit) | tarih YOK | `Docs/ArtBible/AstralFracture/README.md` | Tek kaynak; git'te izlenmiyor |

### 1.3 Asistan önerileri / asistan kararları (onay kaydı yok veya "öneri")
- TEMEL BLOK'un ölçüleri (kahraman 1,8 m; küçük düşman 1,4–1,7; ağır 2,2–2,6; boss 3–6 m; 1×1 zemin, 2 m modül, 3 m duvar; ekranda ~96 px okunurluk) — `claude_design_promptlari.md:65-72`. Prompt setinin parçası; ayrı onay kaydı yok. VARSAYIM: kullanıcı prompt setini kullandığı için örtük kabul.
- Düşman insan/şeytan dağılımı ve "Demon Soldier" (bkz. bulgu 6).
- Sayaç kademe kuralları ayrıntısı (T2 boynuz+şimşek, T3 kanat+kızıl damar) "kural önerisi" olarak yazıldı, sonra HUD onaylandı — `KN/...gorsel-kimlik.md:51`.
- 2.5D arena kiti ve hub yapıları (asistan kararı, "kullanıcı yöntemi bıraktı") — `KN/tempoblade-proje-durumu.md:132`; `Docs/design/varliklar-2-5d.md`.
- Kahraman paleti orta tonlara çekildi — `KN/tempoblade-gorsel-yenileme-20261127.md:30`.
- Ayna/son boss "iki seçenek: glitch-ters kopya veya öbür form" — `claude_design_promptlari.md:178-180`; kullanıcı 2026-11-27'de "öbür form" dedi.

---

## 2. Formlar, Tempo, Başkalaşım

### 2.1 Form durumları — DOĞRULANDI
- Kod: `TempoBladeForm {None, Human, Demon}` + `HeroFormState` (`SC/Core/HeroForm.cs`), kayıt `SaveData.heroForm`. Kaynak: `Docs/design/form-sistemi.md:26-32, 101`.
- **Karma (None)**: seçim öncesi; tempo yükseldikçe görünüş iblisleşir.
- **İnsan "Kırık Boynuz" / Hâkimiyet**: ritim vuruşu, Adım dash, geniş Parry + riposte, kontrollü. **İblis "Kana Teslim" / Açlık**: sonsuz hızlanan zincir, can çalma, Gölge Atılması, Parry yerine **Kanlı Kabul**, Kanlı Duruş, Clash ana araç. (`form-sistemi.md:36-46`; V3 tablo `combat-v3-tasarim.md:199-218`.)
- UI metinleri: form seçim ekranı **"Boynuzu kır"** (İnsan → Demon King rotası) / **"Kanına teslim ol"** (İblis → Heroine rotası), geri alınamaz uyarısı — onaylı tuval (`KN/...gorsel-kimlik.md:52`; `form-sistemi.md:82`). Kodda `SC/UI/FormChoiceUI.cs` düz uGUI; "görsel cila sonra" (`form-sistemi.md:120`).
- İki kalp: seçilen kalp baskın, reddedilen mühürlenir, ebeveyn bossundan sonra yeniden açılır (`game-design-bible-v1.0.md:288-293`). Görsel karşılığı tanımlı değil.
- Form değiştirme eşyası **Çatlak Ayna** (600 altın) kodda var (`form-sistemi.md:114`).

### 2.2 Görsel formun tanımlı olanları
| Öğe | Tanım | Kaynak |
|---|---|---|
| Rota sonrası kahraman (İnsan) | Kırık, sargılı boynuz kökleri; krallık zırh parçaları, gönülsüz taç rozeti; iblis ışıltısı yalnız bıçakta | `claude_design_promptlari.md:113-116`; konsept `02-kahraman-rotalar.png` (İnsan A) |
| Rota sonrası kahraman (İblis) | Büyük boynuzlar, iblis işaretleri, yırtık palto, sürekli mor/camgöbeği sızıntı, kan lekesi, perili ifade (trajedi) | `claude_design_promptlari.md:117-119`; `02` (Şeytan B) |
| Sayaç formu | İnsan: kırık sargılı boynuz, gümüş koruma `#C9CED6`, yalnız cyan, kanat yok, kızıl yok. İblis: boynuz+kanat hep açık, kızıl halka, T3'te kızıla akan bıçak | `TempoBladeMeterUI.cs:316-386`; `claude_design_promptlari.md:248-251` |
| Kahraman model malzemeleri | 18 malzeme; parlayan yuvalar `Hero_Horn #8B5CF6`, `Hero_Blade #22D3EE`, `Hero_Trim`, `Hero_Eye #22D3EE`; diğerleri `Hero_Coat #4A4763`, `TB_Pirinc #D9A441`, `TB_Obsidyen #3B2A6E`, `TB_Kenar #C3CBE0` vb. | `SC/Editor/HeroModelSetup.cs:36-53` |
| Kaynak model | `ArtSource/Hero/hero_esik.blend` → `Art/Models/Hero/Hero.fbx` (44.306 üçgen, 23 mesh, 52 kemik, Mixamo iskeleti) | `KN/tempoblade-gorsel-yenileme-20261127.md:29-31` |

**Açık**: rota sonrası iki kahraman varyantı **modelde yok** (tek `Hero.fbx`); form yalnız sayaçta ve emisyonda görülüyor. Kanlı Kabul animasyonu yok (`form-sistemi.md:119`). İblis rotasında "kan lekesi" ile kızıl kuralının ilişkisi tanımsız.

### 2.3 Tempo T0–T3 (+T4) — DOĞRULANDI
- Eşikler 40/70/90 → T1/T2/T3 (`SC/Managers/TempoManager.cs:9`, `CLAUDE.md`); **T4** eşik değil, T3 üstünde yalnız Taşkın ustalığının geçici durumu (`TempoManager.cs:74-86`).
- Kahraman görsel kuralı (TEMEL BLOK `claude_design_promptlari.md:56-63`): T0 gri, boynuz gizli/sönük, yorgun göz; T1 ilk cyan çatlaklar; T2 mor enerji, boynuz parlar, göz yanar; T3 boynuz tam, sadistik gülüş, neon her yerde, **kızıl yalnız göz ve bıçak izinde**.
- Kod gerçeği: emisyon T0 koyu gri → T1 cyan ×2 → T2 mor ×3 → **T3 kızıl ×4** → T4 turuncu ×6 nabız (`TempoEmissionDriver.cs:22-27, 105-108`) → TEMEL BLOK ile çelişir.
- Ekran neon yoğunluğu 0 / 0.10 / 0.35 / 0.70 / 1.00; kademe renkleri T0 gri-mor, T1 cyan/mor, T2 mor/cyan, **T3 kızıl/mor** (`Docs/design/neon-tempo.md:11-19`). Post-process (bloom, CA, vignette, lens distortion, grain) yalnız oynanışta; oyuncu ayarı `NeonEffects` 0..1, strobe yok (`neon-tempo.md:26, 44-46`).
- `SO/TempoVisuals/DefaultTempoVisual.asset`: T2/T3'te `enemyScaleMultiplier` 0.8 / 0.5 ve oyuncu tint'leri (eski sprite dönemi; VARSAYIM: `TempoVisualSkin` ölçek vurgusu hâlâ okuyor, `KN/...gorsel-yenileme:20`).
- V3 kademe hedefleri: T3 "formun belirgin zirve kimliği ve **Fracture müziği**" (`combat-v3-tasarim.md:235`) — "Fracture" adı Astral Fracture ile bağlantılı olabilir (VARSAYIM).

### 2.4 Başkalaşım (İblis ağacı I22–I29)
- Tanım: "karakter bedeni fiziksel olarak değişir"; üç aile: **Kemik Kabuk** (kemiksi zırh, Kanlı Kabul/Clash ağırlığı), **Yırtıcı Uzuvlar** (kollar dönüşür, gerçek erişim artışı), **Gölge Damarları** (beden kısmen gölge, hareket); ustalık **İlkel İblis** (geçici ileri dönüşüm + ikinci ailenin sınırlı izi). Yan: Boynuzların Sezgisi, Kemik Yenilenmesi, Gölgenin Hatırası. (`skill-tree-ve-combat-overhaul-v1.1.md:243, 268-279`; `combat-v3-tasarim.md:555-562`.)
- Onaylı yaklaşım: aynı temel iskelet + ek kemik zırh/model parçası, uzuv varyasyonları, malzeme; histerezis ve minimum geçiş süresi; erişim değişirse hitbox/socket/temas eşleşir; T4 ile birbirini beslemez (`skill-tree...v1.1.md:715`; `combat-v3-tasarim.md:286, 310`).
- Kod: `SC/VFX/Visual3D/HeroMutationPlaceholder.cs` — 4 evre (0/0.75/1/1.25 ölçek), Kemik Kabuk = göğüs+omuz küpleri `#EBE0C7`-ish, Pençe = sağ el küpü kızıl emisyon (`:53`), Damar = önkol/baldır kapsülleri mor emisyon. "Asıl beden işi sanat dalgasına kalır" (`combat-overhaul-dalgasi-2.md:93, 137`).
- **Açık**: dönüşüm eşikleri, baskın/ikincil hesabı, görsel model ayrıntıları (`skill-tree...v1.1.md:279`); "Başkalaşım" ile rota sonrası "İblis formu" görünüşünün ve T3 iblisleşmesinin nasıl üst üste bineceği tanımsız (üç ayrı dönüşüm ekseni: Tempo, Form, Başkalaşım).

---

## 3. Düşman, elit ve boss envanteri

### 3.1 Normal düşmanlar (`SO/Enemies/Normal/`) — DOĞRULANDI
`faction`: 1 = Human, 2 = Demon (`SC/ScriptableObjects_Data/EnemySO.cs:65-70`). Model eşlemesi prefab guid'lerinden.

| SO | enemyName | Taraf | Can/Hasar/Hız | Prefab → 3D model | Claude Design adı (prompt) | Rol (V3 arketip) | Boyut sınıfı (VARSAYIM, TEMEL BLOK'a göre) | routeCounterpart |
|---|---|---|---|---|---|---|---|---|
| Enemy_Melee | Melee Enemy | İnsan | 100/15/3.5 | Footman.fbx | Kingdom Footman (balta+yuvarlak kalkan) | Kalabalığın temel askeri, düşük denge | küçük-orta | Assassin |
| Enemy_Duelist | Duelist Enemy | İnsan | 145/18/4.5 | Duelist.fbx | Duelist Knight | Sahte hamle, Parry, inisiyatif | orta | Dasher |
| Enemy_Deadeye | Deadeye Enemy | İnsan | 85/22/3.5 | Marksman.fbx | Bounty Marksman (ağır arbalet) | Nişanlı uyarılı atış | orta | Caster |
| Enemy_Trapper | Trapper Enemy | İnsan | 100/10/3.5 | Trapper.fbx | Monster Trapper (ağ, zincir, kemerde boynuz kupaları) | Tuzak, alan kısıtı | orta | Resonator |
| Enemy_Warden | Warden Enemy | İnsan | 130/10/3.5 | Paladin.fbx | Shield Paladin (kule kalkanı) | Yönlü kalkan, müttefik koruma | ağır | — |
| Enemy_WardenLinker | Warden Linker Enemy | İnsan | 85/10/3.5 | Inquisitor.fbx | Chain Inquisitor (kutsal zincir, buhurdan) | Koruyucu bağ, sınırlı çağırma | orta | — |
| Enemy_Berserker | "Vahşi" | İnsan | 150/16/3.8 | Footman varyantı (`CombatOverhaulSetup.cs:11-12`) | — | Fiziksel momentum, zırhlı karşılık | ağır? | — |
| Enemy_Caster | Caster Enemy | Şeytan | 95/22/4.0 | Warlock.fbx | Demon Warlock (mor küre, neon rünlü cüppe) | Mermi/alan | orta | Deadeye |
| Enemy_Kamikaze | Kamikaze Enemy | Şeytan | 70/10/4.2 | Imp.fbx | Volatile Imp (kararsız parlayan çekirdek) | Fitil, alan tehdidi | küçük | Melee |
| Enemy_Assassin | Assassin Enemy | Şeytan | 60/10/3.5 | Shade.fbx | Shade Assassin (yarı görünmez glitch kontur) | Gizli atılma, refleks sınavı | küçük-orta | Melee |
| Enemy_Dasher | Dasher Enemy | Şeytan | 70/15/3.5 | Skirmisher.fbx | Horned Skirmisher (cyan kırık atar) | Görünür sıyrılma | orta | Duelist |
| Enemy_Resonator | Resonator Enemy | Şeytan | 80/10/3.5 | Chanter.fbx | Resonance Chanter (ritmik dalga) | Destek/güçlendirme | orta | Trapper |
| Enemy_Colossus | "Dev" | Şeytan | 320/22/2.4 | GreatDemon varyantı, boss ölçeğinin ×0.72 (`CombatOverhaulSetup.cs:35`) | — | Anatomi, bölgesel zırh, uzuv saldırısı | dev (boss altı) | — |
| Enemy_Dummy | Dummy Enemy | — | 1000/0/0 | Enemy_Dummy (3D model yok) | — | Eğitim kuklası | — | — |
| Enemy_Boss | "The Tempo Warden" (eski ad) | Şeytan | 500/45/6 | GreatDemon.fbx (ölçek 1.3, `EnemyModelSetup.cs:175-176`) | The Great Demon | Büyük Şeytan bossu | boss 5 m (prompt) | — |

- Roller: `combat-v3-tasarim.md:150-164` (13 arketip; "Hiçbir mevcut arketip kaldırılmaz"; "Berserker ve Colossus'un mevcut yer tutucuları bitmiş asset değildir" `:166`).
- 12 düşman modeli (`Art/Models/Enemies/*.fbx`) ve tek ortak Animator; Berserker ve Colossus kendi modeline sahip değil. **Demon Soldier** (obsidyen zırhlı disiplinli iblis askeri, prompt `claude_design_promptlari.md:151-152`) yapılmadı, SO'su yok (`form-sistemi.md:107`).
- Asimetri: İnsan tarafı 7 (Berserker dahil), Şeytan tarafı 6 (Colossus dahil) + eksik Demon Soldier. Warden/WardenLinker/Berserker/Colossus için karşılık (routeCounterpart) yok.
- Görsel kural (TEMEL BLOK): insan = neon yok, çelik/deri/soluk sancak/mum ışığı; şeytan = mor/cyan neon, obsidyen, boynuz, kemik (`claude_design_promptlari.md:53-54, 78`). Ölüm: insan çöker/toz, iblis mor/cyan glitch kırıklarına dağılır (prompt `:236`; `DeathSlice` kodda kesik ölümü).
- Düşman uyarı dili: renk tek kanal değil; "normal saldırıya sürekli aynı kırmızı daire ana çözüm değil" (`combat-v3-tasarim.md:185`). Boss yer işareti: kızıl = parry'lenemez, mor = normal (`boss-saldirilari.md:9`).

### 3.2 Elitler (`SO/Enemies/Elite/*_Default.asset`, `EliteProfileSO`) — DOĞRULANDI
11 elit profil; hepsi can ×1.25. `eliteMechanicType` (enum `SC/ScriptableObjects_Data/EliteProfileSO.cs`):

| Elit | Mekanik (enum) | Mekanik renk (asset) |
|---|---|---|
| Caster | CasterBurstOrb (1) — parçalanan küre | turuncu `(1,.45,.15)` |
| Melee | MeleeRendCombo (2) — 3'lü yarma | — |
| Dasher | DasherFalseExit (3) — sahte çıkış | — |
| Assassin | AssassinShadowEcho (4) — gölge yankısı | yankı mor `(.75,.4,1)`, gerçek beden sarı |
| Trapper | TrapperTetherTrap (5) — bağ tuzağı | turuncu |
| Duelist | DuelistGuardDebt (6) — gard borcu | kızıl `(1,.2,.18)` |
| Deadeye | DeadeyeEchoLine (7) — yankı çizgisi | turuncu |
| Kamikaze | KamikazeUnstableCore (8) | turuncu-kızıl |
| Warden | WardenLivingDefenceWall (9) — yaşayan duvar | cyan `(.35,.95,1)` |
| Resonator | ResonatorCrescendo (10) | pembe `(1,.35,.8)` |
| WardenLinker | WardenLinkerMultipleLink (11) | yeşil-cyan `(.35,1,.8)` |

- Ortak `eliteCueColor` = **turuncu** `(1, 0.55, 0.15)` (Caster `(1,.45,.1)`) — paletin dışında. `eliteVfxPrefab` hepsinde boş.
- Prompt tanımı (eski yön): elit = kalıcı glitch aurası, mor/cyan kromatik kayma, X gözler hep açık, çatlak enerji halesi, siluet +%10; insan eliti "iblis enerjisiyle bozulmuş, krallık bunu kullanıyor" (`claude_design_promptlari.md:156-164`). Kodda yok.
- V3: "Görünüm, ses ve hamleler elit kimliğini ayırt ettirir" (`combat-v3-tasarim.md:183`). Berserker/Colossus elit profili yok.

### 3.3 Bosslar (`SO/Bosses/` = `BossProfileSO`; `SO/Enemies/Route/` = `EnemySO`) — DOĞRULANDI
| Boss | EnemySO (can/hasar) | Profil | Taraf | Kimlik | Faz 1 → Faz 2 (`boss-saldirilari.md:32-39`) | Oda | Prompt görsel (`claude_design_promptlari.md:169-180`) |
|---|---|---|---|---|---|---|---|
| Büyük Şeytan | Enemy_Boss 500/45 | Boss_BuyukSeytan | Şeytan | Ham güç; form seçimi dövüşü | Kombo, atılma, kızıl yer vuruşu, Kamikaze çağırma → uzak: mermi halkası/yelpaze, sıçrayıp ezme | Room_Boss | 5 m kaba iblis, erimiş çatlaklar, kırık zincirler; F2 çatlaklar kızıl |
| Büyük Şeytanın Yankısı | Enemy_BossEcho 250/45 | Boss_Yanki | Şeytan | Anı, kısa ve hızlı | Kombo/atılma/yer → halka/yelpaze (bekleme ×0.7) | Room_BossEcho | — |
| Demon King | Enemy_DemonKing 800/54 | Boss_DemonKing | Şeytan | Halkını koruyan hükümdar | Gard, kombo, kızıl yer, Assassin/Caster çağırma, gecikmeli → yakın: yer, sıçrama, 4'lü zincir | Room_Boss_DemonKing "Şeytan Kalesi: Taht Salonu" | Asil, uzun, boynuz taç, gece göğü pelerini mor/cyan; F2 tam iblis formu |
| Heroine | Enemy_Heroine 700/51.75 | Boss_Heroine (F2 eşiği 0.5; replikler var) | İnsan | Eski kahraman, hızlı ve okuyan | 5'li zincir, gard, gecikmeli, atılma → 6'lı zincir, sıçrama, Duelist/Deadeye muhafızları | Room_Boss_Heroine "İnsan Krallığı: Saray" | Hırpalanmış gümüş zırh, kutsal kılıç, yaralı, koruyucu; F2 gizli iblis-dokunuşlu enerji |
| Reddedilen Yarı: İblis | Enemy_ShadowDemon 1000/58.5 | Boss_GolgeIblis | Şeytan | Ayna, İblis fiilleri (İnsan rotası sonu) | Zincir, gölge atılması, Kanlı Kabul, sıçrama, yankı kombosu | Room_Final_ShadowDemon "Durmuş Zaman" | Öbür form; donmuş kırıklar havada |
| Reddedilen Yarı: İnsan | Enemy_ShadowHuman 1000/54 | Boss_GolgeInsan | İnsan | Ayna, İnsan fiilleri (İblis rotası sonu) | Gard+riposte, gecikmeli, Adım, yankı | Room_Final_ShadowHuman "Durmuş Zaman" | aynı |

- Hepsi `Enemy_Boss.prefab` → `GreatDemon.fbx` (`boss-saldirilari.md:65`: "Bütün bosslar hâlâ aynı EnemyBoss prefab'ını, modelini ve animasyonlarını kullanıyor").
- V3 boss kimlik havuzu (atama açık): kılıç ustası, fiziksel hükümdar, çevik avcı, savaş büyücüsü, komutan, dev yaratık, Ayna Boss (`combat-v3-tasarim.md:189`). Repertuvar örneği 4–6 temel … 1–2 imza hamle (`:191`).
- Bible ek bosslar: **ilk mini boss** (Örs Parçası kaynağı), **Ayna Boss** (runlar arası öğrenen; son bossla aynı mı açık), bölge sonu boss havuzu (`game-design-bible-v1.0.md:339-344, 369-381, 459`). `MiniBossEncounterSO` sınıfı var, asset yok.
- Astral README: "07 belirli bir bossun kesin tasarımı değildir".

---

## 4. Silahlar

### 4.1 Türler
| Bible türü (`game-design-bible-v1.0.md:110-119`) | `WeaponType` enum (`SC/ScriptableObjects_Data/WeaponCombatDefinitions.cs:6-18`) | UI etiketi (`LootPopup.WeaponLabel` `:67-82`) | Aday silah adı (Bible, örnek) | Kimlik (V3 `combat-v3-tasarim.md:260-269`) | Tür malzemesi (Bible 4.3 / `SO/Items`) |
|---|---|---|---|---|---|
| Kılıç | Sword | Kılıç | Yetim Çelik (başlangıç adayı) | Denge | Kıvılcım Çeliği (`Item_kivilcim_celigi`) |
| Çift Hançer | DualBlades | **Hançer** | İğne / Kombo Hançeri | Fırsat, kısa erişim | Gölge Lifi |
| Katana | Katana | Katana | Diyapazon | Hassasiyet, kın çekişi | Yankı Camı |
| Büyük Kılıç | Greatsword | Büyük Kılıç | Kızıl Yük | Hükümranlık, uzun taahhüt | Kızıl Cevher |
| Tırpan | Scythe | Tırpan | Orak Gölge | Alan, kanca | Ruh İpliği |
| Mızrak | Spear | Mızrak | belirlenmedi | Mesafe | Delici Kristal |
| Savaş Çekici | WarHammer | Savaş Çekici | belirlenmedi | Yıkım, gard/denge | Yoğun Demir |
| Çift Kılıç | DualSwords | **İkiz Kılıç** | belirlenmedi | Akış | İkiz Öz |
| (Bible'da yok) | **DemonHand** | İblis Eli | — | "Ham Baskı / Vahşi" profilleri (`WeaponCombatDefinitions.cs:197-275`) | Ham Demir'e düşer (`ItemIds.cs:35`) |

Hikâye silahı adayları: **Annenin Kılıcı / Babanın Boynuzu** (kesin değil, `game-design-bible-v1.0.md:121`). Eski prompt geleceği: Horn-forged blade, Royal executioner's greatsword, Rift scythe, Glitch chakram (`claude_design_promptlari.md:222-225`; chakram hiçbir türe karşılık gelmiyor).

### 4.2 Tek tek silahlar (`SO/Weapons/`) — DOĞRULANDI
| SO | weaponName | Tür | range | Kit | Not |
|---|---|---|---|---|---|
| Weapon_Starter | "Starting Weapon" | Sword (1) | 0.95 | Kit_Sword_Rhythm (`sword_rhythm`: Akort "Akort", Ses "Yankı", aktif "Kanon", Mitik "Bitmeyen Ölçü", Yeminler "Söz Kesmem"/"Nakarat") | Bible adı "Yetim Çelik" henüz işlenmemiş |
| Weapon_Dagger | "Combo Dagger" | DualBlades (2) | 0.55 | Kit_Dagger_Seam (`dagger_seam`: "Dikiş", "Gergin İp", "Sök", "Mekik", Yeminler "Makas"/"Teyel") | |
| Weapon_Test | "Test Weapon" | Greatsword (3) | 1.0 | yok | Test |

- `WeaponSO` alanları: `weaponName`, `displayNameTr`, `icon` (Sprite), `weaponType`, `comboSteps`, `tempoIdentity`, `finisher`, `patterns`, `kit` (`SC/ScriptableObjects_Data/WeaponSO.cs:13-84`). **3D model/prefab alanı yok**; kılıç `Hero.fbx` içinde gömülü (`Hero_Blade`, `TB_BicakCelik`). İkonlar `Art/Assets/2D Pixel Art Icon/...Swords` piksel paketinden (guid `6eb16e37...`) — Astral'a uymaz.
- Nadirlik silah SO'sunda değil, kayıtta (`WeaponProgressionEntry.rarity`, `SC/Progression/WeaponRarity.cs:2`).
- Kural (Astral'a da geçmeli): "her silahın T3'te parlayan enerji kanalı" (`claude_design_promptlari.md:219`); modüler socket/Grip Profile/iki el IK (`combat-v3-tasarim.md:273`).

---

## 5. Beş nadirlik

| # | Ad (kod) | Görünen | Silah katmanı | Seviye tavanı/tabanı | ShopUI rengi | LootPopup rengi |
|---|---|---|---|---|---|---|
| 0 | Normal | Normal | Çelik | +2 / 0 | `Text #E5E5E5` | `TextBright #F5F5F5` |
| 1 | Nadir | Nadir | Akort | +5 / 2 | Cyan `#22D3EE` | Cyan `#22D3EE` |
| 2 | Destansi | Destansı | Ses | +8 / 5 | VioletSoft `#A78BFA` | Violet `#8B5CF6` |
| 3 | Efsanevi | Efsanevi | Yemin | +11 / 8 | altın `(1,.84,0)` ≈ `#FFD600` | Crimson `#EF4444` |
| 4 | Mitik | Mitik | Açlık | +15 / 11 | Crimson `#EF4444` | Crimson→beyaz %40 ≈ `#F58F8F` |

Kaynaklar: `SC/Progression/WeaponRarity.cs:5-106` (silah), `SC/ScriptableObjects_Data/Items/ItemSO.cs:14-21` (eşya; aynı 5 ad), Bible `game-design-bible-v1.0.md:146-152, 208` (eşya, Nabız jetonu da 5 nadirlik). Renkler `ShopUI.cs:545-555`, `LootPopup.cs:34-44`.
- **Kullanıcı onaylı nadirlik renk/çerçeve dili YOK.** İki UI çelişiyor; ikisi de kızılı (tehlike rengi) nadirlik için kullanıyor → TEMEL BLOK kuralını ve Astral "kırmızı kritik tehdit" ilkesini ihlal ediyor.
- Demirci UI (`SC/UI/BlacksmithUI.cs`) nadirlik rengi sabiti tanımlamıyor (grep'te eşleşme yok; VARSAYIM: metin olarak gösteriyor).

---

## 6. UI/HUD tasarım dili ve 3D'ye kısıtlar

### 6.1 Claude Design kaynağı
- Tuval: `https://claude.ai/artifact/DqsddBWeAu8mF33Dsmgjiu` (özel; stil panosu, HUD, 8 ekran, ikonlar onaylı) — `claude_design_promptlari.md:241`; `KN/...gorsel-kimlik.md:49-52`. Genel ekran görüntüsü: `Docs/ArtBible/AstralFracture/08_existing_ui_overview.png` (README: 3D referansı değil).
- C:/AvenoxBrain içinde yerel kopyası bulunmadı; `Projects/ArtifactHub` içindeki `TempoBladeDemo.tsx` ilgisiz bir ritim mini-demosu. `Artifacts/AI-Oyun-Varliklari-2026-11-26/rapor.html` ayrı araştırma raporu (açılmadı).

### 6.2 Palet ve tokenlar (kodda) — DOĞRULANDI
- `TempoUITheme` (`SC/UI/Theme/TempoUITheme.cs:15-31`): Black `#0A0A0A`, Graphite `#292929`, Violet `#8B5CF6`, VioletSoft `#A78BFA`, Cyan `#22D3EE`, Crimson `#EF4444`; Panel `#0F0F0F`/`#121212`/`#161616`, Line `#232323`, Locked `#3A3A3A`; metin `#F5F5F5/#E5E5E5/#C4C4C4/#A3A3A3`.
- Sayaç ek renkleri (`TempoBladeMeterUI.cs:38-45, 330-385`): Steel `#5A5A5A`, Silver `#C9CED6`, Gold `#B8963E` (koruma), Dim `#3A3A3A`, BoltPurple `#6D5DF6`, İnsan T1 `#6FA8B4`, İblis T0 dolgu `#4A3A66`, madalyon zemini İblis `#3B1E66` / İnsan `#2E2E2E` / Karma `#2A1F45`, can şeridi yeşil `#4ADE80`, T4 sıcak turuncu `(1,.55,.25)`.
- Skill ağacı (`SC/UI/SkillTree/PerkGlyphFactory.cs:31-38`): Dash `#22D3EE`, Parry `#F2B544`, Cadence `#8B5CF6`, Overdrive `#EF4444`, İnsan `#E8E2D0` + gümüş `#C9CED6`, İblis `#DC2646`, Obsidyen `#120A0E`; vurgu sarısı `#FACC15` (`PerkNodeView.cs:78`).
- NPC diyalog göstergesi: altın = önemli, mavi = gündelik (`game-design-bible-v1.0.md:401-405`).

### 6.3 Tipografi ve ikon dili
- Fontlar: **Chakra Petch Bold** (Display, büyük harf, aralık 6), **Chakra Petch Medium** (Heading, büyük harf, aralık 3), **Inter** (Body) — `TempoUITheme.cs:39-101`; dosyalar `Assets/_Project/Resources/Fonts/` (OFL).
- Biçim: 8 px köşe yarıçaplı kutu/2 px çerçeve, yumuşak glow sprite (`TempoUITheme.cs:110-116`); glitch başlık (mor/cyan kayma, `TempoGlitchTitle.cs`); hover mor çerçeve, basınca cyan (`TempoButtonFX`).
- İkon dili (onaylı set): 1:1, 128 px okunur, ortak koyu çerçeve, boyalı, neon vurgu, yüksek kontrast; İnsan amblemi kırık boynuz, İblis amblemi yanan boynuz (`claude_design_promptlari.md:256-264`). Perk: 174 özgün illüstrasyon; Temel sade çerçeve, Yan elmas, Büyük illüstrasyon, Ustalık hareketli mühür (`combat-v3-tasarim.md:712`). Kodda perk glyph'leri prosedürel (`PerkGlyphFactory`, `PerkGlyphSeed`).

### 6.4 3D sanatın uyması gereken UI/okunurluk kısıtları
- HUD düşman uyarılarını bastırmamalı; oyuncu gözünü düşmandan ayırmamalı (`game-design-bible-v1.0.md:100, 278`).
- Renk tek bilgi kanalı değil; Parry/Clash/blok/Kabul farklı görünmeli (`combat-v3-tasarim.md:185, 293`).
- Kızıl = parry'lenemez/tehlike (`boss-saldirilari.md:9`); mor yer işareti = normal alan saldırısı → **3D zemin/çevrede baskın mor, mor telegraph'larla karışma riski** (Astral 05 konseptindeki mor zemin çatlakları; VARSAYIM).
- Siluet önce; kaos ışık/efektte, şekilde değil (`claude_design_promptlari.md:45, 76`); ~96 px karakter boyunda okunurluk (`:71`).
- Sayaç 680×220 tasarım, ölçek 0.6 (`TempoBladeMeterUI.cs:16-28`) — sol üst; HUD altında 3D katman RT ile bindiriliyor (`CLAUDE.md` 2.5D).
- Neon ayarı 0'da bile oyun okunur olmalı (`neon-tempo.md:46`) → 3D malzemeler emisyonsuz da okunmalı.

---

## 7. Oda ve Hub yapısı

### 7.1 Oda tipleri
- Bible kabul edilen 9 tür: Savaş, Labirent, Tuzak, Elit, Karşılaşma, Gizli, Dinlenme, Risk ve Ödül, Boss (`game-design-bible-v1.0.md:463-473`); akış Hub → Bölge A (1–3 çıkış seçimi) → bölge bossu → Bölge B … (`:453-459`). Bölge sayısı/sırası açık.
- Kod: `RoomSO` (`SC/ScriptableObjects_Data/RoomSO.cs:14-37`) alanları `roomName`, `roomPrefab`, `waves`, `isBossRoom`, `encounterType` {Normal, Elite, MiniBoss, Boss} (`SC/Managers/TreeProgressionTypes.cs:36-42`), `difficulty`, `densityKind` {Auto, Technical, Mixed, Crowd} (`SC/Enemy/Brain/EncounterDensity.cs:26-32`). Oda yoğunluğu: düello 1, teknik 3–5, karma 6–10, kalabalık 10–18 (`combat-v3-tasarim.md:181`).
- Oda asset'leri (17): Room_01, Room_02, Room_Boss ("The Tempo Warden Boss Room"), Room_Test, TestFlow_1/2; rota: Route_Human_01–03 "Şeytan Kalesi I–III", Route_Demon_01–03 "İnsan Krallığı I–III", Room_Boss_DemonKing, Room_Boss_Heroine, Room_BossEcho, Room_Final_Shadow{Demon,Human} "Durmuş Zaman". **Yalnız 4 oda prefab'ı** var (Room_01_Arena, Room_02_Arena, Room_Boss, Room_Test_Arena); rota odaları bunları yeniden kullanıyor — yani İnsan Krallığı ve Şeytan Kalesi görsel olarak aynı.
- Boyutlar (`SimpleArena`, prefab YAML): Room_01 50×25, Room_02 55×30, Room_Boss 50×25, Room_Test 50×25 birim (varsayılan sınıf 20×12, `SC/Core/SimpleArena.cs:5-6`). Hub oyun alanı varsayılan 16×10 (`SC/Hub/HubPlayArea.cs:15`). Prompt "12×12 m combat room" (`claude_design_promptlari.md:187`) gerçekle uyuşmuyor.
- 3D arena: `ArenaKit.fbx` parçaları Floor_Tile/Cracked/Dark, Wall_Segment, Rail_Front, Pillar, Crystal_Cluster, Brazier, Rune_Circle, Hub_Altar, Rubble; 2 m karo; arka/yan duvar uzun, kameraya bakan ön kenar alçak korkuluk; Combat kipinde merkezde run halkası, Hub kipinde dev kılıçlı sunak (`SC/VFX/Visual3D/Iso3DArena.cs:6-33`; `KN/tempoblade-proje-durumu.md:132`). Tek kit, faction farkı yok.

### 7.2 Hub
- Bible 7 yapı [K]: **Demirci, Nabız Odası, Cephanelik, Eğitim Alanı, Arşiv, Dükkân, Sefer Kapısı**; yaşayan Hub (yapılar sonradan açılır, NPC/dekor/ışık ilerlemeyi gösterir), tek genel menü yok, kompakt (`game-design-bible-v1.0.md:315-333`). Form Hub atmosferini değiştirir (`:350`). NPC aday rolleri: Demirci, Tüccar, Arşivci, Nabız Muhafızı, Kılıç Ustası, İnsan/İblis karakterler, Savaş Yoldaşı, Gezgin, Gizemli NPC (`:411-421`).
- Hub sahnesindeki nesneler (`Assets/_Project/Scenes/Hub.unity`): `Blacksmith`, `ShopCanvas`, `NabizOdasi`, `StartPortal`, `GoToMainMenuPortal` (+ `UpgradeTable`, `varliklar-2-5d.md:13`). Cephanelik, Eğitim Alanı, Arşiv yok.
- 2.5D prop modelleri (`Art/Models/Props/`, betikle üretilmiş low-poly, doku yok): Portal_Run (taş kemer, mor yüzey + cyan çekirdek, kızıl boynuzlu altın taç), Portal_Menu, Portal_Exit, Door_Reward (ödül kapısı), Blacksmith, Shop (`varliklar-2-5d.md:17-26`). Kaynak `ArtSource/Props/props_builder.py`.
- Ödül kapısı tipleri: heal, max health, damage up, gold, tempo boost (`SO/Rewards/*`); Bible "stat satışı kaldırılır" kararıyla (`game-design-bible-v1.0.md:540-542`) bu ödüllerin geleceği belirsiz (VARSAYIM).
- Eski prompt Hub'ı "krallık ile iblis diyarı arasında harabelerde avare kampı; karaborsa tüccarı; Skill shrine **dört sütun**" (`claude_design_promptlari.md:207-215`) — 6 ağaç ve 7 yapı kararıyla eskidi.

---

## 8. Eski yön (dark fantasy × cyber-glitch) ↔ Astral Fracture

### 8.1 Çelişkiler
| Konu | Eski yön (kaynak) | Astral Fracture (README / konsept) | Etki |
|---|---|---|---|
| Esin/üslup | Arcane/Jinx: karalanmış neon grafiti, VHS darbeleri, psikolojik tekinsizlik, boyalı el dokusu (`claude_design_promptlari.md:40-44`) | "karanlık asil astral gotik", anime esintili stilize yarı gerçekçi, kontrollü neon | Grafiti/VHS/karalama dili düşer; UI'daki glitch başlık ve "scribbled neon accents" (prompt `:253`) ile 3D arasında üslup farkı |
| Glitch | Sürekli, tempoya bağlı yoğunlaşan ekran glitch'i (`neon-tempo.md`) | "okunabilir, olay temelli glitch" | `TempoNeonDirector` rastgele glitch sıçramaları (0.5'te ~2,5 sn'de bir) olay temelli değil → davranış değişikliği gerekir (VARSAYIM) |
| Kızıl | Yalnız tehlike, asla dekoratif; T3'te yalnız göz ve bıçak izi | "kırmızı kritik tehditler için"; ama konseptlerde bordo/magenta bayrak ve yaprak dekoru (VARSAYIM, 03/05 görsel) | Kod zaten kuralı deliyor (§0-3); Art Bible "kızıl" ile "bordo/şarap" tonunu ayırmalı |
| Fraksiyon ayrımı | İnsan = neon yok (gri gotik şehir, yağmur, meşale); Şeytan = obsidyen + mor/cyan neon; "split must be obvious" (`:78`) | Tek astral gotik dünya: obsidyen, koyu metal, kristal, altın kakma, mor ışık; konsept 05'te düşmanlar zırhlı şövalyeler (VARSAYIM) | En büyük çelişki: fraksiyon görsel ayrımı (rota oynanışının temeli) Astral'da tanımsız |
| Kahraman | Kukuletalı avare paltosu, küçük boynuzlar, uzun tek kılıç; T0 renksiz | Konsept 03/05: beyaz-gri saç, beyaz/mor pelerin, altın süs, boynuz görünmüyor (VARSAYIM) | Boynuz kırma hikâyesi görsel olarak taşınmalı |
| Malzeme | "near-black world", el boyalı doku, keskin açılı | Obsidyen, koyu metal, kristal, ıslak yansıtıcı zemin, astral halkalar | URP'de yansıma/ıslaklık maliyeti; README "gerçek URP prototipinde doğrulanmalı" |
| Altın | Yalnız sayaç koruması `#B8963E`, Parry ağacı `#F2B544`, Efsanevi nadirlik | Konseptlerde zemin kakmaları, pelerin süsleri, rün halkaları altın (VARSAYIM) | Yeni bir "dördüncü vurgu" rengi palete resmî girmeli mi? |
| Kamera | Orthographic 45°/35° | 05 hedef açısı perspektif, yüksek açı; README "kamera açısı ve ölçüler Unity'den doğrulanmalı" | `IsoStage` perspektif ile uyumlu; TEMEL BLOK güncellenmeli |
| Skill ağacı | İblis "kızıl/obsidyen" (onaylı v1.1) | Kızıl kritik tehdide ayrılmışsa İblis ağacının `#DC2646` rengi çakışır | |

### 8.2 Korunması gerekenler (onaylı ve koda gömülü)
- Beş çekirdek renk ve anlamları (mor/cyan = iblis enerjisi, siyah/grafit taban); Astral README de "seçici mor/camgöbeği" diyor → uyumlu çekirdek.
- Tempo T0 (bastırılmış) → T3 (iblis zirvesi) görsel tırmanışı; T4 ayrı.
- Kılıç tempo sayacı (kullanıcının kendi eskizi) ve form varyantları; Claude Design'da onaylı 8 ekran ve 19 ikon.
- Kırık Mühür + Yaşayan Damarlar skill ağacı; İnsan gümüş/fildişi vs İblis obsidyen/çatlak.
- Boynuz motifi: kırık sargılı (İnsan) / yanan (İblis) — UI amblemleri, sayaç, form ekranı buna dayanıyor.
- Okunurluk kuralları: siluet önce, telegraph dili, renk tek kanal değil, neon ayarı.
- Chakra Petch + Inter tipografisi.
- 2.5D teknik çerçeve: 1 birim = 1 m, oynanış 2D/görüntü 3D, `Visual3D`/`Arena3D` katmanları, emisyon yuvası adları (`Hero_Horn/Blade/Trim/Eye`) ve `TempoEmissionDriver` sözleşmesi.

---

## 9. Kullanıcının henüz karar vermediği sanatsal konular

1. Astral Fracture'ın resmî statüsü: eski yönün yerini mi alıyor, üstüne mi biniyor; tarih ve kapsam (README dışında kayıt yok). `CLAUDE.md` "Sanat yönü" bölümünün güncellenmesi.
2. İnsan krallığı ve İblis diyarının Astral Fracture içindeki ayrımı (malzeme, ışık, renk). "İnsan = neon yok" kuralı sürüyor mu?
3. Kızıl/bordo kullanımı: dekoratif şarap/bordo serbest mi; T3 kahraman emisyonu kızıl mı kalacak; İblis ağacı rengi.
4. Altının palete resmî girişi ve rolü.
5. Beş nadirlik için renk/çerçeve/ışık dili (iki UI çelişiyor; kızıl kullanılmamalı mı?).
6. Düşman fraksiyon dağılımı (kayıtlar çelişkili) ve Demon Soldier'ın yapılıp yapılmayacağı; Berserker/Colossus'un kendi modelleri.
7. Elit görsel kimliği (eski prompt: glitch aura, X göz, +%10; kod: turuncu cue) ve X gözlerin Astral'da kalıp kalmadığı.
8. Kahramanın Astral görünümü: saç, kukuleta, boynuz boyutu/görünürlüğü, palto; rota sonrası iki varyant.
9. Başkalaşım'ın üç ailesinin görsel tasarımı ve Tempo/Form dönüşümleriyle katmanlanması.
10. Altı boss için ayrı modeller ve faz görünümleri; Ayna Boss = son boss mu; mini boss kimliği.
11. Sekiz silah türünün görsel dili, bireysel silah adları (Yetim Çelik vb. kesin değil), Annenin Kılıcı / Babanın Boynuzu; `DemonHand` türünün kaderi; nadirlik yükseldikçe silahın görsel değişip değişmediği.
12. Bölge sayısı ve her bölgenin atmosferi; 9 oda türünün görsel ayrımı; Labirent/Tuzak hazard dili.
13. Hub'ın fiziksel planı, 7 yapının görünümü, forma göre Hub atmosferi, NPC kadrosu ve görünümleri.
14. Ödül kapısı ikon/ışık dili (stat ödülleri kaldırılırsa yeni ödül türleri).
15. Ölüm efektleri (insan toz / iblis glitch kırığı) Astral'da geçerli mi.
16. Perk ikonları (174) ve 90 animasyonlu önizlemenin üslubu.
17. Kahraman/düşman ölçüleri ve ekran okunurluk hedefi perspektif kamerada yeniden belirlenmeli.

---

## Okunan kaynaklar (özet)
`Docs/PLAN.md`, `TASKS.md`, `DECISIONS.md`, `Docs/art/claude_design_promptlari.md`, `Docs/ArtBible/AstralFracture/README.md` + 03, 05, 08 görselleri, `Docs/design/{game-design-bible-v1.0, form-sistemi, boss-saldirilari, varliklar-2-5d, neon-tempo}.md`, `combat-v3-tasarim.md` (§6, §7, §8, §9, B.6), `skill-tree-ve-combat-overhaul-v1.1.md` (grep), `combat-overhaul-dalgasi-2.md` (grep); `SO/Enemies/**`, `SO/Bosses/Boss_Heroine.asset`, `SO/Weapons/**`, `SO/Rooms/**`, `SO/TempoVisuals/DefaultTempoVisual.asset`, `SO/Items` (adlar); C#: `EnemySO`, `ItemSO`, `WeaponSO`, `WeaponKitSO`, `WeaponRarity`, `WeaponCombatDefinitions`, `RoomSO`, `TempoUITheme`, `TempoBladeMeterUI`, `PerkGlyphFactory`, `SealView/SealLayout`, `ShopUI`, `LootPopup`, `HeroModelSetup`, `TempoEmissionDriver`, `HeroMutationPlaceholder`, `Iso3DArena`, `EnemyModelSetup`, `CombatOverhaulSetup`, `SimpleArena`, `HubPlayArea`; `KN/tempoblade-hikaye-ve-gorsel-kimlik.md`, `tempoblade-gorsel-yenileme-20261127.md`, `tempoblade-proje-durumu.md` (seçili satırlar). README.md ve CHANGELOG.md okunmadı (CLAUDE.md README sürüm satırının eski olduğunu belirtiyor); `Docs/art/konseptler/*.png` (eski yönün 15 finali) görsel olarak açılmadı.
