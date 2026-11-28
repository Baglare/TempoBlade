# Omurga dalgası

Güncelleme: 2026-11-28. Durum: kodlandı; Roslyn ile `Assembly-CSharp` ve `Assembly-CSharp-Editor` 0 hata; **Unity'de açılmadı, oynanmadı**; `feature/omurga-dalgasi` dalında paket başına commit, push yok.

Kaynak: [game-design-bible-v1.0.md](game-design-bible-v1.0.md). Bu dalga Bible'ın tamamı değil, sonraki dalgaların üstüne oturacağı omurgadır. Önceki öneri [silah-esya-nabiz.md](silah-esya-nabiz.md), Bible'la çelişen yerlerde geçersizdir.

## 1. Kullanıcı kararları (2026-11-28)

- Kapsam: kayıt sürümleme, Ölçü v2, nadirlik / +15 / Uyandırma, eşya ve ganimet, stat satışsız dükkân ve gün döngüsü, Nabız Odası ve iki kalp. Yeni model ve animasyon yok.
- Sıra: hepsi yazılır, test en sonda.
- Silah içeriği: kılıç ve hançer beş katmanla; diğer altı tür veri iskeleti.
- Git: yeni dal, paket başına commit, push yok.
- Alt ajanlar serbest (Sonnet, Gemini Neon, Codex).

## 2. Paketler

| Paket | İçerik | Ana dosyalar |
|---|---|---|
| P0 | Kayıt sürümü ve göç, atomik yazma, bozuk dosyayı ayırma, ortak tipler, dövüş kancaları, tek run bitiş noktası, gün sayacı | `Managers/SaveManager.cs`, `Managers/Save/*`, `Progression/Inventory/*`, `ScriptableObjects_Data/Items/*`, `Managers/EconomyManager.cs` |
| P1 | Ölçü v2 ve Kalıp Defteri | `Combat/Olcu/*`, `UI/KalipDefteriPanel.cs`, `ScriptableObjects_Data/OlcuPatternLibrarySO.cs` |
| P2 | Nadirlik, +15, Uyandırma, Yemin seçimi | `Progression/WeaponUpgradeRules.cs`, `Progression/WeaponProgressionService.cs`, `UI/BlacksmithUI.cs` |
| P3 | Ganimet tabloları ve davranış izleri | `Progression/Loot/*` |
| P4 | Kılıç ve hançer kitleri | `Player/Kits/*` |
| P5 | Dükkân stoğu, eşya satma, Hub bildirimleri | `UI/ShopUI.cs`, `Progression/Shop/*`, `UI/HubNoticeUI.cs` |
| P6 | Nabız v2, İnsan Kalbi, Nabız Odası | `Progression/Nabiz/*`, `UI/NabizOdasiPanel.cs`, `UI/OlcuNabizHUD.cs` |
| P7 | Kurulum ve test menüleri | `Editor/OmurgaDalgasiSetup.cs` |

Asset'ler kurulmadan da her şey kod varsayılanlarıyla çalışır; kurulum menüsü aynı varsayılanları düzenlenebilir asset'lere döker.

## 3. Kurallar (oyuncunun göreceği hâliyle)

### 3.1. Kayıt
- Kayıt artık sürümlü. Eski kayıt ilk açılışta taşınır; öncesinde `Belgeler/TempoBlade/save.v0.bak.json` yedeği alınır. Yedek alınamazsa taşınmış kayıt diske yazılmaz.
- Taşıma: silah seviyesi korunur, nadirlik seviye bandından çıkar (0–2 Normal, 3–5 Nadir, 6–8 Destansı, 9–11 Efsanevi). Satın alınmış statların altını geri verilir, statlar sıfırlanır. Eski +10 uzmanlaşma "eski Yemin" olarak etkisini sürdürür. Altı mevcut jeton açık yazılır. Seviyesi 3 ve üstü silahı olana Örs Parçası, form seçmiş olana Büyük Şeytan'ın Boynuzu verilir.
- Bozuk kayıt silinmez, `save.corrupt-<zaman>.json` olarak yanına alınır.

### 3.2. Ölçü
- Notalar: V vuruş, A atılma, S savuşturma, Ç çarpışma, – Es.
- Es, savuruş bittikten ve silah yeniden hazır olduktan sonra açılan kısa pencerede vurunca yazılır. Pencere açılınca tek bir ses ve nota şeridinde ışıltı gelir. Ardışık iki Es yoktur.
- Zamanlama silah türüne göredir (hançer kısa, büyük kılıç uzun).
- Kalıplar nadirlik katmanıyla açılır. Ortak: Sokul `A V`, Karşılık `S V`, Çelik Cevap `Ç V`. Kılıç: Duraksama `V V – V` (Nadir), Söz Hakkı `S V V` (Destansı). Hançer: Sabırlı İğne `V – V`, Zırh Söken `V V A V` (Nadir), Mekik Dokuma `A V A V` (Destansı). Ağır silahlar: Ağır Nefes `V – V`.
- Kalıp Defteri: **K** tuşu.

### 3.3. Silah
- Nadirlik tavanları: Normal +2, Nadir +5, Destansı +8, Efsanevi +11, Mitik +15. Tavana gelince **Uyandırma** nadirliği yükseltir; Örs Parçası gerekir ve harcanmaz.
- Başarısızlık: +1…+8 hedefinde yalnız malzeme; +9…+15 hedefinde malzeme ve bir seviye (nadirlik tabanının altına inmez); Uyandırmada yalnız malzeme. Silah yok olmaz, nadirlik düşmez.
- Tavlama Taşı başına +%10; yeterli taşla %100.
- Efsanevi'de Yemin seçilir, 400 altına değiştirilir.

### 3.4. Kılıç "Yetim Çelik" (asistan tasarımı)
- Akort (Nadir): son iki isabetin aralığını tutturan vuruş "akortlu" olur: ek denge hasarı ve tempo.
- Ses (Destansı): T2'de akortlu vuruş yay dalgası atar; T3'te tolerans iki katı ve tempo düşüşü 1 sn durur.
- Yemin: *Söz Kesmem* (parry zinciri bozmaz, sonraki vuruş akortlu) ya da *Nakarat* (her 4'lü zincirde son Vurgu notasız tekrar).
- Aktif **Kanon** (Q): sonraki 3 saldırını kaydeder, hayalet 1,5 sn sonra %60 hasarla tekrar oynar.
- Mitik *Bitmeyen Ölçü*: 6'lı zincir sürerken Vurgu nota hafızasını sıfırlamaz.

### 3.5. Hançer "İğne" (asistan tasarımı)
- Akort *Dikiş* (Nadir): 1,5 sn içinde iki farklı düşmana isabet onları iple bağlar (en çok 3 düğüm, 4 sn); can hasarının %25'i diğerlerine yansır. Tek düşmanı karşı taraftan vurmak onu zemine diker.
- Ses (Destansı): T2'de yansıma %40; T3'te ipin üstünden Dash düğümleri çeker ve sendeletir (boss hariç).
- Yemin: *Makas* (ipten geçiş Dash'i yeniler) ya da *Teyel* (dikili düşmana Vurgu ipe yayılır).
- Aktif **Sök** (Q): ipleri koparır, biriken yansımanın yarısı patlar, düğüm başına +4 tempo.
- Mitik *Mekik*: 3 düğüm dikiliyken ipten geçen Dash herkese vurur ve V notası yazar.

### 3.6. Ganimet
- Her düşmanın tablosu var. Toplam düşme olasılığı sabit; silah türü ve dövüş izleri yalnız hangi eşyanın düşeceğini kaydırır. Açılır yazı işleyen izi söyler ("Hançer izi ×4").
- Oyuncunun hiç dokunmadığı düşman ganimet vermez. Eşya run envanterine gider, run sonunda tamamı kalıcı envantere geçer.
- Anahtarlar: Örs Parçası ilk elitten, Büyük Şeytan'ın Boynuzu Büyük Şeytan / Yankı'dan, Ebeveynin Mührü ebeveyn bosslarından.

### 3.7. Dükkân ve gün
- Kalıcı stat satışı yok. Silah satışı ve Çatlak Ayna duruyor.
- Stok üç katman: Temel (sınırsız), Günlük (kayıt tohumu + güne göre, sınırlı adet), Özel (belirli günlerde; büyük kılıç Gün 4, 8, 12…).
- Her run sonunda gün ilerler. Tüccar yalnız en az bir oda temizlenmiş run'dan sonra stok yeniler. Menüye çıkarak bırakılan run ganimeti yatırır, günü ilerletmez.

### 3.8. Nabız ve iki kalp
- Jeton değerleri veride; Çakışma jetona özgü. Güçlü jetonlar ateşledikten sonra bir tur dinlenir.
- İblis Kalbi isabetle atar. İnsan Kalbi başarılı parry, çarpışma, gerçek tehlikeden Dash ve Kanlı Kabul ile atar; 10 savunma başarısından sonra dövüşün ortasında uyanır.
- Form seçilince öbür kalp mühürlenir (verisi durur); Ebeveynin Mührü yeniden açar. Form seçildikten sonra yalnız baskın kalp Çakışma üretir.
- İnsan jetonları: Nefes, Duruş, Okuma, Soğukkanlılık. Yeni jetonlar Nabız Odası'nda Plak harcayarak açılır.
- Nabız Odası Hub'daki sunakta; Büyük Şeytan'ın Boynuzu gerekir. Halka 3–5 yuva, aynı jeton en çok bir kez.

## 4. Sınırlar ve riskler

- Hiçbir şey oyunda görülmedi. Önceki dalganın Ölçü/Nabız prototipi de oynanmamıştı; bu dalga onun üstüne kuruldu.
- Kılıç ve hançer kitleri ile İnsan Kalbi özgün tasarımlar; tutmayabilir. Katmanlar nadirlikle açıldığı için tek tek kapatılabilir.
- Stat satışı ve +3/+6 takviye bonusları kalktı; düşman sayıları yeniden ayarlanmadı. Oyun bir süre daha zor gelebilir.
- Aktif yetenek ve Kalıp Defteri tuşları yalnız klavyede.
- Okuma jetonunun Çakışması "kusursuz parry" yerine pencereyi iki katına çıkarıyor (ParrySystem'de zorlama yolu yok).
- Silah tezgâhı özel stok kuralını atlar: büyük kılıç hem tezgâhta hem "dört günde bir" özel stokta olduğu için ilk gün de tezgâhtan alınabilir. Tezgâhtan çıkarılması bir sahne/veri kararıdır.
- Kurulum menüsü elit olabilen normal düşmanlara tablo atamaz (atanırsa elit tablosu ve Örs Parçası garantisi kaybolurdu); onlar kod varsayılanını kullanır.
- Kapsam dışı: diğer altı silahın içeriği, tüketilebilirler, Hub'ın kalan yapıları, NPC ve diyalog, run dallanması, Skill Tree yenilemesi, İmza, Ayna Boss hafızası.

## 5. Test listesi

Önce Unity'yi aç ve derlemenin temiz olduğuna bak. Kayıt klasörü: `Belgeler/TempoBlade/`.

**Kurulum**
1. `TempoBlade/Kurulum/Omurga Dalgasi/1 - Icerik Varliklarini Kur` çalıştır. Özet penceresinde hata yok mu? İkinci kez çalıştırınca yeni asset üretmiyor mu?
2. Hub sahnesini aç, `2 - Nabiz Odasini Hub Sahnesine Ekle` çalıştır, sahneyi kaydet.

**Kayıt**
3. Oyunu başlat. `save.v0.bak.json` oluştu mu? Hub'da "Tüccar eski yükseltmelerini geri aldı" bildirimi geldi mi, altın arttı mı?
4. Silah seviyelerin yerinde mi? Demircide nadirlik doğru bantta mı?
5. Oyunu kapatıp aç: ikinci açılışta bildirim tekrar gelmiyor mu?

**Ölçü**
6. Kılıçla Dash + vuruş: "Sokul" çıkıyor mu? Parry + vuruş: "Karşılık"?
7. Bir vuruştan sonra bekle: Es sesi ve ışıltısı geliyor mu? O anda vurunca nota şeridinde "–" görünüyor mu?
8. Büyük kılıçla art arda iki vuruş arasına istemsiz Es giriyor mu? (Girmemeli.)
9. **K**: Kalıp Defteri açılıyor mu, kilitli kalıplar gri mi? Hub'da Esc ile kapatınca duraklatma menüsü açılmıyor mu?

**Silah**
10. Play sırasında `3 - Test: Anahtar ve Malzeme Ver`. Demircide +2'ye çık, "Uyandır" çıkıyor mu? Taş ekleyince yüzde artıyor mu?
11. `4 - Test: Silah Nadirligini Yukselt` ile Nadir yap. Kılıçta eşit aralıklı vuruşlarda "AKORT ×N" çıkıyor mu? Hissediliyor mu, zorlama mı?
12. Hançerde iki düşmana art arda vur: ip görünüyor mu, hasar yansıyor mu? Tek düşmanı iki yandan vur: zemine dikiliyor mu?
13. Efsanevi yap: Yemin seçimi demircide çıkıyor mu? **Q** ile Kanon / Sök çalışıyor mu?
14. Yansıyan hasar Duelist'in blok sayacını, Dasher'ın kaçışını, Warden'ın cezasını tetikliyor mu? (Tetiklememeli.)

**Ganimet ve gün**
15. Düşman öldür: ara sıra "+1 …" yazısı ve iz satırı geliyor mu? Kamikaze kendini patlatınca ganimet düşmüyor mu?
16. Elit öldür: Örs Parçası geldi mi? Büyük Şeytan'dan Boynuz?
17. Öl: Hub'da gün bir arttı mı, eşyalar karakter panelinde (I) görünüyor mu?
18. Hiç oda temizlemeden öl: "Tüccar yeni mal getirmedi" yazıyor mu?
19. Duraklatmadan ana menüye çık: ganimet duruyor, gün aynı mı?
20. Dükkânda stat kartları yok mu? Günlük stoktan al, kapat aç: kalan adet doğru mu? Bir malzeme sat.

**Nabız**
21. On savunma başarısından sonra "İnsan Kalbi uyandı" ve ikinci halka geliyor mu? İki halka okunuyor mu, yük mü?
22. Hub'da sunağa git: Boynuz yokken mühür yazısı, varken Nabız Odası açılıyor mu? Halkayı düzenle, kaydet, run'da yeni dizilim mi?
23. Plak kullan: jeton açılıyor mu?
24. Form seçiliyken öbür kalp kilitli görünüyor mu?

**Genel**
25. HUD düşman uyarılarını örtüyor mu? Derinlik kamerası açık ve kapalıyken (F9) ip, hayalet ve ganimet yazıları doğru yerde mi?
