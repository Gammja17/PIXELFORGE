# 기관총 효과음 mg1~3 을 직접 합성한다 (외부 녹음을 쓰지 않음). 사용: python3 tools/make-mg.py && node tools/pack-audio.mjs
#  화약이 터지는 딱 소리(짧은 잡음) + 총열 울림(낮은 잡음) + 아래로 떨어지는 저음 + 노리쇠 금속음
import os, subprocess, numpy as np
SR, OUT = 44100, os.path.join(os.path.dirname(__file__), '..', 'assets', 'sfx')
t = np.arange(int(0.18 * SR)) / SR
def low(x, n): return np.convolve(x, np.ones(n) / n, 'same') * np.sqrt(n) * 0.75
for i in (1, 2, 3):
    r = np.random.default_rng(i); z = r.standard_normal(len(t)); f = 66 + i * 5
    w = z * 0.5 * np.exp(-t / 0.006) + low(z, 9) * np.exp(-t / 0.022) + low(z, 40) * 0.35 * np.exp(-t / 0.05)
    w += 1.3 * np.sin(2 * np.pi * (f * t + 3.2 * (1 - np.exp(-t / 0.018)))) * np.exp(-t / 0.03)
    c = np.clip(t - 0.045 - i * 0.004, 0, None); w += (c > 0) * 0.16 * (np.sin(2 * np.pi * 2300 * c) + np.sin(2 * np.pi * 3710 * c)) * np.exp(-c / 0.008)
    w = np.tanh(w * 1.2) * np.minimum(1, t / 0.0008) * np.clip((t[-1] - t) / 0.05, 0, 1)
    w *= 10 ** (-1.5 / 20) / np.abs(w).max()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-b:a', '96k', os.path.join(OUT, f'mg{i}.mp3')], input=w.astype(np.float32).tobytes(), check=True)
