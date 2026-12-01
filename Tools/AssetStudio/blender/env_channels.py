"""Tempo Kanallari: zemin kakmasinin cizgi grafigi (saf Python; Blender ve numpy gerekmez).

Kakma agi (env_kit) ve kanal haritasi (env_textures) AYNI serit listesini kullanir; hiza bu yuzden kendiliginden tutar.
Mesafe: kaynak halkadan (floor.channelSource) baslayan en kisa yol uzunlugu / en uzak nokta. Deger grafikte sureklidir;
kapali halkada iki yandan gelen dalga karsi noktada bulusur (orada deger surekli, yon doner).
"""
import heapq
import math

STEP = 0.25
SNAP = 0.30


def inside(p, poly):
    c = False
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]:
            c = not c
    return c


def _lines(layout):
    """Kakma ogeleri -> kirpilmis cizgiler: {item, pts, width, double, closed}."""
    fl = layout["floor"]
    outline = [tuple(p) for p in fl["outline"]]
    blocks = fl.get("noInlay", [])
    out = []

    def ok(p):
        return inside(p, outline) and not any(math.dist(p, b["pos"]) < b["radius"] for b in blocks)

    for item, it in enumerate(fl["inlay"]):
        w = it.get("width", .13)
        if it["type"] == "ring":
            c, r = it["pos"], it["radius"]
            n = max(24, int(2 * math.pi * r / .32))
            pts = [(c[0] + math.cos(2 * math.pi * k / n) * r, c[1] + math.sin(2 * math.pi * k / n) * r) for k in range(n)]
            pts.append(pts[0])
        elif it["type"] == "line":
            a, b = it["a"], it["b"]
            n = max(4, int(math.dist(a, b) / STEP))
            pts = [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + 1)]
        else:                                  # yildiz: uzun dort kol, uctan merkeze
            c, s = it["pos"], it["size"]
            for k in range(8):
                t = math.radians(it.get("rot", 0) + 45 * k)
                ln = s if k % 2 == 0 else s * .42
                m = 8 if k % 2 == 0 else 4
                out.append({"item": item, "star": k, "closed": False, "double": 0,
                            "width": 2 * (.075 * s if k % 2 == 0 else .05 * s),
                            "pts": [(c[0] + math.cos(t) * ln * q / m, c[1] + math.sin(t) * ln * q / m) for q in range(m + 1)]})
            continue
        run = []
        runs = []
        for p in pts:
            if ok(p):
                run.append(p)
            else:
                runs.append(run)
                run = []
        runs.append(run)
        whole = it["type"] == "ring" and len(runs) == 1 and len(runs[0]) == len(pts)
        if it["type"] == "ring" and not whole and runs[0] and runs[-1] and len(runs) > 1:
            runs = [runs[-1] + runs[0][1:]] + runs[1:-1]      # dikisten bolunmus yay birlesir
        for r_ in runs:
            if len(r_) > 3:
                out.append({"item": item, "star": None, "closed": whole, "double": it.get("double", 0), "width": w, "pts": r_})
    return out


def _cross(p, q, a, b):
    """p-q ile a-b kesisimi: (t, u) ya da None."""
    rx, ry, sx, sy = q[0] - p[0], q[1] - p[1], b[0] - a[0], b[1] - a[1]
    den = rx * sy - ry * sx
    if abs(den) < 1e-9:
        return None
    t = ((a[0] - p[0]) * sy - (a[1] - p[1]) * sx) / den
    u = ((a[0] - p[0]) * ry - (a[1] - p[1]) * rx) / den
    return (t, u) if -1e-6 <= t <= 1 + 1e-6 and -1e-6 <= u <= 1 + 1e-6 else None


def _split_at(line, cuts):
    """cuts: (parca, t, nokta) -> cizgiye koseler eklenir."""
    by = {}
    for seg, t, p in cuts:
        by.setdefault(seg, []).append((t, p))
    pts = []
    for k, p in enumerate(line["pts"]):
        pts.append(p)
        for t, q in sorted(by.get(k, [])):
            if math.dist(q, pts[-1]) > 1e-5:
                pts.append(q)
    line["pts"] = [p for k, p in enumerate(pts) if k == 0 or math.dist(p, pts[k - 1]) > 1e-5]


def build(layout):
    """Dondurur: {lines: [... + values], maxMeters, dropped, jump, source}."""
    fl = layout["floor"]
    lines = _lines(layout)
    # 1) uclari en yakin cizgiye oturt (acik uc bir cizginin SNAP yakininda bitiyorsa)
    for i, ln in enumerate(lines):
        if ln["closed"]:
            continue
        for end in (0, -1):
            if ln["star"] is not None and (end == 0 or ln["star"] % 2):
                continue                         # merkez ve kisa kollar kendi ucunda biter
            p, best = ln["pts"][end], None
            for j, other in enumerate(lines):
                if i == j or (other["star"] is not None and ln["star"] is not None):
                    continue
                for a, b in zip(other["pts"], other["pts"][1:]):
                    d2 = (b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2 or 1e-9
                    t = max(0, min(1, ((p[0] - a[0]) * (b[0] - a[0]) + (p[1] - a[1]) * (b[1] - a[1])) / d2))
                    q = (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
                    d = math.dist(p, q)
                    if d < SNAP and (best is None or d < best[0]):
                        best = (d, q)
            if best and best[0] > 1e-6:
                ln["pts"][end] = best[1]
    # 2) kesisimleri iki cizgiye de kose olarak ekle
    cuts = [[] for _ in lines]
    for i in range(len(lines)):
        for j in range(i + 1, len(lines)):
            if lines[i]["star"] is not None and lines[j]["star"] is not None:
                continue
            for k, (p, q) in enumerate(zip(lines[i]["pts"], lines[i]["pts"][1:])):
                for m, (a, b) in enumerate(zip(lines[j]["pts"], lines[j]["pts"][1:])):
                    if max(p[0], q[0]) < min(a[0], b[0]) - 1e-5 or max(a[0], b[0]) < min(p[0], q[0]) - 1e-5 \
                            or max(p[1], q[1]) < min(a[1], b[1]) - 1e-5 or max(a[1], b[1]) < min(p[1], q[1]) - 1e-5:
                        continue
                    hit = _cross(p, q, a, b)
                    if hit:
                        x = (p[0] + (q[0] - p[0]) * hit[0], p[1] + (q[1] - p[1]) * hit[0])
                        cuts[i].append((k, hit[0], x))
                        cuts[j].append((m, hit[1], x))
    for ln, c in zip(lines, cuts):
        _split_at(ln, c)
    # 3) grafik ve en kisa yol
    key = {}

    def node(p):
        for dx in (0, -1, 1):
            for dy in (0, -1, 1):
                q = (round(p[0] * 1000) + dx, round(p[1] * 1000) + dy)
                if q in key:
                    return key[q]
        key[(round(p[0] * 1000), round(p[1] * 1000))] = len(key)
        return len(key) - 1
    edges = {}
    for ln in lines:
        ln["nodes"] = [node(p) for p in ln["pts"]]
        for k in range(len(ln["pts"]) - 1):
            a, b, d = ln["nodes"][k], ln["nodes"][k + 1], math.dist(ln["pts"][k], ln["pts"][k + 1])
            edges.setdefault(a, []).append((b, d))
            edges.setdefault(b, []).append((a, d))
    # kaynak: ilk halkada kollara en uzak nokta; dalga halkayi iki yandan dolanir, onde bulusup kola akar
    src = fl.get("channelSource") or {"item": 0, "angle": 90}
    it = fl["inlay"][src["item"]]
    a = math.radians(src["angle"])
    want = (it["pos"][0] + math.cos(a) * it["radius"], it["pos"][1] + math.sin(a) * it["radius"])
    n0, start = min((math.dist(p, want), n, p) for ln in lines if ln["item"] == src["item"]
                    for p, n in zip(ln["pts"], ln["nodes"]))[1:]
    dist, heap = {n0: 0.0}, [(0.0, n0)]
    while heap:
        d, n = heapq.heappop(heap)
        if d > dist[n]:
            continue
        for m, w in edges.get(n, []):
            if d + w < dist.get(m, 1e9) - 1e-9:
                dist[m] = d + w
                heapq.heappush(heap, (d + w, m))
    far = max(dist.values()) or 1.0
    items = max(1, len(fl["inlay"]) - 1)
    lost = [ln["item"] for ln in lines if any(n not in dist for n in ln["nodes"])]
    if fl.get("channelSource"):
        lines = [ln for ln in lines if all(n in dist for n in ln["nodes"])]  # kopuk parcaya mesafe uydurulmaz, kaldirilir
    else:                                                                    # kanalsiz oda: kakma oldugu gibi kalir
        lost, dist = [], {n: 0.0 for ln in lines for n in ln["nodes"]}
    for ln in lines:
        ln["values"] = [dist[n] / far for n in ln["nodes"]]
        ln["id"] = ln["item"] / items
    # sureklilik olcusu: komsu koselerde |fark| en cok yol uzunlugu kadar olmali
    worst = max((abs(ln["values"][k + 1] - ln["values"][k]) * far - math.dist(ln["pts"][k], ln["pts"][k + 1])
                 for ln in lines for k in range(len(ln["pts"]) - 1)), default=0.0)
    return {"lines": lines, "maxMeters": far, "dropped": lost, "jump": worst, "source": start, "sourceItem": src["item"]}


def half_widths(ln):
    """Cizgi boyunca yarim genislik; kopuk uclar sivrilir (agdaki ribbon ile ayni kural)."""
    pts = ln["pts"]
    acc = [0.0]
    for k in range(1, len(pts)):
        acc.append(acc[-1] + math.dist(pts[k], pts[k - 1]))
    w = ln["width"] / 2
    if ln["star"] is not None:
        return [w * min(1.0, (1 - a / acc[-1]) / .87, .08 + a / acc[-1] / .13) for a in acc]
    if ln["closed"]:
        return [w] * len(pts)
    ends = ln.get("joined", (False, False))
    out = []
    for a in acc:
        k = 1.0
        if not ends[0]:
            k = min(k, .12 + a / .9)
        if not ends[1]:
            k = min(k, .12 + (acc[-1] - a) / .9)
        out.append(w * min(1.0, k))
    return out


def strokes(graph):
    """Cizilecek altin seritler (cift cizgiler dahil): {pts, half, values, id}."""
    out = []
    degree = {}
    for ln in graph["lines"]:
        for n in set(ln["nodes"]):
            degree[n] = degree.get(n, 0) + 1
    for ln in graph["lines"]:
        if not ln["closed"] and ln["star"] is None:
            ln["joined"] = (degree[ln["nodes"][0]] > 1, degree[ln["nodes"][-1]] > 1)      # bagli uc sivrilmez
        half = half_widths(ln)
        out.append({"pts": ln["pts"], "half": half, "values": ln["values"], "id": ln["id"], "closed": ln["closed"],
                    "main": True, "star": ln["star"], "back": ln["width"] + .07 + 2 * ln["double"]})
        if ln["double"]:
            pts = ln["pts"]
            for s in (-1, 1):
                side = []
                for k, p in enumerate(pts):
                    a, b = pts[max(k - 1, 0)], pts[min(k + 1, len(pts) - 1)]
                    if ln["closed"] and k in (0, len(pts) - 1):
                        a, b = pts[-2], pts[1]
                    dx, dy = b[0] - a[0], b[1] - a[1]
                    d = math.hypot(dx, dy) or 1
                    off = ln["double"] * s
                    side.append((p[0] - dy / d * off, p[1] + dx / d * off))
                out.append({"pts": side, "half": [h * .42 for h in half], "values": ln["values"], "id": ln["id"],
                            "closed": ln["closed"], "main": False, "star": None, "back": 0})
    return out


def distance_to_lines(p, graph):
    """Noktanin kakma cizgilerine uzakligi (zemin ayrintisi cizgileri ortmesin)."""
    best = 1e9
    for ln in graph["lines"]:
        for a, b in zip(ln["pts"], ln["pts"][1:]):
            if abs(a[0] - p[0]) - best > 1 or abs(a[1] - p[1]) - best > 1:
                continue
            d2 = (b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2 or 1e-9
            t = max(0, min(1, ((p[0] - a[0]) * (b[0] - a[0]) + (p[1] - a[1]) * (b[1] - a[1])) / d2))
            best = min(best, math.dist(p, (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)) - ln["double"])
    return best
