"""ARGOS deney odası kabuğu → IZ_Oda.fbx
Eski TrapRoom ile aynı ölçüde (iç: x ±4.88, y ±3.87, zemin üstü 0.017). Unity'de TrapRoom'un yerine aynı dönüşümle konur.
Ön ve arka duvar simetrik (iki duvarda da kapı boşluğu var), yön karışıklığı olmaz."""
import sys, math
sys.path.insert(0, "/home/claude/izart")
import bpy
from izlib import *

reset()
X, Y, H, T, F = 4.88, 3.87, 3.2, 0.25, 0.017
DOOR_W, DOOR_H = 2.1, 2.7

zemin, duvar, detay, isik, cam = [], [], [], [], []

# ── zemin: karolar ──
nx, ny = 10, 8
tw, th = 2 * X / nx, 2 * Y / ny
zemin.append(box("alt", (2 * X + 2 * T, 2 * Y + 2 * T, 0.1), (0, 0, F - 0.1 - 0.03), "IZ_MetalKoyu"))
for i in range(nx):
    for j in range(ny):
        cx, cy = -X + tw * (i + 0.5), -Y + th * (j + 0.5)
        edge = i in (0, nx - 1) or j in (0, ny - 1)
        zemin.append(box("k", (tw - 0.035, th - 0.035, 0.03), (cx, cy, F - 0.015), "IZ_MetalOrta" if edge else "IZ_Zemin", bevel=0.008))
        if (i + j) % 3 == 0 and not edge:
            detay.append(box("c", (0.06, 0.06, 0.004), (cx - tw / 2 + 0.08, cy - th / 2 + 0.08, F + 0.001), "IZ_MetalAcik"))
# zemin kenar ışığı
for s in (-1, 1):
    isik.append(box("zx", (2 * X - 0.1, 0.03, 0.01), (0, s * (Y - 0.06), F + 0.004), "IZ_IsikTurkuaz"))
    isik.append(box("zy", (0.03, 2 * Y - 0.1, 0.01), (s * (X - 0.06), 0, F + 0.004), "IZ_IsikTurkuaz"))


def wall_run(axis, fixed, a, b, sign, door=False):
    """axis='X': duvar x boyunca, y=fixed. sign: iç yüzün dışa normali (+1: duvar +y tarafında)."""
    def B(name, u0, u1, z0, z1, depth, inset, m, lst, bevel=0.0):
        uc, ul = (u0 + u1) / 2, (u1 - u0)
        vc = fixed + sign * (depth / 2 - inset)
        if axis == 'X':
            lst.append(box(name, (ul, depth, z1 - z0), (uc, vc, (z0 + z1) / 2), m, bevel=bevel))
        else:
            lst.append(box(name, (depth, ul, z1 - z0), (vc, uc, (z0 + z1) / 2), m, bevel=bevel))

    spans = [(a, b)]
    if door:
        spans = [(a, -DOOR_W / 2), (DOOR_W / 2, b)]
    # gövde
    for u0, u1 in spans:
        B("govde", u0, u1, F, H, T, 0, "IZ_Duvar", duvar)
        B("supurge", u0, u1, F, 0.3, 0.06, 0.04, "IZ_MetalKoyu", detay)
        B("serit", u0, u1, 2.35, 2.42, 0.05, 0.03, "IZ_MetalKoyu", detay)
        B("isik", u0, u1, 2.42, 2.47, 0.04, 0.02, "IZ_IsikTurkuaz", isik)
    if door:
        B("lento", -DOOR_W / 2, DOOR_W / 2, DOOR_H, H, T, 0, "IZ_Duvar", duvar)
        B("lento_isik", -DOOR_W / 2 + 0.1, DOOR_W / 2 - 0.1, DOOR_H + 0.08, DOOR_H + 0.12, 0.04, 0.02, "IZ_IsikTurkuaz", isik)
    # üst korniş
    B("korn", a, b, H - 0.18, H, 0.12, 0.08, "IZ_MetalKoyu", detay)
    # panel derzleri + kolonlar
    n = int(round((b - a) / 1.22))
    for k in range(1, n):
        u = a + (b - a) * k / n
        if door and abs(u) < DOOR_W / 2 + 0.2:
            continue
        if k % 2 == 0:
            B("kolon", u - 0.12, u + 0.12, F, H - 0.18, 0.16, 0.13, "IZ_MetalOrta", detay, bevel=0.02)
            B("kolon_led", u - 0.02, u + 0.02, 0.6, 2.1, 0.02, 0.14, "IZ_IsikTurkuaz", isik)
        else:
            B("derz", u - 0.01, u + 0.01, 0.3, 2.35, 0.012, 0.006, "IZ_MetalOrta", detay)
            B("havalandirma", u + 0.15, u + 0.55, 1.55, 1.75, 0.03, 0.015, "IZ_MetalKoyu", detay)
    # üstte boru hattı
    for z, r in ((2.85, 0.07), (3.0, 0.045)):
        vc = fixed - sign * (0.1 + r)
        ln = b - a
        if axis == 'X':
            detay.append(cyl("boru", r, ln, ((a + b) / 2, vc, z), "IZ_MetalAcik", verts=10, rot=(0, 90, 0)))
        else:
            detay.append(cyl("boru", r, ln, (vc, (a + b) / 2, z), "IZ_MetalAcik", verts=10, rot=(90, 0, 0)))


# ön/arka (x boyunca, kapılı) ve yan duvarlar
wall_run('X', Y, -X - T, X + T, +1, door=True)
wall_run('X', -Y, -X - T, X + T, -1, door=True)
wall_run('Y', X, -Y, Y, +1)
wall_run('Y', -X, -Y, Y, -1)

# köşe boru kümeleri
for sx in (-1, 1):
    for sy in (-1, 1):
        for k, r in enumerate((0.09, 0.06)):
            detay.append(cyl("dikboru", r, H, (sx * (X - 0.15 - k * 0.17), sy * (Y - 0.15), H / 2 + F), "IZ_MetalOrta", verts=10))
            detay.append(cyl("kelepce", r + 0.02, 0.05, (sx * (X - 0.15 - k * 0.17), sy * (Y - 0.15), 1.2), "IZ_MetalKoyu", verts=10))

# gözlem camı (her iki yan duvarda, simetrik)
for sx in (-1, 1):
    xx = sx * (X - 0.02)
    detay.append(box("camcerceve", (0.08, 2.6, 1.0), (xx, 0, 1.75), "IZ_MetalKoyu", bevel=0.02))
    cam.append(box("cam", (0.09, 2.4, 0.8), (xx, 0, 1.75), "IZ_Cam"))
    for k in (-0.8, 0, 0.8):
        detay.append(box("camkayit", (0.1, 0.05, 0.8), (xx, k, 1.75), "IZ_MetalKoyu"))
    # duvar lambaları
    for yy in (-2.4, 2.4):
        detay.append(box("lamba", (0.12, 0.5, 0.14), (sx * (X - 0.06), yy, 2.75), "IZ_MetalKoyu", bevel=0.02))
        isik.append(box("lamba_i", (0.06, 0.42, 0.04), (sx * (X - 0.12), yy, 2.69), "IZ_IsikBeyaz"))
    # uyarı tabelası
    for yy in (-1.9, 1.9):
        detay += [box("tabela", (0.03, 0.5, 0.32), (sx * (X - 0.02), yy, 1.9), "IZ_Uyari", bevel=0.01),
                  box("tabela2", (0.035, 0.3, 0.06), (sx * (X - 0.02), yy, 1.9), "IZ_MetalKoyu")]

root = empty("IZ_Oda")
for nm, lst in (("Zemin", zemin), ("Duvarlar", duvar), ("Detay", detay), ("Isik", isik), ("Cam", cam)):
    join(nm, lst).parent = root
export_fbx("/home/claude/izart/out/IZ_Oda.fbx")
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/izart/out/IZ_Oda.blend")
#preview("/home/claude/izart/prev/room_a.png", target=(0, 0, 0.8), dist=13, elev=48, azim=-25, lens=28, res=(1400, 900))
#preview("/home/claude/izart/prev/room_b.png", target=(0, 2, 1.4), dist=3.8, elev=6, azim=-12, lens=24, res=(1400, 900))
print("OK oda")
