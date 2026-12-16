// Cầu nối Unity ↔ bộ dò ArUco cho Android: cùng hàm và cùng định dạng kết quả với Assets/Plugins/iOS/ArucoTracker.mm,
// chỉ thay hàng đợi GCD bằng std::thread và mach_absolute_time bằng std::chrono.
// Biên dịch: tools/android/build.sh → Assets/Plugins/Android/libs/arm64-v8a/libaruco.so
#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstdint>
#include <cstring>
#include <mutex>
#include <thread>
#include <vector>
#include "ArucoCore.h"

#define API extern "C" __attribute__((visibility("default")))

static const int kMaxMarkers = 32;
static const int kFloatsPerMarker = 36;   // bố cục: xem đầu file ArucoTracker.mm

struct Job { int width, height, stride, channels, tag; float fx, fy, cx, cy, markerSize; };

static std::mutex sJobMutex, sMutex;
static std::condition_variable sJobReady;
static bool sHasJob = false;
static Job sJob;
static std::atomic<int> sBusy{0};
static float sResult[kMaxMarkers * kFloatsPerMarker];
static int sCount = 0, sTag = -1, sQuads = 0, sDecoded = 0;
static float sMs = 0;
static std::vector<uint8_t> sRaw, sGray;

static void Process(const Job& j)
{
    auto t0 = std::chrono::steady_clock::now();
    const uint8_t* gray = sRaw.data();
    int gstride = j.stride;
    if (j.channels >= 3)
    {
        sGray.resize((size_t)j.width * j.height);
        for (int y = 0; y < j.height; y++)
        {
            const uint8_t* s = sRaw.data() + (size_t)y * j.stride;
            uint8_t* d = sGray.data() + (size_t)y * j.width;
            for (int x = 0; x < j.width; x++, s += j.channels)
                d[x] = (uint8_t)((77 * s[0] + 150 * s[1] + 29 * s[2]) >> 8);
        }
        gray = sGray.data();
        gstride = j.width;
    }
    aruco::Intrinsics K{ j.fx, j.fy, j.cx, j.cy };
    aruco::Marker found[kMaxMarkers];
    int n = aruco::detect(gray, j.width, j.height, gstride, K, j.markerSize, found, kMaxMarkers);
    float out[kMaxMarkers * kFloatsPerMarker];
    for (int i = 0; i < n; i++)
    {
        float* o = out + i * kFloatsPerMarker;
        const aruco::Marker& m = found[i];
        o[0] = (float)m.id; o[1] = (float)m.hamming;
        for (int k = 0; k < 8; k++) o[2 + k] = m.c[k];
        for (int k = 0; k < 9; k++) { o[10 + k] = (float)m.a.R[k]; o[23 + k] = (float)m.b.R[k]; }
        for (int k = 0; k < 3; k++) { o[19 + k] = (float)m.a.t[k]; o[32 + k] = (float)m.b.t[k]; }
        o[22] = (float)m.a.err; o[35] = (float)m.b.err;
    }
    std::lock_guard<std::mutex> lk(sMutex);
    memcpy(sResult, out, sizeof(float) * n * kFloatsPerMarker);
    sCount = n; sTag = j.tag;
    sQuads = aruco::lastStats().quads; sDecoded = aruco::lastStats().decoded;
    sMs = std::chrono::duration<float, std::milli>(std::chrono::steady_clock::now() - t0).count();
}

static void Worker()
{
    for (;;)
    {
        Job j;
        {
            std::unique_lock<std::mutex> lk(sJobMutex);
            sJobReady.wait(lk, [] { return sHasJob; });
            j = sJob; sHasJob = false;
        }
        Process(j);
        sBusy = 0;
    }
}

API int Aruco_IsBusy() { return sBusy; }

API int Aruco_Submit(const uint8_t* pixels, int width, int height, int stride, int channels,
                     float fx, float fy, float cx, float cy, float markerSize, int tag)
{
    if (pixels == nullptr || width <= 0 || height <= 0 || stride < width * channels) return 0;
    if (sBusy.exchange(1)) return 0;
    static std::once_flag once;
    std::call_once(once, [] { std::thread(Worker).detach(); });
    // Chép khung hình ngay: bộ đệm của Vuforia chỉ hợp lệ trong lúc gọi.
    sRaw.assign(pixels, pixels + (size_t)stride * height);
    {
        std::lock_guard<std::mutex> lk(sJobMutex);
        sJob = Job{ width, height, stride, channels, tag, fx, fy, cx, cy, markerSize };
        sHasJob = true;
    }
    sJobReady.notify_one();
    return 1;
}

API int Aruco_Get(float* output, int maxMarkers, int* tag, float* ms)
{
    std::lock_guard<std::mutex> lk(sMutex);
    int n = sCount < maxMarkers ? sCount : maxMarkers;
    if (output != nullptr && n > 0) memcpy(output, sResult, sizeof(float) * n * kFloatsPerMarker);
    if (tag) *tag = sTag;
    if (ms) *ms = sMs;
    return n;
}

API void Aruco_Stats(int* quads, int* decoded)
{
    std::lock_guard<std::mutex> lk(sMutex);
    if (quads) *quads = sQuads;
    if (decoded) *decoded = sDecoded;
}
