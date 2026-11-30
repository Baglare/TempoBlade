#!/usr/bin/env node
// TempoBlade Astral Fracture referans görsel koşucusu (tb-imagegen).
// Bütçe kapısı: her ücretli çağrıdan ÖNCE en kötü durum tahmini deftere "reserved"
// olarak yazılır; committed + tahmin > tavan ise çağrı yapılmaz.
// --pay verilmeden hiçbir ağ çağrısı yapılmaz, SDK bile yüklenmez.
// Tüm para hesapları tamsayı mikro-USD (1e-6 USD) ile yapılır.

import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath, pathToFileURL } from "node:url";

// ---------------------------------------------------------------------------
// Sabitler
// ---------------------------------------------------------------------------

export const HARD_CEILING_USD = 7.5;
export const HARD_CEILING_MICRO = 7_500_000;

// mikro-USD / token (2.x Images API, Standard): $5 / $8 / $30 per 1M token
export const PRICE_MICRO = Object.freeze({ textIn: 5, imageIn: 8, imageOut: 30 });

// Fiyatı doğrulanmış modeller (rapor 05 bölüm 4.1). Studio beyaz listesiyle KESİŞİMİ izinlidir.
export const PRICED_MODELS = Object.freeze({
  "gpt-image-2.5-flare": PRICE_MICRO,
  "gpt-image-2.5-sunburst": PRICE_MICRO,
  "gpt-image-2.6-flare": PRICE_MICRO,
  "gpt-image-2.6-sunburst": PRICE_MICRO,
});

export const ALLOWED_QUALITIES = Object.freeze(["low", "medium", "high", "xhigh"]);
export const FORBIDDEN_QUALITIES = Object.freeze(["max", "auto"]);
export const ALLOWED_BACKGROUNDS = Object.freeze(["auto", "opaque", "transparent"]);
export const ALLOWED_MODERATIONS = Object.freeze(["auto", "low"]);
export const ALLOWED_FORMATS = Object.freeze(["png"]);
export const MAX_REFS = 4;
export const MAX_PROMPT_CHARS = 32000;
export const MAX_REF_BYTES = 25 * 1024 * 1024;

// Ölçülmüş çıktı token'ları (rapor 05, Studio usage kayıtları). Anahtar: aile|kalite|boyut
export const MEASURED_OUT_TOKENS = Object.freeze({
  "flare|low|1024x1024": 196,
  "flare|low|1536x1024": 158,
  "sunburst|high|1024x1536": 1372,
  "sunburst|high|1536x1024": 1372,
  "sunburst|xhigh|1024x1536": 2459,
});
// Eski resmî tablonun kalite başına üst sınırı (≤1536x1024 boyutlar için)
export const FALLBACK_OUT_TOKENS = Object.freeze({
  low: 420, medium: 1600, high: 6300, xhigh: 12000, max: 24000,
});
export const FALLBACK_BASE_PIXELS = 1536 * 1024;
export const TABLE_SAFETY = 1.25;
export const OBSERVED_SAFETY = 1.15;
export const REF_IMAGE_TOKENS = 1700;
export const TEXT_OVERHEAD_TOKENS = 200;
export const REQUEST_TIMEOUT_MS = 180_000;

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const TEMPOBLADE_ROOT = path.resolve(SCRIPT_DIR, "..", "..", "..");
export const DEFAULT_REF_ROOT = path.join(
  TEMPOBLADE_ROOT, "Docs", "ArtBible", "AstralFracture", "referanslar");
export const DEFAULT_STUDIO = "C:/AvenoxBrain/Projects/OpenAI-Image-Studio";

export function resolvePaths(env = process.env) {
  const ledgerPath = path.resolve(env.TB_LEDGER_PATH || path.join(DEFAULT_REF_ROOT, "ledger.json"));
  const outRoot = path.resolve(env.TB_OUTPUT_ROOT || path.dirname(ledgerPath));
  const studioRoot = path.resolve(env.TB_IMAGE_STUDIO || DEFAULT_STUDIO);
  return { ledgerPath, outRoot, studioRoot };
}

// ---------------------------------------------------------------------------
// Para yardımcıları (saf)
// ---------------------------------------------------------------------------

export const microToUsd = (m) => m / 1e6;
export const usdToMicro = (usd) => Math.round(Number(usd) * 1e6);
export const fmtUsd = (m) => "$" + (m / 1e6).toFixed(4);

// ---------------------------------------------------------------------------
// Model beyaz listesi (Studio kaynağından)
// ---------------------------------------------------------------------------

export function parseModelWhitelist(source) {
  const m = /const\s+models\s*=\s*\[([\s\S]*?)\]\s*as\s+const/.exec(source || "");
  if (!m) return [];
  return [...m[1].matchAll(/["']([^"']+)["']/g)].map((x) => x[1]);
}

// generate ve edit route'larının kesişimi ∩ fiyatı bilinen modeller. Okunamazsa boş (hepsi reddedilir).
export function loadAllowedModels(studioRoot) {
  try {
    const gen = parseModelWhitelist(fs.readFileSync(path.join(studioRoot, "src/app/api/generate/route.ts"), "utf8"));
    const edit = parseModelWhitelist(fs.readFileSync(path.join(studioRoot, "src/app/api/edit/route.ts"), "utf8"));
    return gen.filter((x) => edit.includes(x) && Object.hasOwn(PRICED_MODELS, x));
  } catch {
    return [];
  }
}

// ---------------------------------------------------------------------------
// Doğrulama (saf)
// ---------------------------------------------------------------------------

// Studio generate/route.ts isValidSize ile aynı kurallar; "auto" REDDEDİLİR.
export function isValidSize(size) {
  const m = /^(\d+)x(\d+)$/.exec(String(size));
  if (!m) return false;
  const w = Number(m[1]), h = Number(m[2]);
  if (w % 16 !== 0 || h % 16 !== 0) return false;
  if (w > 3840 || h > 3840) return false;
  const ratio = Math.max(w, h) / Math.min(w, h);
  const px = w * h;
  return ratio <= 3 && px >= 655_360 && px <= 8_294_400;
}

const SLUG = /^[a-z0-9][a-z0-9-]{0,79}$/;

// Tek öğenin istek yapılandırmasını doğrular. Hata listesi döner (boşsa geçerli).
export function validateRequestConfig(cfg, allowedModels) {
  const errs = [];
  if (!allowedModels.includes(cfg.model)) {
    errs.push(`model "${cfg.model}" izinli değil (maliyeti doğrulanamayan işlem yapılmaz; izinli: ${allowedModels.join(", ") || "yok"})`);
  }
  if (FORBIDDEN_QUALITIES.includes(cfg.quality)) {
    errs.push(`quality "${cfg.quality}" reddedildi (maliyeti öngörülemez)`);
  } else if (!ALLOWED_QUALITIES.includes(cfg.quality)) {
    errs.push(`quality "${cfg.quality}" bilinmiyor`);
  }
  if (!isValidSize(cfg.size)) errs.push(`size "${cfg.size}" geçersiz ("auto" yasak; 16'nın katı, ≤3840, oran ≤3, 655360–8294400 piksel)`);
  if (!ALLOWED_FORMATS.includes(cfg.outputFormat)) errs.push(`outputFormat "${cfg.outputFormat}" desteklenmiyor (yalnız png)`);
  if (!ALLOWED_BACKGROUNDS.includes(cfg.background)) errs.push(`background "${cfg.background}" geçersiz`);
  if (!ALLOWED_MODERATIONS.includes(cfg.moderation)) errs.push(`moderation "${cfg.moderation}" geçersiz`);
  if (typeof cfg.prompt !== "string" || !cfg.prompt.trim()) errs.push("prompt boş");
  else if (cfg.prompt.length > MAX_PROMPT_CHARS) errs.push(`prompt ${MAX_PROMPT_CHARS} karakteri aşıyor`);
  if (!Number.isInteger(cfg.refCount) || cfg.refCount < 0 || cfg.refCount > MAX_REFS) errs.push(`refs 0-${MAX_REFS} olmalı`);
  return errs;
}

// Tavanı çözer: plan ≤ 7.50 olmalı; defterdeki tavan da hesaba katılır (en küçük olan geçerli).
export function resolveCeilingMicro(planCeilingUsd, ledgerCeilingUsd) {
  const p = Number(planCeilingUsd);
  if (!Number.isFinite(p) || p <= 0) throw new Error("plan ceilingUsd pozitif sayı olmalı");
  const pm = usdToMicro(p);
  if (pm > HARD_CEILING_MICRO) throw new Error(`plan ceilingUsd ${p} sabit üst sınırı ${HARD_CEILING_USD} aşıyor; reddedildi`);
  let c = pm;
  if (ledgerCeilingUsd != null) {
    const lm = usdToMicro(ledgerCeilingUsd);
    if (!Number.isFinite(lm) || lm <= 0) throw new Error("defter ceilingUsd geçersiz");
    if (lm > HARD_CEILING_MICRO) throw new Error(`defter ceilingUsd ${ledgerCeilingUsd} sabit üst sınırı aşıyor; reddedildi`);
    c = Math.min(c, lm);
  }
  return Math.min(c, HARD_CEILING_MICRO);
}

// Planı doğrular ve öğeleri bağımlılık sırasına koyar.
// Dönüş: { ceilingUsd, items: [normalize öğe], errors: [] }
export function normalizePlan(plan, { planDir, allowedModels }) {
  const errors = [];
  if (!plan || typeof plan !== "object" || !Array.isArray(plan.items)) {
    return { items: [], errors: ["plan.items dizi olmalı"] };
  }
  try { resolveCeilingMicro(plan.ceilingUsd, null); } catch (e) { errors.push(e.message); }
  const d = plan.defaults || {};
  const ids = new Set();
  const items = [];
  for (const [i, raw] of plan.items.entries()) {
    const where = `items[${i}]${raw && raw.id ? ` (${raw.id})` : ""}`;
    if (!raw || typeof raw !== "object") { errors.push(`${where}: nesne değil`); continue; }
    if (!SLUG.test(String(raw.id))) { errors.push(`${where}: id küçük harf/rakam/tire olmalı`); continue; }
    if (ids.has(raw.id)) { errors.push(`${where}: yinelenen id`); continue; }
    ids.add(raw.id);
    if (!SLUG.test(String(raw.category))) errors.push(`${where}: category küçük harf/rakam/tire olmalı`);
    const refsIn = raw.refs == null ? [] : raw.refs;
    if (!Array.isArray(refsIn)) { errors.push(`${where}: refs dizi olmalı`); continue; }
    const deps = new Set(Array.isArray(raw.dependsOn) ? raw.dependsOn : []);
    if (raw.dependsOn != null && !Array.isArray(raw.dependsOn)) errors.push(`${where}: dependsOn dizi olmalı`);
    const refs = refsIn.map((r) => {
      if (typeof r !== "string" || !r) { errors.push(`${where}: geçersiz ref`); return null; }
      if (r.startsWith("@")) { deps.add(r.slice(1)); return { kind: "item", id: r.slice(1), raw: r }; }
      return { kind: "file", path: path.resolve(planDir, r), raw: r };
    }).filter(Boolean);
    const item = {
      id: raw.id,
      category: raw.category,
      purpose: raw.purpose ?? "",
      standard: raw.standard ?? "",
      prompt: raw.prompt,
      model: raw.model ?? d.model,
      quality: raw.quality ?? d.quality,
      size: raw.size ?? d.size,
      outputFormat: raw.outputFormat ?? d.outputFormat ?? "png",
      background: raw.background ?? d.background ?? "auto",
      moderation: raw.moderation ?? d.moderation ?? "auto",
      refs,
      dependsOn: [...deps],
    };
    for (const e of validateRequestConfig({ ...item, refCount: refs.length }, allowedModels)) errors.push(`${where}: ${e}`);
    for (const r of refs) {
      if (r.kind !== "file") continue;
      if (!/\.(png|jpe?g|webp)$/i.test(r.path)) { errors.push(`${where}: ref ${r.raw} png/jpeg/webp değil`); continue; }
      let st = null;
      try { st = fs.statSync(r.path); } catch { /* yok */ }
      if (!st || !st.isFile()) errors.push(`${where}: ref bulunamadı: ${r.raw}`);
      else if (st.size > MAX_REF_BYTES) errors.push(`${where}: ref 25 MB'ı aşıyor: ${r.raw}`);
    }
    items.push(item);
  }
  const byId = new Map(items.map((x) => [x.id, x]));
  for (const it of items) {
    for (const dep of it.dependsOn) {
      if (!byId.has(dep)) errors.push(`${it.id}: bilinmeyen bağımlılık "${dep}"`);
      if (dep === it.id) errors.push(`${it.id}: kendine bağımlı`);
    }
  }
  // Topolojik sıra (plan sırasını koruyarak); döngü hatası
  const order = [];
  const state = new Map();
  const visit = (it, stack) => {
    const s = state.get(it.id);
    if (s === 2) return;
    if (s === 1) { errors.push(`bağımlılık döngüsü: ${[...stack, it.id].join(" -> ")}`); return; }
    state.set(it.id, 1);
    for (const dep of it.dependsOn) if (byId.has(dep)) visit(byId.get(dep), [...stack, it.id]);
    state.set(it.id, 2);
    order.push(it);
  };
  for (const it of items) visit(it, []);
  return { ceilingUsd: plan.ceilingUsd, items: order, errors };
}

// ---------------------------------------------------------------------------
// Tahmin ve öğrenme (saf)
// ---------------------------------------------------------------------------

export const modelFamily = (model) =>
  /sunburst/.test(model) ? "sunburst" : /flare/.test(model) ? "flare" : "other";

export const obsKey = (model, quality, size, refCount) => `${model}|${quality}|${size}|${refCount}`;

// Defterdeki "ok" kayıtlardan gözlemleri çıkarır.
export function learnObservations(entries) {
  const out = new Map();
  let perRefImageMax = 0;
  let textRatioMax = 0;
  for (const e of entries || []) {
    if (e.status !== "ok" || !e.usage || typeof e.usage !== "object") continue;
    const refCount = Array.isArray(e.refs) ? e.refs.length : 0;
    const ot = e.usage.output_tokens;
    if (Number.isFinite(ot) && ot > 0) {
      const k = obsKey(e.model, e.quality, e.size, refCount);
      out.set(k, Math.max(out.get(k) || 0, ot));
    }
    const det = e.usage.input_tokens_details;
    if (det && typeof det === "object") {
      if (refCount > 0 && Number.isFinite(det.image_tokens)) {
        perRefImageMax = Math.max(perRefImageMax, det.image_tokens / refCount);
      }
      if (Number.isFinite(det.text_tokens) && Number(e.promptChars) > 0) {
        textRatioMax = Math.max(textRatioMax, det.text_tokens / Number(e.promptChars));
      }
    }
  }
  return { out, perRefImageMax, textRatioMax };
}

// En kötü durum tahmini. cfg: {model, quality, size, promptChars, refCount}
export function estimateWorstCase(cfg, obs = learnObservations([])) {
  const price = PRICED_MODELS[cfg.model];
  if (!price) throw new Error(`model "${cfg.model}" için fiyat yok; maliyeti doğrulanamayan işlem yapılmaz`);
  if (!ALLOWED_QUALITIES.includes(cfg.quality)) throw new Error(`quality "${cfg.quality}" reddedildi`);
  if (!isValidSize(cfg.size)) throw new Error(`size "${cfg.size}" geçersiz`);

  const k = obsKey(cfg.model, cfg.quality, cfg.size, cfg.refCount);
  let outTokens, outSource;
  if (obs.out.has(k)) {
    outTokens = Math.ceil(obs.out.get(k) * OBSERVED_SAFETY);
    outSource = `gözlem ${obs.out.get(k)}×${OBSERVED_SAFETY}`;
  } else {
    const mk = `${modelFamily(cfg.model)}|${cfg.quality}|${cfg.size}`;
    if (Object.hasOwn(MEASURED_OUT_TOKENS, mk)) {
      outTokens = Math.ceil(MEASURED_OUT_TOKENS[mk] * TABLE_SAFETY);
      outSource = `ölçüm ${MEASURED_OUT_TOKENS[mk]}×${TABLE_SAFETY}`;
    } else {
      const [w, h] = cfg.size.split("x").map(Number);
      const scale = Math.max(1, (w * h) / FALLBACK_BASE_PIXELS);
      outTokens = Math.ceil(FALLBACK_OUT_TOKENS[cfg.quality] * scale * TABLE_SAFETY);
      outSource = `resmî üst sınır ${FALLBACK_OUT_TOKENS[cfg.quality]}${scale > 1 ? `×${scale.toFixed(3)}(piksel)` : ""}×${TABLE_SAFETY}`;
    }
  }
  const chars = Math.max(0, Number(cfg.promptChars) || 0);
  let textTokens = Math.ceil(chars / 3) + TEXT_OVERHEAD_TOKENS;
  if (obs.textRatioMax > 0) {
    textTokens = Math.max(textTokens, Math.ceil(chars * obs.textRatioMax * OBSERVED_SAFETY) + TEXT_OVERHEAD_TOKENS);
  }
  const perRef = Math.max(REF_IMAGE_TOKENS, Math.ceil(obs.perRefImageMax * OBSERVED_SAFETY));
  const imageInTokens = cfg.refCount * perRef;
  const micro = textTokens * price.textIn + imageInTokens * price.imageIn + outTokens * price.imageOut;
  return { micro, usd: microToUsd(micro), textTokens, imageInTokens, outTokens, outSource };
}

// Bütçeye bağlanmış tutar: gerçek maliyeti bilinenler + gerçek maliyeti bilinmeyen reserved/failed tahminleri.
export function committedMicro(entries) {
  let sum = 0;
  for (const e of entries || []) {
    if (e.actualUsd != null) sum += usdToMicro(e.actualUsd);
    else if (e.status === "reserved" || e.status === "failed") sum += usdToMicro(e.estimateUsd);
  }
  return sum;
}

// Kapı: committed + tahmin ≤ tavan ise geçer (tam sınır geçer).
export function gateCheck(entries, ceilingMicro, estimateMicroValue) {
  const committed = committedMicro(entries);
  const after = committed + estimateMicroValue;
  return {
    allowed: Number.isInteger(estimateMicroValue) && estimateMicroValue > 0 && after <= ceilingMicro,
    committed, after, ceiling: ceilingMicro, remaining: ceilingMicro - committed,
  };
}

// Gerçek maliyet: usage'dan. Ayrıntı yoksa tüm girdi görsel fiyatından, exact=false, max(hesap, tahmin).
export function computeActual(usage, estimateMicroValue, price = PRICE_MICRO) {
  if (!usage || typeof usage !== "object") return { micro: estimateMicroValue, exact: false };
  const out = usage.output_tokens;
  const input = Number.isFinite(usage.input_tokens) ? usage.input_tokens : null;
  const det = usage.input_tokens_details;
  let micro = 0;
  let exact = true;
  if (!Number.isFinite(out)) exact = false; else micro += out * price.imageOut;
  if (det && typeof det === "object" && Number.isFinite(det.text_tokens) && Number.isFinite(det.image_tokens)) {
    micro += det.text_tokens * price.textIn + det.image_tokens * price.imageIn;
    const rest = input != null ? input - det.text_tokens - det.image_tokens : 0;
    if (rest > 0) { micro += rest * price.imageIn; exact = false; }
  } else {
    exact = false;
    if (input != null) micro += input * price.imageIn;
  }
  if (!exact) micro = Math.max(micro, estimateMicroValue);
  return { micro, exact };
}

// ---------------------------------------------------------------------------
// Defter G/Ç
// ---------------------------------------------------------------------------

function sleepSync(ms) { Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms); }

export function atomicWrite(file, data) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const tmp = `${file}.${process.pid}.${Date.now()}.tmp`;
  const fd = fs.openSync(tmp, "w");
  try { fs.writeSync(fd, data); fs.fsyncSync(fd); } finally { fs.closeSync(fd); }
  for (let i = 0; ; i++) {
    try { fs.renameSync(tmp, file); return; } catch (e) {
      if (i >= 5) { try { fs.unlinkSync(tmp); } catch { /* */ } throw e; }
      sleepSync(100);
    }
  }
}

// Defter yoksa null; bozuksa HATA (asla boş defter sayılmaz).
export function readLedger(ledgerPath) {
  let text;
  try { text = fs.readFileSync(ledgerPath, "utf8"); } catch (e) {
    if (e.code === "ENOENT") return null;
    throw e;
  }
  let data;
  try { data = JSON.parse(text); } catch {
    throw new Error(`defter okunamadı (bozuk JSON): ${ledgerPath}. Elle inceleyin; koşucu bozuk defterle çalışmaz.`);
  }
  if (!data || data.schema !== "tb.ledger/1" || !Array.isArray(data.entries)) {
    throw new Error(`defter şeması tb.ledger/1 değil: ${ledgerPath}`);
  }
  return data;
}

export function writeLedger(ledgerPath, ledger) {
  atomicWrite(ledgerPath, JSON.stringify(ledger, null, 2) + "\n");
}

export function acquireLock(ledgerPath) {
  const lock = ledgerPath + ".lock";
  fs.mkdirSync(path.dirname(lock), { recursive: true });
  let fd;
  try { fd = fs.openSync(lock, "wx"); } catch (e) {
    if (e.code === "EEXIST") throw new Error(`başka bir koşu açık görünüyor (kilit: ${lock}). Başka süreç yoksa kilidi elle silin.`);
    throw e;
  }
  fs.writeSync(fd, JSON.stringify({ pid: process.pid, at: new Date().toISOString() }));
  fs.closeSync(fd);
  return () => { try { fs.unlinkSync(lock); } catch { /* */ } };
}

// ---------------------------------------------------------------------------
// Durum ve seçim (saf)
// ---------------------------------------------------------------------------

export const itemFile = (outRoot, item) => path.join(outRoot, item.category, `${item.id}.png`);

export function lastEntry(entries, id) {
  const list = (entries || []).filter((e) => e.id === id && e.status !== "blocked");
  return list.length ? list[list.length - 1] : null;
}

export function nextAttempt(entries, id) {
  return (entries || []).filter((e) => e.id === id).reduce((m, e) => Math.max(m, e.attempt || 0), 0) + 1;
}

export function isProduced(entries, item, outRoot) {
  const l = lastEntry(entries, item.id);
  return !!l && l.status === "ok" && fs.existsSync(l.file || itemFile(outRoot, item));
}

export function selectItems(items, { only, category, limit } = {}) {
  let sel = items;
  if (only && only.length) {
    const unknown = only.filter((id) => !items.some((x) => x.id === id));
    if (unknown.length) throw new Error(`--only içinde planda olmayan id: ${unknown.join(", ")}`);
    sel = sel.filter((x) => only.includes(x.id));
  }
  if (category) sel = sel.filter((x) => x.category === category);
  return { selected: sel, limit: limit == null ? Infinity : limit };
}

// Öğe için atlama nedeni (yoksa null).
export function skipReason(entries, item, outRoot, { force, only }) {
  if (force) return null;
  const l = lastEntry(entries, item.id);
  if (!l) return null;
  if (l.status === "ok" && fs.existsSync(l.file || itemFile(outRoot, item))) return "zaten üretildi (--force ile yeniden)";
  if (l.status === "reserved") return `yarım kalmış "reserved" kayıt var (attempt ${l.attempt}); faturalanmış olabilir. reconcile ile inceleyin; bilerek yeniden üretmek için --force`;
  if (l.status === "failed" && !(only && only.includes(item.id))) return `önceki deneme başarısız (attempt ${l.attempt}); yeniden denemek ana ajanın kararı: --only ${item.id}`;
  return null;
}

// ---------------------------------------------------------------------------
// Katalog
// ---------------------------------------------------------------------------

export function buildCatalog(ledger, planItems = []) {
  const planById = new Map(planItems.map((x) => [x.id, x]));
  const latest = new Map();
  for (const e of ledger?.entries || []) {
    if (e.status === "ok" && e.file && fs.existsSync(e.file)) latest.set(e.id, e);
  }
  // Son başarılı kayıt, ama defterde sonrasında daha yeni başarısız deneme olsa bile dosya geçerli kalır.
  return [...latest.values()].map((e) => {
    const p = planById.get(e.id) || {};
    return {
      id: e.id,
      category: e.category,
      purpose: p.purpose ?? e.purpose ?? "",
      standard: p.standard ?? e.standard ?? "",
      prompt: e.prompt,
      model: e.model, quality: e.quality, size: e.size,
      refs: e.refs,
      file: e.file,
      createdAt: e.at,
      costUsd: e.actualUsd,
      exact: e.exact,
      usage: e.usage,
    };
  }).sort((a, b) => (a.category + a.id).localeCompare(b.category + b.id));
}

const mdCell = (s) => String(s ?? "").replace(/\|/g, "\\|").replace(/\r?\n/g, " ");
const htmlEsc = (s) => String(s ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

export function renderCatalogMd(items, outRoot, ledger) {
  const total = items.reduce((s, x) => s + usdToMicro(x.costUsd || 0), 0);
  const lines = [
    "# Astral Fracture — Referans Görsel Kataloğu",
    "",
    "> Bu dosya `tb-imagegen.mjs` tarafından defter (`ledger.json`) ve plandan yeniden üretilir; elle düzenlemeyin.",
    "",
    `Üretim: ${new Date().toISOString()} · Öğe: ${items.length} · Katalogdaki maliyet: ${fmtUsd(total)} · Defter tavanı: $${ledger?.ceilingUsd ?? "?"}`,
    "",
    "| Görsel | Kimlik | Amaç | İlişkili standart | Model / kalite / boyut | Maliyet |",
    "|---|---|---|---|---|---|",
  ];
  for (const x of items) {
    const rel = path.relative(outRoot, x.file).split(path.sep).join("/");
    lines.push(`| <img src="${rel}" width="180"> | \`${x.id}\`<br>${mdCell(x.category)} | ${mdCell(x.purpose)} | ${mdCell(x.standard)} | ${mdCell(x.model)}<br>${x.quality} · ${x.size}${x.refs?.length ? `<br>${x.refs.length} referans` : ""} | ${fmtUsd(usdToMicro(x.costUsd || 0))}${x.exact ? "" : " (tahmini)"} |`);
  }
  lines.push("", "## Prompt'lar", "");
  for (const x of items) {
    lines.push(`<details><summary><code>${htmlEsc(x.id)}</code> — ${htmlEsc(x.purpose)}</summary>`, "");
    lines.push("```text", x.prompt, "```", "");
    if (x.refs?.length) lines.push("Referanslar: " + x.refs.map((r) => `\`${r}\``).join(", "), "");
    lines.push("</details>", "");
  }
  return lines.join("\n");
}

export function writeCatalog(ledger, planItems, outRoot) {
  const items = buildCatalog(ledger, planItems);
  atomicWrite(path.join(outRoot, "katalog.json"), JSON.stringify({ schema: "tb.refcatalog/1", generatedAt: new Date().toISOString(), items }, null, 2) + "\n");
  atomicWrite(path.join(outRoot, "KATALOG.md"), renderCatalogMd(items, outRoot, ledger));
  return items.length;
}

// ---------------------------------------------------------------------------
// API (yalnız --pay)
// ---------------------------------------------------------------------------

export function defaultCreateClient(studioRoot) {
  const req = createRequire(path.join(studioRoot, "node_modules", "_tb_imagegen_.js"));
  const mod = req("openai");
  const OpenAI = mod.OpenAI || mod.default;
  if (!process.env.OPENAI_API_KEY) throw new Error("OPENAI_API_KEY ortamda yok (node --env-file=... ile çalıştırın)");
  const client = new OpenAI({ apiKey: process.env.OPENAI_API_KEY, timeout: REQUEST_TIMEOUT_MS, maxRetries: 0 });
  return { client, toFile: mod.toFile };
}

const MIME = { ".png": "image/png", ".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".webp": "image/webp" };

export async function callImageApi(api, req) {
  const opts = { timeout: REQUEST_TIMEOUT_MS, maxRetries: 0 };
  if (req.refFiles.length === 0) {
    return api.client.images.generate({
      model: req.model, prompt: req.prompt, size: req.size, quality: req.quality,
      output_format: req.outputFormat, background: req.background, moderation: req.moderation, n: 1,
    }, opts);
  }
  const images = [];
  for (const f of req.refFiles) {
    images.push(await api.toFile(fs.readFileSync(f), path.basename(f), { type: MIME[path.extname(f).toLowerCase()] || "image/png" }));
  }
  return api.client.images.edit({
    model: req.model, image: images, prompt: req.prompt, size: req.size, quality: req.quality,
    output_format: req.outputFormat, background: req.background, n: 1,
  }, opts);
}

// ---------------------------------------------------------------------------
// Komutlar
// ---------------------------------------------------------------------------

function loadPlanFile(planPath, allowedModels) {
  const abs = path.resolve(planPath);
  let plan;
  try { plan = JSON.parse(fs.readFileSync(abs, "utf8")); } catch (e) { throw new Error(`plan okunamadı: ${abs}: ${e.message}`); }
  const norm = normalizePlan(plan, { planDir: path.dirname(abs), allowedModels });
  return { ...norm, planPath: abs };
}

const fileSummaryRefs = (item, outRoot) =>
  item.refs.map((r) => (r.kind === "item" ? `@${r.id}` : path.relative(outRoot, r.path).split(path.sep).join("/")));

export function cmdEstimate(planPath, opts = {}, ctx = {}) {
  const log = ctx.log || console.log;
  const { ledgerPath, outRoot, studioRoot } = ctx.paths || resolvePaths();
  const allowed = ctx.allowedModels || loadAllowedModels(studioRoot);
  const plan = loadPlanFile(planPath, allowed);
  if (plan.errors.length) { plan.errors.forEach((e) => log("HATA: " + e)); return { ok: false, errors: plan.errors }; }
  const ledger = readLedger(ledgerPath);
  const entries = ledger?.entries || [];
  const ceiling = resolveCeilingMicro(plan.ceilingUsd, ledger?.ceilingUsd);
  const obs = learnObservations(entries);
  const { selected } = selectItems(plan.items, opts);
  const committed = committedMicro(entries);
  let sum = 0, firstBlock = null;
  log(`Tavan ${fmtUsd(ceiling)} · bağlanmış (defter) ${fmtUsd(committed)} · kalan ${fmtUsd(ceiling - committed)}`);
  for (const it of selected) {
    const est = estimateWorstCase({ model: it.model, quality: it.quality, size: it.size, promptChars: it.prompt.length, refCount: it.refs.length }, obs);
    const skip = isProduced(entries, it, outRoot) && !opts.force;
    if (!skip) {
      sum += est.micro;
      if (firstBlock == null && committed + sum > ceiling) firstBlock = it.id;
    }
    log(`${skip ? "  (atlanır) " : "  "}${it.id}  ${it.refs.length ? "edit" : "generate"} ${it.model} ${it.quality} ${it.size} refs=${it.refs.length}  ${fmtUsd(est.micro)}  [çıktı ${est.outTokens} tok: ${est.outSource}; metin ${est.textTokens}; görsel girdi ${est.imageInTokens}]`);
  }
  const over = committed + sum > ceiling;
  log(`Toplam en kötü durum: ${fmtUsd(sum)} · bağlanmış+toplam ${fmtUsd(committed + sum)} / tavan ${fmtUsd(ceiling)} → ${over ? `TAVANI AŞIYOR (ilk bloklanacak öğe: ${firstBlock})` : "tavan içinde"}`);
  return { ok: true, totalMicro: sum, committedMicro: committed, ceilingMicro: ceiling, over, firstBlock };
}

export async function cmdRun(planPath, opts = {}, ctx = {}) {
  const log = ctx.log || console.log;
  const paths = ctx.paths || resolvePaths();
  const { ledgerPath, outRoot, studioRoot } = paths;
  const allowed = ctx.allowedModels || loadAllowedModels(studioRoot);
  const plan = loadPlanFile(planPath, allowed);
  if (plan.errors.length) { plan.errors.forEach((e) => log("HATA: " + e)); return { ok: false, code: 1, errors: plan.errors }; }
  const pay = opts.pay === true;
  const createClient = ctx.createClient || defaultCreateClient;
  const tag = pay ? "[ÜCRETLİ]" : "[KURU]";

  let release = () => {};
  if (pay) release = acquireLock(ledgerPath);
  const results = { ok: [], failed: [], skipped: [], blocked: null, calls: 0 };
  try {
    let ledger = readLedger(ledgerPath);
    const ceiling = resolveCeilingMicro(plan.ceilingUsd, ledger?.ceilingUsd);
    if (!ledger) ledger = { schema: "tb.ledger/1", ceilingUsd: microToUsd(ceiling), entries: [] };
    // Kuru denemede defterin bellek içi kopyası; dosyaya asla yazılmaz.
    const entries = pay ? ledger.entries : ledger.entries.map((e) => ({ ...e }));
    const { selected, limit } = selectItems(plan.items, opts);
    const willProduce = new Set();
    let attempted = 0;
    let api = null;
    // Ücretli kipte istemci, herhangi bir rezervden ÖNCE kurulur (anahtar yoksa bütçe harcanmadan durur).
    if (pay) api = await createClient(studioRoot);
    if (!pay) log(`${tag} Ağ çağrısı yok, defter değişmez. Tavan ${fmtUsd(ceiling)}, bağlanmış ${fmtUsd(committedMicro(entries))}.`);

    for (const item of selected) {
      if (attempted >= limit) { log(`${tag} --limit ${limit} doldu; durdu.`); break; }
      const reason = skipReason(entries, item, outRoot, opts);
      if (reason) { log(`${tag} atla ${item.id}: ${reason}`); results.skipped.push(item.id); continue; }

      // Referansları çöz
      const refFiles = [];
      let depMissing = null;
      for (const r of item.refs) {
        if (r.kind === "file") { refFiles.push(r.path); continue; }
        const dep = plan.items.find((x) => x.id === r.id);
        if (isProduced(entries, dep, outRoot)) refFiles.push(lastEntry(entries, dep.id).file || itemFile(outRoot, dep));
        else if (!pay && willProduce.has(dep.id)) refFiles.push(itemFile(outRoot, dep));
        else { depMissing = r.id; break; }
      }
      for (const dep of item.dependsOn) {
        if (depMissing) break;
        const d = plan.items.find((x) => x.id === dep);
        if (!isProduced(entries, d, outRoot) && !(!pay && willProduce.has(dep))) depMissing = dep;
      }
      if (depMissing) { log(`${tag} atla ${item.id}: bağımlılık "${depMissing}" hazır değil`); results.skipped.push(item.id); continue; }

      const est = estimateWorstCase({ model: item.model, quality: item.quality, size: item.size, promptChars: item.prompt.length, refCount: refFiles.length }, learnObservations(entries));
      const gate = gateCheck(entries, ceiling, est.micro);
      const file = itemFile(outRoot, item);
      const base = {
        id: item.id, attempt: nextAttempt(entries, item.id), at: new Date().toISOString(),
        mode: refFiles.length ? "edit" : "generate",
        model: item.model, quality: item.quality, size: item.size,
        refs: fileSummaryRefs(item, outRoot),
        estimateUsd: microToUsd(est.micro), actualUsd: null, exact: false,
        category: item.category, purpose: item.purpose, standard: item.standard,
        prompt: item.prompt, promptChars: item.prompt.length, file,
        usage: null, error: null,
      };
      if (!gate.allowed) {
        log(`${tag} BLOK ${item.id}: bağlanmış ${fmtUsd(gate.committed)} + tahmin ${fmtUsd(est.micro)} = ${fmtUsd(gate.after)} > tavan ${fmtUsd(ceiling)}. Çağrı yapılmadı; koşu durdu.`);
        entries.push({ ...base, status: "blocked" });
        if (pay) writeLedger(ledgerPath, ledger);
        results.blocked = item.id;
        break;
      }
      attempted++;
      if (!pay) {
        log(`${tag} üretirdi ${item.id} → ${path.relative(outRoot, file)} | ${base.mode} ${item.model} ${item.quality} ${item.size} refs=${refFiles.length} | tahmin ${fmtUsd(est.micro)} | sonrası bağlanmış ${fmtUsd(gate.after)} / ${fmtUsd(ceiling)}`);
        entries.push({ ...base, status: "reserved" }); // yalnız bellekte: kümülatif kapı simülasyonu
        willProduce.add(item.id);
        continue;
      }

      // --- ÜCRETLİ YOL ---
      const entry = { ...base, status: "reserved" };
      entries.push(entry);
      writeLedger(ledgerPath, ledger); // çağrıdan ÖNCE rezerv
      log(`${tag} çağrı ${item.id} (attempt ${entry.attempt}) tahmin ${fmtUsd(est.micro)} …`);
      let result = null;
      try {
        results.calls++;
        result = await callImageApi(api, { ...item, refFiles });
        const b64 = result?.data?.[0]?.b64_json;
        if (!b64) throw new Error("API görsel döndürmedi (b64_json yok)");
        const actual = computeActual(result.usage, est.micro);
        atomicWrite(file, Buffer.from(b64, "base64"));
        Object.assign(entry, { status: "ok", actualUsd: microToUsd(actual.micro), exact: actual.exact, usage: result.usage ?? null, at: new Date().toISOString() });
        writeLedger(ledgerPath, ledger);
        results.ok.push(item.id);
        log(`${tag} ok ${item.id} gerçek ${fmtUsd(actual.micro)}${actual.exact ? "" : " (kesin değil)"} · bağlanmış ${fmtUsd(committedMicro(entries))}`);
        if (actual.micro > est.micro) log(`UYARI: ${item.id} gerçek maliyet tahmini aştı (${fmtUsd(actual.micro)} > ${fmtUsd(est.micro)}); tahmin tablosunu gözden geçirin.`);
      } catch (err) {
        const msg = String(err?.message || err).slice(0, 500);
        // Yanıt geldiyse (usage var) faturalanmış say: gerçek maliyeti yaz; yoksa tahmin bütçeden düşülmüş kalır.
        const patch = { status: "failed", error: msg, at: new Date().toISOString() };
        if (result && result.usage) {
          const actual = computeActual(result.usage, est.micro);
          Object.assign(patch, { actualUsd: microToUsd(actual.micro), exact: actual.exact, usage: result.usage });
        }
        Object.assign(entry, patch);
        writeLedger(ledgerPath, ledger);
        results.failed.push(item.id);
        log(`${tag} BAŞARISIZ ${item.id}: ${msg} (otomatik yeniden deneme yok)`);
      }
    }
    if (pay) {
      const n = writeCatalog(ledger, plan.items, outRoot);
      log(`${tag} katalog yenilendi: ${n} öğe.`);
    } else {
      log(`${tag} bitti: ${attempted} öğe üretilirdi; toplam tahmin sonrası bağlanmış ${fmtUsd(committedMicro(entries))} / ${fmtUsd(ceiling)}.`);
    }
  } finally {
    release();
  }
  results.code = results.blocked ? 3 : results.failed.length ? 2 : 0;
  return results;
}

export function cmdLedger(ctx = {}) {
  const log = ctx.log || console.log;
  const { ledgerPath } = ctx.paths || resolvePaths();
  const ledger = readLedger(ledgerPath);
  if (!ledger) { log(`Defter yok: ${ledgerPath} (henüz ücretli çağrı yapılmadı).`); return null; }
  const e = ledger.entries;
  const spent = e.filter((x) => x.actualUsd != null).reduce((s, x) => s + usdToMicro(x.actualUsd), 0);
  const pending = e.filter((x) => x.actualUsd == null && (x.status === "reserved" || x.status === "failed")).reduce((s, x) => s + usdToMicro(x.estimateUsd), 0);
  const ceiling = Math.min(usdToMicro(ledger.ceilingUsd), HARD_CEILING_MICRO);
  const counts = {};
  for (const x of e) counts[x.status] = (counts[x.status] || 0) + 1;
  const ids = new Set(e.filter((x) => x.status === "ok").map((x) => x.id));
  log(`Defter: ${ledgerPath}`);
  log(`Tavan ${fmtUsd(ceiling)} · gerçek harcanan ${fmtUsd(spent)} · ayrılmış tahmin (reserved/failed, gerçeği bilinmeyen) ${fmtUsd(pending)} · kalan ${fmtUsd(ceiling - spent - pending)}`);
  log(`Kayıt: ${e.length} · durum: ${Object.entries(counts).map(([k, v]) => `${k}=${v}`).join(" ") || "-"} · başarılı öğe: ${ids.size}`);
  return { spent, pending, ceiling, counts, okItems: ids.size };
}

export function cmdReconcile(ctx = {}) {
  const log = ctx.log || console.log;
  const { ledgerPath } = ctx.paths || resolvePaths();
  const ledger = readLedger(ledgerPath);
  const rs = (ledger?.entries || []).filter((x) => x.status === "reserved");
  if (!rs.length) { log("Yarım kalmış (reserved) kayıt yok."); return rs; }
  log(`${rs.length} yarım kalmış kayıt (tahminleri bütçeden düşülmüş sayılıyor):`);
  for (const r of rs) log(`  ${r.id} attempt ${r.attempt} @ ${r.at} ${r.model} ${r.quality} ${r.size} tahmin $${r.estimateUsd} dosya ${fs.existsSync(r.file) ? "VAR" : "yok"}`);
  log("Faturalanıp faturalanmadığını OpenAI panosundan kontrol edin. Koşucu bu kayıtları kendiliğinden değiştirmez; bilerek yeniden üretmek için run --only <id> --force.");
  return rs;
}

export function cmdCatalog(planPath, ctx = {}) {
  const { ledgerPath, outRoot, studioRoot } = ctx.paths || resolvePaths();
  const ledger = readLedger(ledgerPath);
  if (!ledger) { (ctx.log || console.log)("Defter yok; katalog üretilmedi."); return 0; }
  const items = planPath ? loadPlanFile(planPath, loadAllowedModels(studioRoot)).items : [];
  const n = writeCatalog(ledger, items, outRoot);
  (ctx.log || console.log)(`Katalog yazıldı: ${n} öğe → ${outRoot}`);
  return n;
}

// ---------------------------------------------------------------------------
// CLI
// ---------------------------------------------------------------------------

export function parseArgs(argv) {
  const a = { _: [], pay: false, force: false };
  for (let i = 0; i < argv.length; i++) {
    const x = argv[i];
    if (x === "--pay") a.pay = true;
    else if (x === "--force") a.force = true;
    else if (x === "--only") a.only = String(argv[++i] || "").split(",").map((s) => s.trim()).filter(Boolean);
    else if (x === "--category") a.category = argv[++i];
    else if (x === "--limit") {
      a.limit = Number(argv[++i]);
      if (!Number.isInteger(a.limit) || a.limit < 0) throw new Error("--limit negatif olmayan tamsayı olmalı");
    } else if (x.startsWith("--")) throw new Error(`bilinmeyen seçenek ${x}`);
    else a._.push(x);
  }
  return a;
}

const USAGE = `Kullanım:
  node tb-imagegen.mjs estimate <plan.json> [--only id,id] [--category ad] [--force]
  node tb-imagegen.mjs run <plan.json> [--only id,id] [--category ad] [--limit n] [--force] [--pay]
  node tb-imagegen.mjs ledger
  node tb-imagegen.mjs reconcile
  node tb-imagegen.mjs catalog [plan.json]
--pay yoksa run kuru denemedir (ağ çağrısı yok, defter değişmez).`;

async function main() {
  const [cmd, ...rest] = process.argv.slice(2);
  const a = parseArgs(rest);
  switch (cmd) {
    case "estimate": {
      if (!a._[0]) throw new Error(USAGE);
      const r = cmdEstimate(a._[0], a);
      process.exitCode = !r.ok ? 1 : r.over ? 3 : 0;
      break;
    }
    case "run": {
      if (!a._[0]) throw new Error(USAGE);
      const r = await cmdRun(a._[0], a);
      process.exitCode = r.code;
      break;
    }
    case "ledger": cmdLedger(); break;
    case "reconcile": cmdReconcile(); break;
    case "catalog": cmdCatalog(a._[0]); break;
    default: console.log(USAGE); process.exitCode = cmd ? 1 : 0;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().catch((e) => { console.error("HATA: " + (e?.message || e)); process.exitCode = 1; });
}
