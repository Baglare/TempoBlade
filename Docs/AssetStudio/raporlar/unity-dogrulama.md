# Asset Studio — Unity doğrulaması

Tarih: 30 Kasım 2026, 15:44–15:58. Unity 6000.6.5f1, URP, Direct3D12. Bütün Unity koşuları izole kopyada (`D:/TempoBladeStudio/unity/TempoBlade`) `Tools/AssetStudio/unity/isolated.py` üstünden yapıldı; gerçek projeye karşı Unity çalıştırılmadı.

Kapsam: dört silah (Fay Hattı, Kırık Akor, Dikilitaş, İkiz Kıymık) ve beş klip, yeni anatomik çekiç tutuşuyla (0,72 / 0,024 m / 25°).

Bu belgede "DOĞRULANDI" bir koşunun çıktısına ya da açılıp bakılan bir görüntüye dayanır. "DOĞRULANMADI" denenmemiş ya da yalnız kod okumasıyla bilinen şeydir.

## 1. Sonuç

- İçe aktarma, denetim, vitrin render'ı ve Play Mode koşusu hatasız geçti: derleme hatası 0, shader hatası 0, istisna 0.
- Silahlar elde doğru duruyor: kabza avucun içinde, parmaklar kabzayı sarıyor, bıçak işaret parmağı tarafından çıkıyor. Blender önizlemesindeki tutuşla aynı.
- Unity'deki bıçak yolu Blender'da ölçülen yolla milimetre düzeyinde örtüşüyor (kılıçlarda uç sapması en çok 9 mm, büyük kılıçta 3,0 cm).
- Katalogdaki `applyTypeDefaults` anahtarı kapalı geri taşındı. Mevcut silahların (`Weapon_Starter`, `Weapon_Dagger`, `Weapon_Test`) hem görünüşü hem saldırı animasyonu bugünkü hâlinde; yeni görsel ve klipler yalnız `Weapon_Gen_*` silahlarında.
- Kalan kusurlar bölüm 7'de. En önemlileri: silahlar oyun kamerası ölçeğinde zor okunuyor, beş klibin hiçbiri 0,85–1,25 hız hedefinde değil, Dikilitaş'ın bireysel klibi gerçek `Weapon_Gen_greatsword_dikilitas` ile oyunda hiç seçilmedi.

## 2. Koşular

| Adım | Çıkış | Süre | Günlük (kopyada `Logs/`) |
|---|---|---|---|
| `sync` (61 dosya, çakışma yok) | 0 | — | — |
| `AssetStudioBridge.ImportAllBatch` | 0 | 78 sn | `studio-20261130-154431.log` |
| `AssetStudioBridge.ValidateAllBatch` | 0 | 16 sn | `studio-20261130-154602.log` |
| `AssetStudioShowcase.RenderAllBatch` (3 kez; son koşu) | 0 | 23 sn | `studio-20261130-155551.log` |
| `AssetStudioPlaytest.StartBatch` (2 kez; son koşu) | 0 | 46 sn | `studio-20261130-155033.log` |
| anahtar yazma yolu denemesi (yalnız kopyada geçici betik) | 0 | 22 sn | `studio-20261130-155826.log` |
| `pull` (66 + 7 dosya, çakışma yok) | 0 | — | — |

İçe aktarma tek turda geçti; derleme ya da shader düzeltmesi gerekmedi. `ImportAllBatch` sonuç satırı:

```
TB_RESULT {"ok":true,"valid":true,"weapons":4,"prefabs":5,"materials":24,"clips":5,"weaponSOs":4,"socketsMeasured":true,"errors":[],"warnings":[]}
```

Her koşunun günlüğünde "lingering IL" ve "Killing" arandı: yok. (Tek eşleşme 04:32'deki eski, belgelenmiş olay.) İlk Play koşusu `ok=false` döndü; neden test düzeneğiydi (bölüm 6), oyun ya da köprü değil.

## 3. İçe aktarma denetimi (`unity-import.json`, 11 öğe, hepsi geçti)

DOĞRULANDI:

- **Beş prefab** (`WPN_<id>_<rol>`): kök Grip noktasında (sapma 0 m), bıçak ucu +z üstünde, kenar +x tarafında, ölçek manifestle aynı (Grip–uç: 0,463 / 0,4031 / 1,505 / 1,01 / 0,9307 m), `WeaponVisual` bağlı.
- **Üçgen bütçesi:** 636 / 672 / 1208 / 1166 / 992 (sınır 1500). Köşe rengi, UV1 ve UV2 var; `AF_Core` ışıma maskesi 1.
- **Malzemeler:** hepsi `TempoBlade/AstralWeapon`. Shader bulundu, `isSupported` doğru, `ShaderHasError` yanlış, ileti yok; hiçbir karede pembe piksel yok.
- **Beş klip:** Humanoid, avatar `Hero.fbx`'ten kopyalandı (`CopyFromOther`, `HeroAvatar` geçerli), `humanMotion` doğru, yatay kök konumu poza işlenmiş. Uzunluklar manifestle aynı: 0,6 / 1,4667 / 0,8 / 0,8 / 1,0333 sn.
- **Set kayıtları:**

| Klip | Set | Hareket | attackId | Adım | Darbe |
|---|---|---|---|---|---|
| `Hero_Sword_RTL_fayhatti` | HeroSet_Sword | SlashRightToLeft | fayhatti | 0 | 0,2917 |
| `Hero_Sword_RTL_kirikakor` | HeroSet_Sword | SlashRightToLeft | kirikakor | 0 | 0,2903 |
| `Hero_Sword_LTR` | HeroSet_Sword | SlashLeftToRight | (boş) | 1 | 0,2917 |
| `Hero_Greatsword_Overhead_dikilitas` | HeroSet_Greatsword | Overhead | dikilitas | 1 | 0,3636 |
| `Hero_DualBlades_RTL_ikizkiymik` | HeroSet_DualBlades | SlashRightToLeft | ikizkiymik | 0 | 0,2778 |

- **Katalog:** dört giriş, soketler ölçülmüş, `applyTypeDefaults` KAPALI, dört `Weapon_Gen_*` anahtardan bağımsız olarak adla eşleşiyor, beş klip `studioClips` listesinde.
- **Soket ölçümü** (`MeasureSockets`, Unity'deki sayısal çıktı): "anatomik cekic tutusu: oran 0,72, avuc 24 mm, capraz 25 derece; |Hand-Middle1| 0,1164 m; kemikler Humanoid ile bulundu". Sağ soket el kemiği yerelinde konum (0,0101, 0,0850, 0,0165) m. Bıçak ile ön kol arası 69,45° (sözleşmedeki 69,5° ile aynı), bıçak ile parmak ekseni arası 65,00° (= 90° − 25°).

## 4. Yapılan değişiklikler

### 4.1 İstenen: tek anahtar `applyTypeDefaults`

`WeaponVisualCatalogSO.applyTypeDefaults` eklendi, varsayılan kapalı. Kapalıyken `typeDefault` bayrakları yok sayılır. Köprü anahtara dokunmaz. Menüler: `TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula` ve `... Kaldir` (onaylı, Undo'lu, yalnız katalogu yazar, Play'deyken takılı görseli yeniler).

DOĞRULANDI (kopyada geçici bir betikle, sonra silindi): anahtar açılınca dosyada `applyTypeDefaults: 1` oluyor ve `Weapon_Starter` / `Weapon_Dagger` / `Weapon_Test` sırasıyla `sword_fay_hatti` / `dualblades_ikiz_kiymik` / `greatsword_dikilitas` buluyor; `Undo.PerformUndo` kapatıyor; kapatınca dosya bayt bayt eski hâline dönüyor.

DOĞRULANMADI: menülerin onay pencereleri (batch'te tıklanamaz). Yalnız derlendiler.

### 4.2 İstenmeyen ama gerekli bulduğum: Asset Studio klipleri yalnız Asset Studio görseliyle oynar

Anahtar yalnız görseli kapatıyordu. Tür katmanındaki `Hero_Sword_LTR` klibinin `attackId`'si boş olduğu için, anahtar kapalıyken bile `Weapon_Starter`'ın ikinci kombo adımında Mixamo `Hero_Slash2`'nin yerine geçiyordu. O klip soket tutuşuna göre çözülü; eski `Hero_Sword` ele başka hizada bağlı olduğundan bıçak yaklaşık 65° yanlış yöne bakardı. Yani mevcut silahın oyundaki görünüşü kullanıcı onayı olmadan değişecekti.

Çözüm: köprü `.move.json`'u olan klipleri katalogdaki `studioClips` listesine yazıyor; eski kılıç görünürken `HeroAnimatorDriver` böyle bir klibi oynatmıyor ve varsayılan sete dönüyor (`HeroWeaponSocket.BlocksClip`). `HeroAnimatorDriver.cs`'e eklenen: 8 satır.

DOĞRULANDI (Play Mode): `Weapon_Starter`, anahtar kapalı → eski kılıç görünür, klipler `Hero_Slash1` / `Hero_Slash2` / `Hero_Slash3`, Asset Studio klibi 0. Aynı silah, anahtar yalnız bellekte açık → Fay Hattı görseli, klipler `Hero_Sword_RTL_fayhatti` / `Hero_Sword_LTR` / `Hero_Slash3`.

Bu bir tasarım kararıdır ve geri alınabilir: istenmezse `HeroAnimatorDriver.HandleAttack`'teki `BlocksClip` bloğu kaldırılır.

### 4.3 Vitrin ve Play Mode sürücüsü

- Vitrindeki eski "avuç denemesi" (`PalmShiftTrial = 0.065`, eski soket kuralına göreydi) kaldırıldı; eski `*_el_avuc_deneme.png` dosyaları silindi.
- Vitrin ölçümü tarifin karakter uzayı kökenini (kalçanın yer izdüşümü) kullanıyor. Önceki ölçüm model kökünü kullandığı için her karede sabit 1,41 cm ileri sapma gösteriyordu (`restHips` = (0,0008, 1,0575, 0,0141)); bu bir ölçüm hatasıydı, poz hatası değil.
- Vitrine post-processing denetimi eklendi (aynı kare post açık ve kapalı çekilip karşılaştırılır).
- Play Mode sürücüsü: beklenen görsel denetimi, eski kılıç turu, anahtarın bellekte açıldığı tur, hız bandı bayrakları, `BladeSweep` gözlemi, Tempo kademesi taraması.

### 4.4 Belgeler

`UNITY_KOPRUSU.md` (anahtar, klip kapısı, yeni sınırlar) ve `IZOLE_UNITY.md` (bu koşunun kaydı ve öğrenilenler) güncellendi.

## 5. Vitrin render'ı (`unity-vitrin.json`, 28 PNG, sorun listesi boş)

Görüntülerin hepsi `Docs/AssetStudio/onizleme/unity/` altında. Aşağıdakiler açılıp bakıldı.

### 5.1 Tutuş

DOĞRULANDI (`sword_fay_hatti_el.png`, `greatsword_dikilitas_el.png`, `dualblades_ikiz_kiymik_el.png`; Blender karşılığı `onizleme/hamleler/tutus/tutus_sword_fay_hatti_R.png`):

- Kılıç: kabza avucun içinde, dört parmak çevresinde kapalı, başparmak karşıdan kapanıyor, el kabzanın gard tarafında. Blender önizlemesiyle aynı yerleşim.
- Büyük kılıç: iki el de kabzada, sağ el gardın hemen altında, sol el daha aşağıda. Sol elin `GripOff` noktasına uzaklığı darbe karesinde 0,01 mm, klip boyunca en çok 1,0 cm.
- Çift bıçak: iki elde de bıçak var, sol el sol sokette (sol bıçak ucu sapması en çok 4,7 mm). Bu, sol soketin Unity'deki ayna dönüşümünün doğru olduğunu gösterir.

Kusur: başlangıç karesinde parmaklar Blender'dakinden biraz daha açık (Humanoid parmak kasları Blender'daki eklem açılarını birebir taşımıyor). Darbe karesinde kapalı.

### 5.2 Bıçak yolu: Unity ile Blender

Klip oyundaki gibi (Playables, ayak IK kapalı) her karede örneklenip bıçak ucu ve tabanı manifestteki `bladeTrack` ile karşılaştırıldı.

| Klip / silah | Uç sapması en çok | Ortalama | Taban en çok | Yere kilitli ayak |
|---|---|---|---|---|
| Fay Hattı RTL | 6,4 mm | 2,4 mm | 4,7 mm | 4,6 mm |
| Kırık Akor RTL | 9,2 mm | 2,8 mm | 4,5 mm | 4,9 mm |
| Kılıç LTR / Fay Hattı | 8,5 mm | 2,4 mm | 5,4 mm | 4,8 mm |
| Kılıç LTR / Kırık Akor | — (yalnız taban) | — | 7,5 mm | 4,8 mm |
| Dikilitaş | 3,0 cm | 8,0 mm | 9,0 mm | 4,6 mm |
| İkiz Kıymık (sağ / sol) | 5,6 mm / 4,7 mm | 2,3 mm | 4,7 mm | 5,3 mm |

Dikilitaş'taki 3,0 cm, 1,5 m'lik bıçağın ucunda yaklaşık 1° açısal sapmadır (kare 34, toparlanma). Sağ-sol aynalı eşleşme denemesi 0,6–3,0 m sapma veriyor; yani eksen ya da el karışıklığı yok.

Poz karşılaştırması (bakıldı: `sword_fay_hatti__Hero_Sword_RTL_fayhatti_studyo.png` ile `onizleme/hamleler/Hero_Sword_RTL_fayhatti/..._oyun.png`; `greatsword_dikilitas__..._studyo.png`): aynı kareler aynı pozu veriyor. Dikilitaş'ta bıçak başın üstüne kalkıyor, darbede öne yatay iniyor, sonra yere saplanıyor.

### 5.3 Shader

DOĞRULANDI (`sword_fay_hatti_kirilma.png`, `sword_kirik_akor` glitch karosu, `_silahlar_dizi.png`):

- Öz ışıyor: Fay Hattı, Dikilitaş ve İkiz Kıymık mor-beyaz, Kırık Akor camgöbeği.
- `_Fracture` 0 → 0,3 → 0,6 → 1,0 dizisinde kabuk parçaları bıçaktan dışarı ayrılıyor ve öz açılıyor. Parlak piksel oranı Fay Hattı'nda 0,0034 → 0,0089 → 0,0102 → 0,0104, Dikilitaş'ta 0,0067 → 0,0122, Kırık Akor'da 0,0021 → 0,0064.
- `_GlitchAmount = 1`: bıçak boyunca bantlar yana kayıyor, özde camgöbeği ayrışma görünüyor.
- **`_AxisFlat` işareti doğru.** Ölçülen iki eksen `_AxisEdge = (−1, 0, 0)` ve `_AxisAlong = (0, 1, 0)`; üçüncüsü `(0, 0, −1)`. Bu, Blender (x, y, z) → Unity (−x, z, −y) dönüşümüdür ve determinantı −1'dir: köprünün yansıma varsayımı tutuyor. Fay Hattı'nda yüz yönünde en çok kopan parçanın köşeleri prefab çerçevesinde y < 0 tarafında ve ötelemesi de y < 0 yönünde: parça bıçağın içine değil dışına gidiyor.

Kusur: **post-processing bu yakalama yolunda etkisiz.** Geçici sahnedeki Bloom'lu Volume görüntüyü değiştirmiyor (post açık ve kapalı kare farkı 0,00001; parlak piksel oranı ikisinde 0,0041). Proje ayarlarına ve URP varlıklarına dokunulmadı; vitrin görüntüleri fiilen post'suzdur. Öz bu yüzden keskin kenarlı beyaz bir çizgi olarak görünüyor, hâlesi yok.

### 5.4 Oyun kamerası eşdeğeri ve iki kılıç

- FOV 24, zemine 30°, 32 birim, 1920×1080. Kahramanın ekrandaki boyu 104–108 px çıktı (hedef yaklaşık 130 px değil). Mesafe araştırma notundaki oyun değerinde bırakıldı; kırpımlar 2× ve 3× büyütülmüş.
- İki kılıç yakından ayırt ediliyor (`_silahlar_dizi.png`): Fay Hattı hilal gardlı ve mor özlü, Kırık Akor kademeli bıçaklı, halka topuzlu ve camgöbeği özlü.
- **Oyun ölçeğinde zor ayırt ediliyor** (`_kiliclar_oyun_karsilastirma.png`): ikisi de koyu zemin üstünde ince koyu bir çizgi. Öz rengi farkı bu ölçekte neredeyse görünmüyor. Kırık Akor'un başlangıç pozunda (yüksek gard) kılıç gövdenin arkasında kalıyor.

## 6. Play Mode kanıtı (`unity-playtest.json`, 29 PNG)

Play Mode batch'te çalışıyor. Akış oyunun kendi yolundan: MainMenu → `MainMenuManager.StartGame()` → Hub → `HubManager.StartRun()` → Gameplay; oyuncu `PlayerSpawnPoint` ile prefab'dan doğdu (`Player(Clone)`). Silahlar `PlayerCombat.EquipWeapon` ile takıldı, saldırılar `PlayerActionDriver.Request(ActionKind.Attack, ...)` ile istendi. Oynanış kodu değişmedi. Görüntüler oyunun kendi kamerasından (IsoStage) alındı.

Özet: 21 saldırı, hepsinde veriyle gelen klip oynadı; hata 0, istisna 0. Test düzeneğinin kendi yan etkisi olan 24 "Coroutine couldn't be started ... is inactive" satırı ayrı sayıldı (kapatılan oda düşmanları).

### 6.1 Soket ve görsel (DOĞRULANDI)

| Silah | Takılan | Eski kılıç gizli |
|---|---|---|
| Weapon_Gen_sword_fay_hatti | `WPN_sword_fay_hatti_main` → `WeaponSocket_R` | evet |
| Weapon_Gen_sword_kirik_akor | `WPN_sword_kirik_akor_main` → `WeaponSocket_R` | evet |
| Weapon_Gen_greatsword_dikilitas | `WPN_greatsword_dikilitas_main` → `WeaponSocket_R` | evet |
| Weapon_Gen_dualblades_ikiz_kiymik | `..._main` → `WeaponSocket_R`, `..._off` → `WeaponSocket_L` | evet |
| Weapon_Starter (anahtar kapalı) | yok | hayır (eski kılıç görünür) |
| Weapon_Starter (anahtar bellekte açık) | `WPN_sword_fay_hatti_main` | evet |

Soketler `mixamorig:RightHand/WeaponSocket_R` ve `mixamorig:LeftHand/WeaponSocket_L` altında, yerel konum (0,01006, 0,08501, 0,01652): katalogdaki ölçümle aynı.

### 6.2 Klip seçimi, hız ve darbe anı (DOĞRULANDI)

| Silah | Adım / hareket | Seçilen klip | Katman | Hız | Darbe farkı |
|---|---|---|---|---|---|
| Fay Hattı | 0 RTL | Hero_Sword_RTL_fayhatti | bireysel | 1,296 | 0 ms |
| Fay Hattı | 1 LTR | Hero_Sword_LTR | tür | 1,296 | 0 ms |
| Fay Hattı | 2 Overhead | Hero_Slash3 | ortak | 5,147 | 0 ms |
| Kırık Akor | 0 RTL | Hero_Sword_RTL_kirikakor | bireysel | 1,667 | 0 ms |
| Kırık Akor | 1 LTR | Hero_Sword_LTR | tür | 1,296 | 0 ms |
| Kırık Akor | 2 Overhead | Hero_Slash3 | ortak | 5,147 | 0 ms |
| İkiz Kıymık | 0 RTL | Hero_DualBlades_RTL_ikizkiymik | bireysel | 1,515 | 0 ms |
| İkiz Kıymık | 1 LTR | Hero_Slash2 | ortak | 7,424 | 0 ms |
| İkiz Kıymık | 2 RTL (çoklu vuruş) | Hero_Slash1 | ortak | 1,538 | 0 ms |
| Dikilitaş | 0 RTL (üç kez) | Hero_Slash1 | ortak | 1,786 | 0 ms |
| Dikilitaş (bellek kopyası) | 1 Overhead | Hero_Greatsword_Overhead_dikilitas | bireysel | 1,333 | 38,8 ms erken |
| Dikilitaş (bellek kopyası) | 0 Spin | Hero_Slash2 | ortak | 2,371 | 0 ms |

"Darbe farkı": klibin darbe karesi ile oynanışın bildirdiği darbe anı (`PlayerAttackFeedbackData.impactTime`) arası. Sürücü klibi bu ana hizalıyor, fark 0. Etkin evrenin başına göre fark +70 ms'dir (silahın `impactLead` değeri; tasarım gereği); İkiz Kıymık'ın çoklu vuruşlu üçüncü adımında +20 ms. 120 kare/sn örneklemeyle gözlenen değer hesaplananın 0–8 ms içinde.

Dikilitaş istisnası: oynanış 0,4388 sn bildiriyor, sürücü hedefi 0,40 sn'ye kıstırıyor (`Mathf.Clamp(data.impactTime, 0.04f, 0.4f)`, eski kod). Klibin darbe karesi bu yüzden mekanik darbeden 38,8 ms önce geliyor.

Hız: 21 saldırının hepsi 0,75–8 bandında, kıstırılan yok. **0,85–1,25 hedefinde olan yok.** Beş Asset Studio klibi 1,296–1,667 ile oynuyor.

### 6.3 BladeSweep, kırılma ve Tempo (DOĞRULANDI)

- `BladeSweep.IsActive` 21 saldırının 21'inde görüldü; 20'si vurdu (`OnAttackHit`). Vurmayan tek saldırı Dikilitaş Overhead'i: kuklayla kılıç çarpışması çözüldü ("EZİCİ ÇARPIŞMA!", `play_Weapon_Gen_greatsword_dikilitas_hizli_s1.png`).
- Vuruş olayı `_Fracture`'ı yükseltiyor: örneğin Fay Hattı 0,081 → 0,278, glitch 0,25. Çarpışmada 0,174 → 0,550, glitch 0,70.
- Tempo kademesi taraması (Fay Hattı takılı, saldırı yok):

| Tempo | Kademe | `_Fracture` | Beklenen |
|---|---|---|---|
| 0 | T0 | 0,000 | 0,00 |
| 55 | T1 | 0,100 | 0,10 |
| 80 | T2 | 0,280 | 0,28 |
| 96 | T3 | 0,550 | 0,55 |

Taramada Tempo test düzeneği olarak doğrudan yazıldı (`TempoManager.SetTempoImmediate`). İlk koşuda tarama başarısız göründü: Tempo bekleme sırasında sönüyordu. Düzenek düzeltildi (değer her karede yeniden yazılıyor); sürücüde hata yoktu.

### 6.4 Ekran görüntüleri

Her saldırı için üç kare (hazırlık ortası, etkin evreye giriş, toparlanma +0,10 sn) `play_<silah>_s<n>.png`; her silahın ilk darbesi tam kare `play_<silah>_tam_darbe.png`; T3 kademesi `play_kademe_T3_tam_darbe.png`. Bakılanlar: Fay Hattı s0 ve tam kare, Dikilitaş s0 ve hızlı s1, İkiz Kıymık s0, Weapon_Starter s1 (iki kip), T3 tam kare.

## 7. Bilinen kusurlar

1. **Oyun ölçeğinde okunurluk.** Silahlar 1080p'de koyu zemin üstünde ince koyu çizgiler. İkiz Kıymık bıçakları birkaç piksel. İki kılıç birbirinden zor ayrılıyor.
2. **Hız hedefi tutmuyor.** Beş klip 1,30–1,67 kat hızlı oynuyor; klipler mekanik saatten yavaş üretilmiş. Kırık Akor 1,667.
3. **İkiz Kıymık tarifinde mekanik darbe anı yanlış.** Manifestte `mechanics.impactTime` 0,127 sn; oyun 0,11 sn bildiriyor. Köprünün denetimi 1,312 hesaplıyor, oyundaki gerçek hız 1,515.
4. **Dikilitaş'ın bireysel klibi gerçek varlıkla seçilmedi.** `Weapon_Gen_greatsword_dikilitas` şablonu `Weapon_Test`'ten `attackRate` 1,1 alıyor; art arda saldırıda kombo ikinci adıma (Overhead) geçmedi, üç saldırı da 0. adımda Mixamo `Hero_Slash1` ile oynadı. Klip yalnız bellekteki `attackRate` 0,6 kopyasıyla görüldü. Oyuncunun elle zamanlamasıyla ikinci adıma geçilip geçilemediği denenmedi.
5. **Dikilitaş darbesi 38,8 ms erken** (bölüm 6.2).
6. **Mixamo kliplerinde iki elli silah tek elle savruluyor.** Dikilitaş'ın 0. adımında sol kol açıkta, kabzada değil (`play_Weapon_Gen_greatsword_dikilitas_s0.png`). Bekleme ve koşu kliplerine bakılmadı; aynı sorun beklenir.
7. **Mixamo klipleri eski kılıç hizasına göre.** Yeni sokette bıçak ön kola 69° açıyla duruyor; Mixamo saldırılarında bıçağın yönü klibin niyetinden farklı. Görüntülerde savuruş okunuyor ama ayrıca ölçülmedi.
8. **Neon kabuk eksik.** T3'te karakter neon kabuğa bürünüyor, silah koyu kalıyor (`play_kademe_T3_tam_darbe.png`, `play_Weapon_Starter_turVarsayilaniAcik_s1.png`).
9. **BladeSweep izi yeni bıçağı izlemiyor.** İz noktaları eski `Hero_Sword`'un çocuklarında; darbe karelerindeki camgöbeği çizgi yeni bıçakla hizalı değil. Hasar prosedürel yayda olduğu için oynanış etkilenmiyor.
10. **Bireysel klip yakın hareketi de kapıyor.** `CombatAnimationSetSO.Score` gereği 0. adımda LTR istenirse RTL bireysel klip seçilir. Bugünkü kombolarda görünmüyor; kod izin listemde değil.
11. **Başlangıçta parmaklar hafif açık** (bölüm 5.1).
12. **Vitrinde bloom yok** (bölüm 5.3).
13. Önceki aşamadan devralınanlar değişmedi: ön kol burulması 134–153°, bilek 40–45°, tek karelik dirsek geçişleri. Unity'de ayrıca ölçülmedi.

İzin listemde olmayan, eskimiş kalan metinler: `Tools/AssetStudio/README.md` satır 70 ve `AJAN_REHBERI.md` satır 81 hâlâ "hız çarpanı 0.85–1.25" denetimini anlatıyor. `SOZLESMELER.md` bölüm 5 `applyTypeDefaults` anahtarını ve `studioClips` listesini anmıyor.

## 8. Geri taşıma ve korunan dosyalar

GUID tutarlılığı: gerçek proje ile kopyadaki 102 `.meta` dosyasının GUID'i birebir aynı (içe aktarmadan önce 99, `pull`'dan sonra 102).

`pull` ile gelenler: katalog (anahtar kapalı, yeni soket ölçümü, `studioClips`), `HeroSet_Sword.asset` (Kırık Akor darbe değeri 0,2917 → 0,2903), dört klasör `.meta`'sı, 57 PNG, üç rapor. Prefab, malzeme, `WeaponSO`, `HeroSet_Greatsword`, `HeroSet_DualBlades` ve `CombatAnimationLibrary.asset` kopyada aynı çıktı, yeniden yazılmadı.

Atlananlar: TMP fallback atlası (korunan); `Hero_Sword_RTL_kirikakor.fbx.meta` (gerçekte zaten var; tek fark `lastFrame` 24 → 31, klip aralığı içe aktarmada dosyadan alındığı için klip yine tam boy gelir); kopyada Unity'nin yeniden yazdığı on iki düşman prefab'ı ve üç klasör `.meta`'sı (izin listesinde değil).

Korunan dosyalar DEĞİŞMEDİ. `Player.prefab`, üç sahne, TMP atlası, `Packages/manifest.json`, Berserker ve Colossus prefab ve asset'leri ile `ProjectSettings/**` ve `ArtSource/**` altındaki 49 dosyanın SHA-256 özetleri `pull`'dan önce ve sonra aynı. `git status --short` çıktısında `pull` öncesine göre tek fark iki yeni izlenmeyen dosya:

```
?? Assets/_Project/Resources/AssetStudio.meta
?? Assets/_Project/ScriptableObjects/Weapons/Generated.meta
```

İzlenen dosyalarda değişiklik listesi (bu işten önce de aynıydı; `HeroAnimatorDriver.cs` dışında bu koşuda dokunulmadı):

```
 M "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset"
 M Assets/_Project/Prefabs/Player.prefab
 M Assets/_Project/Resources/CombatAnimationLibrary.asset
 M Assets/_Project/Scenes/Gameplay.unity
 M Assets/_Project/Scenes/Hub.unity
 M Assets/_Project/Scripts/Editor/HeroAnimationImporter.cs
 M Assets/_Project/Scripts/Editor/TempoBuild.cs
 M Assets/_Project/Scripts/VFX/Visual3D/HeroAnimatorDriver.cs
 M Assets/_Project/Scripts/VFX/Visual3D/ModelHitFlash.cs
 M Assets/_Project/Scripts/VFX/Visual3D/TempoEmissionDriver.cs
 M CLAUDE.md
```

`git diff --stat`, izlenen Asset Studio varlıkları:

```
 Assets/_Project/Resources/CombatAnimationLibrary.asset | 8 +++++++-
 Assets/_Project/Scripts/VFX/Visual3D/HeroAnimatorDriver.cs | 14 +++++++++++++-
```

Kütüphanedeki fark üç `heroSets` bağlamasıdır (DualBlades, Greatsword, Sword). `HeroSet_*` dosyaları izlenmiyor (yeni dosyalar). `WeaponDatabase`'e hiçbir şey eklenmedi.

Kullanıcı kayıtları (`Documents/TempoBlade/save.json`, `save.v0.bak.json`): Play Mode koşularından önce ve sonra SHA-256 aynı.

Gerçek projede:

```
bash Tools/compile-check.sh        Assembly-CSharp: 0 hata / Assembly-CSharp-Editor: 0 hata
bash Tools/OverhaulHarness/run.sh  TOPLAM: PASS=5126 FAIL=0
bash Tools/OmurgaHarness/run.sh    TOPLAM: PASS=474 FAIL=0
```

git commit, push, stash, checkout, reset yapılmadı. Ücretli çağrı yapılmadı.

## 9. Doğrulanamayanlar

- Gerçek projedeki açık editörün geri taşınan dosyaları nasıl içe aktardığı. Kopyada geçen her şey aynı GUID'lerle taşındı; gerçek editörde `Ice Aktarmayi Denetle` menüsü bunu tek adımda gösterir.
- Menülerin onay pencereleri (bölüm 4.1).
- Kliplerin hareket hâlindeki görünüşü. Yalnız tek kareler görüldü; geçiş (idle'dan klibe 0,04 sn), Kırık Akor'un yüksek garda sıçraması ve toparlanma akışı izlenmedi.
- Oyuncunun elle zamanlamasıyla kombo akışı (yalnız "tuşa basılı tutan oyuncu" düzeni denendi).
- Build'de shader'ın varlığı (`TempoBuild.ShaderKeeps` listesinde; build alınmadı).
- İkiz Kıymık bıçaklarının birbirine, bıçakların kollara ve palto eteklerine girip girmediği.
- Düşmanlı gerçek dövüşte parry ve mermi sektirme sırasında silahın davranışı.

## 10. Play Mode'da bakılacaklar

1. Editör odaklanınca derleme ve içe aktarma bitsin; `TempoBlade/Asset Studio/Ice Aktarmayi Denetle` çalıştır, "Butun denetimler gecti" demeli.
2. Hiçbir şeyi açmadan oyna: başlangıç silahı eski gümüş kılıçla ve eski animasyonlarla görünmeli. Farklıysa bildir; bu, kapalı anahtarın tutmadığı anlamına gelir.
3. Anahtarı aç (aşağıda) ve başlangıç kılıcıyla üç vuruşluk komboyu yap. Bakılacaklar: silah avuçta mı, ilk iki vuruşta bıçak gerçekten hedefe mi gidiyor, darbe anı vuruş sesiyle ve hasar sayısıyla aynı karede mi, klipler acele mi görünüyor (1,3 kat hızlı oynuyorlar).
4. Tempo'yu T3'e çıkar: kabuk parçaları ayrılıp öz açılıyor mu, oyun ölçeğinde fark ediliyor mu.
5. Hançer (`Weapon_Dagger`) ve büyük kılıç (`Weapon_Test`) ile aynısı. Büyük kılıçta ikinci vuruşa (Overhead) geçebiliyor musun; geçince bıçak yere saplanıyor mu.
6. Koşarken ve beklerken büyük kılıç: sol el kabzada değil, bu bilinen kusur.

## 11. Prototip görsellerini kendi oyununda açmak

1. Unity editörüne geç, derleme ve içe aktarma bitene kadar bekle.
2. Menü: `TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula`. Onay penceresi etkilenecek silahları sayar; "Evet".
3. Play'e bas. Kılıç türündeki silahlar Fay Hattı, çift bıçaklar İkiz Kıymık, büyük kılıçlar Dikilitaş görselini takar. Play sırasında da açılıp kapatılabilir.
4. Geri almak: `TempoBlade/Asset Studio/Prototip Gorselleri: Kaldir` ya da Ctrl+Z. Değişen tek dosya `Assets/_Project/Resources/AssetStudio/WeaponVisualCatalog.asset`.

Kırık Akor hiçbir türün varsayılanı değildir; anahtarla görünmez. Görmek için iki yol var, ikisi de DOĞRULANMADI (kod okumasına dayanır): Play sırasında `Player(Clone)` üstündeki `PlayerCombat` bileşeninin `Current Weapon` alanına `ScriptableObjects/Weapons/Generated/Weapon_Gen_sword_kirik_akor` sürüklemek (soket silahı her karede yoklar), ya da katalogda Kırık Akor girişinin `typeDefault` kutusunu açıp Fay Hattı'nınkini kapatmak.

Görselleri Play'siz görmek için: `TempoBlade/Asset Studio/Vitrin Render'i Al` (geçici sahne açar, kaydetmez, PNG'leri `Docs/AssetStudio/onizleme/unity/` altına yazar).
