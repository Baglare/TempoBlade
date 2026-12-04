# Paket 5 — arena nesneleri (Hat C notu)

Kod: `AstralSlice/AstralArenaProps.cs` (çalışma anı), `AstralSlice/AstralRoom.cs` (kurulum), `AstralSlice/AstralArenaCatalog.cs`
(eşleme + yarık kuralları), `Combat/ProjectilePassThrough.cs`, `AstralSlice/IRiftFallImmune.cs`.
Test: `Editor/AssetStudio/AstralGameplayPlaytest.cs`, odalar senaryosu 5b (Room_01, Yıldız Meydanı).
Nesneler yalnız yeni görünümde kurulur (AstralRoom editör yolu); F8 / V1 düzeninde yoktur.

## Üç nesne

| Nesne | Tetik | Etki | Oyuncuya |
|---|---|---|---|
| Asılı levha | Çivinin üstüne kılıç savuruşu (`PlayerCombat.OnAttackStarted`; nesne `IDamageable` değil → Tempo/XP/isabet olgusu yok) | 0,75 sn görsel uyarı halkası, düşer; altındaki düşmana en çok canın %45'i (boss/mini boss %6) ikincil hasar + 1,4 sn sersemletme; düştüğü yerde siper olur | Zarar vermez |
| Kristal siper | 3 savuruş | Kırılınca çevresine %20 (boss %4) ikincil hasar + itme (`EnemyKnockback.Push`, boss/mini boss itilmez); siper kalkar | Zarar vermez |
| Yarık | Kenarında, yarığa doğru gelen **ağır** darbe | Düşman yarığa çekilir ve ölür | Katı sınır, düşmez |

## Ana oturumun koşulları (2026-12-04) ve karşılıkları

1. **Yol haritası:** `Docs/design/yol-haritasi.md` Hat C dalında `e01882b2` hâline geri alındı; notlar bu dosyada.
2. **Ölüm yolu:** düşen düşman `EnemyBase.TakeSecondaryDamage(can + en çok can)` ile ölür → `TakeDamage` → `Die()`.
   `Die` şunları yayınlar: `EnemyBase.OnAnyEnemyKilled`, `RoomManager.OnEnemyDied` (oda temizleme sayacı), altın,
   `EnemyBase.OnEnemyRewardDeath`. `Destroy` doğrudan çağrılmaz. Hasar ikincil olduğu için (`isSecondary`) Tempo ve birincil
   ödül yoktur. Test `yarigaDustu` ölüm olayını (`OnAnyEnemyKilled`) dinleyerek doğrular.
3. **Ağır vuruş:** silah adı/türü okunmaz. Ölçüt `EnemyDamageResult`'tadır: `didBreak || balanceBroke` ya da
   `max(originalStabilityDamage, payload.stabilityDamage) >= maxStability × heavyPressure01`.
   Denge baskısı oyuncu vuruşunda `hasar × WeaponResolvedStats.stabilityDamageMultiplier × eylem çarpanı` (Dash/karşılık/
   bitirici `dashAttack/counter/finisherStabilityMultiplier`) olarak hesaplanır; Hat A silah değerlerini değiştirince kural
   kendiliğinden izler. **Eşik:** `AstralArenaCatalog.rift.heavyPressure01 = 0,3` (düşmanın en çok dengesinin %30'u, veride).
   Eylem bayrakları (bitirici, karşılık, Dash) tek başına ağır saymaz; test hafif bitirici darbenin düşürmediğini doğrular.
4. **Muafiyet:** `AstralArenaCatalog.rift.normalFalls = true`, `eliteFalls = true`. Elitler tutunarak düşer (kullanıcı kararı 2026-12-04): kenarda ağır darbe alan elit hemen düşmez, `eliteTeeterSeconds` (1,1 sn) boyunca kenarda tutunup sendeler; yerinde sabit ve sersemdir. Bu sürede gelen ikinci bir birincil vuruş (ağır olması ya da yarığa bakması gerekmez; aynı savuruşun ilk 0,18 sn'deki isabetleri sayılmaz) onu düşürür. Gelmezse elit toparlanır ve yarıktan geri itilir.
   Boss ve mini boss hiç düşmez: `EnemySO.combatClass` (veri) üzerinden, tip adıyla değil. Tek tek muafiyet için
   `IRiftFallImmune` arayüzü (düşman nesnesindeki bir bileşen `RiftFallImmune = true` döndürürse düşmez).
5. **Oyuncu düşmez:** yarığın çarpışma çokgeni (yerleşimde `blockers` içinde `rift`, yarıçap 3,84 m; görünen delik 4,3 m)
   katı `PolygonCollider2D`'dir. Yürüyüş fizikle, Dash `PlayerController.MoveStep` içindeki gövde yoklamasıyla durur.
   Test `yarikOyuncuyuTutar`: kenardan içeri Dash kabul edildi, oyuncu 1,32 ilerledi, yarığa girmedi.
6. **Duyuru ve ses:** nesneler kendi yazısını/popup'ını açmaz, ses çalmaz, darbe hissi (hitstop/sarsıntı) çağırmaz.
   Levha uyarısı yalnız görseldir (yerde mor halka, `LineRenderer`). Ölüm sesi `Die` içindeki `AudioEventId.EnemyDeath`'tir.
   Birleştirmeden sonra bağlanacak duyuru/ses listesi aşağıda.
7. **Yol bulma:** projede NavMesh yok. Düşman yürüyüşü `EnemyLocomotion` engel yoklamasıdır (`IsOpen`: katı, dinamik
   olmayan çarpıştırıcı = engel; önü kapalıysa yana kaydırma, olmazsa durma). Yarık ve kristal siper katı engel olduğu için
   düşman kendiliğinden yarığa yürüyemez ve içine itilemez (yalnız `AstralArenaProps` düşüşü taşır). **Açık konu (3D):**
   gerçek dolanma yolu yok; büyük yarığın arkasındaki oyuncuya giden düşman kenarda yana kayar ya da durur. Bu yapay zekâ
   kodunu değiştirmeden çözülemez, yarık yapay zekâsı işiyle (3D) birlikte ele alınmalı.
8. **Mermi:** kristal siper katı çarpıştırıcıdır; `Projectile` (Caster, Dasher, Deadeye ve oyuncunun yansıttığı mermi —
   aynı sınıf) katı engelde kapanır → düşman mermisini de oyuncununkini de keser. Yarık ise boşluktur: `ProjectilePassThrough`
   işareti taşır; `Projectile`, `BossProjectile` ve mermi nişanı (`EnemyLineOfSightUtility.HasLineOfSight`) içinden geçer,
   yakın dövüş görüşü (`HasSolidLineOfSight`) ve yürüyüş için engel kalır. Test `yarikMermiGecer`.

## Bulgu (Paket 5 dışı, önceden var)

- Projede `Environment` adlı katman yok (`ProjectSettings/TagManager.asset`). Arena ve dilim engelleri Default katmandadır.
  `Projectile` katı her engelde zaten kapanır; ama `BossProjectile` yalnız `Environment` katmanına bakar, bu yüzden boss
  mermileri **duvarlardan ve siperlerden geçer**. Kristal siper boss mermisini kesmez. Düzeltme boss/mermi sahibinin işi.

## Birleştirmeden sonra bağlanacak duyuru (`CombatCallout`) ve ses (`AudioManager`) listesi

| An | Ses | Duyuru |
|---|---|---|
| Çiviye vuruldu (levha uyarısı başladı) | taş çatırtısı / zincir gerilmesi, kısa | yok (görsel halka yeter) |
| Levha yere çarptı | ağır taş çarpması; darbe hissi gerekirse `ImpactDirector` üzerinden küçük sarsıntı | yok |
| Levha düşman ezdi | (çarpma sesi yeter) | isteğe bağlı kısa "EZİLDİ" |
| Kristale her vuruş | kristal çınlaması (vuruş sayısıyla perde yükselir) | yok |
| Kristal kırıldı | cam/kristal patlaması | isteğe bağlı |
| Düşman yarığa düştü | düşüş uğultusu (ölüm sesi `Die` içinde zaten çalar) | isteğe bağlı kısa "UÇURUM" |
| Oyuncu yarık kenarına çarptı / Dash durdu | yok (mevcut Dash engel davranışı) | yok |

## Sayılar

`AstralArenaProps`: `SlabWarn 0,75`, `SlabFall 0,28`, `SlabDamage 0,45 / Boss 0,06`, `SlabStun 1,4`, `BurstDamage 0,2 / Boss 0,04`,
`BurstPush 1,4`, `RiftEdge 1,1 m`, `RiftAim 0,35`. Veride: `AstralArenaCatalog.rift` (`heavyPressure01`, `normalFalls`, `eliteFalls`).
