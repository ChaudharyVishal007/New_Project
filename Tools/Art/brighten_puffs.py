"""After build_smoke_puffs.py: lifts the render to near white so the game can tint it. python3 Tools/Art/brighten_puffs.py"""
import numpy as np
from PIL import Image
p = "Assets/BharatBus/Resources/Effects/smoke_puffs.png"; a = np.asarray(Image.open(p).convert("RGBA"), np.float32) / 255
s = a[..., 3] > .3; k = .93 / np.percentile(a[s][:, :3], 95); a[..., :3] = np.clip(a[..., :3] * k, 0, 1); a[~(a[..., 3] > .02)] = (.8, .8, .8, 0)
if k > 1.05: Image.fromarray((a * 255 + .5).astype(np.uint8)).save(p)
print("gain", round(float(k), 2))
