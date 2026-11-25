"""Sinh bộ 21 thẻ marker và PDF in đúng tỉ lệ (mục 6, A-201, A-404, A-502, C-1202).

Cách chạy (từ thư mục gốc repo):
    python tools/make_cards.py

Kết quả:
    cards/markers/<MÃ>.png   ảnh vùng marker 6 x 6 cm, tải lên Vuforia Target Manager (chiều rộng 0.06 m)
    cards/print/<MÃ>.png     thẻ in 7 x 7 cm có viền trắng 0,5 cm
    cards/AR_Molecule_Cards_21.pdf  PDF A4, in 100 %, tắt Fit to page
    Assets/_Project/Resources/Cards/<MÃ>.png  bản sao cho thẻ mô phỏng và instant image target

Họa tiết sinh ngẫu nhiên có hạt giống theo mã thẻ: nhiều góc cạnh, tương phản cao, không đối xứng,
và hai thẻ cùng nguyên tố có họa tiết hoàn toàn khác nhau.
"""
from __future__ import annotations

import hashlib
import math
import random
import shutil
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "cards"
UNITY_CARDS = ROOT / "Assets" / "_Project" / "Resources" / "Cards"
FONT_BOLD = ROOT / "Assets" / "_Project" / "Resources" / "Fonts" / "NotoSans-Bold.ttf"
FONT_REG = ROOT / "Assets" / "_Project" / "Resources" / "Fonts" / "NotoSans-Regular.ttf"

MARKER_PX = 1200          # 6 cm -> 508 dpi
CARD_CM = 7.0
MARKER_CM = 6.0
BORDER_CM = 0.5

# (mã thẻ, ký hiệu hiển thị, màu CPK, electron hóa trị, tên)
ATOMS = {
    "H": ("H", "#FFFFFF", 1, "Hydrogen"),
    "O": ("O", "#FF0D0D", 6, "Oxygen"),
    "C": ("C", "#909090", 4, "Carbon"),
    "N": ("N", "#3050F8", 5, "Nitrogen"),
    "Cl": ("Cl", "#1FF01F", 7, "Chlorine"),
    "HP": ("H⁺", "#FFFFFF", 0, "Ion H⁺"),
    "Na": ("Na", "#AB5CF2", 1, "Sodium"),
    "Mg": ("Mg", "#8AFF00", 2, "Magnesium"),
}
MOLECULES = {
    "M-H2O": ("H₂O", "#FF0D0D", "Nước"),
    "M-NH3": ("NH₃", "#3050F8", "Ammonia"),
    "M-HF": ("HF", "#90E050", "Hydrogen fluoride"),
    "M-CH4": ("CH₄", "#909090", "Methane"),
}
CARDS = [
    "H-A", "H-B", "H-C", "H-D", "O-A", "O-B", "C-A", "C-B", "N-A", "N-B", "Cl-A", "Cl-B",
    "HP-A", "Na-A", "Na-B", "Mg-A",
    "M-H2O-A", "M-H2O-B", "M-NH3-A", "M-HF-A", "M-CH4-A",
]


def seed_for(card_id: str) -> int:
    return int(hashlib.sha256(card_id.encode("utf-8")).hexdigest()[:12], 16)


def hex_rgb(h: str) -> tuple[int, int, int]:
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def luminance(rgb) -> float:
    r, g, b = (c / 255 for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def font(size: int, bold: bool = True):
    path = FONT_BOLD if bold else FONT_REG
    if path.exists():
        return ImageFont.truetype(str(path), size)
    print("Cảnh báo: thiếu font Noto, dùng font mặc định", file=sys.stderr)
    return ImageFont.load_default()


def draw_pattern(img: Image.Image, rnd: random.Random) -> None:
    """Nền nhiều mảnh tam giác và đa giác góc cạnh, tương phản cao, không lặp."""
    d = ImageDraw.Draw(img)
    s = img.size[0]
    # Lớp 1: mảnh tam giác lớn kiểu kính vỡ.
    pts = [(rnd.uniform(-0.1, 1.1) * s, rnd.uniform(-0.1, 1.1) * s) for _ in range(46)]
    for _ in range(140):
        a, b, c = rnd.sample(pts, 3)
        shade = rnd.choice([0, 0, 20, 45, 200, 235, 255, 255, 120])
        d.polygon([a, b, c], fill=(shade, shade, shade))
    # Lớp 2: đa giác nhỏ nhiều cạnh đặt ngẫu nhiên.
    for _ in range(230):
        cx, cy = rnd.uniform(0, s), rnd.uniform(0, s)
        r = rnd.uniform(0.012, 0.06) * s
        n = rnd.randint(3, 6)
        rot = rnd.uniform(0, math.tau)
        poly = [(cx + r * rnd.uniform(0.5, 1.2) * math.cos(rot + k * math.tau / n),
                 cy + r * rnd.uniform(0.5, 1.2) * math.sin(rot + k * math.tau / n)) for k in range(n)]
        v = rnd.choice([0, 255])
        d.polygon(poly, fill=(v, v, v))
    # Lớp 3: nét gãy khúc dày.
    for _ in range(26):
        x, y = rnd.uniform(0, s), rnd.uniform(0, s)
        line = [(x, y)]
        for _ in range(rnd.randint(2, 5)):
            x += rnd.uniform(-0.18, 0.18) * s
            y += rnd.uniform(-0.18, 0.18) * s
            line.append((x, y))
        v = rnd.choice([0, 255])
        d.line(line, fill=(v, v, v), width=int(rnd.uniform(0.006, 0.018) * s), joint="curve")


def draw_marker(card_id: str) -> Image.Image:
    rnd = random.Random(seed_for(card_id))
    s = MARKER_PX
    img = Image.new("RGB", (s, s), (255, 255, 255))
    draw_pattern(img, rnd)
    d = ImageDraw.Draw(img)

    if card_id.startswith("M-"):
        key = card_id[: card_id.rfind("-")]
        symbol, color, sub = MOLECULES[key]
        valence = None
    else:
        key = card_id[: card_id.rfind("-")]
        symbol, color, valence, sub = ATOMS[key]
    rgb = hex_rgb(color)
    text_rgb = (0, 0, 0) if luminance(rgb) > 0.55 else (255, 255, 255)

    # Ô ký hiệu lệch tâm một chút để phá đối xứng; kích thước đủ lớn để học sinh đọc được.
    tile = int(s * 0.40)
    ox = int(s * 0.5 - tile / 2 + rnd.uniform(-0.03, 0.03) * s)
    oy = int(s * 0.47 - tile / 2 + rnd.uniform(-0.03, 0.03) * s)
    d.rounded_rectangle([ox - 14, oy - 14, ox + tile + 14, oy + tile + 14], radius=40, fill=(0, 0, 0))
    d.rounded_rectangle([ox, oy, ox + tile, oy + tile], radius=32, fill=rgb)
    # Góc cắt chéo ở một góc ngẫu nhiên trong ô (thêm góc cạnh, phá đối xứng).
    corner = rnd.randint(0, 3)
    cut = int(tile * 0.22)
    cx = ox if corner in (0, 3) else ox + tile
    cy = oy if corner in (0, 1) else oy + tile
    sx = 1 if corner in (0, 3) else -1
    sy = 1 if corner in (0, 1) else -1
    d.polygon([(cx, cy), (cx + sx * cut, cy), (cx, cy + sy * cut)], fill=(0, 0, 0))

    f_sym = font(int(tile * (0.62 if len(symbol) <= 2 else 0.42)))
    bbox = d.textbbox((0, 0), symbol, font=f_sym)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    d.text((ox + (tile - tw) / 2 - bbox[0], oy + (tile - th) / 2 - bbox[1] - tile * 0.04), symbol, font=f_sym, fill=text_rgb)
    f_name = font(int(tile * 0.09), bold=False)
    bbox = d.textbbox((0, 0), sub, font=f_name)
    d.text((ox + (tile - (bbox[2] - bbox[0])) / 2, oy + tile * 0.80), sub, font=f_name, fill=text_rgb)

    # Số electron hóa trị ở góc trên trái (thẻ nguyên tử).
    if valence is not None:
        r = int(s * 0.075)
        bx, by = int(s * 0.10), int(s * 0.10)
        d.ellipse([bx - r - 8, by - r - 8, bx + r + 8, by + r + 8], fill=(0, 0, 0))
        d.ellipse([bx - r, by - r, bx + r, by + r], fill=(255, 214, 0))
        f_v = font(int(r * 1.25))
        txt = str(valence)
        bbox = d.textbbox((0, 0), txt, font=f_v)
        d.text((bx - (bbox[2] - bbox[0]) / 2 - bbox[0], by - (bbox[3] - bbox[1]) / 2 - bbox[1]), txt, font=f_v, fill=(0, 0, 0))

    # Mã thẻ ở cạnh dưới.
    f_code = font(int(s * 0.055))
    bbox = d.textbbox((0, 0), card_id, font=f_code)
    tw = bbox[2] - bbox[0]
    pad = 18
    x0 = int(s * 0.5 - tw / 2 + rnd.uniform(-0.12, 0.12) * s)
    y0 = int(s * 0.90)
    d.rectangle([x0 - pad, y0 - pad + bbox[1], x0 + tw + pad, y0 + (bbox[3]) + pad], fill=(0, 0, 0))
    d.text((x0, y0), card_id, font=f_code, fill=(255, 255, 255))
    return img


def print_card(marker: Image.Image) -> Image.Image:
    """Thêm viền trắng 0,5 cm để thành thẻ 7 x 7 cm, có viền cắt mảnh."""
    px_per_cm = MARKER_PX / MARKER_CM
    size = int(round(CARD_CM * px_per_cm))
    card = Image.new("RGB", (size, size), (255, 255, 255))
    off = int(round(BORDER_CM * px_per_cm))
    card.paste(marker, (off, off))
    d = ImageDraw.Draw(card)
    d.rectangle([0, 0, size - 1, size - 1], outline=(170, 170, 170), width=3)
    return card


def make_pdf(paths: list[Path], pdf_path: Path) -> None:
    from reportlab.lib.pagesizes import A4
    from reportlab.lib.units import cm
    from reportlab.pdfbase import pdfmetrics
    from reportlab.pdfbase.ttfonts import TTFont
    from reportlab.pdfgen import canvas

    pdfmetrics.registerFont(TTFont("Noto", str(FONT_REG)))
    c = canvas.Canvas(str(pdf_path), pagesize=A4)
    c.setTitle("AR Molecule Builder - 21 thẻ")
    w, h = A4
    cols, rows = 2, 3
    gap = 1.2 * cm
    card = CARD_CM * cm
    x0 = (w - cols * card - (cols - 1) * gap) / 2
    y_top = h - 2.6 * cm
    per_page = cols * rows
    pages = (len(paths) + per_page - 1) // per_page
    for p in range(pages):
        c.setFont("Noto", 9)
        c.drawString(1.5 * cm, h - 1.2 * cm,
                     f"AR Molecule Builder · Trang {p + 1}/{pages} · In 100%, TẮT “Fit to page”. Giấy ≥ 250 gsm, mờ.")
        c.drawString(1.5 * cm, h - 1.7 * cm, "Kiểm tra: đoạn thước bên dưới phải dài đúng 5,0 cm; mỗi thẻ 7 x 7 cm, vùng marker 6 x 6 cm.")
        c.setLineWidth(1.2)
        c.line(1.5 * cm, 1.2 * cm, 6.5 * cm, 1.2 * cm)
        for k in range(6):
            c.line((1.5 + k) * cm, 1.0 * cm, (1.5 + k) * cm, 1.4 * cm)
        c.drawString(6.8 * cm, 1.1 * cm, "5 cm")
        for i, path in enumerate(paths[p * per_page:(p + 1) * per_page]):
            r, col = divmod(i, cols)
            x = x0 + col * (card + gap)
            y = y_top - (r + 1) * card - r * gap
            c.drawImage(str(path), x, y, width=card, height=card)
            # Dấu cắt ở 4 góc.
            c.setLineWidth(0.3)
            for (cx, cy) in [(x, y), (x + card, y), (x, y + card), (x + card, y + card)]:
                c.line(cx - 0.3 * cm, cy, cx - 0.1 * cm, cy)
                c.line(cx + 0.1 * cm, cy, cx + 0.3 * cm, cy)
                c.line(cx, cy - 0.3 * cm, cx, cy - 0.1 * cm)
                c.line(cx, cy + 0.1 * cm, cx, cy + 0.3 * cm)
        c.showPage()
    c.save()


def main() -> None:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    markers = OUT / "markers"
    prints = OUT / "print"
    markers.mkdir(parents=True, exist_ok=True)
    prints.mkdir(parents=True, exist_ok=True)
    UNITY_CARDS.mkdir(parents=True, exist_ok=True)
    print_paths = []
    for cid in CARDS:
        m = draw_marker(cid)
        mp = markers / f"{cid}.png"
        m.save(mp, dpi=(MARKER_PX / (MARKER_CM / 2.54),) * 2)
        # Bản cho Unity: 1024 px, đủ cho Vuforia và nhẹ hơn.
        m.resize((1024, 1024), Image.LANCZOS).save(UNITY_CARDS / f"{cid}.png")
        pc = print_card(m)
        pp = prints / f"{cid}.png"
        pc.save(pp, dpi=(MARKER_PX / (MARKER_CM / 2.54),) * 2)
        print_paths.append(pp)
        print("Đã tạo", cid)
    pdf = OUT / "AR_Molecule_Cards_21.pdf"
    make_pdf(print_paths, pdf)
    print("PDF:", pdf)

    # Kiểm tra nhanh: hai thẻ cùng nguyên tố không được giống nhau.
    import itertools
    for a, b in itertools.combinations(CARDS, 2):
        if a.rsplit("-", 1)[0] != b.rsplit("-", 1)[0]:
            continue
        ia = Image.open(markers / f"{a}.png").convert("L").resize((64, 64))
        ib = Image.open(markers / f"{b}.png").convert("L").resize((64, 64))
        diff = sum(abs(x - y) for x, y in zip(ia.getdata(), ib.getdata())) / (64 * 64 * 255)
        status = "OK" if diff > 0.2 else "QUÁ GIỐNG"
        print(f"  {a} vs {b}: khác {diff:.0%} {status}")


if __name__ == "__main__":
    main()
