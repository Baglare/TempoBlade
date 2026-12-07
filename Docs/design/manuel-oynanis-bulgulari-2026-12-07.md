# TempoBlade — Manuel oynanış bulguları ve olası çözümler

**Tarih:** 2026-12-07  
**Referans:** `feature/combat-v3`, `44452241` (GitHub'daki incelenen sürüm; kullanıcının yerel çalışma ağacı ayrıca doğrulanmadı).  
**Durum:** Açık tasarım ve inceleme notu. Uygulama dalgası, iş sırası, kesin çözüm veya kodlama talimatı değildir.

## 1. Oynanış gözlemleri

Kullanıcının yaklaşık yarım saatlik kişisel oynanışından ve arkadaşlarının geri bildirimlerinden derlenmiştir. Bulgular henüz bağımsız olarak yeniden üretilmiş veya ölçülmüş değildir.

- Genel savaş zorluğu yüksek fakat kullanıcıya göre makul; normal savaşları topluca kolaylaştırma talebi yok.
- Bir denemede ikinci boss'a ulaşma ve onu kesme yaklaşık 10 dakika sürmüş olabilir. Bu süre tahminidir; boss kimliği ve kesintiler kesinleşmemiştir. Kullanıcı kendisini tecrübeli saymamaktadır. Tam koşu süresi bilinmiyor.
- Bazı mini boss/boss karşılaşmaları kolay geldi. Canın az olup olmadığı henüz bilinmiyor.
- Önceki koşu hedefleri yeni oyuncuda 40–70 dk, alışmış oyuncuda 20–30 dk; gerçek ölçümlerle karşılaştırılacak, otomatik olarak değiştirilmeyecek.
- Kılıç biçimli Tempo göstergesinin kullanıcı tarafından çizilen temel mantığı, beğenilen Parry sesi ve kullanıcının oluşturduğu müzikler korunmalı.
- Oda sonu Skill Tree XP gösterimi kullanıcıyı rahatsız etmedi.

## 2. Bulgular ve tartışma seçenekleri

Aşağıdaki çözüm seçenekleri danışman önerileridir; kullanıcı tarafından kesinleştirilmiş tasarım kararları değildir. M01–M23 yalnız takip kimlikleridir; uygulama paketi veya öncelik sırası anlamına gelmez.

### Öğrenme ve savaş arayüzü

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M01 | Tutorial bazen ne yapılacağını yeterince açıklamıyor. | Donan Saniye, Dene ve diğer eğitim akışlarını yeni oyuncuyla incelemek; tehdidi, gerekli eylemi/tuşu, zamanlamayı ve başarı işaretini açık göstermek. Uzun metin yerine kısa, etkileşimli öğretim seçenekleri. |
| M06 | Mini boss ve boss için ekranın üstünde kalıcı, klasik ama temaya uygun can barı isteniyor. | İsim, can, faz ve kilitli can/açıklık durumları için taslaklar; çoklu boss ve faz değişimlerini ayrıca düşünmek. |
| M10 | Tempo barının can bölümü anlaşılmıyor; arkadaşları can olduğunu fark etmedi. | Kılıç biçimli Tempo tasarımını koruyarak ayrı üst can barı, bitişik küçük gösterge veya mevcut kılıçta daha belirgin can bölgesi seçeneklerini karşılaştırmak. Konum kesinleşmedi. |
| M15 | Dash + Vuruş + Parry + Vuruş gibi kombinasyonlar anlaşılmıyor; kullanıcı sistemi kullanmamış ve hangi aşamada olduğunu anlayamayacağını belirtiyor. | Ölçü/Vurgu sisteminde mevcut kalıp, tamamlanan notalar, olası sonraki eylem, başarı ve bozulma durumlarını görünür kılmak; otomatik tetiklenme ve mevcut mekanikleri koruyarak öğrenilebilirliği artırmak. |
| M16 | Alttaki İnsan ve İblis kalplerinin işlevleri açıklayıcı değil. | Nabız/Çift Kalp için aktif kalp, sıradaki jeton, adım ilerletme koşulu, tetiklenen etki ve Çakışma durumunu anlatan HUD taslakları; kilitli kalp ve boş yuva ayrımı. |
| M20 | Ebe'nin Defteri adında TempoPedia da yer almalı. | Görünen ad için “Ebe'nin Defteri — TempoPedia” önerisi; ilgili başlık ve istasyon adlarında tutarlılık. |

**Terminoloji:** Bahsedilen kombolu mekanizma Ölçü, ortaya çıkan özel saldırı Vurgu; kalp döngüleri Nabız, iki mekanizmanın uygun buluşması Çakışma. Yankı Korosu ayrı bir Mühürdardır. Kaynaklar: [silah-esya-nabiz.md](silah-esya-nabiz.md), [skill-tree-ve-combat-overhaul-v1.1.md](skill-tree-ve-combat-overhaul-v1.1.md).

### Denge ve savaş kimlikleri

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M05 | Mini boss ve bosslar bazı denemelerde çok kolay öldü. | Can, gard, denge, hasar, saldırı çeşitliliği, açıklık süresi ve faz sürelerini farklı silah/formlarla ölçmek. Sıradan düşman dengesinden ayrı değerlendirmek; yalnız can artırmanın yeterli olacağını varsaymamak. |
| M18 | 1. seviye silahların hasar, erişim ve hızları birbirine çok yakın; tek/çift kılıç ayırt edilemiyor. Mızrak kısa erişimli ve yavaş, kötü seçim gibi. Üst seviyeler denenmedi. | Sekiz türü ve İblis Eli'ni başlangıç/üst kademelerde gerçek erişim, saldırı döngüsü, DPS, gard baskısı, Clash, alan kontrolü ve akıcılıkla karşılaştırmak. Mızrağın saplama menzilini ve animasyon/hitbox ilişkisini incelemek; silahları silüet ve hareket kimlikleriyle de ayırmak. Dengeli olmak, aynı hissetmek demek değildir. |
| M23 | İkinci boss'a yaklaşık 10 dakikada erişilmesi, toplam koşunun kısa olabileceğini düşündürüyor. | Oda ve boss sürelerini, kullanılan silah/formu, deneme sayısını ve kesintileri ölçmek. Yeni ve alışmış oyuncuları ayrı değerlendirmek. Önce gerçek ölçüm, sonra oda yapısı veya boss dengesi hakkında karar; sırf süre uzatmak için boş odalar/can süngeri eklememek bir öneridir. |

### Düşmanlar ve yoldaşlar

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M03 | Tuzakçı kendi kurduğu tuzak üzerinde sağa sola gidip yerinde kalabiliyor. | Hatayı yeniden üretmek; hareket hedefi, engel/çarpışma, konumlanma kararları ve sıkışma çözümünü incelemek. Kök neden henüz bilinmiyor. |
| M19 | Yoldaşlar oyuncunun çevresinde kısa bir çemberde mekanik hareket ediyor gibi; görünümleri zayıf, işlevleri fark edilmiyor. | Elyra, Lilith ve Ozan'ın rol bazlı konumlanması, mesafesi, hareket ve saldırı animasyonları, model kalitesi, destek/hasar geri bildirimi için ayrı seçenekler düşünmek. Yeni hedefleme mekanizması ya da rol değişikliği otomatik onaylı değil. |

### Görsel kalite, modeller ve hareket

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M02 | Tuzakçı'nın tuzağı düz kare olarak görünüyor; uygun asset yok. | Astral Fracture'a uygun tuzak modeli/VFX'i ve gerçek tehlike alanıyla uyumlu görsel sınır. |
| M04 | Moblar arasındaki bağ düz dikdörtgen olarak görünüyor. | Düşman kimliğini kod ve karşılaşmadan doğrulamak (muhtemelen WardenLinker/Kilit Yüzlü, Resonator/Çatlak Çan değil). Bağın kaynağı, hedefi ve kopuşunu gösteren tematik bağ VFX'i; doğru yaşam döngüsü. |
| M07 | İlk mini bossun görsel assetleri çok kötü. | Muhtemelen Örs Parçası; önce doğrulamak. Gövde, çekiç, kalp/ritim işaretleri, klipler ve efektleri Art Bible ışığında değerlendirmek; mekanik okunabilirliği korumak. |
| M11 | Glitch efektleri istenen sanat yönünü yakalamıyor. | Mevcut efekt envanteri; gerçek kromatik ayrışma, yerel bozulma, geometrik parçalanma ve olay temelli güçlü glitch seçenekleri. Renkli dikdörtgenlerle sınırlı kalmamak, savaş okunabilirliğini korumak. |
| M12 | Animasyon çalışmaları devam etmeli. | Karakter, düşman, tür ve bireysel silah hareketleri ile bağlamsal savunmalar için eksik/kalitesiz klip listesi. Tutuş, temas, ağırlık, ayak kayması, geçiş ve gerçek hareket önizlemesi; tekrar kullanılabilir Asset Studio iyileştirmeleri. |
| M17 | Ölçü kombolarına özel efektler isteniyor; genel savaşta aşırı efekt riski var. | Kullanıcının örneği: kombo ilerledikçe açık kırmızıdan koyu kırmızıya değişen savuruş izi. İlk etapta yalnız Ölçü/Vurgu; kızıl tehdit uyarılarıyla karışmaması için renk, biçim ve yoğunluk seçenekleri. Genel saldırılara yayılması henüz kararlaştırılmadı. |

### Test erişimi

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M09 | Her türlü özelliği tek tuşla deneyebileceği Developer Mode gerekli; kullanıcı henüz ebeveyn bosslarına ulaşamadı. | Mevcut Developer Ayarları ve EditorTestFlow'u inceleyip oynanabilir senaryo seçimi/tek tuşla başlatma, reset ve ayrı test kayıtları düşünmek. Kapsam: oda, normal/elit düşman, mini boss, boss ve fazları (Dokuz Ay/Beş Yük/Pencere dahil), silah türü/seviye/nadirlik/yemin, form, Tempo, perk, Ölçü/Nabız, Mühürdar armağanları, yoldaş/ilişki, eğitim, HUD, animasyon, VFX ve ses. Debug müdahaleleri normal ilerleme ve yayın sürümünden ayrılmalı. Kesin panel biçimi ve kapsamı tartışılacak. |

### Skill Tree ve bilgi yoğunluğu

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M21 | Çok yazı var; Skill Tree karmaşık, açıklamalar uzun/küçük/görselsiz. Ölüm sonrasında da fazla detay açılıyor. | Perk başına kısa ve anlaşılır ana açıklama, isteğe bağlı teknik detaylar, daha okunur tipografi, görsel/ikonlar ve mevcut boş animasyon video panelinin ileride kullanılması. Ölüm sonrası kısa özet ve açılabilir ayrıntılar. Oda sonu XP bildirimi korunmalı. |
| M22 | Perk çift tıklamayla da alınabilmeli; kaydetmeden önce geri alma bulunmalı. | Çift tıklamayı mevcut satın alma/doğrulama kurallarına bağlama; taslak değişiklikleri geri alma ve iptal seçenekleri. Puan, dal kilitleri ve uzmanlaşma kurallarını koruma. |

### Ses, ana menü ve ayarlar

| ID | Kullanıcı bulgusu / isteği | Olası çözüm veya araştırma |
|---|---|---|
| M08 | Parry ve kullanıcı müzikleri dışındaki sesler kötü; VFX'lerin sesleri için liste isteniyor, kullanıcı da ses ürettirebilir. | Oyun olayları/VFX bazında SFX envanteri: mevcut ses, eksik/kalitesiz, amaç, istenen karakter, kaynak/lisans. Beğenilen sesleri korumak; yeni sesleri oyunda dinleyerek karşılaştırmak. Üretim yöntemi ve bütçe henüz kararlaştırılmadı. |
| M13 | Settings gerçekten işlevlerini yapmalı ve düzenlenmeli. | Mevcut ayarların UI → gerçek etki → kayıt → yeniden açma davranışlarını tek tek incelemek. İşlevsiz ayarlar, gruplama ve varsayılanlara dönüş için seçenekler. |
| M14 | Ana menü yeterince iyi değil; Edge'in epik, glitchli çizimi eklenebilir. Mevcut glitch birkaç renkli dikdörtgenden ibaret görünüyor. | Onaylı karakter kimliğine uygun ana menü konseptleri; gerçek glitch estetiği, okunur menü ve mevcut sanat kimliği. Çizim ve yerleşim kullanıcı onayına tabi. |

## 3. Mevcut belgelerle ilişki (bilgi amaçlı)

- [yol-haritasi.md](yol-haritasi.md): mevcut 3E denge turu, silah kimlikleri ve yayın hazırlığındaki bilinen sorunlar. Bunlar bu kayıtla kapatılmış veya yeni bir dalgaya taşınmış sayılmaz.
- [ayarlar.md](ayarlar.md), [tempopedia.md](tempopedia.md), [donan-saniye.md](donan-saniye.md): mevcut ayar ve eğitim altyapısı.
- [silah-kimligi.md](silah-kimligi.md), [denge-1-tur.md](denge-1-tur.md), [kosu-yapisi.md](kosu-yapisi.md): silah, boss ve süre araştırmaları.
- [ors-muhur.md](ors-muhur.md), [bosslar-3f.md](bosslar-3f.md), [iliski-uygulama.md](iliski-uygulama.md): mini boss, boss, yoldaş ve ilişki mekanikleri.
- [geri-bildirim-dili.md](geri-bildirim-dili.md), [ses-kaynaklari.md](ses-kaynaklari.md), [parry-animasyonlari.md](parry-animasyonlari.md): geri bildirim ve hareket altyapısı.
- [Astral Fracture Art Bible](../ArtBible/AstralFracture/ART_BIBLE.md), [Asset Studio](../AssetStudio/): görsel ve üretim standartları.

## 4. Karar statüsü

Şimdilik yalnız bulgular ve olası çözüm yolları kaydedilmiştir. Hiçbir kod, asset, sayı, mekanik, sanat standardı veya yol haritası bu belge nedeniyle değiştirilmiş sayılmaz. Öncelikler, çözüm tercihleri, uygulama kapsamı ve kabul ölçütleri sonraki tasarım görüşmelerinde ayrı ayrı kararlaştırılacaktır. Otomatik testler, manuel oynanış doğrulamasının yerini tutmaz.
