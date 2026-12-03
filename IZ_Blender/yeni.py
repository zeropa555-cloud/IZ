"""İZ ek modeller: yeni tuzaklar (Yapışkan, Karartma) + ek oda modülleri (Sunucu kabini, Cam bölme)."""
import sys, os, math, random
sys.path.insert(0, "/home/claude/izart")
import bpy
from izlib import *

OUT = "/home/claude/izart/out"
PREV = "/home/claude/izart/prev"
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)
ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def want(n):
    return not ONLY or n in ONLY


def save(name, **prev):
    export_fbx(f"{OUT}/{name}.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{name}.blend")
    preview(f"{PREV}/p_{name}.png", **prev)
    print("OK", name)


# ───────── YAPIŞKAN TUZAK: kaçanı yavaşlatır ─────────
if want("IZ_TuzakYapiskan"):
    reset()
    random.seed(3)
    R = 0.8
    taban = [cyl("t", R, 0.03, (0, 0, 0.015), "IZ_MetalKoyu", verts=28, bevel=0.008)]
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        taban.append(box(f"k{i}", (0.12, 0.05, 0.03), (math.cos(a) * R * 0.92, math.sin(a) * R * 0.92, 0.035), "IZ_MetalOrta", rot=(0, 0, 45 * i + 22.5)))
    jel = []
    for i in range(9):
        a = random.uniform(0, math.tau)
        r = random.uniform(0.0, R * 0.62)
        s = random.uniform(0.12, 0.24)
        jel.append(sphere(f"j{i}", s, (math.cos(a) * r, math.sin(a) * r, 0.03), "IZ_Kaucuk", seg=14, rings=8, scale=(1, 1, 0.22)))
    isik = [torus("i", R * 0.82, 0.012, (0, 0, 0.04), "IZ_IsikTurkuaz", seg=40, seg2=4)]
    for i in range(6):
        a = random.uniform(0, math.tau)
        r = random.uniform(0.1, R * 0.55)
        isik.append(sphere(f"b{i}", random.uniform(0.03, 0.05), (math.cos(a) * r, math.sin(a) * r, 0.065), "IZ_IsikTurkuaz", seg=8, rings=6))
    root = empty("IZ_TuzakYapiskan")
    for nm, obs in (("Taban", taban), ("Jel", jel), ("Isik", isik)):
        join(nm, obs).parent = root
    save("IZ_TuzakYapiskan", target=(0, 0, 0.05), dist=2.6, elev=40)

# ───────── KARARTMA TUZAĞI: kaçanın ekranını karartır ─────────
if want("IZ_TuzakKarartma"):
    reset()
    R = 0.65
    taban = [cyl("t", R, 0.035, (0, 0, 0.0175), "IZ_MetalKoyu", verts=6, bevel=0.01),
             cyl("t2", R * 0.62, 0.03, (0, 0, 0.05), "IZ_MetalOrta", verts=6)]
    for i in range(3):
        a = math.radians(120 * i + 30)
        taban.append(box(f"a{i}", (0.06, 0.05, 0.18), (math.cos(a) * 0.2, math.sin(a) * 0.2, 0.14), "IZ_MetalOrta", rot=(0, 0, 120 * i + 30)))
    lens = [sphere("d", 0.15, (0, 0, 0.2), "IZ_MetalKoyu", seg=18, rings=10, scale=(1, 1, 0.8)),
            cyl("c", 0.09, 0.03, (0, 0, 0.33), "IZ_MetalAcik", verts=16)]
    isik = [sphere("l", 0.07, (0, 0, 0.35), "IZ_IsikKirmizi", seg=12, rings=8),
            torus("r", R * 0.62, 0.013, (0, 0, 0.068), "IZ_IsikKirmizi", seg=6, seg2=4)]
    root = empty("IZ_TuzakKarartma")
    for nm, obs in (("Taban", taban), ("Lens", lens), ("Isik", isik)):
        join(nm, obs).parent = root
    save("IZ_TuzakKarartma", target=(0, 0, 0.12), dist=2.4, elev=32)

# ───────── SUNUCU KABİNİ (Sunucu odası modülü, 1.0 x 0.8 x 1.3) ─────────
if want("IZ_SunucuKabini"):
    reset()
    random.seed(5)
    W, D, H = 1.0, 0.8, 1.3
    g = [box("govde", (W, D, H - 0.06), (0, 0, (H - 0.06) / 2 + 0.06), "IZ_MetalKoyu", bevel=0.01),
         box("kaide", (W - 0.04, D - 0.04, 0.06), (0, 0, 0.03), "IZ_Kaucuk")]
    for side in (-1, 1):
        g.append(box("kapak", (W - 0.08, 0.02, H - 0.16), (0, side * (D / 2 + 0.005), H / 2 + 0.03), "IZ_MetalOrta", bevel=0.004))
        for k in range(7):
            z = 0.18 + k * 0.15
            g.append(box("unite", (W - 0.16, 0.012, 0.11), (0, side * (D / 2 + 0.02), z), "IZ_MetalKoyu"))
    g.append(box("ust", (W, D, 0.04), (0, 0, H + 0.02), "IZ_MetalOrta"))
    isik = []
    for side in (-1, 1):
        for k in range(7):
            z = 0.18 + k * 0.15
            for j in range(random.randint(2, 5)):
                x = random.uniform(-W / 2 + 0.12, W / 2 - 0.12)
                isik.append(box("led", (0.03, 0.012, 0.015), (x, side * (D / 2 + 0.028), z + 0.02), "IZ_IsikTurkuaz"))
    root = empty("IZ_SunucuKabini")
    join("Govde", g).parent = root
    join("Isik", isik).parent = root
    empty("IZ_Ileri", (0, -1, 0.6), root)
    save("IZ_SunucuKabini", target=(0, 0, 0.65), dist=3.4, elev=18)

# ───────── CAM BÖLME (Karantina modülü, 1.0 x 0.14 x 1.45) ─────────
if want("IZ_CamBolme"):
    reset()
    W, D, H = 1.0, 0.14, 1.45
    g = [box("alt", (W, D, 0.12), (0, 0, 0.06), "IZ_MetalOrta", bevel=0.01),
         box("ust", (W, D * 0.8, 0.05), (0, 0, H - 0.025), "IZ_MetalOrta")]
    for x in (-W / 2 + 0.025, W / 2 - 0.025):
        g.append(box("dik", (0.05, D, H), (x, 0, H / 2), "IZ_MetalKoyu"))
    g += [box(f"s{i}", (W / 8, D + 0.005, 0.05), (-W / 2 + W / 16 + i * W / 8, 0, 0.145), "IZ_Uyari" if i % 2 == 0 else "IZ_MetalKoyu") for i in range(8)]
    cam = [box("cam", (W - 0.06, 0.02, H - 0.2), (0, 0, 0.12 + (H - 0.2) / 2 + 0.02), "IZ_Cam")]
    isik = [box("serit", (W - 0.1, D * 0.6, 0.012), (0, 0, H + 0.006), "IZ_IsikBeyaz")]
    root = empty("IZ_CamBolme")
    join("Govde", g).parent = root
    join("Cam", cam).parent = root
    join("Isik", isik).parent = root
    empty("IZ_Ileri", (0, -1, 0.6), root)
    save("IZ_CamBolme", target=(0, 0, 0.7), dist=3.0, elev=15)
