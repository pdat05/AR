"""Sinh ảnh 3 dạng công thức cho bảng thông tin chất từ molecules.json và ionic.json.

Cách chạy: python tools/make_lewis.py
Kết quả trong Assets/_Project/Resources/Lewis (nền trong suốt, nét sáng cho giao diện tối):
  electron_<id>.png  công thức electron: mỗi cặp electron dùng chung là một cặp chấm
  lewis_<id>.png     công thức Lewis: cặp dùng chung thay bằng gạch nối
  struct_<id>.png    công thức cấu tạo: chỉ có gạch nối
Liên kết cho–nhận vẽ bằng mũi tên từ nguyên tử cho sang nguyên tử nhận, ở công thức electron là cặp chấm màu cam.
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "Assets" / "_Project" / "Resources" / "Data"
OUT = ROOT / "Assets" / "_Project" / "Resources" / "Lewis"
FONT = ROOT / "Assets" / "_Project" / "Resources" / "Fonts" / "NotoSans-Bold.ttf"

SIZE = 512
BOND_PX = 150
FG = (240, 245, 255, 255)
DOT = (255, 214, 0, 255)
ARROW = (255, 190, 30, 255)
SYMBOL = {"H": "H", "H+": "H", "C": "C", "N": "N", "O": "O", "F": "F", "Cl": "Cl", "Na": "Na", "Mg": "Mg"}
TERMINAL = {"H", "H+", "F", "Cl", "Na"}


def font(size):
    return ImageFont.truetype(str(FONT), size)


def layout_2d(m):
    atoms = m["atoms"]
    bonds = m["bonds"]
    n = len(atoms)
    deg = [0] * n
    for b in bonds:
        deg[b["a"]] += 1
        deg[b["b"]] += 1
    centers = [i for i in range(n) if atoms[i]["el"] not in TERMINAL]
    planar = all(abs(a["pos"][2]) < 1e-3 for a in atoms)
    if planar or len(centers) != 1:
        pts = [(a["pos"][0], -a["pos"][1]) for a in atoms]
        # chuẩn hóa độ dài liên kết về BOND_PX
        b0 = bonds[0]
        d = math.dist(pts[b0["a"]], pts[b0["b"]]) or 1
        s = BOND_PX / d
        return [(x * s, y * s) for x, y in pts]
    # Một nguyên tử trung tâm, phân tử không phẳng (NH₃, CH₄, NH₄⁺, H₃O⁺): bố cục chữ thập.
    c = centers[0]
    k = deg[c]
    angles = {2: [180, 0], 3: [180, 0, 90], 4: [180, 0, 270, 90]}[k]
    pts = [(0.0, 0.0)] * n
    j = 0
    for b in bonds:
        o = b["b"] if b["a"] == c else b["a"]
        a = math.radians(angles[j])
        pts[o] = (BOND_PX * math.cos(a), BOND_PX * math.sin(a))
        j += 1
    return pts


def draw_bond(d, p, q, order, dative_lines, ra, rb, donor_is_p):
    dx, dy = q[0] - p[0], q[1] - p[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    nx, ny = -uy, ux
    offsets = {1: [0], 2: [-9, 9], 3: [-14, 0, 14]}[order]
    for i, off in enumerate(offsets):
        a = (p[0] + ux * ra + nx * off, p[1] + uy * ra + ny * off)
        b = (q[0] - ux * rb + nx * off, q[1] - uy * rb + ny * off)
        is_arrow = i < dative_lines
        d.line([a, b], fill=ARROW if is_arrow else FG, width=6)
        if is_arrow:
            tip = b if donor_is_p else a
            sx, sy = (ux, uy) if donor_is_p else (-ux, -uy)
            left = (tip[0] - sx * 18 + -sy * 10, tip[1] - sy * 18 + sx * 10)
            right = (tip[0] - sx * 18 - -sy * 10, tip[1] - sy * 18 - sx * 10)
            d.polygon([tip, left, right], fill=ARROW)


def draw_shared_pairs(d, p, q, order, dative_lines, ra, rb):
    """Cặp electron dùng chung: hai chấm vuông góc với liên kết, các cặp xếp dọc theo liên kết."""
    L = math.dist(p, q)
    ux, uy = (q[0] - p[0]) / L, (q[1] - p[1]) / L
    mid = (ra + (L - ra - rb) / 2)
    for i in range(order):
        s = mid + (i - (order - 1) / 2) * 22
        x, y = p[0] + ux * s, p[1] + uy * s
        for k in (-11, 11):
            cx, cy = x - uy * k, y + ux * k
            d.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], fill=ARROW if i < dative_lines else DOT)


def free_dirs(center, others, count):
    """Hướng đặt cặp electron riêng: trải đều quanh hướng ngược tổng các liên kết, tránh trùng liên kết."""
    if count == 0:
        return []
    used = []
    for o in others:
        vx, vy = o[0] - center[0], o[1] - center[1]
        L = math.hypot(vx, vy) or 1
        used.append((vx / L, vy / L))
    ax, ay = -sum(u[0] for u in used), -sum(u[1] for u in used)
    L = math.hypot(ax, ay)
    away = (ax / L, ay / L) if L > 1e-3 else (0.0, -1.0)
    spreads = {1: [[0]], 2: [[-50, 50], [-90, 90]], 3: [[0, -90, 90], [0, -120, 120]], 4: [[0, 90, 180, 270]]}[count]

    def rot(v, deg):
        a = math.radians(deg)
        return (v[0] * math.cos(a) - v[1] * math.sin(a), v[0] * math.sin(a) + v[1] * math.cos(a))

    for spread in spreads:
        dirs = [rot(away, s) for s in spread]
        if all(max((d[0] * u[0] + d[1] * u[1] for u in used), default=-1) < 0.85 for d in dirs):
            return dirs
    return [rot(away, s) for s in spreads[0]]


def draw_pair(d, center, direction, r):
    cx, cy = center[0] + direction[0] * r, center[1] + direction[1] * r
    nx, ny = -direction[1], direction[0]
    for s in (-1, 1):
        x, y = cx + nx * 11 * s, cy + ny * 11 * s
        d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=DOT)


def render_molecule(m, form="lewis"):
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pts = layout_2d(m)
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    ox = SIZE / 2 - (min(xs) + max(xs)) / 2
    oy = SIZE / 2 - (min(ys) + max(ys)) / 2
    pts = [(x + ox, y + oy) for x, y in pts]
    atoms = m["atoms"]
    f = font(64)
    radius = [34 if len(SYMBOL[a["el"]]) == 1 else 44 for a in atoms]
    for b in m["bonds"]:
        dative = 1 if b.get("dative") else 0
        if form == "electron":
            draw_shared_pairs(d, pts[b["a"]], pts[b["b"]], b["order"], dative, radius[b["a"]], radius[b["b"]])
            continue
        draw_bond(d, pts[b["a"]], pts[b["b"]], b["order"], dative, radius[b["a"]], radius[b["b"]], b.get("donor", -1) == b["a"])
    for i, a in enumerate(atoms):
        sym = SYMBOL[a["el"]]
        bb = d.textbbox((0, 0), sym, font=f)
        d.text((pts[i][0] - (bb[2] - bb[0]) / 2 - bb[0], pts[i][1] - (bb[3] - bb[1]) / 2 - bb[1]), sym, font=f, fill=FG)
        if form == "struct":
            continue
        others = []
        for b in m["bonds"]:
            if b["a"] == i:
                others.append(pts[b["b"]])
            elif b["b"] == i:
                others.append(pts[b["a"]])
        for dirn in free_dirs(pts[i], others, a["lonePairs"]):
            draw_pair(d, pts[i], dirn, radius[i] + 12)
    if m.get("charge", 0):
        x0, x1 = min(p[0] for p in pts) - 70, max(p[0] for p in pts) + 70
        y0, y1 = min(p[1] for p in pts) - 70, max(p[1] for p in pts) + 70
        d.line([(x0 + 20, y0), (x0, y0), (x0, y1), (x0 + 20, y1)], fill=FG, width=5)
        d.line([(x1 - 20, y0), (x1, y0), (x1, y1), (x1 - 20, y1)], fill=FG, width=5)
        d.text((x1 + 8, y0 - 30), "+", font=font(52), fill=FG)
    return img


def render_ionic(c, ions):
    order = sorted(range(len(c["ions"])), key=lambda i: c["ions"][i]["x"])
    n = len(order)
    # Vẽ ở kích thước lớn rồi thu về SIZE để 3 tiểu phân không bị chật.
    W = int(SIZE * (1.0 if n <= 2 else 1.55))
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    f = font(60)
    fc = font(40)
    step = W / n
    for k, i in enumerate(order):
        ion = ions[c["ions"][i]["ion"]]
        x = step * (k + 0.5)
        y = W / 2
        sym = SYMBOL[ion["el"]]
        bb = d.textbbox((0, 0), sym, font=f)
        tw, th = bb[2] - bb[0], bb[3] - bb[1]
        d.text((x - tw / 2 - bb[0], y - th / 2 - bb[1]), sym, font=f, fill=FG)
        charge = ion["charge"]
        label = ("" if abs(charge) == 1 else str(abs(charge))) + ("+" if charge > 0 else "−")
        if charge < 0:
            for dirn in [(0, -1), (0, 1), (-1, 0), (1, 0)]:
                draw_pair(d, (x, y), dirn, 46 if len(sym) == 1 else 56)
            w = 82 if len(sym) == 1 else 96
            d.line([(x - w + 16, y - 80), (x - w, y - 80), (x - w, y + 80), (x - w + 16, y + 80)], fill=FG, width=4)
            d.line([(x + w - 16, y - 80), (x + w, y - 80), (x + w, y + 80), (x + w - 16, y + 80)], fill=FG, width=4)
            d.text((x + w + 4, y - 110), label, font=fc, fill=FG)
        else:
            d.text((x + tw / 2 + 4, y - th / 2 - 40), label, font=fc, fill=FG)
    return img.resize((SIZE, SIZE), Image.LANCZOS) if W != SIZE else img


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    OUT.mkdir(parents=True, exist_ok=True)
    mols = json.loads((DATA / "molecules.json").read_text(encoding="utf-8"))["molecules"]
    for m in mols:
        render_molecule(m).save(OUT / f"{m['lewisSprite']}.png")
        for form in ("electron", "struct"):
            render_molecule(m, form).save(OUT / f"{form}_{m['id'].lower()}.png")
        print("Công thức", m["id"])
    ionic = json.loads((DATA / "ionic.json").read_text(encoding="utf-8"))
    ions = {i["id"]: i for i in ionic["ions"]}
    for c in ionic["compounds"]:
        render_ionic(c, ions).save(OUT / f"lewis_{c['id'].lower()}.png")
        print("Lewis", c["id"])


if __name__ == "__main__":
    main()
