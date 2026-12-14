# TempoBlade — M/K üretime devir kararları S34–S41

**Tarih:** 2026-12-14 | **Dal:** `feature/combat-v3` | **Teknik kapanış referansı:** `25d4db4f7c64e6e6374e6f99ffc88df471dddd09`

**Statü:** Kullanıcı S34–S41 önerilerinin tamamını kabul etti. Ayrı bir M/K teknik kapanış görevi açılmayacak; uygulamalar ilgili üretim paketlerine aktarılacak. Karar kaydı uygulama veya manuel kabul kanıtı değildir.

Dayanak: [Son teknik kapanış](m-k-teknik-kapanis-raporu-2026-12-14.md), [S23–S33](m-k-son-tasarim-kararlari-2026-12-14.md), [S01–S22](m-k-butunlesik-calisma-kararlari-2026-12-13.md).

| ID | Onaylanan karar | Devir |
|---|---|---|
| S34 | İkiz Kıymık, Fay Hattı ve Kırık Akor dükkândan edinilebilsin. | Silah/ekonomi; veri tabanına eklenmişlerdir, normal edinim henüz açık değildir. |
| S35 | Bütün silahların fiyatları ekonomi dengeleme aşamasında birlikte belirlensin. | Fiyatları şimdi keyfî değiştirme. S34 erişimi nihai fiyat kararıyla uyumlu uygula. |
| S36 | Her silah kendi özgün modeline sahip olsun. | Model/silah üretimi; İğne ve Yetim Çelik dahil. |
| S37 | Kopya açıklamalar ve kombolar silah tasarım aşamasında özgünleştirilsin. | S28 ile birlikte silah/animasyon. |
| S38 | İkiz Kıymık çift hançer türünde ve Gölge Lifi malzemesinde kalsın. | Mevcut DualBlades ve golge_lifi korunur. |
| S39 | Test kaydındaki gereksiz üç silah referansı sonraki Developer Mode düzenlemesinde temizlensin. | Developer Mode UI/altyapı; gerçek kukla, silah erişimi ve senaryo beklentileri korunur. |
| S40 | Ebeveyn silahlarının kazanım koşulları korunarak veri tabanı ve kayıt uyumluluğu sağlansın. | İlgili silah/kayıt paketi; dört kalıcı varyantı doğrula, sahne geçişi ve kayıt geri yüklemeyi hedefli test et; doğrulanmamış hatayı kesin hata sayma. |
| S41 | Şövalye'nin kayan faz 2 çemberi şimdilik korunsun, gerçek savaşta değerlendirilsin. | Manuel kabul; faz başlangıcında seçilen yönün oyuncu sonradan yer değiştirince güvenli bölge yaratıp yaratmadığı ayrıca gözlenir. |

## Uygulama ve kanıt sınırı

- `WeaponDatabase.asset` 12 kayıt, `WeaponIds.All` 16 kalıcı kimlik (12 normal + dört ebeveyn varyantı) içeriyor. Önceki rapordaki 19 ikon sayısı kesin envanter değildir; benzersiz görsel gereksinimleri ve paylaşım kuralları üretimde doğrulanır.
- S30 kısmi (edinim açık), S31 gerçek build doğrulaması açık; S24/S27/S33 runtime ve önceki manuel kabuller açık. K/M teknik geliştirme dönemi paket olarak kapanıyor; tüm bulgular çözülmüş veya kabul edilmiş sayılmaz.
- S05 ekonomi, S02 boss dengesi, S10 planlama modu, S20 erteleme ve S21/S22 güvenlik/performans sınırları geçerli.
- Sıradaki önerilen çalışma: Faz 1–3 UI şartnamesi ve görsel arşiv üzerinden mevcut uygulama gap analizi, ortak UI mimarisi ve bileşenleri; sonra doğrulanabilir ekran paketleri. Ayrı sanat, silah ve animasyon aşamalarına devredilen işleri bu görevde başlatma.
- Otomatik doğrulama hedefi kısa, değişiklik odaklı: 5 dk hedef, 10 dk kesin üst sınır; süre dolunca dur ve eksikleri raporla. Soak/uzun test, gereksiz tam harness/Play/build tekrarları yok. Salt okunur analiz için test gerekmez. Manuel kabul ve release build denetimi ilgili aşamada açık kalır.
- Kullanıcının yerel değişiklikleri korunur, main'e merge yapılmaz. Bu belge tek başına kodlama veya yeni üretim emri değildir.
