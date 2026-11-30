// tb-imagegen bütçe kapısı testleri. Ağ çağrısı YOK; sahte istemci kullanılır.
// Çalıştır: node Tools/AssetStudio/imagegen/test-budget.mjs
import fs from "node:fs";
import path from "node:path";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const TMP = "D:/TempoBladeStudio/tmp/imagegen";
const RUN_DIR = path.join(TMP, `t-${Date.now()}`);
fs.mkdirSync(RUN_DIR, { recursive: true });
process.env.TB_LEDGER_PATH = path.join(RUN_DIR, "ledger.json");

const G = await import("./tb-imagegen.mjs");
const REAL_LEDGER = path.join(G.DEFAULT_REF_ROOT, "ledger.json");
const realLedgerBefore = fs.existsSync(REAL_LEDGER) ? fs.readFileSync(REAL_LEDGER, "utf8") : null;

let pass = 0, fail = 0;
async function t(name, fn) {
  try { await fn(); pass++; console.log("  ok   " + name); }
  catch (e) { fail++; console.log("  FAIL " + name + "\n       " + (e?.stack || e).toString().split("\n").slice(0, 3).join("\n       ")); }
}

const CEIL = G.HARD_CEILING_MICRO;
const e = (status, estimateUsd, actualUsd = null, extra = {}) => ({ id: "x", attempt: 1, status, estimateUsd, actualUsd, ...extra });
const allowed = G.loadAllowedModels(G.resolvePaths().studioRoot);

console.log("Studio beyaz listesi (kaynaktan):", allowed.join(", "));

await t("Studio beyaz listesi kaynaktan okunuyor ve 4 model içeriyor", () => {
  assert.deepEqual([...allowed].sort(), ["gpt-image-2.5-flare", "gpt-image-2.5-sunburst", "gpt-image-2.6-flare", "gpt-image-2.6-sunburst"]);
});

await t("tavan altı geçer", () => {
  const g = G.gateCheck([e("ok", 1, 1)], CEIL, 1_000_000);
  assert.equal(g.allowed, true);
  assert.equal(g.after, 2_000_000);
});

await t("tam sınırda geçer (7.00 + 0.50 = 7.50)", () => {
  assert.equal(G.gateCheck([e("ok", 7, 7)], CEIL, 500_000).allowed, true);
  // kayan nokta tuzağı: 0.1+0.2 tipi toplamlar mikro-USD ile kesin
  const many = Array.from({ length: 75 }, () => e("ok", 0.1, 0.1));
  assert.equal(G.committedMicro(many), 7_500_000);
  assert.equal(G.gateCheck(many.slice(1), CEIL, 100_000).allowed, true);
});

await t("bir cent üstü bloklanır", () => {
  assert.equal(G.gateCheck([e("ok", 7, 7)], CEIL, 510_000).allowed, false);
  assert.equal(G.gateCheck([e("ok", 7.5, 7.5)], CEIL, 1).allowed, false);
});

await t("failed kayıt tahminiyle sayılır (actual null)", () => {
  assert.equal(G.committedMicro([e("failed", 0.4)]), 400_000);
  assert.equal(G.committedMicro([e("failed", 0.4, 0.05)]), 50_000, "gerçeği bilinen failed gerçekle sayılır");
  assert.equal(G.gateCheck([e("ok", 7, 7), e("failed", 0.4)], CEIL, 200_000).allowed, false);
});

await t("reserved yarım kalmış kayıt sayılır; blocked sayılmaz", () => {
  assert.equal(G.committedMicro([e("reserved", 0.3), e("blocked", 5)]), 300_000);
});

await t("tahmin: ölçülmüş tablo ×1.25, metin ve referans", () => {
  const est = G.estimateWorstCase({ model: "gpt-image-2.6-sunburst", quality: "high", size: "1536x1024", promptChars: 300, refCount: 1 });
  assert.equal(est.outTokens, Math.ceil(1372 * 1.25));
  assert.equal(est.textTokens, 100 + 200);
  assert.equal(est.imageInTokens, 1700);
  assert.equal(est.micro, 300 * 5 + 1700 * 8 + 1715 * 30);
});

await t("tahmin: tabloda olmayan birleşim resmî üst sınır ×1.25 (ve büyük boyutta piksel ölçeği)", () => {
  const a = G.estimateWorstCase({ model: "gpt-image-2.6-sunburst", quality: "medium", size: "1024x1024", promptChars: 0, refCount: 0 });
  assert.equal(a.outTokens, 2000);
  const b = G.estimateWorstCase({ model: "gpt-image-2.6-sunburst", quality: "xhigh", size: "2048x2048", promptChars: 0, refCount: 0 });
  assert.ok(b.outTokens > 15000);
});

await t("gözlem öğrenimi tahmini günceller (gözlenen ×1.15)", () => {
  const cfg = { model: "gpt-image-2.6-sunburst", quality: "medium", size: "1536x1024", promptChars: 300, refCount: 1 };
  const before = G.estimateWorstCase(cfg, G.learnObservations([]));
  const entries = [{ id: "a", status: "ok", model: cfg.model, quality: "medium", size: "1536x1024", refs: ["r.png"], promptChars: 300,
    usage: { input_tokens: 1636, output_tokens: 800, input_tokens_details: { text_tokens: 100, image_tokens: 1536 } } }];
  const after = G.estimateWorstCase(cfg, G.learnObservations(entries));
  assert.equal(before.outTokens, 2000);
  assert.equal(after.outTokens, Math.ceil(800 * 1.15));
  assert.ok(after.micro < before.micro);
  // farklı referans sayısı gözlemi kullanmaz
  const other = G.estimateWorstCase({ ...cfg, refCount: 0 }, G.learnObservations(entries));
  assert.equal(other.outTokens, 2000);
  // referans girdi: max(1700, gözlenen×1.15); 1536×1.15 = 1767
  assert.equal(after.imageInTokens, Math.max(1700, Math.ceil(1536 * 1.15)));
  const small = [{ ...entries[0], usage: { ...entries[0].usage, input_tokens_details: { text_tokens: 100, image_tokens: 1000 } } }];
  assert.equal(G.estimateWorstCase(cfg, G.learnObservations(small)).imageInTokens, 1700);
  const big = [{ ...entries[0], usage: { ...entries[0].usage, input_tokens_details: { text_tokens: 100, image_tokens: 2000 } } }];
  assert.equal(G.estimateWorstCase(cfg, G.learnObservations(big)).imageInTokens, Math.ceil(2000 * 1.15));
});

await t("gerçek maliyet: ayrıntılı usage kesin; ayrıntısız görsel fiyatı + max(tahmin)", () => {
  const u = { input_tokens: 2684, output_tokens: 1372, input_tokens_details: { image_tokens: 1536, text_tokens: 1148 } };
  const a = G.computeActual(u, 100_000);
  assert.deepEqual(a, { micro: 1148 * 5 + 1536 * 8 + 1372 * 30, exact: true }); // $0.059188
  const b = G.computeActual({ input_tokens: 2684, output_tokens: 1372 }, 10_000);
  assert.deepEqual(b, { micro: 2684 * 8 + 1372 * 30, exact: false });
  const c = G.computeActual({ input_tokens: 10, output_tokens: 10 }, 90_000);
  assert.deepEqual(c, { micro: 90_000, exact: false });
  assert.deepEqual(G.computeActual(null, 77_000), { micro: 77_000, exact: false });
});

await t("max ve auto kalite reddedilir", () => {
  for (const q of ["max", "auto"]) {
    const errs = G.validateRequestConfig({ model: "gpt-image-2.6-sunburst", quality: q, size: "1536x1024", outputFormat: "png", background: "opaque", moderation: "auto", prompt: "x", refCount: 0 }, allowed);
    assert.ok(errs.some((m) => m.includes("öngörülemez")), q);
    assert.throws(() => G.estimateWorstCase({ model: "gpt-image-2.6-sunburst", quality: q, size: "1536x1024", promptChars: 1, refCount: 0 }));
  }
});

await t("bilinmeyen model reddedilir (beyaz listede olsa bile fiyatsız model de)", () => {
  const errs = G.validateRequestConfig({ model: "gpt-image-9", quality: "low", size: "1536x1024", outputFormat: "png", background: "opaque", moderation: "auto", prompt: "x", refCount: 0 }, allowed);
  assert.ok(errs.some((m) => m.includes("maliyeti doğrulanamayan")));
  assert.throws(() => G.estimateWorstCase({ model: "gpt-image-9", quality: "low", size: "1536x1024", promptChars: 1, refCount: 0 }), /maliyeti doğrulanamayan/);
  assert.deepEqual(G.parseModelWhitelist("nothing here"), []);
});

await t("size auto ve geçersiz boyut reddedilir", () => {
  assert.equal(G.isValidSize("auto"), false);
  assert.equal(G.isValidSize("1000x1000"), false);
  assert.equal(G.isValidSize("1536x1024"), true);
});

await t("plan tavanı 7.50 üstü reddedilir; defter tavanı küçükse o geçerli", () => {
  assert.throws(() => G.resolveCeilingMicro(7.51, null), /aşıyor/);
  assert.throws(() => G.resolveCeilingMicro(7.5, 8), /aşıyor/);
  assert.equal(G.resolveCeilingMicro(7.5, 6), 6_000_000);
  assert.equal(G.resolveCeilingMicro(7.5, null), 7_500_000);
});

await t("bozuk defter boş sayılmaz, hata verir", () => {
  const p = path.join(RUN_DIR, "bozuk.json");
  fs.writeFileSync(p, "{ yarım");
  assert.throws(() => G.readLedger(p), /bozuk/);
});

// --- run akışı, sahte istemci ---------------------------------------------
const PNG_1PX = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
function fakeFactory(behaviour) {
  const state = { created: 0, calls: [] };
  const create = async () => {
    state.created++;
    const handler = (kind) => async (body) => {
      state.calls.push({ kind, body });
      return behaviour(kind, body, state.calls.length);
    };
    return { client: { images: { generate: handler("generate"), edit: handler("edit") } }, toFile: async (buf, name) => ({ name, size: buf.length }) };
  };
  return { create, state };
}
const okUsage = { input_tokens: 400, output_tokens: 1372, input_tokens_details: { text_tokens: 100, image_tokens: 300 } };

function writePlan(name, plan) {
  const p = path.join(RUN_DIR, name);
  fs.writeFileSync(p, JSON.stringify(plan, null, 2));
  fs.writeFileSync(path.join(RUN_DIR, "ref.png"), Buffer.from(PNG_1PX, "base64"));
  return p;
}
const DEF = { model: "gpt-image-2.6-sunburst", quality: "high", size: "1536x1024", outputFormat: "png", background: "opaque", moderation: "auto" };
const item = (id, extra = {}) => ({ id, category: "test", purpose: "p " + id, standard: "S", prompt: "A test prompt " + id, ...extra });
const quiet = () => {};
function ctxFor(dir, createClient) {
  return { paths: { ledgerPath: path.join(dir, "ledger.json"), outRoot: dir, studioRoot: G.resolvePaths().studioRoot }, allowedModels: allowed, createClient, log: quiet };
}

await t("--pay olmadan ağ fonksiyonu hiç çağrılmaz, defter oluşmaz", async () => {
  const dir = path.join(RUN_DIR, "dry"); fs.mkdirSync(dir, { recursive: true });
  const plan = writePlan("p-dry.json", { ceilingUsd: 7.5, defaults: DEF, items: [item("a"), item("b", { refs: ["ref.png"] }), item("c", { refs: ["@a"] })] });
  const f = fakeFactory(() => ({ data: [{ b64_json: PNG_1PX }], usage: okUsage }));
  const r = await G.cmdRun(plan, { pay: false }, ctxFor(dir, f.create));
  assert.equal(f.state.created, 0);
  assert.equal(f.state.calls.length, 0);
  assert.equal(fs.existsSync(path.join(dir, "ledger.json")), false);
  assert.equal(r.code, 0);
});

await t("ücretli akış (sahte): reserved→ok, @id referansı, katalog, ikinci koşuda atlama", async () => {
  const dir = path.join(RUN_DIR, "pay"); fs.mkdirSync(dir, { recursive: true });
  const plan = writePlan("p-pay.json", { ceilingUsd: 7.5, defaults: DEF, items: [item("a"), item("c", { refs: ["@a", "ref.png"] })] });
  const seenDuringCall = [];
  const f = fakeFactory(() => {
    const l = G.readLedger(path.join(dir, "ledger.json"));
    seenDuringCall.push(l.entries[l.entries.length - 1].status);
    return { data: [{ b64_json: PNG_1PX }], usage: okUsage };
  });
  const r = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.deepEqual(r.ok, ["a", "c"]);
  assert.deepEqual(seenDuringCall, ["reserved", "reserved"], "çağrı anında kayıt reserved olmalı");
  assert.equal(f.state.calls[0].kind, "generate");
  assert.equal(f.state.calls[1].kind, "edit");
  assert.equal(f.state.calls[1].body.image.length, 2);
  assert.equal(f.state.calls[0].body.n, 1);
  const l = G.readLedger(path.join(dir, "ledger.json"));
  assert.ok(l.entries.every((x) => x.status === "ok" && x.exact === true));
  assert.equal(l.entries[0].actualUsd, (100 * 5 + 300 * 8 + 1372 * 30) / 1e6);
  assert.ok(fs.existsSync(path.join(dir, "test", "a.png")));
  const cat = JSON.parse(fs.readFileSync(path.join(dir, "katalog.json"), "utf8"));
  assert.equal(cat.items.length, 2);
  assert.ok(fs.readFileSync(path.join(dir, "KATALOG.md"), "utf8").includes("<details>"));
  const r2 = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.equal(f.state.calls.length, 2, "üretilmiş öğe yeniden çağrılmamalı");
  assert.deepEqual(r2.skipped, ["a", "c"]);
  assert.equal(fs.existsSync(path.join(dir, "ledger.json.lock")), false, "kilit bırakılmalı");
});

await t("hata: failed yazılır, yeniden deneme yok, sonraki koşuda --only olmadan atlanır", async () => {
  const dir = path.join(RUN_DIR, "fail"); fs.mkdirSync(dir, { recursive: true });
  const plan = writePlan("p-fail.json", { ceilingUsd: 7.5, defaults: DEF, items: [item("a"), item("b")] });
  const f = fakeFactory((kind, body, n) => { if (n === 1) throw new Error("429 rate limit"); return { data: [{ b64_json: PNG_1PX }], usage: okUsage }; });
  const r = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.deepEqual(r.failed, ["a"]);
  assert.deepEqual(r.ok, ["b"]);
  assert.equal(f.state.calls.length, 2, "a için tek çağrı (yeniden deneme yok)");
  let l = G.readLedger(path.join(dir, "ledger.json"));
  const fa = l.entries.find((x) => x.id === "a");
  assert.equal(fa.status, "failed"); assert.equal(fa.actualUsd, null);
  assert.equal(G.committedMicro(l.entries), G.usdToMicro(fa.estimateUsd) + G.usdToMicro(l.entries[1].actualUsd));
  const r2 = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.equal(f.state.calls.length, 2); assert.ok(r2.skipped.includes("a"));
  const r3 = await G.cmdRun(plan, { pay: true, only: ["a"] }, ctxFor(dir, f.create));
  assert.deepEqual(r3.ok, ["a"]);
  l = G.readLedger(path.join(dir, "ledger.json"));
  assert.deepEqual(l.entries.filter((x) => x.id === "a").map((x) => x.attempt), [1, 2]);
});

await t("tavan: committed+tahmin aşınca blocked yazılır, çağrı yapılmaz, sonraki öğelere geçilmez", async () => {
  const dir = path.join(RUN_DIR, "block"); fs.mkdirSync(dir, { recursive: true });
  // önceden 7.45 harcanmış defter
  fs.writeFileSync(path.join(dir, "ledger.json"), JSON.stringify({ schema: "tb.ledger/1", ceilingUsd: 7.5, entries: [{ id: "old", attempt: 1, status: "ok", estimateUsd: 7.45, actualUsd: 7.45, exact: true }] }));
  const plan = writePlan("p-block.json", { ceilingUsd: 7.5, defaults: DEF, items: [item("a"), item("b", { model: "gpt-image-2.5-flare", quality: "low" })] });
  const f = fakeFactory(() => ({ data: [{ b64_json: PNG_1PX }], usage: okUsage }));
  const r = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.equal(r.blocked, "a"); assert.equal(r.code, 3);
  assert.equal(f.state.calls.length, 0, "b ucuz olsa da geçilmemeli");
  const l = G.readLedger(path.join(dir, "ledger.json"));
  assert.deepEqual(l.entries.map((x) => x.status), ["ok", "blocked"]);
  // kuru deneme de aynı yerde bloklanır
  const d = await G.cmdRun(plan, { pay: false }, ctxFor(dir, f.create));
  assert.equal(d.blocked, "a");
  assert.equal(G.readLedger(path.join(dir, "ledger.json")).entries.length, 2, "kuru deneme defteri değiştirmemeli");
});

await t("kuru deneme kümülatif tahminle bloklanacağı öğeyi bildirir", async () => {
  const dir = path.join(RUN_DIR, "dry-cum"); fs.mkdirSync(dir, { recursive: true });
  const items = Array.from({ length: 200 }, (_, i) => item("n" + i));
  const plan = writePlan("p-cum.json", { ceilingUsd: 1, defaults: DEF, items });
  const f = fakeFactory(() => { throw new Error("çağrılmamalı"); });
  const r = await G.cmdRun(plan, { pay: false }, ctxFor(dir, f.create));
  assert.ok(r.blocked && r.blocked.startsWith("n"));
  assert.equal(f.state.created, 0);
});

await t("plan tavanı 7.50 üstü --pay ile de reddedilir (çağrı yok)", async () => {
  const dir = path.join(RUN_DIR, "ceil"); fs.mkdirSync(dir, { recursive: true });
  const plan = writePlan("p-ceil.json", { ceilingUsd: 8, defaults: DEF, items: [item("a")] });
  const f = fakeFactory(() => ({ data: [{ b64_json: PNG_1PX }], usage: okUsage }));
  const r = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.equal(r.code, 1); assert.equal(f.state.created, 0);
  assert.equal(fs.existsSync(path.join(dir, "ledger.json")), false);
});

await t("geçersiz plan öğesi (max kalite) tüm koşuyu çağrısız durdurur", async () => {
  const dir = path.join(RUN_DIR, "inv"); fs.mkdirSync(dir, { recursive: true });
  const plan = writePlan("p-inv.json", { ceilingUsd: 7.5, defaults: DEF, items: [item("a"), item("b", { quality: "max" })] });
  const f = fakeFactory(() => ({ data: [{ b64_json: PNG_1PX }], usage: okUsage }));
  const r = await G.cmdRun(plan, { pay: true }, ctxFor(dir, f.create));
  assert.equal(r.code, 1); assert.equal(f.state.calls.length, 0);
});

// --- CLI: örnek planla estimate ve kuru run (gerçek defter yoluyla) -----------
const sample = path.join(HERE, "ornek-plan.json");
for (const [name, args] of [["estimate", ["estimate", sample]], ["run (kuru)", ["run", sample]]]) {
  await t(`CLI ${name} örnek plan, gerçek defter dokunulmaz`, () => {
    const env = { ...process.env }; delete env.TB_LEDGER_PATH; delete env.OPENAI_API_KEY;
    const p = spawnSync(process.execPath, [path.join(HERE, "tb-imagegen.mjs"), ...args], { env, encoding: "utf8" });
    console.log(p.stdout.split("\n").map((s) => "       | " + s).join("\n"));
    if (p.stderr.trim()) console.log("       stderr: " + p.stderr.trim());
    assert.equal(p.status, 0);
    const now = fs.existsSync(REAL_LEDGER) ? fs.readFileSync(REAL_LEDGER, "utf8") : null;
    assert.equal(now, realLedgerBefore, "gerçek defter değişmemeli");
  });
}

console.log(`\n${pass} geçti, ${fail} başarısız. Geçici dosyalar: ${RUN_DIR}`);
console.log(`Gerçek defter (${REAL_LEDGER}): ${fs.existsSync(REAL_LEDGER) ? "VAR" : "yok"}`);
process.exitCode = fail ? 1 : 0;
