"""GaitSync.cs'in birebir portu (yalniz olcum icin; blender gerekmez).

Kural GaitSync.cs'tedir. Burada degisiklik yapilirsa C# ciktisiyla yeniden karsilastirilmalidir.
"""
import math

MIN_GROUNDED, MIN_FLIGHT, MAX_RATE, MIN_LOCO, STOP, START = 0.3, 0.55, 1.25, 0.45, 0.10, 0.25
HYSTERESIS, SWITCH = 0.04, 0.35


def frac(v):
    return v - math.floor(v)


def clamp(v, lo, hi):
    return lo if v < lo else hi if v > hi else v


def toward(v, t, step):
    return t if abs(t - v) <= step else v + math.copysign(step, t - v)


class GaitSync:
    """gaits: [(sure, hiz, solBasis, solKalkis, sagBasis, sagKalkis)], yavastan hizliya."""

    def __init__(self, gaits, synced=True):
        self.g = [tuple(x) for x in gaits]
        self.n = len(self.g)
        self.e, self.o = [], []
        self.synced = synced
        for (_t, _v, a, b, c, d) in self.g:
            A, B, C = frac(b - a), frac(c - a), frac(d - a)
            if C < B - 1e-4 or C < 1e-4:
                C += 1.0
            if a == b or c == d or A <= 0 or A > B + 1e-3 or C > 1 + 1e-3:
                self.synced = False
            self.o.append(a)
            self.e.append([0.0, min(A, B), B, min(C, 1.0), 1.0])
        if not self.synced:
            self.o = [0.0] * self.n
            self.e = [[0.0, 1.0, 1.0, 1.0, 1.0] for _ in self.g]
        self.want = 0
        self.pos, self.loco, self.seg, self.f = 0.0, 0.0, 0, 0.0
        self.w, self.t = [0.0] * self.n, [0.0] * self.n
        self.rate = 0.0
        self._write()

    def step(self, speed, dt):
        while self.want + 1 < self.n and speed > self._mid(self.want) * (1.0 + HYSTERESIS):
            self.want += 1
        while self.want > 0 and speed < self._mid(self.want - 1) * (1.0 - HYSTERESIS):
            self.want -= 1
        self.pos = toward(self.pos, float(self.want), dt / SWITCH)
        low = (MIN_GROUNDED if self.synced and self.e[0][1] > 0.45 else MIN_FLIGHT) * self.g[0][1]
        want = max(MIN_LOCO, min(1.0, speed / low)) * clamp((speed - STOP) / (START - STOP), 0.0, 1.0)
        self.loco = toward(self.loco, want, dt / 0.12)
        self._advance(speed / max(self.loco, 0.05), dt)

    def _mid(self, i):
        return math.sqrt(self.g[i][1] * self.g[i + 1][1])

    def force(self, pos, loco, speed, dt):
        self.pos, self.loco = clamp(pos, 0.0, self.n - 1.0), loco
        self._advance(speed / max(loco, 0.05), dt)

    def _advance(self, speed, dt):
        before = self.w
        self.w = [0.0] * self.n
        a = min(int(self.pos), self.n - 1)
        b = min(a + 1, self.n - 1)
        t = self.pos - a
        self.w[a] += 1.0 - t
        self.w[b] += t
        natural = sum(w * g[1] for w, g in zip(self.w, self.g))
        speed = min(clamp(speed, 0.0, natural * 1.6), self.g[-1][1] * MAX_RATE)
        cyc = sum(self._dur(k, speed, natural) for k in range(4))
        self.rate = 1.0 / cyc if cyc > 1e-5 and speed > 1e-3 else 0.0
        if speed > 1e-3:
            left = dt
            contact = speed
            if self.synced and self.seg % 2 == 0 and dt > 1e-5:
                for i in range(self.n):
                    contact += ((self.w[i] - before[i]) / dt * self.g[i][1] * self.g[i][0] *
                                (self.e[i][self.seg + 1] - self.e[i][self.seg]) * (0.5 - self.f))
                contact = clamp(contact, speed * 0.3, speed * 2.0)
            for guard in range(32):
                if left <= 0:
                    break
                d = self._dur(self.seg, contact if guard == 0 else speed, natural)
                rest = d * (1.0 - self.f)
                if d > 1e-6 and left < rest:
                    self.f += left / d
                    break
                left -= rest
                self.seg, self.f = (self.seg + 1) % 4, 0.0
        self._write()

    def _dur(self, k, speed, natural):
        if speed < 1e-4:
            return 0.0
        travel = time = 0.0
        for i in range(self.n):
            part = self.w[i] * self.g[i][0] * (self.e[i][k + 1] - self.e[i][k])
            time += part
            travel += part * self.g[i][1]
        return travel / speed if k % 2 == 0 else time * natural / speed

    def _write(self):
        s = self.seg
        self.t = [frac(self.o[i] + self.e[i][s] + (self.e[i][s + 1] - self.e[i][s]) * self.f) for i in range(self.n)]
