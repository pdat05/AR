// Bộ nhận diện marker ArUco (OpenCV DICT_4X4_50) và tính pose 6 bậc tự do, C++ thuần, không phụ thuộc thư viện.
// Dùng chung cho plugin iOS (ArucoTracker.mm) và chương trình kiểm thử trên Mac (tools/aruco_test.cpp).
//
// Các bước (giống cv::aruco::ArucoDetector + solvePnP):
//  1. Thu nhỏ ảnh xám 1/2, ngưỡng thích nghi (trung bình cửa sổ, 2 cỡ cửa sổ).
//  2. Gắn nhãn vùng tối, dò đường biên ngoài (Moore), xấp xỉ đa giác Douglas-Peucker → tứ giác lồi.
//  3. Lấy mẫu lưới 6×6 qua homography ở ảnh gốc: viền phải đen, 4×4 bit bên trong so với từ điển (4 hướng, sửa 1 bit).
//  4. Tinh chỉnh góc dưới pixel: dò cạnh theo pháp tuyến ở ảnh gốc, khớp đường thẳng, giao hai cạnh kề.
//  5. Pose: homography → R, t ban đầu, tinh chỉnh Gauss-Newton (Levenberg) theo sai số chiếu lại.
//     Marker phẳng có hai nghiệm gần nhau (lật mặt phẳng): trả cả hai, phía Unity chọn theo khung hình trước.
// Quy ước như OpenCV: góc TL, TR, BR, BL theo chiều kim đồng hồ; hệ marker X phải, Y lên, Z hướng ra khỏi mặt marker;
// hệ camera X phải, Y xuống, Z về phía trước, đơn vị mét.
#pragma once
#include <stdint.h>
#include <string.h>
#include <math.h>
#include <vector>
#include <algorithm>
#include "ArucoDict.h"

namespace aruco {

struct Intrinsics { double fx, fy, cx, cy; };
struct Pose { double R[9]; double t[3]; double err; };
struct Marker { int id; float c[8]; Pose a, b; int hamming; };

/// Thống kê lần dò gần nhất (để chẩn đoán trên máy).
struct Stats { int quads = 0, decoded = 0, posed = 0; };
inline Stats& lastStats() { static Stats s; return s; }

struct Params
{
    int minSidePx = 24;          // cạnh marker tối thiểu (ảnh gốc)
    int maxHamming = 1;          // số bit được sửa
    double maxReprojErr = 3.0;   // px
};

namespace detail {

struct P2 { double x, y; };

inline double clampd(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

inline double sample(const uint8_t* img, int w, int h, int stride, double x, double y)
{
    x = clampd(x, 0, w - 1.001); y = clampd(y, 0, h - 1.001);
    int x0 = (int)x, y0 = (int)y; double fx = x - x0, fy = y - y0;
    const uint8_t* p = img + (size_t)y0 * stride + x0;
    return (p[0] * (1 - fx) + p[1] * fx) * (1 - fy) + (p[stride] * (1 - fx) + p[stride + 1] * fx) * fy;
}

// Giải hệ n×n (Gauss, chọn trụ). A hàng trước, kết quả trong b.
inline bool solve(double* A, double* b, int n)
{
    for (int c = 0; c < n; c++)
    {
        int piv = c; double best = fabs(A[c * n + c]);
        for (int r = c + 1; r < n; r++) if (fabs(A[r * n + c]) > best) { best = fabs(A[r * n + c]); piv = r; }
        if (best < 1e-12) return false;
        if (piv != c) { for (int k = 0; k < n; k++) std::swap(A[c * n + k], A[piv * n + k]); std::swap(b[c], b[piv]); }
        for (int r = 0; r < n; r++)
        {
            if (r == c) continue;
            double f = A[r * n + c] / A[c * n + c];
            if (f == 0) continue;
            for (int k = c; k < n; k++) A[r * n + k] -= f * A[c * n + k];
            b[r] -= f * b[c];
        }
    }
    for (int c = 0; c < n; c++) b[c] /= A[c * n + c];
    return true;
}

// Homography 4 điểm: dst ~ H * src.
inline bool homography4(const double* src, const double* dst, double* H)
{
    double A[64], b[8];
    for (int i = 0; i < 4; i++)
    {
        double x = src[2 * i], y = src[2 * i + 1], u = dst[2 * i], v = dst[2 * i + 1];
        double* r0 = A + (2 * i) * 8; double* r1 = A + (2 * i + 1) * 8;
        r0[0] = x; r0[1] = y; r0[2] = 1; r0[3] = 0; r0[4] = 0; r0[5] = 0; r0[6] = -u * x; r0[7] = -u * y; b[2 * i] = u;
        r1[0] = 0; r1[1] = 0; r1[2] = 0; r1[3] = x; r1[4] = y; r1[5] = 1; r1[6] = -v * x; r1[7] = -v * y; b[2 * i + 1] = v;
    }
    if (!solve(A, b, 8)) return false;
    for (int i = 0; i < 8; i++) H[i] = b[i];
    H[8] = 1;
    return true;
}

inline P2 applyH(const double* H, double x, double y)
{
    double w = H[6] * x + H[7] * y + H[8];
    return { (H[0] * x + H[1] * y + H[2]) / w, (H[3] * x + H[4] * y + H[5]) / w };
}

// ---------------- Dò biên và tứ giác ----------------

struct IPt { int x, y; };

inline double distToSeg(const IPt& p, const IPt& a, const IPt& b)
{
    double dx = b.x - a.x, dy = b.y - a.y, L = dx * dx + dy * dy;
    if (L < 1e-9) return hypot(p.x - a.x, p.y - a.y);
    return fabs(dy * (p.x - a.x) - dx * (p.y - a.y)) / sqrt(L);
}

// Douglas-Peucker trên đoạn [i0, i1] của đường biên kín (chỉ số vòng).
inline void dp(const std::vector<IPt>& c, int i0, int i1, double eps, std::vector<int>& out)
{
    int n = (int)c.size();
    int len = (i1 - i0 + n) % n;
    if (len < 2) return;
    double best = -1; int bi = -1;
    for (int k = 1; k < len; k++)
    {
        int i = (i0 + k) % n;
        double d = distToSeg(c[i], c[i0], c[i1]);
        if (d > best) { best = d; bi = i; }
    }
    if (best > eps)
    {
        dp(c, i0, bi, eps, out);
        out.push_back(bi);
        dp(c, bi, i1, eps, out);
    }
}

inline bool approxQuad(const std::vector<IPt>& c, P2 q[4])
{
    int n = (int)c.size();
    if (n < 16) return false;
    // Hai điểm xa nhau nhất (xấp xỉ) làm mốc chia đường biên.
    int ia = 0; double best = -1;
    for (int i = 0; i < n; i++) { double d = hypot(c[i].x - c[0].x, c[i].y - c[0].y); if (d > best) { best = d; ia = i; } }
    int ib = ia; best = -1;
    for (int i = 0; i < n; i++) { double d = hypot(c[i].x - c[ia].x, c[i].y - c[ia].y); if (d > best) { best = d; ib = i; } }
    if (ia == ib) return false;
    double eps = std::max(1.5, 0.03 * n);
    std::vector<int> v; v.push_back(ia);
    dp(c, ia, ib, eps, v);
    v.push_back(ib);
    dp(c, ib, ia, eps, v);
    // Hai điểm mốc luôn được giữ dù có thể nằm giữa một cạnh (cạnh phồng xa hơn góc):
    // bỏ dần đỉnh gần thẳng hàng với hai đỉnh kề nhất cho tới khi còn 4.
    while (v.size() > 4)
    {
        int m = (int)v.size(), worst = -1; double wd = 1e9;
        for (int i = 0; i < m; i++)
        {
            double d = distToSeg(c[v[i]], c[v[(i + m - 1) % m]], c[v[(i + 1) % m]]);
            if (d < wd) { wd = d; worst = i; }
        }
        if (wd > eps) break;
        v.erase(v.begin() + worst);
    }
#ifdef ARUCO_DEBUG
    fprintf(stderr, "  dp n=%d eps=%.1f verts=%zu:", n, eps, v.size());
    for (int k : v) fprintf(stderr, " (%d,%d)", c[k].x * 2, c[k].y * 2);
    fprintf(stderr, "\n");
#endif
    if (v.size() != 4) return false;
    for (int i = 0; i < 4; i++) q[i] = { (double)c[v[i]].x, (double)c[v[i]].y };
    // Lồi: tích có hướng các cạnh cùng dấu.
    int sign = 0;
    for (int i = 0; i < 4; i++)
    {
        const P2 &a = q[i], &b = q[(i + 1) % 4], &d = q[(i + 2) % 4];
        double cr = (b.x - a.x) * (d.y - b.y) - (b.y - a.y) * (d.x - b.x);
        int s = cr > 0 ? 1 : -1;
        if (sign == 0) sign = s; else if (s != sign) return false;
    }
    return true;
}

// Ngưỡng thích nghi: 1 = điểm tối (thấp hơn trung bình cửa sổ một khoảng C).
inline void adaptiveThreshold(const uint8_t* img, int w, int h, const std::vector<uint32_t>& integ, int win, int C, std::vector<uint8_t>& bin)
{
    int r = win / 2;
    bin.assign((size_t)w * h, 0);
    for (int y = 0; y < h; y++)
    {
        int y0 = std::max(0, y - r), y1 = std::min(h - 1, y + r);
        for (int x = 0; x < w; x++)
        {
            int x0 = std::max(0, x - r), x1 = std::min(w - 1, x + r);
            uint32_t s = integ[(size_t)(y1 + 1) * (w + 1) + x1 + 1] - integ[(size_t)y0 * (w + 1) + x1 + 1]
                       - integ[(size_t)(y1 + 1) * (w + 1) + x0] + integ[(size_t)y0 * (w + 1) + x0];
            int area = (x1 - x0 + 1) * (y1 - y0 + 1);
            bin[(size_t)y * w + x] = (int)img[(size_t)y * w + x] * area < (int)s - C * area ? 1 : 0;
        }
    }
}

// Tìm các tứ giác ứng viên trên ảnh nhị phân (tọa độ ảnh nhỏ).
inline void findQuads(const std::vector<uint8_t>& bin, int w, int h, int minSide, std::vector<std::vector<P2>>& quads)
{
    static const int DX[8] = { -1, -1, 0, 1, 1, 1, 0, -1 };   // W, NW, N, NE, E, SE, S, SW (theo chiều kim đồng hồ)
    static const int DY[8] = { 0, -1, -1, -1, 0, 1, 1, 1 };
    std::vector<int32_t> label((size_t)w * h, 0);
    std::vector<int> stack;
    std::vector<IPt> contour;
    int next = 0;
    for (int y = 1; y < h - 1; y++)
        for (int x = 1; x < w - 1; x++)
        {
            size_t idx = (size_t)y * w + x;
            if (!bin[idx] || label[idx]) continue;
            int L = ++next;
            // Loang 8 hướng, lấy khung bao.
            int minx = x, maxx = x, miny = y, maxy = y;
            stack.clear(); stack.push_back((int)idx); label[idx] = L;
            while (!stack.empty())
            {
                int p = stack.back(); stack.pop_back();
                int px = p % w, py = p / w;
                if (px < minx) minx = px; if (px > maxx) maxx = px; if (py < miny) miny = py; if (py > maxy) maxy = py;
                for (int d = 0; d < 8; d++)
                {
                    int nx = px + DX[d], ny = py + DY[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    size_t ni = (size_t)ny * w + nx;
                    if (bin[ni] && !label[ni]) { label[ni] = L; stack.push_back((int)ni); }
                }
            }
            int bw = maxx - minx + 1, bh = maxy - miny + 1;
            if (bw < minSide || bh < minSide || bw > w * 0.9 || bh > h * 0.9) continue;
            if (minx < 2 || miny < 2 || maxx > w - 3 || maxy > h - 3) continue;   // chạm mép ảnh
            // Dò biên ngoài từ điểm đầu tiên theo thứ tự quét (luôn nằm trên biên ngoài, bên trái là nền).
            contour.clear();
            int cx = x, cy = y, back = 0;                  // điểm lui ở hướng W
            const int sx = x, sy = y, sback = 0;
            int guard = 4 * (bw + bh) * 4 + 64;
            contour.push_back({ cx, cy });
            while (guard-- > 0)
            {
                bool found = false;
                for (int k = 1; k <= 8; k++)
                {
                    int d = (back + k) & 7;
                    int nx = cx + DX[d], ny = cy + DY[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    if (label[(size_t)ny * w + nx] != L) continue;
                    // Điểm lui mới: ô đã xét ngay trước, tính theo vị trí điểm mới.
                    int pd = (d + 7) & 7;
                    int bx = cx + DX[pd] - nx, by = cy + DY[pd] - ny;
                    int nb = 0;
                    for (int t = 0; t < 8; t++) if (DX[t] == bx && DY[t] == by) { nb = t; break; }
                    cx = nx; cy = ny; back = nb; found = true;
                    break;
                }
                if (!found) break;
                if (cx == sx && cy == sy && back == sback) break;
                if (cx == sx && cy == sy && contour.size() > 2) break;
                contour.push_back({ cx, cy });
            }
            if ((int)contour.size() < 4 * minSide * 0.6) continue;
            P2 q[4];
            bool okq = approxQuad(contour, q);
#ifdef ARUCO_DEBUG
            fprintf(stderr, "comp bbox %d,%d-%d,%d contour %zu quad %d\n", minx * 2, miny * 2, maxx * 2, maxy * 2, contour.size(), okq);
#endif
            if (!okq) continue;
            double minLen = 1e9;
            for (int i = 0; i < 4; i++) minLen = std::min(minLen, hypot(q[(i + 1) % 4].x - q[i].x, q[(i + 1) % 4].y - q[i].y));
            if (minLen < minSide * 0.8) continue;
            // Chiều kim đồng hồ (trục y hướng xuống ⇒ diện tích dương).
            double area = 0;
            for (int i = 0; i < 4; i++) area += q[i].x * q[(i + 1) % 4].y - q[(i + 1) % 4].x * q[i].y;
            if (area < 0) std::swap(q[1], q[3]);
            quads.push_back({ q[0], q[1], q[2], q[3] });
        }
}

inline int popcount16(uint32_t v) { int c = 0; while (v) { v &= v - 1; c++; } return c; }

// Đọc mã: trả id (≥0) và sắp xếp lại góc thành TL, TR, BR, BL của marker.
inline int decode(const uint8_t* img, int w, int h, int stride, P2 q[4], int maxHamming, int& hamOut)
{
    double src[8] = { 0, 0, 6, 0, 6, 6, 0, 6 }, dst[8], H[9];
    for (int i = 0; i < 4; i++) { dst[2 * i] = q[i].x; dst[2 * i + 1] = q[i].y; }
    if (!homography4(src, dst, H)) return -1;
    double cell[36], lo = 255, hi = 0;
    for (int r = 0; r < 6; r++)
        for (int c = 0; c < 6; c++)
        {
            double s = 0;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    P2 p = applyH(H, c + 0.5 + 0.22 * b, r + 0.5 + 0.22 * a);
                    s += sample(img, w, h, stride, p.x, p.y);
                }
            cell[r * 6 + c] = s / 9;
            lo = std::min(lo, cell[r * 6 + c]); hi = std::max(hi, cell[r * 6 + c]);
        }
    if (hi - lo < 30) return -1;
    double thr = (lo + hi) * 0.5;
    int borderWhite = 0;
    for (int r = 0; r < 6; r++)
        for (int c = 0; c < 6; c++)
            if ((r == 0 || r == 5 || c == 0 || c == 5) && cell[r * 6 + c] > thr) borderWhite++;
    if (borderWhite > 2) return -1;
    int bits[4][4];
    for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) bits[r][c] = cell[(r + 1) * 6 + c + 1] > thr ? 1 : 0;
    int bestId = -1, bestD = 99, bestS = 0;
    for (int s = 0; s < 4; s++)
    {
        // Thứ tự góc bắt đầu từ q[s]: lưới mới N[r][c] = O[c][3-r] (mỗi bước xoay).
        uint32_t code = 0;
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
            {
                int rr = r, cc = c;
                for (int k = 0; k < s; k++) { int t = rr; rr = cc; cc = 3 - t; }
                code = (code << 1) | bits[rr][cc];
            }
        for (int id = 0; id < kArucoDictSize; id++)
        {
            int d = popcount16(code ^ kArucoDict4x4[id]);
            if (d < bestD) { bestD = d; bestId = id; bestS = s; }
        }
    }
    if (bestD > maxHamming) return -1;
    P2 o[4]; for (int i = 0; i < 4; i++) o[i] = q[(i + bestS) % 4];
    for (int i = 0; i < 4; i++) q[i] = o[i];
    hamOut = bestD;
    return bestId;
}

// Tinh chỉnh góc dưới pixel: dò cạnh đen→trắng theo pháp tuyến ra ngoài, khớp đường thẳng từng cạnh.
inline void refineCorners(const uint8_t* img, int w, int h, int stride, P2 q[4])
{
    double lines[4][3];   // a x + b y + c = 0
    bool ok[4];
    for (int i = 0; i < 4; i++)
    {
        P2 a = q[i], b = q[(i + 1) % 4];
        double dx = b.x - a.x, dy = b.y - a.y, len = hypot(dx, dy);
        ok[i] = false;
        if (len < 8) continue;
        double ux = dx / len, uy = dy / len;
        double nx = uy, ny = -ux;                        // pháp tuyến ra ngoài (đa giác thuận chiều kim đồng hồ, y xuống)
        double R = std::max(3.0, len * 0.06);
        std::vector<P2> pts;
        int N = std::min(40, std::max(8, (int)(len / 3)));
        for (int k = 0; k < N; k++)
        {
            double t = 0.12 + 0.76 * k / (N - 1);
            double px = a.x + dx * t, py = a.y + dy * t;
            double bestG = 0, bestS = 0, gPrev = 0, gNext = 0;
            const double step = 0.5;
            double prevV = sample(img, w, h, stride, px - nx * (R + step), py - ny * (R + step));
            double curV = sample(img, w, h, stride, px - nx * R, py - ny * R);
            double gArr[64]; int cnt = 0;
            for (double s = -R; s <= R + 1e-9 && cnt < 64; s += step)
            {
                double nextV = sample(img, w, h, stride, px + nx * (s + step), py + ny * (s + step));
                gArr[cnt++] = nextV - prevV;               // tăng ra ngoài: từ đen sang trắng
                prevV = curV; curV = nextV;
            }
            int bi = -1;
            for (int j = 0; j < cnt; j++) if (gArr[j] > bestG) { bestG = gArr[j]; bi = j; }
            if (bi <= 0 || bi >= cnt - 1 || bestG < 12) continue;
            gPrev = gArr[bi - 1]; gNext = gArr[bi + 1];
            double den = gPrev - 2 * bestG + gNext;
            double off = fabs(den) > 1e-9 ? 0.5 * (gPrev - gNext) / den : 0;
            bestS = -R + (bi + off) * step;
            pts.push_back({ px + nx * bestS, py + ny * bestS });
        }
        if ((int)pts.size() < N / 2) continue;
        // Khớp đường thẳng (bình phương nhỏ nhất toàn phần), bỏ điểm lạc (cạnh của vật khác lọt vào vùng dò) rồi khớp lại.
        for (int pass = 0; pass < 3; pass++)
        {
            double mx = 0, my = 0; for (auto& p : pts) { mx += p.x; my += p.y; } mx /= pts.size(); my /= pts.size();
            double sxx = 0, sxy = 0, syy = 0;
            for (auto& p : pts) { double ex = p.x - mx, ey = p.y - my; sxx += ex * ex; sxy += ex * ey; syy += ey * ey; }
            double ang = 0.5 * atan2(2 * sxy, sxx - syy);
            double lx = cos(ang), ly = sin(ang);
            lines[i][0] = -ly; lines[i][1] = lx; lines[i][2] = -(lines[i][0] * mx + lines[i][1] * my);
            if (pass == 2) break;
            std::vector<double> r; r.reserve(pts.size());
            for (auto& p : pts) r.push_back(fabs(lines[i][0] * p.x + lines[i][1] * p.y + lines[i][2]));
            std::vector<double> rs = r; std::nth_element(rs.begin(), rs.begin() + rs.size() / 2, rs.end());
            double lim = std::max(0.6, 2.5 * rs[rs.size() / 2]);
            std::vector<P2> keep;
            for (size_t k = 0; k < pts.size(); k++) if (r[k] <= lim) keep.push_back(pts[k]);
            if ((int)keep.size() < N / 3 || keep.size() == pts.size()) break;
            pts.swap(keep);
        }
        ok[i] = true;
    }
    P2 out[4];
    for (int i = 0; i < 4; i++)
    {
        int pi = (i + 3) % 4;   // góc i là giao của cạnh (i-1) và cạnh i
        out[i] = q[i];
        if (!ok[i] || !ok[pi]) continue;
        double a1 = lines[pi][0], b1 = lines[pi][1], c1 = lines[pi][2];
        double a2 = lines[i][0], b2 = lines[i][1], c2 = lines[i][2];
        double det = a1 * b2 - a2 * b1;
        if (fabs(det) < 1e-9) continue;
        P2 p = { (b1 * c2 - b2 * c1) / det, (a2 * c1 - a1 * c2) / det };
        if (hypot(p.x - q[i].x, p.y - q[i].y) < 5.0) out[i] = p;
    }
    for (int i = 0; i < 4; i++) q[i] = out[i];
}

// ---------------- Pose ----------------

inline void rodrigues(const double* w, double* R)
{
    double th = sqrt(w[0] * w[0] + w[1] * w[1] + w[2] * w[2]);
    if (th < 1e-12) { double I[9] = { 1, 0, 0, 0, 1, 0, 0, 0, 1 }; memcpy(R, I, sizeof I); return; }
    double k[3] = { w[0] / th, w[1] / th, w[2] / th }, c = cos(th), s = sin(th), v = 1 - c;
    R[0] = k[0] * k[0] * v + c;        R[1] = k[0] * k[1] * v - k[2] * s; R[2] = k[0] * k[2] * v + k[1] * s;
    R[3] = k[1] * k[0] * v + k[2] * s; R[4] = k[1] * k[1] * v + c;        R[5] = k[1] * k[2] * v - k[0] * s;
    R[6] = k[2] * k[0] * v - k[1] * s; R[7] = k[2] * k[1] * v + k[0] * s; R[8] = k[2] * k[2] * v + c;
}

inline void matmul3(const double* A, const double* B, double* C)
{
    double T[9];
    for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) T[r * 3 + c] = A[r * 3] * B[c] + A[r * 3 + 1] * B[3 + c] + A[r * 3 + 2] * B[6 + c];
    memcpy(C, T, sizeof T);
}

struct PnP
{
    double obj[8];     // (X, Y) trên mặt marker
    double img[8];     // pixel
    Intrinsics K;

    void residuals(const double* R, const double* t, double* res) const
    {
        for (int i = 0; i < 4; i++)
        {
            double X = obj[2 * i], Y = obj[2 * i + 1];
            double px = R[0] * X + R[1] * Y + t[0], py = R[3] * X + R[4] * Y + t[1], pz = R[6] * X + R[7] * Y + t[2];
            if (pz < 1e-6) pz = 1e-6;
            res[2 * i] = K.fx * px / pz + K.cx - img[2 * i];
            res[2 * i + 1] = K.fy * py / pz + K.cy - img[2 * i + 1];
        }
    }

    double rms(const double* R, const double* t) const
    {
        double r[8]; residuals(R, t, r);
        double s = 0; for (double v : r) s += v * v;
        return sqrt(s / 4);
    }

    // Levenberg-Marquardt trên (ω, t), R ← exp(ω)·R.
    void refine(Pose& p) const
    {
        double lambda = 1e-3;
        double cur = rms(p.R, p.t);
        for (int it = 0; it < 30; it++)
        {
            double r0[8]; residuals(p.R, p.t, r0);
            double J[8 * 6];
            for (int k = 0; k < 6; k++)
            {
                double R2[9], t2[3] = { p.t[0], p.t[1], p.t[2] };
                const double eps = k < 3 ? 1e-6 : 1e-7;
                if (k < 3) { double w[3] = { 0, 0, 0 }; w[k] = eps; double dR[9]; rodrigues(w, dR); matmul3(dR, p.R, R2); }
                else { memcpy(R2, p.R, sizeof R2); t2[k - 3] += eps; }
                double r1[8]; residuals(R2, t2, r1);
                for (int i = 0; i < 8; i++) J[i * 6 + k] = (r1[i] - r0[i]) / eps;
            }
            double A[36] = { 0 }, g[6] = { 0 };
            for (int i = 0; i < 8; i++)
                for (int a = 0; a < 6; a++)
                {
                    g[a] -= J[i * 6 + a] * r0[i];
                    for (int b = 0; b < 6; b++) A[a * 6 + b] += J[i * 6 + a] * J[i * 6 + b];
                }
            for (int a = 0; a < 6; a++) A[a * 6 + a] *= (1 + lambda);
            double d[6]; memcpy(d, g, sizeof d);
            double Ac[36]; memcpy(Ac, A, sizeof A);
            if (!solve(Ac, d, 6)) break;
            double R2[9], t2[3], dR[9];
            rodrigues(d, dR); matmul3(dR, p.R, R2);
            for (int k = 0; k < 3; k++) t2[k] = p.t[k] + d[3 + k];
            double e = rms(R2, t2);
            if (e < cur)
            {
                memcpy(p.R, R2, sizeof R2); memcpy(p.t, t2, sizeof t2);
                bool small = fabs(cur - e) < 1e-7;
                cur = e; lambda *= 0.3;
                if (small) break;
            }
            else { lambda *= 10; if (lambda > 1e6) break; }
        }
        p.err = cur;
    }

    bool initial(Pose& p) const
    {
        double n[8];
        for (int i = 0; i < 4; i++) { n[2 * i] = (img[2 * i] - K.cx) / K.fx; n[2 * i + 1] = (img[2 * i + 1] - K.cy) / K.fy; }
        double H[9];
        if (!homography4(obj, n, H)) return false;
        double h1[3] = { H[0], H[3], H[6] }, h2[3] = { H[1], H[4], H[7] }, h3[3] = { H[2], H[5], H[8] };
        double n1 = sqrt(h1[0] * h1[0] + h1[1] * h1[1] + h1[2] * h1[2]), n2 = sqrt(h2[0] * h2[0] + h2[1] * h2[1] + h2[2] * h2[2]);
        double lam = 2.0 / (n1 + n2);
        if (h3[2] * lam < 0) lam = -lam;
        double r1[3], r2[3], r3[3];
        for (int k = 0; k < 3; k++) { r1[k] = h1[k] * lam; r2[k] = h2[k] * lam; p.t[k] = h3[k] * lam; }
        double l1 = sqrt(r1[0] * r1[0] + r1[1] * r1[1] + r1[2] * r1[2]);
        for (int k = 0; k < 3; k++) r1[k] /= l1;
        double dt = r1[0] * r2[0] + r1[1] * r2[1] + r1[2] * r2[2];
        for (int k = 0; k < 3; k++) r2[k] -= dt * r1[k];
        double l2 = sqrt(r2[0] * r2[0] + r2[1] * r2[1] + r2[2] * r2[2]);
        for (int k = 0; k < 3; k++) r2[k] /= l2;
        r3[0] = r1[1] * r2[2] - r1[2] * r2[1]; r3[1] = r1[2] * r2[0] - r1[0] * r2[2]; r3[2] = r1[0] * r2[1] - r1[1] * r2[0];
        for (int k = 0; k < 3; k++) { p.R[k * 3] = r1[k]; p.R[k * 3 + 1] = r2[k]; p.R[k * 3 + 2] = r3[k]; }
        return true;
    }

    // Nghiệm thứ hai của marker phẳng: pháp tuyến lật đối xứng qua tia nhìn, rồi tinh chỉnh lại.
    Pose flipped(const Pose& a) const
    {
        Pose b = a;
        double nrm[3] = { a.R[2], a.R[5], a.R[8] };
        double tl = sqrt(a.t[0] * a.t[0] + a.t[1] * a.t[1] + a.t[2] * a.t[2]);
        double v[3] = { -a.t[0] / tl, -a.t[1] / tl, -a.t[2] / tl };   // từ marker về camera
        double d = nrm[0] * v[0] + nrm[1] * v[1] + nrm[2] * v[2];
        double n2[3] = { 2 * d * v[0] - nrm[0], 2 * d * v[1] - nrm[1], 2 * d * v[2] - nrm[2] };
        double ax[3] = { nrm[1] * n2[2] - nrm[2] * n2[1], nrm[2] * n2[0] - nrm[0] * n2[2], nrm[0] * n2[1] - nrm[1] * n2[0] };
        double s = sqrt(ax[0] * ax[0] + ax[1] * ax[1] + ax[2] * ax[2]);
        double c = nrm[0] * n2[0] + nrm[1] * n2[1] + nrm[2] * n2[2];
        if (s < 1e-6) { b.err = 1e9; return b; }
        double ang = atan2(s, c);
        double w[3] = { ax[0] / s * ang, ax[1] / s * ang, ax[2] / s * ang };
        double dR[9]; rodrigues(w, dR); matmul3(dR, a.R, b.R);
        refine(b);
        return b;
    }
};

} // namespace detail

namespace detail {

// Bước 1–2 trên vùng [x0, x1) × [y0, y1) của ảnh gốc: thu nhỏ 1/sc, ngưỡng thích nghi, tìm tứ giác, đọc mã ở ảnh gốc.
// Marker tìm được (tọa độ ảnh gốc) thêm vào found; trùng id thì giữ marker có chu vi lớn hơn.
inline void scanRegion(const uint8_t* gray, int w, int h, int stride, int x0, int y0, int x1, int y1, int sc,
                       const Params& prm, std::vector<Marker>& found, std::vector<double>& perims, Stats& st)
{
    int sw = (x1 - x0) / sc, sh = (y1 - y0) / sc;
    if (sw < 16 || sh < 16) return;
    std::vector<uint8_t> small((size_t)sw * sh);
    for (int y = 0; y < sh; y++)
        for (int x = 0; x < sw; x++)
        {
            const uint8_t* p = gray + (size_t)(y0 + sc * y) * stride + x0 + sc * x;
            if (sc == 1) { small[(size_t)y * sw + x] = p[0]; continue; }
            small[(size_t)y * sw + x] = (uint8_t)((p[0] + p[1] + p[stride] + p[stride + 1] + 2) >> 2);
        }
    std::vector<uint32_t> integ((size_t)(sw + 1) * (sh + 1), 0);
    for (int y = 0; y < sh; y++)
    {
        uint32_t row = 0;
        for (int x = 0; x < sw; x++)
        {
            row += small[(size_t)y * sw + x];
            integ[(size_t)(y + 1) * (sw + 1) + x + 1] = integ[(size_t)y * (sw + 1) + x + 1] + row;
        }
    }
    std::vector<std::vector<P2>> quads;
    std::vector<uint8_t> bin;
    int minSide = std::max(8, prm.minSidePx / sc);
    const int wins[2] = { 15, 41 };
    for (int wi = 0; wi < 2; wi++)
    {
        adaptiveThreshold(small.data(), sw, sh, integ, wins[wi], 7, bin);
        findQuads(bin, sw, sh, minSide, quads);
    }
    st.quads += (int)quads.size();
    for (auto& qv : quads)
    {
        P2 q[4];
        for (int i = 0; i < 4; i++) q[i] = { x0 + qv[i].x * sc + (sc - 1) * 0.5, y0 + qv[i].y * sc + (sc - 1) * 0.5 };
        int ham = 0;
        int id = decode(gray, w, h, stride, q, prm.maxHamming, ham);
        P2 coarse[4]; for (int i = 0; i < 4; i++) coarse[i] = q[i];
#ifdef ARUCO_DEBUG
        fprintf(stderr, "quad (%.0f,%.0f) (%.0f,%.0f) (%.0f,%.0f) (%.0f,%.0f) -> %d\n", q[0].x, q[0].y, q[1].x, q[1].y, q[2].x, q[2].y, q[3].x, q[3].y, id);
#endif
        if (id < 0) continue;
        st.decoded++;
        refineCorners(gray, w, h, stride, q);
        double per = 0; for (int i = 0; i < 4; i++) per += hypot(q[(i + 1) % 4].x - q[i].x, q[(i + 1) % 4].y - q[i].y);
        int dup = -1;
        for (size_t k = 0; k < found.size(); k++) if (found[k].id == id) dup = (int)k;
        Marker m; m.id = id; m.hamming = ham;
        for (int i = 0; i < 4; i++) { m.c[2 * i] = (float)q[i].x; m.c[2 * i + 1] = (float)q[i].y; }
        for (int i = 0; i < 4; i++) { m.a.R[2 * i] = coarse[i].x; m.a.R[2 * i + 1] = coarse[i].y; }   // tạm giữ góc thô
        if (dup >= 0) { if (per > perims[dup]) { found[dup] = m; perims[dup] = per; } continue; }
        found.push_back(m); perims.push_back(per);
    }
}

// Bước 3: pose cho các marker đã đọc mã. Trả số marker ghi vào out.
inline int posePass(std::vector<Marker>& found, const Intrinsics& K, double markerSize, Marker* out, int maxOut,
                    const Params& prm, Stats& st)
{
    int n = 0;
    double hs = markerSize * 0.5;
    for (auto& m : found)
    {
        if (n >= maxOut) break;
        PnP pnp; pnp.K = K;
        double obj[8] = { -hs, hs, hs, hs, hs, -hs, -hs, -hs };
        memcpy(pnp.obj, obj, sizeof obj);
        double coarse[8]; for (int i = 0; i < 8; i++) coarse[i] = m.a.R[i];
        for (int i = 0; i < 8; i++) pnp.img[i] = m.c[i];
        bool ok = pnp.initial(m.a);
        if (ok) pnp.refine(m.a);
        if (!ok || m.a.err > prm.maxReprojErr * 0.5)
        {
            // Góc tinh chỉnh không khớp hình vuông (bị vật khác che sát góc): thử lại với góc thô.
            PnP p2 = pnp; Pose alt;
            for (int i = 0; i < 8; i++) p2.img[i] = coarse[i];
            if (p2.initial(alt))
            {
                p2.refine(alt);
                if (!ok || alt.err < m.a.err) { m.a = alt; pnp = p2; for (int i = 0; i < 8; i++) m.c[i] = (float)coarse[i]; ok = true; }
            }
        }
        if (ok && m.a.err > prm.maxReprojErr * 0.5)
        {
            // Nghiêng mạnh: khởi tạo từ homography có thể rơi vào cực tiểu sai, thử nghiệm lật.
            Pose f = pnp.flipped(m.a);
            if (f.err < m.a.err) m.a = f;
        }
#ifdef ARUCO_DEBUG
        fprintf(stderr, "pose id %d ok %d err %.2f tz %.3f c (%.1f,%.1f) (%.1f,%.1f) (%.1f,%.1f) (%.1f,%.1f)\n", m.id, (int)ok, m.a.err, m.a.t[2], m.c[0], m.c[1], m.c[2], m.c[3], m.c[4], m.c[5], m.c[6], m.c[7]);
#endif
        if (!ok || m.a.err > prm.maxReprojErr || m.a.t[2] <= 0) continue;
        m.b = pnp.flipped(m.a);
        if (m.b.err < m.a.err) std::swap(m.a, m.b);
        out[n++] = m;
    }
    st.posed = n;
    return n;
}

inline int scaleFor(int w) { return (w > 1000) ? 2 : 1; }

} // namespace detail

// Nhận diện marker trên cả ảnh xám. Trả số marker ghi vào out.
inline int detect(const uint8_t* gray, int w, int h, int stride, const Intrinsics& K, double markerSize,
                  Marker* out, int maxOut, const Params& prm = Params())
{
    using namespace detail;
    Stats& st = lastStats();
    st = Stats();
    std::vector<Marker> found;
    std::vector<double> perims;
    int sc = scaleFor(w);
    scanRegion(gray, w, h, stride, 0, 0, (w / sc) * sc, (h / sc) * sc, sc, prm, found, perims, st);
    return posePass(found, K, markerSize, out, maxOut, prm, st);
}

// ---------------- Dò trong vùng quanh marker đã thấy ----------------

/// Hình chữ nhật trên ảnh gốc, [x0, x1) × [y0, y1).
struct Box { int x0, y0, x1, y1; };

/// Vùng tìm lại một marker vừa thấy ở các góc c (px): khung bao mở rộng thêm max(0,4 cạnh, 48 px) mỗi phía
/// để marker di chuyển giữa hai lần dò vẫn nằm trọn trong vùng; tọa độ làm tròn về bội của sc.
inline Box trackBox(const float c[8], int w, int h, int sc)
{
    float minx = c[0], maxx = c[0], miny = c[1], maxy = c[1], side = 0;
    for (int i = 0; i < 4; i++)
    {
        minx = std::min(minx, c[2 * i]); maxx = std::max(maxx, c[2 * i]);
        miny = std::min(miny, c[2 * i + 1]); maxy = std::max(maxy, c[2 * i + 1]);
        int j = (i + 1) % 4;
        side = std::max(side, (float)hypot(c[2 * j] - c[2 * i], c[2 * j + 1] - c[2 * i + 1]));
    }
    float m = std::max(0.4f * side, 48.f);
    int W = (w / sc) * sc, H = (h / sc) * sc;
    Box b;
    b.x0 = std::max(0, (int)floorf((minx - m) / sc) * sc);
    b.y0 = std::max(0, (int)floorf((miny - m) / sc) * sc);
    b.x1 = std::min(W, (int)ceilf((maxx + m) / sc) * sc);
    b.y1 = std::min(H, (int)ceilf((maxy + m) / sc) * sc);
    return b;
}

/// Gộp các vùng chồng lên nhau (để không dò một chỗ hai lần). Trả số vùng còn lại.
inline int mergeBoxes(Box* b, int n)
{
    bool changed = true;
    while (changed)
    {
        changed = false;
        for (int i = 0; i < n && !changed; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (b[i].x0 >= b[j].x1 || b[j].x0 >= b[i].x1 || b[i].y0 >= b[j].y1 || b[j].y0 >= b[i].y1) continue;
                b[i] = { std::min(b[i].x0, b[j].x0), std::min(b[i].y0, b[j].y0), std::max(b[i].x1, b[j].x1), std::max(b[i].y1, b[j].y1) };
                b[j] = b[--n];
                changed = true;
                break;
            }
    }
    return n;
}

/// Như detect() nhưng chỉ dò trong các vùng boxes (đã gộp, tọa độ bội của scaleFor(w)).
/// Nhanh hơn nhiều khi các thẻ chỉ chiếm một phần nhỏ khung hình; marker mới ngoài vùng sẽ không thấy.
inline int detectInBoxes(const uint8_t* gray, int w, int h, int stride, const Intrinsics& K, double markerSize,
                         const Box* boxes, int nb, Marker* out, int maxOut, const Params& prm = Params())
{
    using namespace detail;
    Stats& st = lastStats();
    st = Stats();
    std::vector<Marker> found;
    std::vector<double> perims;
    int sc = scaleFor(w);
    for (int i = 0; i < nb; i++)
        scanRegion(gray, w, h, stride, boxes[i].x0, boxes[i].y0, boxes[i].x1, boxes[i].y1, sc, prm, found, perims, st);
    return posePass(found, K, markerSize, out, maxOut, prm, st);
}

} // namespace aruco
