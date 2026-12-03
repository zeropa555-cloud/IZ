"""İZ Arşiv odası: çift taraflı arşiv dolabı modülü (1.0 m genişlik, 0.6 m derinlik, 1.3 m yükseklik).
Oyunda yan yana dizilip raf sıraları oluşturulur (genişliği editör ölçekler)."""
import sys, os, random
sys.path.insert(0, "/home/claude/izart")
import bpy
from izlib import *

OUT = "/home/claude/izart/out"
os.makedirs(OUT, exist_ok=True)

reset()
random.seed(11)
W, D, H = 1.0, 0.6, 1.3
g = []
# kaide ve tavan
g.append(box("kaide", (W, D, 0.08), (0, 0, 0.04), "IZ_MetalKoyu", bevel=0.01))
g.append(box("ust", (W, D, 0.05), (0, 0, H - 0.025), "IZ_MetalOrta", bevel=0.01))
# yan dikmeler
for x in (-W / 2 + 0.025, W / 2 - 0.025):
    g.append(box("yan", (0.05, D, H), (x, 0, H / 2), "IZ_MetalOrta", bevel=0.006))
# orta sırt paneli (çift taraflı)
g.append(box("sirt", (W - 0.05, 0.03, H - 0.1), (0, 0, H / 2), "IZ_MetalKoyu"))
# raflar
for z in (0.45, 0.86):
    g.append(box("raf", (W - 0.06, D - 0.02, 0.03), (0, 0, z), "IZ_MetalOrta", bevel=0.005))

klasor = []
for side in (-1, 1):
    for z0 in (0.08, 0.465, 0.875):
        x = -W / 2 + 0.07
        while x < W / 2 - 0.12:
            w = random.uniform(0.06, 0.13)
            h = random.uniform(0.24, 0.34)
            m = random.choices(["IZ_Panel", "IZ_Kumas", "IZ_MetalAcik", "IZ_Uyari"], [5, 3, 2, 1])[0]
            y = side * random.uniform(0.15, 0.17)
            klasor.append(box("klasor", (w, 0.24, h), (x + w / 2, y, z0 + h / 2 + 0.005), m, bevel=0.004))
            x += w + random.uniform(0.004, 0.02)
            if random.random() < 0.08:
                x += 0.12  # boşluk
        # raf etiketi
        g.append(box("etiket", (0.16, 0.005, 0.05), (W / 2 - 0.15, side * (D / 2 - 0.005), z0 + 0.36 if z0 > 0.1 else 0.42), "IZ_Panel"))

isik = [box("serit", (W - 0.14, 0.03, 0.02), (0, s * (D / 2 - 0.03), H + 0.005), "IZ_IsikTuruncu") for s in (-1, 1)]

root = empty("IZ_ArsivDolabi")
join("Govde", g).parent = root
join("Klasorler", klasor).parent = root
join("Isik", isik).parent = root
empty("IZ_Ileri", (0, -1, 0.6), root)

export_fbx(f"{OUT}/IZ_ArsivDolabi.fbx")
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/IZ_ArsivDolabi.blend")
preview("/home/claude/izart/prev/p_IZ_ArsivDolabi.png", target=(0, 0, 0.6), dist=3.2, elev=20, azim=-35)
print("OK IZ_ArsivDolabi")
