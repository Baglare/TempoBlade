# Dövüş animasyon altyapısı

27 Kasım 2026. Amaç: kahramanın her silah türü ile her düşman saldırısının farklı animasyona girebilmesi; kılıç çarpışmasında iki tarafın, kimin nereden vurduğuna göre farklı tepki vermesi. Oynanış kuralları değişmedi; hasar, parry ve çarpışma sonuçları aynı.

## Nasıl çalışır

1. **Her saldırının bir hareket şekli var** (`AttackMotion`): sağdan sola, soldan sağa, yukarıdan, aşağıdan, saplama, dönerek, ezme, kalkan darbesi, atılma, büyü, atış. Yönler saldıranın kendi sağına/soluna göredir.
   - Kahraman: silahın kombo adımında `Hareket (motion)` alanı. `Auto` bırakılırsa vuruşlar sırayla sağ-sol gider, atılma vuruşu saplama olur.
   - Düşman: kod `TelegraphAttack(..., motion, attackId)` ile bildirir. Belirtilmezse sırayla sağ-sol, ağır (kızıl) saldırı yukarıdan sayılır.
   - Ekranda görünen savuruş yayının yönü de bu bilgiden gelir; animasyon ile vuruş alanı aynı tarafa gider.
2. **Klipler veride durur.** `Resources/CombatAnimationLibrary` (kütüphane) şunları tutar:
   - Kahraman: silah türü → animasyon seti.
   - Düşman: düşman tipi → animasyon seti.
   - Çarpışma kuralları ve tepki pozları.
3. **Çarpışma eşleşmesi** (`ClashChoreography`): (kahramanın silahı + hareketi) × (düşman + saldırısı). Önce kütüphanedeki en özel kural aranır; yoksa yön mantığı çalışır.
4. Klip verilmemiş hareketlerde en yakın klip, o da yoksa Animator Controller'daki genel saldırı oynar. Tepki klibi yoksa kemiklere kısa bir poz uygulanır; yani yeni klip eklemeden de eşleşmeler birbirinden ayrışır.

## Yön mantığı (kural yokken)

İki dövüşçü birbirine bakar; birinin sağı ötekinin soludur.

| Kahraman | Düşman | Kahramanın tepkisi | Düşmanın tepkisi |
|---|---|---|---|
| Sağdan sola | Sağdan sola | Bıçak sağa geri seker | Bıçak sağa geri seker (kafa kafaya) |
| Sağdan sola | Soldan sağa | Vuruşu sürdürür | Bıçağı gittiği yöne sürüklenir |
| Yukarıdan | Yatay | Vuruşu sürdürür | Bıçak aşağı bastırılır |
| Yatay | Yukarıdan | Geriye yaslanır | Bıçak yana savrulur |
| Yukarıdan | Yukarıdan | Kilitlenme | Kilitlenme |
| Herhangi | Saplama | Vuruşu sürdürür | Saplama yana itilir |
| Saplama | Yatay | Bıçak yana savrulur | Geriye seker |
| Herhangi | Ezme, kalkan darbesi, atılma | Sarsılıp geri savrulur | Silah yukarı seker |

Silah ağırlığı tepkinin büyüklüğünü değiştirir (büyük kılıç 1.35, tırpan 1.25, çift bıçak 0.85).

## Yeni klip eklemek

Klipleri Mixamo'dan "FBX for Unity, Without Skin" olarak indir, aşağıdaki adla klasöre koy, sonra `TempoBlade/Animasyon/Dovus Animasyon Kutuphanesini Kur` menüsünü çalıştır.

| Klasör | Dosya adı | Örnek |
|---|---|---|
| `Art/Animations/Hero/` | `Hero_[Silah_]Hareket[N]` | `Hero_Greatsword_Overhead.fbx`, `Hero_Spear_Thrust2.fbx` |
| `Art/Animations/Hero/` | `Hero_[Silah_]Clash_Tepki` | `Hero_Clash_RecoilLeft.fbx`, `Hero_Katana_Clash_Bind.fbx` |
| `Art/Animations/Enemies/` | `Enemy_Tip_Hareket[_kimlik]` | `Enemy_Duelist_Overhead_cleave.fbx` |
| `Art/Animations/Enemies/` | `Enemy_Tip_Clash_Tepki` | `Enemy_Melee_Clash_Stagger.fbx` |

- Silah: `Sword`, `DualBlades`, `Greatsword`, `Spear`, `Katana`, `Scythe`, `DemonHand`. Yazılmazsa klip bütün silahların varsayılanı olur.
- Hareket: `RTL`, `LTR`, `Overhead`, `Rising`, `Thrust`, `Spin`, `Slam`, `Bash`, `Lunge`, `Cast`, `Shot`.
- Tepki: `RecoilBack`, `RecoilLeft`, `RecoilRight`, `BladeDown`, `BladeUp`, `Bind`, `FollowThrough`, `Stagger`.
- Düşman tipi: `EnemySO` asset adının `Enemy_` sonrası (`Melee`, `Duelist`, `Warden`, `Assassin`, `Boss`...).
- Düşman saldırı kimlikleri (kodda tanımlı): `rend`, `rend_heavy` (elit Melee), `cleave` (Duelist), `punish` (Warden), `stab` (Assassin), `dash`, `fan`, `ground_slam`, `leap`, `delayed`, `shadow_dash` (Boss).

Menü tekrar çalıştırılabilir: klip listeleri klasörden yeniden kurulur, elle ayarlanan hız ve darbe anı korunur; çarpışma kuralları ve tepki pozlarına dokunulmaz.

## Mevcut klipler

Sağ elin yörüngesi Blender'da ölçülerek sınıflandırıldı.

| Klip | Hareket | Darbe anı |
|---|---|---|
| `Hero_Slash1` | Sağdan sola (çapraz aşağı) | 0.41 |
| `Hero_Slash2` | Soldan sağa (ters el, yükselen) | 0.49 |
| `Hero_Slash3` | Yukarıdan | 0.55 |

Saplama, dönerek vuruş, büyü ve atış için klip yok; şimdilik en yakın klip oynar.

## Özel çarpışma kuralı yazmak

Kütüphane asset'inde `Clash Rules` listesine satır ekle. Boş bırakılan alan "hepsi" demektir; en çok alanı dolu olan kural kazanır. Menü ilk kurulumda beş örnek kural ekler (Duelist yarması → kilitlenme, Warden gürzü → kahraman sarsılır, Assassin saplaması → yana savma, büyük kılıç yukarıdan → ezme, çift bıçak → hızlı kilit). Kurala özel klip de verilebilir.

Tepki pozları (`Reaction Poses`) aynı asset'te derece cinsinden ayarlanır: X öne/arkaya eğilme, Y sağa/sola dönme; karakterin kendi uzayında.

## Kod haritası

| Dosya | İş |
|---|---|
| `Combat/AttackMotion.cs` | Hareket türleri, yay yönü, düşman uyarı ayrıntısı |
| `ScriptableObjects_Data/CombatAnimationSetSO.cs` | Set, klip seçimi (hareket, kimlik, kombo adımı, yakın hareket) |
| `ScriptableObjects_Data/CombatAnimationLibrarySO.cs` | Kütüphane, çarpışma kuralı, tepki pozu |
| `VFX/Visual3D/ClashChoreography.cs` | Eşleşme çözümü ve yön mantığı |
| `VFX/Visual3D/CombatAnimationPlayer.cs` | Klibi Controller'ın üstünde oynatma (Playables), prosedürel poz |
| `VFX/Visual3D/HeroAnimatorDriver.cs`, `EnemyAnimatorDriver.cs` | Oynanış olaylarını animasyona bağlama |
| `Editor/CombatAnimationSetup.cs` | Klip adlarından set ve kütüphane kurulumu |

## Doğrulanmayanlar

Kod Unity'nin derleyicisiyle hatasız derlendi; Unity'de oynanarak denenmedi. İlk denemede bakılacaklar: klibin Controller'ın üstüne düzgün karışması, vuruş penceresiyle klibin darbe anının çakışması (`HeroAnimatorDriver.maxImpactDelay`), tepki pozlarının yönü ve büyüklüğü.
