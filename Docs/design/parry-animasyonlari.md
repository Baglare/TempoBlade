# Bağlamsal Parry animasyonları ve İblis Eli (Dalga 2, hat 2D)

Durum: **uygulandı, kullanıcının Play denemesi bekleniyor (2026-12-04).** Bu belge kararları, eşleşme tablosunu ve doğrulama durumunu tutar. Altyapı: `animasyon-altyapisi.md` (27 Kasım), fabrika: `Docs/AssetStudio/ANIMASYON_FABRIKASI.md`.

## 1. Kullanıcı kararları (2026-12-04)
- **Başlangıç çiftleri:** dört ailenin hepsi: Piyade yatay kesiği, saplamalar (Düellocu, Suikastçı), Muhafız yere vuruşu, ağır zincir ve yukarıdan iniş.
- **Görsel fikir:** "Klasik karşılama" (gelen yöne göre bıçağı dik, yatay ya da çapraz tutup darbeyi karşılar ve yana atar). Asistanın riskli önerisi ("saniyeyi geri sarma": bıçak düşmanın yayını geriye izler) seçilmedi.
- **Silahlar:** hepsi (kılıç, katana, büyük kılıç, mızrak, tırpan, savaş çekici, çift hançer, çift kılıç).

## 2. Nasıl çalışır
- Parry tuşuna basıldığında hangi saldırının geleceği kesin değildir; bugünkü genel Parry klibi (`Hero_<Silah>_Parry`) oynar.
- Savunma **tuttuğu** an (`Parry`, `PerfectParry`, `BloodAccept` olgusu) düşman, saldırı kimliği, yön (`EnemyBase.CurrentAttackMotion`) ve ağırlık (tehdidin `ThreatWeight`'i) bellidir. `DefenseAnimationMatch` bunlardan hareket adını seçer, sürücü silahın setinden o hareketin klibini oynatır. Klip, genel Parry klibinin temas pozundan başlar (fabrikada `startFrom`).
- Mermi saptırması (`Parry` olgusu + mermi tehdidi) "saptırma" sayılır; şimdilik kuralı yoktur, genel klip kalır.
- Eşleşme ya da klip yoksa hiçbir şey değişmez: genel Parry klibi sürer.
- Çift silahta ikinci bıçak harekete göre durur: sağdan sola ve soldan sağa karşılamada aynı yanda paralel, yukarıdan inişte ayna çapraz, Kanlı Kabul'de kollar açık, ağır ve saplamada aşağıda dışa bakan bekleme gardında (ayna çaprazda iki bıçak ortada birbirine giriyordu).
- Kusursuz Parry kendi kuralı yoksa aynı yönün Parry hareketini alır. Görsel kimliği 1C'nindir (bıçak boyunca kırık beyaz çizgi, "KUSURSUZ" kazıması); karşılama klipleri bıçağı karşılama anında kameraya yan yüzüyle tutar, çizgi okunur kalır (oyunda doğrulanacak).

## 3. Eşleşme tablosu (varsayılan; `DefenseAnimationMatch.DefaultRules`)
Kurallar düşmana değil saldırının yönüne ve ağırlığına bağlıdır; aynı yöndeki her düşman aynı karşılamayı alır. Kütüphanenin `defenseRules` listesi doluysa o kullanılır; en çok alanı dolu kural kazanır.

| Savunma | Yön | Ağırlık | Hareket | Örnek saldırılar |
|---|---|---|---|---|
| Parry | sağdan sola | ağır | `Parry_Heavy` | Vahşi `chain1` |
| Parry | soldan sağa | ağır | `Parry_Heavy` | Vahşi `chain2` |
| Parry | sağdan sola | hepsi | `Parry_RTL` | Piyade `slash`, `double`, Düellocu `h_slash` |
| Parry | soldan sağa | hepsi | `Parry_LTR` | Piyade `slash_back`, Düellocu `delayed` |
| Parry | saplama | hepsi | `Parry_Thrust` | Düellocu `thrust`, Suikastçı `stab`, `flank_stab` |
| Parry | yukarıdan | hepsi | `Parry_Overhead` | Piyade `vertical_slash` |
| Kanlı Kabul | yere vuruş | hepsi | `BloodAccept_Slam` | Muhafız `punish` |
| Kanlı Kabul | yukarıdan | hepsi | `BloodAccept_Slam` | Düellocu `overhead`, Vahşi `chain3` |

Ağır saldırıların çoğu Parry'lenemez (`ThreatInfo.Melee`: yalnız hafif); bu yüzden Muhafız yere vuruşu ve Düellocu'nun ağır inişi yalnız Kanlı Kabul'de görünür. Vahşi zincirinin ilk iki adımı ağır ama Parry'lenebilir.

## 4. Kural süresi (karar B, 2026-12-04)
Ana oturum "kural süresi" yorumu olarak B'yi onayladı: klip hiçbir kural sayısını değiştirmez, her girdi klibi keser, karşılama bölümü kural süresine sığar, sonrası harekette bırakılır. Üç şartla:

1. **Klip yalnız görseldir.** Kök hareketi taşımaz (kahraman Animator'ünde `applyRootMotion` kapalı; model 2D gövdenin üstünde görünüştür), kolider, hurtbox ve yön değiştirmez, kural katmanına (`ActionResolver`, `CooldownLedger`, Tempo) hiçbir şey yazmaz. Unity testi `kokHareketiKapali` ile denetler.
2. **Kesme anında girdi tamponu kaybolmaz.** Parry sonrası tamponlanan saldırı ya da Dash klip yüzünden bir kare bile gecikmez. Harness `DaBuffer`: aynı Parry iki ikiz çözücüyle koşar, birinde savunma tuttuğu karede bağlamsal klip hesabı yapılır; tamponlanan saldırı iki çözücüden aynı karede ve ilk yasal karede çıkar (Normal ve Kusursuz). Dash Parry sırasında zaten yasaldır, tampona girmeden basıldığı karede çıkar.
3. **Kusursuz Parry'de süre uzatılmaz.** Karşılama bölümü sınıra (bugün 0,112 sn) sığmıyorsa klip baştan hızlandırılmaz; temas (anahtar) pozundan başlar, savuşturma hareketi kuyruğa kayar (`DefenseAnimationMatch.KeyPoseStart`, `DefenseAnimationEntry.keyPose01`, tarifte `keyPose`). Kalan karşılama yine sığmıyorsa ayrıca hızlanır. Gerekçe: Kusursuz zaten hit-stop ve sesle okunuyor; klibin ek süre istemesine gerek yok, oyuncunun gördüğü ilk kare bıçağın darbeyi karşıladığı poz olmalı.

Sayılar: sınır = toparlanma + sonuca bağlı bekleme × en kısa bağlam çarpanı (odaklanmış 0,8). Bugün Parry 0,224 sn, Kusursuz Parry 0,112 sn, Kanlı Kabul 0,224 sn. Parry ve Kanlı Kabul'de uzun klip hızlandırılır, hiçbir zaman yavaşlatılmaz. Seçim ve süre hesabı `ActionRules`'ta hiçbir alanı değiştirmez (harness `DaTiming`, Unity `kuralSayilariDegismedi`).

## 5. İblis Eli: Doğum Pençesi
- **Kullanıcı kararları (2026-12-04):** fikir "Doğum Pençesi" (babanın boynuzundan yontulmuş, uçta üç kancalı pençe, gövdesinde düzensiz atan mor damar, kabzanın altında şarap renkli kundak şeridi). Taslak onayı: "Onay, hareketleriyle".
- **Silah:** `Tools/AssetStudio/specs/weapons/demonhand_dogum_pencesi.json` (tb.weapon/2, nadirlik 4, tek el, `animationKey` `dogumpencesi`), efekt profilleri `specs/vfx/demonhand.json` ve `dogum_pencesi.json` (şimdilik miras). Fabrika çıktısı `Art/Generated/WeaponsV2/demonhand_dogum_pencesi/` (3264 üçgen, denetim geçti; uyarılar: birkaç bozuk yüz, erişim kaynağı uyumu).
- **Hareketler:** `Tools/AssetStudio/demonhand_specs.py` kılıcın V2 tariflerinden türetir: yedi duruş (Idle, Run, Sprint, SprintFast, Dash, Hit, Parry), saldırılar `Hero_DemonHand_RTL`, `_LTR`, `_Slam` (kuruluş kılıçtan %16 uzun, `WeaponComboDefaults` DemonHand ile aynı sıra; bitiriş yere çakılır) ve altı karşılama klibi (`defense_specs.py`). Yeni kural yok: kombo, Ölçü ve dövüş sayıları kod varsayılanlarından gelir.
- **Dilim ve dükkân:** Paket 3 yöntemi. Silah dilimin silah listesindedir (`AstralSliceBuilder.WeaponIds`); WeaponSO `ScriptableObjects/Weapons/GeneratedV2/`'ye yazılır, `WeaponDatabase` ve `ShopStock`'ta 1 altın.

## 6. Dosyalar
| Dosya | İş |
|---|---|
| `Scripts/VFX/Visual3D/DefenseAnimationMatch.cs` | Saf eşleşme, varsayılan tablo, süre sınırı |
| `CombatAnimationLibrarySO.defenseRules`, `CombatAnimationSetSO.defenses` | Veri: kurallar ve silah türü başına klipler |
| `HeroAnimatorDriver.PlayContextualDefense` | Olgudan bağlam, seçim, oynatma |
| `Editor/AssetStudio/AstralAnimBridge.cs` | `kind: parry` + `defenseMove` olan klibi sete savunma klibi olarak kaydeder |
| `Tools/AssetStudio/defense_specs.py` | Karşılama tariflerini her silahın genel Parry tarifinden üretir |
| `Tools/OverhaulHarness/DefenseAnimTests.cs` | Seçim ve kural süresi testleri |

## 7. Üretim ve doğrulama (2026-12-04)
**Klipler:** 54 tariften 47'si fabrika kabulünü geçti ve dilimde (`AstralV2/Hero/Hero_<Silah>_<Hareket>`). Silah başına:

| Silah | RTL | LTR | Saplama | Yukarıdan | Ağır | Kanlı Kabul |
|---|---|---|---|---|---|---|
| Kılıç, Katana, Büyük Kılıç, Tırpan, Savaş Çekici, Çift Hançer, İblis Eli | var | var | var | var | var | var |
| Çift Kılıç | **yok** | var | **yok** | var | var | var |
| Mızrak | **yok** | **yok** | **yok** | var | **yok** | **yok** |

"Yok" olan durumda genel Parry klibi oynar (`defense_specs.py` `EXCLUDE`). Nedenleri: mızrakta uzun sap destek dirseğini her yayda 35-56 derece sıçratıyor (eşik 30; daha uzun klip ve küçük yay da çözmedi); çift kılıçta uzun bıçaklar sağdan sola ve saplamada birbirine değiyor (eşik 0,012 m).

**Testler:**
- Harness: OverhaulHarness 5264 PASS / 0 FAIL (seçim, kural süresi, tampon aynı karede, Kusursuz'da anahtar poz), OmurgaHarness 526 PASS / 0 FAIL. Derleme denetimi iki birimde 0 hata.
- Unity (izole kopya, `-tbParry2D`, kayıt `TempoBlade_AstralTest`): 26/26. Piyade ve Düellocu'ya karşı altı Kusursuz Parry: `slash`, `h_slash` → `Parry_RTL`, `lunge`, `thrust` → `Parry_Thrust`, `vertical_slash` → `Parry_Overhead`; klip temas pozundan başlar, karşılama tam 0,112 sn. Bir önceki koşuda Düellocu'nun mermisi Parry'lendi: saptırma sayıldı, genel klip kaldı. Görüntüler ve rapor `Docs/AssetStudio/onizleme/parry2d/oyun/`. Kullanıcı kayıtları dokunulmadı (önce/sonra özeti aynı).

**Kalan çiftler:** Muhafız yere vuruşu ve ağır inişler yalnız Kanlı Kabul'de görünür; Unity testi Kanlı Kabul'ü ve sıradan (Kusursuz olmayan) Parry'yi oyunda tetiklemedi (harness ve seçim testi kapsıyor). Vahşi ağır zinciri oyunda denenmedi. Mermi saptırma için kural yok (genel klip). Kusursuz Parry'ye özel klip yok (aynı yönün Parry klibi temas pozundan).

**Bilinen eksikler:**
- Mızrağın beş, çift kılıcın iki karşılaması (yukarıdaki tablo).
- İblis Eli'nin efekt profilleri tarif olarak var, dilimdeki efekt varlıkları üretilmedi (render-vfx koşusu; şimdilik varsayılan profil).
- İblis Eli silah denetimi iki uyarı verdi (birkaç bozuk yüz, erişim kaynağı uyumu); hata yok.
- Klipler yalnız dilim (F8) görünümünde oynar; eski görünüm ve F8 düzeni Dalga 4'e kadar korunur.
- Oyunda gözle Play denemesi kullanıcıda.
