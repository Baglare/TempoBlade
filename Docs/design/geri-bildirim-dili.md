# Geri bildirim dili ve ses altyapısı (Dalga 1, Hat B / 1C)

Durum: 2026-12-04, dal `hat-b/geri-bildirim-ses`. Kullanıcı kararı bekleyen konular en altta ("Kararlar").

## Sorun ve çözümün özü

Ekranda çok yazı vardı; "KUSURSUZ PARRY!" büyük, kalın ve LiberationSans ile çıkıyordu. Yazıyı kaldırmak olayları belirsizleştirir. Çözüm: yazı bir **öğretmen**dir, kalıcı bir gösterge değil. Her an (moment) kayıtlı bir sayaç taşır:

| Görülme | Ne çıkar |
|---|---|
| 1–5 | tam yazı, oyun fontunda ve küçük (Chakra Petch Medium, ~0,28 birim satır) |
| 6–20 | yalnız küçük işaret (♦, ◊, !, ▼ ...), 0,45 sn |
| 21+ | yazı yok; ses ve şekil yeter |

Eşikler ve yazı tipi kullanıcı kararıdır (2026-12-04): Chakra Petch Medium, 5 tam / 15 işaret (`CalloutRules.FullShows`, `MarkShows`).

Ayar (Ayarlar → Oyun → "Savaş yazıları"): **Tam** (hep yazı) / **Öğrenince sustur** (varsayılan) / **Kapalı**. "Öğrenilen yazılar → Sıfırla" sayaçları sıfırlar. Eski "Savaş yazıları açık/kapalı" ayarı otomatik taşınır (açık → Öğrenince sustur, kapalı → Kapalı).

Ekranda aynı anda en çok **2 yazı** ve 4 işaret. Yer yoksa yeni yazı, en düşük öncelikli (eşitse en eski) yazının yerini alır; daha düşükse çıkmaz. Yeni çıkan yazı 0,35 sn boyunca yalnız daha yüksek önceliğe yer verir (titreme olmasın).

## Kod

| Parça | Dosya | Not |
|---|---|---|
| Kurallar (saf) | `UI/Callout/CalloutRules.cs` | aşama, bütçe, sayaç, kayıt durumu, dinamik anahtar |
| Katalog (saf) | `UI/Callout/CalloutCatalog.cs` | her anın metni, rengi, önceliği, türü, kime ait olduğu, işareti |
| Servis | `UI/Callout/CombatCallout.cs` | `Show(id, konum[, metin, renk])`, `ShowDynamic(önek, konum, metin, renk)`, `Shown` olayı, `Seen`, `ResetLearned` |
| Çizim | `Managers/DamagePopupManager.SpawnCallout`, `UI/DamagePopup.SetupCallout` | havuz aynı; sakin yükselme, ölçeksiz zaman, oyun fontu |
| Kayıt | `SaveData.callouts` (`CalloutSaveState`) | eklemeli alan, sürüm artmaz; eski kayıtta boş kurulur |
| Ayar | `TempoSettings.CalloutMode`, `TempoSettingsPanel` | PlayerPrefs `TempoBlade.CalloutMode` |

Dinamik metinli çağrılar (perk, silah kiti, Nabız, Mühür, kombo adı...) kimliğini önek + rakamsız metinden alır: "KAN MÜHRÜ 3" ve "KAN MÜHRÜ 4" aynı andır, "GARD 61%" ile "GARD 5%" aynı andır.

Genişleme (2B TempoPedia/eğitim): `CalloutCatalog.Register` yeni an ekler; `CombatCallout.Shown` her gösterimi (aşamasıyla) bildirir; `Seen(id)` oyuncunun bir anı kaç kez gördüğünü verir.

## Envanter (66 çağrı satırı)

Tür: **Öğrenme** (öğrenince susar), **Okuma** (sayı/yüzde; öğrenince susar), **Duyuru** (aşama, boss; susmaz), **Diyalog** (boss repliği; susmaz), **Ganimet** (susmaz, bütçeye girmez), **İşaret** (yazı değil, hep görünür), **Sayı** ("Hasar sayıları" ayarına bağlı). Kime: Oyuncu (kendi eylemi), Düşman (hali ya da niyeti), Dünya, İlerleme. Öncelik 0–100.

### Oyuncunun kendi eylemi

| An | Metin → işaret | Tür | Önc. | Çağrı |
|---|---|---|---|---|
| Kusursuz Parry | KUSURSUZ → ♦ | Öğrenme | 80 | `Player/CombatFeedbackDirector.cs` HandleParryResolved |
| Parry | PARRY → ◊ | Öğrenme | 60 | aynı |
| Saptırma | SAPTIRMA → » | Öğrenme | 60 | aynı |
| Boşa Parry | BOŞA → × | Öğrenme | 40 | `CombatFeedbackDirector` HandleParryFail |
| Parry / Dash karşılığı | PARRY KARŞILIĞI x1.50 → ↑ | Okuma | 55 | `CombatFeedbackDirector` HandleCounterFeedback |
| Erken vuruş | ERKEN → · | Öğrenme | 30 | `Player/PlayerCombat.cs` ritim |
| Ritim | RİTİM → ♪ | Öğrenme | 45 | `PlayerCombat.cs` ritim |
| Kombo kalıbı | (kalıp adı) → ♪ | Öğrenme, önek `combo.` | 50 | `PlayerCombat.cs` vurgu |
| Saptırma isabeti | SAPTIRMA İSABETİ → » | Öğrenme | 55 | `Combat/Projectile.cs`, `Enemy/BossProjectile.cs` |
| İnfaz | (profil yazısı) → ‡ | Öğrenme, önek `finisher.` | 70 | `Player/FinisherExecutor.cs` |
| Boşa infaz | BOŞA → × | Öğrenme | 40 | `FinisherExecutor.cs` |
| Kılıç çarpışması | (etiket) → ▲ | Öğrenme, önek `clash.` | 65 | `Combat/BladeClash.cs` |
| Çarpışmada geri tepilme | GERİ TEPİLDİ → ▼ | Öğrenme | 75 | `BladeClash.cs` |
| Çarpışmada ezilme | EZİLDİN → ▼ | Öğrenme | 80 | `BladeClash.cs` |
| Tehdit sonucu | (metin) → · | Öğrenme, önek `threat.` | 55 | `Combat/ThreatBridge.cs` |
| Form | (metin) → ♦ | Öğrenme, önek `form.` | 60 | `Player/HeroFormController.cs` |
| Silah kiti | (metin) → · | Öğrenme, önek `kit.` | 45 | `Player/Kits/KitFx.Text` |
| Perk tuşu ipucu | (metin) | Öğrenme, önek `hint.` | 25 | `Player/PerkAbilityKeys.cs` |
| Seri öldürme | ÇİFTE / ÜÇLÜ / KATLİAM → • | Öğrenme, önek `feel.streak.` | 50 | `VFX/GameFeelDirector.cs` |
| Tempo düştü | TEMPO ↓ → ↓ | Öğrenme | 35 | `GameFeelDirector.cs` |
| Önsezi | (metin) → ◊ | Öğrenme, önek `onsezi.` | 50 | `AstralSlice/OnseziSystem*.cs` |
| Alınan hasar | -N | Sayı | — | `PlayerCombat.cs` TakeDamage |
| İyileşme | +N | Sayı | — | `PlayerCombat.cs` Heal |

### Düşman hali ve niyeti

| An | Metin → işaret | Tür | Önc. | Çağrı |
|---|---|---|---|---|
| Gard | GARD → ■ | Öğrenme | 50 | `Enemy/Brain/EnemyBrain.cs` |
| Okudu | OKUDU → ! | Öğrenme | 70 | `EnemyBrain.cs` |
| Zırhlı karşılık / zırhlandı | ZIRHLI KARŞILIK / ZIRHLANDI → ! / ■ | Öğrenme | 65 / 55 | `EnemyBrain.cs` |
| Düşman kusursuz savuşturma | KUSURSUZ SAVUŞTURMA → !! | Öğrenme | 78 | `EnemyBrain.cs` |
| Düşman savuşturdu | SAVUŞTURDU → ! | Öğrenme | 68 | `EnemyBrain.cs` |
| Zincir sürüyor | ZİNCİR SÜRÜYOR → ∞ | Öğrenme | 45 | `EnemyBrain.cs` |
| Sarsılmaz | SARSILMAZ → ■ | Öğrenme | 50 | `EnemyBrain.cs` |
| Suikastçı görünür | GİZLİLİK BOZULDU → ◊ | Öğrenme | 55 | `Enemy/EnemyAssassin.cs` |
| Öfke / soluklanma | ÖFKE / SOLUKLANIYOR → ! / ○ | Öğrenme | 60 / 55 | `Enemy/EnemyBerserker.cs` |
| Boss açığı | AÇIK → ○ | Öğrenme | 60 | `Enemy/EnemyBoss.Moves.cs` |
| Boss hamle uyarısı | (kısa metin) → ! | Öğrenme, önek `boss.tell.` | 60 | `EnemyBoss.Moves.cs` Tell |
| Dev: zayıf nokta / yan | ZAYIF NOKTA / YAN → ○ / · | Öğrenme | 60 / 40 | `Enemy/EnemyColossus.cs` |
| Atılgan sıyrıldı | SIYRILDI → ~ | Öğrenme | 50 | `Enemy/EnemyDasher.cs` |
| Çifte kırılma | ÇİFTE KIRILMA → ▼ | Öğrenme | 75 | `Enemy/EnemyDefenseController.cs` |
| Gard yüzdesi | GARD 61% → ▪ | Okuma | 20 | `EnemyDefenseController.cs` (2 yer) |
| Gard kırıldı | GARD KIRILDI → ▼ | Öğrenme | 72 | `EnemyDefenseController.cs` |
| Kırıldı | KIRILDI → ▼ | Öğrenme | 70 | `EnemyDefenseController.cs` |
| Zırh | ZIRH → ■ | Okuma | 25 | `EnemyDefenseController.cs` |
| Düellocu aldatması | ALDATMACA → ? | Öğrenme | 65 | `Enemy/EnemyDuelist.cs` |
| Rezonatör (6 an) | PATLAMA, TOPLANIN, STATİK, DORUK+, RİTİM ŞOKU, DORUK | Öğrenme | 50–70 | `Enemy/EnemyResonator.cs` |
| Muhafız bağı / çağrısı | BAĞLANDI / MUHAFIZ → ∞ / ! | Öğrenme | 50 / 60 | `Enemy/EnemyWardenLinker.cs` |

### Dünya ve ilerleme

| An | Metin | Tür | Önc. | Çağrı |
|---|---|---|---|---|
| Boss aşaması | 2. AŞAMA | Duyuru | 90 | `Enemy/EnemyBoss.cs` |
| Boss yenildi | BOSS YENİLDİ | Duyuru | 95 | `EnemyBoss.cs` |
| Boss repliği | (replik) | Diyalog | 100 | `EnemyBoss.Moves.cs` Say |
| Düello odası | DÜELLO | Duyuru | 85 | `Core/RoomManager.cs` |
| Nabız | (metin) → • | Öğrenme, önek `nabiz.` | 45 | `Progression/Nabiz/PulseRingController.cs` |
| Mühür nimeti | (metin) → • | Öğrenme, önek `seal.` | 45 | `Progression/SealBoons/SealBoonBehaviour.cs` |
| Perk yazıları | (metin) → • | Öğrenme, önek `perk.` | 45 | `EdgePerks.Blood/Overdrive/Shared2/Virtuoso.cs`, `GuardPerks.cs` |
| Kan özü işareti | ◆ | İşaret, önek `perkmark.` | — | `EdgePerks.Blood.cs` |
| Ganimet | +N Eşya, "Hançer izi ×2" | Ganimet, önek `loot.` | 10 | `Progression/Loot/LootPopup.cs` |

Düşmana verilen hasar sayıları (`DamagePopupManager.Create`, 3 çağrı: `EnemyBase`, `EnemyBoss`, `SealBoonBehaviour`) servisten geçmez; "Hasar sayıları" ayarına bağlıdır. Öneri aşağıda.

Kaldırılanlar: `AstralSlice/SliceEventFeed` (dilimin ayrı yazı akışı; işini iki yazılık bütçe aldı), `DamagePopupManager.CreateText` (bütün çağıranlar servise geçti), `CombatFeedbackDirector`'daki emekli "Yakın İnfaz" hedef göstergesi ve kullanılmayan boyut alanları.

## Parry kimliği: yazıdan sese ve şekle

| | Ses (yer tutucu, ProceduralSfx) | Şekil (`VFX/ParrySignature.cs`) |
|---|---|---|
| Kusursuz | gövde + **tiz "çat"** (2,9–8,8 kHz kırık kısmi sesler, 70 ms) + 0,5 sn hafif çınlama; müziği kısa bastırır | bıçak boyunca tabandan ucun %15 ötesine **beyaz kırık çizgi** + yana ayrılan küçük çatlak, 0,16 sn; ilk 30 ms kalın |
| Normal | gövde (perdesi 0,92) + **boğuk "tok"** (180 Hz, 0,13 sn); bastırma yok | yalnız uçta kısa, **donuk gri kıvılcım**, 0,08 sn |
| Saptırma | ayrı ses + "ping" katmanı | uca camgöbeği kısa çizgi |

**Bıçağa kazınan yazı** (kullanıcı kararı 2026-12-04, riskli fikir 2 uygulandı): tam yazı aşamasındaki Kusursuz Parry'de "KUSURSUZ" havada çıkmaz; bıçak boyunca, çatlağın hemen üstüne, ekranda soldan sağa okunacak yönde yazılır ve çatlağın ayrıldığı yerden ikiye bölünür ("KUSUR|SUZ"). 0,34 sn durur, sonra parçalar çatlaktan iki yana kayıp döner ve 0,32 sn'de söner. Sayaç yine artar (`CombatCallout.Record`), ekran bütçesine girmez. Bıçak yoksa ya da kameraya dik duruyorsa olağan duyuruya düşer; işaret aşamasında ♦ havada çıkar. Risk (görüldü): hızlı açılarda ve dik bıçakta okunmaz; ilk denemede küçük boy çatlağın altında kayboldu, boy 2,4–3,6 ve koyu kenarla düzeldi.

Kısa duraklama mevcut `ImpactDirector` savunma olgusundan gelir (değeri Hat A'nın `CombatCoreRules`'ındadır; dokunulmadı).

**Odaklanmış Parry** (`VFX/ParryFocusCue.cs`): son 0,45 sn'de saldırı, Dash ya da sendeleme yoksa Parry daha hızlı başlar. Odak geri geldiğinde (yakında düşman varken, en sık 1,2 sn'de bir) kısa, yüksek bir "tin" ve bıçak ucunda bir anlık ışıltı; odaklıyken başlayan Parry'ye hava kesen ince bir katman eklenir. Karar `ActionResolver.Evaluate`'ten okunur; oynanış değişmez.

## Ses altyapısı

- `Managers/AudioRouting.cs` (saf): her olayın **grubu** (Oyuncu, Düşman, Dünya, Arayüz, Müzik), **önceliği**, aynı olaydan en çok kaç ses, **müzik bastırma** miktarı/süresi ve **katmanları** (gecikme, ses düzeyi).
- `AudioVoiceBudget`: toplam 24 ses; olay sınırı dolarsa aynı olayın en eskisi kesilir, genel sınır dolarsa en düşük öncelikli kesilir, yeni ses daha önemsizse çalmaz.
- `AudioVariation`: birden çok klipte aynı klip arka arkaya gelmez; pitch ve ses düzeyi taban çevresinde oynar.
- `AudioManager`: havuzlu ses kaynakları, katmanlar `PlayDelayed`, ayarlar 0,5 sn'de bir okunur (Efekt sesi × grup düzeyi), müzik bastırma `MusicManager.Duck`. `PlayClip` ve `PlayNote` (vuruş melodisi, Ölçü notası, kit notaları, Önsezi sesi) de aynı sınırdan geçer; bu sistemlerin kendi `AudioSource`'ları kaldırıldı.
- Ayarlar: "Kendi savaş seslerin", "Düşman sesleri", "Ortam ve mermi sesleri" kaydırıcıları.
- Katalog kurulumu: `TempoBlade/Audio/Ses Katalogunu Kur ya da Tamamla` (yalnız eksik olayları ekler, geri alınabilir).
- Kaldırılanlar: `AudioEmitter` (yalnız AudioManager kullanıyordu), kullanılmayan olaylar `PlayerHit`, `Mechanic*` (6), `UIUnlock`, `UIFail`; katalogdan `loop`, `followTarget`, `outputGroup` alanları. Kalan olayların sayı değerleri değişmedi (asset'ler tamsayı saklar).

## Hasar sayıları önerisi (uygulanmadı)

Şimdi: her vuruşta sarı sayı (düşmana), oyuncunun aldığı hasar kırmızı. Öneri: **sayı yalnız karar değiştirdiğinde**. Varsayılan "Kısa": düşmana verilen hasar vuruş başına değil, **zincir bitince tek toplam** (son vuruşun yanında, 0,6 sn); kritik vuruş sayıyla değil şekille (bıçak izinin kalınlaşması). Oyuncunun aldığı hasar kalır. Ayar: Kapalı / Kısa / Her vuruş.
Risk: "Her vuruşta sayı" sevenler için kayıp hissi; zincir sonu toplamı geç gelirse vuruş hissi zayıflar. Bu yüzden "Her vuruş" seçeneği kalır.

## Riskli fikirler (kendi önerim)

1. **Unutulan yazı geri gelir.** Bir anı art arda kaçırırsan (örneğin 5 Parry üst üste BOŞA) o anın sayacı geriye sarar ve tam yazı bir kez daha çıkar: yazı ihtiyaç olunca döner, ödül değil yardım olarak. Risk: oyuncu "neden yine yazı çıktı" diye tutarsızlık hissedebilir; geri sarma eşiği yanlışsa yazı hiç susmaz.
2. **Yazı bıçağa kazınır.** (UYGULANDI) İlk beş Kusursuz Parry'de "KUSURSUZ" başın üstünde değil, kırık çizginin üstünde, bıçak boyunca yazılır ve çizgiyle birlikte kırılıp söner. Yazı ile şekil aynı şey olur; oyuncu yazı sustuğunda kalan çizgiyi zaten "KUSURSUZ" diye okur. Risk: hızlı açılarda okunmaz; 3D bıçak kameraya dik dönünce yazı ince bir çizgiye iner.
3. **Sessizlik eşiğinde tek nota.** Bir an susmaya geçtiği ilk seferde (21. görülme) yazının yerine o anın notası bir kez daha uzun çalar: "artık yazıya ihtiyacın yok". Risk: oyuncu bunu yeni bir olay sanabilir; çok an aynı oturumda susarsa ses kalabalığı.

## Kullanıcı kararları (2026-12-04)

1. Yazı tipi: **A, Chakra Petch Medium**, varsayılan boy (seçenekler: `geri-bildirim-dili/yazi_secenekleri.png`).
2. Eşikler: **5 tam yazı, 15 işaret**.
3. Riskli fikirlerden yalnız **"Yazı bıçağa kazınır"** denendi; diğerleri ve hasar sayısı önerisi uygulanmadı.

## 2C ses listesi (hangi olaya hangi ses)

Şimdi çalan: katalogda klibi olanlar gerçek klip (Dash, Parry, Kusursuz Parry VFX dosyaları), diğerleri `ProceduralSfx` yer tutucusu. 2C klipleri katalogdaki aynı olaya koyar; birden çok klip verilirse sırayla değişir.

| Olay | İstenen karakter | Not |
|---|---|---|
| PlayerPerfectParry | kısa, parlak metal vuruş gövdesi | katmanlarla birlikte duyulur; tek başına "çat" taşımasın |
| LayerParryCrack | çok kısa (≤80 ms), tiz, kırılan cam/çelik "çat" | Kusursuz'un kimliği; en önemli ses |
| LayerParryRing | 0,4–0,6 sn hafif, temiz çınlama | %70 düzey, 15 ms gecikme |
| PlayerParry | tok, kısa metal karşılama | Kusursuz'dan belirgin şekilde boğuk |
| LayerParryThud | düşük, boğuk gövde vuruşu | normal Parry'nin ağırlığı |
| PlayerDeflect | hava + metal sıyırma | mermi sektirme |
| LayerDeflectPing | yükselen kısa "ping" | saptırmanın imzası |
| ProjectileDeflect | dönen merminin vızıltısı | dünyada, mermiden |
| PlayerParryStart | kısa savuruş | her Parry denemesi; çok sık, yorucu olmamalı |
| PlayerParryFocused | çok kısa, yüksek "tin" | odak geri geldi; kısık |
| LayerParryFocusedStart | ince hava kesişi | odaklı Parry başlangıcı |
| PlayerParryFail | boşluğa savuruş, hafif "tık" | ceza hissi ama küçük |
| PlayerCounter | sert karşı vuruş | |
| Clash | iki kılıcın çarpışması, uzun titreşim | müziği kısar |
| PlayerAttack / PlayerWhiff | silah türüne göre savuruş / boşa savuruş | 3'e kadar üst üste |
| PlayerDash | rüzgâr | |
| PlayerDamageTaken | darbe + nefes | müziği kısar |
| PlayerDeath, PlayerFinisher, PlayerHeal | ölüm, infaz vuruşu, iyileşme | |
| EnemyParry / EnemyPerfectParry | düşmanın karşılaması; oyuncununkinden farklı tını | oyuncu "düşman yaptı" diye ayırt etmeli |
| EnemyHurt, EnemyDeath, EnemyStun, EnemyAttack | düşman tepkileri | 4'e kadar üst üste |
| EnemyBossPhaseTransition, EnemyBossBulletBurst | boss aşaması, mermi yağmuru | aşama müziği kısar |
| ProjectileLaunch, ProjectileHit | mermi çıkışı ve isabeti | |

## Doğrulama (2026-12-04)

- `bash Tools/compile-check.sh`: iki derleme birimi 0 hata.
- `Tools/OmurgaHarness`: 526/526 (1C grupları 20–26: aşama ve eşikler, iki yazı bütçesi, sayaç, kayıt uyumu, katalog, ses yönlendirmesi ve Parry katmanları, ses sınırı ve varyasyon). `Tools/OverhaulHarness`: 5160/5160.
- İzole Unity (`D:/TempoBladeStudio/unity/TempoBlade`, kayıt klasörü `TempoBlade_AstralTest`, kullanıcı kayıtları ve ayarları önce/sonra aynı):
  - `CalloutShowcase.StartBatch` (Gameplay, Play Mode): 32/32. Yazı tipleri, iki yazı bütçesi, sayaç kayda yazılıyor, tam yazıdan sonra işaret, sayaç sınırında sessiz, bıçağa kazınan yazı ("KUSUR|SUZ", sayaç arttı, havada yazı yok), Kapalı ayarı, `JsonUtility` kayıt alanı ve eski kayıt uyumu, Kusursuz Parry sesi = gövde + Crack + Ring, normal = gövde + Thud, Kusursuz çizgi 2 parça, normal kıvılcım 1 parça. Rapor: `geri-bildirim-dili/unity-dogrulama.json`.
  - `AstralSlicePlaytest` (dilim, F8, `-tbFikir`): 26/26, hata yok.
  - `AstralV1Regression`: 26 denetimden 25'i geçti; `isoStageIzoleUrun` kayıt yalıtımı yüzünden geçemiyor (denetim ürün adında "Izole" arıyor, koşu ise kullanıcı kaydına dokunmamak için `TempoBlade_AstralTest` kullanıyor) ve bu yüzden IsoStage yerleşim denetimleri atlandı.
- Görüntüler: `geri-bildirim-dili/yazi_secenekleri.png` (yazı tipi/boy seçenekleri ve işaret aşaması), `geri-bildirim-dili/parry_imzasi.png` (kazınan yazı, kırılması, normal Parry).

## Bilinen eksikler

- `EnemyStateFeedback.SetExecuteReady` artık çağrılmıyor (tek çağıran kaldırıldı); dosya bu hattın değil, silinmedi.
- Boyut parametreli eski yardımcılar (`HeroFormController.Popup`, `PulseRingController.Popup`, `GuardUtil.Popup`, `EdgeWave.Popup`, `KitFx.Text`) imzalarını korudu; boyut yok sayılır (yalnız çağrı satırı kuralı).
- Gerçek ses dosyaları 2C'de; yer tutucular yalnız farkı duyurmak için.
- Savaş yazıları 2D oyun katmanında, zemin düzlemine serili çizilir: 3D modelin arkasında kalabilir ve küçük boyda pikselli görünür. Oyuncunun Parry yazıları başın üstüne (2,3 birim) alındı; düşman yazılarının yükseklikleri çağrı satırlarında eski değerinde.
- Zemindeki beyaz çatlak süsleri Kusursuz Parry çizgisine benziyor (Astral Fracture teması); çizgi kalın ve bıçağa bağlı olduğu için ayrışıyor ama sanat tarafı bunu bilmeli.
