"""PNG 읽기·쓰기(외부 라이브러리 없이), 팽창."""
import numpy as np, zlib, struct

def save_png(path, arr):
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, data):
        c = struct.pack(">I", len(data)) + t + data
        return c + struct.pack(">I", zlib.crc32(t + data) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                           + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

def load_png(path):
    """RGBA 8bit PNG(save_png로 쓴 것) → float 배열."""
    data = open(path, "rb").read(); i = 8; idat = b""; w = h = 0
    while i < len(data):
        n = struct.unpack(">I", data[i:i + 4])[0]; t = data[i + 4:i + 8]; c = data[i + 8:i + 8 + n]
        if t == b"IHDR": w, h = struct.unpack(">II", c[:8])
        if t == b"IDAT": idat += c
        i += 12 + n
    raw = np.frombuffer(zlib.decompress(idat), np.uint8).reshape(h, w * 4 + 1)
    assert (raw[:, 0] == 0).all(), "필터 없는 PNG만"
    return raw[:, 1:].reshape(h, w, 4).astype(np.float32) / 255

def dilate(m, r):
    o = m.copy()
    for _ in range(r):
        o = o | np.roll(o, 1, 0) | np.roll(o, -1, 0) | np.roll(o, 1, 1) | np.roll(o, -1, 1)
    return o
