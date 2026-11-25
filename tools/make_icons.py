"""Vẽ bộ icon giao diện (trắng trên nền trong suốt) cho Unity, giống icon SVG của bản web.

Chạy: python tools/make_icons.py  →  Assets/_Project/Resources/Icons/*.png
Unity tô màu icon bằng Image.color nên icon chỉ cần màu trắng.
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Resources" / "Icons"
S = 256          # vẽ to rồi thu nhỏ cho mịn
FINAL = 128
W = (255, 255, 255, 255)


def canvas():
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def u(v):  # toạ độ trong khung 32 × 32 như SVG của web
    return v * S / 32


def save(im, name):
    im.resize((FINAL, FINAL), Image.LANCZOS).save(OUT / f"{name}.png")


def ellipse_rot(d, cx, cy, rx, ry, deg, width):
    pts = []
    a = math.radians(deg)
    for k in range(121):
        t = k / 120 * 2 * math.pi
        x, y = rx * math.cos(t), ry * math.sin(t)
        pts.append((u(cx + x * math.cos(a) - y * math.sin(a)), u(cy + x * math.sin(a) + y * math.cos(a))))
    d.line(pts, fill=W, width=int(u(width)), joint="curve")


def atom():
    im, d = canvas()
    for deg in (0, 60, 120):
        ellipse_rot(d, 16, 16, 13, 5.2, deg, 2.4)
    d.ellipse([u(12.8), u(12.8), u(19.2), u(19.2)], fill=W)
    save(im, "atom")


def molecule():
    im, d = canvas()
    d.line([(u(16), u(15)), (u(7), u(23))], fill=W, width=int(u(3)))
    d.line([(u(16), u(15)), (u(25), u(23))], fill=W, width=int(u(3)))
    d.ellipse([u(9), u(6), u(23), u(20)], fill=W)
    for cx in (6.5, 25.5):
        d.ellipse([u(cx - 4.5), u(19), u(cx + 4.5), u(28)], fill=W)
    save(im, "molecule")


def target():
    im, d = canvas()
    for r in (12, 7):
        d.ellipse([u(16 - r), u(16 - r), u(16 + r), u(16 + r)], outline=W, width=int(u(2.6)))
    d.ellipse([u(13.4), u(13.4), u(18.6), u(18.6)], fill=W)
    save(im, "target")


def path():
    im, d = canvas()
    pts = [(8, 26), (12, 21), (20, 19), (24, 16), (21, 12), (13, 10), (10, 7)]
    for (x1, y1), (x2, y2) in zip(pts, pts[1:]):
        steps = 4
        for k in range(steps):
            if k % 2: continue
            a, b = k / steps, (k + 1) / steps
            d.line([(u(x1 + (x2 - x1) * a), u(y1 + (y2 - y1) * a)), (u(x1 + (x2 - x1) * b), u(y1 + (y2 - y1) * b))], fill=W, width=int(u(2.6)))
    d.ellipse([u(4.5), u(22.5), u(11.5), u(29.5)], fill=W)
    d.ellipse([u(5.5), u(2.5), u(14.5), u(11.5)], fill=W)
    d.polygon([(u(6), u(9)), (u(14), u(9)), (u(10), u(14.5))], fill=W)
    save(im, "path")


def home():
    im, d = canvas()
    d.polygon([(u(5), u(14.5)), (u(16), u(5)), (u(27), u(14.5)), (u(27), u(28)), (u(19.5), u(28)), (u(19.5), u(20)),
               (u(12.5), u(20)), (u(12.5), u(28)), (u(5), u(28))], fill=W)
    save(im, "home")


def chart():
    im, d = canvas()
    for x, y in ((5, 16), (13.3, 9), (21.6, 4)):
        d.rounded_rectangle([u(x), u(y), u(x + 5.5), u(27)], radius=u(2), fill=W)
    save(im, "chart")


def book():
    im, d = canvas()
    d.polygon([(u(5), u(6.5)), (u(15.2), u(8)), (u(15.2), u(27)), (u(5), u(25.5))], fill=W)
    d.polygon([(u(27), u(6.5)), (u(16.8), u(8)), (u(16.8), u(27)), (u(27), u(25.5))], fill=W)
    save(im, "book")


def star():
    im, d = canvas()
    pts = []
    for k in range(10):
        r = 13 if k % 2 == 0 else 5.6
        a = -math.pi / 2 + k * math.pi / 5
        pts.append((u(16 + r * math.cos(a)), u(16.8 + r * math.sin(a))))
    d.polygon(pts, fill=W)
    save(im, "star")


def check():
    im, d = canvas()
    d.line([(u(7), u(16.5)), (u(13), u(22)), (u(25), u(10))], fill=W, width=int(u(4)), joint="curve")
    for x, y in ((7, 16.5), (13, 22), (25, 10)):
        d.ellipse([u(x - 2), u(y - 2), u(x + 2), u(y + 2)], fill=W)
    save(im, "check")


def close():
    im, d = canvas()
    d.line([(u(9), u(9)), (u(23), u(23))], fill=W, width=int(u(3.4)))
    d.line([(u(23), u(9)), (u(9), u(23))], fill=W, width=int(u(3.4)))
    save(im, "close")


def graph():
    im, d = canvas()
    d.line([(u(8), u(22)), (u(16), u(9)), (u(25), u(20))], fill=W, width=int(u(2.6)))
    for x, y in ((8, 22), (16, 9), (25, 20)):
        d.ellipse([u(x - 4), u(y - 4), u(x + 4), u(y + 4)], fill=W)
    save(im, "graph")


def rotate():
    im, d = canvas()
    d.arc([u(7), u(7), u(25), u(25)], start=-40, end=280, fill=W, width=int(u(3)))
    d.polygon([(u(23.5), u(3)), (u(24.5), u(11.5)), (u(16.5), u(10))], fill=W)
    save(im, "rotate")


def recenter():
    im, d = canvas()
    d.ellipse([u(6), u(6), u(26), u(26)], outline=W, width=int(u(3)))
    d.ellipse([u(12.5), u(12.5), u(19.5), u(19.5)], fill=W)
    save(im, "recenter")


def circle():
    im, d = canvas()
    d.ellipse([2, 2, S - 2, S - 2], fill=W)
    save(im, "circle")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for f in (atom, molecule, target, path, home, chart, book, star, check, close, graph, rotate, recenter, circle):
        f()
    print("Đã vẽ icon vào", OUT)
