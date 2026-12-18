using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MoleculeAR.EditorTools
{
    /// <summary>
    /// Chỉ trong Editor trên Windows: Vuforia nạp UnityDriver.dll (driver webcam) chỉ bằng tên file, nên Windows
    /// không tìm trong thư mục gói Vuforia và báo "Vuforia driver library load error" (DRIVER_CONFIG_LOAD_ERROR)
    /// mỗi lần bấm Play. Thêm thư mục plugin Windows của gói vào PATH của tiến trình Unity để lần nạp đó tìm thấy file.
    /// Không ghi vào PATH của máy, không ảnh hưởng bản build.
    /// </summary>
    [InitializeOnLoad]
    static class VuforiaDriverPath
    {
        static VuforiaDriverPath()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.ptc.vuforia.engine");
            if (package == null) return;
            var dir = Path.GetFullPath(Path.Combine(package.resolvedPath, "Vuforia", "Plugins", "Windows", "x64"));
            if (!File.Exists(Path.Combine(dir, "UnityDriver.dll"))) return;
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var part in path.Split(';'))
                if (string.Equals(part.TrimEnd('\\', '/'), dir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return;
            Environment.SetEnvironmentVariable("PATH", dir + ";" + path);
        }
    }
}
