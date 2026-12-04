# -*- coding: utf-8 -*-
"""
TempoBlade ses uretimi (Hat 2C). Parry eski (lisansi kullanicinin onayli) kliplerden duzenlenir; diger butun efektler burada
koddan sentezlenir. Indirme, dis kutuphane ya da yapay zeka uretimi yok. Kaynak ve lisans kaydi: Docs/design/ses-kaynaklari.md.

Kullanim (depo kokunden):
  py -3 Tools/SesUretim/sentez.py ornek [1,2,..]  -> Docs/design/ses-ornekleri/<grup>/*.ogg (kullaniciya dinletilen ornekler)
  py -3 Tools/SesUretim/sentez.py oyun            -> Assets/_Project/Audio/Sfx/**/*.ogg ve muzik katmani (+ .meta)

Ses karakteri (kullanici karari 2026-12-04): Parry'deki gibi agir, alt basli "gum" ve puruzlu celik; cam ya da astral tini
yok. Olcu olarak eski Parry: enerjinin cogu 150 Hz altinda, ustu gurultulu (spektral duzluk ~0,3). Saf sinuslerle kurulan ilk
denemeler bu yuzden "cam gibi" duyuldu.

Her ses deterministiktir (sabit tohum): ayni komut ayni dosyayi verir. Oyun klipleri tepe -1 dBFS'e normalize edilir; olaylar
arasi denge katalogdaki `volume` degerindedir (Resources/Audio/DefaultAudioCueCatalog.asset). Bicim: 44,1 kHz mono Ogg Vorbis
(ffmpeg libvorbis, q5).
"""
import hashlib
import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve, resample

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
GAME_DIR = os.path.join(ROOT, "Assets", "_Project", "Audio", "Sfx")
MUSIC = os.path.join(ROOT, "Assets", "_Project", "Resources", "Audio", "Music")
SAMPLE_DIR = os.path.join(ROOT, "Docs", "design", "ses-ornekleri")
KAYNAK = os.path.join(HERE, "kaynak")

# ---------------------------------------------------------------------------------------------- temel parcalar


def n_of(sec):
    return max(1, int(round(sec * SR)))


def t_of(n):
    return np.arange(n) / SR


def decay(n, t60, attack=0.0005):
    """Ustel sonum (t60: 60 dB dusus suresi) ve kisa yumusak giris."""
    t = t_of(n)
    env = np.exp(-6.9078 * t / max(1e-4, t60))
    a = max(1, n_of(attack))
    env[:a] *= np.linspace(0, 1, a)
    return env


def fade_out(x, sec):
    k = min(len(x), n_of(sec))
    if k > 1:
        x[-k:] *= np.linspace(1, 0, k) ** 2
    return x


def filt(x, kind, f, order=2):
    nyq = SR / 2
    if kind == "bp":
        lo, hi = f
        sos = butter(order, [max(20, lo) / nyq, min(hi, nyq * 0.98) / nyq], btype="band", output="sos")
    else:
        sos = butter(order, min(f, nyq * 0.98) / nyq, btype=kind, output="sos")
    return sosfilt(sos, x)


def noise(rng, n):
    return rng.standard_normal(n)


def modal(rng, dur, freqs, amps, t60s, attack=0.0004, jitter=0.0):
    """Kipli (modal) titresim: her kip bir sinus + kendi sonumu (tek basina "cam gibi"; steel() ile gurultuyle uyarilir)."""
    n = n_of(dur)
    t = t_of(n)
    out = np.zeros(n)
    for f, a, d in zip(freqs, amps, t60s):
        f = f * (1 + jitter * rng.uniform(-1, 1))
        if f >= SR * 0.47:
            continue
        out += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 2 * np.pi)) * decay(n, d, attack)
    return out


def chirp(dur, f0, f1, curve=1.0):
    """f0 -> f1 kayan sinus (curve>1: sona dogru hizlanir)."""
    n = n_of(dur)
    u = np.linspace(0, 1, n) ** curve
    f = f0 + (f1 - f0) * u
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def svf_bp(x, f_track, q):
    """Zamanla degisen bant gecirgen (durum degiskenli filtre). f_track: ornek basina merkez frekansi."""
    low = band = 0.0
    out = np.empty_like(x)
    damp = 1.0 / max(0.3, q)
    for i in range(len(x)):
        fc = 2 * np.sin(np.pi * min(f_track[i], SR * 0.22) / SR)
        high = x[i] - low - damp * band
        band += fc * high
        low += fc * band
        out[i] = band
    return out


def clicks(rng, n, count, span, hp=2500.0):
    """Kirilma: ilk `span` saniyede `count` adet mikro tik (cam/celik catlagi)."""
    out = np.zeros(n)
    for _ in range(count):
        at = int(rng.uniform(0, span) * SR)
        ln = n_of(rng.uniform(0.0006, 0.0018))
        if at + ln >= n:
            continue
        burst = noise(rng, ln) * np.hanning(ln) * rng.uniform(0.5, 1.0)
        out[at:at + ln] += burst
    return filt(out, "high", hp)


def room(rng, x, t60=0.6, wet=0.18, tone=5000.0, predelay=0.012):
    """Kisa, karanlik yanki. Kuru sesin sonuna kuyruk ekler."""
    ir_n = n_of(t60)
    ir = noise(rng, ir_n) * decay(ir_n, t60, attack=0.002)
    ir = filt(ir, "low", tone)
    ir = np.concatenate([np.zeros(n_of(predelay)), ir])
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    tail = fftconvolve(x, ir)
    y = np.zeros(len(tail))
    y[:len(x)] += x
    return y + wet * tail * (np.max(np.abs(x)) / (np.max(np.abs(tail)) + 1e-9))


def mix(*parts):
    """(dizi, gecikme_sn, kazanc) parcalarini toplar."""
    total = 0
    for arr, d, g in parts:
        total = max(total, n_of(d) + len(arr))
    out = np.zeros(total)
    for arr, d, g in parts:
        s = n_of(d) if d > 0 else 0
        out[s:s + len(arr)] += g * arr
    return out


def norm(x, peak_db=-1.0):
    m = np.max(np.abs(x)) + 1e-12
    return x / m * (10 ** (peak_db / 20))


def trim(x, floor_db=-60.0):
    """Sondaki sessizligi kirpar."""
    thr = np.max(np.abs(x)) * 10 ** (floor_db / 20)
    idx = np.nonzero(np.abs(x) > thr)[0]
    if len(idx) == 0:
        return x
    end = min(len(x), idx[-1] + n_of(0.01))
    return fade_out(x[:end].copy(), 0.008)


def load_wav_raw(path):
    import warnings
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        sr, x = wavfile.read(path)
    x = x.astype(np.float64)
    if x.ndim > 1:
        x = x.mean(axis=1)
    if sr != SR:
        x = resample(x, int(round(len(x) * SR / sr)))
    return x / (np.max(np.abs(x)) + 1e-12)


def pitch(x, ratio):
    """Perde kaydirma (hiz da degisir; AudioSource.pitch gibi). FFT ile yeniden ornekleme: tizde kirlenme olmaz."""
    return resample(x, max(1, int(round(len(x) / ratio))))


def rng_for(name, v=0):
    # hash() calistirmalar arasi degisir; harf toplami sabit tohum verir.
    return np.random.default_rng(sum(ord(c) * (i + 1) for i, c in enumerate(name)) * 7919 + v * 104729)


def S(fn, *args, v=0):
    return fn(rng_for(fn.__name__ + "".join(map(str, args)), v), *args)


# ---------------------------------------------------------------------------------------------- dolu ses parcalari

def steel(rng, dur, lo, hi, count, t60_lo, t60_hi, exc_sec=0.006):
    """Gurultuyle uyarilan yogun celik kipleri: saf ton degil, puruzlu ve dolu metal."""
    freqs = np.exp(rng.uniform(np.log(lo), np.log(hi), count))
    amps = rng.uniform(0.3, 1.0, count) * (lo / freqs) ** 0.35
    t60s = np.exp(rng.uniform(np.log(t60_lo), np.log(t60_hi), count))
    ir = modal(rng, dur, freqs, amps, t60s, attack=0.0002)
    k = n_of(exc_sec)
    exc = noise(rng, k) * decay(k, exc_sec * 0.8, 0.0001)
    return fftconvolve(exc, ir)[:n_of(dur)]


def punch(dur, f0, f1, t60):
    """Alcak "gum": asagi kayan govde vurusu."""
    return chirp(dur, f0, f1, 0.35) * decay(n_of(dur), t60, 0.0008)


def grit(rng, dur, band, t60):
    n = n_of(dur)
    return filt(noise(rng, n), "bp", band) * decay(n, t60, 0.0005)


def sat(x, drive=1.8):
    """Yumusak doygunluk: parcalari yapistirir, sesi dolgunlastirir."""
    return np.tanh(drive * x / (np.max(np.abs(x)) + 1e-9)) / np.tanh(drive)


def layers(*parts):
    """(dizi, gecikme, kazanc) parcalarini her birini normalize ederek toplar."""
    return mix(*[(norm(a), d, g) for a, d, g in parts])


# ---------------------------------------------------------------------------------------------- 1 Parry (eski klipten)
# Kullanici karari (2026-12-04): sentezlenen Parry'ler "cam gibi"; eski klipler daha tatmin edici, lisansi kullanici onayli.
#   Kusursuz: +2 yariton ve 3 kHz ustu +4 dB; ana vurustan onceki ~70 ms hava girisi kirpilir (vurus Parry aninda, "G2").
#     Katmanlari ayni klipten: "cat" = vurusun ilk 70 ms'inin ustu bir yariton daha tiz; "cinlama" = klibin 3,6-4,3 kHz'i.
#   Normal: -1 yariton, 3,2 kHz alcak gecirgen, 2 kHz ustu -3 dB, kuyruk kisa: daha az yogun. "Tok" = ayni klibin alt bandi.

PERFECT_PITCH = 2 ** (2 / 12)
NORMAL_PITCH = 2 ** (-1 / 12)
_old_cache = {}


def _old(name):
    if name not in _old_cache:
        _old_cache[name] = load_wav_raw(os.path.join(KAYNAK, name + ".wav"))
    return _old_cache[name].copy()


def _onset(x, thr_db=-6.0):
    env = np.abs(x)
    return int(np.argmax(env > env.max() * 10 ** (thr_db / 20)))


def _shelf(x, f, gain_db):
    return x + (10 ** (gain_db / 20) - 1) * filt(x, "high", f)


def _cut(x, start, sec):
    y = x[max(0, start):max(0, start) + n_of(sec)].copy()
    k = min(len(y), n_of(0.003))
    y[:k] *= np.linspace(0, 1, k)
    return y


def perfect_body(rng):
    x = _old("PerfectParryVFX")
    y = _cut(x, _onset(x) - n_of(0.006), 0.83)
    return trim(fade_out(_shelf(pitch(y, PERFECT_PITCH), 3000, 4.0), 0.15))


def parry_crack(rng):
    x = _old("PerfectParryVFX")
    y = _cut(x, _onset(x) - n_of(0.002), 0.07)
    return fade_out(filt(pitch(y, PERFECT_PITCH * 1.26), "high", 3500, order=4), 0.02)


def parry_ring(rng):
    x = _old("PerfectParryVFX")
    y = pitch(_cut(x, _onset(x), 0.75), PERFECT_PITCH)
    return fade_out(filt(y, "bp", (3600 * PERFECT_PITCH, 4300 * PERFECT_PITCH), order=3), 0.2)


def parry_body(rng):
    x = _old("ParryVFX")
    y = filt(pitch(_cut(x, _onset(x) - n_of(0.004), 0.45), NORMAL_PITCH), "low", 3200)
    return trim(fade_out(_shelf(y, 2000, -3.0), 0.12))


def parry_thud(rng):
    x = _old("ParryVFX")
    y = pitch(_cut(x, _onset(x) - n_of(0.004), 0.25), NORMAL_PITCH)
    return fade_out(filt(y, "low", 260, order=3), 0.06)


# Katalog ses duzeyleri; oyundaki katman carpanlari (AudioRouting: Ring 0,7 @15 ms, Thud 0,9) ayrica uygulanir.
PERFECT_LEVELS = (1.0, 0.55, 0.45)  # govde, Crack, Ring
NORMAL_LEVELS = (0.8, 0.35)          # govde, Thud


def perfect_composite(v=0):
    b, c, r = PERFECT_LEVELS
    return layers((S(perfect_body, v=v), 0, b), (S(parry_crack, v=v), 0, c), (S(parry_ring, v=v), 0.015, 0.7 * r))


def normal_composite(v=0):
    b, t = NORMAL_LEVELS
    return layers((S(parry_body, v=v), 0, b), (S(parry_thud, v=v), 0, 0.9 * t))


# ---------------------------------------------------------------------------------------------- 2 Odaklanmis Parry

def focus_tin(rng):
    """Odak geri geldi: kucuk, kuru bir celik "tik"; kisik calar, bilgi verir ama cinlamaz."""
    x = layers((steel(rng, 0.14, 2200, 8000, 40, 0.02, 0.07, 0.012), 0, 0.8),
               (grit(rng, 0.06, (2500, 10000), 0.035), 0, 0.9), (punch(0.08, 300, 150, 0.06), 0, 0.6))
    return fade_out(sat(x, 1.4), 0.02)


def focus_start(rng):
    """Odakli Parry baslangici: ince, hizli hava kesisi."""
    n = n_of(0.09)
    return svf_bp(noise(rng, n), np.linspace(2200, 6500, n), 3.0) * np.sin(np.linspace(0, np.pi, n)) ** 1.5


# ---------------------------------------------------------------------------------------------- 3 Dash ("hava yirtigi")

def _wind(rng, dur, f_lo, f_hi, q, rise=0.35):
    n = n_of(dur)
    u = np.linspace(0, 1, n)
    track = np.where(u < rise, f_lo + (f_hi - f_lo) * (u / rise) ** 0.7,
                     f_hi - (f_hi - f_lo) * 0.8 * np.clip((u - rise) / (1 - rise), 0, 1) ** 0.8)
    env = np.where(u < rise, (u / rise) ** 1.6, np.clip(1 - (u - rise) / (1 - rise), 0, 1) ** 2.2)
    return filt(svf_bp(noise(rng, n), track, q), "low", min(9000, f_hi * 2.5)) * env


def dash(rng):
    """Kullanici secimi B: ruzgar + yerinden oynayan havanin alcak "vumm"u + kisa kopma."""
    n = n_of(0.26)
    whump = chirp(0.26, 120, 50, 0.6) * decay(n, 0.17, 0.010)
    snap = filt(noise(rng, n_of(0.008)), "bp", (600, 2500)) * np.hanning(n_of(0.008))
    return fade_out(mix((_wind(rng, 0.26, 300, 1900, 4.5, 0.22), 0, 1.0), (whump, 0, 0.8), (snap, 0, 0.35)), 0.03)


# ---------------------------------------------------------------------------------------------- 4 Vurus katmanlari
# EnemyHurt = et (govde); katmanlar LayerHitCut (kesik) ve LayerHitMetal (metal). Uc ses ayni anda calar.

def hit_flesh(rng):
    n = n_of(0.16)
    thump = chirp(0.16, 150, 80, 0.5) * decay(n, 0.1, 0.001)
    wet = filt(noise(rng, n), "bp", (250, 1100)) * decay(n, 0.05, 0.002)
    smack = filt(noise(rng, n_of(0.01)), "bp", (700, 3000)) * np.hanning(n_of(0.01))
    return fade_out(mix((thump, 0, 1.0), (wet, 0.002, 0.6), (smack, 0, 0.5)), 0.02)


def hit_cut(rng):
    n = n_of(0.06)
    x = svf_bp(noise(rng, n), np.linspace(9000, 2500, n), 2.2) * decay(n, 0.05, 0.0008)
    return fade_out(x + 0.4 * clicks(rng, n, 2, 0.002, hp=4000), 0.01)


def hit_metal(rng):
    """Bicagin dusman zirhina degisi: kisa, puruzlu celik (saf ton degil)."""
    return fade_out(steel(rng, 0.1, 1300, 6500, 18, 0.02, 0.07, 0.002), 0.015)


HIT_LEVELS = (0.7, 1.0, 0.3)  # et, kesik, metal (katalog)


def hit_composite(v=0):
    fl, cu, me = HIT_LEVELS
    return layers((S(hit_flesh, v=v), 0, fl), (S(hit_cut, v=v), 0, cu), (S(hit_metal, v=v), 0.003, me))


# ---------------------------------------------------------------------------------------------- 5 Tempo kademeleri
# Kademe yukseldikce darbe agirlasir: T1 tek kilic vurusu, T2 cift vurus ("da-dum"), T3 agir carpma + Parry'nin cati.
# Dusus (yalniz hasarla): bogulan, asagi kayan "vumm".

def _tier_hit(rng, size):
    dur = 0.45 + 0.25 * size
    return layers((punch(dur, 95 + 10 * size, 46 - 4 * size, 0.22 + 0.15 * size), 0, 1.0),
                  (steel(rng, dur, 700, 5000 + 1500 * size, 40, 0.06, 0.25 + 0.12 * size), 0, 0.8 + 0.1 * size),
                  (grit(rng, dur, (1500, 9000), 0.08 + 0.05 * size), 0, 0.6))


def tier_up(rng, tier):
    if tier == 1:
        x = _tier_hit(rng, 0)
    elif tier == 2:
        x = layers((_tier_hit(rng, 1), 0, 1.0), (_tier_hit(rng, 0), 0.085, 0.6))
    else:
        x = layers((_tier_hit(rng, 2), 0, 1.0), (_tier_hit(rng, 1), 0.07, 0.55), (S(parry_crack), 0, 0.45),
                   (punch(0.9, 70, 30, 0.7), 0, 0.8))
    return fade_out(sat(room(rng, x, 0.8, 0.14, 4000), 1.7 + 0.2 * tier), 0.08)


def tier_down(rng):
    n = n_of(0.5)
    t = t_of(n)
    whomp = chirp(0.5, 110, 38, 0.5) * decay(n, 0.4, 0.004)
    track = 2400 * (0.15 ** np.clip(t / 0.4, 0, 1))
    close = svf_bp(noise(rng, n), track, 2.0) * decay(n, 0.35, 0.01)
    x = layers((whomp, 0, 1.0), (close, 0, 0.5), (filt(steel(rng, 0.3, 500, 2500, 20, 0.04, 0.15), "low", 2000), 0, 0.4))
    return fade_out(sat(x, 1.5), 0.08)


# ---------------------------------------------------------------------------------------------- 6 Arena nesneleri

def slab_crack(rng):
    """Civiye vuruldu: tas catirtisi + zincir gerilmesi; uyari suresi (0,75 sn) boyunca sikisan catirti."""
    n = n_of(0.7)
    t = t_of(n)
    grains = np.zeros(n)
    for at in np.sort(rng.uniform(0, 0.62, 40) ** 0.7 * 0.62):
        ln = n_of(rng.uniform(0.002, 0.008))
        i = n_of(at)
        if i + ln < n:
            grains[i:i + ln] += noise(rng, ln) * np.hanning(ln) * rng.uniform(0.3, 1.0)
    grains = filt(grains, "bp", (300, 4000))
    creak_f = 140 * (1 + 0.5 * np.clip(t / 0.6, 0, 1))
    creak = svf_bp(noise(rng, n) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * np.cumsum(creak_f) / SR))), creak_f * 6, 8.0)
    chain = steel(rng, 0.7, 300, 1800, 24, 0.15, 0.6, 0.03)
    x = mix((grains, 0, 1.0), (creak * np.clip(t / 0.3, 0, 1), 0, 0.35), (norm(chain) * np.clip(t / 0.4, 0, 1), 0, 0.3))
    return fade_out(filt(x, "low", 4500), 0.05)


def slab_impact(rng):
    n = n_of(0.9)
    boom = chirp(0.9, 62, 32, 0.6) * decay(n, 0.6, 0.002)
    body = filt(noise(rng, n), "low", 1400) * decay(n, 0.25, 0.001)
    rubble = np.zeros(n)
    for at in np.sort(rng.uniform(0.02, 0.55, 30)):
        ln = n_of(rng.uniform(0.003, 0.015))
        i = n_of(at)
        rubble[i:i + ln] += noise(rng, ln) * np.hanning(ln) * rng.uniform(0.2, 0.7) * (1 - at / 0.6)
    rubble = filt(rubble, "bp", (400, 5000))
    crack = filt(noise(rng, n_of(0.02)), "bp", (1500, 6000)) * decay(n_of(0.02), 0.015)
    x = filt(mix((boom, 0, 1.0), (body, 0, 0.8), (rubble, 0.03, 0.5), (crack, 0, 0.6)), "low", 6000)
    return fade_out(sat(room(rng, x, 1.1, 0.2, 2500), 1.4), 0.1)


def crystal_hit(rng):
    """Siper kristaline vurus: tok bir carpma + kisa, puruzlu tini; perde oyunda vurus sayisiyla yukselir."""
    x = layers((punch(0.3, 170, 90, 0.16), 0, 1.0), (steel(rng, 0.45, 900, 6000, 50, 0.05, 0.25, 0.015), 0, 0.8),
               (grit(rng, 0.15, (1200, 8000), 0.08), 0, 0.9))
    return fade_out(sat(room(rng, x, 0.5, 0.12, 4000), 1.5), 0.06)


def crystal_shatter(rng):
    """Kristal kirildi: agir "kirt" + yayilan kaba parca yagmuru (gurultu taneleri, cinlamasiz)."""
    n = n_of(0.8)
    debris = np.zeros(n)
    for _ in range(45):
        at = rng.uniform(0, 1) ** 2 * 0.6
        ln = n_of(rng.uniform(0.004, 0.02))
        i = n_of(at)
        if i + ln < n:
            band = rng.uniform(900, 3000)
            g = filt(noise(rng, ln), "bp", (band, band * 3)) * np.hanning(ln)
            debris[i:i + ln] += g * rng.uniform(0.2, 0.8) * (1 - at / 0.7)
    x = layers((punch(0.5, 140, 50, 0.3), 0, 1.0), (grit(rng, 0.15, (1200, 9000), 0.09), 0, 0.9),
               (debris, 0.006, 0.8), (steel(rng, 0.3, 800, 5000, 30, 0.03, 0.15), 0, 0.5))
    return fade_out(sat(room(rng, x, 0.9, 0.18, 4000), 1.6), 0.1)


def rift_fall(rng):
    """Yariga dusus: asagi kayan, uzaklasan dusus ugultusu + derinden gelen bosluk."""
    n = n_of(1.2)
    t = t_of(n)
    track = 1800 * (0.12 ** np.clip(t / 1.0, 0, 1))
    whoosh = svf_bp(noise(rng, n), track, 3.0) * (np.clip(t / 0.06, 0, 1) * np.exp(-2.6 * t))
    void = np.sin(2 * np.pi * np.cumsum(70 * (0.75 ** np.clip(t, 0, 1))) / SR) * np.sin(np.pi * np.clip(t / 1.2, 0, 1)) ** 2
    x = mix((filt(whoosh, "low", 5000), 0, 1.0), (void, 0, 0.45))
    return fade_out(room(rng, x, 1.4, 0.3, 2000, predelay=0.04), 0.15)


# ---------------------------------------------------------------------------------------------- 6b Boss senaryolari (Hat 3F)

def clock_tick(rng, tock=0):
    """Saniye Bekcisi'nin ibresi: kuru, agir tahta-metal tik (cam degil). Govde: kisa alcak "tok" + puruzlu mandal metali.
    tock=1 bir ton alcak ikinci vurus (tik/tak): ritim iki vurusluk duyulur."""
    f = 0.84 if tock else 1.0
    body = punch(0.09, 260 * f, 120 * f, 0.05)
    latch = steel(rng, 0.12, 1400 * f, 5200 * f, 18, 0.012, 0.05, exc_sec=0.002)
    click = grit(rng, 0.02, (2500, 9000), 0.008)
    x = layers((body, 0, 1.0), (latch, 0.001, 0.55), (click, 0, 0.5))
    return fade_out(room(rng, sat(x, 1.4), 0.35, 0.12, 3500, predelay=0.006), 0.02)


def second_freeze(rng):
    """Saniye ani: zaman durur. Asagi cekilen, bogulan ugultu + durmus bir catirti; sonunda bosluk."""
    n = n_of(1.1)
    t = t_of(n)
    track = 2600 * (0.08 ** np.clip(t / 0.5, 0, 1))
    suck = svf_bp(noise(rng, n), track, 2.5) * np.clip(t / 0.03, 0, 1) * np.exp(-3.2 * t)
    low = np.sin(2 * np.pi * np.cumsum(90 * (0.55 ** np.clip(t / 0.6, 0, 1))) / SR) * np.exp(-2.2 * t)
    hit = layers((punch(0.35, 120, 45, 0.22), 0, 1.0), (steel(rng, 0.4, 600, 3000, 22, 0.05, 0.25), 0.002, 0.35))
    x = mix((filt(suck, "low", 6000), 0, 0.8), (low, 0, 0.5), (hit, 0, 0.9))
    return fade_out(room(rng, x, 1.6, 0.32, 2400, predelay=0.03), 0.2)


def rift_open(rng):
    """Bes Yuk: vurusun dustugu serit yarilir. Tas catlamasi + zeminin coken derin gumbuetisi + yariga akan ugultu."""
    n = n_of(1.4)
    t = t_of(n)
    crack = layers((grit(rng, 0.18, (800, 7000), 0.07), 0, 1.0), (steel(rng, 0.25, 300, 1800, 26, 0.03, 0.12), 0.002, 0.4))
    boom = punch(0.9, 95, 32, 0.6)
    track = 900 * (0.15 ** np.clip(t / 1.2, 0, 1))
    pour = svf_bp(noise(rng, n), track, 3.0) * np.clip((t - 0.1) / 0.2, 0, 1) * np.exp(-1.8 * t)
    x = mix((crack, 0, 1.0), (boom, 0.02, 0.9), (filt(pour, "low", 3000), 0.05, 0.5))
    return fade_out(room(rng, sat(x, 1.5), 1.3, 0.25, 2200, predelay=0.03), 0.2)


# ---------------------------------------------------------------------------------------------- 7 Muzik katmani

def perc_tick(rng):
    n = n_of(0.05)
    return fade_out(filt(noise(rng, n), "bp", (4500, 12000)) * decay(n, 0.03, 0.0005), 0.005)


def perc_pulse(rng):
    n = n_of(0.22)
    x = chirp(0.22, 95, 48, 0.4) * decay(n, 0.16, 0.002)
    k = n_of(0.006)
    x[:k] += 0.3 * filt(noise(rng, k), "bp", (1500, 5000)) * np.hanning(k)
    return fade_out(x, 0.02)


def beat_map(path, bpm_guess=166.0):
    """Ellis (2007) dinamik programlamali vurus izleyici; titreme sonra komsu 17 vurusa oturan dogruyla temizlenir."""
    from scipy.signal import stft
    x = load_wav_raw(path)
    hop = 256
    fps = SR / hop
    _, _, z = stft(x, SR, nperseg=2048, noverlap=2048 - hop)
    s = np.log1p(np.abs(z[:70]) * 100)
    onset = np.maximum(0, np.diff(s, axis=1)).sum(0)
    onset = np.maximum(onset - np.convolve(onset, np.ones(64) / 64, "same"), 0)
    onset /= onset.std() + 1e-9
    period = 60.0 / bpm_guess * fps
    score = onset.copy()
    back = np.zeros(len(onset), dtype=int) - 1
    lo, hi = int(period * 0.5), int(period * 2)
    for i in range(hi, len(onset)):
        prev = np.arange(i - hi, i - lo)
        cand = score[prev] - 100.0 * np.log((i - prev) / period) ** 2
        j = int(np.argmax(cand))
        score[i] = onset[i] + cand[j]
        back[i] = prev[j]
    i = int(np.argmax(score[-int(period * 2):])) + len(score) - int(period * 2)
    beats = []
    while i >= 0:
        beats.append(i)
        i = back[i]
    beats = np.array(beats[::-1]) / fps + (2048 / 2) / SR
    idx = np.arange(len(beats))
    smooth = np.empty_like(beats)
    for i in idx:
        lo, hi = max(0, i - 8), min(len(beats), i + 9)
        smooth[i] = np.polyval(np.polyfit(idx[lo:hi], beats[lo:hi], 1), i)
    return smooth


def layer_hits(tier, beat_index, period):
    """Kademe -> bu vurusta calacak katman sesleri (vurusa gore gecikme, klip, muzige gore kazanc).
    C# MusicLayerRules.Hits ile ayni sayilar."""
    tick, pulse = norm(S(perc_tick)), norm(S(perc_pulse))
    hits = []
    if tier >= 1:
        hits.append((period * 0.5, tick, 0.29))
    if tier >= 2:
        hits.append((0.0, pulse, 0.55 if beat_index % 2 == 0 else 0.33))
        hits.append((period * 0.75, tick, 0.15))
    return hits


def music_preview(track, start, seconds, tiers, music_gain=0.55):
    x = load_wav_raw(os.path.join(MUSIC, f"BGM_{track}.wav"))
    beats = beat_map(os.path.join(MUSIC, f"BGM_{track}.wav"))
    seg = x[n_of(start):n_of(start + seconds)] * music_gain
    part = seconds / len(tiers)
    out = np.zeros(len(seg) + SR)
    out[:len(seg)] += seg
    for i, b in enumerate(beats):
        rel = b - start
        if rel < 0 or rel >= seconds:
            continue
        tier = tiers[min(len(tiers) - 1, int(rel / part))]
        per = beats[i + 1] - b if i + 1 < len(beats) else 0.36
        for at, clip, g in layer_hits(tier, i, per):
            k = n_of(rel + at)
            out[k:k + len(clip)] += g * music_gain * clip[:len(out) - k]
    return out


# ---------------------------------------------------------------------------------------------- yazma

def ffmpeg_ogg(x, path, quality=5):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    fd, tmp = tempfile.mkstemp(suffix=".wav")
    os.close(fd)
    try:
        wavfile.write(tmp, SR, pcm)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", str(quality),
                        "-map_metadata", "-1", path], check=True)
    finally:
        os.remove(tmp)


def seq(*items, gap=0.55):
    """Ornek dosyasi: sesleri araya sessizlik koyarak art arda dizer."""
    parts, at = [], 0.0
    for x in items:
        parts.append((x, at, 1.0))
        at += len(x) / SR + gap
    return mix(*parts)


def guid_for(rel):
    return hashlib.md5(("TempoBlade/2C/" + rel.replace("\\", "/")).encode("utf-8")).hexdigest()


AUDIO_META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 0.7
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

TEXT_META = """fileFormatVersion: 2
guid: {guid}
TextScriptImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_meta(path, template, **kw):
    """Unity .meta: GUID yoldan turetilir (yeniden uretimde ayni kalir); var olan dosyaya dokunmaz."""
    meta = path + ".meta"
    rel = os.path.relpath(path, ROOT)
    if not os.path.exists(meta):
        with open(meta, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(template.format(guid=guid_for(rel), **kw))
    folder = os.path.dirname(path)
    while os.path.normcase(folder) != os.path.normcase(os.path.join(ROOT, "Assets")) and not os.path.exists(folder + ".meta"):
        with open(folder + ".meta", "w", encoding="utf-8", newline="\n") as fh:
            fh.write(FOLDER_META.format(guid=guid_for(os.path.relpath(folder, ROOT))))
        folder = os.path.dirname(folder)
    return guid_for(rel) if not os.path.exists(meta) else read_guid(meta)


def read_guid(meta):
    with open(meta, encoding="utf-8") as fh:
        for line in fh:
            if line.startswith("guid:"):
                return line.split(":", 1)[1].strip()
    return None


# ---------------------------------------------------------------------------------------------- ornekler

def samples(groups=None):
    out = {}
    want = lambda g: groups is None or g in groups
    if want("1"):
        out["1-parry/kusursuz_ve_normal.ogg"] = seq(perfect_composite(), normal_composite(), perfect_composite(1),
                                                    normal_composite(1))
        out["1-parry/eski_kusursuz_ve_normal.ogg"] = seq(trim(_old("PerfectParryVFX")), trim(_old("ParryVFX")))
    if want("2"):
        out["2-odak/tin.ogg"] = seq(*[S(focus_tin, v=v) for v in range(3)], gap=0.7)
    if want("3"):
        out["3-dash/dash.ogg"] = seq(*[S(dash, v=v) for v in range(4)], gap=0.35)
    if want("4"):
        chain = mix(*[(hit_composite(v), 0.14 * v, 1.0) for v in range(4)])
        out["4-vurus/vurus.ogg"] = seq(*[hit_composite(v) for v in range(3)], chain, gap=0.45)
    if want("5"):
        out["5-tempo/kademe_T1_T2_T3_ve_dusus.ogg"] = seq(S(tier_up, 1), S(tier_up, 2), S(tier_up, 3), S(tier_down))
    if want("6"):
        out["6-arena/levha_catirti_ve_carpma.ogg"] = mix((norm(S(slab_crack)), 0, 0.8), (norm(S(slab_impact)), 1.03, 1.0))
        hits = [S(crystal_hit, v=v) for v in range(3)]
        out["6-arena/kristal_3vurus_ve_kirilma.ogg"] = seq(hits[0], pitch(hits[1], 1.12), pitch(hits[2], 1.12 ** 2),
                                                           S(crystal_shatter), gap=0.35)
        out["6-arena/yariga_dusus.ogg"] = S(rift_fall)
    if want("7"):
        out["7-muzik/savas_T0_T1_T2.ogg"] = music_preview("BladeInMotion", 60.0, 24.0, [0, 1, 2])
    for rel, x in out.items():
        path = os.path.join(SAMPLE_DIR, rel)
        ffmpeg_ogg(norm(x, -1.0), path, quality=3 if rel.startswith("7-") else 5)
        print(rel, f"{len(x) / SR:.2f} sn", os.path.getsize(path), "bayt")


# ---------------------------------------------------------------------------------------------- oyun dosyalari
# (Audio/Sfx altinda yol, uretici, ek arguman, varyasyon). Eski klipten gelenler tek dosya (varyasyonu oyunda pitch verir).
GAME = [
    ("Parry/PerfectParry_Body", perfect_body, (), 1),
    ("Parry/PerfectParry_Crack", parry_crack, (), 1),
    ("Parry/PerfectParry_Ring", parry_ring, (), 1),
    ("Parry/Parry_Body", parry_body, (), 1),
    ("Parry/Parry_Thud", parry_thud, (), 1),
    ("Parry/Focus_Tin", focus_tin, (), 2),
    ("Parry/Focus_Start", focus_start, (), 2),
    ("Dash/Dash", dash, (), 4),
    ("Hit/Hit_Flesh", hit_flesh, (), 4),
    ("Hit/Hit_Cut", hit_cut, (), 4),
    ("Hit/Hit_Metal", hit_metal, (), 3),
    ("Tempo/TierUp_T1", tier_up, (1,), 1),
    ("Tempo/TierUp_T2", tier_up, (2,), 1),
    ("Tempo/TierUp_T3", tier_up, (3,), 1),
    ("Tempo/TierDown", tier_down, (), 1),
    ("Arena/Slab_Crack", slab_crack, (), 1),
    ("Arena/Slab_Impact", slab_impact, (), 2),
    ("Arena/Crystal_Hit", crystal_hit, (), 2),
    ("Arena/Crystal_Shatter", crystal_shatter, (), 1),
    ("Arena/Rift_Fall", rift_fall, (), 1),
    ("Boss/Clock_Tick", clock_tick, (0,), 1),
    ("Boss/Clock_Tock", clock_tick, (1,), 1),
    ("Boss/Second_Freeze", second_freeze, (), 1),
    ("Boss/Rift_Open", rift_open, (), 1),
]


def game():
    total = 0
    guids = {}
    for rel, fn, args, count in GAME:
        names = []
        for v in range(count):
            x = trim(norm(S(fn, *args, v=v)))
            name = rel + (f"_{v + 1:02d}" if count > 1 else "") + ".ogg"
            path = os.path.join(GAME_DIR, name)
            ffmpeg_ogg(norm(x, -1.0), path)
            names.append(write_meta(path, AUDIO_META, load=0))
            total += os.path.getsize(path)
            print(f"Sfx/{name:34s} {len(x) / SR:6.3f} sn {os.path.getsize(path):7d} bayt")
        guids[rel] = names
    layer_dir = os.path.join(MUSIC, "Katman")
    for name, fn in (("Perc_Tick", perc_tick), ("Perc_Pulse", perc_pulse)):
        path = os.path.join(layer_dir, name + ".ogg")
        ffmpeg_ogg(norm(trim(S(fn)), -1.0), path)
        guids["Katman/" + name] = [write_meta(path, AUDIO_META, load=0)]
        total += os.path.getsize(path)
        print("Katman/" + name, os.path.getsize(path), "bayt")
    beats = beat_map(os.path.join(MUSIC, "BGM_BladeInMotion.wav"))
    path = os.path.join(layer_dir, "BGM_BladeInMotion_vurus.txt")
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("# Tools/SesUretim/sentez.py oyun: BGM_BladeInMotion vurus anlari (sn), parcanin basindan\n")
        fh.write("\n".join(f"{b:.4f}" for b in beats) + "\n")
    write_meta(path, TEXT_META)
    print("Katman/" + os.path.basename(path), len(beats), "vurus")
    print("toplam", total, "bayt")
    return guids


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "ornek"
    if cmd == "ornek":
        samples(set(sys.argv[2].split(",")) if len(sys.argv) > 2 else None)
    elif cmd == "oyun":
        for k, v in game().items():
            print("GUID", k, " ".join(v))
    else:
        print("bilinmeyen komut:", cmd)
        sys.exit(2)
