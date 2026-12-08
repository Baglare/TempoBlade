# Kaynak kod incelemesi: çözüm durumu (2026-12-08)

7 Aralık 2026 incelemesindeki K01–K63 bulgularının bu turda ne olduğunu kaydeder. Bulguların kendisi
`kaynak-kod-inceleme-2026-12-07.md` ve `-2-` … `-6-` belgelerindedir; burada yalnız durum vardır.

Bu turun sınırları (inceleme belgelerindeki kullanıcı ilkeleri): yeni mekanik yok, geniş refactoring yok,
düzeltmeler dar ve davranışı koruyan türden. "Açık tasarım" maddeleri kullanıcı kararı olmadan kodlanmadı.
Ölçüm ve fırsat maddeleri kod düzeltmesi değildir.

## Doğrulama

- `bash Tools/compile-check.sh`: Assembly-CSharp 0 hata, Assembly-CSharp-Editor 0 hata.
- `bash Tools/OmurgaHarness/run.sh`: PASS=1980 FAIL=0.
- `bash Tools/OverhaulHarness/run.sh`: PASS=5423 FAIL=0.
- **Unity açılmadı, Play Mode ve build denemesi yapılmadı.** Aşağıdaki "Play Mode'da bakılacaklar" listesi
  bu yüzden açık iştir. `PerkHooks.SetExtraBehaviours` ve `AstralGameplayPlaytest` denetimleri harness
  kapsamında değildir.

## Bağımsız ikinci inceleme

Düzeltmelerin diff'i Gemini Neon'a salt okunur olarak iki parça hâlinde incelettirildi (altı hat + birleştirme, iki kez; Önsezi, bir kez).
On üç ayrı bulgudan altısı kodla doğrulanıp düzeltildi, yedisi kodla çelişti ya da kapsam dışı kaldı.

Düzeltilenler:
- K40: birlikte öldürme kararı son odanın son ölümünde koşu bitişinin tek kaydından sonra veriliyordu; bu durumda XP ayrıca kaydedilir (`CompanionField.ResolveKill`).
- K17: `HumanConflictClaim.OnStepQuiet` pencereyi 0 yerine -1'e çeker.
- Önsezi: iptal edilen görülen atış işaretlenir, kimliği bağlanamayan başka mermi o atışa sayılmaz.
- Önsezi: havadaki eski merminin savunması yeni atışın ödül kaydını ezmez.
- Önsezi: hazırlık ile taahhüt arasında çıkmış mermi, atıcı o arada ölse de geri döner.
- K45: smoke testinde gerçek kayıt klasörünün parmak izi okunamazsa sonuç "ölçülemedi" olur (eskiden başarı sayılabiliyordu); klasör değiştiyse çıkış kodu 4 (izolasyon yok).

Reddedilenler (gerekçe):
- "Kapanan tehditte yedek eşleşme her şeyi kabul eder": `ThreatLedger.IsLive` yalnız `Expired` kayıtta false döner; isabet ya da savunmayla kapanan tehdit 6 sn canlı sayılır. Yedek yol yalnız sersemleme/iptal durumunda çalışır (bilinçli).
- "Ödül kümesi erken budanır": defter çözülmüş kaydı 6 sn tutar, okuma penceresi 0,25 sn.
- "`EndRoom` eşzamanlı çağrılıyorsa": `EndRoom` yalnız `Update` içinden yoklanır.
- "Bağlam yokken ek bağlanır": `PerkHooks.Context` her zaman vardır, eski yol da korumasız bağlıyordu.
- "Süit izleyicisi `lastAt` değerini geri yüklemiyor": `OnAccentStarted` `lastAt`'e yazmaz, yalnız `OnAccentLanded` yazar.
- "`aday` seçeneği erken kademede gizlenir": `aday` yalnız Yakınlık altın sahnesinde (Güven kademesinde oynar) geçer; kademe şartı eski `ChooseRomance` ile aynı.
- Pedia/Eğitim Alanı'nda ölü yabancı yankının uçan mermisi: iki alıştırmanın aynı anda açık olmasını gerektirir; önceki davranıştan (her olguyu sayma) daha dar. Dokunulmadı.

## Kodda düzeltilenler

| Bulgu | Ne yapıldı | Ana dosyalar |
|---|---|---|
| K01 | Önceden saptırma işareti düşmana değil işaretlenen atışa (atıcı + planlanan atış anı) bağlı. İptal edilen atışın işareti sonraki atışa taşınmaz, onu bloke etmez. | `AstralSlice/OnseziSystem.Ranged.cs`, `OnseziReadRules.cs` |
| K02 | Yakın dövüş okuması uyarıdaki tehdit kimliğiyle, mermi okuması namludan çıkarken bağlanan mermi kimliğiyle eşleşir. Kimliğin akmadığı yollarda eski sahip + zaman eşleşmesi durur (bilinçli kısmi). | `OnseziSystem.cs`, `OnseziSystem.Ranged.cs` |
| K03 | Önsezi geçmiş sözlükleri saniyede bir budanır, sahne yüklenince temizlenir. | `OnseziSystem*.cs` |
| K04 | Gedik kesişi, Merkez dalgası ve önceden saptırma hazırlıkta değil taahhütte (`AttackStarted` olgusu) uygulanır; `AttackCancelled` gelirse düşer. Gedik denemesi hazırlıkta harcanmaya devam eder. Armağanların hazırlıkta çalışan kısmı (aşağıda) kapsam dışında kaldı. | `OnseziSystem*.cs` |
| K06 | Değişmeyen armağan davranışları yeniden yaratılmıyor; `PerkHooks.SetExtraBehaviours` yalnız çıkanı söker, yalnız yeni geleni takar, sırayı korur. | `Progression/SkillTree/Runtime/PerkHooks.cs`, `SealBoons/SealBoonRun.cs`, `SealBoonCatalog.cs` |
| K09 | Daha yeni sürümle yazılmış kayıt yüklenince dosyaya yazma kapatılır; Hub'da bildirim çıkar. | `Managers/SaveManager.cs`, `SaveMigrations`, `SaveFileIO` |
| K10 | Koşu sonunda ara kayıt kalktı; `EndRun` tek kayıt yapar. | `RunResourceBankService`, `EconomyManager` |
| K17 | İnsan çakışması hazırlıkta ayrılır, taahhütte uygulanır, iptalde bırakılır. | `Progression/Nabiz/PulseRing.cs`, `PulseRingController.cs` |
| K19 | Bestekâr C08 Doğaçlama hakkı ve C10 Süit ilerlemesi iptal edilen vurguda geri alınır. | `EdgePerks.Composer.cs`, `EdgeRules.Cadence2.cs` |
| K21 | Analiz sıfırlama yeni profili kayda yazar; eski profil geri gelmez. | `PlayerStyleAnalyzer` |
| K27 | İkiz mühür nadirlik basamağında gösterilmiyor: teklifte, ödül bildiriminde ve sahiplik listesinde nadirlik adı yerine "İkiz mühür" etiketi çıkar. Güçler ve iç değerler değişmedi. Kullanıcı kararı (2026-12-08, seçenek A). | `SealBoons/SealBoonCatalog.cs`, `SealBoonView.cs` |
| K29 | Uyandırma taş sayısı ilişki bonusu dahil edilerek hesaplanır (%75+5 → 2 taş, %45+5 → 5). | `WeaponProgressionService` |
| K31 | `EnemyBase.Die` önce altın ve ganimet olayını, sonra `RoomManager.OnEnemyDied`'ı çağırır. | `Enemy/EnemyBase.cs` |
| K32 | Tamamlanan koşuda "ulaşılan oda" bir fazla yazılmıyor. | `RunEndRules`, `EconomyManager` |
| K36 | Bitmemiş diyalog sahnesi Esc ile kapanınca seçim etkileri geri alınır. | `NpcConversation`, `NpcDialoguePanel` |
| K37 | Seçilemeyen romantik seçenek gösterilmez. | `NpcConversation`, `IliskiRules` |
| K38 | `EbeTired` penceresi 3 günden 10 güne çıktı, eşik aynı (6'dan çok ölüm): son 9 koşunun 7'sinde ölünce yorgunluk sahnesi tetiklenir. Kullanıcı kararı (2026-12-08, seçenek A). | `Iliski/IliskiRules.cs` |
| K39 | Ozan'ın `sarkimi-dinlemedin` kırgınlığı koruma anında affedilir. | `CompanionRules`, `CompanionField` |
| K40 | "Birlikte öldürme" kararı öldürücü darbenin olgusu geldikten sonra verilir. | `CompanionField`, `CompanionRules` |
| K41 | Kademe kapısı anılarının en yenisi 24'lük budamadan muaf. | `IliskiRules` |
| K44 | Smoke testi kayıt sandbox'ına girmeden çalışmaz; kayıt klasörünün parmak izi önce/sonra karşılaştırılır. | `AstralSlice/PlayerBuildSmoke.cs` |
| K45 | Smoke testinin başarı koşulu adım adım notlanır; çıkış kodları 0 başarı, 2 başarısız, 3 ölçülemedi, 4 izolasyon yok. | `PlayerBuildSmoke.cs`, `PlayerBuildSmokeRules.cs` |
| K46 | Uyarı halkaları tek paylaşılan malzeme kullanır. | `AstralArenaProps` |
| K47 | `AstralLook` yok olan nesne kayıtlarını 120 karede bir atar. | `AstralLook` |
| K51 | Asgari kısım: smoke testi izolasyonsuz çalışmaz. Yayın ayrımı kararı aşağıda. | `PlayerBuildSmoke.cs` |
| K54 | "Sıfırla" yalnız açık sekmenin ayarlarını sıfırlar. | `TempoSettings`, `TempoSettingsPanel` |
| K55 | Sıfırlamada kalite, pencere kipi ve çözünürlük için açık varsayılanlar uygulanır (çözünürlük: ekranın yerel çözünürlüğü). | `TempoSettings` |
| K56 | Çakışan tuş ataması reddedilir, kırmızı uyarı çıkar; Esc ve TAB atanamaz. | `UI/Theme/TempoKeybindRules.cs`, `TempoSettingsPanel` |
| K57 | Ters Nabız'da doğru jeton parlar. | `UI/OlcuNabizHUD.cs`, `PulseRing.SteppedSlot` |
| K58 | Savaşın Yankıları ganimeti koşu sonu anlık görüntüsünden okur. | `EconomyManager`, `SavasinYankilariPanel` |
| K61 | `sealSeen` sahne ve koşu sınırında temizlenir. | `TempoPediaBook` |
| K62 | Son hasar bağlamı sahne ve koşu sınırında temizlenir. | `TempoPediaBook` |
| K63 | Alıştırma yalnız kendi yankısından gelen olguyu sayar; Eğitim Alanı'nda aynı düzeltme. | `TempoPediaTrials`, `PediaRules`, `Iliski/Runtime/TrainingArea.cs` |

Ayrıca manuel bulgu M01'in metni düzeltildi: "Yankı hasar vermez. XP ve ganimet vermez; alıştırma ilerlemesi kaydedilir."

## Kullanıcı kararı bekleyenler (kodlanmadı)

| Bulgu | Karar |
|---|---|
| K05 | Önsezi ayarı can yenilemesini ve Mühürdar teklif havuzunu da değiştiriyor: görsel ayar ile oyun kuralı ayrılacak mı? |
| K07 | Sahip olunan armağanın tekrar verilmesi (nadirlik artışı) isteniyor mu? |
| K08 | Önsezi ve Mühürdar ek hasarları birincil `TakeDamage` yolunda: denge kırabiliyor, birincil olgu yayımlıyor. Hangi etkiler ikincil yola geçecek? En net aday Merkez dalgası. |
| K18 | Ters Nabız yönünün oda geçişinde ileriye sıfırlanması kasıtlı mı kalacak? |
| K24 | Skill Tree değişikliklerinde "kaydetmeden önce geri al" isteniyor mu (M22)? |
| K25 | Koşu başına tohum yok: `EncounterDensityLayer` tohumuna kayıt tohumu ve gün katılırsa aynı oda her koşuda farklı kurulur. Tek satırlık değişiklik, denge etkisi var. |
| K26 | Kapı ödüllerinin oda temizlenince verilmesi (Ön-Tempo girişte) kasıtlı mı? |
| K28 | Mühür kapısının hep ilk kapı konumunda olması değişecek mi? |
| K35 | Elyra'nın mahalle görevi hiç tetiklenmiyor: "mahalle" hangi oda? Adaylar `Route_Demon_01`–`04`. Rota yalnız İblis formunda; İnsan formundaki oyuncu bu göreve ulaşamaz. |
| K42 | Romantizm öncesi kırgınlıklar ayrılık sayacına dahil mi kalacak? |
| K43 | Ozan görevi "son boss'a kadar götür" diyor, kod herhangi bir odada çağrılmış olmayı yeterli sayıyor. |
| K51 | Smoke testi yayın build'inde kalacak mı? (a) zorunlu izolasyonla kalsın (şu anki durum), (b) `TB_SMOKE` tanımı arkasına, (c) Developer Mode'a taşınsın. |
| K59, K60 | Donan Saniye süreleri, atlama eşiği ve "biliniyor" sayma kuralı. |

## Ölçüm, fırsat ve ertelenenler (dokunulmadı)

K11–K16, K23, K30, K33, K34, K48–K50, K52, K53: ölçüm, izleme ya da fırsat maddeleri; kod düzeltmesi değil.
K20 (silah ritim kitleri): içerik işi. K22 (silah kimliğinin görünen adla eşleşmesi): geniş veri değişikliği,
"şimdi geniş refactoring yok" ilkesiyle ertelendi.

## Düzeltmelerde açık kalan küçük noktalar

- K04: mühür armağanlarının `OnAttackStarted` ile hazırlıkta çalışan kısmı (`SealBoonBehaviour` savuruş kancası, İkinci Gölge) hâlâ hazırlıkta.
- K09: `DeleteSave()` ileri sürüm dosyasını hâlâ siler (çağıranı yok).
- K31: eşya ganimeti bir kare sonra çözülür ve ikinci `EndRun` ile yatar; oda dışı düşmanın geç altını yatmaz.
- K32: eski kayıtlardaki bir fazla değerler için göç yok.
- K41: kapı anısı daha önce budanmış kayıt için onarım yok.
- K55: sabit 1920x1080 yerine ekranın yerel çözünürlüğü seçildi.
- K56: çakışmada takas yok, yalnız ret; F8 ayrılmış tuşlar arasında değil.
- K17: "ÇAKIŞMA!" yazısı artık basışta değil taahhütte çıkar.
- Smoke testi `Room_01`'i denetler (`SaveSandbox.Active` altında ortak bölüm atlanıyor).
- Yeni dosyaların `.meta` dosyalarını Unity ilk açılışta üretir; commit'lenmeli:
  `UI/Theme/TempoKeybindRules.cs`, `AstralSlice/PlayerBuildSmokeRules.cs`, `AstralSlice/OnseziReadRules.cs`.

## Play Mode'da bakılacaklar

1. Mühürdar: armağan alınca önceki armağanların sayaçları ve bekleme süreleri sürüyor mu (K06; `-tbMuhur`).
2. Önsezi: iptal edilen atıştan sonraki atış işaretsiz geliyor mu; saldırıya basıp Dash ile iptal edince Gedik, dalga ve önceden saptırma uygulanmıyor mu (K01, K04). `AstralGameplayPlaytest` içindeki `oncedenSaptirma`, `gedikDarbeyiKeser`, `merkezDalgasi` zamanlamaya duyarlı olabilir.
3. Nabız: İnsan çakışması iptal edilen saldırıda harcanmıyor mu; Ters Nabız'da doğru jeton parlıyor mu (K17, K57).
4. Koşu sonu: son odanın son düşmanının altını ve ganimeti Savaşın Yankıları'nda görünüyor mu; ulaşılan oda sayısı doğru mu (K31, K32, K58).
5. Diyalog: seçim yapıp Esc ile çıkınca etki geri alınıyor mu; ikinci romantik seçenek gizli mi (K36, K37).
6. Yoldaş: birlikte öldürme ve "çalınan öldürme" doğru ayrılıyor mu (K40).
7. Ayarlar: sekmeye özel sıfırlama, çakışan tuş reddi, sıfırlamada pencere ve çözünürlük (K54–K56).
8. Pedia: Hub'da alıştırma yalnız kendi yankısıyla ilerliyor mu (K63).

## İnceleme sırasında görülen, kapsam dışı bırakılanlar

- `BlacksmithUI.cs:370` alt yazısı +5 bonus dökümünü göstermiyor.
- `Hurt()` hasar sayısını iki kez gösteriyor olabilir.
- `OnseziSystem.Area.cs` içinde doğrudan `AddTempo` çağrısı var (omurga kuralına aykırı).
- `demiri-dinlemiyorsun` ve `demonking-oldu` kırgınlıklarının af yolu yok; `yirmi-yil-alay` ve `lilith-sirri` hiç başlatılmıyor.
- Nesne başına `new Material` adayları: `EnemyKamikaze.cs:227`, `TrapArea.cs:65`, `CombatFeedbackDirector.cs:303`, `SecondKeeperScript.cs:275`.
- Doğrulanmamış şüphe: Hub'da dövüş girdisi kapalıysa Pedia "Dene" alıştırması Eğitim halkası dışında tamamlanamayabilir.
