# 05 — OpenAI-Image-Studio altyapısı ve görsel üretim maliyeti

Tarih: 2026-11-30 · Kapsam: salt okunur araştırma · Ücretli çağrı: YAPILMADI.
İncelenen depo: `C:/AvenoxBrain/Projects/OpenAI-Image-Studio` (son commit `ace8cc0 Add gpt-image-2.6 Flare and Sunburst models`).
Etiketler: **DOĞRULANDI** = dosyada/sayfada okundu veya yerelde (ücretsiz) çalıştırıldı; **VARSAYIM** = çıkarım, ölçülmedi.

---

## 0. Kısa sonuç

- Studio, Next.js 16 + `openai@7.15.0` ile yazılmış tek kullanıcılı bir yerel araç. CLI yok; ama iki HTTP route (`POST /api/generate` JSON, `POST /api/edit` multipart) UI olmadan `curl` ile çağrılabilir (dev sunucusu açıkken). **DOĞRULANDI**
- Başsız üretim için asıl önerim: route'ları değil, Studio'nun `src/lib/cost.ts` dosyasını ve aynı SDK'yı kullanan, **kendi defter (ledger) dosyasını tutan ve çağrı öncesi en kötü durum tahminiyle bütçe kapısı uygulayan** bağımsız bir Node betiği. `cost.ts` Node 24.14 ile doğrudan `import` edilebiliyor (yerelde test edildi, ücretsiz). **DOĞRULANDI**
- Güncel resmî fiyat (2026-11-30): gpt-image-2 / 2.5-flare / 2.5-sunburst / 2.6-flare / 2.6-sunburst hepsi aynı: metin girdi $5, görsel girdi $8, görsel çıktı $30 / 1M token. Studio'daki `cost.ts` sabitleri bu 2.x fiyatlarıyla birebir uyuşuyor. **DOĞRULANDI**
- Studio'nun kendi geçmişinden ölçülen, deterministik çıktı token sayıları: high 1024x1536/1536x1024 = 1372 token (~$0.041 çıktı), xhigh 1024x1536 = 2459 (~$0.074), low 1536x1024 = 158, low 1024x1024 = 196; tek referans görsel = 1536 (veya 1024) girdi token (~$0.012). **DOĞRULANDI (yerel usage kayıtları)**
- 7,50 USD tavanla önerilen plan: ~124 görsel (2 kalibrasyon + 40 taslak + 78 final high + 4 xhigh kahraman sheet), tahmini ~$5,4 harcama, ~$2 rezerv. **VARSAYIM (plan)**

---

## 1. Studio nasıl çalışır, başsız çağrı yolları

### 1.1 Çalıştırma — DOĞRULANDI
- `package.json` scripts: `dev` = `next dev`, `build`, `start`, `lint`. Test yok.
- README: `npm install` → `npm run dev` → `http://localhost:3000`. Anahtar `.env.local` içinde.
- `.env.local` yalnız bir anahtar adı tanımlıyor: **`OPENAI_API_KEY`** (değer okunmadı). `.gitignore` `.env*`, `/public/outputs/*`, `/data/history.json` dosyalarını hariç tutuyor.
- `OPENAI_ADMIN_KEY` tanımlı **değil** (yalnız `OPENAI_API_KEY` var).

### 1.2 API route'ları — DOĞRULANDI
| Route | Dosya | Gövde | Not |
|---|---|---|---|
| `POST /api/generate` | `src/app/api/generate/route.ts` | JSON: `prompt, model, quality, size, background, outputFormat, moderation, compression?` | `openai.images.generate(... n: 1)` satır 249-273. Doğrulama satır 155-247; `background`, `outputFormat`, `moderation` gönderilmezse 400 döner (varsayılanı yok). Boyut doğrulaması `isValidSize` satır 66-110 (16'nın katı, ≤3840 kenar, oran ≤3, 655 360–8 294 400 piksel). |
| `POST /api/edit` | `src/app/api/edit/route.ts` | multipart: `prompt, model, quality, size, background, outputFormat, compression?, image` (tek dosya) | `openai.images.edit(...)` satır 269-297. Tek referans (`formData.get("image")` satır 129-130), ≤25 MB (satır 152-163), png/jpeg/webp. **`size` doğrulanmıyor** (isValidSize çağrısı yok). `input_fidelity`, `mask`, çoklu görsel, `moderation`, `complexity` iletilmiyor. |
| `GET /api/history` | `src/app/api/history/route.ts` | — | `readHistory()` döner. |

Model beyaz listesi (her iki route, ör. `generate/route.ts` satır 18-23): `gpt-image-2.5-flare`, `gpt-image-2.5-sunburst`, `gpt-image-2.6-flare`, `gpt-image-2.6-sunburst`. Kalite listesi satır 25-32: `auto, low, medium, high, xhigh, max`.

UI tarafı fren: `src/app/page.tsx` satır 268-276 — yalnız `max` kalitede `window.confirm` soruyor (yorum: "$10 bakiye için küçük güvenlik freni"). Başka bütçe kontrolü yok; route'larda hiç yok.

Örnek başsız çağrı (dev sunucusu açıkken; ÇALIŞTIRILMADI):
```sh
curl -s localhost:3000/api/generate -H "content-type: application/json" \
  -d '{"prompt":"...","model":"gpt-image-2.5-flare","quality":"low","size":"1536x1024","background":"opaque","outputFormat":"png","moderation":"auto"}'
```
Dezavantaj: çıktılar Studio'nun `public/outputs` + `data/history.json`'una yazılır (100 kayıt sınırı), bütçe kapısı yok, çoklu referans/`complexity` yok, TempoBlade katalog alanları (asset id, kategori, view) yok.

### 1.3 Önerilen: bağımsız Node betiği (yeniden kullanılacak parçalar)
- **`calculateImageCost(usage, mode)`** — `src/lib/cost.ts` satır 30-91. Node 24.14'te tür ayıklama ile doğrudan import edilebiliyor:
  `import { calculateImageCost } from "file:///C:/AvenoxBrain/Projects/OpenAI-Image-Studio/src/lib/cost.ts";`
  Örnek usage ile `total = 0.059188` döndü (yalnız `MODULE_TYPELESS_PACKAGE_JSON` uyarısı). **DOĞRULANDI (ücretsiz yerel test)**
- **SDK**: Studio'nun `node_modules/openai` (v7.15.0) kullanılabilir; `images.generate` / `images.edit` aynı imzayla. `images.edit` SDK tipinde `image: Uploadable | Array<Uploadable>` — 16 görsele kadar referans (`node_modules/openai/resources/images.d.ts` ~satır 436-446). **DOĞRULANDI**
- `toFile` (edit route satır 257-267 kalıbı) referans dosyasını yüklemek için.
- `saveImage` / `addHistory` (`src/lib/image-store.ts`) **yeniden kullanmayın**: `process.cwd()` tabanlı yollar (satır 35-51) ve 100 kayıt kırpma (satır 142) TempoBlade kataloğuna uygun değil; kalıbı (geçici dosya + rename, satır 144-156) kopyalayın.
- Anahtar: `node --env-file=C:/AvenoxBrain/Projects/OpenAI-Image-Studio/.env.local script.mjs` ile süreç ortamına alınır; anahtar dosyaya/loga kopyalanmaz. (Node 24 `--env-file` destekler — VARSAYIM, bu oturumda denenmedi.)
- `complexity` alanı (resmî rehberde var, aşağıya bkz.) SDK 7.15.0 tiplerinde **yok**; `.mjs` içinde gövdeye ek alan olarak geçmek muhtemelen çalışır — **VARSAYIM**, ilk ücretli çağrıda doğrulanmalı.
- `gpt-image-2.6-*` SDK 7.15.0 `ImageModel` birleşiminde yok (satır 309), ama `(string & {})` kabul edildiği için gönderilebilir; Studio geçmişinde 15 başarılı 2.6-sunburst edit var. **DOĞRULANDI**

---

## 2. Kullanım/bakiye doğrulama

- **OpenAI Costs API**: `GET https://api.openai.com/v1/organization/costs` — referans örneği `Authorization: Bearer $OPENAI_ADMIN_KEY` kullanıyor; Admin API Keys dokümanına göre Admin anahtarlarını yalnız **Organization Owner** oluşturup kullanabilir. Kova genişliği yalnız `1d`. Usage API (`/organization/usage/images` vb.) de admin altında (`client.admin.organization.usage.images/costs`, SDK `node_modules/openai/resources/admin/organization/usage.d.ts` satır 65, 101; SDK `OPENAI_ADMIN_KEY` ortam değişkenini okur, `client.d.ts` satır 63). **DOĞRULANDI (doküman + SDK)**
  - Sonuç: Studio'daki standart proje anahtarı (`OPENAI_API_KEY`) ile Costs/Usage API **çalışmaz** (VARSAYIM: denemedim; dokümana göre admin anahtarı gerekli). Kalan kredi bakiyesini döndüren resmî bir uç nokta bulunamadı.
  - Costs API günlük kovalı ve gecikmeli olduğu için **çağrı başına anlık tavan uygulamaya uygun değil**; yalnız gün sonu mutabakatı için.
- **Studio yerel harcama kaydı**: Var ama sınırlı. Her başarılı çağrı `data/history.json`'a `usage` + `cost` ile yazılıyor (generate route satır 291-325, edit satır 315-353). Başarısız çağrılar kaydedilmiyor; 100 kayıt sınırı var; toplam/tavan hesabı yok. **DOĞRULANDI**
  - Mevcut içerik: 53 kayıt (2026-09-11 → 2026-11-25), `cost.total` toplamı **$1,717** (yerel tahmin, fatura değil). 100'ün altında olduğu için başarılı çağrıların tamamı. **DOĞRULANDI**
- Ek güvenlik katmanı: OpenAI panosunda proje bütçe/limit ayarı — işlevi (sert kesme mi, bildirim mi) bu araştırmada doğrulanmadı. **VARSAYIM**

## 3. Usage alanından gerçek maliyet formülü

Images API yanıtı (`result.usage`) örneği (Studio geçmişinden, 2.6-sunburst edit high 1536x1024):
`input_tokens 2684 {image_tokens 1536, text_tokens 1148}, output_tokens 1372 {image_tokens 1372, text_tokens 0}`.

Formül (2.x modelleri, Standard, Images API):
```
maliyet = text_in × 5e-6 + image_in × 8e-6 + image_out × 30e-6
        (+ cached_text × 1.25e-6 + cached_image × 2e-6 — Images API'de uygulanmaz)
Batch (yalnız destekleyen modeller): tüm oranlar ÷2
```
Örnek: 1148×5e-6 + 1536×8e-6 + 1372×30e-6 = 0.00574 + 0.01229 + 0.04116 = **$0.0592**.

`cost.ts` uyumu: sabitler satır 21-28 ($5/$8/$30) 2.x için doğru. Kısıtlar: `output_tokens` toplamını görsel fiyatıyla çarpar (çıktı metin token'ı ayrılmaz; gpt-image-1.5 için $10 metin çıktısı / $32 görsel çıktısı yanlış olur); cached ve Batch indirimi yok; edit'te `input_tokens_details` yoksa `exact:false` ve girdi 0 sayılır (AGENTS.md `cost-evidence-boundary` kuralı bunu korumayı şart koşuyor). Bütçe betiği için düzeltme: `exact:false` durumunda `input_tokens × 8e-6` (en kötü durum) yazın. **DOĞRULANDI (kod)**

## 4. Fiyat tablosu (resmî, 2026-11-30 erişim)

Kaynaklar:
- https://developers.openai.com/api/docs/pricing (platform.openai.com/docs/pricing buraya 301 yönlendiriyor)
- https://developers.openai.com/api/docs/models/gpt-image-2.5-flare.md
- https://developers.openai.com/api/docs/models/gpt-image-2.5-sunburst.md
- https://developers.openai.com/api/docs/models/gpt-image-2.6-sunburst.md
- https://developers.openai.com/api/docs/guides/image-generation (Cost and latency bölümü)

### 4.1 Token fiyatları ($ / 1M token) — DOĞRULANDI
| Model | Metin girdi | Metin cached | Görsel girdi | Görsel cached | Görsel çıktı | Batch |
|---|---|---|---|---|---|---|
| gpt-image-2.6-sunburst | 5.00 | 1.25 | 8.00 | 2.00 | 30.00 | sayfada 15.00 listeli; **model sayfası Batch "Not supported"** |
| gpt-image-2.6-flare | 5.00 | 1.25 | 8.00 | 2.00 | 30.00 | aynı çelişki (VARSAYIM: 2.6 Batch yok) |
| gpt-image-2.5-sunburst | 5.00 | 1.25 | 8.00 | 2.00 | 30.00 | 15.00 çıktı (model sayfası Batch destekli) |
| gpt-image-2.5-flare | 5.00 | 1.25 | 8.00 | 2.00 | 30.00 | 15.00 çıktı |
| gpt-image-2 | 5.00 | 1.25 | 8.00 | 2.00 | 30.00 | 15.00 |
| gpt-image-1.5 | 5.00 (+10 metin çıktı) | 1.25 | 8.00 | 2.00 | 32.00 | 16.00 |
| gpt-image-1-mini | 2.00 | 0.20 | 2.50 | 0.25 | 8.00 | 4.00 |

Not: gpt-image-1 2026-10-23'te kapatılmış (rehber). Studio yalnız 2.5/2.6 kullanıyor.

**Çelişkiler/belirsizlikler (DOĞRULANDI, sayfalar arası):**
1. Fiyat sayfası "GPT Image 2 ve 2.5 cached girdi yalnız Responses API ile" diyor; 2.5/2.6 model sayfaları Responses'u "Not supported" listeliyor. Pratikte Images API'de cached indirim yok say.
2. Fiyat sayfası 2.6 için Batch fiyatı veriyor; 2.6-sunburst model sayfası Batch'i desteklenmiyor gösteriyor.
3. 2.6 için rehber "billable tokens" ifadesini kullanıyor, tanımlamıyor. Studio geçmişinde 2.6-sunburst high 1536x1024 = 1372 çıktı token, 2.5-sunburst high ile aynı.
4. Resmî hesap makinesi 2.5 token tüketimini **tahmin etmiyor** (model sayfası). 2.5/2.6 için resmî kalite×boyut token tablosu **yok**.

### 4.2 Kalite × boyut başına çıktı token ve görsel başı USD
**Resmî tablo yalnız eski modeller için** (rehber; 1024² / 1024x1536 / 1536x1024): low 272/408/400, medium 1056/1584/1568, high 4160/6240/6208 token. Resmî görsel başı USD (yalnız çıktı): gpt-image-2 low $0.006/0.005/0.005, medium $0.053/0.041/0.041, high $0.211/0.165/0.165; gpt-image-1.5 high $0.133/0.2/0.2; 1-mini high $0.036/0.052/0.052. **DOĞRULANDI**

**2.5/2.6 için Studio'nun kendi usage kayıtlarından ölçülen (her konfigde sabit/deterministik):** **DOĞRULANDI (yerel `data/history.json`, 53 kayıt)**
| Model | Kalite | Boyut | n | Çıktı token | Çıktı $ | Tipik toplam (generate) | Tipik toplam (edit, 1 ref) |
|---|---|---|---|---|---|---|---|
| 2.5-flare | low | 1024x1024 | 1+1 | 196 | 0.0059 | $0.006 (20 tok prompt) | $0.0142 |
| 2.5-flare | low | 1536x1024 | 30 | 158 | 0.0047 | $0.010–0.0106 (~1100 tok prompt) | — |
| 2.5-sunburst | high | 1024x1536 | 1 | 1372 | 0.0412 | ~$0.047 (VARSAYIM) | $0.0616 |
| 2.6-sunburst | high | 1536x1024 | 15 | 1372 | 0.0412 | ~$0.047 (VARSAYIM) | $0.059–0.0597 |
| 2.5-sunburst | xhigh | 1024x1536 | 2+3 | 2459 | 0.0738 | $0.0818–0.082 | $0.0919–0.0924 |
| herhangi | medium | — | 0 | **ölçüm yok** | — | VARSAYIM: low ile high arası (≤$0.047) | — |
| herhangi | max | — | 0 | **ölçüm yok** | — | VARSAYIM: xhigh'tan pahalı; yasakla | — |
| herhangi | high | 1024x1024 | 0 | **ölçüm yok** | — | VARSAYIM: ≤1372 token | — |

Diğer maliyet notları (rehber, DOĞRULANDI): `partial_images` her biri +100 çıktı token (stream kullanmayın); `complexity` (`low|medium|high`, varsayılan `high`, Sunburst ve Flare) "ayrı ücreti yok" ama gecikmeyi artırabilir; Sunburst "editing precision", Flare "fast everyday generation" için öneriliyor. Varsayılan hız sınırı Build kademesi: 250 000 TPM, **20 görsel/dk** (2.5 model sayfaları).

### 4.3 Referans görsel (edit) girdi maliyeti
- Görsel girdi $8/1M. Studio kayıtlarında tek referans **1536 token** (1024x1536 / 1536x1024 çıktılı edit'ler) ve **1024 token** (1024x1024 çıktılı edit) — yani ~**$0.0082–0.0123 / referans**. Referans dosyalarının boyutu kayıtta yok; token'ın çıktı boyutuna mı girdi boyutuna mı bağlı olduğu belirsiz. **DOĞRULANDI (sayılar) / VARSAYIM (kural)**
- `input_fidelity`: SDK açıklaması "gpt-image-1, gpt-image-1.5 ve sonrası; 1-mini değil; high|low, varsayılan low" diyor (`images.d.ts` satır ~466-472). Rehber gpt-image-2 için "parametreyi atlayın, tüm girdiler otomatik yüksek doğrulukla işlenir, girdi token'ı artabilir" diyor; 2.5/2.6 için parametreden hiç söz etmiyor. Studio bu parametreyi hiç göndermiyor. VARSAYIM: 2.5/2.6 de gpt-image-2 gibi sabit yüksek doğruluk; gözlenen 1536 token zaten bu durumu yansıtıyor; ek ücret kalemi yok.
- Çoklu referans: SDK 16 görsele kadar kabul ediyor; her ek referans ~+$0.012 (VARSAYIM, doğrusal).
- Art Bible referansları (`Docs/ArtBible/AstralFracture/01..07_*.png`) 1672x941, ~2.5 MB; 25 MB route sınırının altında. **DOĞRULANDI**

## 5. 7,50 USD tavan için önerilen üretim planı

Model seçimi:
- **Taslak/keşif**: `gpt-image-2.5-flare`, `low`, `1536x1024`, generate (~$0.011). Kompozisyon ve fikir eleme için.
- **Final**: `gpt-image-2.6-sunburst` (veya 2.5-sunburst), `high`, `1536x1024` / `1024x1536`, **edit modu, 1 stil referansı** (ör. `01_concept_obsidian.png`) → ~$0.062. Sunburst düzenleme hassasiyeti için önerilen model; stil kilidi referansla sağlanır.
- **xhigh** yalnız kahraman karakter sheet'i için (~$0.092). **`max` ve `auto` (kalite/boyut) yasak** (token öngörülemez).
- Batch alternatifi: 2.5-sunburst Batch ile çıktı yarı fiyat (~$0.03/final) ama asenkron ve edits uç noktasının Batch'te multipart referansla çalışıp çalışmadığı doğrulanmadı — **VARSAYIM**; ilk sürümde kullanmayın.

| # | Kategori | Model/kalite/boyut | Adet | Birim | Toplam |
|---|---|---|---|---|---|
| 0 | Kalibrasyon: medium 1536x1024 + high 1024x1024 ölçümü | 2.6-sunburst generate | 2 | ≤0.05 | 0.10 |
| 1 | Keşif taslakları (tüm kategoriler) | 2.5-flare low 1536x1024 | 40 | 0.011 | 0.44 |
| 2 | Karakter ön/yan/arka sheet (oyuncu + 3 ana düşman), tek görselde 3 görünüm | 2.6-sunburst high 1536x1024 edit | 8 (4×2 deneme) | 0.062 | 0.50 |
| 2b | Kahraman sheet son geçiş | 2.6-sunburst xhigh 1024x1536 edit | 4 | 0.092 | 0.37 |
| 3 | Silah turnaround (6 silah) | high 1536x1024 edit | 12 | 0.062 | 0.74 |
| 4 | Düşman silüet panosu (3 aile + 1 boss) | high 1536x1024 generate | 4 | 0.048 | 0.19 |
| 5 | Materyal panosu (obsidyen, koyu metal, kristal, astral kumaş, glitch emissive) | high 1024x1024 edit | 10 | ≤0.062 | 0.62 |
| 6 | Modüler mimari kit (duvar/zemin/kemer/sütun/kırık parça/kapı) | high 1536x1024 edit | 12 | 0.062 | 0.74 |
| 7 | Tutuş / key pose panoları | high 1024x1536 edit | 12 | 0.062 | 0.74 |
| 8 | VFX panosu (vuruş, glitch, astral iz, ölüm) | high 1536x1024 edit | 8 | 0.062 | 0.50 |
| 9 | Form/nadirlik varyasyonu (turnaround'ı referans alarak 4 silah) | high 1536x1024 edit | 8 | 0.062 | 0.50 |
| | **Toplam** | | **124** | | **≈ $5.44** |
| | Rezerv (yeniden deneme, ikinci referans, beklenmeyen token) | | | | **≈ $2.06 (%27)** |

Referans görsel ek maliyeti: generate yerine 1-ref edit ≈ +$0.012/görsel (78 final için ≈ +$0.94, tabloya dahil). 2 referans kullanılırsa ≈ +$0.012 daha/görsel (78 final → +$0.94; rezervin yarısı). Uzun prompt (>1100 token) her 1000 token için +$0.005.

### 5.1 Kesin bütçe kapısı (betik tasarımı)
1. Ledger: `ledger.jsonl` (TempoBlade tarafında), her satır: zaman, istek kimliği, konfig, `usage`, `cost`, `estimated_worst`, durum. Başlangıçta `spent = Σ cost` (veya usage yoksa `estimated_worst`).
2. Çağrı öncesi en kötü durum: `est = (prompt_char/3 × 1.2) × 5e-6 + n_ref × 1536 × 8e-6 + OUT[model][quality][size] × 1.15 × 30e-6`. `OUT` tablosu yalnız ölçülmüş konfigleri içerir; ölçülmemiş konfig → reddet (önce kalibrasyon).
3. `if spent + est > 7.50 - güvenlik_payı(0.25) → DUR`. Aynı anda tek çağrı (paralellik 1), `n: 1`, stream yok, `partial_images` yok.
4. Çağrı sonrası gerçek `usage` → `calculateImageCost` ile yaz; `usage` yoksa veya `exact:false` ise en kötü durumu yaz.
5. Hata/timeout durumunda da `est`'i "belirsiz harcama" olarak düş (başarısız çağrının faturalanıp faturalanmadığı doğrulanmadı — VARSAYIM, ihtiyatlı yol).
6. Gün sonu: Organization Owner admin anahtarı verirse `/v1/organization/costs` ile mutabakat; yoksa OpenAI panosundan manuel kontrol.

## 6. Çıktı yerleri ve katalog meta verisi (Studio) — DOĞRULANDI
- Görseller: `<cwd>/public/outputs/<ISO-zaman>-<mode>-<uuid8>.<png|jpg|webp>` (`src/lib/image-store.ts` `saveImage` satır 73-108; dosya adı satır 89-90; URL `/outputs/<ad>`). Şu an 53 dosya, 113 MB.
- Meta veri: `<cwd>/data/history.json`, en yeni başta, 100 kayıt sınırı (satır 138-142), geçici dosya + `rename` (satır 144-156). Eski görsel dosyaları silinmiyor.
- `HistoryEntry` alanları (satır 5-33): `id, createdAt, mode ("generate"|"edit"), model, quality, size, background, outputFormat, moderation (edit'te "n/a"), prompt, imageUrl, referenceName?, cost? {total, textInput, imageInput, imageOutput, exact} | null, usage?` (ham OpenAI usage).
- TempoBlade kataloğu için eksik alanlar (öneri): `assetId`, `category` (sheet/turnaround/silhouette/material/kit/pose/vfx/variant), `view` (front/side/back/¾), `rarity/form`, `referenceFiles[]` + SHA-256, `promptTemplateId`, `artBibleVersion`, `seed` yok (API seed sunmuyor — VARSAYIM), `approved/rejected`, `targetUnityPath`.

## 7. Riskler ve açık sorular
- 2.5/2.6 için medium, 1024x1024 high, max token sayıları ölçülmedi; kalibrasyon çağrısı gerekir.
- 2.6 Batch desteği ve cached-input kuralı sayfalar arasında çelişkili.
- Costs API admin anahtarı ister; anlık bakiye API'si yok → yerel ledger tek sert kapı.
- `complexity` alanı SDK tiplerinde yok; gönderim davranışı ilk çağrıda doğrulanmalı.
- `images.d.ts` 2.6'yı listelemiyor; model kimliği değişirse betik model beyaz listesini güncel tutmalı.
- Route'larda kimlik doğrulama yok; dev sunucusunu ağa açmayın (README).
- Görsel tutarlılık (aynı karakterin üç görünümü) rehberde bilinen bir sınır; 3 görünümü tek görselde istemek ve referansla kilitlemek bu riski azaltır ama garanti etmez.
