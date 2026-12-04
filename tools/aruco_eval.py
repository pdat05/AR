"""Đánh giá ArucoCore.h bằng ảnh giả lập có đáp án (pose đã biết), so với OpenCV ArUco + solvePnP(IPPE_SQUARE).
Chạy: python3 tools/aruco_eval.py <đường dẫn aruco_test> <thư mục tạm> [số ảnh]
"""
import json, os, subprocess, sys
import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BIN, TMP = sys.argv[1], sys.argv[2]
N = int(sys.argv[3]) if len(sys.argv) > 3 else 60
W, H = 1920, 1080
K = np.array([[1480.0, 0, 955.0], [0, 1480.0, 545.0], [0, 0, 1]])
CARD, MARKER = 0.07, 0.05
CODES = ["H-A", "H-B", "H-C", "H-D", "O-A", "O-B", "C-A", "C-B", "N-A", "N-B", "Cl-A", "Cl-B", "HP-A", "Na-A", "Na-B",
         "Mg-A", "M-H2O-A", "M-H2O-B", "M-NH3-A", "M-HF-A", "M-CH4-A"]
rng = np.random.default_rng(7)
cards = [cv2.imread(os.path.join(ROOT, "cards/aruco/cards", c + ".png"), cv2.IMREAD_GRAYSCALE) for c in CODES]
DET = cv2.aruco.ArucoDetector(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50), cv2.aruco.DetectorParameters())


def rot(ax, deg):
    v, _ = cv2.Rodrigues(np.array(ax, float) * np.deg2rad(deg)); return v


def background():
    bg = rng.integers(90, 200, (H // 40 + 1, W // 40 + 1)).astype(np.uint8)
    bg = cv2.resize(bg, (W, H), interpolation=cv2.INTER_CUBIC)
    noise = rng.normal(0, 18, (H, W))
    return np.clip(bg + cv2.GaussianBlur(noise, (0, 0), 3), 0, 255).astype(np.uint8)


def render(img, idxs):
    gts = []
    for k, idx in enumerate(idxs):
        # Thẻ nằm trên bàn, camera nhìn xiên: nghiêng 0–60°, cách 0,22–0,6 m.
        R = rot([1, 0, 0], 180 + rng.uniform(-60, 60)) @ rot([0, 1, 0], rng.uniform(-35, 35)) @ rot([0, 0, 1], rng.uniform(0, 360))
        t = np.array([rng.uniform(-0.12, 0.12), rng.uniform(-0.07, 0.07), rng.uniform(0.22, 0.6)])
        t[0] += (k - (len(idxs) - 1) / 2) * 0.09
        S = cards[idx].shape[0]
        hc = CARD / 2
        P3 = np.array([[-hc, hc, 0], [hc, hc, 0], [hc, -hc, 0], [-hc, -hc, 0]])
        uv = (K @ (R @ P3.T + t[:, None])).T
        uv = uv[:, :2] / uv[:, 2:]
        src = np.float32([[-0.5, -0.5], [S - 0.5, -0.5], [S - 0.5, S - 0.5], [-0.5, S - 0.5]])
        Hm = cv2.getPerspectiveTransform(src, np.float32(uv))
        warped = cv2.warpPerspective(cards[idx], Hm, (W, H), flags=cv2.INTER_AREA)
        mask = cv2.warpPerspective(np.full_like(cards[idx], 255), Hm, (W, H), flags=cv2.INTER_LINEAR)
        img[:] = (img * (1 - mask / 255.0) + warped * (mask / 255.0)).astype(np.uint8)
        hm = MARKER / 2
        M3 = np.array([[-hm, hm, 0], [hm, hm, 0], [hm, -hm, 0], [-hm, -hm, 0]])
        muv = (K @ (R @ M3.T + t[:, None])).T
        gts.append((idx, R, t, muv[:, :2] / muv[:, 2:]))
    return gts


def ang(Ra, Rb):
    c = (np.trace(Ra.T @ Rb) - 1) / 2
    return np.degrees(np.arccos(np.clip(c, -1, 1)))


stats = {"ours": {"found": 0, "wrong": 0, "corner": [], "pos": [], "rot": [], "ms": []},
         "cv": {"found": 0, "wrong": 0, "corner": [], "pos": [], "rot": []}}
total = 0
for it in range(N):
    img = background()
    idxs = list(rng.choice(len(CODES), size=rng.integers(1, 4), replace=False))
    gts = render(img, idxs)
    # Ánh sáng không đều, mờ, nhiễu như camera thật.
    grad = np.linspace(rng.uniform(0.6, 1.0), rng.uniform(0.8, 1.15), W)[None, :]
    img = np.clip(img * grad, 0, 255)
    img = cv2.GaussianBlur(img, (0, 0), rng.uniform(0.6, 1.3))
    img = np.clip(img + rng.normal(0, 3, img.shape), 0, 255).astype(np.uint8)
    total += len(gts)
    p = os.path.join(TMP, "t.pgm")
    cv2.imwrite(p, img)
    out = subprocess.run([BIN, p, str(K[0, 0]), str(K[1, 1]), str(K[0, 2]), str(K[1, 2]), str(MARKER)], capture_output=True, text=True).stdout
    lines = [json.loads(l) for l in out.strip().splitlines()]
    stats["ours"]["ms"].append(lines[0]["ms"])
    ours = {m["id"]: m for m in lines[1:]}
    corners, ids, _ = DET.detectMarkers(img)
    cvm = {}
    if ids is not None:
        for c, i in zip(corners, ids.flatten()):
            hm = MARKER / 2
            obj = np.array([[-hm, hm, 0], [hm, hm, 0], [hm, -hm, 0], [-hm, -hm, 0]], np.float32)
            ok, rv, tv = cv2.solvePnP(obj, c[0], K, None, flags=cv2.SOLVEPNP_IPPE_SQUARE)
            cvm[int(i)] = (c[0], cv2.Rodrigues(rv)[0], tv.flatten())
    gt_ids = {g[0] for g in gts}
    for name, res in (("ours", ours), ("cv", cvm)):
        stats[name]["wrong"] += len(set(res) - gt_ids)
    for idx, R, t, muv in gts:
        if idx not in ours:
            side = min(np.linalg.norm(muv[i] - muv[(i + 1) % 4]) for i in range(4))
            inside = (muv[:, 0].min() > 0 and muv[:, 1].min() > 0 and muv[:, 0].max() < W and muv[:, 1].max() < H)
            tilt = np.degrees(np.arccos(abs((R @ [0, 0, 1]) @ (-t / np.linalg.norm(t)))))
            print(f"   sót id {idx}: cạnh ngắn {side:.0f}px, nghiêng {tilt:.0f}°, trong ảnh {inside}, OpenCV {'thấy' if idx in cvm else 'không'}, ảnh {it}")
            if inside and idx in cvm: cv2.imwrite(os.path.join(TMP, f"miss_{it}.png"), img)
        if idx in ours:
            m = ours[idx]; s = stats["ours"]; s["found"] += 1
            c = np.array(m["c"]).reshape(4, 2)
            s["corner"].append(np.abs(c - muv).max())
            s["pos"].append(np.linalg.norm(np.array(m["t"]) - t) * 1000)
            Ra, Rb = np.array(m["R"]).reshape(3, 3), np.array(m["Rb"]).reshape(3, 3)
            s["rot"].append(min(ang(Ra, R), ang(Rb, R)) if m["errB"] < 1e8 else ang(Ra, R))
            s.setdefault("rotA", []).append(ang(Ra, R))
        if idx in cvm:
            c, Rc, tc = cvm[idx]; s = stats["cv"]; s["found"] += 1
            s["corner"].append(np.abs(c - muv).max())
            s["pos"].append(np.linalg.norm(tc - t) * 1000)
            s["rot"].append(ang(Rc, R))

for name in ("ours", "cv"):
    s = stats[name]
    print(f"[{name}] tìm được {s['found']}/{total}, nhận nhầm {s['wrong']}")
    if s["corner"]:
        print(f"   lệch góc (px): trung vị {np.median(s['corner']):.2f}, 95% {np.percentile(s['corner'], 95):.2f}")
        print(f"   lệch vị trí (mm): trung vị {np.median(s['pos']):.2f}, 95% {np.percentile(s['pos'], 95):.2f}")
        print(f"   lệch hướng (độ, nghiệm tốt nhất trong 2): trung vị {np.median(s['rot']):.2f}, 95% {np.percentile(s['rot'], 95):.2f}")
        if "rotA" in s:
            print(f"   lệch hướng nghiệm A: trung vị {np.median(s['rotA']):.2f}, 95% {np.percentile(s['rotA'], 95):.2f}")
        if s.get("ms"):
            print(f"   thời gian 1920×1080 trên Mac: trung vị {np.median(s['ms']):.1f} ms")
