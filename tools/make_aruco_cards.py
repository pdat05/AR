"""Tạo bộ 21 thẻ ArUco (DICT_4X4_50) cho app, file PDF in A4 và bảng mã cho bộ nhận diện iOS.

Chạy: python3 tools/make_aruco_cards.py
- cards/aruco/cards/<mã thẻ>.png   ảnh từng thẻ 6,6 × 6,6 cm, 300 dpi (marker 5 cm, viền trắng 8 mm như thẻ trong video mẫu;
                                   app phủ mặt thẻ ảo 7 cm lên trên nên trên thẻ in chỉ cần marker và một dòng chữ nhỏ)
- cards/aruco/ArUco_Cards_21.pdf   6 thẻ mỗi trang A4, có đường cắt
- Assets/Plugins/iOS/ArucoDict.h   mã bit 4×4 của 50 marker (hướng gốc), dùng cho ArucoTracker.mm
Thứ tự ID trùng CardCatalog.All: H-A = 0 … M-CH4-A = 20.
"""
import os
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONTS = os.path.join(ROOT, "Assets/_Project/Resources/Fonts")
DPI = 300
MM = DPI / 25.4
CARD_MM, MARKER_MM = 66, 50          # trùng CardCatalog.CardSizeMeters / ArucoCardTracker.MarkerMeters

CARDS = [
    ("H-A", "H", "Hydrogen"), ("H-B", "H", "Hydrogen"), ("H-C", "H", "Hydrogen"), ("H-D", "H", "Hydrogen"),
    ("O-A", "O", "Oxygen"), ("O-B", "O", "Oxygen"), ("C-A", "C", "Carbon"), ("C-B", "C", "Carbon"),
    ("N-A", "N", "Nitrogen"), ("N-B", "N", "Nitrogen"), ("Cl-A", "Cl", "Chlorine"), ("Cl-B", "Cl", "Chlorine"),
    ("HP-A", "H⁺", "Ion hydrogen"), ("Na-A", "Na", "Sodium"), ("Na-B", "Na", "Sodium"), ("Mg-A", "Mg", "Magnesium"),
    ("M-H2O-A", "H₂O", "Nước"), ("M-H2O-B", "H₂O", "Nước"), ("M-NH3-A", "NH₃", "Ammonia"),
    ("M-HF-A", "HF", "Hydrogen fluoride"), ("M-CH4-A", "CH₄", "Methane"),
]
DICT = cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50)


def font(name, px):
    return ImageFont.truetype(os.path.join(FONTS, name), int(px))


def card_image(idx, code, symbol, name):
    size = round(CARD_MM * MM)
    im = Image.new("RGB", (size, size), "white")
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, size - 1, size - 1], outline=(190, 190, 190), width=2)   # đường cắt
    m = round(MARKER_MM * MM)
    marker = cv2.aruco.generateImageMarker(DICT, idx, m)                         # có viền đen 1 ô
    off = (size - m) // 2
    im.paste(Image.fromarray(marker).convert("RGB"), (off, off))
    margin = off
    molecule = code.startswith("M-")
    # Chỉ một dòng chữ nhỏ ở lề dưới để người học phân loại thẻ và biết mép nào là mép dưới (quay về phía mình).
    label = f"{symbol} · {name}    {code} · ID {idx}" + ("  · phân tử" if molecule else "")
    f = font("Nunito-Bold.ttf", margin * 0.36)
    w = d.textlength(label, font=f)
    d.text(((size - w) / 2, off + m + margin * 0.28), label, font=f, fill=(140, 146, 158))
    return im


def main():
    out = os.path.join(ROOT, "cards/aruco")
    imgs = []
    for i, (code, sym, name) in enumerate(CARDS):
        im = card_image(i, code, sym, name)
        im.save(os.path.join(out, "cards", code + ".png"), dpi=(DPI, DPI))
        imgs.append(im)

    # A4 dọc: 2 cột × 3 hàng thẻ 6,6 cm.
    pw, ph = round(210 * MM), round(297 * MM)
    cs = imgs[0].size[0]
    gap = round(8 * MM)
    x0 = (pw - (2 * cs + gap)) // 2
    y0 = (ph - (3 * cs + 2 * gap)) // 2 + round(6 * MM)
    pages = []
    for p in range(0, len(imgs), 6):
        page = Image.new("RGB", (pw, ph), "white")
        d = ImageDraw.Draw(page)
        hdr = font("Nunito-Bold.ttf", 4.2 * MM)
        d.text((x0, round(12 * MM)), f"Thẻ ArUco AR Molecule (DICT_4X4_50) · trang {p // 6 + 1}/4 · in 100%, không co giãn",
               font=hdr, fill=(90, 90, 90))
        for k, im in enumerate(imgs[p:p + 6]):
            r, c = divmod(k, 2)
            page.paste(im, (x0 + c * (cs + gap), y0 + r * (cs + gap)))
        # Thước kiểm tra tỉ lệ in: 5 cm.
        d.line([(x0, ph - round(15 * MM)), (x0 + round(50 * MM), ph - round(15 * MM))], fill="black", width=4)
        d.text((x0 + round(52 * MM), ph - round(17.5 * MM)), "5 cm: đo để chắc chắn in đúng tỉ lệ (marker đen cũng phải đúng 5 cm)",
               font=font("Nunito-Regular.ttf", 3.2 * MM), fill=(90, 90, 90))
        pages.append(page)
    pdf = os.path.join(out, "ArUco_Cards_21.pdf")
    pages[0].save(pdf, save_all=True, append_images=pages[1:], resolution=DPI)

    # Bảng mã cho iOS: 4×4 bit, hàng trước, bit 15 = ô trên-trái, 1 = ô trắng.
    codes = []
    for i in range(DICT.bytesList.shape[0]):
        img = cv2.aruco.generateImageMarker(DICT, i, 6)
        bits = (img[1:5, 1:5] > 127).astype(int).flatten()
        codes.append(int("".join(map(str, bits)), 2))
    hdr_path = os.path.join(ROOT, "Assets/Plugins/iOS/ArucoDict.h")
    with open(hdr_path, "w") as f:
        f.write("// Sinh bởi tools/make_aruco_cards.py: OpenCV DICT_4X4_50, 4x4 bit hàng trước, bit 15 = ô trên-trái, 1 = trắng.\n")
        f.write("#pragma once\n#include <stdint.h>\n")
        f.write(f"static const int kArucoDictSize = {len(codes)};\n")
        f.write("static const uint16_t kArucoDict4x4[] = {\n")
        for k in range(0, len(codes), 10):
            f.write("    " + ", ".join(f"0x{c:04X}" for c in codes[k:k + 10]) + ",\n")
        f.write("};\n")
    print("Đã tạo", len(imgs), "thẻ,", pdf, ",", hdr_path)


if __name__ == "__main__":
    main()
