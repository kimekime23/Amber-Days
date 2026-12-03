"""Sound/ 검수: 길이·형식·피크·대략 음량(RMS dBFS)·앞뒤 무음·클리핑·반복 재생 이음새.
blender -b --factory-startup --python-exit-code 1 -P Tools/SoundCheck/check.py  (Blender aud 모듈로 wav/mp3 읽음)
결과: Tools/SoundCheck/report.txt"""
import aud, os, glob, math
import numpy as np

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Sound")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "report.txt")


def db(x):
    return 20 * math.log10(max(x, 1e-9))


def analyse(path):
    snd = aud.Sound(path)
    rate, ch = snd.specs
    rate, ch = int(rate), int(ch)
    a = np.asarray(snd.data(), dtype=np.float32)          # frames x channels
    if a.ndim == 1:
        a = a[:, None]
    mono = a.mean(axis=1)
    n = len(mono)
    dur = n / rate
    peak = float(np.abs(a).max()) if n else 0.0
    rms = float(np.sqrt((mono ** 2).mean())) if n else 0.0
    clip = int((np.abs(a) >= 0.999).sum())
    # 앞뒤 무음(-50 dBFS 아래가 이어진 길이)
    thr = 10 ** (-50 / 20)
    loud = np.where(np.abs(mono) > thr)[0]
    lead = loud[0] / rate if len(loud) else dur
    trail = (n - 1 - loud[-1]) / rate if len(loud) else dur
    # 이음새: 끝 20 ms와 처음 20 ms의 음량 차, 끝 샘플과 첫 샘플의 차
    w = max(1, int(rate * 0.02))
    head = float(np.sqrt((mono[:w] ** 2).mean())); tail = float(np.sqrt((mono[-w:] ** 2).mean()))
    seam_jump = float(np.abs(a[0] - a[-1]).max())
    # 음량 흔들림(긴 파일): 1초 단위 RMS의 최대-최소 dB
    sec = [float(np.sqrt((mono[i:i + rate] ** 2).mean())) for i in range(0, n - rate, rate)]
    spread = (db(max(sec)) - db(min(s for s in sec if s > 1e-6))) if len(sec) > 2 and max(sec) > 1e-6 else 0.0
    return dict(rate=rate, ch=ch, dur=dur, peak=db(peak), rms=db(rms), clip=clip, lead=lead, trail=trail,
                head=db(head), tail=db(tail), jump=seam_jump, spread=spread)


lines = []
for sub in ("", "_original"):
    files = sorted(glob.glob(os.path.join(ROOT, sub, "*.wav")) + glob.glob(os.path.join(ROOT, sub, "*.mp3")) + glob.glob(os.path.join(ROOT, sub, "*.ogg")))
    lines.append(f"===== Sound/{sub or '.'} ({len(files)})")
    lines.append(f"{'file':28s} {'Hz':>6s} {'ch':>2s} {'sec':>6s} {'peak':>6s} {'rms':>6s} {'clip':>5s} {'lead':>5s} {'trail':>5s} {'head':>6s} {'tail':>6s} {'jump':>5s} {'spread':>6s}")
    for f in files:
        try:
            r = analyse(f)
        except Exception as e:
            lines.append(f"{os.path.basename(f):28s} ERROR {e}")
            continue
        lines.append(f"{os.path.basename(f):28s} {r['rate']:6d} {r['ch']:2d} {r['dur']:6.2f} {r['peak']:6.1f} {r['rms']:6.1f} {r['clip']:5d} "
                     f"{r['lead']:5.2f} {r['trail']:5.2f} {r['head']:6.1f} {r['tail']:6.1f} {r['jump']:5.2f} {r['spread']:6.1f}")
open(OUT, "w", encoding="utf-8").write("\n".join(lines))
print("\n".join(lines))
