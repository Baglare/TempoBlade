# Silah Kimliği (yol haritası 1B)

Durum: kod yazıldı (dal `hat-a/denge-silah-kimligi`). Harness (WI-1..6) ve izole Unity Aşama 4 testi (24/24, kimlik kontrolleri dahil) geçti; oyunda elle denenmedi.

Ekran görüntüleri (izole Unity, 1600×900): [dükkân](silah-kimligi/dukkan.png), [dükkân yakın](silah-kimligi/dukkan_yakin.png), [demirci](silah-kimligi/demirci.png), [istatistik](silah-kimligi/istatistik.png).

Her silahın altı eksenli bir çizelgesi var. Değerler silah verisinden hesaplanır, elle girilmez: silahın hasarı, aralığı, menzili, tür profilleri veya kombosu değişirse çizelge de kendiliğinden değişir.

## Nerede görünür

| Pencere | Dolgu (ana) | Üstüne çizilen kenar | Cümle |
|---|---|---|---|
| Dükkân | seçilen silah teklifi, mor | elindeki silah, camgöbeği | malın kimliği |
| Dükkân (silah seçili değil) | elindeki silah, camgöbeği | — | elindekinin kimliği |
| İstatistik | elindeki silah, camgöbeği | raftaki hayalet, mor **kesik** (kılıçtaki hayalet çizgisiyle aynı dil) | hayalet seçiliyse hayaletin (adıyla), değilse elindekinin |
| Demirci | şimdiki seviye, camgöbeği | dövülürse varılacak seviye, altın | "Bu dövüş en çok X'i büyütür." + kimlik |

Kutu yan sütundadır ("SİLAH KİMLİĞİ"). Dükkânda işlem kutusunun hemen altında ve hep açıktır: seçimle açılıp kapansaydı tıklanan stok listesi 300 px kayardı. Demircide Döv düğmesinin altındadır; işlem kutusunu aşağı itmesin diye.

## Özgün dokunuş: zaaf çatlağı

Cümlesi yazılan silahın ölçüye göre en zayıf ekseninde, çokgenin köşesinden dışarı kızıl, kırık bir çizgi çıkar ve o eksenin adı kızıl yazılır. En güçlü eksenin adı kalın beyazdır. Çizelge bir istatistik ağı değil, silahın nereden kırıldığını gösteren bir parça gibi okunur (Astral Fracture). Değer değişince çokgen eski şeklinden yenisine 0,28 sn içinde akar (duraklatılmış pencerelerde de çalışır).

**Risk:** çatlak süs gibi algılanıp anlamı kaçabilir; ya da kızıl, "savaşta kızıl yalnız kritik tehdit" kuralını sulandırıyor gibi görünebilir (burası savaş alanı değil, atölye penceresi). Tutmazsa çatlak kaldırılır, yalnız kızıl eksen adı kalır.

## Eksenler (0..1, bütün silahlar aynı ölçekte)

Zaman modeli `PlayerCombat.BeginAttackAction` ve `Tools/Balance/denge_hesap.py` ile aynıdır: adım süresi = hazırlık + etkin + toparlanma × geçiş oranı (`ActionSpec.RecoveryForCadence`).

| Eksen | Kaynak |
|---|---|
| Hız | saniyedeki hasar anı (log ölçek 0,5–4,5) %75 + ilk darbenin gelme süresi %25 |
| Erişim | `attackOffset + range` (tür çarpanlarıyla) + adımların ortalama `rangeBonus`'u; 1,3–2,7 |
| Clash | `ClashChoreography.WeaponWeight` × adım ağırlığı (ağır 1,3, hafif 0,85; `CombatCoreRules.clash`) |
| Gard baskısı | hasar anı başına gard hasarı (`blockGuardMult` hafif/normal/ağır); log 8–120. Saniyelik değil: gard yenilenir, onu tek darbenin ağırlığı yener. Sıklık Hız ekseninde |
| Alan kontrolü | savuruşun taradığı daire dilimi (yay × erişim²) |
| Akıcılık | kombo penceresi %35, ritim/toparlanma çarpanı %35, taahhütlü adım payı %15, ıska cezası %15 |

Hesap saf C#'tadır (`UI/WeaponIdentity/WeaponIdentityMath.cs`), Unity köprüsü `WeaponIdentity.cs`. Testler: `Tools/OverhaulHarness/WeaponIdentityTests.cs` (WI-1..6).

## Cümle

Ölçü, başlangıç kılıcının denge değerleriyle (20 / 0,5 sn / 0,95) kurulan sanal kılıçtır. Silahın ölçüden en çok öne çıktığı ve en çok geri kaldığı eksen seçilir:

- fark ≥ 0,10: kesin ifade ("Hızlı: rakip toparlanmadan yeniden vurursun", "her savuruş uzun bir taahhüt")
- 0,025–0,10: "biraz" ifadesi ("Ölçüye yakın, erişimi biraz daha uzun; ama biraz daha yavaş.")
- ikisi de yoksa: "Ölçü silahı: her işi orta yapar; hiçbir şeyde öne çıkmaz."

1. tur denge değerleriyle (+0) çıkan cümleler:

| Silah | Cümle |
|---|---|
| Yetim Çelik | Ölçü silahı: her işi orta yapar; hiçbir şeyde öne çıkmaz. |
| Fay Hattı | Ölçüye yakın, erişimi biraz daha uzun; ama biraz daha yavaş. |
| Kırık Akor | Ölçüye yakın, biraz daha hızlı; ama erişimi biraz kısa. |
| İğne | Hızlı: rakip toparlanmadan yeniden vurursun; ama yayı dar, kalabalıkta tek hedefe kilitlenir. |
| İkiz Kıymık | Akıcı: kombodan komboya kesintisiz geçer; ama yayı dar, kalabalıkta tek hedefe kilitlenir. |
| Birbirini Arayan | Hızlı: rakip toparlanmadan yeniden vurursun; ama yayı dar, kalabalıkta tek hedefe kilitlenir. |
| Son Çınlama | Geniş yay: kalabalığı tek savuruşta biçer; ama çarpışmada biraz hafif. |
| Önden Giden | Uzun erişim: tehlikenin dışından vurur; ama yayı dar, kalabalıkta tek hedefe kilitlenir. |
| Kalan İplik | Geniş yay: kalabalığı tek savuruşta biçer; ama hatalı zamanlama ciddi açıklık bırakır. |
| Dikilitaş | Ağır: silah silaha gelince üstün çıkar; ama hatalı zamanlama ciddi açıklık bırakır. |
| Çöken Yıldız | Ağır: silah silaha gelince üstün çıkar; ama her savuruş uzun bir taahhüt. |

(Tablo, aynı formülün Python kopyasıyla hesaplandı; oyundaki değer yemin ve seviyeyle değişir.)

## Bilinen açıklar

- Katana "Geniş yay" çıkıyor: verideki yayı (ve erişimi) kılıçtan geniş. Kimlik isteniyorsa veri değişmeli, çizelge değil.
- Üç hızlı silah (İğne, Birbirini Arayan, İkiz Kıymık) birbirine çok yakın; çizelgede ayrışmaları küçük. Bu bir veri sonucu (silah kimliği turu için not).
- Tempo kademesi, formlar ve perk'ler çizelgeye girmez; çizelge silahın kendisidir.
- Eksen ölçekleri sabittir; yeni ve çok uç bir silah (ör. 4 m mızrak) bir eksende 1'e yapışır.
