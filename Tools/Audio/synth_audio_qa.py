"""
Same Shore - QA pass (Quest 3 tests): the hatchling's score and new feedback sounds.
    python synth_audio_qa.py <output_dir>
All sounds are procedural (own work, no third-party samples, no licence restrictions).

Testers found the hatchling's music too relaxing. The new score is built in layers that the game mixes live
(TurtleScore.cs):
  turtle_tension_base_loop    low, unresolved drone (D with a minor second and a tritone colour), a slow irregular
                              heartbeat-like pulse, breathing noise: vulnerability and uncertainty, always on land
  turtle_tension_danger_loop  same length and tempo, layered on top when something threatens the hatchling (the
                              gulls, the lights, the giant): tremolo minor seconds and low drum hits
  turtle_relief               the sea reached: a warm D major add9 swell, bells and water, the tension resolves
Plus: gull_wingbeat_loop (the gull's wings, played in 3D on the bird), pain_groan (a low uneasy swell under the gag
when the hatchling swallows plastic).
"""
import os, sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

SR = 44100
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(77)


def write(name, x, peak=0.85):
    x = np.asarray(x, dtype=np.float64)
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x * 32767).astype(np.int16))
    print("wav", name, f"{x.shape[0] / SR:.1f}s")


def bp(x, lo, hi, o=2): return sosfilt(butter(o, [lo, hi], btype="band", fs=SR, output="sos"), x)
def lp(x, f, o=2): return sosfilt(butter(o, f, btype="low", fs=SR, output="sos"), x)
def hp(x, f, o=2): return sosfilt(butter(o, f, btype="high", fs=SR, output="sos"), x)
t_ = lambda d: np.arange(int(d * SR)) / SR


def noise(n, slope=0.0):
    spec = rng.normal(size=n // 2 + 1) + 1j * rng.normal(size=n // 2 + 1)
    f = np.fft.rfftfreq(n, 1 / SR); f[0] = f[1]
    x = np.fft.irfft(spec * f ** (slope / 2), n)
    return x / np.std(x)


def place(buf, x, at):
    i = int(at * SR) % len(buf)
    n = len(x)
    end = i + n
    if end <= len(buf):
        buf[i:end] += x
    else:  # wrap around: seamless loops
        k = len(buf) - i
        buf[i:] += x[:k]
        buf[:n - k] += x[k:]


def saw(freq, t, detune=0.0):
    ph = (freq * (1 + detune)) * t
    return 2 * (ph - np.floor(ph + 0.5))


def pad(freqs, dur, cutoff=900, voices=3, spread=0.004):
    t = t_(dur)
    x = np.zeros_like(t)
    for f in freqs:
        for v in range(voices):
            x += saw(f, t + rng.uniform(0, 1), (v - (voices - 1) / 2) * spread)
    return lp(x, cutoff, 2)


def loopify(x, fade_s=3.0):
    """Seamless loop: the tail (rendered past the loop length) cross-fades into the head."""
    f = int(fade_s * SR)
    body = x[:-f].copy()
    tail = x[-f:]
    w = np.linspace(0, 1, f)
    body[:f] = body[:f] * w + tail * (1 - w)
    return body


LOOP = 32.0  # seconds (8 bars of 4 at 60 bpm): both tension layers share it and stay in sync
D = 73.42    # D2

# ---------------------------------------------------------------- base tension
dur = LOOP + 3.0
t = t_(dur)
x = np.zeros_like(t)
# drone: D and its minor second (Eb) beating slowly against each other, a ghost tritone (G#) high and thin
drone = pad([D, D * 2], dur, 420, 4, 0.003) * 0.55
drone += pad([D * 2 ** (1 / 12) * 2], dur, 500, 3, 0.002) * 0.22 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 16.0))
drone += np.sin(2 * np.pi * D * 2 ** (6 / 12) * 4 * t) * 0.035 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 8.0 + 1))
x += drone * (0.85 + 0.15 * np.sin(2 * np.pi * t / LOOP))
# breath of wind / sand: dark filtered noise that swells and recedes
x += lp(noise(len(t), -1.0), 500) * 0.12 * (0.6 + 0.4 * np.sin(2 * np.pi * t / 11.0))
# irregular heartbeat-like pulse (two soft low thumps, slightly uneven spacing)
beat = np.zeros_like(t)
thump_t = t_(0.35)
thump = np.sin(2 * np.pi * 52 * thump_t * (1 - 0.3 * thump_t)) * np.exp(-thump_t * 14)
pos = 0.4
while pos < LOOP:
    place(beat, thump, pos)
    place(beat, thump * 0.6, pos + 0.28)
    pos += 1.05 + rng.uniform(-0.08, 0.12)
x += lp(beat, 200) * 0.55
# a distant, uneasy high shimmer every few bars (bowed-glass feel)
for at in (6.0, 15.5, 25.0):
    d = 4.0
    tt = t_(d)
    sh = (np.sin(2 * np.pi * 1174.7 * tt) + 0.6 * np.sin(2 * np.pi * 1244.5 * tt)) * np.sin(np.pi * tt / d) ** 2 * 0.05
    place(x, sh, at)
write("turtle_tension_base_loop", loopify(x), 0.8)

# ---------------------------------------------------------------- danger layer (same length, same grid)
x = np.zeros_like(t)
# tremolo strings on a minor second (D4 / Eb4) with a slow upward drift of the tremolo speed inside each bar
for f, a in ((293.66, 0.5), (311.13, 0.42), (146.83, 0.3)):
    s = pad([f], dur, 1800, 3, 0.002)
    trem = 0.55 + 0.45 * np.sign(np.sin(2 * np.pi * (9 + 3 * ((t % 4.0) / 4.0)) * t))
    x += lp(s * trem, 2600) * a
# low drum hits on the beat, a double hit at the end of each bar
drum_t = t_(0.6)
drum = (np.sin(2 * np.pi * 58 * drum_t * (1 - 0.35 * drum_t)) * np.exp(-drum_t * 7) + lp(noise(len(drum_t)), 300) * np.exp(-drum_t * 25) * 0.5)
for bar in range(int(LOOP / 4)):
    b0 = bar * 4.0
    for k, at in enumerate((0.0, 1.0, 2.0, 3.0, 3.5)):
        place(x, drum * (0.9 if k == 0 else 0.6), b0 + at)
# rising noise swell into every second bar
for bar in range(0, int(LOOP / 4), 2):
    d = 3.5
    tt = t_(d)
    sw = bp(noise(len(tt), 0.5), 800, 5000) * (tt / d) ** 3 * 0.18
    place(x, sw, bar * 4.0 + 4.0 - d)
write("turtle_tension_danger_loop", loopify(x), 0.8)

# ---------------------------------------------------------------- relief (the sea)
dur = 11.0
t = t_(dur)
ch = [146.83, 220.0, 293.66, 369.99, 329.63, 440.0]  # D3 A3 D4 F#4 E4 (add9) A4
x = pad(ch, dur, 1400, 3, 0.0035) * np.minimum(1, t / 2.5) * np.exp(-np.maximum(0, t - 6.5) / 2.5)
for i, (f, at) in enumerate(((587.33, 1.2), (739.99, 1.9), (880.0, 2.6), (1174.66, 3.5))):
    bt = t_(5.0)
    bell = (np.sin(2 * np.pi * f * bt) + 0.35 * np.sin(2 * np.pi * f * 2.76 * bt)) * np.exp(-bt * 1.1) * 0.12
    place(x, bell, at)
x += lp(noise(len(t), -1.0), 900) * 0.08 * np.sin(np.pi * t / dur) ** 2  # water
write("turtle_relief", x, 0.8)

# ---------------------------------------------------------------- gull wing beats (loop, ~4 beats per second)
dur = 2.0 + 0.4
t = t_(dur)
x = np.zeros_like(t)
for k in range(10):
    at = k * 0.25 + rng.uniform(-0.01, 0.01)
    bt = t_(0.22)
    w = bp(noise(len(bt), 0.0), 250, 2400) * np.sin(np.pi * bt / 0.22) ** 2 * (0.8 + 0.2 * rng.random())
    w += np.sin(2 * np.pi * 70 * bt) * np.sin(np.pi * bt / 0.22) ** 3 * 0.4
    place(x, w, at)
write("gull_wingbeat_loop", loopify(x, 0.4), 0.85)

# ---------------------------------------------------------------- pain: a low, uneasy swell (not a voice)
dur = 1.8
t = t_(dur)
e = np.minimum(1, t / 0.15) * np.exp(-np.maximum(0, t - 0.4) / 0.5)
x = (saw(110 * (1 - 0.08 * t), t) * 0.5 + saw(116.5 * (1 - 0.08 * t), t) * 0.5)
x = (lp(x, 700) * (1 - t / dur) + lp(x, 420) * (t / dur)) * e
x += bp(noise(len(t), 0.0), 300, 1400) * e * 0.25
write("pain_groan", x, 0.75)
