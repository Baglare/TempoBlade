# Hat 3F: boss verisini senaryolara baglar (yazi-masasi-2.md bolum 4). Tekrar calistirilabilir (ayni sonucu verir).
# Unity'yi acmadan YAML'i duzenler: ad, senaryo turu (v3Script), repikler (v3Lines), faz listesi (v3Phases) ve arena.
# Kullanim: py -3 Tools/Balance/bosslar_uygula.py   (depo kokunden)
import json, os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
P = os.path.join(ROOT, "Assets", "_Project", "ScriptableObjects")


def q(s):
    return json.dumps(s, ensure_ascii=True)


CRLF = {}


def read(p):
    with open(p, encoding="utf-8", newline="") as f:
        s = f.read()
    CRLF[p] = "\r\n" in s
    return s.replace("\r\n", "\n")


def write(p, s):
    if CRLF.get(p):
        s = s.replace("\n", "\r\n")
    with open(p, "w", encoding="utf-8", newline="") as f:
        f.write(s)


def set_scalar(s, key, value):
    pat = re.compile(r"(\n  " + re.escape(key) + r": )([^\n]*)")
    if not pat.search(s):
        raise SystemExit("alan yok: " + key)
    return pat.sub(lambda m: m.group(1) + value, s, count=1)


def strip_block(s, key):
    """Ust duzey 'key:' blogunu (alt satirlariyla) siler."""
    m = re.search(r"\n  " + re.escape(key) + r":[^\n]*(\n(  [ -][^\n]*))*", s)
    return s[: m.start()] + s[m.end():] if m else s


def set_block(s, key, body):
    s = strip_block(s, key)
    if not s.endswith("\n"):
        s += "\n"
    return s + "  " + key + ":" + body + "\n"


def lines_yaml(lines):
    if not lines:
        return " []"
    out = ""
    for k, t in lines:
        out += "\n  - key: " + k + "\n    text: " + q(t)
    return out


def profile(name, display, kind, lines):
    p = os.path.join(P, "Bosses", name + ".asset")
    s = read(p)
    s = set_scalar(s, "displayName", q(display))
    s = set_block(s, "v3Script", " " + str(kind))
    s = set_block(s, "v3Lines", lines_yaml(lines))
    write(p, s)
    print("profil:", name, "senaryo", kind)


def enemy(path, display):
    p = os.path.join(P, "Enemies", path + ".asset")
    s = read(p)
    s = set_scalar(s, "enemyName", q(display))
    write(p, s)
    print("dusman:", path)


KEEPER = [
    ("giris", "Daha do\u011fmad\u0131n. Geri d\u00f6n."),
    ("alan", "Bu saniye senin de\u011fil."),
    ("donma", "Dur."),
    ("olum", "Saniye... kapanm\u0131yor."),
]


def main():
    profile("Boss_YerTutucu_IlkBuyukBoss", "Saniye Bek\u00e7isi", 1, KEEPER)
    enemy("YerTutucu/Enemy_YerTutucu_IlkBuyukBoss", "Saniye Bek\u00e7isi")


if __name__ == "__main__":
    main()
