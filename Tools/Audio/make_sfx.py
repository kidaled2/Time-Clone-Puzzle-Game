"""Synthesises Temporal Echo's sound effects from scratch (numpy only, no samples or recordings).

    python Tools/Audio/make_sfx.py <output folder>

Rendered at 96 kHz and saved as 48 kHz stereo, so FM and saturation do not alias. Each sound is seeded by its
name, so the files are reproducible. Crate_Push comes in two weights: Wood and Heavy.
"""
import os
import sys
import wave
import zlib

import numpy as np

SR = 96000  # render rate
OUT_SR = 48000
rng = np.random.default_rng(0)


# ---------------------------------------------------------------- building blocks

def t(sec):
    return np.arange(int(SR * sec)) / SR


def convolve(x, h):
    n = len(x) + len(h) - 1
    m = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(h, m), m)[:n]


def tilt(x, lo=None, hi=None, order=2):
    """Zero-phase Butterworth-shaped high-pass (lo) and low-pass (hi)."""
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / SR), 1e-3)
    g = np.ones(len(f))
    if lo:
        g /= np.sqrt(1 + (lo / f) ** (2 * order))
    if hi:
        g /= np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def unit(x):
    return x / (np.sqrt(np.mean(x ** 2)) + 1e-9)


def ad(sec, attack, decay):
    q = t(sec)
    rise = np.clip(q / attack, 0, 1)
    return rise * rise * (3 - 2 * rise) * np.exp(-np.maximum(q - attack, 0) / decay)


def curve(sec, *points):
    """Smooth envelope through (time, value) points."""
    q = t(sec)
    a = np.array(points, float)
    i = np.clip(np.searchsorted(a[:, 0], q, side="right") - 1, 0, len(a) - 2)
    u = np.clip((q - a[i, 0]) / (a[i + 1, 0] - a[i, 0]), 0, 1)
    u = u * u * (3 - 2 * u)
    return a[i, 1] + (a[i + 1, 1] - a[i, 1]) * u


def phase(freq):
    return 2 * np.pi * np.cumsum(freq) / SR


def air(sec, centre, width):
    """Noise whose band follows centre (Hz, array); width is in octaves."""
    n, size, hop = int(SR * sec), 2048, 512
    src = rng.standard_normal(n + 2 * size)
    out = np.zeros(n + 2 * size)
    win = np.hanning(size)
    f = np.maximum(np.fft.rfftfreq(size, 1 / SR), 20)
    for i in range(0, n + size, hop):
        c = centre[min(max(i - size // 2, 0), n - 1)]
        g = np.exp(-0.5 * (np.log2(f / c) / width) ** 2)
        out[i:i + size] += np.fft.irfft(np.fft.rfft(src[i:i + size] * win) * g) * win
    return unit(out[size:size + n])


def saw(freq, cutoff, voices=5, spread=0.007, res=0.0):
    """Detuned band-limited saws through a moving low-pass, as a stereo pair."""
    out = np.zeros((len(freq), 2))
    for v in range(voices):
        d = 0 if voices == 1 else (v / (voices - 1) - 0.5) * 2
        ph = phase(freq * (1 + spread * d)) + rng.uniform(0, 6.28)
        s = np.zeros(len(freq))
        for k in range(1, 60):
            fk = freq * k
            if fk.min() > 15000:
                break
            r = fk / cutoff
            s += np.sin(k * ph) / k * (fk < 17000) * (1 / np.sqrt(1 + r ** 6) + res * np.exp(-0.5 * (np.log2(r) / 0.16) ** 2))
        a = (d * 0.8 + 1) * np.pi / 4
        out += s[:, None] * [np.cos(a), np.sin(a)]
    return out / np.sqrt(voices)


def servo(freq, depth):
    """Small geared motor: FM tone, gear whine and brush noise."""
    ph = phase(freq)
    tone = np.sin(ph + depth * np.sin(2.01 * ph) + 0.4 * depth * np.sin(5.02 * ph))
    whine = np.sin(6.97 * ph + 0.8 * np.sin(ph)) * 0.22 + np.sin(11.03 * ph) * 0.08
    brush = air(len(freq) / SR, freq * 9, 0.6) * (0.6 + 0.4 * np.sin(2 * ph)) * 0.16
    return tone * 0.6 + whine + brush


PLATE = (1.0, 1.52, 1.98, 2.44, 2.89, 3.51, 4.17, 4.96, 5.83, 6.71, 7.9, 9.3)


def struck(sec, base, ratios, ring, soft, damping=0.8, bright=0.8):
    """Object hit by a contact pulse. ring: decay of the lowest mode, soft: contact time in seconds."""
    q = t(sec)
    body = np.zeros(len(q))
    for i, r in enumerate(ratios):
        for side in (-1, 1):  # slightly split mode pairs beat like a real plate
            f = base * r * (1 + side * rng.uniform(0.0008, 0.004))
            if f < 16000:
                body += np.sin(2 * np.pi * f * q + rng.uniform(0, 6.28)) * np.exp(-q / (ring * r ** -damping)) * r ** -bright * rng.uniform(0.7, 1.1)
    m = max(int(soft * SR), 4)
    pulse = np.hanning(m) * (1 + 0.5 * rng.standard_normal(m))
    x = convolve(body, pulse)[:len(q)]
    return x / np.max(np.abs(x))


def thump(sec, f0, f1, decay):
    q = t(sec)
    return np.sin(phase(f1 + (f0 - f1) * np.exp(-q / 0.018))) * ad(sec, 0.0015, decay)


class Mix:
    def __init__(self, sec):
        self.dry = np.zeros((int(SR * sec), 2))
        self.send = np.zeros((int(SR * sec), 2))

    def add(self, x, at=0.0, gain=1.0, pan=0.0, send=0.25):
        if x.ndim == 1:
            a = (pan + 1) * np.pi / 4
            x = x[:, None] * [np.cos(a) * 1.414, np.sin(a) * 1.414]
        i = int(at * SR)
        n = min(len(x), len(self.dry) - i)
        self.dry[i:i + n] += x[:n] * gain
        self.send[i:i + n] += x[:n] * gain * send

    def echo(self, delay, feedback, level, repeats=4):
        """Ping-pong delay with darker repeats."""
        src = self.dry.copy()
        for r in range(1, repeats + 1):
            i = int(delay * r * SR)
            if i >= len(src):
                break
            tap = np.stack([tilt(src[:, c], 200, 5200 / r ** 0.5) for c in (0, 1)], 1)
            tap = tap[:, ::-1] if r % 2 else tap
            tap = tap * ([1.0, 0.45] if r % 2 else [0.45, 1.0])
            self.dry[i:] += tap[:-i] * level * feedback ** (r - 1)
            self.send[i:] += tap[:-i] * level * feedback ** (r - 1) * 0.3

    def render(self, loud, room=0.35, drive=1.0, fade=0.12):
        """Adds the lab room, glues the layers with soft saturation and sets the loudness."""
        out = self.dry.copy()
        q = t(max(room * 2.2, 0.05))
        for c in (0, 1):
            tail = sum(tilt(rng.standard_normal(len(q)), lo, hi) * np.exp(-q / (room * d / 3)) * g for lo, hi, d, g in
                       ((220, 700, 1.0, 1.0), (700, 2400, 0.85, 0.9), (2400, 8000, 0.5, 0.6)))
            tail *= np.clip((q - 0.007) / 0.012, 0, 1)
            taps = np.zeros(len(q))  # early reflections, darker than the direct sound
            for _ in range(18):
                at = rng.uniform(0.003, 0.045)
                taps[int(at * SR)] += rng.choice((-1, 1)) * 60 * np.exp(-at / 0.02)
            tail += tilt(taps, 250, 5000, 1)
            tail /= np.sqrt(np.sum(tail ** 2))
            wet = convolve(self.send[:, c], tail)[:len(out)]
            out[:, c] += tilt(wet, 260) * 0.95
        # Trim the rumble and lift the presence range, so the detail survives small speakers.
        out = np.stack([tilt(out[:, c], 95) + 1.5 * tilt(out[:, c], 2200, order=1) for c in (0, 1)], 1)
        out /= np.max(np.abs(out))
        out = np.tanh(out * drive * 1.4) / np.tanh(drive * 1.4)
        n = int(fade * SR)
        out[-n:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, n)))[:, None]
        out[:64] *= np.linspace(0, 1, 64)[:, None]
        # Loudness is measured above 200 Hz, because phone speakers play almost nothing lower.
        mono = tilt(out.mean(1), 200)
        w = int(0.05 * SR)
        level = max(np.sqrt(np.mean(mono[i:i + w] ** 2)) for i in range(0, max(len(mono) - w, 1), w // 4))
        out *= loud / level
        peak = np.max(np.abs(out))
        if peak > 0.89:  # soft ceiling
            out = np.where(np.abs(out) > 0.6, np.sign(out) * (0.6 + 0.29 * np.tanh((np.abs(out) - 0.6) / 0.29)), out)
        return out


# ---------------------------------------------------------------- footsteps: magnetic soles, six takes

STEP_NOTES = (1174.66, 1479.98, 1318.51, 1760.0, 987.77, 1567.98)  # same key as the level-complete motif


def step(k):
    p = 2 ** ([0, 1.2, -0.9, 0.6, -1.5, 1.7][k] / 12)
    side = 0.14 * (-1) ** k
    note = STEP_NOTES[k]
    m = Mix(0.50)
    # Contact: a crisp tick from the sole plate.
    m.add(struck(0.06, 2350 * p, PLATE, 0.010, 0.0006, 0.5, 0.7), 0, 0.16, side, 0.35)
    m.add(air(0.03, np.full(int(0.03 * SR), 5200.0 * p), 0.6) * ad(0.03, 0.0006, 0.005), 0, 0.07, side, 0.35)
    # Body: a round pulse that drops in pitch, with a little weight under it.
    q = t(0.20)
    ph = phase(265 * p + 470 * p * np.exp(-q / 0.013))
    m.add(np.sin(ph + 1.1 * np.exp(-q / 0.012) * np.sin(1.5 * ph)) * ad(0.20, 0.0015, 0.034), 0, 0.80, side * 0.5, 0.22)
    m.add(thump(0.16, 260 * p, 140 * p, 0.030), 0.001, 0.45, 0, 0.1)
    # Magnet: the field grips for a moment and lets go.
    grip = curve(0.13, (0, 0), (0.014, 1), (0.05, 0.55), (0.13, 0))
    m.add(saw(np.full(len(grip), 146.83 * p), 300 + 1900 * grip, 4, 0.010, 0.6) * grip[:, None], 0.004, 0.20, 0, 0.35)
    m.add(air(0.06, curve(0.06, (0, 2600), (0.06, 6400)), 0.35) * curve(0.06, (0, 0), (0.045, 1), (0.06, 0)), 0.075, 0.035, -side, 0.8)
    # Glass: a quiet tuned ping, split slightly between the two sides.
    for pan, cents in ((-0.6, 0.9985), (0.6, 1.0015)):
        q = t(0.42)
        ping = sum(a * np.sin(2 * np.pi * note * cents * h * q) * np.exp(-q / d) for h, a, d in ((1, 1.0, 0.075), (2.76, 0.30, 0.030), (5.40, 0.10, 0.012)))
        m.add(ping * np.clip(q / 0.0015, 0, 1), 0.006, 0.085, pan, 0.9)
    return m.render(0.085, 0.26, 0.6, 0.16)


# ---------------------------------------------------------------- crate push: a wooden crate dragged over stone

CRATE = ((138, 1.0, 0.030), (212, 1.0, 0.028), (318, 0.9, 0.022), (455, 0.8, 0.017), (640, 0.65, 0.013),
         (905, 0.5, 0.010), (1290, 0.36, 0.007), (1840, 0.24, 0.005), (2600, 0.15, 0.0035))  # Hz, level, decay


def crate_body(pitch):
    """Impulse response of the hollow crate: short, heavily damped panel modes."""
    q = t(0.20)
    return sum(a * np.sin(2 * np.pi * f * pitch * rng.uniform(0.97, 1.03) * q) * np.exp(-q / d) for f, a, d in CRATE)


def push(kind, k):
    heavy = kind == "Heavy"
    p = 2 ** ([0, -0.8, 0.7, -1.5][k] / 12) * (0.80 if heavy else 1.0)
    sec = 0.40 if heavy else 0.33
    n = int(sec * SR)
    # Speed of the crate: it breaks loose, slides for its cell and drags to a stop.
    speed = curve(sec, (0, 0), (0.022, 1), (0.14, 0.85), (0.23, 0.45), (sec, 0))
    # Stick-slip: the board catches and lets go at an uneven rate, never like a steady tone.
    judder = np.clip(1 + 0.75 * unit(tilt(rng.standard_normal(n), 16, 55)), 0.12, 2.6)
    force = speed * judder
    # Thousands of tiny contacts. Their strengths are very uneven, which is what makes wood sound like wood.
    rate = (1500 if heavy else 2100) * force / SR
    hits = (rng.random(n) < rate) * rng.lognormal(0, 0.9, n) * rng.choice((-1, 1), n)
    hits = hits / np.sqrt(np.mean(hits ** 2)) + 0.45 * unit(tilt(rng.standard_normal(n), 150, 4500, 1)) * force
    m = Mix(0.66)
    for pan in (-0.35, 0.35):  # two edges of the crate, each with its own panel tone
        m.add(unit(convolve(tilt(hits, None, 2600 if heavy else 5200, 1), crate_body(p))), 0, 0.30, pan, 0.20)
    grit = unit(tilt(hits, 1300, 5200, 1)) * force  # dry rasp of the grain on stone
    m.add(grit, 0, 0.028 if heavy else 0.13, 0.1, 0.25)
    m.add(unit(convolve(tilt(rng.standard_normal(n), 60, 240) * force, crate_body(p * 0.8))), 0, 0.16 if heavy else 0.09, 0, 0.1)
    # The hands meet the crate, and the crate settles at the end.
    for at, gain, soft in ((0.0, 0.55, 0.004), (0.165 if heavy else 0.14, 0.42, 0.005)):
        pulse = np.hanning(int(soft * SR))
        knock = convolve(pulse, crate_body(p * rng.uniform(0.92, 1.05)))
        m.add(knock / np.max(np.abs(knock)), at, gain * (1.25 if heavy else 1), 0, 0.3)
    x = m.render(0.165, 0.20, 0.8, 0.18)
    return 0.62 * np.tanh(x / 0.62)  # rounds the spikes, leaving headroom for the footstep that plays with it


# ---------------------------------------------------------------- blocked move: three takes, quieter than a footstep

def bump(k):
    """The robot's rubber bumper meets something solid and its motor gives up."""
    p = 2 ** ([0, -1.1, 0.9][k] / 12)
    m = Mix(0.36)
    m.add(thump(0.14, 390 * p, 185 * p, 0.026), 0, 0.90, 0, 0.15)
    m.add(tilt(struck(0.14, 300 * p, PLATE, 0.022, 0.0050, 0.9, 1.2), None, 1500), 0, 0.42, 0.1, 0.3)
    m.add(air(0.05, np.full(int(0.05 * SR), 900.0 * p), 0.7) * ad(0.05, 0.002, 0.011), 0, 0.12, 0, 0.2)
    f = curve(0.12, (0, 330 * p), (0.12, 205 * p))
    m.add(servo(f, 0.7) * curve(0.12, (0, 0), (0.02, 1), (0.06, 0.7), (0.12, 0)), 0.035, 0.17, -0.1, 0.3)
    return m.render(0.085, 0.15, 0.6, 0.10)


# ---------------------------------------------------------------- door: the barrier travels for 0.4 s

def door(opening):
    m = Mix(1.15)
    sec = 0.42
    move = curve(sec, (0, 0), (0.05, 1), (0.33, 0.9), (sec, 0))
    lo, hi = (150, 262) if opening else (250, 140)
    f = curve(sec, (0, lo * 0.7), (0.08, lo), (0.34, hi), (sec, hi * 0.8))
    # Latch: two quick bolts.
    for n, (at, g) in enumerate(((0.0, 0.40), (0.034, 0.26))):
        m.add(struck(0.25, 520 * (1 + 0.22 * n), PLATE, 0.045, 0.0010, 0.7, 0.8), at, g * (1 if opening else 0.6), -0.3 + 0.6 * n, 0.45)
    # Twin motors with a gear train that ticks at the motor's own speed.
    for pan, d in ((-0.45, 1.0), (0.45, 1.007)):
        load = 1 + 0.012 * tilt(rng.standard_normal(len(f)), None, 14) * 40
        m.add(servo(f * d * np.clip(load, 0.97, 1.03), 1.4) * move, 0.02, 0.30, pan, 0.3)
    teeth = np.maximum(np.sin(phase(f * 0.31)), 0) ** 24 * air(sec, np.full(len(f), 3100.0), 0.5)
    m.add(teeth * move, 0.02, 0.16, 0.1, 0.4)
    m.add(saw(f / 2, 500 + 1300 * move, 5, 0.006) * move[:, None], 0.02, 0.24, 0, 0.2)
    # Compressed air on both sides.
    sweep = ((0, 5600), (0.36, 2100)) if opening else ((0, 2300), (0.36, 4200))
    for pan in (-0.8, 0.8):
        m.add(air(0.36, curve(0.36, *sweep), 0.55) * ad(0.36, 0.010, 0.085), 0.01 if opening else 0.385, 0.13, pan, 0.5)
    # Metal stop, then the panel settles.
    stop = 0.40
    m.add(struck(0.60, 236 if opening else 172, PLATE, 0.10, 0.0024, 0.75, 0.72), stop, 0.38 if opening else 0.85, 0, 0.55)
    m.add(struck(0.30, 410 if opening else 300, PLATE, 0.05, 0.0014, 0.7, 0.9), stop + 0.055, 0.14 if opening else 0.26, 0.25, 0.6)
    m.add(thump(0.25, 340, 118, 0.05), stop, 0.35 if opening else 0.8, 0, 0.25)
    return m.render(0.19, 0.48, 1.0, 0.3)


# ---------------------------------------------------------------- level complete: the screen fades after 1.2 s

def fm_bell(f, sec, decay, index=2.2):
    q = t(sec)
    a = np.sin(2 * np.pi * f * q + index * np.exp(-q / (decay * 0.35)) * np.sin(2 * np.pi * f * 3.5 * q))
    b = np.sin(2 * np.pi * f * 1.003 * q + 0.8 * np.exp(-q / (decay * 0.5)) * np.sin(2 * np.pi * f * 2 * q))
    return (0.55 * a + 0.6 * b) * ad(sec, 0.003, decay)


def complete():
    """Four rising notes; the clones answer as quieter echoes, then a wide chord opens."""
    m = Mix(2.4)
    for n, f in enumerate((587.33, 739.99, 880.0, 1174.66)):
        last = n == 3
        m.add(fm_bell(f, 0.9, 0.34 if last else 0.14), 0.10 * n, 0.72 if last else 0.52, -0.3 + 0.2 * n, 0.4)
        m.add(fm_bell(f * 2, 0.6, 0.10, 1.0), 0.10 * n + 0.004, 0.10, 0.4 - 0.25 * n, 0.8)
        m.add(struck(0.05, 3100, PLATE, 0.008, 0.0006, 0.5, 0.8), 0.10 * n, 0.05, -0.3 + 0.2 * n, 0.5)
    m.echo(0.15, 0.55, 0.42, 5)
    body = curve(1.9, (0, 0), (0.06, 1), (0.6, 0.6), (1.9, 0))
    breathe = 1 + 0.10 * np.sin(2 * np.pi * 5.2 * t(1.9)) * np.clip(t(1.9) / 0.5, 0, 1)
    for f, g in ((146.83, 0.13), (220.0, 0.08), (293.66, 0.12), (369.99, 0.12), (440.0, 0.11), (659.26, 0.06)):
        m.add(saw(np.full(len(body), f), curve(1.9, (0, 500), (0.12, 3800), (0.8, 1300), (1.9, 400)) * breathe, 7, 0.007) * body[:, None], 0.30, g, 0, 0.5)
    for pan in (-0.7, 0.7):
        m.add(air(0.32, curve(0.32, (0, 900), (0.32, 7500)), 0.4) * curve(0.32, (0, 0), (0.29, 1), (0.32, 0)), 0, 0.055, pan, 0.6)
    for n, f in enumerate((2349.32, 2959.96, 3520.0, 2637.02, 3520.0)):  # sparkle above the chord
        m.add(fm_bell(f, 0.4, 0.07, 0.5), 0.42 + 0.085 * n, 0.045, (-1) ** n * 0.7, 1.0)
    m.add(thump(0.35, 330, 147, 0.09), 0.30, 0.45, 0, 0.2)
    return m.render(0.19, 0.85, 0.9, 0.8)


def save(folder, name, x):
    n = len(x) // 2 * 2  # 96 -> 48 kHz: cut the spectrum at 22 kHz, then keep every second sample
    f = np.fft.rfftfreq(n, 1 / SR)
    keep = np.clip((23500 - f) / 2500, 0, 1)
    x = np.fft.irfft(np.fft.rfft(x[:n], axis=0) * keep[:, None], n, axis=0)[::2]
    dither = (np.random.default_rng(1).random(x.shape) - np.random.default_rng(2).random(x.shape)) / 32768
    with wave.open(os.path.join(folder, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(OUT_SR)
        w.writeframes((np.clip(x + dither, -1, 1) * 32767).astype("<i2").tobytes())


def main(folder):
    global rng
    os.makedirs(folder, exist_ok=True)
    jobs = [(f"Step_{k + 1}", step, (k,)) for k in range(6)]
    jobs += [(f"Crate_Push_{kind}_{k + 1}", push, (kind, k)) for kind in ("Wood", "Heavy") for k in range(4)]
    jobs += [(f"Bump_{k + 1}", bump, (k,)) for k in range(3)]
    jobs += [("Door_Open", door, (True,)), ("Door_Close", door, (False,)), ("Level_Complete", complete, ())]
    for name, make, args in jobs:
        rng = np.random.default_rng(zlib.crc32(name.encode()))
        save(folder, name, make(*args))


if __name__ == "__main__":
    main(sys.argv[1])
