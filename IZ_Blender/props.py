"""İZ oyun objeleri + dekor → her biri ayrı FBX.
Her dosyada kök boş nesne (dosya adı) ve altında isimli parçalar var; oyun kodu parçaları isimle bulur.
Yönü önemli olanlarda 'IZ_Ileri' boş nesnesi ön tarafı gösterir (Blender'da -Y)."""
import sys, math, os
sys.path.insert(0, "/home/claude/izart")
import bpy
from izlib import *

OUT = "/home/claude/izart/out"
os.makedirs(OUT, exist_ok=True)
ONLY_NOPREV = True
ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def stripes(name, w, h, d, loc, n=6, axis='X', rot=(0, 0, 0)):
    """Sarı-siyah uyarı şeridi (eğik görünüm için dönüşümlü bloklar)."""
    obs = []
    step = w / n
    for i in range(n):
        m = "IZ_Uyari" if i % 2 == 0 else "IZ_MetalKoyu"
        off = -w / 2 + step * (i + 0.5)
        p = (loc[0] + off, loc[1], loc[2]) if axis == 'X' else (loc[0], loc[1] + off, loc[2])
        s = (step, d, h) if axis == 'X' else (d, step, h)
        obs.append(box(f"{name}{i}", s, p, m))
    return obs


def group(name, children_named, ileri=None):
    """children_named: {parça adı: [nesneler]} → kök boş + birleştirilmiş parçalar."""
    root = empty(name)
    for part, obs in children_named.items():
        ob = join(part, obs)
        ob.parent = root
    if ileri is not None:
        empty("IZ_Ileri", ileri, root)
    return root


def save(name, prev=None):
    path = f"{OUT}/{name}.fbx"
    export_fbx(path)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{name}.blend")
    if prev and not ONLY_NOPREV:
        preview(f"/home/claude/izart/prev/p_{name}.png", **prev)
    print("OK", name)


def want(n):
    return not ONLY or n in ONLY


# ───────────────────────── KART İSTASYONU ─────────────────────────
if want("IZ_KartIstasyonu"):
    reset()
    kaide = [
        cyl("a", 0.34, 0.08, (0, 0, 0.04), "IZ_MetalKoyu", verts=6, bevel=0.015),
        cyl("b", 0.27, 0.05, (0, 0, 0.105), "IZ_MetalOrta", verts=6),
        cyl("c", 0.13, 0.62, (0, 0, 0.44), "IZ_Panel", verts=6, r2=0.10, bevel=0.01),
        cyl("d", 0.20, 0.06, (0, 0, 0.78), "IZ_MetalOrta", verts=6, bevel=0.01),
        cyl("e", 0.16, 0.025, (0, 0, 0.82), "IZ_MetalKoyu", verts=6),
    ]
    for i in range(3):
        a = math.radians(30 + 120 * i)
        kaide.append(box(f"f{i}", (0.03, 0.06, 0.5), (math.cos(a) * 0.115, math.sin(a) * 0.115, 0.44), "IZ_MetalKoyu", rot=(0, 0, math.degrees(a))))
    halka = [torus("h", 0.17, 0.018, (0, 0, 0.83), "IZ_IsikTuruncu", seg=24, seg2=6),
             cyl("h2", 0.30, 0.012, (0, 0, 0.084), "IZ_IsikTuruncu", verts=6, cap=True)]
    kart = [box("k", (0.30, 0.20, 0.02), (0, 0, 0), "IZ_Panel", bevel=0.008),
            box("k2", (0.30, 0.05, 0.022), (0, 0.055, 0), "IZ_IsikTuruncu"),
            box("k3", (0.06, 0.05, 0.024), (-0.09, -0.04, 0), "IZ_MetalAcik", bevel=0.005)]
    root = empty("IZ_KartIstasyonu")
    for nm, obs in (("Kaide", kaide), ("Halka", halka)):
        join(nm, obs).parent = root
    k = join("Kart", kart, keep_origin=(0, 0, 0))
    k.location = (0, 0, 1.0)
    k.parent = root
    save("IZ_KartIstasyonu", dict(target=(0, 0, 0.55), dist=2.6, elev=20))

# ───────────────────────── ÇIKIŞ KAPISI ─────────────────────────
if want("IZ_CikisKapisi"):
    reset()
    W, H = 1.8, 2.3
    frame = [
        box("sol", (0.32, 0.5, H + 0.2), (-W / 2 - 0.16, 0, (H + 0.2) / 2), "IZ_MetalOrta", bevel=0.03),
        box("sag", (0.32, 0.5, H + 0.2), (W / 2 + 0.16, 0, (H + 0.2) / 2), "IZ_MetalOrta", bevel=0.03),
        box("ust", (W + 0.64, 0.5, 0.4), (0, 0, H + 0.3), "IZ_MetalOrta", bevel=0.03),
        box("esik", (W + 0.3, 0.6, 0.05), (0, 0, 0.025), "IZ_MetalKoyu"),
        box("pist1", (0.08, 0.56, H), (-W / 2 - 0.02, 0, H / 2), "IZ_MetalKoyu"),
        box("pist2", (0.08, 0.56, H), (W / 2 + 0.02, 0, H / 2), "IZ_MetalKoyu"),
        box("ust2", (W + 0.1, 0.56, 0.08), (0, 0, H + 0.04), "IZ_MetalKoyu"),
    ]
    for y in (-0.26, 0.26):
        frame += stripes("u", W + 0.5, 0.12, 0.02, (0, y, H + 0.2), n=10)
        for x in (-1, 1):
            frame.append(box("civata", (0.2, 0.03, 0.2), (x * (W / 2 + 0.16), y, H + 0.32), "IZ_MetalKoyu", bevel=0.02))
    isik = [box("i1", (W + 0.2, 0.52, 0.04), (0, 0, H + 0.52), "IZ_IsikKirmizi"),
            box("i2", (0.04, 0.52, H), (-W / 2 - 0.33, 0, H / 2), "IZ_IsikKirmizi"),
            box("i3", (0.04, 0.52, H), (W / 2 + 0.33, 0, H / 2), "IZ_IsikKirmizi")]
    root = empty("IZ_CikisKapisi")
    join("Cerceve", frame).parent = root
    join("Isik", isik).parent = root
    for nm, sx in (("KapiSol", -1), ("KapiSag", 1)):
        pw = W / 2
        p = [box("p", (pw, 0.16, H), (sx * pw / 2, 0, H / 2), "IZ_Panel", bevel=0.02),
             box("pk", (pw - 0.12, 0.18, 0.5), (sx * pw / 2, 0, H * 0.78), "IZ_MetalKoyu", bevel=0.01),
             box("pc", (pw - 0.22, 0.19, 0.36), (sx * pw / 2, 0, H * 0.78), "IZ_Cam"),
             box("pr", (0.06, 0.18, H), (sx * 0.03, 0, H / 2), "IZ_MetalKoyu")]
        p += stripes("ps", pw - 0.1, 0.1, 0.18, (sx * pw / 2, 0, 0.35), n=6)
        p += [box("pt", (pw - 0.1, 0.18, 0.04), (sx * pw / 2, 0, 1.15), "IZ_MetalOrta")]
        join(nm, p, keep_origin=(0, 0, 0)).parent = root
    save("IZ_CikisKapisi", dict(target=(0, 0, 1.3), dist=5.5, elev=10, azim=-25))

# ───────────────────────── DİKEN TUZAĞI ─────────────────────────
if want("IZ_TuzakDiken"):
    reset()
    R = 0.6
    taban = [cyl("t", R, 0.05, (0, 0, 0.025), "IZ_MetalKoyu", verts=8, bevel=0.01),
             cyl("t2", R * 0.82, 0.02, (0, 0, 0.055), "IZ_MetalOrta", verts=8)]
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        taban.append(box(f"v{i}", (0.07, 0.07, 0.02), (math.cos(a) * R * 0.9, math.sin(a) * R * 0.9, 0.055), "IZ_MetalAcik", bevel=0.01))
    isik = [torus("i", R * 0.92, 0.012, (0, 0, 0.05), "IZ_IsikKirmizi", seg=32, seg2=4)]
    spikes = []
    for x in range(-2, 3):
        for y in range(-2, 3):
            if x * x + y * y > 5: continue
            spikes.append(cyl(f"s{x}{y}", 0.035, 0.30, (x * 0.18, y * 0.18, 0.15), "IZ_MetalAcik", verts=6, r2=0.0))
            spikes.append(cyl(f"d{x}{y}", 0.05, 0.03, (x * 0.18, y * 0.18, 0.015), "IZ_MetalKoyu", verts=6))
    root = empty("IZ_TuzakDiken")
    join("Taban", taban).parent = root
    join("Isik", isik).parent = root
    d = join("Dikenler", spikes, keep_origin=(0, 0, 0))
    d.location = (0, 0, 0.06)
    d.parent = root
    save("IZ_TuzakDiken", dict(target=(0, 0, 0.1), dist=2.4, elev=35))

# ───────────────────────── ALARM TUZAĞI ─────────────────────────
if want("IZ_TuzakAlarm"):
    reset()
    R = 0.65
    taban = [cyl("t", R, 0.04, (0, 0, 0.02), "IZ_MetalKoyu", verts=24, bevel=0.01),
             cyl("t2", R * 0.55, 0.03, (0, 0, 0.05), "IZ_MetalOrta", verts=24)]
    for i in range(12):
        a = math.radians(30 * i)
        taban.append(box(f"c{i}", (0.10, 0.02, 0.012), (math.cos(a) * R * 0.78, math.sin(a) * R * 0.78, 0.045), "IZ_MetalOrta", rot=(0, 0, 30 * i)))
    sensor = [sphere("s", 0.13, (0, 0, 0.06), "IZ_MetalAcik", seg=16, rings=8, scale=(1, 1, 0.55)),
              cyl("s2", 0.015, 0.16, (0, 0, 0.16), "IZ_MetalKoyu", verts=6)]
    isik = [torus("i", R * 0.55, 0.015, (0, 0, 0.065), "IZ_IsikTuruncu", seg=32, seg2=4),
            sphere("l", 0.06, (0, 0, 0.11), "IZ_IsikTuruncu", seg=12, rings=6),
            sphere("l2", 0.022, (0, 0, 0.25), "IZ_IsikTuruncu", seg=8, rings=6)]
    root = empty("IZ_TuzakAlarm")
    for nm, obs in (("Taban", taban), ("Sensor", sensor), ("Isik", isik)):
        join(nm, obs).parent = root
    save("IZ_TuzakAlarm", dict(target=(0, 0, 0.1), dist=2.4, elev=35))

# ───────────────────────── BAŞLANGIÇ PEDİ ─────────────────────────
if want("IZ_BaslangicPedi"):
    reset()
    taban = [cyl("t", 0.75, 0.04, (0, 0, 0.02), "IZ_MetalKoyu", verts=32, bevel=0.01),
             cyl("t2", 0.55, 0.02, (0, 0, 0.045), "IZ_MetalOrta", verts=32)]
    for i in range(4):
        taban.append(box(f"o{i}", (0.12, 0.05, 0.015), (0, -0.38, 0.055), "IZ_MetalAcik", rot=(0, 0, 90 * i)))
    isik = [torus("i", 0.66, 0.014, (0, 0, 0.045), "IZ_IsikTurkuaz", seg=40, seg2=4),
            torus("i2", 0.3, 0.01, (0, 0, 0.058), "IZ_IsikTurkuaz", seg=32, seg2=4)]
    root = empty("IZ_BaslangicPedi")
    join("Taban", taban).parent = root
    join("Isik", isik).parent = root
    save("IZ_BaslangicPedi", dict(target=(0, 0, 0.0), dist=2.6, elev=40))

# ───────────────────────── GİRİŞ KAPAĞI (dekor) ─────────────────────────
if want("IZ_GirisKapagi"):
    reset()
    W, H = 1.8, 2.35
    obs = [box("sol", (0.3, 0.4, H + 0.2), (-W / 2 - 0.15, 0, (H + 0.2) / 2), "IZ_MetalOrta", bevel=0.03),
           box("sag", (0.3, 0.4, H + 0.2), (W / 2 + 0.15, 0, (H + 0.2) / 2), "IZ_MetalOrta", bevel=0.03),
           box("ust", (W + 0.6, 0.4, 0.35), (0, 0, H + 0.27), "IZ_MetalOrta", bevel=0.03),
           box("kapi", (W, 0.12, H), (0, 0.06, H / 2), "IZ_MetalKoyu", bevel=0.02),
           cyl("tekerlek", 0.32, 0.06, (0, -0.03, H * 0.55), "IZ_MetalAcik", verts=16, rot=(90, 0, 0)),
           cyl("gobek", 0.08, 0.1, (0, -0.05, H * 0.55), "IZ_MetalOrta", verts=10, rot=(90, 0, 0))]
    for i in range(3):
        obs.append(box(f"kol{i}", (0.6, 0.04, 0.05), (0, -0.07, H * 0.55), "IZ_MetalAcik", rot=(0, 60 * i, 0)))
    obs += stripes("u", W, 0.14, 0.14, (0, 0.06, 0.12), n=8)
    isik = [box("i", (0.5, 0.42, 0.05), (0, 0, H + 0.47), "IZ_IsikTurkuaz"),
            box("i2", (0.3, 0.05, 0.12), (W / 2 + 0.15, -0.2, 1.3), "IZ_IsikTurkuaz")]
    root = empty("IZ_GirisKapagi")
    join("Govde", obs).parent = root
    join("Isik", isik).parent = root
    empty("IZ_Ileri", (0, -1, 1), root)
    save("IZ_GirisKapagi", dict(target=(0, 0, 1.2), dist=5, elev=8, azim=-20))

# ───────────────────────── GÖZETMEN KAMERASI ─────────────────────────
if want("IZ_GozetmenKamera"):
    reset()
    # duvara takılır: arka plaka +Y'de, kamera -Y'ye uzanır. Pivot = kafa eklemi
    ayak = [box("p", (0.22, 0.04, 0.3), (0, 0.3, 0), "IZ_MetalKoyu", bevel=0.01),
            box("k", (0.06, 0.26, 0.06), (0, 0.16, 0), "IZ_MetalOrta", bevel=0.01),
            sphere("e", 0.05, (0, 0.03, 0), "IZ_MetalKoyu", seg=10, rings=6)]
    govde = [box("g", (0.16, 0.34, 0.15), (0, -0.14, -0.02), "IZ_Panel", bevel=0.025, segs=2),
             box("siper", (0.2, 0.3, 0.02), (0, -0.17, 0.065), "IZ_MetalOrta", bevel=0.005),
             cyl("o", 0.055, 0.06, (0, -0.33, -0.02), "IZ_MetalKoyu", verts=16, rot=(90, 0, 0))]
    lens = [cyl("l", 0.04, 0.02, (0, -0.365, -0.02), "IZ_IsikKirmizi", verts=16, rot=(90, 0, 0)),
            sphere("led", 0.012, (0.06, -0.2, 0.04), "IZ_IsikKirmizi", seg=8, rings=6)]
    root = empty("IZ_GozetmenKamera")
    join("Ayak", ayak).parent = root
    g = join("Govde", govde + lens[:0], keep_origin=(0, 0, 0))
    g.parent = root
    l = join("Lens", lens, keep_origin=(0, 0, 0))
    l.parent = g
    empty("IZ_Ileri", (0, -1, 0), root)
    save("IZ_GozetmenKamera", dict(target=(0, 0, 0), dist=1.4, elev=15, azim=-40))

# ───────────────────────── DEKOR ─────────────────────────
if want("IZ_Konsol"):
    reset()
    g = [box("masa", (1.4, 0.7, 0.08), (0, 0, 0.78), "IZ_MetalOrta", bevel=0.02),
         box("gov", (1.3, 0.55, 0.72), (0, 0.06, 0.38), "IZ_MetalKoyu", bevel=0.02),
         box("tekme", (1.25, 0.05, 0.08), (0, -0.21, 0.04), "IZ_Kaucuk"),
         box("klavye", (0.6, 0.22, 0.03), (0, -0.16, 0.835), "IZ_MetalAcik", bevel=0.008),
         box("panel", (1.4, 0.12, 0.6), (0, 0.3, 1.1), "IZ_MetalOrta", bevel=0.02, rot=(-12, 0, 0))]
    for x in (-0.45, 0, 0.45):
        g.append(box("cer", (0.4, 0.05, 0.3), (x, 0.22, 1.12), "IZ_MetalKoyu", bevel=0.01, rot=(-12, 0, 0)))
    for i in range(6):
        g.append(cyl(f"d{i}", 0.02, 0.02, (-0.55 + i * 0.07, -0.25, 0.83), "IZ_MetalAcik", verts=8))
    ekran = [box(f"e{x}", (0.34, 0.02, 0.24), (x, 0.195, 1.12), "IZ_Ekran", rot=(-12, 0, 0)) for x in (-0.45, 0, 0.45)]
    ekran += [box("led", (0.2, 0.02, 0.02), (0.4, -0.31, 0.6), "IZ_IsikTuruncu")]
    root = empty("IZ_Konsol")
    join("Govde", g).parent = root
    join("Isik", ekran).parent = root
    empty("IZ_Ileri", (0, -1, 0.5), root)
    save("IZ_Konsol", dict(target=(0, 0, 0.7), dist=3.2, elev=18))

if want("IZ_Tank"):
    reset()
    g = [cyl("taban", 0.55, 0.3, (0, 0, 0.15), "IZ_MetalKoyu", verts=12, bevel=0.02),
         cyl("taban2", 0.48, 0.08, (0, 0, 0.34), "IZ_MetalOrta", verts=24),
         cyl("kapak", 0.5, 0.25, (0, 0, 2.18), "IZ_MetalKoyu", verts=12, bevel=0.02),
         cyl("kapak2", 0.3, 0.15, (0, 0, 2.38), "IZ_MetalOrta", verts=12)]
    for i in range(4):
        a = math.radians(45 + 90 * i)
        g.append(cyl(f"c{i}", 0.035, 1.75, (math.cos(a) * 0.47, math.sin(a) * 0.47, 1.2), "IZ_MetalAcik", verts=8))
    for x in (-1, 1):
        g.append(cyl(f"boru{x}", 0.05, 0.9, (x * 0.35, 0.0, 2.75), "IZ_MetalOrta", verts=8))
    cam = [cyl("cam", 0.44, 1.7, (0, 0, 1.22), "IZ_Cam", verts=24, cap=False)]
    sivi = [cyl("sivi", 0.40, 1.3, (0, 0, 1.03), "IZ_IsikTurkuaz", verts=20),
            box("panel", (0.3, 0.05, 0.12), (0, -0.52, 0.17), "IZ_Ekran")]
    root = empty("IZ_Tank")
    join("Govde", g).parent = root
    join("Cam", cam).parent = root
    join("Isik", sivi).parent = root
    save("IZ_Tank", dict(target=(0, 0, 1.2), dist=5, elev=12))

if want("IZ_Kasa"):
    reset()
    g = [box("k", (0.9, 0.6, 0.55), (0, 0, 0.3), "IZ_MetalOrta", bevel=0.03, segs=2),
         box("kap", (0.94, 0.64, 0.08), (0, 0, 0.58), "IZ_MetalKoyu", bevel=0.02)]
    for x in (-1, 1):
        g.append(box("kenar", (0.06, 0.64, 0.6), (x * 0.42, 0, 0.3), "IZ_MetalKoyu", bevel=0.01))
        g.append(box("tutamak", (0.03, 0.2, 0.04), (x * 0.47, 0, 0.42), "IZ_MetalAcik"))
    g += stripes("u", 0.6, 0.1, 0.62, (0, 0, 0.18), n=6)
    g.append(box("etiket", (0.3, 0.02, 0.16), (0, -0.31, 0.38), "IZ_Panel"))
    root = empty("IZ_Kasa")
    join("Govde", g).parent = root
    save("IZ_Kasa", dict(target=(0, 0, 0.3), dist=2.4, elev=20))

if want("IZ_Varil"):
    reset()
    g = [cyl("v", 0.3, 0.88, (0, 0, 0.44), "IZ_Uyari", verts=16, bevel=0.01)]
    for z in (0.12, 0.44, 0.76):
        g.append(cyl(f"b{z}", 0.315, 0.04, (0, 0, z), "IZ_MetalKoyu", verts=16))
    g += [cyl("ust", 0.27, 0.01, (0, 0, 0.885), "IZ_MetalOrta", verts=16),
          cyl("tapa", 0.05, 0.03, (0.13, 0, 0.9), "IZ_MetalKoyu", verts=8),
          box("etiket", (0.22, 0.02, 0.2), (0, -0.3, 0.6), "IZ_MetalKoyu")]
    root = empty("IZ_Varil")
    join("Govde", g).parent = root
    save("IZ_Varil", dict(target=(0, 0, 0.45), dist=2.2, elev=20))

if want("IZ_Raf"):
    reset()
    g = []
    for x in (-0.6, 0.6):
        for y in (-0.22, 0.22):
            g.append(box("ayak", (0.05, 0.05, 1.9), (x, y, 0.95), "IZ_MetalKoyu"))
    for z in (0.15, 0.7, 1.25, 1.8):
        g.append(box("raf", (1.3, 0.5, 0.04), (0, 0, z), "IZ_MetalOrta", bevel=0.01))
    import random
    random.seed(7)
    for z in (0.17, 0.72, 1.27):
        x = -0.55
        while x < 0.5:
            w = random.uniform(0.15, 0.3)
            h = random.uniform(0.15, 0.35)
            m = random.choice(["IZ_Panel", "IZ_MetalAcik", "IZ_Kumas", "IZ_Uyari"])
            g.append(box("kutu", (w, 0.35, h), (x + w / 2, random.uniform(-0.05, 0.05), z + 0.02 + h / 2), m, bevel=0.01))
            x += w + 0.04
    isik = [cyl(f"sise{i}", 0.05, 0.22, (-0.45 + i * 0.18, 0, 1.93), "IZ_IsikTurkuaz", verts=8) for i in range(5)]
    root = empty("IZ_Raf")
    join("Govde", g).parent = root
    join("Isik", isik).parent = root
    empty("IZ_Ileri", (0, -1, 1), root)
    save("IZ_Raf", dict(target=(0, 0, 1.0), dist=4, elev=12))

if want("IZ_Bariyer"):
    reset()
    g = []
    for x in (-0.5, 0.5):
        g += [box("ayak", (0.06, 0.4, 0.04), (x, 0, 0.02), "IZ_MetalKoyu"),
              box("dik", (0.05, 0.05, 0.9), (x, 0, 0.47), "IZ_MetalKoyu")]
    g += stripes("u", 1.1, 0.18, 0.05, (0, 0, 0.82), n=8)
    g += stripes("u2", 1.1, 0.1, 0.05, (0, 0, 0.45), n=8)
    isik = [sphere("l", 0.04, (0.5, 0, 0.96), "IZ_IsikTuruncu", seg=8, rings=6)]
    root = empty("IZ_Bariyer")
    join("Govde", g).parent = root
    join("Isik", isik).parent = root
    save("IZ_Bariyer", dict(target=(0, 0, 0.5), dist=2.6, elev=15))
