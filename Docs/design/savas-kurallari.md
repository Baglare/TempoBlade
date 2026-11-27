# Genel savaş kuralları (kural kitabı)

Güncelleme: 2026-11-27. Yol haritası 3c. Kod okumasıyla derlendi; Unity'de oynanmadı, commit yok.
Amaç: Her düşmanın ve oyuncunun uyduğu ortak kurallar tek yerde görünsün; yenileri tek yerden ayarlansın.

## 1. Yeni merkezi sistem: `CombatRulesSO`

Dosya `ScriptableObjects_Data/CombatRulesSO.cs`, erişim `CombatRules`. Asset isteğe bağlı: menü `TempoBlade/Savas Kurallari/Ayar Asset'ini Olustur veya Sec` → `Resources/CombatRules.asset`. Asset yoksa kod varsayılanları kullanılır.

### 1a. Baskı (tek zorluk değeri)
Bütün kaynaklar toplanır, rahatlama düşülür, sonuç 0 ile 1.2 arasına sıkıştırılır:

| Kaynak | Değer |
|---|---|
| Tempo T0 / T1 / T2 / T3 | 0 / 0.15 / 0.35 / 0.6 |
| Oda zorluğu Kolay / Normal / Zor | −0.15 / 0 / +0.2 |
| Karşılaşma Normal / Elit / Mini boss / Boss | 0 / +0.1 / +0.15 / +0.2 |
| Elit düşmanın kendisi | +0.15 |

Baskının etkileri (baskı 0'da hepsi 1, baskı 1'de aşağıdaki değer):
- Düşman bekleme süresi ×0.8: daha sık saldırı. `EnemyBase.GetEffectiveCooldownDuration` üzerinden bütün düşmanlara uygulanır.
- Düşman hareket hızı ×1.1. `EnemyBase.GetEffectiveMoveSpeed` üzerinden.
- Baskı 0.85'in üstündeyse yakın dövüş saldırı sırasına +1 yer.

**Adalet kuralı:** Baskı uyarı sürelerini asla kısaltmaz. Zorluk saldırının sıklığından ve kalabalıktan gelir, görmeden yenen vuruştan değil.

Örnekler: T0 normal oda → baskı 0, bugünkü oyun. T3 normal oda → 0.6 (bekleme ×0.88, hız ×1.06). T3 boss odası → 0.8.

### 1b. Adaptif rahatlama (Savaş Okuyucu'nun oyun genelindeki ilk küçük kullanımı)
Oyuncu bu run'da en az 8 tehdit gördüyse ve tehdit başına hasar oranı 0.35'in üstündeyse baskı en çok 0.35 düşer. Ayna boss dışındaki ilk "dünya oyuncuya tepki veriyor" katmanı bu. Kapatma: `adaptiveRelief`.

### 1c. Adil uyarı
- Normal saldırı en az 0.22 sn, ağır (kızıl) saldırı en az 0.35 sn uyarı verir (`CombatRules.FairWindup`).
- Uygulanan yerler: Melee normal kombo, elit Melee Rend, Duelist saldırısı, Boss kombosu.
- **Düzeltilen açık:** Elit Rend'in 2. darbesi ekranda 0.12 sn uyarı gösterip 0.01 sn'de iniyordu. Artık gösterilen uyarı ile gerçek vuruş anı aynı ve en az 0.22 sn.

### 1d. Parry'lenen düşman
Normal düşman 0.45 sn sendeler, boss 0.25 sn kesilir. Eskiden Melee'de ve parry perk'lerinde elle yazılıydı; artık `CombatRules.ParriedStun`.

## 2. Mevcut ortak kurallar (yerinde duranlar)

| Kural | Değer | Yer |
|---|---|---|
| Tempo eşikleri | T1 40, T2 70, T3 90 | `TempoManager` |
| Tempo düşüşü | 6/sn; düşüş öncesi bekleme T0 4 / T1 2.8 / T2 1.9 / T3 1.1 sn | `TempoManager` |
| Hasar alınca tempo | T3 → T3 eşiğinin altına; T2 −15 (T1'in altına inmez); T1 −10; T0 −5 | `TempoManager.ApplyDamagePenalty` |
| Oyuncu hız çarpanı | 1 / 1.1 / 1.25 / 1.5 | `TempoManager` |
| Oyuncu hasar çarpanı | Forma göre (Karma 1 / 1.2 / 1.5 / 2) | `HeroFormProfile` |
| Oyuncu vurulduktan sonra koruma | 0.2 sn | `PlayerCombat.TakeDamage` |
| Parry penceresi | 0.18 sn (tempo hızına bölünür), her blokta +0.12, en çok 0.6 | `ParrySystem` |
| Mükemmel parry | +20 tempo | `TempoManager.gainOnPerfectParry` |
| Karşı saldırı penceresi | 0.5 sn; yakın blok +%15, mermi +%10 | `ParrySystem` |
| Kılıç çarpışması | +15 tempo, 1000 denge hasarı, düşman 0.5 sn sendeler, sonraki vuruş +%75 | `BladeClash` |
| Erken çarpışma penceresi | T0 .16 / T1 .13 / T2 .10 / T3 .07 sn (boss hariç) | `BladeClash` |
| Çarpışma koruması | 0.35 sn o düşmanın vuruşu hasar vermez | `BladeClash` |
| Çarpışma zinciri | her çarpışma +0.2 sn, en çok 1.4 sn | `BladeClash` |
| Kızıl saldırı | Parry'lenmez; kaçılır ya da çarpışılır | `EnemyPlayerHitUtility` |
| Yakın dövüş saldırı sırası | T0–T1 2, T2–T3 3; elit +1; yüksek baskıda +1; boss dışı; uzaklar serbest | `EnemyAttackCoordinator` |
| Düşmanın tempoya tepkisi | Her türün kendi `*TempoConfig`'i (hız, uyarı, bekleme çarpanları) | `Enemy/Enemy*.cs` |

## 3. Gözden geçirmede bulunan tutarsızlıklar (sonraki işler)
1. **Parry tepkileri dağınık:** 4 düşman (`Boss`, `Caster`, `Duelist`, `Warden`) kendi `IParryReactive` tepkisini yazıyor. Diğerleri ya `ParryPerkController` üzerinden ya da kendi özel saldırılarında (Assassin ağır, Dasher atılma, Duelist kalkan vuruşu) sabit süreyle sersemliyor. Hedef: tek bir "parry sonucu" tablosu (normal / mükemmel / mermi × düşman sınıfı).
2. **Parry penceresi tempoyla daralıyor:** T3'te 0.18 / 1.5 = 0.12 sn. **Karar (kullanıcı, 2026-11-27): bilinçli zorluk olarak kalıyor.** İnsan'ın penceresi ×1.2 ile kısmen dengeliyor.
3. ~~Zaman ölçeği çakışması~~ **düzeltildi** (hissiyat aşaması, [hissiyat.md](hissiyat.md)).
4. **Düşman tempo ayarları her türde ayrı sınıf:** Bu bilinçli (türün kimliği), ama ortak alanlar (hız, uyarı, bekleme) baskı sistemine taşınırsa tek yerden dengelenebilir. Şimdilik dokunulmadı.
5. **Uyarı alt sınırı** yalnız 4 saldırıda uygulandı. Assassin, Dasher, Warden ve Kamikaze uyarıları da gözden geçirilmeli (testte ölçülecek).
