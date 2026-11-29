# Combat Overhaul dalgası

Güncelleme: 2026-11-29. Dal: `feature/combat-overhaul` (`feature/omurga-dalgasi` üstünden), paket başına commit, push yok.

Kaynak: [skill-tree-ve-combat-overhaul-v1.1.md](skill-tree-ve-combat-overhaul-v1.1.md) (onaylı tasarım kararları). Bu belge o tasarımın bu dalgada **nasıl uygulandığını**, benim verdiğim kararları, sınırları ve test listesini kaydeder.

**Durum:** kodlandı. Unity'nin derleyicisiyle `Assembly-CSharp` ve `Assembly-CSharp-Editor` 0 hata; konsol denemeleri geçiyor (bölüm 8). **Hiçbir şey Unity'de oynanmadı, görülmedi ya da duyulmadı.** Önceki üç dalganın oynanmamış kısımları da hâlâ oynanmadı.

## 1. Kullanıcı kararları (2026-11-28)

- Perk derinliği: çekirdek + dilim. 174 perk veride; bu dalgada bütün Temel ve Yan perk'ler ile ağaç başına bir uzmanlaşma kodlanır.
- Oynayarak test en sonda.
- Kamera, asset ve animasyon yenilemesi bu dalgadan sonra gelecek; bu dalgada yeni model, klip, illüstrasyon yok.
- Alt ajanlar serbest: Claude (Opus, Sonnet), Codex, Gemini Neon.

## 2. Mimari: tek omurga

Belgenin §12.1'deki dokuz sorumluluk tek bir olay omurgası olarak kuruldu. Saf C# sınıfları `Assets/_Project/Scripts/Combat/Core/` altında, çalışma anı erişimi `CombatCore`.

| Parça | Dosya | İş |
|---|---|---|
| Eylem zaman çizgisi | `ActionTimeline.cs` | Hazırlık / etkin / toparlanma; yasal geçiş pencereleri |
| Eylem çözücü | `ActionResolver.cs` | Tek girdi kapısı; iki şerit (El, Hareket); bağlam; tampon; birleşik eylem |
| Bekleme defteri | `CooldownLedger.cs` | Bütün bekleme süreleri; alt sınır ve iade sınırı |
| Tehdit defteri | `ThreatLedger.cs` | Her düşman saldırısı ve mermi tek kimlik, tek savunma sonucu |
| Olgu yolu | `CombatFact.cs` | Çözülen her şey kökeni belli bir olgu; ikincil olgu birincil ödül doğuramaz |
| Tempo ekonomisi | `TempoEconomy.cs` | Savunma Bütçesi, Alacak, Karşılık Gücü, bağlamsal düşüş |
| Hesaplar | `CombatMath.cs` | Çarpışma gücü bantları, darbe şiddeti, etki birleştirme, havuz, tekrar sınırı |
| Darbe yönetmeni | `VFX/ImpactDirector.cs` | Hitstop, yavaş çekim, sarsıntı, kamera itmesi ve zoom'un tek karar yeri |
| XP defteri | `Progression/SkillTree/SkillXpLedger.cs` | Olgulardan artı / eksi XP ve run sayaçları |

Tempo, XP, Nabız adımı, Ölçü notası, Karşılık Gücü ve darbe hissi artık oynanış koduna dağılmış çağrılar değil, olgu aboneleridir.

Sayıların tamamı `CombatCoreRules` içinde (kod varsayılanı). Asset isteğe bağlı: `Resources/CombatCoreRules.asset`. Düşman tarafının sayıları `CombatRulesSO` içinde (eklemeli alanlar).

## 3. Oyuncu tarafı (oynayınca fark edilecekler)

- **Saldırı evreleri:** hazırlığın ilk %35'inde Dash ya da Parry ile vazgeçilebilir; sonrası taahhüt. Etkin evrede hiçbir geçiş yok. Toparlanmanın %45'inden sonra Dash'e, %55'inden sonra Parry'ye, %60'ından sonra bir sonraki vuruşa geçilir. Arada basılan tuş 0,18 sn tamponda bekler.
- **Kombo verisi olmayan silahlar** artık tek vuruş değil: kılıç 3 adım (sağdan sola, soldan sağa, ağır yukarıdan), büyük kılıç 2 ağır adım. Asset'lere dokunulmadı; kod varsayılanı (`WeaponComboDefaults`).
- **Parry bağlama göre:** hazır bekleyişten ("Odaklanmış") başlangıç ×0,75 ve bekleme ×0,8; saldırıdan hemen sonra ×1,4 ve ×1,2; Dash ile birlikte ×1 ve ×1,6. Taban bekleme 1,2 sn (eskiden yaklaşık 0,08 sn).
- **Dash + Parry** artık tasarlanmış birleşik eylem: ikisi birlikte çalışır, iki bekleme de uzar. Eski kazara "Parry Dash'i keser, bekleme yazılmaz" yolu kapandı.
- **Temel Dash** 0,12 sn dokunulmazlık verir (eskiden perk'siz yoktu).
- **Tek tehdit, tek ödül:** bir Parry penceresi birden çok farklı saldırıyı bloklayabilir, ama her saldırı bir kez ödül verir. Aynı saldırıya hem Dash hem Parry tek ödüldür.
- **Savunma Bütçesi:** karşılaşma başına 24. Art arda kusursuz savuşturma +12 / +8 / +4 / +0 Tempo verir. Bütçe yalnız gerçek ilerlemeyle (hasar, gard ya da denge kırma, yansıyan mermi, öldürme) yenilenir.
- **Alacak** (benim önerim): bütçe yüzünden verilemeyen savunma Tempo'sunun yarısı, en çok 12'ye kadar alacağa yazılır; ilerleme bütçeyi yenilerken dolu Tempo'ya döner. Sayaçta içi boş dilim olarak görünür, tahsil edilince dolar. Kapatma: `tempo.alacakEnabled`.
- **Karşılık Gücü:** 1,00–1,50 arası. Kusursuz Parry +0,20, son anda kaçınma +0,30, çarpışma +0,40, Kanlı Kabul +0,25; aynı savunmanın tekrarı yarı verir. Bir sonraki saldırı girişiminde tamamı tüketilir, ıska da tüketir.
- **Çarpışma artık güç oranı:** oyuncu gücü (silah ağırlığı, ağır ya da hafif adım, Tempo kademesi, Vurgu, Karşılık Gücü, zamanlama) ÷ düşman saldırısının gücü. 1,5 ve üstü ezici, 1,15 üstü kazanç, 0,85–1,15 dengeli, altı kayıp (oyuncu sendeler ve vuruşu yer). Bosslar topyekûn hariç değil; saldırı başına uyumluluk var.
- **Temel mekanikler herkese açık:** kusursuz Parry, mermi sektirme ve karşı saldırı penceresi artık perk gerektirmiyor.
- **Tempo düşüşü bağlamsal:** yakın zamanda başarılı eylem varsa düşmez; gerçek tehdit hazırlanırken yavaş düşer; toparlanma ve Es sırasında neredeyse durur; etkisiz beklemede normal, savaşta kaçarken daha hızlı düşer.
- **Ölçü:** S ve Ç notaları tehdit başına bir kez yazılır; Kanlı Kabul de S yazar. Es, bir sonraki saldırının yasal olduğu andan ölçülür. Aynı karede çözülen notaların sırası A, S, Ç, V.

## 4. Düşman tarafı

- **Ortak beyin** (`Enemy/Brain/EnemyBrain.cs`): gözlem → konumlanma → hazırlık → taahhüt → toparlanma. Taahhüt noktasından sonra hamle ve nişan değişmez; hedef izleme sınırlı süre ve dönüş hızıyla. Tam dönüştürülenler: Melee, Duelist, Warden, Assassin, Caster, Trapper, Resonator. Uyarlayıcıyla bağlananlar (tehdit kimliği, bütçe, adil uyarı): Dasher, Deadeye, Kamikaze, WardenLinker, bosslar.
- **Adalet kuralı her yerde:** baskı, Tempo kademesi ve Rally hiçbir uyarı süresini kısaltamaz. Tempo kademesine göre uyarı kısaltmaları kaldırıldı.
- **Duelist:** yatay kesik, ağır iniş (Parry'lenmez, çarpışılır), saplama, gecikmeli kesik, sahte hamle (yalnız elit), çift darbe, karşılık (yalnız oyuncu gözle görülür biçimde saldırırken), gard duruşu.
- **Savaş Direktörü:** tehdit bütçesi normal odada 3, en çok 2 saldırgan (hafif 1, ağır 2, alan 3). Bekleyenler adil sıraya girer; pahalı bir hamle sırayı kilitleyemez; 2,5 sn bekleyene kapasite ayrılır. Uzak saldırganlar ve bosslar sıra beklemez ama bütçeyi tüketir.
- **Can / Gard / Denge ayrı:** gard kırılınca aktif savunma açılır ama düşman sendelemez; denge kırılınca sendeler. Bossta ardışık gard kırma arası 6 sn, denge kırma arası 8 sn.
- **Oda yoğunluğu çalışma anında azaltılır** (asset'lere dokunulmadı): normal oda ilk dalga 2–3, sonraki dalgalar 3–5, elit + 0–2 destekçi, boss + 1. Dalga sayısı normal odada en çok 3. Yüzde 15 olasılıkla son dalga "kalabalık" (6–8). Normal düşmanın canı ×1,3, hasarı ×1,15. Oda başına toplam altın korunur.
- **Yeni arketipler (yer tutucu):** Berserker (Footman modeli; kesilmesi zor üçlü zincir, sonunda büyük açıklık) ve Colossus (GreatDemon modeli küçültülmüş; yer vuruşu ve süpürme; arkadan ve yandan fazladan denge hasarı). Asset'leri menüyle kurulur, hiçbir odada değiller.

## 5. Skill Tree

- **Kurallar** (`Progression/SkillTree/SkillTreeRules.cs`): 6 ağaç, seviye 0–25, seviye başına 1 puan; Temel 1, Yan 1, Büyük 2, Ustalık 3. Ağaç başına tek uzmanlaşma (ilk Büyük alımıyla seçilir). Büyük perk için en az 3 Temel ve aynı dalın bir önceki Büyük'ü gerekir; Ustalık için dört Büyük'ün tamamı. İnsan ve İblis ortak form havuzunu paylaşır; yalnız etkin formun ağacı düzenlenir.
- **XP eğrisi:** seviye n'nin bedeli `60 + 30n + 5n²`. Birikimli: seviye 5 için 1.025, 10 için 4.175, 15 için 10.700, 20 için 21.850, 25 için 38.875. Yüklemede seviye ve XP birbiriyle uzlaştırılır: seviye düşmez, eksik olan taraf yükseltilir, XP 38.875'i aşamaz.
- **XP kaynağı:** oda sonu puanı yerine olgu başına XP (belge §4.2 tablosu, tehdit kalitesi çarpanı). Eksi XP yalnız doğrulanabilir hatalardan; seviye tabanının altına inmez. Pasif Tempo düşüşü XP kesmez; yalnız hasarla gelen kademe kaybı keser. Hub'da ve eğitim kuklasında XP yok. Kazanılan XP ölümle kaybolmaz.
- **Kayıt v2:** eski eksen rütbesi × 25 / 11 (aşağı yuvarlanır) yeni seviyeye taşınır, harcanmış bütün puanlar iade edilir, eski düğümler kapanır. Göçten önce `save.v1.bak.json` alınır.
- **Perk katmanı** (`Progression/SkillTree/Runtime/`): stat anahtarları (tek yerde birleşir, alt ve üst sınırlı), veri tetikleyicileri (sınırlayıcılı), özel davranış sınıfları. Eski dört perk kontrolcüsü ve eski ağaç yöneticisi etkisiz kabuk; prefab ve sahnelerden temizlik menüsüyle kaldırılır.
- **Arayüz, "Kırık Mühür":** her ağaç dairesel bir mühür; üç uzmanlaşma üç parça. Seçilmeyen parçalar kopmuş ve soluk durur, seçilen parça kayıp yerine oturur. Zoom, pan, arama, filtre, dal karşılaştırma, puan harcamadan plan, favoriler, iki adımlı respec (iade edilen puan başına 50 altın). Düzenleme yalnız Hub'da; başka yerde salt okunur. Perk görselleri prosedürel işaret.
- **Run sonu raporu, "Savaşın Yankıları":** ağaç başına brüt, kayıp ve net XP, seviye, nereden kazanıldığı, geliştirilebilecek hatalar, temel eylem sayıları, savaş tarzı özeti.

### Bu dalgada etkin perk'ler

Bütün Temel (30) ve Yan (54) perk'ler ile şu uzmanlaşmalar: **Akıncı** (Dash), **Çelik** (Parry), **Virtüöz** (Cadence), **Hazne** (Overdrive), **Azim** (İnsan), **Kan Ayini** (İblis). Kalan 12 uzmanlaşma arayüzde görünür, "Bu dalgada etkin değil" işaretiyle satın alınamaz.

Yan ve uzmanlaşma perk'lerinin ilk sayıları [perk-sayi-taslagi-gemini.md](perk-sayi-taslagi-gemini.md) taslağından yola çıkar; fiilen uygulanan değerler `PerkRegistry.cs`, `PerkRegistry.Guard.cs` ve `PerkRegistry.Edge.cs` dosyalarındadır.

### Perk sayımı

174 perk'in **111'i çalışıyor**: 30 Temel, 51 Yan, 30 Büyük ve Ustalık.

**Pasif kalan üç Yan perk** (olmayan sisteme dayanıyor, dürüst bir tekli karşılığı yok):
- D28 Tuzak Okuyucu: oyunda gizli tuzak yok.
- P29 Meydan Okuma ve H11 Güven Veren Varlık: yoldaş sistemi yok.

**Geçici tekli alternatifle giren perk'ler** (belgede olmayan tasarım; kart metninde "Geçici tekli alternatif" notu var, oynanınca kalıp kalmayacağına kullanıcı karar verir):
- D11 Sessiz Adım: düşmanın 120° görüş konisi dışından başlayan Dash, o düşmanın bir sonraki kararını 0,25 sn geciktirir (düşman başına 4 sn).
- H12 Güvenli Adım: odadaki ilk tuzak hasarı 3 sn boyunca %40 azalır.
- H13 Merhamet: kritik canda gerçek bir ağır saldırıyı karşılamak %8 iyileştirir (belge §11.5 tekli halini istiyordu).
- H19 Temiz Nefes: oyuncu her odada yeniden doğduğu için taşınan etki olmuyor; yerine odaya girişte 3 sn olumsuz etki süresi yarıya iner.

**Belgeden bilinçli sapmalar:**
- Çelik: kaybedilen çarpışma 5 enerji verir (taslakta 10; kaybederek biriktirme olmasın). Kırılan Çember 20 enerji harcar (taslakta 40; ustalığa ulaşılabilsin). Çeliğin İsyanı bossa yalnız denge hasarı verir.
- Akıncı: "bedelsiz Dash", bekleme süresinin alt sınıra (%30) kadar yenilenmesidir; sıfır bekleme yoktur.
- Virtüöz: Akış, Tempo üretmez (taslaktaki +3 Tempo alınmadı). Staccato ayrı bir zamanlama penceresi değil, isabet sonrası geçiş penceresinin erkene kaymasıdır; etkin evre hiç kesilmez.
- Hazne: rezerv run içinde odalar arasında taşınır (`RunManager.runTempoReserve`), run sonunda sıfırlanır. İkinci Zirve tam rezervde ilk Tempo kaybında kendiliğinden de başlar.
- Kan Ayini: Kan Adağı mevcut canın %10'unu alır, can azami canın %20'sinin altına indirilemez; hiçbir olgu, Tempo ya da XP üretmez. Kızıl Ahit'te bossa karşı hedef: bir denge kırma ya da azami canının %12'si kadar doğrudan hasar; boss senaryolu duraklamadayken süre işlemez.
- İyileştiren Yan perk'ler (P12, H13, H28) oda başına azami canın %25'i kadar ortak bir bütçe paylaşır.

**Elle kullanılan yetenekler** (belge §5.4, her perk'e ayrı tuş yok): iki ortak tuş. "Tempo Yeteneği" (varsayılan R): Hazne'yi boşaltır, rezerv doluysa İkinci Zirve'yi başlatır. "Form Yeteneği" (varsayılan F): kısa basış Kan Adağı, basılı tutma Kızıl Ahit. İkisi de Ayarlar'dan değiştirilebilir.

## 6. Darbe hissi

- Hafif ve normal isabette yalnız iki karakter donar (15–50 ms). Ağır ve üstünde dünya durur. Özel darbede yavaş çekim basamaklı bırakılır, toplam 400 ms altında. Iska hiçbir efekt almaz.
- Kamera: ağır darbede vuruş yönünde itme ve kısa zoom; çarpışmada iki yönlü itme. Zoom, oyuncuyu ve açık tehdidi olan düşmanları kadrajda tutacak şekilde sınırlı. İki kamera kipinde de çalışır.
- Ayarlar: yeni "Sinematik yoğunluk" kaydırıcısı zoom ve yavaş çekimi kısar; "Ekran sarsıntısı" sarsıntı ve itmeyi kısar. Oynanış zamanlaması değişmez.

## 7. Benim verdiğim kararlar (belgenin açık bıraktığı yerler)

- Alacak (bölüm 3).
- Eylem çözücüde iki şerit: birleşik eylem, iki şeridin uyumlu bir çiftle aynı anda dolu olmasıdır; üçlü birleşim yapısal olarak imkânsız.
- Hazırlıkta vazgeçme penceresi (ilk %35).
- Büyük perk'ler dal içinde sıralı zincir.
- Tempo eşikleri 40 / 70 / 90 değişmedi.
- Son anda kaçınma ödülü için oyuncunun Dash başında gerçekten saldırı alanında olması gerekir.
- Riposte ve Gölge Atılması'nın kırdığı gard XP verir ama Savunma Bütçesini yenilemez (savunma kendini beslemesin).
- Eski dövüş yolu anahtarla açık tutulmadı; geri dönüş `feature/omurga-dalgasi` dalıdır.

## 8. Doğrulama

Çalıştırılan (Unity açılmadan):

```bash
bash Tools/compile-check.sh        # iki derleme birimi
bash Tools/OverhaulHarness/run.sh  # bu dalganın saf mantığı
bash Tools/OmurgaHarness/run.sh    # önceki dalga + kayıt göçü
```

Kapsanan: evre ve geçiş yasallığı, birleşik eylem bedelleri, alt sınırlar, tehdit başına tek ödül, yalnız savunmayla T1'e bile çıkılamaması, Karşılık Gücü tüketimi, çarpışma bantları, olgu derinliği sınırı, tehdit bütçesinde kapasite ve adil sıra, gard sayacı, XP tabanı ve cezalar, 18 uzmanlaşmanın 25 puanlık tam yapısı, 486 uzmanlaşma birleşimi, kayıt v1 → v2 göçü, mühür yerleşiminde çakışma olmaması, rapor metinleri.

Son sayılar (2026-11-29): derleme iki birimde 0 hata; `OverhaulHarness` 1862/1862; `OmurgaHarness` 384/384.

İnceleme: Codex (gpt-6.2-sol, salt okunur) üç tur inceleme yaptı, toplam 40 bulgu; hepsi ya düzeltildi ya da önceki commit'le kapanmıştı, düzeltmelerin denemeleri eklendi. Sonsuz döngü, 25 puan sınırının aşılması ya da seviye tabanının delinmesi bulunmadı. En önemli yakalananlar: aynı tehditten çift ödül yolları, ölü ya da kesilmiş oyuncunun açık savuruşu, uyarıdan sonra yeniden nişan alan boss ve Assassin, pasif Tempo düşüşünün XP kesmesi, üst üste binen perk'lerin toparlanma tabanını delmesi, boşluğa savurarak ritim XP'si. Gemini Neon (gemini-4-neon-high) 84 perk için sayı taslağı yazdı.

**Çalıştırılmayan:** Unity Play Mode, derleme (build), gerçek `JsonUtility` ile kayıt gidiş-dönüşü, kare sırası ve duraklatma davranışı, bütün görsel ve işitsel sonuçlar.

## 9. Sınırlar ve bilinen eksikler

- Oynanmadı. İlk oynamada omurganın sayıları büyük olasılıkla, bazı kuralları belki değişecek.
- Göstergeler görülmedi: Alacak kılıç sayacında içi boş bir dilim, Savunma Bütçesi bıçağın üstünde 12 çentik, perk kaynakları (Çelik enerjisi, İrade, Akış, Hazne, Kan Mührü, Kızıl Ahit) sayacın altında bir şerit olarak çiziliyor; yerleşim ve okunurluk oynanınca bakılacak.
- XP tablosundaki bazı kaynakların olgusu yok: tehlikeli alandan kaçınma, kaçış sonrası karşı saldırı, Kanlı Kabul sonrası karşılık, İmza kombosu, yoldaş koruma, ritim vuruşu kaçırma ve başarısız Riposte cezaları.
- Düşman azaldığı için ganimet zarı ve öldürme başına XP de azaldı; altın korunuyor, bu ikisi korunmuyor.
- "Düello" (tek güçlü düşman) için ayrı bir karşılaşma türü yok.
- Darbe hissinde temastan hemen önceki kademeli yavaşlama yapılmadı (temas anı önceden bilinmiyor). İmza vurgusu hiç tetiklenmiyor (İmza yok).
- Duraklatmadan ana menüye çıkışta run raporu gösterilmiyor, yalnız saklanıyor. Run'ın son anında alınan ganimet özete girmeyebilir.
- İnfaz ve etkileşim eylem çözücüden geçmiyor (yalnız kilitle korunuyor).
- Berserker ve Colossus'un kendi animasyon setleri yok; Colossus kök ölçeğiyle küçültülüyor, 3D model ölçeği izlemeyebilir.
- Yoldaş, tuzak odası ve gizlilik sistemleri olmadığı için altı Yan perk ya geçici tekli alternatifle ya da pasif olarak girdi (liste aşağıda, F6 notlarında).
- Kapsam dışı (sonraki dalgalar): kalan 12 uzmanlaşma, T4, Yemin / Gizli Sinerji / Çapraz Nabız katalogları, İmza, yoldaş, Ayna boss kalıcı hafızası, diğer altı silah, 174 illüstrasyon ve 90 ön izleme, animasyon üretim hattı, Başkalaşım bedeni, kontrolcü desteği, kamera yenilemesi.

## 10. Kurulum ve test listesi

Önce `Belgeler/TempoBlade/save.json` dosyasını elle yedekle. Unity'yi aç, derlemenin temiz olduğuna bak.

**Kurulum menüleri** (hepsi onay ister, sahneyi kendiliğinden kaydetmez; hiçbiri zorunlu değil, oyun bunlarsız da çalışır):

1. `TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir`: eski perk kontrolcülerini ve eski ağaç panelini prefab ve sahnelerden kaldırır.
2. `TempoBlade/Kurulum/Combat Overhaul/Muhur Sunagini Hub Sahnesine Ekle` (Hub sahnesi açıkken; sonra sahneyi kaydet).
3. `TempoBlade/Kurulum/Combat Overhaul/Yeni Arketipleri Kur`: Berserker ve Colossus asset'leri.
4. `TempoBlade/Kurulum/Combat Overhaul/Oda Yogunluklarini Yaz`: azaltılmış dalgaları oda asset'lerine yazar (isteğe bağlı; çalışma anı katmanı zaten uyguluyor).

**Kayıt**

1. Oyunu başlat. `save.v1.bak.json` oluştu mu? Hub'da "Yetenek ağacı yeniden kuruldu" bildirimi geldi mi?
2. Kapatıp aç: bildirim tekrar gelmiyor mu, seviyeler yerinde mi?

**Dövüş çekirdeği (kılıç, tek Melee)**

3. Kılıç üç adımlı kombo yapıyor mu? Üçüncü adım daha ağır mı?
4. Vuruşun hemen başında Dash'e basınca saldırı iptal oluyor mu; biraz geç basınca olmuyor ve Dash toparlanmada mı çıkıyor? Yapışkan mı geliyor?
5. Hazır beklerken Parry ile vuruştan hemen sonra Parry arasında hız farkı hissediliyor mu? 1,2 sn bekleme çok mu uzun?
6. Dash sırasında Parry: ikisi birlikte çalışıyor mu, sonra ikisi de daha uzun mu bekliyor?
7. Tek düşmanın karşısında durup yalnız Parry yap: Tempo birkaç savuşturmadan sonra artmayı kesiyor mu? Sonra bir vuruş indir: Tempo toplu geliyor mu (Alacak)?
8. Parry'den sonra vur: daha güçlü mü (Karşılık Gücü)? Iskalarsan güç gidiyor mu?
9. Düşman vururken sen de vur (çarpışma): ortalama zamanlamayla "dengeli" mi bitiyor, iyi zamanlamayla kazanıyor musun? Kayıpta sendeleyip hasar alıyor musun? Adil mi?
10. Boşluğa vur: hiçbir duraklama ya da sarsıntı olmamalı.

**Düşmanlar**

11. Oda başında kaç düşman geliyor (2–4 beklenir)? Bir Melee'yi öldürmek kaç vuruş sürüyor (kılıçla T0'da yaklaşık 9)? Süngerimsi mi, hamle alışverişi mi?
12. Düşman uyarı başladıktan sonra yön değiştiriyor mu? (Kısa süre izleyip kilitlemeli.)
13. Üç dört düşman varken hepsi birden mi saldırıyor, sırayla bekleyip dayak mı yiyor? (İkisi de olmamalı: bir ikisi saldırırken diğerleri konum almalı.)
14. Duelist: gardına vurunca gard azalıyor, kırılınca açılıyor mu (sendelemeden)? Sürekli Parry yaparsan gecikmeli vuruşa geçiyor mu? Sen saldırırken karşılık veriyor mu?
15. Warden'ın cezalandırma vuruşunun uyarısı okunuyor mu (0,45 sn)?
16. Yüksek Tempo'da düşman uyarıları kısalıyor mu? (Kısalmamalı.)
17. Boss: gard duruşu, yer vuruşundan yalnız kaçılabilmesi, atılmayla çarpışılabilmesi. Art arda sersemletip kilitleyebiliyor musun? (Olmamalı.)
18. Oda sonunda altın eskisine yakın mı?

**His**

19. Hafif isabette yalnız iki karakter mi donuyor, ağır isabette dünya mı duruyor? Kusursuz Parry ve ezici çarpışma belirgin biçimde farklı mı?
20. Zoom bir düşmanı kadraj dışına itiyor mu? F9 ile iki kamera kipinde de bak.
21. Ayarlarda "Sinematik yoğunluk" ve "Ekran sarsıntısı" sıfırken efektler kalkıyor, oynanış aynı mı?

**Skill Tree**

22. Hub'da Tab: seçici ekran, altı mühür. Dash mührünü aç; düğümler okunuyor mu, yazılar taşıyor mu?
23. Bir dal seç: parça kayıp yerine oturuyor, diğer ikisi kopuk kalıyor mu? Bu, ekranın ana fikri; tutmadıysa söyle.
24. İnsan ve İblis mühürleri birbirinden ayırt ediliyor mu? Öbür formun mührü "mühürlü" görünüp incelenebiliyor mu?
25. Arama, filtre, plan kipi (P), karşılaştırma (C), respec (R) çalışıyor mu? Dövüş sahnesinde Tab salt okunur mu açılıyor?
26. Bir Temel perk al (ör. Hafif Adımlar): etkisi hissediliyor mu?
27. Bir uzmanlaşmanın Büyük perk'lerini sırayla al; ikinci bir dalın Büyük'ü reddediliyor mu?

**Rapor**

28. Öl ya da run'ı bitir: Savaşın Yankıları açılıyor mu, eski düğmeler çalışıyor mu? Sayılar makul mü, "Neyi geliştirebilirsin" işe yarar mı?
29. Hub'a dön: seviye atladıysan bildirim geldi mi, puan harcanabiliyor mu?
