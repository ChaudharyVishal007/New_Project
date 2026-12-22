"""
Rectify a side-view reference photo into an orthographic image in the vehicle's own metres (blueprint reconstruction).

  python3 Tools/Vehicles/rectify_side.py <config.json>

config: {"photo": path, "out": path, "px_per_m": 300,
         "src_px": [[x, y] x4], "dst_m": [[Y, Z] x4],        # perspective fit: e.g. wheel centres and ground contacts
         "front_axle_y": -1.0365, "wheelbase": 2.36,         # Blender y of the front axle; Y in dst_m runs rearward from it
         "overhang_scale": [front, rear], "height_scale": {"pivot": z0, "k": k},   # corrections to published L and H
         "y_range": [y0, y1], "z_range": [0, z1], "grid": true}
Blender frame: front is -y; the output image has the front on the LEFT (y grows to the right) and z up.
Measured image, not a guess: every output pixel is the photo pixel that the fitted plane mapping sends there.
"""
import json, sys
import numpy as np
from PIL import Image, ImageDraw

def homography(src, dst):
    A = []
    for (x, y), (X, Y) in zip(src, dst):
        A.append([x, y, 1, 0, 0, 0, -X * x, -X * y, -X]); A.append([0, 0, 0, x, y, 1, -Y * x, -Y * y, -Y])
    _, _, V = np.linalg.svd(np.array(A, float)); return V[-1].reshape(3, 3)

def run(c):
    im = np.asarray(Image.open(c["photo"]).convert("RGB")).astype(np.float32)
    H = homography(c["src_px"], c["dst_m"]); Hi = np.linalg.inv(H)
    ppm = c["px_per_m"]; (y0, y1), (z0, z1) = c["y_range"], c["z_range"]
    W, Ht = int((y1 - y0) * ppm), int((z1 - z0) * ppm)
    ys = y0 + (np.arange(W) + 0.5) / ppm; zs = z1 - (np.arange(Ht) + 0.5) / ppm
    Y, Z = np.meshgrid(ys, zs)
    fa, wb = c["front_axle_y"], c["wheelbase"]; fs, rs = c["overhang_scale"]; hp, hk = c["height_scale"]["pivot"], c["height_scale"]["k"]
    # undo the corrections: model metres -> plane metres of the fit
    Yp = Y - fa
    Yp = np.where(Yp < 0, Yp / fs, np.where(Yp > wb, wb + (Yp - wb) / rs, Yp))
    Zp = np.where(Z > hp, hp + (Z - hp) / hk, Z)
    P = Hi @ np.stack([Yp.ravel(), Zp.ravel(), np.ones(Yp.size)])
    px, py = P[0] / P[2], P[1] / P[2]
    h, w = im.shape[:2]
    xi, yi = np.clip(px, 0, w - 1).astype(int), np.clip(py, 0, h - 1).astype(int)
    out = im[yi, xi].reshape(Ht, W, 3)
    out[((px < 0) | (px >= w) | (py < 0) | (py >= h)).reshape(Ht, W)] = 40
    img = Image.fromarray(out.astype(np.uint8))
    if c.get("grid", True):
        d = ImageDraw.Draw(img)
        for k in range(int(np.ceil(y0 * 10)), int(np.floor(y1 * 10)) + 1):
            x = (k / 10 - y0) * ppm; d.line([(x, 0), (x, Ht)], fill=(255, 0, 0) if k % 5 == 0 else (255, 170, 170), width=1)
            if k % 5 == 0: d.text((x + 2, 2), f"{k / 10:+.1f}", fill=(255, 255, 0))
        for k in range(int(np.ceil(z0 * 10)), int(np.floor(z1 * 10)) + 1):
            yy = (z1 - k / 10) * ppm; d.line([(0, yy), (W, yy)], fill=(255, 0, 0) if k % 5 == 0 else (255, 170, 170), width=1)
            if k % 5 == 0: d.text((2, yy + 2), f"{k / 10:.1f}", fill=(255, 255, 0))
    img.save(c["out"]); return c["out"], (W, Ht)

if __name__ == "__main__":
    print(run(json.load(open(sys.argv[1]))))
