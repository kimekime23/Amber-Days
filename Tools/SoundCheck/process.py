"""Sound/ 정리: 원본(_original, 배경음악은 받은 mp3) → 게임용 .ogg (Sound/ 바로 아래). 이전 가공본은 Sound/_prev로 옮김.
blender -b --factory-startup -P Tools/SoundCheck/process.py   (Blender aud 모듈로 읽고 Ogg Vorbis로 씀)

- 배경음악: 앞뒤 무음·페이드 인/아웃을 걷어내고, 끝 4초를 처음과 겹쳐 섞어(equal-power) 끊김 없이 반복되게. RMS -18 dBFS, 피크 -1 dB
- 효과음: 시작은 소리가 나는 곳 5 ms 전부터(3 ms 페이드 인), 끝은 소리가 -40 dB(최대 대비)로 잦아드는 곳 또는 종류별 최대 길이에서
  짧게 페이드 아웃. 들리는 크기(소리 나는 구간 RMS)를 종류별 목표로 맞추고 피크 -3 dB 안쪽
- 발소리: 파일 안의 걸음을 하나씩 잘라 sfx_step_wood_1.. / sfx_step_grass_1.. (한 걸음 = 한 파일)
- 환경음 루프: 이음새는 그대로(이미 끊김 없음), 크기만 맞춤
"""
import aud, os, glob, math, shutil
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOUND = os.path.normpath(os.path.join(HERE, "..", "..", "Sound"))
ORIG = os.path.join(SOUND, "_original")
PREV = os.path.join(SOUND, "_prev")
log = []


def load(path):
    s = aud.Sound(path)
    rate = int(s.specs[0])
    a = np.asarray(s.data(), dtype=np.float32)
    if a.ndim == 1:
        a = a[:, None]
    return a, rate


def save(name, a, rate):
    a = np.ascontiguousarray(np.clip(a, -1, 1).astype(np.float32))
    ch = aud.CHANNELS_STEREO if a.shape[1] == 2 else aud.CHANNELS_MONO
    p = os.path.join(SOUND, name + ".ogg")
    aud.Sound.buffer(a, float(rate)).write(p, rate=rate, channels=ch, format=aud.FORMAT_FLOAT32,
                                          container=aud.CONTAINER_OGG, codec=aud.CODEC_VORBIS, bitrate=160000 if a.shape[1] == 2 else 96000)
    return p


def db(x):
    return 20 * math.log10(max(float(x), 1e-9))


def env(mono, rate, win=0.01):
    w = max(1, int(rate * win))
    n = len(mono) // w
    e = np.sqrt((mono[:n * w].reshape(n, w) ** 2).mean(axis=1))
    return e, w


def fade(a, n_in, n_out):
    a = a.copy()
    if n_in > 0:
        a[:n_in] *= np.linspace(0, 1, n_in, dtype=np.float32)[:, None]
    if n_out > 0:
        a[-n_out:] *= np.linspace(1, 0, n_out, dtype=np.float32)[:, None] ** 2
    return a


def gain_to(a, rms_db, peak_db, active=None):
    mono = a.mean(axis=1)
    seg = mono if active is None else mono[active]
    rms = np.sqrt((seg ** 2).mean())
    g = 10 ** ((rms_db - db(rms)) / 20)
    peak = np.abs(a).max() * g
    lim = 10 ** (peak_db / 20)
    if peak > lim:
        g *= lim / peak
    return a * g


# ------------------------------------------------------------------ 이전 가공본 → _prev
os.makedirs(PREV, exist_ok=True)
for f in glob.glob(os.path.join(SOUND, "*.wav")) + glob.glob(os.path.join(SOUND, "*.mp3")):
    shutil.move(f, os.path.join(PREV, os.path.basename(f)))
for f in glob.glob(os.path.join(SOUND, "*.ogg")):
    os.remove(f)   # 이 스크립트가 전에 만든 것(다시 만듦)

# ------------------------------------------------------------------ 배경음악
XF = 4.0
for f in sorted(glob.glob(os.path.join(PREV, "bgm_*.mp3"))):
    name = os.path.splitext(os.path.basename(f))[0]
    a, rate = load(f)
    mono = a.mean(axis=1)
    sec = [float(np.sqrt((mono[i:i + rate] ** 2).mean())) for i in range(0, len(mono) - rate, rate)]
    body = np.median(sec)
    # 페이드 인이 끝나고(1초 RMS가 곡 중앙값 -6 dB 이상) 페이드 아웃이 시작되기 전까지
    ok = [i for i, s in enumerate(sec) if s > body * 10 ** (-6 / 20)]
    s0, s1 = ok[0] * rate, (ok[-1] + 1) * rate
    # 경계는 가장 조용한 지점(10 ms 창) 근처로 맞춤(박자 사이일 가능성이 큼)
    e, w = env(mono, rate)
    def quiet_near(i, span=0.5):
        lo, hi = max(0, (i - int(span * rate)) // w), min(len(e) - 1, (i + int(span * rate)) // w)
        return (lo + int(np.argmin(e[lo:hi + 1]))) * w
    s0, s1 = quiet_near(s0), quiet_near(s1)
    L = a[s0:s1]
    X = int(XF * rate)
    k = np.linspace(0, 1, X, dtype=np.float32)[:, None]
    out = L[:len(L) - X].copy()
    # 끝 X초(꼬리)가 처음 X초로 넘어가며 섞임 → 반복할 때 마지막 샘플 다음이 L[len-X]로 이어짐
    out[:X] = L[:X] * np.sqrt(k) + L[len(L) - X:] * np.sqrt(1 - k)
    out = gain_to(out, -18.0, -1.0)
    save(name, out, rate)
    log.append(f"{name}: {len(a) / rate:.1f}s -> loop {len(out) / rate:.1f}s (cut {s0 / rate:.1f}s~{s1 / rate:.1f}s, crossfade {XF:.0f}s)")

# ------------------------------------------------------------------ 효과음
# 이름: (최대 길이 초, 목표 RMS dBFS)
SFX = {
    "sfx_title": (2.5, -20), "sfx_pickup": (0.6, -22), "sfx_putdown": (0.7, -22), "sfx_splash": (1.2, -22),
    "sfx_bite": (0.6, -20), "sfx_catch": (2.2, -20), "sfx_cat": (1.2, -22), "sfx_cat_purr": (3.0, -26),
    "sfx_page": (0.9, -24), "sfx_cloth": (1.0, -24), "sfx_match": (1.6, -22), "sfx_wood_drop": (0.9, -21),
    "sfx_ui_click": (0.25, -24), "sfx_sticker": (0.8, -24),
}


def trim(a, rate, max_len, rel_db=-40):
    mono = np.abs(a.mean(axis=1))
    e, w = env(a.mean(axis=1), rate)
    peak = e.max()
    on = np.where(e > peak * 10 ** (-30 / 20))[0]
    start = max(0, on[0] * w - int(0.005 * rate))
    cut = a[start:]
    e2, w2 = env(cut.mean(axis=1), rate)
    loud = np.where(e2 > peak * 10 ** (rel_db / 20))[0]
    end = min(len(cut), (loud[-1] + 1) * w2 if len(loud) else len(cut), int(max_len * rate))
    cut = cut[:end]
    n_out = int(min(0.25, max(0.03, len(cut) / rate * 0.15)) * rate)
    return fade(cut, int(0.003 * rate), min(n_out, len(cut) // 2))


for f in sorted(glob.glob(os.path.join(ORIG, "sfx_*.wav"))):
    name = os.path.splitext(os.path.basename(f))[0]
    base = name.rsplit("_", 1)[0] if name[-2] == "_" else name
    if base.startswith("sfx_step_"):
        continue
    if base not in SFX:
        log.append(f"{name}: (목록에 없음, 건너뜀)"); continue
    a, rate = load(f)
    max_len, target = SFX[base]
    out = trim(a, rate, max_len)
    out = gain_to(out, target, -3.0)
    save(name, out, rate)
    log.append(f"{name}: {len(a) / rate:.2f}s -> {len(out) / rate:.2f}s")

# 발소리: 걸음마다 잘라 한 파일씩
for kind in ("wood", "grass"):
    n = 0
    for f in sorted(glob.glob(os.path.join(ORIG, f"sfx_step_{kind}_*.wav"))):
        a, rate = load(f)
        e, w = env(a.mean(axis=1), rate)
        peak = e.max()
        thr = peak * 10 ** (-14 / 20)
        hits, last = [], -10 ** 9
        for i in range(1, len(e) - 1):
            if e[i] > thr and e[i] >= e[i - 1] and e[i] >= e[i + 1] and (i - last) * w > 0.18 * rate:
                hits.append(i); last = i
        for h in hits:
            st = max(0, h * w - int(0.03 * rate))
            seg = a[st:st + int(0.40 * rate)]
            seg = trim(seg, rate, 0.35, rel_db=-35)
            if len(seg) < int(0.05 * rate):
                continue
            n += 1
            save(f"sfx_step_{kind}_{n}", gain_to(seg, -22.0, -3.0), rate)
            if n >= 6:
                break
        log.append(f"{os.path.basename(f)}: {len(hits)} step(s)")
        if n >= 6:
            break
    log.append(f"sfx_step_{kind}: {n} file(s)")

# ------------------------------------------------------------------ 환경음 루프(이음새 그대로, 크기만)
AMB = {"amb_fire": -30, "amb_kettle": -32, "amb_lake": -30, "amb_wind": -32}
for f in sorted(glob.glob(os.path.join(ORIG, "amb_*.wav"))):
    name = os.path.splitext(os.path.basename(f))[0]
    if name.endswith("_old"):
        continue
    base = next((k for k in AMB if name.startswith(k)), None)
    if base is None:
        continue
    a, rate = load(f)
    save(name, gain_to(a, AMB[base], -3.0), rate)
    log.append(f"{name}: loop {len(a) / rate:.2f}s, RMS -> {AMB[base]} dB")

open(os.path.join(HERE, "process_log.txt"), "w", encoding="utf-8").write("\n".join(log))
print("\n".join(log))
