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

// Dự phòng khi viền đen bị khuyết (góc in xước, lóa, ngón tay che một phần): lấy bao lồi của đường biên rồi bỏ dần
// cạnh ngắn bằng cách kéo dài hai cạnh kề cho tới khi còn 4 cạnh, nên góc bị khuyết được dựng lại từ hai cạnh của nó.
inline bool hullQuad(const std::vector<IPt>& c, P2 q[4])
{
    std::vector<IPt> p = c;
    std::sort(p.begin(), p.end(), [](const IPt& a, const IPt& b) { return a.x < b.x || (a.x == b.x && a.y < b.y); });
    int n = (int)p.size(), k = 0;
    if (n < 16) return false;
    std::vector<P2> h(2 * n);
    auto cross = [](const P2& o, double ax, double ay, const IPt& b) { return (ax - o.x) * (b.y - o.y) - (ay - o.y) * (b.x - o.x); };
    for (int i = 0; i < n; i++)
    {
        while (k >= 2 && cross(h[k - 2], h[k - 1].x, h[k - 1].y, p[i]) <= 0) k--;
        h[k++] = { (double)p[i].x, (double)p[i].y };
    }
    for (int i = n - 2, t = k + 1; i >= 0; i--)
    {
        while (k >= t && cross(h[k - 2], h[k - 1].x, h[k - 1].y, p[i]) <= 0) k--;
        h[k++] = { (double)p[i].x, (double)p[i].y };
    }
    h.resize(k - 1);
    if (h.size() < 4) return false;
    double area = 0;
    for (size_t i = 0; i < h.size(); i++) { const P2 &a = h[i], &b = h[(i + 1) % h.size()]; area += (a.x * b.y - b.x * a.y) * 0.5; }
    double added = 0;
    while (h.size() > 4)
    {
        // Bỏ cạnh (i, i+1): hai cạnh kề kéo dài gặp nhau ở x. Chọn cạnh làm diện tích tăng ít nhất.
        int m = (int)h.size(), bi = -1; double best = 1e18; P2 bx = { 0, 0 };
        for (int i = 0; i < m; i++)
        {
            const P2 &a = h[(i + m - 1) % m], &b = h[i], &d = h[(i + 1) % m], &e = h[(i + 2) % m];
            double ux = b.x - a.x, uy = b.y - a.y, vx = d.x - e.x, vy = d.y - e.y;
            double det = ux * vy - uy * vx;
            if (fabs(det) < 1e-9) continue;
            double t = ((d.x - b.x) * vy - (d.y - b.y) * vx) / det, s = ((d.x - b.x) * uy - (d.y - b.y) * ux) / det;
            if (t < 0 || s < 0) continue;            // hai cạnh kề không gặp nhau ở phía ngoài
            P2 x = { b.x + ux * t, b.y + uy * t };
            double add = fabs((d.x - b.x) * (x.y - b.y) - (d.y - b.y) * (x.x - b.x)) * 0.5;
            if (add < best) { best = add; bi = i; bx = x; }
        }
        if (bi < 0) return false;
        added += best;
        if (added > 0.12 * area) return false;       // phải thêm quá nhiều: không phải hình vuông bị khuyết góc
        h[bi] = bx;
        h.erase(h.begin() + (bi + 1) % m);
    }
    for (int i = 0; i < 4; i++) q[i] = h[i];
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

// Tách giấy trắng: 1 = sáng cỡ chỗ sáng nhất quanh đó (từ frac lần trở lên). Mực in bị đèn hắt sáng làm vùng đen của marker
// vỡ mảng, nhưng viền giấy trắng quanh marker vẫn liền; ngón tay giữ thẻ tối hơn giấy nên chỉ làm khuyết một góc của viền.
// Chỗ sáng nhất tính theo ô 8×8 rồi nở ra 2 ô mỗi phía.
inline void paperThreshold(const uint8_t* img, int w, int h, double frac, std::vector<uint8_t>& bin)
{
    const int B = 8, R = 2;
    int bw = (w + B - 1) / B, bh = (h + B - 1) / B;
    std::vector<uint8_t> top((size_t)bw * bh, 0), tmp((size_t)bw * bh, 0);
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            uint8_t& t = top[(size_t)(y / B) * bw + x / B];
            t = std::max(t, img[(size_t)y * w + x]);
        }
    for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
        {
            uint8_t m = 0;
            for (int k = std::max(0, x - R); k <= std::min(bw - 1, x + R); k++) m = std::max(m, top[(size_t)y * bw + k]);
            tmp[(size_t)y * bw + x] = m;
        }
    for (int x = 0; x < bw; x++)
        for (int y = 0; y < bh; y++)
        {
            uint8_t m = 0;
            for (int k = std::max(0, y - R); k <= std::min(bh - 1, y + R); k++) m = std::max(m, tmp[(size_t)k * bw + x]);
            top[(size_t)y * bw + x] = m;
        }
    // Quanh đó không có gì sáng cỡ tờ giấy (mặt bàn tối) thì bỏ qua.
    int brightest = 0;
    for (uint8_t t : top) brightest = std::max(brightest, (int)t);
    std::vector<uint8_t> lim(top.size());
    for (size_t i = 0; i < top.size(); i++) lim[i] = top[i] < brightest * 0.45 ? 255 : (uint8_t)(frac * top[i]);
    bin.assign((size_t)w * h, 0);
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            bin[(size_t)y * w + x] = img[(size_t)y * w + x] > lim[(size_t)(y / B) * bw + x / B] ? 1 : 0;
}

// Tìm các tứ giác ứng viên trên ảnh nhị phân (tọa độ ảnh nhỏ).
inline void findQuads(const std::vector<uint8_t>& bin, int w, int h, int minSide, std::vector<std::vector<P2>>& quads, std::vector<char>& strict)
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
            bool okq = approxQuad(contour, q), viaHull = false;
            if (!okq && std::min(bw, bh) >= 2 * minSide) okq = viaHull = hullQuad(contour, q);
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
            strict.push_back(viaHull ? 1 : 0);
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
    if (hi - lo < 40) return -1;   // chênh sáng tối quá ít: hoa văn trên mặt bàn, không phải marker in đen trắng
    // Ngưỡng giữa trước; mực bị đèn hắt sáng thì ô đen xám hẳn lên, thử ngưỡng gần màu giấy và đòi đọc đúng hoàn toàn.
    for (int attempt = 0; attempt < 2; attempt++)
    {
    double thr = lo + (hi - lo) * (attempt == 0 ? 0.5 : 0.72);
    int allowBorder = attempt == 0 ? 2 : 0, allowBits = attempt == 0 ? maxHamming : 0;
    int borderWhite = 0;
    for (int r = 0; r < 6; r++)
        for (int c = 0; c < 6; c++)
            if ((r == 0 || r == 5 || c == 0 || c == 5) && cell[r * 6 + c] > thr) borderWhite++;
    if (borderWhite > allowBorder) continue;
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
    if (bestD > allowBits) continue;
    P2 o[4]; for (int i = 0; i < 4; i++) o[i] = q[(i + bestS) % 4];
    for (int i = 0; i < 4; i++) q[i] = o[i];
    hamOut = bestD;
    return bestId;
    }
    return -1;
}

// Tinh chỉnh góc dưới pixel: dò cạnh đen→trắng theo pháp tuyến ra ngoài, khớp đường thẳng từng cạnh.
// Góc dời quá maxShift px thì giữ nguyên (cạnh vừa khớp là của vật khác).
inline void refineCorners(const uint8_t* img, int w, int h, int stride, P2 q[4], double maxShift = 5.0)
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
        if (hypot(p.x - q[i].x, p.y - q[i].y) < maxShift) out[i] = p;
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
    std::vector<char> strict;   // tứ giác dựng từ bao lồi: chỉ nhận khi đọc mã đúng hoàn toàn, không sửa bit
    std::vector<uint8_t> bin;
    int minSide = std::max(8, prm.minSidePx / sc);
    const int wins[2] = { 15, 41 };
    for (int wi = 0; wi < 2; wi++)
    {
        adaptiveThreshold(small.data(), sw, sh, integ, wins[wi], 7, bin);
        findQuads(bin, sw, sh, minSide, quads, strict);
    }
    // Tứ giác là cả tấm thẻ trắng: marker nằm giữa thẻ (cạnh 5 cm trên thẻ 6,6 cm).
    // Dò trên ảnh thu nhỏ thêm một nửa cho nhanh: chỉ cần vị trí thô, góc được tinh chỉnh ở ảnh gốc.
    int hw = sw / 2, hh = sh / 2;
    std::vector<uint8_t> half((size_t)hw * hh);
    for (int y = 0; y < hh; y++)
        for (int x = 0; x < hw; x++)
        {
            const uint8_t* p = small.data() + (size_t)(2 * y) * sw + 2 * x;
            half[(size_t)y * hw + x] = (uint8_t)((p[0] + p[1] + p[sw] + p[sw + 1] + 2) >> 2);
        }
    size_t firstCard = quads.size();
    paperThreshold(half.data(), hw, hh, 0.86, bin);
    findQuads(bin, hw, hh, std::max(16, minSide), quads, strict);
    for (size_t i = firstCard; i < quads.size(); i++)
    {
        strict[i] = 2;
        for (auto& p : quads[i]) p = { p.x * 2 + 0.5, p.y * 2 + 0.5 };
    }
    st.quads += (int)quads.size();
    // Ba lượt: tứ giác đủ 4 góc trước, rồi tứ giác dựng lại góc khuyết, rồi suy từ viền giấy; lượt sau chỉ cho marker chưa đọc được.
    std::vector<char> weak(found.size(), 0);
    for (int pass = 0; pass < 3; pass++)
    for (size_t qi = 0; qi < quads.size(); qi++)
    {
        if (strict[qi] != pass) continue;
        auto& qv = quads[qi];
        P2 q[4];
        for (int i = 0; i < 4; i++) q[i] = { x0 + qv[i].x * sc + (sc - 1) * 0.5, y0 + qv[i].y * sc + (sc - 1) * 0.5 };
        if (pass == 2)
        {
            const double m = 8.0 / 66.0;
            double src[8] = { 0, 0, 1, 0, 1, 1, 0, 1 }, dst[8], H[9];
            for (int i = 0; i < 4; i++) { dst[2 * i] = q[i].x; dst[2 * i + 1] = q[i].y; }
            if (!homography4(src, dst, H)) continue;
            q[0] = applyH(H, m, m); q[1] = applyH(H, 1 - m, m); q[2] = applyH(H, 1 - m, 1 - m); q[3] = applyH(H, m, 1 - m);
            double loose = std::max(5.0, 0.06 * hypot(q[1].x - q[0].x, q[1].y - q[0].y));
            for (int k = 0; k < 2; k++) refineCorners(gray, w, h, stride, q, loose);
        }
        int ham = 0;
        int id = decode(gray, w, h, stride, q, strict[qi] ? 0 : prm.maxHamming, ham);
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
        if (dup >= 0)
        {
            if (per > perims[dup] && weak[dup] == pass) { found[dup] = m; perims[dup] = per; }
            continue;
        }
        found.push_back(m); perims.push_back(per); weak.push_back((char)pass);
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
/// (vx, vy): marker đã dời bao nhiêu px giữa hai lần dò trước; vùng kéo dài thêm 1,5 lần đoạn đó theo hướng chạy.
inline Box trackBox(const float c[8], int w, int h, int sc, float vx = 0, float vy = 0)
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
    minx += std::min(0.f, 1.5f * vx); maxx += std::max(0.f, 1.5f * vx);
    miny += std::min(0.f, 1.5f * vy); maxy += std::max(0.f, 1.5f * vy);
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

/// Tìm lại một marker vừa thấy (đúng id, góc cũ c) mà bước dò tứ giác bị trượt: mực bị đèn hắt sáng, ngón tay chạm sát góc
/// làm đường viền không còn khép kín. Trượt hoa văn 8×8 ô (marker và một ô giấy trắng quanh nó) của đúng marker đó quanh chỗ cũ,
/// chọn chỗ có tương quan cao nhất, tinh chỉnh góc theo cạnh rồi đọc lại mã; chỉ nhận khi đọc đúng hoàn toàn.
/// Chỉ dùng điểm ảnh trong vùng box.
inline bool matchMarker(const uint8_t* gray, int w, int h, int stride, const float c[8], int id, const Box& box,
                        const Params& prm, Marker& out)
{
    using namespace detail;
    double side = 0, mx = 0, my = 0;
    for (int i = 0; i < 4; i++)
    {
        int j = (i + 1) % 4;
        side += 0.25 * hypot(c[2 * j] - c[2 * i], c[2 * j + 1] - c[2 * i + 1]);
        mx += 0.25 * c[2 * i]; my += 0.25 * c[2 * i + 1];
    }
    if (side < prm.minSidePx) return false;
    // Ảnh thu nhỏ sao cho một ô marker còn khoảng 3 điểm ảnh.
    int f = std::max(1, (int)(side / 18));
    int sw = (box.x1 - box.x0) / f, sh = (box.y1 - box.y0) / f;
    if (sw < 16 || sh < 16) return false;
    std::vector<float> im((size_t)sw * sh);
    for (int y = 0; y < sh; y++)
        for (int x = 0; x < sw; x++)
        {
            int s = 0;
            for (int a = 0; a < f; a++)
            {
                const uint8_t* p = gray + (size_t)(box.y0 + y * f + a) * stride + box.x0 + x * f;
                for (int b = 0; b < f; b++) s += p[b];
            }
            im[(size_t)y * sw + x] = (float)s / (f * f);
        }
    // Hoa văn: 2×2 điểm mỗi ô, trung bình 0.
    const int N = 16, M = N * N;
    float pat[M]; double px[M], py[M], mean = 0;
    double src[8] = { 0, 0, 6, 0, 6, 6, 0, 6 }, dst[8], H[9];
    for (int i = 0; i < 8; i++) dst[i] = c[i];
    if (!homography4(src, dst, H)) return false;
    for (int r = 0; r < N; r++)
        for (int k = 0; k < N; k++)
        {
            int cr = r / 2 - 1, cc = k / 2 - 1;
            bool paper = cr < 0 || cr > 5 || cc < 0 || cc > 5;
            bool inner = cr >= 1 && cr <= 4 && cc >= 1 && cc <= 4;
            pat[r * N + k] = paper || (inner && ((kArucoDict4x4[id] >> (15 - ((cr - 1) * 4 + cc - 1))) & 1)) ? 1.f : 0.f;
            mean += pat[r * N + k];
            P2 q = applyH(H, k * 0.5 - 0.75, r * 0.5 - 0.75);
            px[r * N + k] = q.x - mx; py[r * N + k] = q.y - my;
        }
    mean /= M;
    float pn = 0;
    for (int i = 0; i < M; i++) { pat[i] -= (float)mean; pn += pat[i] * pat[i]; }
    // Tương quan chuẩn hoá tại tâm (ux, uy) (ảnh nhỏ), xoay ang, phóng z; stepK: dùng 1 trong stepK điểm.
    auto score = [&](const double* ox, const double* oy, double ux, double uy) -> float
    {
        float s = 0, s2 = 0, sp = 0;
        for (int i = 0; i < M; i++)
        {
            int x = (int)(ux + ox[i] + 0.5), y = (int)(uy + oy[i] + 0.5);
            if (x < 0 || y < 0 || x >= sw || y >= sh) return -1;
            float v = im[(size_t)y * sw + x];
            s += v; s2 += v * v; sp += v * pat[i];
        }
        float var = s2 - s * s / M;
        return var < M * 60.f ? -1 : sp / sqrtf(var * pn);
    };
    double ox[M], oy[M];
    auto turn = [&](double ang, double z)
    {
        double co = cos(ang) * z / f, si = sin(ang) * z / f;
        for (int i = 0; i < M; i++) { ox[i] = co * px[i] - si * py[i]; oy[i] = si * px[i] + co * py[i]; }
    };
    double cx0 = (mx - box.x0) / f - 0.5, cy0 = (my - box.y0) / f - 0.5;
    double bx = cx0, by = cy0, ba = 0, bz = 1; float best = -1;
    const double coarse[5] = { 0, 0.14, -0.14, 0.28, -0.28 };
    for (double a : coarse)
    {
        turn(a, 1);
        for (double y = 0; y < sh; y += 2)
            for (double x = 0; x < sw; x += 2)
            {
                float v = score(ox, oy, x, y);
                if (v > best) { best = v; bx = x; by = y; ba = a; }
            }
    }
    if (best < 0.45f) return false;
    double st = 1, sa = 0.07, sz = 0.05;
    for (int it = 0; it < 4; it++, st *= 0.6, sa *= 0.6, sz *= 0.6)
        for (int pass = 0; pass < 2; pass++)
        {
            double x0 = bx, y0 = by, a0 = ba, z0 = bz;
            for (int ia = -1; ia <= 1; ia++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    turn(a0 + ia * sa, z0 + iz * sz);
                    for (int iy = -1; iy <= 1; iy++)
                        for (int ix = -1; ix <= 1; ix++)
                        {
                            float v = score(ox, oy, x0 + ix * st, y0 + iy * st);
                            if (v > best) { best = v; bx = x0 + ix * st; by = y0 + iy * st; ba = a0 + ia * sa; bz = z0 + iz * sz; }
                        }
                }
        }
    if (best < 0.7f) return false;
    P2 q[4];
    double co = cos(ba) * bz, si = sin(ba) * bz, nx = (bx + 0.5) * f + box.x0, ny = (by + 0.5) * f + box.y0;
    for (int i = 0; i < 4; i++)
    {
        double dx = c[2 * i] - mx, dy = c[2 * i + 1] - my;
        q[i] = { nx + co * dx - si * dy, ny + si * dx + co * dy };
    }
    for (int i = 0; i < 4; i++) if (q[i].x < box.x0 + 2 || q[i].y < box.y0 + 2 || q[i].x > box.x1 - 3 || q[i].y > box.y1 - 3) return false;
    for (int k = 0; k < 3; k++) refineCorners(gray, w, h, stride, q, k < 2 ? std::max(5.0, 0.06 * side) : 5.0);
    P2 d[4]; for (int i = 0; i < 4; i++) d[i] = q[i];
    int ham = 0;
    if (decode(gray, w, h, stride, d, 0, ham) != id || d[0].x != q[0].x || d[0].y != q[0].y) return false;
    out.id = id; out.hamming = 0;
    for (int i = 0; i < 4; i++)
    {
        out.c[2 * i] = (float)q[i].x; out.c[2 * i + 1] = (float)q[i].y;
        out.a.R[2 * i] = q[i].x; out.a.R[2 * i + 1] = q[i].y;   // posePass đọc góc thô ở đây
    }
    return true;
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

// ---------------- Theo dõi qua các khung hình ----------------

/// Dò quanh chỗ cũ: phần lớn khung hình chỉ dò trong vùng quanh các marker vừa thấy (nhanh gấp vài lần), cứ kFullEvery khung
/// (hoặc khi chưa thấy marker nào, hoặc vừa hụt marker) mới quét toàn ảnh. Marker bị hụt được tìm lại theo hoa văn (matchMarker).
/// Marker mất quá kTrackAge lần dò thì bỏ. plan() và scan() phải gọi lần lượt, không chồng nhau.
class Tracker
{
public:
    static const int kFullEvery = 8, kTrackAge = 10;
    static const int kMissFull = 2;   // vừa hụt marker thì quét toàn ảnh trong chừng này lần dò kế tiếp

    std::vector<Box> boxes;           // vùng cần ảnh ở lần dò này (rỗng khi quét toàn ảnh)

    bool idle() const { return _tracks.empty(); }

    /// Chọn cách dò cho khung hình tới. Trả true nếu quét toàn ảnh, false nếu chỉ dò trong boxes.
    bool plan(int w, int h)
    {
        bool full = _tracks.empty() || (_frame++ % kFullEvery) == 0;
        for (auto& t : _tracks) if (t.age > 0 && t.age <= kMissFull) full = true;
        boxes.clear();
        _w = w; _h = h;
        if (full) return true;
        int sc = detail::scaleFor(w);
        for (auto& t : _tracks) boxes.push_back(trackBox(t.c, w, h, sc, t.vx, t.vy));
        boxes.resize(mergeBoxes(boxes.data(), (int)boxes.size()));
        return false;
    }

    int scan(const uint8_t* gray, int stride, const Intrinsics& K, double markerSize, bool full, Marker* out, int maxOut,
             const Params& prm = Params())
    {
        int n = full ? detect(gray, _w, _h, stride, K, markerSize, out, maxOut, prm)
                     : detectInBoxes(gray, _w, _h, stride, K, markerSize, boxes.data(), (int)boxes.size(), out, maxOut, prm);
        int sc = detail::scaleFor(_w);
        std::vector<Marker> again;
        for (auto& t : _tracks)
        {
            bool seen = false;
            for (int i = 0; i < n; i++) if (out[i].id == t.id) seen = true;
            if (seen) continue;
            // Mất càng lâu thì thẻ có thể đã đi càng xa: vùng tìm nới dần theo số lần hụt.
            Box b = trackBox(t.c, _w, _h, sc, t.vx * (1 + t.age), t.vy * (1 + t.age));
            if (full) { int m = 40 * std::min(t.age, 4); b = { std::max(0, b.x0 - m), std::max(0, b.y0 - m), std::min(_w, b.x1 + m), std::min(_h, b.y1 + m) }; }
            else b = trackBox(t.c, _w, _h, sc, t.vx, t.vy);
            Marker m;
            if (matchMarker(gray, _w, _h, stride, t.c, t.id, b, prm, m)) again.push_back(m);
        }
        if (!again.empty())
        {
            Stats& st = lastStats();
            int posed = st.posed;
            int k = detail::posePass(again, K, markerSize, out + n, maxOut - n, prm, st);
            st.posed = posed + k;
            matched += k;
            n += k;
        }
        for (auto& t : _tracks) t.age++;
        for (int i = 0; i < n; i++)
        {
            Track* t = nullptr;
            for (auto& x : _tracks) if (x.id == out[i].id) t = &x;
            if (!t) { _tracks.push_back(Track{ out[i].id, {}, 0, 0, 0 }); t = &_tracks.back(); }
            else
            {
                float dx = 0, dy = 0;
                for (int k = 0; k < 4; k++) { dx += (out[i].c[2 * k] - t->c[2 * k]) * 0.25f; dy += (out[i].c[2 * k + 1] - t->c[2 * k + 1]) * 0.25f; }
                t->vx = dx / t->age; t->vy = dy / t->age;   // age ≥ 1: vừa tăng ở trên
            }
            memcpy(t->c, out[i].c, sizeof t->c);
            t->age = 0;
        }
        _tracks.erase(std::remove_if(_tracks.begin(), _tracks.end(), [](const Track& t) { return t.age > kTrackAge; }), _tracks.end());
        return n;
    }

    int matched = 0;   // số lần tìm lại được theo hoa văn (chẩn đoán)

    /// Bắt đầu theo dõi một marker từ góc cho trước (kiểm thử).
    void seed(int id, const float c[8]) { Track t{ id, {}, 0, 0, 0 }; memcpy(t.c, c, sizeof t.c); _tracks.push_back(t); }

private:
    struct Track { int id; float c[8]; int age; float vx, vy; };
    std::vector<Track> _tracks;
    int _frame = 0, _w = 0, _h = 0;
};

} // namespace aruco
