# TempoBlade — Silah kimlikleri: Kalan İplik ve Doğum Pençesi (2026-12-07)

Dayanak: [denge felsefesi](silah-dengesi-tasarim-karari-2026-12-07.md), [Silah Kimliği](silah-kimligi.md), [Bible](game-design-bible-v1.0.md), [önceki kimlik turu](silah-kimlikleri-son-cinlama-birbirini-arayan-2026-12-07.md), M18 ve K20. Devir sohbetinde kullanıcı B seçeneğini açıkça seçti ve bu turun tasarım kaydının commit edilmesini istedi.

## Tasarım yönü
- Kalan İplik (tırpan): hareketli çevresel alan kontrolü; uzun erişim, çok geniş saldırı yayı, kalabalıkta konumlanma ve çoklu isabet avantajı. Tek hedefte göreli verimi daha düşük; mızrağın dar doğrusal mesafe kontrolünden ve hançerin kısa açıklıkta patlama oyunundan ayrılır. Dash ile doğru konuma geçiş ve savuruş bağlantıları ustalık alanıdır.
- Doğum Pençesi (İblis Eli): dizginlenmiş vahşet, çok kısa erişim, saldırgan yakın baskı, yüksek denge hasarı ve Tempo kazanımı; Tempo kaybı hissedilir. Mevcut Ham Baskı, Kısa Vahşi ve Ezici profilleri yön verir; Yetim Çelik'in özel yetenek kitinden ayrışması hedeflenir.
- Normal nadirlikte tür kimliği hissedilmeli; ileri katmanlar bunu derinleştirmeli. Mevcut Tempo/Ölçü/kombo altyapısı kullanılır; ayrı öfke veya zorunlu kaynak barı eklenmez.

## Onaylı form kararı — B
Doğum Pençesi form seçiminden önce ve hem İnsan hem İblis formunda kullanılabilir. İblis formunda özgün ek davranışlar kazanır; İnsan formunda mühürlenip kullanılamaz hâle gelmez. Fark yalnızca düz hasar bonusuna indirgenmemeli. İnsan formu da kendi başına tamamlanmış bir silah deneyimi sunmalı.

Form davranışı taslakları: form öncesinde kısmi dönüşüm; İnsan formunda mühürlü astral pençe, kontrollü daha dar ve istikrarlı saldırılar; İblis formunda açık dönüşüm, yüksek Tempoda daha geniş astral uzantılar ve daha dalgalı saldırganlık. Koparış için İnsan formunda odaklı tek hedef, İblis formunda çevreyi de etkileyen ikincil astral darbe örneği tartışıldı. Bunlar kesin animasyon, geometri, etki veya sayısal denge kararı değildir.

## Nadirlik taslakları
| Katman | Kalan İplik | Doğum Pençesi |
|---|---|---|
| Normal | Biçen Yay: geniş ve hareketli savuruşlar | Vahşi Pençe: yakın pençe saldırıları ve ezici bitiriş |
| Akort | Hasat: gerçek çoklu isabeti ödüllendirir | Kanın Çağrısı: art arda başarılı yakın saldırılarda ek Tempo |
| Ses | Ölüm Çemberi: yüksek Tempoda çoklu isabet ardından ikinci geniş kesik | Taşan Doğa: yüksek Tempoda astral pençe uzantıları |
| Yemin | Gezgin Biçici (Dash), Son Hasat (çoklu hedef ve Tempo) | İçgüdü (Overdrive), Kanla Karşılık (mevcut Kanlı Kabul sinerjisi) |
| Aktif | Kaderin Makası: geniş dairesel biçme | Koparış: güçlü pençe hamlesi ve ezici darbe |
| Mitik | Kaçınılmaz Son: sürdürülen başarılı çoklu isabet zincirine bağlı biçme gücü | Doğum Hakkı: yüksek Tempo sürdürüldükçe koşullu özel saldırı gücü |

Adlar, eşikler, kesin etkiler, tetikleyiciler, saldırı geometrileri ve denge sayıları taslak. Hasat sınırsız çarpan üretmemeli; bir saldırı kökünden mükerrer ödül, iptal/ıskalama ödülü ve ikincil hasarın kendini tetiklemesi engellenmeli. Tempo/Nabız etkileşimleri, boss direnci ve toparlanma sınırları korunmalı; boş Dash ile ödül üretme yok. İnsan ve İblis formları arasında düz üstünlük yaratmamak hedeflenir.

## Devam
Dokuz türün temel kimlik çalışmasından sonra mevcut bireysel kılıçlar (Yetim Çelik, Fay Hattı, Kırık Akor) ve ebeveyn silahları ayrı tasarım turunda ele alınır. Yeni silah ekleme kararı değildir.

Yalnızca tasarım kaydı. Kod, assetler, denge değerleri ve yol haritası değiştirilmedi.
