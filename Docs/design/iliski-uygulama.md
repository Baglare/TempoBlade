# İlişki, NPC'ler ve yoldaşlar: 3C uygulaması

Hat 3C'nin kurduğu sistemin kısa haritası. Tasarım kaynakları: `iliski-sistemi.md`, `yazi-masasi-2.md` §1–§2 ve §7, `hikaye-temeli.md`. Buradaki yorumlar belgenin boş bıraktığı yerleri doldurur; her birinin riski yanında yazılı.

## 1. Katmanlar

| Katman | Dosyalar | Not |
|---|---|---|
| Saf kurallar (Unity'siz, Omurga testli) | `Scripts/Iliski/`: `IliskiState`, `IliskiRules`, `CompanionRules`, `DialogueBook`, `DialogueEffects`, `HeroineFormChain`, `IliskiDirector`, `NpcConversation` | Bağ, anıyla açılan kademe, kırgınlık ve barışma, romantizm, Ebe'nin yaşı, Pervaz, Ayaz formları, Ozan'ın dizeleri, yoldaş seviyesi ve yara günü |
| Kayıt | `SaveData.iliski` (tek eklemeli alan, `Ensure`) | Eski kayıt boş ilişkiyle açılır |
| Diyalog verisi | `Resources/Iliski/<npc>.txt` | Gündelik havuz (20–30 satır), gümüş ve altın sahneler, savaş satırları; kodda satır yok |
| Hub | `Iliski/Runtime/`: `IliskiService`, `HubNpc`, `NpcBody`, `NpcModel`, `NpcDialoguePanel`, `IliskiBubble`, `TrainingArea` | NPC'ler ve Eğitim Alanı çalışma anında kurulur (`TempoPediaStation` kalıbı) |
| Görünüm (Hat 3G) | `NpcModel` + `AstralSlice/Resources/Iliski/Npc/<id>.prefab` (üreten: `Editor/AssetStudio/AstralNpcBridge`) | Karakter fabrikası modeli, kendi klipleri, kumaş; bölüm 8 |
| Savaş | `CompanionField`, `CompanionAgent`, `CompanionRoster` | Kapı kartı, çağrı, yoldaş davranışı, boss arayüzü |

`HubInteractable` enum'una sonda `TalkNpc` ve `OpenTraining` eklendi. Demirci bonusu `WeaponProgressionService.BuildAttempt` içinde tek satır, Silahtar'ın zorla Uyandırma sayacı `Execute` içinde tek satır.

## 2. Hub

- **Ebe** kürsünün yanında, **Silahtar** demircinin, **Ayaz** Mühür Sunağı'nın yanında durur. Yoldaşlar kilidi açılınca koşu kapısının iki yanında, **Ozan** beşinci günden sonra dükkânın yanında.
- Konuşma alanı (1,4) istasyon alanlarından itilir (istasyon yarıçapı + 1,4 + 0,25). Daha yakın bir istasyon varsa NPC konuşması açılmaz; aynı tuş iki pencere açmaz.
- Konuşma paneli altta bir şerittir: ad, kademe, bağ çubuğu, kırgınlık notu. Romantik seçenek mor ve "— romantik" etiketli. Etkileşim, Boşluk ya da Enter ilerletir; 1–4 seçer; Esc kapatır.
- Konuşma sırası: tanışma (kademe 0) → bekleyen altın/gümüş sahne → günlük satır. Günlük satır günde bir kez +1 bağ verir; son söylenen satır hemen tekrar etmez.
- NPC'nin üstündeki taş: altın sahne bekliyorsa altın, gümüş bekliyorsa gümüş.
- **Ebe:** saçı gün 1–10 koyu, 11–30 kır, 31+ beyaz; 31'den sonra omurgası öne eğik (14°). Yorulur (3 günde 6'dan çok ölüm: gümüş sahne), kırılmaz. Ölümden dönüşte doğuş satırı balonda; ad yazılınca bir kez "kendin doğdun" sahnesi, sonra yaşlanma durur.
- **Silahtar:** donmuş sağ eli Pervaz'da; eli çekerse Pervaz kalkar, serbest el duruşuna geçer ve Demirci bonusu (+%5, yalnız silah geliştirme) açılır; bırakırsa Demir Eldiven bayrağı.
- **Yaralı yoldaş** Hub'da dizlerinin üstüne çökmüş durur (düşüş klibinin son karesi), rengi solar, etiketi "yaralı, N gün".
- Konuşulan NPC konuşma klibine geçer, panel kapanınca bekleme duruşuna döner.

## 3. Eğitim Alanı

Ayaz'ın yanında yerde bir halka. Etkileşim yankı düşmanı çağırır (TempoPedia "Dene" kalıbı: hasarsız, ödülsüz, hız ×0,6). Formlar `IHeroineFormChain` arayüzünden gelir; şimdilik sekiz yer tutucu form (Heroine dövüşü 3F'de bağlanınca gerçek zincir aynı arayüzden okunur). Parry, Kusursuz Parry, Dash, son an Dash ya da kazanılan Çarpışma formu geçirir ve sıradaki formu öğretir; vuruş, başarısız Parry ve kaybedilen Çarpışma seriyi sıfırlar, form tekrarlanır. Heroine Pencere'de öldürülürse Ayaz kırgın ("Sözünü kestin"); sekiz formu vurulmadan geçmek barıştırır.

## 4. Yoldaş savaşı

### 4.1 Çağrı
Oda bitip kapılar açılınca, sıradaki oda savaş odasıysa ekranın altında **kapı kartı** çıkar: yoldaşın yüzü, adı, seviyesi; yaralılar ayrıca listelenir. Etkileşim tuşu yoldaşlar arasında döner (yok → Elyra → Lilith → Ozan → yok). Kapıdan geçince seçilen yoldaş o odaya gelir; oda bitince ayrılır, sonraki odaya geçmez. Koşu başına bir çağrı, bir yoldaş 3. seviyedeyse iki. Boss ve mini boss odaları serbest. Koşunun ilk odasında yoldaş yoktur (kart yalnız bir odadan sonra çıkar).

### 4.2 Çatışma modeli (kullanıcı kararı, 2026-12-05)
Belge §11 düşman hedeflemesine yoldaşı katmayı öneriyordu. Kullanıcı 2026-12-05'te bu öneriyi kabul etti ve §11 önerisinin yerine geçirdi: düşman zekâsına dokunulmaz; onun yerine **yoldaş saldırının alanında kalırsa darbeyi o da alır**: tehdit defterinin alan bilgisi (`InsideArea`) her karede yoldaş için de okunur, tehdit kapanınca sonuca bakılır.
- Oyuncu Parry, Kusursuz Parry ya da Çarpışma ile karşıladıysa ve yoldaş alandaysa: **koruma anı** (bağ +2, kritik canda +3, anı, "beni koru" kırgınlıklarını bitirir).
- Vuruş, kaçış, süre dolması, Gard ya da Kanlı Kabul: yoldaş darbeyi alır. Oyuncu da alandaydı ve darbe ona inmediyse: **"senin için düştü"** sayılır (düşerse borç, altın sahne).
- Mermiler yoldaşa değmez (yer tutucu).

Risk: oyuncu yoldaşı bilerek kalabalığa sokup koruma anı biriktirebilir; sınırlar (oda başına 3, koşu başına 6) bunu keser ama hissi oynanmadan bilinmiyor. Düşman yoldaşı hiç hedeflemediği için yoldaş "görünmez" hissedebilir; boss'lar bunu arayüzle kendisi yapar (4.5).

### 4.3 Roller
- **Elyra (arkadan hasar):** 1,5 sn'de bir oyuncunun son vurduğu düşmana bıçak (5 + 1,5 × seviye). 2. seviyede bıçak arkadaki ikinci düşmana yarım hasarla geçer. Oyuncuyu tehdit eden düşmanı öldürür ya da sersemletirse "beni kurtardı".
- **Lilith (bitirici):** 4 sn'de bir (2. seviyede 2,5) 7 birim içindeki sersem ya da gardı kırık düşmanı bitirir; boss'tan azami canın %8'ini alır.
- **Ozan (hafif destek):** 4 sn'de bir Tempo düşüşünü 0,9 sn dondurur (2. seviyede 3 sn'de bir 1,2 sn).

### 4.4 İmzalar (5. seviye)
- **Ödünç (Elyra):** mermi hazırlayan düşmana kendi atışını geri döndürür: ×3 hasarlı, gard kıran bıçak; 20 sn bekleme.
- **Duraksama (Lilith):** oyuncu 3 birim içindeyse bitirmeden önce 0,6 sn durur. O anda oyuncu aynı düşmana vurursa birlikte bitirirler: tek İnfaz olgusu (2026-12-14, S09: yoldaşın yaptığı bitirme oyuncuya ikinci eylem ödülü vermez; eskiden iki olgu ve çift ödül vardı).
- **Son nota (Ozan):** Tempo kademesi düşmek üzereyken (kademe tabanına 2'den az) koşu başına bir kez 3 sn dondurur.

### 4.5 Boss'lara açılan arayüz
`ICompanionTarget` (yoldaşın yüzü) ve `CompanionRoster` (odadaki yoldaşlar). Boss kodu yoldaşın davranışını bilmez:
- `CompanionRoster.Active`, `Find(id)`, `Nearest(konum)`; olaylar `OnJoined`, `OnDowned(yoldaş, oyuncuİçin)`, `OnGuardMoment(yoldaş, saldıran, oyuncuMu)`.
- `ICompanionTarget`: `CompanionId`, `Targetable`, `Position`, `Health`, `MaxHealth`, `Health01`, `Level`, `LastStriker`, `LastTarget`, `SecondsInRoom`, `ReceiveEnemyHit(saldıran, hasar, yoldaşaYönelik)`, `Hold(sn)`.
- Örnek: Heroine yanındakini önce dener (`Active`, `Position`), Demon King Lilith'e emir verir (`Hold(2)`), boss yoldaşa yönelik darbeyi kendisi kurarsa `ReceiveEnemyHit` ile teslim eder (okunur işaret şartı §5.2).

Hikâye olayları `HikayeOlaylari.Raise(ad, arg)` ile gelir; 3F'nin tetikleyeceği adlar: `sovalye-yenildi` (`SovalyeYenildi`), `heroine-faz3`, `heroine-pencerede-oldu`, `demonking-oldu`, `heroine-oldu`, `emir-kagidi`, `annenin-kilici`, `ad-soylendi`. Boss öldürme ve son görme kendiliğinden dinlenir.

### 4.6 Düşme ve yara
Yoldaş ölmez, düşer: yere çöker ve odadan çekilir. **Kaldırma yok** (kullanıcı kararı). İki gün yaralı (4. seviyede bir gün); yaralıyken çağrılamaz, Hub'da yatar. Beş günde üç düşüş "hep öne atıyorsun" kırgınlığı açar.

### 4.7 Hub saldırı tuşu kuralı (kullanıcı kararı, 2026-12-05)
Hub'da saldırı tuşu yalnız Eğitim Alanı halkasında vurur (halka merkezinden 2,4 birim: halka ve yankının doğduğu yer). Hub'ın oyun durumu `Menu`'dür ve dövüş girdisini (saldırı, Parry, Dash) zaten kapatır; oyuncu halkaya girince durum `Gameplay`'e geçer, çıkınca `Menu`'ye döner. Başka yerde tuş boş geçer; NPC'lerin ve istasyonların yanında kılıç sallanmaz. Hub dışında kural yoktur. Kod: `TrainingArea.AttackAllowed` ve `UpdateCombatGate`; ortak dosyaya dokunulmadı.

Bu karar Eğitim'in gerçek tuşla oynanabilmesini de sağladı: önceden Hub'da Parry ve Dash de kapalıydı, Eğitim yalnız testte (olgu yayınıyla) ilerliyordu. TempoPedia'nın "Dene" alıştırması kürsünün yanında, halkanın dışında: orada dövüş girdisi hâlâ kapalı (2B'nin işi, ayrı takip).

## 5. Yer tutucular

- Mermiler yoldaşa değmez.
- Elyra'nın "ev odası" tanıma kuralı kurulmadı (harita adımları ev odası olmadan ilerler).
- Savaş satırları balonla ve kısa; ses yok.
- Romantizm sahneleri yazılı, Hub'daki görsel karşılığı (yakın duruş, hediye) yok.

## 6. Açık kararlar

- **Pasif yoldaş perk'leri** (P29, H11) bu hatta açılmadı.
- Pedia "sayfa açma" sayacı okunan satır sayısıyla ölçülüyor (yaklaşık).
- Zorla Uyandırma: %100'ün altındaki her Uyandırma denemesi "zorlama" sayılır; aynı gün üçüncüsü Silahtar'ı kırar.

## 7. Durum (2026-12-05)

- Derleme 0 hata. Omurga 1283/1283 (3C grupları 41–48), Overhaul 5353/5353.
- İzole Unity: `-tbIliski` 112/112 (Hub saldırı kuralı: halka dışında vurmaz, halkada vurur, çıkınca Menu'ye döner, Hub dışında vurur); hub 72, oyun 71, koşu 127, TempoPedia 66 (hepsi geçti).
- `-tbIliski` sırası: temiz kayıtla Hub (Ebe, Silahtar, Ayaz, Eğitim; yoldaşlar yok; etkileşim alanları çakışmaz) → E ile Ebe, tanışma kademesi diske yazılır, günlük bağ bir kez, satır tekrar etmez → gün 12 ve 32'de Ebe'nin saçı, yorgunluk → Eğitim: form öğrenme, darbe seriyi sıfırlar, Ayaz kırgınlığı ve sekiz temiz formla barışma → Demirci +%5 → koşu: ilk odada yoldaş yok, kapı kartı, Elyra çağrısı, bıçak, koruma anı (kırgınlığı bitirir), darbe, "senin için düştü", iki günlük yara, üç düşüşte kırgınlık → ikinci çağrı Lilith: çağrı bağı, Duraksama ile birlikte bitirme (tek İnfaz olgusu), söz, `Hold`, doğrudan darbeyle bir günlük yara → Ozan'ın Son notası → ölüm: gün ilerler, Ebe "ilk ölüm", Hub'da doğuş satırı, yaralılar yatar.
- Tehditler testte deftere elle açılıp kapatılır; gerçek düşman zamanlamasıyla ve gerçek tuşla koruma anı denenmedi. Oyunda elle oynanmadı.
- Doğuş balonu ayrı arayüz görüntüsünde çıkmıyor (balon dünya konumuna bağlı); satırın kendisi kontrolle doğrulandı.

## 8. Görünüm: NPC modelleri ve klipleri (Hat 3G, 2026-12-05)

Yer tutucu ilkel gövdeler kaldırıldı. Altı NPC karakter fabrikasından (`Tools/AssetStudio/specs/characters/npc_*.json`) çıkan modellerle görünür; kullanıcının seçtiği tasarımlar:

| NPC | Seçim | Ne anlatır |
|---|---|---|
| Ebe | B "Dinleyen" | ensesinden yükselip başını arkadan avuçlayan iki kemik el; boynunda ahşap dinleme borusu, kolunun altında defter, uzun örgü. Bekleme klibinde eli boruya gider, başı bir sesi duymuş gibi eğilir |
| Silahtar | A "Yarım Muhafız" | sağ yarısı eski muhafız zırhı, sağ eli buz kristalleriyle pervaza donmuş; sol yarısı demirci (çıplak kol, deri önlük, balyoz). Başı pervazdan öteye dönük, bir kez bakar |
| Ayaz | A "Sekiz Kın" | sırtında yelpaze gibi sekiz boş kın, tepede boş dokuzuncu yuva; kılıcını yere dayar, sol eliyle sekiz formu sayar, dokuzuncu vuruşta eli açık kalır ve başını kaldırır |
| Elyra | kullanıcının 2. referans görseli | zeytin yeşili ve bakır hırsız; elinde hançeri çevirir, savaşta hançer atar |
| Lilith | kullanıcının 1. referans görseli | şarap-mor iblis, boynuzlar, hançerler; kolları kavuşturur, savaşta bitirici vuruş ve Duraksama |
| Ozan | B "Herkesin Yaması" (renkleri güncellendi) | her yaması başka bir NPC'nin renginde palto, göğsünde uzun saplı saz; savaşta tempoyla çalar |

- **Klipler** (`anim_npc.py`, 22 klip, hepsi doğrulandı): her NPC'ye `Idle`, `Talk`; Silahtar'a `IdleFree`; yoldaşlara `CombatIdle` ve `Act` (Elyra `Throw`, Lilith `Finish`, Ozan `Strum`), Lilith'e `Pause`; ortak `Npc_Run` ve `Npc_Down`. Ayrıntı `ANIMASYON_FABRIKASI.md`.
- **Hub:** NPC kameraya bakar (`Iso3DVisual.lockYaw`); konuşulunca `Talk`; Ebe'nin saç rengi modelin beyaz saçına çarpılır (koyu → kır → beyaz) ve 31. günden sonra omurga öne eğilir; yaralı yoldaş `Down` son karesinde; Silahtar eli çekilince `IdleFree` ve Pervaz gizli.
- **Savaş:** yoldaş koşarken `Run` ve hareket yönüne, dururken `CombatIdle` ve hedefe döner. Elyra'nın bıçağı klibin bırakma anında elden çıkar (atış ~0,25 sn hazırlık; hasar o kadar gecikir). Lilith'in bitirişi kural gereği anında; klip vuruşun hemen öncesinden başlar. Ozan'ın şarkısı anında, klip görsel. Düşen yoldaş `Down` oynar; darbe kırmızı flaşla görünür.
- Arayüz vurgu renkleri (`NpcBody.BodyColor`) modellerin baskın rengine çekildi: Elyra zeytin, Lilith şarap-mor.

**Bilinen ödünler:** Lilith'in kavuşturulmuş kollarındaki hançerler yukarı/aşağı taşar; Elyra atıştan sonra elindeki hançeri görünür tutar (fırlatılan ayrı bir bıçaktır); `Down` diz çökme duruşudur, kumaş yere yakın; koşu kolları dar savrulur.

**Doğrulama (2026-12-05):** derleme 0 hata (izole kopyada); Omurga 1457/1457, Overhaul 5356/5356; `AstralNpcBridge` altı NPC'yi hatasız kurdu (iskelet kahramanla 0 µm, her klip eğrisi modelde yol buluyor). İzole Unity: ilişki 135 (önceki 112 + model/portre denetimleri: her NPC'de Animator, ağ ve kumaş; Ebe eğik; yaralı Ozan `Down`; Silahtar serbest el ve gizli Pervaz), hub 72, oyun 71, menüler 122; hepsi geçti. Portreler `iliski_portre_*` (ayrı kamera, yalnız 3D katman). Oyunda elle oynanmadı.

