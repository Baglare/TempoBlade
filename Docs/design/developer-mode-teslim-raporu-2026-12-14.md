# TempoBlade — Developer Mode bütünleşik teslim raporu

Tarih: 2026-12-14. Dal: `feature/combat-v3` (main'e birleştirilmedi). Dayanak: [Developer Mode tasarım kararları](developer-mode-tasarim-kararlari-2026-12-07.md) (altı karar), [UI şartnamesi 3.8](ui-faz-1-3-butunlesik-sartname-2026-12-12.md) (dokuz kategori), [M/K çalışma kararları](m-k-butunlesik-calisma-kararlari-2026-12-13.md), [nihai inceleme durumu](kaynak-kod-inceleme-nihai-durum-2026-12-09.md), [manuel bulgular](manuel-oynanis-bulgulari-2026-12-07.md).

Arayüz işlevseldir: IMGUI, Obsidian paleti (#0A0A0A / #8B5CF6 / #22D3EE / #EF4444). Nihai Obsidian Astral Dark Fantasy görünümü sonraki iştir. Normal savaş HUD'ı ve Tempo kılıcı değişmedi. K/M sorunları düzeltilmedi; yalnız ölçülebilir ve tekrarlanabilir hale getirildi.

## 1. Tamamlanan işlevler

### Oturum ve güvenlik (Genel)
- **Erişim.** F12 paneli açar ve kapatır. Panel oyunu durdurmaz. İmleç panelin üstündeyken ya da bir yazı alanı odaktayken oyuncu girdisi tutulur (`GameplayInputBlock`).
- **Normal oturum (İnceleme).** Normal oturum yalnız okunur: bütün değişiklik düğmeleri kapalıdır ve üzerlerinde nedeni yazar.
- **Test oturumuna geçiş.** Yalnız güvenli noktada yapılır:
  - Güvenli noktalar: Ana menü, Hub ve gerçek koşu ile savaş olmayan Gameplay.
  - Savaş sırasında geçiş reddedilir; neden gösterilir.
- **İki profil.** İkisi de `SaveSandbox.EnterDevSession` ile yalıtılır. Yalıtım süreç boyunca kalıcıdır: bayrak açılıp kapatılarak geçiş yapılmaz.
  - Bağımsız profil: yeni bir deneme profili.
  - Gerçek kaydın geçici kopyası: gerçek kayıt yalnız okunur, JSON kopyası bellekte yaşar.
- **PlayerPrefs.** Ayarlar, tuşlar, skill tree ve görüntü kipi `TbPrefs` katmanından geçer. Test oturumunda yazımlar bellekte kalır.
- **Gerçek kayıt izi.** Girişte `DevFingerprint` (boyut ve SHA-256) alınır; panel istendiğinde gerçek kaydın değişmediğini doğrular.
- **Profil sıfırlama.** Profil, girişteki JSON'a döner ve Hub yeniden yüklenir.
- **Normal oyuna dönüş.** Süreç yeniden başlatılarak yapılır:
  - Editörde: Play'den çıkılır ve otomatik olarak yeniden girilir.
  - Build'de: oyun `-tbDev` olmadan yeniden açılır ve bu süreç kapanır.
  - Dönmeden önce geçici denge değerleri gerçek ScriptableObject'lere geri yazılır.
- **Başlatma seçenekleri.**
  - Editör menüsü: `TempoBlade/Developer Mode/` altında "Play: bağımsız test profiliyle", "Play: gerçek kaydın geçici kopyasıyla" ve "Asset Lab sahnesi".
  - Komut satırı: `-tbDev bagimsiz|kopya`.
- **Yayın build'inde yok.** Bütün Developer Mode kodu `#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE` içindedir. Kapsam dışı kalanlar yalnız saf kural sınıflarıdır (`DevModeRules`, `DevProgressionRules`); bunların oyun içinde erişim yolu yoktur.
- **Kimlik satırı.** Build, tohumlar, profil, oda, form, silah ve eylem kaydı.
- **M/K senaryo listesi.** Her senaryo tek tıkla kurulur, çalışır ve durum satırı üretir.

### Karakter
- **Durum.**
  - Can: yazılır.
  - Gard: doldurulur.
  - Tempo ve kademe: yazılır; T0–T3 düğmeleri ve "kademeyi tut" seçeneği var.
  - Form: ilk seçim; ücretli Çatlak Ayna; ücretsiz test değişimi.
  - Test dokunulmazlığı.
  - Salt okunur göstergeler: ölüm, sendeleme, hareket kilidi, El/Hareket şeridi evresi, tampon.
- **Silah.**
  - Bütün silahlar kataloğa girer: WeaponDatabase, yüklü WeaponSO'lar ve editörde proje varlıkları.
  - Kuşanma, nadirlik, seviye (nadirlik bandı içinde), Yemin (kitin kendi seçenekleri), kit yeteneği.
  - Çözülmüş istatistikler.
- **Gelişim.** Ağaç seviyesi ve XP, gerçek kurallarla perk açma, ücretsiz respec, uzmanlaşma.
- **Ölçü ve Nabız.**
  - Ölçü: notalar, Vurgu zorlama.
  - Nabız: iki kalp, yön çevirme, adım yuvası.
  - Çakışma: `CanConflict` ve PulseOverlap olgu sayısı salt okunur gösterilir (yöntem özel).

### Savaş
- **Denge.** Kaynakları:
  - Kod parametreleri (`DevCodeParams`).
  - `CombatCoreRules`, GameFeel ve HeroFormTuning asset'leri.
  - Kuşanılan WeaponSO.

  Her satır özgün, uygulanmış, canlı ve bekleyen değeri gösterir. İşlemler: uygula, satırı geri al, hepsini geri al, JSON/Markdown dışa aktar (`persistentDataPath/DevMode`).

  Değerler oturum sonunda, uygulama kapanırken ve normal oyuna dönüşte geri yazılır. Gerçek asset'e hiçbir şey kaydedilmez.
- **Hitbox.** GL çizimi panel kapalıyken de görünür:
  - Oyuncu ve düşman Collider2D'leri.
  - Oyuncu süpürme alanı: iç yarıçap, `attackOffset+range`, yay.
  - Etkin BladeSweep'ler ve tehdit kimlikleri.
  - Nişan ve kilitli saldırı yönü.
- **Zaman çizelgesi.** Son 64 saldırı için:
  - Plan: windup, active, recovery.
  - Gözlenen etkin başlangıç ve bitiş.
  - Taahhüt, ilk temas ve HitLanded anları.
  - Görsel darbe ve Δ (görsel − temas).
  - Klip ve hız.
- **Zaman denetimi.** Yalnız test oturumunda: duraklat, sürdür, 1 ve 10 kare ilerletme (Time.captureDeltaTime ile, 1/60 sn), yavaşlatma ve hızlandırma (0,05–4×). Ortak zaman tabanı `HitStopManager.DevBaseScale` → `TimeScaleRules.Decide` yoludur, böylece hitstop ile çakışmaz.

### Düşmanlar ve Bosslar
- **Gerçek oda kurulumu.** Oda, koşunun seçilen konumuna yerleştirilir (`RunManager.SetDetour`) ve `RoomManager`'ın normal yolundan kurulur. Kaynaklar:
  - Oda planı.
  - RouteFlow bölümü: ortak, iki rota, ebeveyn, öteki ebeveyn ve son odalar.
  - Elyra görev odası.
- **Tohum ve sıra.** Tohum iğnelenebilir (`EncounterSeedPin` ve `RunRng.ReplaySeed`); oda sırası seçilebilir.
- **Karşılaşmayı yeniden başlatma.** Aynı oda, aynı tohum ve aynı sıra kullanılır; oyuncunun canı ve Tempo'su ilk başlangıçtaki değerlerine döner.
- **Doğurma.**
  - Konum: imleçte ya da oyuncunun yanında.
  - Türler: normal, elit, Mühürlü elit (dört mühürdar).
- **Öldürme ve kaldırma.**
  - "Gerçek öldür": gerçek ödül verir.
  - "Kaldır (ödülsüz)": kira, adalet çizelgesi ve dalga kaydını temizler.
- **İnceleme.**
  - Can, gard ve denge.
  - AI durumu, hamle, hareket hedefi ve kaynağı.
  - Tehdit kaydı, yönetmen kirası ve bütçe kuyruğu.
  - StrikeFairness ertelemesi.
  - Mühür ve tuzak bilgisi; hamle tablosu.
- **Dünya üstü çizim.** Hedef çizgisi, saldırı yayı ve "ZORLANMIŞ" etiketi.
- **Zorlanmış ve doğal davranış.**
  - Gerçek Stun ve AI dondurma "ZORLANMIŞ" diye işaretlenir; "doğal davranışa bırak" ile geri alınır.
  - Zorla saldırı yaptırma bilerek yok: tehdit bütçesini ve StrikeFairness'i atlardı. Arayüz bunu söyler.
- **Bosslar.**
  - Faz durumu ve tetikleri.
  - Beş senaryonun sayaçları; ayna boss için Savaş Okuyucu.
  - "Gerçek faz geçişi": boss'un kendi `TakeDamage`'ı ile eşik aşılır, Dokuz Ay ve Beş Yük gerçek geçişle başlar.
  - "Fazı atla": geçiş olmadan, ayrı etiketle.
  - Pencere: yalnız izlenir (açıcı yok).
  - Reddedilen Yarı: gerçek `ApplyParentWindow`; son boss tanıtımı yalnız "ÖNİZLEME" etiketiyle gösterilir.

### İlerleme
- **Kaynaklar.**
  - Kalıcı ve koşu bankası kaynakları; envanter (kalıcı ve koşu).
  - Skill XP.
  - Armağan: verme, derinleştirme, sıfırlama, kapı tohumu.
  - Hub'dan koşu başlatma.
- **Demirci.** Üç kip birbirine karışmaz:
  - Normal zar: oyunun gerçek işlemi.
  - Sabit zar: gerçek işlem; zar `WeaponProgressionService.DevNextRoll` ile önceden verilir, tek kullanımlıktır ve işlemden sonra atılan zar doğrulanır.
  - Yalnız önizleme: hiçbir şey harcanmaz, hiçbir şey yazılmaz.
- **Ölçülen ekonomi.** Test oturumunda kazanılan ve harcanan kaynaklar.

### Dünya / Hikâye
- **Rota ve sonlar.**
  - Form seçimi, ortak bölümü uygulama, büyük boss akışı, ikinci seçim (öldür/bırak), odaya atlama.
  - "Sonu hazırla": dört son, gerçek durumla hazırlanır.
  - Görsel önizlemeler ayrı ve açıkça etiketli: son paneli, ikinci seçim, son boss tanıtımı. Bunlar durum değiştirmez.
- **İlişkiler.** İlişki etkileri, yoldaşlar, hikâye olayları, Elyra görevi (K35).
- **Gerçek oyun akışı.** Test oturumu gerçek 11 odalık ortak bölümü, normal karşılaşma zarını ve editör test akışını kullanır. Dilimin (`SaveSandbox`) kısayolları yalnız dilime ve smoke'a uygulanır (`SaveSandbox.DevSession` ayrımı).

### Asset Lab
- **Ayrı sahne.** Çalışma anında `SceneManager.CreateScene("DevAssetLab")` ile kurulur; sahne varlığı yok ve build ayarı değişmedi.
  - Kendi kamerası, ışığı, zemini ve oyun açısı görünümü var.
  - Erişim: panelden ya da editör menüsünden. Dönüş Hub'a.
- **Kataloglar.** Hepsi mevcut veriden okunur:
  - Karakter ve düşman modelleri, NPC'ler, silah görselleri.
  - Malzemeler, animasyon klipleri, silah verisi.
  - Eksik kaynaklar listelenir.
- **Model gösterimi.** Davranışları ve fiziği sökülmüş gösterim kopyası. Kahraman modülleri form ve kademe kuralına uyar; silah el soketine takılır.
- **Malzeme.** Önizleme küresi ve renk tonu yalnız kopyada (MaterialPropertyBlock); asset değişmez.
- **Animasyon.** Oyun saatinden bağımsızdır (unscaled):
  - Hız: −2 ile 4 arası.
  - Döngü, duraklatma, ±1 ve ±10 kare, normalleştirilmiş kaydırıcı.
  - Kare numarası ve kare sayısı.
- **Görsel darbe ve mekanik temas karşılaştırması.** Oyunun kendi formülleriyle hesaplanır, ölçülmez. Ölçülen değerler için K49 senaryosuna bakılır.
- **VFX ve SFX.**
  - Tek başına tetikleme.
  - Gerçek bir olaya bağlı tetikleme: seçilen birincil olgu geldiğinde ("BAĞLI" etiketi). Bu kip yalnız dinler, olgu yayımlamaz.
- **Editör Asset Studio.** Editörde kalır. Gerçek asset'i düzenleyen davranış runtime'a taşınmadı.

### Telemetri
- **Kare.** FPS; P50, P95, P99 ve en büyük değer; son 10 saniyenin grafiği (16,67 ve 8,33 ms çizgileriyle); 60 ve 120 FPS hedeflerini aşan karelerin payı.
- **Sayaçlar.** Desteklenmeyen değer "Ölçülemedi" ve nedeniyle gösterilir; uydurma 0 yazılmaz.
  - ProfilerRecorder: ana iş parçacığı, render iş parçacığı, Animators.Update, GC, draw call, batch, SetPass, üçgen, köşe, bellek.
  - FrameTimingManager: CPU ve GPU süreleri.
  - Sahne sayımları.
- **Koşu saati.** Toplam ve aktif süre; duraklama, yükleme ve menü süreleri; oda ve boss süreleri. Sayaç sınırları arayüzde yazılıdır (`DevRunClockDriver.Boundaries`).
- **Savaş.**
  - Birincil ve ikincil olgular.
  - Hasar kaynağına göre hasar.
  - `KillOwnership` sahibine göre öldürmeler; IndirectKill; Savaş Okuyucu raporu.
- **Kimlik ve RNG.**
  - Kimlik dışa aktarılır.
  - Test oturumunda `RunRng.ReplaySeed` ve `EncounterSeedPin` ayarlanır ve temizlenir.
- **Girdi kaydı ve tekrar.**
  - Kayıt: InputEventTrace ile klavye, fare, gamepad ve kare işaretleri.
  - Başlangıç noktası: iğnelenmiş tohumlarla Gameplay yeniden yüklenir.
  - İsteğe bağlı sabit adım (1/60).
  - Tekrar sırasında canlı girdi kapatılır; tekrar aygıtları oyuncunun girdi kullanıcısına eşlenir.
  - Olgu dizileri `DevReplayDiff` ile karşılaştırılır ve sapma raporu yazılır. Rapor bir tanı satırı içerir: aygıtlar, oynatılan olaylar, tuş, tıklama ve Move kareleri.
  - Tam belirlenimcilik iddia edilmez.
  - Kayıt dosyaya kaydedilir ve dosyadan yüklenir.

## 2. Nasıl kullanılır
1. Editörde `TempoBlade/Developer Mode/Play: bağımsız test profiliyle` (ya da "gerçek kaydın geçici kopyasıyla"). Build'de test build'i `-tbDev bagimsiz` ile başlatılır. Normal Play'de F12 yalnız inceleme içindir; Genel > "Test oturumuna geç" güvenli noktada açılır.
2. F12 paneli açar. Soldan kategori seçilir. Alt çubukta zaman denetimi ve süzülebilir olay günlüğü bulunur; günlük dosyaya yazılabilir.
3. M/K vakaları Genel > Senaryolar'dan tek tıkla çalışır. Senaryo paneli kapatır; ölçüm bitene kadar fare oynatılmamalıdır. Sonuç, senaryonun durum satırındadır ve olay günlüğüne de yazılır.
4. Denge değişiklikleri: değer girilir → "Uygula" → "Dışa aktar" (JSON ve Markdown dosyası `persistentDataPath/DevMode` altına yazılır) → "Hepsini geri al".
5. Asset Lab: Asset Lab > "Laboratuvara gir", ya da editör menüsü "Asset Lab sahnesi". "Oyuna dön" Hub'a götürür.
6. Bitirince: Genel > "Normal oyuna dön". Editörde Play kapanır ve normal oturumla yeniden açılır; build'de oyun yeniden başlar.

## 3. Gerçek test sonuçları
Hepsi 2026-12-13/14'te çalıştırıldı. Unity çalıştırmaları yalnız izole kopyada yapıldı (`D:/TempoBladeStudio/unity`, kayıt klasörü ve ürün adı `TempoBlade_AstralTest`).

| Deneme | Sonuç |
|---|---|
| Unity'siz derleme (`Tools/compile-check.sh`) | Assembly-CSharp 0 hata, Editor 0 hata |
| Yayın derlemesi sızıntı denetimi (`Tools/release-compile-check.sh`, editör / development / smoke tanımları olmadan) | 0 hata; Developer Mode tipleri yayın DLL'inde yok |
| Omurga harness | PASS 2623 / FAIL 0 (yeni gruplar: güvenli nokta, denge defteri, kare istatistiği, koşu saati, tekrar sapması, parmak izi, ilerleme ve Demirci zarı) |
| Overhaul harness | PASS 7062 / FAIL 0 (yeni grup: DevMode zaman tabanı) |
| Unity Play Mode, `-tbGameplayLook -tbDevMode`, iki aşamalı | **79/79 kontrol geçti, 0 hata** (5. koşu; 6. koşu da 79/79). Kare işareti düzeltmesinden sonra yalnız telemetri kısmı (`-tbDevYalnizTelemetri`) yeniden koşuldu: 35/35. Sonraki kukla ve Donan Saniye değişiklikleri yalnız test build'inde doğrulandı; tam Play denemesi yeniden koşulmadı |
| Test build'i öz denetimi (`-tbDev bagimsiz -tbDevCheck`, ayrı masaüstünde) | **ok=True, 11/11 kontrol, 0 hata** (§5) |
| Yayın build'i erişim yasağı | DLL'de Developer Mode tipi yok; `-tbDev bagimsiz` ile 40 sn çalıştı, `[DevMode]` günlük satırı 0, denetim dosyası yazılmadı |
| Kullanıcının gerçek kaydı (Documents/TempoBlade + üç HKCU anahtarı) işten önce / bütün denemelerden sonra | **53/53 satır aynı**, fark yok |

Play denemesinin kapsamı:
- **Normal oturum.** Panel var, dokuz kategori var, başlangıç inceleme kipinde. Savaşta test oturumuna geçiş, zaman ve denge değişikliği reddediliyor.
- **Hub ve kopya profili.** Hub güvenli nokta. Kopya, gerçek altını taşıyor (851).
- **Kayıt yalıtımı.** Test oturumunda kayıt yazımı yalnız bellekte; gerçek kaydın izi aynı kaldı. PlayerPrefs katmanı çalışıyor (TbPrefs 7, PlayerPrefs −1). Sıfırlamadan sonra altın 851'e döndü.
- **Zaman.** Duraklatma çalışıyor. 3 kare ilerletme tam 0,0500 sn ilerledi. 0,5× ve 1× hız doğru.
- **Denge.** Uygulama, dışa aktarma ve geri alma çalışıyor.
- **Demirci.** Önizleme silahın seviyesini değiştirmedi. Sabit zar tam verilen değerle atıldı ve tek kullanımlık kaldı. Normal zar oyunun kendi rastgeleliğiyle çalıştı.
- **Hikâye.** Son önizlemesi gösterildi, form ve durum değişmedi, panel kapandı.
- **Karakter ve savaş.** Hub'dan gerçek koşu başlatıldı. Dokunulmazlık, can, kademe ve silah kuşanma çalıştı; hitbox erişimi 1,48 ve 70°.
- **Senaryolar.** Yedi M/K senaryosunun hepsi ölçüm üretti (§4).
- **Düşmanlar ve boss.** Doğurma ve ödülsüz kaldırma çalıştı. Gerçek faz geçişi 0→1 oldu. Yeniden başlatma aynı odayı ve aynı tohumu (1313) kullandı.
- **Telemetri.** Sayaçlar, koşu saati (83,7 / 83,6 sn) ve kareler okundu. Kayıt ve tekrar sapma raporu üretti; tekrardan sonra girdi açık.
- **Asset Lab.** DevAssetLab sahnesi açıldı. Katalog: 24 karakter/düşman, 6 NPC, 14 silah, 143 malzeme, 694 klip. Model gösterildi, klip 5. kareye adımlandı, VFX oynatıldı, Hub'a dönüldü.
- **Dönüş.** Asset değeri geçici uygulandı. Play kapandı ve normal oturumla yeniden açıldı. İkinci aşamada:
  - oturum normal, yalıtım kapalı;
  - gerçek kayıt izi giriş anıyla aynı (`ea687cdad520`);
  - test altını yok (851 / 851), PlayerPrefs temiz;
  - asset değeri özgün değere geri yazılmış (0,22).

Test sırasında bulunup düzeltilen gerçek hatalar:
1. Girdi kaydı kare işaretlerini süzüp atıyordu (işaretin aygıtı yok), bu yüzden tekrar bütün olayları tek karede oynatıyordu. Kayıt filtresi işaretleri tutacak şekilde düzeltildi. Doğrulama: 30/30 tıklamalı kare, 184 kare Move okundu, 960/960 olay oynatıldı.
2. Tekrar aygıtları oyuncunun PlayerInput kullanıcısına eşlenmiyordu. Açık eşleme eklendi.
3. Kayıt ile tekrar arasında bir kare "meşgul değil" görünüyordu (izleyen araç kaydı bitmiş sanıyordu). Tekrar artık aynı karede başlıyor.
4. K49 senaryoları, önceki saldırı sürerken silahı kuşanamadığı için sessizce düşüyordu. Senaryo 3 saniyeye kadar bekliyor; durum satırı artık kurulum nedenini gösteriyor.
5. Senaryolar önceki senaryonun tohumunu devralıyordu, yani sonuç çalıştırma sırasına bağlıydı. Her senaryo artık kendi sabit tohumunu kullanıyor (303 / 1313 / 1314 / 1319).
6. Test oturumu dilimin kısayolları yüzünden gerçek 11 odalık bölüm yerine 3 odalık sahne listesini kullanıyordu. Ayrıldı.

## 4. M/K vakaları: tekrarlanabilir ölçüm (düzeltme yok)
Değerler izole kopyadaki Play denemesinden alındı; oyuncu girdisi sürülmüyor, aksi belirtilmedikçe.

| Vaka | Senaryo | Ölçülen (2026-12-14) | Sonraki M/K işi için ne gösteriyor |
|---|---|---|---|
| M03 Tuzakçı takılması | `M03-tuzakci` (Room_01, tohum 303) | 12 sn, 30 örnek, takılma 0, hedef değişimi 7 | Bu tohum ve sürede takılma yok. Senaryo daha uzun süre ya da farklı tohumla elle çalıştırılmalı. Takılma olursa salınım / kıpırtısızlık / tuzak yanı ayrımı ve son bölümün konumları kaydedilir. |
| K13 Şövalye vuramıyor | `K13-sovalye` (tohum 1313) | 9 sn: 5 hamle, 5 taahhüt, **isabet 0**, savunulan 2, kimseye değmeyen 3 (1'i taahhütte menzil dışı), ortalama taahhüt mesafesi 5,98 / erişim 7,00, adalet ertelemesi 0 | Durağan oyuncuya bile 5 hamleden hiçbiri isabet etmedi. Kimseye değmeyen 3 hamle, taahhüt anındaki hedefleme ve erişimin incelenmesi gerektiğini gösteriyor. |
| K13 Heroine saldırı başlatmıyor | `K13-heroine` (tohum 1314) | 9 sn: 7 hazırlık başladı. Nedenler: hamlede (Hazırlık) %32, karar gecikmesi %18, senaryolu ara %17, Taahhüt %13, Toparlanma %15 | Bu kurulumda saldırı başlıyor. Manuel bulgu ("başlatmıyor") muhtemelen oyuncu konumu ya da faz koşuluna bağlı. Elle oynarken aynı senaryo neden dağılımını verir. |
| M19 Elyra bıçağı | `M19-elyra-bicak` | 5. koşuda 15 sn: 10 bıçak bırakıldı, 10 isabet (50 hasar), ıska 0, öldürme 0, dolaylı öldürme olgusu +0. 6. koşuda boss odası yeniden başlatıldıktan sonra Elyra sahadan çekildi; ölçüm yok | Bıçak isabet ediyor ama ölçüm süresinde öldürme yok; KillOwnership ve IndirectKill yolu öldürmeyle birlikte yeniden çalıştırılmalı. Senaryo, oda yeni değiştiyse Elyra'yı tutamıyor; temiz bir odada çalıştırılmalı. |
| K20 Fay Hattı kit davranışı | `K20-fay-hatti` | 15/15 saldırı kabul edildi, 14 temas. T2+ ağır isabet 4 (başında Artçı hazır 4), artçı 4, artçısız T2+ ağır isabet 0 | Bu kurulumda kit kuralı tutarlı. Manuel bulgu başka bir kademe, nadirlik ya da kombo kesilmesiyle denenmeli (senaryo kademeyi tutar). |
| K49 İğne / İkiz Kıymık temas zamanı | `K49-igne-ikiz` | İğne: adım 3 görsel 400 / mekanik 392 ms (Δ 8), adım 4 görsel 290 / mekanik 222 ms (**Δ 68**). İkiz Kıymık: adım 3 Δ 3, adım 4 **Δ 69** (her biri n=2) | Görsel darbe mekanik temastan yaklaşık 70 ms sonra geliyor, yalnız 4. adımda. "Erken görsel darbe" gözleminin tersine, sorun 4. adımın klip ya da hız eşleşmesinde olabilir. |
| K49 Babanın Boynuzu animasyon uyumsuzluğu | `K49-babanin-boynuzu` | 6 saldırının hepsi `Hero_Slash1`; Hero_Slash1 yedeği **oynadı**; hız 1,79. Adım 1 Δ 26 ms; adım 2–4 örnek yok | Silahın kendi klip seti çözülmüyor ve yedek klip oynuyor. Ayrıca kombo 1. adımdan ileri gitmiyor. Uyumsuzluğun kaynağı bu iki ölçümle açık. |

## 4b. Gelecek M/K işleri için test senaryoları
- Senaryolar Genel > Senaryolar listesindedir; aynı tohum ve aynı oda ile tekrar çalıştırılabilir. Düşman/boss senaryolarında karşılaşmayı yeniden başlatma aynı yapılandırmayı kullanır.
- Bir düzeltmeden önce ve sonra aynı senaryo çalıştırılıp durum satırları karşılaştırılır. K49 ve K20 durum satırları Savaş > Zaman çizelgesi satırlarıyla doğrulanır.
- Elle oynanan vakalarda: Telemetri > Girdi kaydı ile 5–30 sn kaydedilir, dosyaya kaydedilir, düzeltmeden sonra yüklenip tekrar oynatılır. Sapma raporu ilk ayrılan olguyu gösterir.
- Otomatik deneme: `py -3 Tools/AssetStudio/unity/isolated.py run --method AstralGameplayPlaytest.StartBatch --no-quit --expect-result -- -tbGameplayLook -tbDevMode` (izole kopya, yaklaşık 4–5 dk). Yalnız telemetri ve tekrar için `-tbDevYalnizTelemetri` eklenir.
- Build denemesi: test build'i `-tbDev bagimsiz -tbDevCheck ÇIKTI` ile çalıştırılır. Kare istatistiği, sayaçlar, kare ilerletme, K49 ve gerçek kayıt izi tek dosyaya yazılır.

## 5. Build, performans ve kayıt doğrulaması
Build'ler izole kopyada `AstralPlayerBuild.BuildWindows` ile alındı (ürün adı `TempoBlade_AstralTest`); oyuncu ayrı bir Windows masaüstünde, kullanıcının ekranına dokunmadan çalıştı.

**Test build'i** (`-tbTestBuild` → TB_SMOKE tanımı), `-tbDev bagimsiz -tbDevCheck`:
- Yalıtım: açılışta test oturumu, `SaveSandbox` etkin; Hub'da `SaveManager.IsSandboxed` doğru.
- Panel kuruldu. Hub ve gerçek Gameplay odası açıldı (1 düşman).
- Kare istatistiği. Makine: RTX 4060 Laptop, 1920×1080, D3D12, Yüksek kalite. **vsync açık** ve ekran yenilemesine kilitli (p50 13,89 ms ≈ 72 Hz).

  | Sahne | Ort. FPS | P50 | P95 | P99 | Maks. | >16,67 ms |
  |---|---|---|---|---|---|---|
  | Hub | 57–84 (denemeye göre) | 13,89 | 13,9–27,8 | 20,8–34,7 | 27,8–48,6 | %2–45 |
  | Gerçek oda | 71–82 | 13,89 | 13,9–20,8 | 20,8–27,8 | 48–111 | %3–14 |

  Ölçümler beş build denemesinden alındı; ayrı masaüstünde arka plan önceliği ve ilk açılış yüklemeleri dalgalanma yaratıyor. **60 FPS taban, oda ölçümlerinde ortalama ve P50'de karşılanıyor; P95/P99'da kısa düşüşler var. 120 FPS hedefi bu ölçümle doğrulanamaz**, çünkü vsync açık ve kare ekran yenilemesine kilitli. Hedef için vsync kapalı, ön plandaki bir ölçüm gerekir. Bu teslimin performans iyileştirme işi yoktur; yalnız ölçer.
- Sayaçlar (build'de gerçek örnek). Ana iş parçacığı 9,95 ms, draw call 1930, SetPass 317, üçgen 1,35 M, köşe 1,70 M, toplam bellek 690 MB, GC 14 MB, sistem 1128 MB, Animator 7, derili çizici 128 (52 görünür).
  - Bu oyuncuda "Ölçülemedi" diye gösterilenler: render iş parçacığı, Animators.Update, GC ayırma ve Batch kaydedicileri (development build olmadığı için yok), Gfx belleği, FrameTimingManager (Player Settings'te Frame Timing Stats kapalı).
- Zaman: duraklatma çalıştı. 5 kare ilerletme tam 83,3 ms (5 × 1/60).
- K49 senaryosu build'de çalıştı. İğne adım 3: görsel 178 / mekanik 389 ms (Δ −211). Adım 4: 222 / 222 ms (Δ 0).
  - Editördeki değerlerden (400/392, 290/222) farklı. Build'de proje kuklası yok; yerine ×1000 canlı, sersemletilmiş yakın dövüşçü kullanılıyor ve silah klip çözümü değişebiliyor. Bu fark K49 işinde ayrıca incelenmeli.
  - İkiz Kıymık build'de ölçülemedi ("silah yok": build'de yüklü WeaponSO değil; §6).
- Gerçek kayıt izi: "DEĞİŞMEDİ", engellenen PlayerPrefs yazımı 0.

Bu denemede bulunup düzeltilenler:
1. Öz denetim, kayıt nesnesinin yalıtımını ana menüde arıyordu (SaveManager Hub'da uyanır). Denetim Hub'a taşındı.
2. Build'de proje kuklası olmadığı için yerine geçen yakın dövüşçü ölüyordu. Artık oyunun kendi yoğunluk ayarıyla ×1000 can ve ×0,05 hasar alıyor, altın vermiyor.
3. Otomatik savaş senaryosu sırasında oyunun **Donan Saniye** anı açılıp oyuncu girdisini bekleyerek oyunu durduruyordu (editör batchmode'unda bastırıldığı için Play denemesinde görünmüyordu). Senaryo artık anı oyuncunun Esc yoluyla (`DonanSaniye.Skip`) kapatıyor ve olay günlüğüne yazıyor. Mekanik değişmedi.

**Yayın build'i** (tanım yok):
- `Managed/Assembly-CSharp.dll` içinde `DevModeRoot`, `DevGeneralCategory`, `DevScenarios`, `DevEncounter`, `DevAssetLab`, `DevInputReplay`, `DevNextRoll` adları **yok**. Test build'inde hepsi var (karşı kontrol).
- `-tbDev bagimsiz -tbDevCheck` ile 40 sn çalıştı: oyuncu günlüğünde `[DevMode]`/`[DevCheck]` satırı 0, denetim dosyası oluşmadı.

**Gerçek kayıt.** Kullanıcının `Documents/TempoBlade` dosyaları (boyut + SHA-256) ve üç HKCU anahtarı (`DefaultCompany\TempoBlade`, `SilkCoatGames\TempoBlade`, `Unity\UnityEditor\DefaultCompany\TempoBlade`) işe başlamadan alındı ve bütün Play ve build denemelerinden sonra yeniden alındı: 53/53 satır birebir aynı.

## 6. Kalan boşluklar ve doğrulanmamış davranışlar
- **Manuel kabul yapılmadı.** Panelin elle kullanımı, fareyle doğurma, hitbox çizimi ve zaman çizelgesinin ekranda okunurluğu batchmode'da ekransız denendi; görsel kontrol yapılmadı. Çizim ve panel yerleşimi kullanıcı denemesi bekliyor.
- **Tekrar oynatma.** Girdi sürülüyor. Bu denemede olgu dizileri 1. sırada ayrıldı: tekrarda baştaki bir `AttackWhiffed` fazladan. Sapmanın kaynağı (fizik ya da AI zamanlaması mı, kayıt başlangıç noktası mı) araştırılmadı. Tam belirlenimcilik yok ve iddia edilmiyor. Tekrar sırasında F12 çalışmaz; "Durdur" düğmesi çalışır.
- **Zorla saldırı yok** (bilerek; yukarıda). Pencere zinciri yalnız izlenir.
- **Kaldırılması bilerek desteklenmeyen işlemler.** Tek perk kaldırma (API yok; yalnız respec), "ölü" ya da "sendelemiş" durumunu yazma (güvenli yol yok). Arayüz nedenini söyler.
- **Asset Lab.**
  - Görsel darbe karşılaştırması hesaplanır, ölçülmez.
  - Kahraman gösterim kopyasında Humanoid klip uyarısı çıktı ("modelin avatarı Humanoid değil"); kare adımı çalıştı ama poz doğrulanmadı.
  - Laboratuvara girmek mevcut odayı kapatır.
  - `HitSpray.EmitOnEnemy` yalnız bağlı kipte kullanılabilir.
- **Sayaçlar.** Editörde Telemetri sekmesi açık değilken örnek toplanmaz ("henüz örnek yok"). Render iş parçacığı kaydedicisi editörde yok. Development build olmayan oyuncuda render sayaçları "Ölçülemedi" gösterir.
- **Build'de silah kataloğu.** Build'de katalog yalnız yüklü WeaponSO'ları görür (editördeki proje taraması yok). Bu yüzden bazı silahlar ("İkiz Kıymık") kuşanılamaz ve K49 senaryosunun ikinci yarısı build'de ölçülemez. Proje kuklası (`Enemy_Dummy`) build'de yok; yerine dayanıklı yakın dövüşçü kullanılır.
- **Performans hedefi.** 120 FPS doğrulanmadı (vsync açık ölçüm). Development build olmayan test oyuncusunda bazı Profiler sayaçları yok.
- **Donan Saniye.** Otomatik savaş senaryoları anı Esc yoluyla kapatır. Düşman ve boss senaryolarında (M03/K13/M19) an açılırsa ölçüm durur ve oyuncu Esc'ye basmalıdır; bu durum build'de denenmedi.
- **Elyra senaryosu** boss odası yeniden başlatıldıktan hemen sonra çalıştırılınca Elyra'yı tutamadı.
- **Gerçek savaş sırasında** test oturumuna geçilemez; bu bir tasarım sonucudur (S01 güvenli nokta). Koşu içinde yalnız inceleme yapılır.
- **Telemetri tohumu.** Karşılaşma tohumu batchmode'da otomasyon gereği sabittir (`0`); normal editör ve build test oturumunda normal zar kullanılır. Bu, Play denemesinde doğrulanamaz.

## 7. Değişen dosyalar
Yeni dosyalar:
- `Assets/_Project/Scripts/DevMode/` (43 dosya, ~11.300 satır):
  - Çekirdek: `DevSession`, `DevCore` (yollar, denge, olay günlüğü, zaman, çizim), `DevGui`, `DevModeRoot`, `DevScenarios`, `DevBuildCheck`.
  - Kurallar: `Rules/DevModeRules`.
  - Alt klasörler: `Categories/` (9 kategori), `Character/`, `Encounter/`, `Progression/`, `AssetLab/`, `Telemetry/`.
- Altyapı: `Managers/Save/TbPrefs.cs`, `Managers/GameplayInputBlock.cs`, `Editor/DevModeEditorMenu.cs`, `Editor/AssetStudio/AstralGameplayPlaytest.DevMode*.cs` (5 dosya).
- Araçlar: `Tools/release-compile-check.sh`, `Tools/OmurgaHarness/DevModeTests.cs`, `Tools/OmurgaHarness/DevModeIlerlemeTests.cs`, `Tools/OverhaulHarness/DevTimeScaleTests.cs`.

Değişen oyun dosyaları:
- **Kayıt.** `SaveSandbox` (DevSession bayrağı, EnterDevSession), `SaveManager` (EnterDevProfile).
- **Zaman.** `ImpactCameraMath` (`TimeScaleRules.Decide` için taban ölçek), `HitStopManager` (DevBaseScale).
- **Girdi.** `PlayerActionDriver`, `PlayerCombat`, `PlayerController`, `PerkAbilityKeys` (girdi tutma koşulu).
- **PlayerPrefs.** `SkillTreePanel`, `TempoKeybinds`, `TempoSettings`, `IsoStage` (PlayerPrefs → TbPrefs).
- **Test oturumu ayrımı.** `RouteFlow` (Decide internal), `RunManager` (GetRoomAt internal), `EditorTestFlow` (DevSession ayrımı).
- **Demirci.** `WeaponProgressionService` (yalnız dev build'de DevNextRoll).
- **Ölçüm.** `EnemyLocomotion` (yalnız kayıt: LastGoal ve LastGoalFrame).
- **Play denemesi.** `AstralGameplayPlaytest` (`-tbDevMode` yönlendirmesi).
- **Harness.** Omurga ve Overhaul `Program.cs` / `run.sh`.

Kayıt biçimi değişmedi; mevcut kayıtlar aynen yüklenir.
