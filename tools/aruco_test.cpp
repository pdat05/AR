// Kiểm thử ArucoCore.h trên Mac: đọc ảnh PGM, in kết quả dạng JSON mỗi dòng một marker.
// Biên dịch: clang++ -O2 -std=c++17 -I Assets/Plugins/iOS tools/aruco_test.cpp -o /tmp/aruco_test
#include <cstdio>
#include <cstdlib>
#include <vector>
#include <chrono>
#include "ArucoCore.h"

int main(int argc, char** argv)
{
    if (argc < 7) { fprintf(stderr, "dùng: aruco_test ảnh.pgm fx fy cx cy cạnh_marker_m\n"); return 1; }
    FILE* f = fopen(argv[1], "rb");
    if (!f) return 1;
    int w, h, maxv;
    if (fscanf(f, "P5 %d %d %d", &w, &h, &maxv) != 3) return 1;
    fgetc(f);
    std::vector<uint8_t> img((size_t)w * h);
    fread(img.data(), 1, img.size(), f);
    fclose(f);
    aruco::Intrinsics K{ atof(argv[2]), atof(argv[3]), atof(argv[4]), atof(argv[5]) };
    aruco::Marker out[64];
    auto t0 = std::chrono::high_resolution_clock::now();
    int n = 0;
    const int reps = 5;
    for (int r = 0; r < reps; r++) n = aruco::detect(img.data(), w, h, w, K, atof(argv[6]), out, 64);
    double ms = std::chrono::duration<double, std::milli>(std::chrono::high_resolution_clock::now() - t0).count() / reps;
    printf("{\"ms\": %.2f, \"n\": %d}\n", ms, n);
    for (int i = 0; i < n; i++)
    {
        auto& m = out[i];
        printf("{\"id\": %d, \"c\": [", m.id);
        for (int k = 0; k < 8; k++) printf("%s%.3f", k ? ", " : "", m.c[k]);
        printf("], \"R\": [");
        for (int k = 0; k < 9; k++) printf("%s%.6f", k ? ", " : "", m.a.R[k]);
        printf("], \"t\": [%.6f, %.6f, %.6f], \"err\": %.4f, \"errB\": %.4f, \"Rb\": [", m.a.t[0], m.a.t[1], m.a.t[2], m.a.err, m.b.err);
        for (int k = 0; k < 9; k++) printf("%s%.6f", k ? ", " : "", m.b.R[k]);
        printf("], \"ham\": %d}\n", m.hamming);
    }
    return 0;
}
