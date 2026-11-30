# Astral Fracture Art Bible ve Asset Studio — durum raporu

Tarih: 2026-11-30. Dal: `feature/combat-v3`. Commit ve push yapılmadı.

## Özet

Art Bible taslağı, 34 referans görsel ve çalışan bir üretim hattı var. Hat, bir tarif dosyasından silah modeli ve saldırı animasyonu üretiyor, bunları denetliyor ve Unity'de prefab, malzeme ve animasyon kaydına çeviriyor. Prototipin tamamı gerçek Unity'de (projenin izole bir kopyasında) içe aktarıldı ve Play Mode'da oynatıldı. Senin açık editöründe hiçbir şey çalıştırılmadı ve oyundaki mevcut silahların görünüşü değişmedi.

Hattın yapamadığı şey: karakter ve çevre modeli üretimi. Bunlar tasarlandı ama kurulmadı.

## Ne nerede

| Ne | Yer |
|---|---|
| Art Bible (v0.2) | `Docs/ArtBible/AstralFracture/ART_BIBLE.md` |
| Referans görseller, katalog, inceleme, defter | `Docs/ArtBible/AstralFracture/referanslar/` |
| Araştırma (7 rapor) | `Docs/AssetStudio/research/` |
| Veri sözleşmeleri | `Docs/AssetStudio/SOZLESMELER.md` |
| Üretim araçları | `Tools/AssetStudio/` (`README.md`, `AJAN_REHBERI.md`) |
| Unity doğrulama raporu | `Docs/AssetStudio/raporlar/unity-dogrulama.md` |
| Blender ve Unity önizlemeleri | `Docs/AssetStudio/onizleme/` |

## Prototip: istenen yedi madde

| İstenen | Durum | Kanıt |
|---|---|---|
| Aynı türden, görsel ve animasyon kimliği farklı iki kılıç | yapıldı | Fay Hattı (mor, eğik fay, kırık hale) ve Kırık Akor (camgöbeği, basamaklı pala, yıldız balçak). Silüet örtüşmesi 0,53 (eşik 0,72 altı = ayırt edilir). Aynı hamleyi farklı oynuyorlar: biri kısa kurulum ve ani duruş, öbürü başın arkasından dolanan geniş yay |
| Büyük Kılıç ve Çift Hançer ile farklı tutuş | yapıldı | Dikilitaş iki elle: sol el ikinci tutuş noktasında, darbe karesinde sapma 0,01 mm. İkiz Kıymık iki ele ayrı prefab |
| Gömülü silahın ayrılması | yapıldı | Kılıç zaten ayrı bir nesneymiş. Çalışma anında el kemiğine soket kuruluyor, eski kılıcın yalnız görüntüsü kapatılıyor. `Player.prefab` ve model dosyası değişmedi |
| Ortak ve bireysel animasyon katmanları | yapıldı | Ortak: mevcut 11 Mixamo klibi. Tür: `Hero_Sword_LTR` (iki kılıç paylaşır). Bireysel: dört klip. Play Mode'da doğru katmanın seçildiği görüldü |
| Bir saldırı animasyonu, mekanik zamanlamayla Unity'de | yapıldı | Klibin darbe karesi oyunun bildirdiği darbe anına 0 ms farkla hizalanıyor (Dikilitaş 38,8 ms erken; nedeni aşağıda) |
| Hattın müdahalesiz çalışması | yapıldı | `studio.py job new → add → run → report` bir silahı yaklaşık 10 saniyede üretip denetliyor; Unity adımları `studio.py unity import / validate / pull` |
| Önizlemeler | yapıldı | Blender tabakaları ve gerçek Unity render'ları |

Play Mode koşusu (izole kopya, oyun MainMenu → Hub → Gameplay akışından geçti): 21 saldırı, 20 isabet, hata 0, istisna 0. `_Fracture` Tempo kademesini izliyor: T0 0 / T1 0,10 / T2 0,28 / T3 0,55.

## Asset Studio: yedi parçanın durumu

| Parça | Durum |
|---|---|
| Weapon Factory | **çalışıyor.** Tarif → FBX + manifest + önizleme. Kırılma, öz, damar, dört balçak tipi, dört topuz, serbest kristaller. Görselden model üretimi **yok** (aşağıda) |
| Animation Factory | **çalışıyor, sınırlı.** "Önce bıçak": tarif bıçağın yolunu verir, gövde çözülür. Beş klip üretildi. IK, iki elli ve çift tutuş var. Bağlamsal varyasyon ve dinamik koreografi yok |
| Unity Bridge | **çalışıyor.** İçe aktarma ayarı, malzeme, prefab, soket ölçümü, animasyon seti kaydı, prototip `WeaponSO`, denetim raporu |
| Quality Inspector | **çalışıyor.** Silahta bütçe, çerçeve, ağ sağlığı, silüet ayırt edilebilirliği, oyun kamerası piksel boyu. Hamlede darbe açısı, süpürme, ayak kayması, tutuş hatası, gövde kesme, bilek açısı. Unity'de çok açılı render ve Play Mode ölçümü |
| Production Orchestrator | **çalışıyor.** Araç keşfi, tarif doğrulama, iş takibi, deneme sınırı (3), bütçe özeti, ajan rehberi |
| Character Factory | **kurulmadı.** Yapılan: iskelet ve kılıç incelemesi, soket sistemi, karakterin silahtan bağımsız hâle gelmesi, referans sayfaları |
| Environment & VFX Factory | **kurulmadı.** Yapılan: Tempo'ya bağlı silah shader'ı (kırılma ve olay anı glitch) ve çevre referansları |

## Tutmayanlar ve sınırlar

1. **Oyun kamerasında silah zayıf okunuyor.** Kılıç yaklaşık 90 piksel uzun ama 4–8 piksel geniş; koyu kabuk koyu zeminde kayboluyor. İki kılıç bu ölçekte renk ve duruşla ayrılıyor, biçimle değil. Savuruşu taşıyacak iz/VFX katmanı yok. En büyük görsel eksik bu.
2. **Animasyonlar okunaklı ama iyi değil.** Gövde biraz dik ve mekanik. Ön kol burulması anatomik sınırın üstünde (134–153°), kurulumda tek karelik dirsek geçişleri var. Yalnız durağan karelere bakıldı; hareket hâlinde hiç izlenmedi.
3. **Klipler tasarlanandan hızlı oynuyor** (1,3–1,67 kat). Oyunun izin verdiği bandın içinde, benim hedeflediğim bandın dışında.
4. **Dikilitaş'ın bireysel klibi oyunda kendiliğinden seçilmiyor.** Prototip silah verisi şablondan yavaş saldırı hızı alıyor, kombo ikinci adıma geçmiyor. Darbe hizasındaki 38,8 ms sapma, mevcut sürücünün 0,40 saniyelik üst sınırından geliyor.
5. **İki elli silah saldırı dışında tek elle tutuluyor.** Bekleme ve koşu klipleri Mixamo'nun tek el klipleri.
6. **Görsel erişim mekanik erişimden kısa** (kılıçta 1,3 m, oyunun vuruş yayı 1,95). Mevcut tasarımdan geliyor, zorlanmadı.
7. **Görselden 3D model ve metinden hareket üretimi yok.** 8 GB ekran kartı belleği gerekli modelleri kaldırmıyor; açık hareket modellerinin çoğu ticari kullanıma kapalı veriyle eğitilmiş; hiçbiri silah tutuşunu bilmiyor. Hat bu yüzden parametrik kuruldu: AI ajanı tarifi yazıp sonucu denetliyor, üretim deterministik.
8. **Silahlar konsept kalitesinde değil.** Üretilen referans sayfalarıyla aynı dilde ama daha yalın. Oyun kamerası ölçeğinde bu yeterli; yakın çekim ve arayüz için değil.
9. **Post-processing varsayılan görüntü kipinde çizilmiyor** (kod düzeyinde bulundu, vitrin render'ında da Bloom etkisiz çıktı). Işıyan özün parlaması buna bağlı. Proje ayarı olduğu için dokunulmadı.
10. Silaha neon kabuk kurulmuyor; `BladeSweep` iz noktaları eski kılıçta kalıyor (hasar prosedürel yaydan geldiği için oynanış etkilenmiyor).

## Doğrulanmayanlar

- Senin açık editörünün geri taşınan dosyaları nasıl içe aktardığı. İzole kopyada geçen her şey aynı GUID'lerle taşındı.
- Kliplerin hareket hâlindeki görünüşü ve bekleme pozundan klibe geçiş.
- Düşmanlı gerçek dövüşte (Parry, Clash, sektirme) silahın davranışı.
- Build'de shader'ın varlığı (build alınmadı).
- 34 referans görselin 18'ine bakılmadı (`referanslar/INCELEME.md`).
- Son malzeme ayarından (öz parlaklığı, kenar ışığı, uzun damar) sonra Play Mode yeniden koşulmadı; içe aktarma, vitrin ve denetim koşuldu.

## Bütçe

| | USD |
|---|---|
| Hesap bakiyesi (senin beyanın) | 8,26 |
| Kesin tavan | 7,50 |
| Plan tavanı | 2,80 |
| **Gerçek harcama** | **1,6484** |

34 görsel, 34 başarılı, başarısız çağrı ve yeniden üretim yok. Fiyatlar resmî sayfadan doğrulandı; bakiye API'den doğrulanamadı (yönetici anahtarı gerekiyor). Başka ücretli servis kullanılmadı.

## Senin oyununda görmek için

Prototip görselleri varsayılan olarak kapalı; mevcut silahların eski kılıcı göstermeye devam ediyor.

1. Unity'de `TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula` menüsünü çalıştır (onay ister, geri alınır).
2. Play'e gir. Kılıç Fay Hattı, büyük kılıç Dikilitaş, hançer İkiz Kıymık olarak görünür.
3. Kapatmak için aynı menünün `... Kaldir` seçeneği.

Kırık Akor bir tür varsayılanı değil; görmek için `Weapon_Gen_sword_kirik_akor` silahını oyuncuya takmak gerekir (kod okumasına dayanıyor, denenmedi).

## Kod değişiklikleri (izlenen dosyalar)

| Dosya | Değişiklik |
|---|---|
| `HeroAnimatorDriver.cs` | soket kurulumu; klip seçiminde silahın animasyon anahtarı; eski kılıç görünürken Asset Studio kliplerini oynatmama |
| `HeroAnimationImporter.cs` | yanında `.move.json` olan klibe `Hero.fbx` avatarını kopyalama; Mixamo yolu aynı |
| `ModelHitFlash.cs`, `TempoEmissionDriver.cs` | sonradan takılan silahı tanımak için birer küçük ek |
| `TempoBuild.cs` | yeni shader'ın build listesine kaydı |
| `CombatAnimationLibrary.asset` | üç silah türü setinin bağlanması |
| `CLAUDE.md` | sanat yönü bölümüne Art Bible işaretçisi |

Derleme 0 hata; oynanış denemeleri 5126/5126 ve 474/474.

## Çalışırken olanlar

- **Unity editörüne zarar:** ilk koşu yarıda kesilmişti. O koşu, kopyaladığı bir süreç kimliği dosyası yüzünden açık editörünün IL Post Processing sürecini öldürdü. Unity bunu sonraki derlemede yeniden başlatır; o an bir derleme sürüyorduysa başarısız olmuş olabilir. Araç artık bu dosyaları kopyalamıyor.
- **Yanlış klasör:** silah önizlemeleri bir yol hatası yüzünden önce `C:\Docs\` altına yazıldı. Hata düzeltildi ve dosyalar projeye kopyalandı. `C:\Docs` klasörü duruyor; silme işlemi güvenlik denetimine takıldı, sen silebilirsin.
- **Çalışma alanı:** `D:\TempoBladeStudio\` (silah .blend dosyaları, işler, izole Unity kopyası).
- **Sözleşme hatası (benim):** el soketini önce eski kılıcın yerleşiminden türetmiştim; kılıç kolun uzantısı gibi duruyordu. Anatomik çekiç tutuşuna çevrildi ve beş klip yeniden üretildi.

## Senden beklenen kararlar

Art Bible'ın 17. bölümünde 14 madde var. En çok iş açanlar:

1. **İki doktrin** (Bütünlük Ekseni, Kabuk ve Öz): bütün rehber bunlara dayanıyor.
2. **Kızılın yalnız kritik tehdide ayrılması:** kodda dört yerle çelişiyor.
3. **Nadirliğin renk yerine kırılma düzeyiyle anlatılması.**
4. **Post-processing düzeltmesi:** görünümü topluca değiştirir.
5. **Kahramanın modeli:** üretilen karakter sayfaları mevcut modelden farklı bir tasarım gösteriyor.
6. **Prototip kabulü:** silah ve animasyon kalitesi seri üretim için yeterli mi, yoksa önce iz/VFX katmanı ve animasyon cilası mı?
