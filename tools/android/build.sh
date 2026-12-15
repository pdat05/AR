#!/usr/bin/env bash
# Biên dịch bộ dò ArUco cho Android arm64 bằng NDK đi kèm Unity. Chạy từ Git Bash: tools/android/build.sh
set -euo pipefail
cd "$(dirname "$0")/../.."
NDK="${ANDROID_NDK:-/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer/NDK}"
CXX=$(ls "$NDK"/toolchains/llvm/prebuilt/*/bin/clang++* | head -1)
FLAGS=(--target=aarch64-linux-android29 -O2 -std=c++17 -static-libstdc++ -Wl,-z,max-page-size=16384 -I Assets/Plugins/iOS)
"$CXX" "${FLAGS[@]}" -shared -fPIC -fvisibility=hidden tools/android/aruco_android.cpp -o Assets/Plugins/Android/libs/arm64-v8a/libaruco.so
if [ $# -gt 0 ]; then "$CXX" "${FLAGS[@]}" tools/aruco_test.cpp -o "$1"; fi   # chương trình đo chạy qua adb
