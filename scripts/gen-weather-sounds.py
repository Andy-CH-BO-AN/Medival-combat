"""Synthesises seamless looping weather ambience from scratch (no recordings):
steady rainfall, wintry wind for snow, and quiet night breeze with distant crickets.
Run with python3 (numpy); writes 44.1 kHz stereo 16-bit WAV, peak -2 dBFS."""
import os
import sys
import wave
import numpy as np

SR = 44100


def save_stereo(out_dir, rel_path, left, right):
    stereo = np.stack([left, right], axis=1)
    peak = np.max(np.abs(stereo))
    if peak > 0:
        stereo = stereo / peak * 10 ** (-2.0 / 20.0)
    path = os.path.join(out_dir, rel_path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((stereo * 32767.0).astype("<i2").tobytes())
    print(rel_path, round(len(left) / SR, 2), "s")


def circular_bp(x, lo, hi):
    """Band-pass filter in the DFT domain: periodic by construction so loops have zero seam."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1.0 / SR)
    gain = (f ** 2 / (f ** 2 + lo ** 2)) / np.sqrt(1.0 + (f / hi) ** 4)
    gain[0] = 0.0
    return np.fft.irfft(X * gain, len(x))


def make_rain(seconds=6.0):
    n = int(seconds * SR)
    rng = np.random.default_rng(101)
    channels = []
    # Shared low rumble + independent stereo mid/high rain body & soft droplets
    rumble = circular_bp(rng.standard_normal(n), 55.0, 240.0)
    for ch in range(2):
        body = circular_bp(rng.standard_normal(n), 420.0, 5200.0)
        hiss = circular_bp(rng.standard_normal(n), 2800.0, 9500.0)
        # Gentle periodic droplet texture
        drops = np.zeros(n)
        for _ in range(int(seconds * 55)):
            pos = int(rng.integers(0, n))
            dur = int(rng.uniform(0.008, 0.022) * SR)
            t = np.arange(dur) / SR
            f = rng.uniform(1800.0, 5500.0)
            drop = np.sin(2.0 * np.pi * f * t) * np.exp(-t * rng.uniform(180.0, 340.0)) * rng.uniform(0.15, 0.5)
            idx = (pos + np.arange(dur)) % n
            drops[idx] += drop
        mix = 0.28 * rumble / np.std(rumble) + 0.85 * body / np.std(body) + 0.30 * hiss / np.std(hiss) + 0.22 * drops
        channels.append(mix)
    return channels[0], channels[1]


def make_snow_wind(seconds=8.0):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    rng = np.random.default_rng(202)
    # Slow periodic gust envelopes (integer cycles over the loop length => seamless)
    gust_l = 0.65 + 0.25 * np.sin(2.0 * np.pi * 1.0 * t / seconds) + 0.12 * np.sin(2.0 * np.pi * 2.0 * t / seconds + 0.9)
    gust_r = 0.65 + 0.25 * np.sin(2.0 * np.pi * 1.0 * t / seconds + 0.55) + 0.12 * np.sin(2.0 * np.pi * 2.0 * t / seconds + 1.8)
    base_low = circular_bp(rng.standard_normal(n), 75.0, 260.0)
    channels = []
    for ch, gust in enumerate([gust_l, gust_r]):
        mid = circular_bp(rng.standard_normal(n), 180.0, 680.0)
        air = circular_bp(rng.standard_normal(n), 900.0, 2800.0)
        mix = (0.55 * base_low / np.std(base_low) + 0.70 * mid / np.std(mid) + 0.22 * air / np.std(air)) * gust
        channels.append(mix)
    return channels[0], channels[1]


def make_night(seconds=8.0):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    rng = np.random.default_rng(303)
    breeze_common = circular_bp(rng.standard_normal(n), 60.0, 280.0)
    left = 0.55 * breeze_common / np.std(breeze_common) + 0.25 * circular_bp(rng.standard_normal(n), 140.0, 520.0)
    right = 0.55 * breeze_common / np.std(breeze_common) + 0.25 * circular_bp(rng.standard_normal(n), 140.0, 520.0)
    # Two distant cricket voices with gentle stereo placement and integer cycles per loop
    for carrier, pan, phase, rate, level in [
        (4150.0, 0.25, 0.3, 1.0, 0.32),
        (4480.0, 0.78, 2.6, 1.25, 0.22),
    ]:
        # Chirp pattern: 3 short pulses inside a ~0.22s window every 1/rate seconds
        cycle = (t * rate + phase) % 1.0
        env = np.zeros(n)
        for pulse_start in (0.05, 0.12, 0.19):
            local = (cycle - pulse_start) / 0.045
            mask = (local >= 0.0) & (local <= 1.0)
            env[mask] += np.sin(np.pi * local[mask]) ** 2
        chirp = (np.sin(2.0 * np.pi * carrier * t) + 0.25 * np.sin(2.0 * np.pi * carrier * 2.0 * t)) * env * level
        left += chirp * (1.0 - pan)
        right += chirp * pan
    return left, right


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else "medival_combat/Assets/_Project/Audio/Clips"
    save_stereo(out_dir, "WeatherRain/weather_rain.wav", *make_rain())
    save_stereo(out_dir, "WeatherSnow/weather_snow.wav", *make_snow_wind())
    save_stereo(out_dir, "WeatherNight/weather_night.wav", *make_night())


if __name__ == "__main__":
    main()
