# tb-imagegen: Astral Fracture referans görsel koşucusu

Art Bible referans görsellerini OpenAI Images API ile **katı bütçe kapısıyla**, sırayla (paralellik 1, `n: 1`, akış yok) üreten başsız Node 24 betiği. Kaynaklar: `Docs/AssetStudio/research/05-image-studio-ve-maliyet.md`, `Docs/AssetStudio/SOZLESMELER.md` §7.

- Bağımlılık: yalnız Studio'nun `node_modules/openai` paketi (`createRequire` ile yüklenir). Studio kökü varsayılan olarak `C:/AvenoxBrain/Projects/OpenAI-Image-Studio`, `TB_IMAGE_STUDIO` ile değiştirilebilir. SDK yalnız `--pay` ile yüklenir.
- Anahtar: betik `OPENAI_API_KEY` değerini yalnız süreç ortamından okur. Değeri hiçbir yere yazmaz ve basmaz. Ücretli koşu: `node --env-file=C:/AvenoxBrain/Projects/OpenAI-Image-Studio/.env.local ...`.
- İzinli modeller: Studio'nun `generate` ve `edit` route'larındaki `models` beyaz listesinin kesişimi, ayrıca fiyatı doğrulanmış olanlar (şu an `gpt-image-2.5/2.6-flare/sunburst`). Listede olmayan model reddedilir ("maliyeti doğrulanamayan işlem yapılmaz"). Kaynak okunamazsa hiçbir model izinli değildir.

## Komutlar

```sh
cd C:/AvenoxBrain/Projects/TempoBlade
node Tools/AssetStudio/imagegen/tb-imagegen.mjs estimate <plan.json> [--only id,id] [--category ad]
node Tools/AssetStudio/imagegen/tb-imagegen.mjs run <plan.json> [--only id,id] [--category ad] [--limit n] [--force]          # KURU: ağ yok, defter değişmez
node --env-file=C:/AvenoxBrain/Projects/OpenAI-Image-Studio/.env.local Tools/AssetStudio/imagegen/tb-imagegen.mjs run <plan.json> --pay [...]   # ÜCRETLİ
node Tools/AssetStudio/imagegen/tb-imagegen.mjs ledger      # gerçek harcanan, ayrılmış tahmin, kalan, durum sayıları
node Tools/AssetStudio/imagegen/tb-imagegen.mjs reconcile   # yarım kalmış "reserved" kayıtlar
node Tools/AssetStudio/imagegen/tb-imagegen.mjs catalog [plan.json]   # katalogu defterden yeniden üret
node Tools/AssetStudio/imagegen/test-budget.mjs             # birim testleri (ağ yok)
```

Çıkış kodları: `0` tamam, `1` plan/girdi hatası, `2` en az bir çağrı başarısız, `3` tavan nedeniyle bloklandı (estimate'te: toplam tavanı aşıyor).

## Plan dosyası

```json
{ "ceilingUsd": 7.5,
  "defaults": { "model": "gpt-image-2.6-sunburst", "quality": "high", "size": "1536x1024",
                "outputFormat": "png", "background": "opaque", "moderation": "auto" },
  "items": [ { "id": "kr-01-kahraman-on-yan-arka", "category": "karakter", "purpose": "...",
               "standard": "Art Bible bölüm adı", "prompt": "... (English)",
               "refs": ["../../../Docs/ArtBible/AstralFracture/01_concept_obsidian.png", "@baska-id"],
               "dependsOn": ["baska-id"] } ] }
```

- `id` ve `category`: küçük harf, rakam, tire. Dosya `referanslar/<category>/<id>.png` olur.
- `refs` 0-4 öğe. Göreli yollar **plan dosyasının klasörüne** göre çözülür. `@id` o öğenin çıktısını referans yapar ve bağımlılığı kendiliğinden ekler. Referans varsa `images.edit`, yoksa `images.generate` çağrılır.
- Kalite yalnız `low|medium|high|xhigh` olabilir; `max` ve `auto` reddedilir. Boyut Studio `isValidSize` kurallarına uyar, `auto` yasaktır. Çıktı biçimi yalnız `png`'dir.
- Geçersiz tek bir öğe bile koşunun tamamını **çağrı yapılmadan** durdurur. `ceilingUsd > 7.50` her kipte reddedilir.
- Örnek: `ornek-plan.json` (3 öğe: generate, edit, `@id` bağımlı edit).

## Bütçe kapısı

Para hesapları tamsayı mikro-USD ile yapılır (kayan nokta hatası yok). Tavan şudur: `min(plan.ceilingUsd, defter.ceilingUsd, 7.50)`.

1. **Tahmin (en kötü durum):**
   - Çıktı token'ı, öncelik sırasıyla:
     1. Defterdeki `ok` kayıtlardan aynı (model, kalite, boyut, referans sayısı) birleşimi için gözlenen en yüksek değer ×1.15
     2. Ölçülmüş tablo ×1.25: flare low 1024² = 196, low 1536x1024 = 158; sunburst high 1024x1536 ve 1536x1024 = 1372; xhigh 1024x1536 = 2459
     3. Eski resmî üst sınır ×1.25: low 420, medium 1600, high 6300, xhigh 12000. 1536×1024'ten büyük boyutlarda piksel oranıyla büyütülür.
   - Metin girdisi: `ceil(karakter/3) + 200`. Gözlenen token/karakter oranı ×1.15 daha büyükse o kullanılır.
   - Görsel girdisi: referans başına `max(1700, gözlenen×1.15)`.
   - Fiyatlar 1M token başına: metin girdisi $5, görsel girdisi $8, görsel çıktısı $30.
2. **Çağrıdan önce:** `committed = Σ actualUsd (bilinenler) + Σ estimateUsd (actualUsd null olan reserved/failed)`. `committed + tahmin > tavan` ise çağrı yapılmaz: kayıt `blocked` olarak yazılır ve koşu **durur**, sonraki öğelere geçilmez. Tam sınıra eşit olan tutar geçer. Aksi halde kayıt `reserved` olarak atomik yazılır (tmp + fsync + rename), sonra çağrı yapılır.
3. **Çağrıdan sonra:** maliyet `usage` alanından hesaplanır. `input_tokens_details` yoksa girdinin tamamı görsel fiyatından sayılır, `exact=false` olur ve `actual = max(hesap, tahmin)` alınır. Ardından kayıt `ok` olur.
4. **Hata, ret veya zaman aşımı (180 sn):** kayıt `failed` olur, `actualUsd` null kalır ve tahmin bütçeden düşülmüş sayılır. Yanıt geldiği halde görsel yazılamadıysa `usage` ile gerçek maliyet yazılır. **Otomatik yeniden deneme yoktur** (SDK'da `maxRetries: 0`). Yeniden deneme ana ajanın kararıdır ve `--only id` ile yapılır; her deneme yeni bir `attempt` kaydı açar. Eski `failed` kaydının tahmini bütçede kalmaya devam eder (ihtiyatlı).
5. **Kilit:** `ledger.json.lock` aynı anda ikinci bir ücretli koşuyu engeller. Süreç çökerse kilidi, başka süreç olmadığını doğruladıktan sonra elle silin.
6. Bozuk ya da şeması tanınmayan defter **boş sayılmaz**: koşu hata verir.

Atlama kuralları:

| Önceki durum | Varsayılan davranış | Yeniden üretmek için |
|---|---|---|
| `ok` ve dosya var | atlanır | `--force` |
| `reserved` (yarım kaldı, faturalanmış olabilir) | atlanır | önce `reconcile` ile incele, sonra `--force` |
| `failed` | atlanır | `--only <id>` |

Bağımlılığı hazır olmayan öğe atlanır. Kuru denemede aynı koşuda üretilecek bağımlılık hazır sayılır.

Kuru deneme (`--pay` yok) yalnız bellekte çalışır. Kümülatif tahminle hangi öğede bloklanacağını gösterir. İstemci kurulmaz, SDK yüklenmez, dosya yazılmaz.

## Defter ve katalog

- Defter: `Docs/ArtBible/AstralFracture/referanslar/ledger.json` (`tb.ledger/1`). Kayıt alanları şunlardır: `id, attempt, at, mode, model, quality, size, refs, estimateUsd, actualUsd, exact, status, usage, error`. Ek olarak `category, purpose, standard, prompt, promptChars, file` alanları da tutulur, böylece katalog defterden yeniden kurulabilir.
- Test ve özel kullanım için ortam değişkenleri: `TB_LEDGER_PATH` (defter yolu), `TB_OUTPUT_ROOT` (çıktı kökü; varsayılanı defterin klasörü), `TB_IMAGE_STUDIO`.
- Her ücretli koşunun sonunda `katalog.json` (`tb.refcatalog/1`) ve `KATALOG.md` yeniden üretilir. Yalnız başarılı ve dosyası mevcut öğeler girer; aynı öğenin son başarılı denemesi kullanılır. Plandaki `purpose` ve `standard` metinleri defterdekinin önüne geçer.

## Bilinen sınırlar

- Tavan yalnız **çağrı öncesi tahmine** uygulanır. Gerçek maliyet tahmini aşarsa (beklenmez, çünkü pay ×1.25 ve ×1.15) toplam tavanı en çok o farkla geçebilir. Koşucu bu durumda uyarı basar ve öğrenme sonraki tahminleri büyütür.
- Başarısız çağrının faturalanıp faturalanmadığı doğrulanmadı. Bu yüzden ihtiyatlı olarak tahmini düşülür. Anlık bakiye API'si yoktur; mutabakat OpenAI panosundan elle yapılır.
- `complexity` ve `input_fidelity` gönderilmez. `moderation` yalnız generate çağrısında gönderilir (Studio edit route'u ile aynı).
