# TempoBlade — M/K son tasarım kararları S23–S33

**Tarih:** 2026-12-14 | **Dal:** `feature/combat-v3` | **Teknik teslim referansı:** `c2571b00ed67afa296f1474314ab6ea6d4857a23`

**Statü:** S23–S33 seçimlerinin tamamı kullanıcı tarafından A olarak onaylandı. Bu kayıt tasarım kararıdır; uygulama, test, manuel kabul veya merge kanıtı değildir.

Dayanak: [M/K teknik teslim raporu, §8](m-k-teknik-teslim-raporu-2026-12-14.md), [S01–S22 kararları](m-k-butunlesik-calisma-kararlari-2026-12-13.md), [UI şartnamesi](ui-faz-1-3-butunlesik-sartname-2026-12-12.md).

| ID | Seçim | Onaylanan karar | Uygulama sınırı / takip |
|---|---|---|---|
| S23 | A | Örs Dönüşü mevcut sersemletme çarpanları korunsun. | Temel 0,4 sn, mevcut T3 koşulunda 0,54 sn; dirençler değişmez. Manuel his kabulü açık. |
| S24 | A | Şövalye faz 2'de geçerli atış açısı bulsun. | Oyuncuyu zorla içeri çekme; gerçek hareket, atış hattı ve çember kurallarıyla çöz. Boss canı/hasarı değişmez. |
| S25 | A | Elit ve oda angajmanında mevcut mesafe kuralı korunsun. | Dalga doğumu bütün odayı otomatik saldırıya geçirmez. |
| S26 | A | Lilith birlikte bitirme: tek İnfaz ve tek tam ödül. | S09 korunur; mükerrer ödül ve sahte oyuncu eylem XP'si yok. Önceki çift ödül notu geçersiz. |
| S27 | A | İkiz Geçiş Dash ile ortak Savunma Bütçesi kullansın; telemetride ayrı tanımlansın. | S13/S19 geçerli; yalnız yer değiştirme sırasında dokunulmazlık. Ayrı bütçe veya çift sayaç/ödül oluşturma. |
| S28 | A | Çift hançer ve çift kılıç stat, kit, saldırı biçimi ve animasyonla birlikte ayrıştırılsın. | Ayrı silah kimliği hedefi; bu karar tek başına yeni denge sayısı veya animasyon üretim emri değildir. Silah/animasyon aşamasında birlikte ele alınır. |
| S29 | A | Mızrağın kısa/yavaş algısı önce model ve animasyon aşamasında incelensin. | Şimdilik mekanik erişim ve hız değişmez. |
| S30 | A | İkiz Kıymık, Fay Hattı ve Kırık Akor kimlik çakışmaları incelenerek ana oyuna kazandırılsın. | Kalıcı ID, kayıt, veri tabanı, erişim, silah kitleri ve mevcut silahlarla eşleşme doğrulanır. Çakışma varsa sessizce yeni ID/ekonomi/kit uydurma; karar gerektiren kısmı raporla. |
| S31 | A | Test verileri yayın build'inden çıkarılsın. | Test build'inde gerekli kayıt ve kukla korunur; release'te test-only veri ve erişim yolu bulunmadığı build üzerinden doğrulanır. Ortak üretim varlıkları yanlışlıkla çıkarılmaz. |
| S32 | A | Bekçi faz 2 geri çekilmesi manuel kabul listesine alınsın. | Yeni otomasyon zorunlu değil; insan kabulü bekler. |
| S33 | A | LeapSlam engelde kısa düşmesi, gerçek iniş alanı doğru gösteriliyorsa kabul edilsin. | Telegraphta gösterilen alan gerçek darbe/iniş alanına uyar; koşul doğrulanmadan kabul yazılmaz. Engel aşma, yeni alternatif iniş mekaniği yok. |

## Devam sınırı

Kalan teknik kapanış kapsamında S24, S27, S30, S31 ve S33'ün koşulu hedefli olarak incelenir; diğer onaylar korunur veya ilgili üretim/manuel kabul aşamasına aktarılır. S28–S29 için şu anda model/animasyon üretimi veya ölçümsüz stat değişikliği yapılmaz. S05 ekonomi, S02 boss dengesi, S10 isteğe bağlı planlama modu ve S20 erteleme kararı geçerli. K/M raporundaki kalan manuel, asset, performans ve lisans kayıtları silinmez.

Sıradaki teknik görev ayrı yetkilendirilir; yeni geniş test dalgası, soak testi, UI uygulaması, sanat üretimi veya main'e merge bu belgeyle başlatılmaz. Kapsamı değişen sistemlerde kısa hedefli doğrulamalar, gerçek kayıt/PlayerPrefs yalıtımı ve kanıtlı teslim raporu esas alınır.
