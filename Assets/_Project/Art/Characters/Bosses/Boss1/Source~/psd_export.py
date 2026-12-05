"""Xuất từng layer PSD (8-bit RGB) thành PNG cắt sát, kèm JSON vị trí + điểm khớp.
Dùng: python -I psd_export.py <file.psd> <out_dir>
"""
import json, os, struct, sys
import numpy as np
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
d = open(src, "rb").read()
assert d[:4] == b"8BPS"
_, h, w, depth, mode = struct.unpack(">HIIHH", d[12:26])
assert depth == 8 and mode == 3
p = 26
p += 4 + struct.unpack(">I", d[p:p + 4])[0]
p += 4 + struct.unpack(">I", d[p:p + 4])[0]
p += 4  # layer & mask length
p += 4  # layer info length
n = abs(struct.unpack(">h", d[p:p + 2])[0]); p += 2

layers = []
for _ in range(n):
    t, l, b, r = struct.unpack(">iiii", d[p:p + 16]); p += 16
    nc = struct.unpack(">H", d[p:p + 2])[0]; p += 2
    chans = []
    for _ in range(nc):
        cid, ln = struct.unpack(">hI", d[p:p + 6]); p += 6
        chans.append((cid, ln))
    p += 8
    flags = d[p + 2]; p += 4
    ex = struct.unpack(">I", d[p:p + 4])[0]; q = p + 4; p = q + ex
    q += 4 + struct.unpack(">I", d[q:q + 4])[0]
    q += 4 + struct.unpack(">I", d[q:q + 4])[0]
    ln = d[q]; name = d[q + 1:q + 1 + ln].decode("latin1")
    k = q
    while k < p - 12:
        if d[k:k + 8] == b"8BIMluni":
            cnt = struct.unpack(">I", d[k + 12:k + 16])[0]
            name = d[k + 16:k + 16 + cnt * 2].decode("utf-16-be"); break
        k += 1
    layers.append(dict(name=name.rstrip("\x00"), t=t, l=l, b=b, r=r, chans=chans, hidden=bool(flags & 2)))

def decode(buf, lw, lh):
    comp = struct.unpack(">H", buf[:2])[0]
    if lw == 0 or lh == 0:
        return np.zeros((lh, lw), np.uint8)
    if comp == 0:
        return np.frombuffer(buf[2:2 + lw * lh], np.uint8).reshape(lh, lw)
    assert comp == 1, comp
    counts = struct.unpack(">" + "H" * lh, buf[2:2 + 2 * lh])
    q = 2 + 2 * lh; rows = []
    for c in counts:
        row = bytearray(); e = q + c
        while q < e:
            hdr = buf[q]; q += 1
            if hdr < 128:
                row += buf[q:q + hdr + 1]; q += hdr + 1
            elif hdr > 128:
                row += bytes([buf[q]]) * (257 - hdr); q += 1
        rows.append(bytes(row[:lw]))
    return np.frombuffer(b"".join(rows), np.uint8).reshape(lh, lw)

info = {"width": w, "height": h, "layers": []}
masks = {}
for L in layers:
    lw, lh = L["r"] - L["l"], L["b"] - L["t"]
    ch = {}
    for cid, ln in L["chans"]:
        ch[cid] = decode(d[p:p + ln], lw, lh); p += ln
    if lw <= 0 or lh <= 0 or L["hidden"] or "Background" in L["name"] or "Reference" in L["name"]:
        continue
    rgba = np.dstack([ch[0], ch[1], ch[2], ch.get(-1, np.full((lh, lw), 255, np.uint8))])
    full = np.zeros((h, w, 4), np.uint8)
    full[L["t"]:L["b"], L["l"]:L["r"]] = rgba
    key = L["name"].split(" ", 1)[1].replace(" - reconstructed", "").replace(" ", "")
    masks[key] = full
info["order"] = list(masks.keys())  # dưới -> trên

# Tách viên đá vàng khỏi Torso thành mảnh riêng
torso = masks["Torso"]
rgb = torso[..., :3].astype(int)
gold = (torso[..., 3] > 0) & (rgb[..., 0] > 150) & (rgb[..., 0] - rgb[..., 2] > 60)
if gold.sum():
    gem = np.zeros_like(torso); gem[gold] = torso[gold]
    masks["Gem"] = gem
    info["order"].insert(info["order"].index("Torso") + 1, "Gem")

def bbox(a):
    ys, xs = np.where(a[..., 3] > 0)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1

for key in info["order"]:
    a = masks[key]
    x0, y0, x1, y1 = bbox(a)
    fn = f"SPR_Boss1_{key}.png"
    Image.fromarray(a[y0:y1, x0:x1]).save(os.path.join(out, fn))
    info["layers"].append(dict(key=key, file=fn, x0=x0, y0=y0, x1=x1, y1=y1))

def joint(a, b):
    m = (masks[a][..., 3] > 0) & (masks[b][..., 3] > 0)
    if m.sum() == 0:
        # không chồng: lấy điểm gần nhất giữa hai mảnh
        ya, xa = np.where(masks[a][..., 3] > 0); yb, xb = np.where(masks[b][..., 3] > 0)
        A = np.stack([xa, ya], 1)[::7]; B = np.stack([xb, yb], 1)[::7]
        dd = ((A[:, None, :] - B[None, :, :]) ** 2).sum(-1); i, j = np.unravel_index(dd.argmin(), dd.shape)
        return [float((A[i][0] + B[j][0]) / 2), float((A[i][1] + B[j][1]) / 2), 0]
    ys, xs = np.where(m)
    return [float(xs.mean()), float(ys.mean()), int(m.sum())]

def centroid(k):
    ys, xs = np.where(masks[k][..., 3] > 0); return [float(xs.mean()), float(ys.mean())]

pairs = {
    "Neck": ("Head", "Torso"),
    "Shoulder_F": ("Frontshoulder", "Torso"), "Elbow_F": ("Frontupperarm", "Frontforearm"), "Wrist_F": ("Frontforearm", "Frontfist"),
    "Shoulder_B": ("Backshoulder", "Torso"), "Elbow_B": ("Backupperarm", "Backforearm"), "Wrist_B": ("Backforearm", "Backfist"),
    "Hip_F": ("Pelvis", "Frontleg"), "Ankle_F": ("Frontleg", "Frontfoot"),
    "Hip_B": ("Pelvis", "Backleg"), "Ankle_B": ("Backleg", "Backfoot"),
}
info["joints"] = {k: joint(*v) for k, v in pairs.items()}
info["centroids"] = {k: centroid(k) for k in info["order"]}
json.dump(info, open(os.path.join(out, "boss1_parts.json"), "w"), indent=1)
for k, v in info["joints"].items(): print(k, [round(x, 1) for x in v])
for L in info["layers"]: print(L["key"], L["x0"], L["y0"], L["x1"], L["y1"])
