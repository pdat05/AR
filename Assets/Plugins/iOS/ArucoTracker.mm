// Cầu nối Unity ↔ bộ dò ArUco (ArucoCore.h). Unity gửi khung hình camera Vuforia (RGB hoặc xám)
// kèm thông số trong của camera; bộ dò chạy ở luồng nền, Unity đọc kết quả mới nhất kèm số khung hình đã gửi
// (để ghép đúng vị trí camera lúc chụp).
//
// Mỗi marker trả về kFloatsPerMarker số:
//   [0] id, [1] số bit sai, [2..9] 4 góc (px, TL TR BR BL),
//   [10..18] R nghiệm A (hàng trước), [19..21] t nghiệm A (m), [22] sai số chiếu lại A (px),
//   [23..31] R nghiệm B, [32..34] t nghiệm B, [35] sai số B.
// Hệ trục camera theo OpenCV (x phải, y xuống, z ra trước, trên ảnh cảm biến chưa xoay);
// hệ marker: X phải, Y lên (về phía mép trên thẻ), Z hướng ra khỏi mặt thẻ.
#import <Foundation/Foundation.h>
#include <dispatch/dispatch.h>
#include <mach/mach_time.h>
#include <mutex>
#include <vector>
#include <cstring>
#include <cstdio>
#include <string>
#include "ArucoCore.h"

static const int kMaxMarkers = 32;
static const int kFloatsPerMarker = 36;

static dispatch_queue_t sQueue;
static std::mutex sMutex;
static volatile int sBusy = 0;
static float sResult[kMaxMarkers * kFloatsPerMarker];
static int sCount = 0, sTag = -1;
static float sMs = 0;
static std::vector<uint8_t> sRaw, sGray;
static int sQuads = 0, sDecoded = 0;
static std::string sDumpPath;   // khác rỗng: lần dò kế tiếp ghi ảnh xám ra file PGM (chẩn đoán)

// Theo dõi marker qua các khung hình (chọn quét toàn ảnh hay quét vùng, tìm lại marker bị hụt): xem aruco::Tracker.
// Chỉ được đọc/ghi khi luồng nền rảnh (sBusy = 0) hoặc từ chính luồng nền.
static aruco::Tracker sTracker;
static int sFullCount = 0, sRoiCount = 0;
static double sFullMs = 0, sRoiMs = 0;

static double NowMs()
{
    static mach_timebase_info_data_t tb;
    if (tb.denom == 0) mach_timebase_info(&tb);
    return (double)mach_absolute_time() * tb.numer / tb.denom / 1e6;
}

extern "C" int Aruco_IsBusy(void) { return sBusy; }

// channels: 3 = RGB888, 4 = RGBA8888, 1 = ảnh xám. tag: số khung hình phía Unity, trả lại nguyên vẹn.
extern "C" int Aruco_Submit(const uint8_t* pixels, int width, int height, int stride, int channels,
                            float fx, float fy, float cx, float cy, float markerSize, int tag)
{
    if (pixels == nullptr || width <= 0 || height <= 0 || stride < width * channels) return 0;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ sQueue = dispatch_queue_create("molecule.aruco", DISPATCH_QUEUE_SERIAL); });
    if (sBusy) return 0;
    // Chưa thấy thẻ nào: quét toàn ảnh cách một khung (thẻ mới vẫn được bắt trong ~70 ms) để máy đỡ nóng.
    static bool sIdleSkip = false;
    if (sTracker.idle() && (sIdleSkip = !sIdleSkip)) return 0;
    sBusy = 1;
    double tSubmit = NowMs();
    // Chọn quét toàn ảnh hay chỉ quanh các marker vừa thấy (luồng nền đang rảnh nên gọi được).
    bool full = sTracker.plan(width, height);
    int rowLo = 0, rowHi = height;
    if (!full)
    {
        rowLo = height; rowHi = 0;
        for (auto& b : sTracker.boxes) { rowLo = std::min(rowLo, b.y0); rowHi = std::max(rowHi, b.y1); }
    }
    // Chép khung hình ngay (bộ đệm của Vuforia chỉ hợp lệ trong khung hình này), xử lý ở luồng nền.
    // Khi chỉ dò vùng thì chỉ chép các hàng ảnh các vùng cần.
    size_t bytes = (size_t)stride * height;
    if (sRaw.size() < bytes) sRaw.resize(bytes);
    if (rowHi > rowLo) memcpy(sRaw.data() + (size_t)rowLo * stride, pixels + (size_t)rowLo * stride, (size_t)stride * (rowHi - rowLo));
    dispatch_async(sQueue, ^{
        double t0 = NowMs();
        const uint8_t* gray = sRaw.data();
        int gstride = stride;
        if (channels >= 3)
        {
            if (sGray.size() < (size_t)width * height) sGray.resize((size_t)width * height);
            auto toGray = [&](int y0, int y1, int x0, int x1)
            {
                for (int y = y0; y < y1; y++)
                {
                    const uint8_t* s = sRaw.data() + (size_t)y * stride + (size_t)x0 * channels;
                    uint8_t* d = sGray.data() + (size_t)y * width;
                    for (int x = x0; x < x1; x++, s += channels)
                        d[x] = (uint8_t)((77 * s[0] + 150 * s[1] + 29 * s[2]) >> 8);
                }
            };
            if (full) toGray(0, height, 0, width);
            else for (auto& b : sTracker.boxes) toGray(b.y0, b.y1, b.x0, b.x1);
            gray = sGray.data();
            gstride = width;
        }
        aruco::Intrinsics K{ fx, fy, cx, cy };
        aruco::Marker found[kMaxMarkers];
        int n = sTracker.scan(gray, gstride, K, markerSize, full, found, kMaxMarkers);
        std::string dump;
        { std::lock_guard<std::mutex> lk(sMutex); dump.swap(sDumpPath); }
        if (!dump.empty())
        {
            if (FILE* f = fopen(dump.c_str(), "wb"))
            {
                fprintf(f, "P5\n%d %d\n255\n", width, height);
                for (int y = 0; y < height; y++) fwrite(gray + (size_t)y * gstride, 1, width, f);
                fclose(f);
            }
        }
        float out[kMaxMarkers * kFloatsPerMarker];
        for (int i = 0; i < n; i++)
        {
            float* o = out + i * kFloatsPerMarker;
            const aruco::Marker& m = found[i];
            o[0] = (float)m.id; o[1] = (float)m.hamming;
            for (int k = 0; k < 8; k++) o[2 + k] = m.c[k];
            for (int k = 0; k < 9; k++) o[10 + k] = (float)m.a.R[k];
            for (int k = 0; k < 3; k++) o[19 + k] = (float)m.a.t[k];
            o[22] = (float)m.a.err;
            for (int k = 0; k < 9; k++) o[23 + k] = (float)m.b.R[k];
            for (int k = 0; k < 3; k++) o[32 + k] = (float)m.b.t[k];
            o[35] = (float)m.b.err;
        }
        {
            std::lock_guard<std::mutex> lk(sMutex);
            memcpy(sResult, out, sizeof(float) * n * kFloatsPerMarker);
            sCount = n;
            sTag = tag;
            sQuads = aruco::lastStats().quads;
            sDecoded = aruco::lastStats().decoded;
            sMs = (float)(NowMs() - t0);
            double total = NowMs() - tSubmit;   // gồm cả chép ảnh và chờ hàng đợi
            if (full) { sFullCount++; sFullMs += total; } else { sRoiCount++; sRoiMs += total; }
        }
        sBusy = 0;
    });
    return 1;
}

// Chép kết quả mới nhất vào output (tối đa maxMarkers), trả về số marker. tag = -1 khi chưa có kết quả nào.
extern "C" int Aruco_Get(float* output, int maxMarkers, int* tag, float* ms)
{
    std::lock_guard<std::mutex> lk(sMutex);
    int n = sCount < maxMarkers ? sCount : maxMarkers;
    if (output != nullptr && n > 0) memcpy(output, sResult, sizeof(float) * n * kFloatsPerMarker);
    if (tag) *tag = sTag;
    if (ms) *ms = sMs;
    return n;
}

// Số tứ giác ứng viên và số mã đọc được ở lần dò gần nhất.
extern "C" void Aruco_Stats(int* quads, int* decoded)
{
    std::lock_guard<std::mutex> lk(sMutex);
    if (quads) *quads = sQuads;
    if (decoded) *decoded = sDecoded;
}

// Lần dò kế tiếp ghi ảnh xám (đúng ảnh đưa vào bộ dò) ra path dạng PGM.
extern "C" void Aruco_RequestDump(const char* path)
{
    std::lock_guard<std::mutex> lk(sMutex);
    sDumpPath = path ? path : "";
}

// Mức nóng của máy (NSProcessInfoThermalState): 0 bình thường, 1 hơi ấm, 2 nóng, 3 rất nóng.
extern "C" int Aruco_ThermalState()
{
    return (int)[[NSProcessInfo processInfo] thermalState];
}

// Số lần quét toàn ảnh / quét vùng và thời gian trung bình (ms) mỗi loại kể từ lần gọi trước; đọc xong thì đếm lại.
extern "C" void Aruco_ScanInfo(int* fullCount, int* roiCount, float* fullMs, float* roiMs)
{
    std::lock_guard<std::mutex> lk(sMutex);
    if (fullCount) *fullCount = sFullCount;
    if (roiCount) *roiCount = sRoiCount;
    if (fullMs) *fullMs = sFullCount ? (float)(sFullMs / sFullCount) : 0.f;
    if (roiMs) *roiMs = sRoiCount ? (float)(sRoiMs / sRoiCount) : 0.f;
    sFullCount = sRoiCount = 0;
    sFullMs = sRoiMs = 0;
}
