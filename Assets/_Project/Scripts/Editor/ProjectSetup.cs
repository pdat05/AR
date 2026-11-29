using System.IO;
using System.Linq;
using MoleculeAR.Core;
using MoleculeAR.Game;
using MoleculeAR.View;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MoleculeAR.EditorTools
{
    /// <summary>
    /// MoleculeAR ▸ Setup Project: tạo mesh, material, font TMP tiếng Việt, 8 prefab, 2 scene, cấu hình build.
    /// Chạy lại an toàn (ghi đè). Dùng được trong batchmode: -executeMethod MoleculeAR.EditorTools.ProjectSetup.RunBatch
    /// </summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/_Project";
        const string Res = Root + "/Resources";
        const string Prefabs = Root + "/Prefabs";
        const string Scenes = Root + "/Scenes";

        [MenuItem("MoleculeAR/Setup Project (tạo prefab, scene, cấu hình)", priority = 1)]
        public static void SetupAll()
        {
            ImportTmpEssentials();
            ConfigureTextures();
            CreateMeshes();
            CreateMaterials();
            CreateFonts();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            CreatePrefabs();
            CreateScenes();
            ConfigurePlayer();
            ConfigureVuforia();
            ConfigureCodeEditor();
            AssetDatabase.SaveAssets();
            ValidateData();
            Debug.Log("[Setup] Xong. Mở Assets/_Project/Scenes/Menu.unity rồi bấm Play.");
        }

        public static void RunBatch()
        {
            try
            {
                SetupAll();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ---------------- TMP ----------------

        static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            var candidates = new[]
            {
                "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage",
                "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage",
            };
            foreach (var c in candidates)
            {
                var full = Path.GetFullPath(c);
                if (!File.Exists(full)) continue;
                // Tự giải nén gói (.unitypackage = tar.gz) cho chạy được cả ở chế độ batch:
                // AssetDatabase.ImportPackage chạy bất đồng bộ nên batch kết thúc trước khi nhập xong.
                int n = ExtractUnityPackage(full);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[Setup] Đã nhập TMP Essential Resources ({n} file)");
                return;
            }
            Debug.LogWarning("[Setup] Không tìm thấy TMP Essential Resources; hãy dùng Window ▸ TextMeshPro ▸ Import TMP Essential Resources");
        }

        /// <summary>Giải nén .unitypackage: mỗi thư mục GUID có "pathname", "asset", "asset.meta".</summary>
        static int ExtractUnityPackage(string path)
        {
            var entries = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, byte[]>>();
            using (var fs = File.OpenRead(path))
            using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                string longName = null;
                while (ReadFull(gz, header, 512) == 512)
                {
                    if (header.All(b => b == 0)) break;
                    string name = System.Text.Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                    string prefix = System.Text.Encoding.UTF8.GetString(header, 345, 155).TrimEnd('\0');
                    if (prefix.Length > 0) name = prefix + "/" + name;
                    string sizeStr = System.Text.Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' ');
                    long size = sizeStr.Length > 0 ? System.Convert.ToInt64(sizeStr, 8) : 0;
                    char type = (char)header[156];
                    var data = new byte[size];
                    ReadFull(gz, data, (int)size);
                    int pad = (int)((512 - size % 512) % 512);
                    if (pad > 0) ReadFull(gz, new byte[pad], pad);
                    if (type == 'L') { longName = System.Text.Encoding.UTF8.GetString(data).TrimEnd('\0'); continue; }
                    if (longName != null) { name = longName; longName = null; }
                    if (type != '0' && type != '\0') continue;
                    var parts = name.Replace("./", "").Trim('/').Split('/');
                    if (parts.Length != 2) continue;
                    if (!entries.TryGetValue(parts[0], out var d)) entries[parts[0]] = d = new System.Collections.Generic.Dictionary<string, byte[]>();
                    d[parts[1]] = data;
                }
            }
            int count = 0;
            foreach (var d in entries.Values)
            {
                if (!d.TryGetValue("pathname", out var pn) || !d.TryGetValue("asset", out var asset)) continue;
                var target = System.Text.Encoding.UTF8.GetString(pn).Split('\n')[0].Trim();
                if (!target.StartsWith("Assets/")) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, asset);
                if (d.TryGetValue("asset.meta", out var meta)) File.WriteAllBytes(target + ".meta", meta);
                count++;
            }
            return count;
        }

        static int ReadFull(Stream s, byte[] buf, int n)
        {
            int got = 0;
            while (got < n) { int r = s.Read(buf, got, n - got); if (r <= 0) break; got += r; }
            return got;
        }

        const string ExtraChars = "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúýĂăĐđĨĩŨũƠơƯưẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặẸẹẺẻẼẽẾếỀềỂểỄễỆệỈỉỊịỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợỤụỦủỨứỪừỬửỮữỰựỲỳỴỵỶỷỸỹ₀₁₂₃₄₅₆₇₈₉⁰¹²³⁴⁵⁶⁷⁸⁹⁺⁻σπδχΔ–→·×…";

        static TMP_FontAsset MakeFont(string name, TMP_FontAsset fallback)
        {
            var fontPath = $"{Res}/Fonts/{name}.ttf";
            var assetPath = $"{Res}/Fonts/{name} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) { Debug.LogWarning("[Setup] Thiếu " + fontPath); return null; }
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            asset.name = name + " SDF";
            AssetDatabase.CreateAsset(asset, assetPath);
            // Lưu atlas và material làm sub-asset để font dùng được khi build.
            foreach (var tex in asset.atlasTextures) { if (tex != null) { tex.name = name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, asset); } }
            if (asset.material != null) { asset.material.name = name + " Material"; AssetDatabase.AddObjectToAsset(asset.material, asset); }
            if (fallback != null) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            asset.TryAddCharacters(ExtraChars);
            EditorUtility.SetDirty(asset);
            Debug.Log("[Setup] Tạo font " + assetPath);
            return asset;
        }

        static void CreateFonts()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") == null)
            {
                Debug.LogWarning("[Setup] Chưa có TMP Settings; chạy Window ▸ TextMeshPro ▸ Import TMP Essential Resources rồi chạy lại.");
                return;
            }
            // Noto Sans làm font dự phòng cho ⁺ ⁻ σ π δ χ (Nunito không có).
            var notoR = MakeFont("NotoSans-Regular", null);
            var notoB = MakeFont("NotoSans-Bold", null);
            var regular = MakeFont("Nunito-Regular", notoR);
            MakeFont("Nunito-Bold", notoB);
            MakeFont("Nunito-Black", notoB);
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings != null && regular != null)
            {
                var so = new SerializedObject(settings);
                var p = so.FindProperty("m_defaultFontAsset");
                if (p != null) { p.objectReferenceValue = regular; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        // ---------------- Texture ----------------

        static void ConfigureTextures()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{Res}/Cards" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                // Vuforia instant image target cần ảnh đọc được, không nén.
                if (imp.isReadable && imp.textureCompression == TextureImporterCompression.Uncompressed) continue;
                imp.textureType = TextureImporterType.Default;
                imp.isReadable = true;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{Res}/Icons" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp.textureType == TextureImporterType.Sprite) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{Res}/Lewis" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp.textureType == TextureImporterType.Sprite) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
        }

        // ---------------- Mesh và material ----------------

        static void Ensure(string dir)
        {
            if (!AssetDatabase.IsValidFolder(dir))
            {
                var parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                Ensure(parent);
                AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
            }
        }

        static void CreateMeshes()
        {
            Ensure($"{Res}/Meshes");
            Save(MeshLibrary.BuildIcosphere(2), "AtomSphere");
            Save(MeshLibrary.BuildCylinder(12), "BondCylinder");
            Save(MeshLibrary.BuildCone(12), "ArrowCone");
            Save(MeshLibrary.BuildTorus(1f, 0.015f, 64, 6), "ShellRing");

            void Save(Mesh m, string name)
            {
                var path = $"{Res}/Meshes/{name}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) return;
                m.name = name;
                AssetDatabase.CreateAsset(m, path);
            }
        }

        static void CreateMaterials()
        {
            Ensure($"{Res}/Materials");
            Make("AtomOpaque", "Universal Render Pipeline/Lit", false, m => MaterialLibrary.Beautify(m, "Universal Render Pipeline/Lit"));
            Make("AtomFade", "Universal Render Pipeline/Lit", true, m => MaterialLibrary.Beautify(m, "Universal Render Pipeline/Lit"));
            Make("Unlit", "Universal Render Pipeline/Unlit", false, null);
            Make("ElectronGlow", "Universal Render Pipeline/Unlit", true, null);
            Make("CardFace", "Universal Render Pipeline/Unlit", false, null);

            void Make(string name, string shader, bool transparent, System.Action<Material> extra)
            {
                var path = $"{Res}/Materials/{name}.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
                var s = Shader.Find(shader);
                if (s == null) { Debug.LogError("[Setup] Không có shader " + shader); return; }
                var m = new Material(s) { name = name, enableInstancing = true };
                if (transparent) MaterialLibrary.MakeTransparent(m);
                extra?.Invoke(m);
                AssetDatabase.CreateAsset(m, path);
            }
        }

        // ---------------- Prefab ----------------

        static void CreatePrefabs()
        {
            Ensure(Prefabs);
            SavePrefab(AtomView.Create().gameObject, "Atom");
            SavePrefab(BondView.Create().gameObject, "Bond");
            SavePrefab(ElectronDot.Create().gameObject, "ElectronDot");
            SavePrefab(ShellRing.Create().gameObject, "ShellRing");
            SavePrefab(DativeArrow.Create().gameObject, "DativeArrow");
            SavePrefab(ChargeLabel.Create().gameObject, "ChargeLabel");
            SavePrefab(HBondDash.Create().gameObject, "HBondDash");
            SavePrefab(CardHighlight.Create().gameObject, "CardHighlight");
        }

        static void SavePrefab(GameObject go, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{name}.prefab");
            Object.DestroyImmediate(go);
        }

        static T LoadPrefab<T>(string name) where T : Component
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/{name}.prefab");
            return go != null ? go.GetComponent<T>() : null;
        }

        // ---------------- Scene ----------------

        static void CreateScenes()
        {
            Ensure(Scenes);

            // Menu
            var menu = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Menu").AddComponent<MenuController>();
            EditorSceneManager.SaveScene(menu, $"{Scenes}/Menu.unity");

            // ARMain
            var ar = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var factory = new GameObject("ViewFactory").AddComponent<ViewFactory>();
            factory.AtomPrefab = LoadPrefab<AtomView>("Atom");
            factory.BondPrefab = LoadPrefab<BondView>("Bond");
            factory.ElectronDotPrefab = LoadPrefab<ElectronDot>("ElectronDot");
            factory.ShellRingPrefab = LoadPrefab<ShellRing>("ShellRing");
            factory.DativeArrowPrefab = LoadPrefab<DativeArrow>("DativeArrow");
            factory.ChargeLabelPrefab = LoadPrefab<ChargeLabel>("ChargeLabel");
            factory.HBondDashPrefab = LoadPrefab<HBondDash>("HBondDash");
            factory.CardHighlightPrefab = LoadPrefab<CardHighlight>("CardHighlight");
            new GameObject("CardRegistry").AddComponent<MoleculeAR.AR.CardRegistry>();
            new GameObject("GameModeManager").AddComponent<GameModeManager>();
#if VUFORIA_ENGINE
            var cam = Camera.main;
            if (cam != null)
            {
                // Nền đặc thay Skybox: Skybox của URP vẽ đè lên hình webcam.
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.nearClipPlane = 0.02f;
                cam.farClipPlane = 50f;
            }
            if (cam != null && cam.GetComponent<Vuforia.VuforiaBehaviour>() == null)
            {
                cam.gameObject.AddComponent<Vuforia.VuforiaBehaviour>();
                cam.gameObject.AddComponent<DefaultInitializationErrorHandler>(); // lớp của Vuforia, không có namespace
            }
#endif
            var light = Object.FindAnyObjectByType<Light>();
            if (light != null) light.transform.rotation = Quaternion.Euler(55, -30, 0);
            EditorSceneManager.SaveScene(ar, $"{Scenes}/ARMain.unity");

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{Scenes}/Menu.unity", true),
                new EditorBuildSettingsScene($"{Scenes}/ARMain.unity", true),
            };
            EditorSceneManager.OpenScene($"{Scenes}/Menu.unity");
        }

        // ---------------- Player settings (mục 7.1) ----------------

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Nhom PDM";
            PlayerSettings.productName = "AR Molecule Builder";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "vn.edu.pdm.armolecule");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "vn.edu.pdm.armolecule");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.iOS.cameraUsageDescription = "App dùng camera để nhận thẻ nguyên tử và hiển thị mô hình 3D.";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            Debug.Log("[Setup] Đã cấu hình Android API 29+, IL2CPP ARM64; iOS 16.0, Camera Usage Description");
        }

        // ---------------- Vuforia ----------------

        /// <summary>
        /// Đặt license key (đọc từ file vuforia_license.txt ở thư mục gốc project, đã .gitignore)
        /// và số Image Target theo dõi cùng lúc = 5 (A-301).
        /// </summary>
        [MenuItem("MoleculeAR/Cấu hình Vuforia (license key, 5 thẻ cùng lúc)", priority = 10)]
        public static void ConfigureVuforia()
        {
#if VUFORIA_ENGINE
            var config = Vuforia.VuforiaConfiguration.Instance;
            var keyFile = Path.GetFullPath("vuforia_license.txt");
            if (File.Exists(keyFile))
            {
                var key = File.ReadAllText(keyFile).Trim();
                if (key.Length > 0) config.Vuforia.LicenseKey = key;
                Debug.Log("[Vuforia] Đã nạp license key từ vuforia_license.txt");
            }
            else if (string.IsNullOrEmpty(config.Vuforia.LicenseKey))
            {
                Debug.LogWarning("[Vuforia] Chưa có license key. Lấy Basic key miễn phí tại developer.vuforia.com ▸ Plan & Licenses, " +
                                 "dán vào file vuforia_license.txt ở thư mục gốc project rồi chạy lại menu này.");
            }
            config.Vuforia.MaxSimultaneousImageTargets = CardCatalog.MaxSimultaneous;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log("[Vuforia] Theo dõi tối đa " + CardCatalog.MaxSimultaneous + " thẻ cùng lúc");
#else
            Debug.LogWarning("[Vuforia] Chưa cài gói Vuforia (com.ptc.vuforia.engine).");
#endif
        }

        // ---------------- Sửa code bằng VS Code, xem ngay bằng Play ----------------

        /// <summary>
        /// Đặt VS Code làm trình sửa code (nếu có trên máy) và cho Unity tự dừng Play rồi biên dịch lại khi lưu code.
        /// Đây là thiết lập của người dùng trên máy này (EditorPrefs), không lưu vào repo.
        /// </summary>
        [MenuItem("MoleculeAR/Dùng VS Code để sửa code", priority = 35)]
        public static void ConfigureCodeEditor()
        {
            var local = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
            var candidates = new[]
            {
                Path.Combine(local, "Programs", "Microsoft VS Code", "Code.exe"),
                @"C:\Program Files\Microsoft VS Code\Code.exe",
                "/Applications/Visual Studio Code.app",
            };
            var code = candidates.FirstOrDefault(File.Exists) ?? candidates.FirstOrDefault(Directory.Exists);
            if (code != null)
            {
                EditorPrefs.SetString("kScriptsDefaultApp", code);
                Debug.Log("[Setup] Trình sửa code: " + code);
            }
            // 2 = Stop Playing And Recompile: lưu code khi đang Play thì Unity dừng và biên dịch lại.
            EditorPrefs.SetInt("ScriptCompilationDuringPlay", 2);
            // Lưu file là Unity tự nhận thay đổi.
            EditorPrefs.SetBool("kAutoRefresh", true);
        }

        // ---------------- Build Windows (xem thử giao diện trên máy tính) ----------------

        [MenuItem("MoleculeAR/Build bản Windows dọc (xem thử)", priority = 30)]
        public static void BuildWindows()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { $"{Scenes}/Menu.unity", $"{Scenes}/ARMain.unity" },
                locationPathName = "Builds/Windows/ARMoleculeBuilder.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log("[Build] " + report.summary.result + " · " + report.summary.totalSize / (1024 * 1024) + " MB · lỗi " + report.summary.totalErrors);
        }

        public static void RunBatchBuildWindows()
        {
            try
            {
                SetupAll();
                BuildWindows();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ---------------- Kiểm tra dữ liệu ----------------

        [MenuItem("MoleculeAR/Kiểm tra dữ liệu molecules.json", priority = 20)]
        public static void ValidateData()
        {
            GameData.Load();
            var errors = DataChecker.Check(GameData.Db);
            if (errors.Count == 0)
                Debug.Log($"[Dữ liệu] Đạt: {GameData.Db.Molecules.Count} phân tử, {GameData.Db.IonicCompounds.Count} hợp chất ion, " +
                          $"{GameData.Db.Templates.Count} mẫu ghép được, {GameData.Db.Tasks.Count} nhiệm vụ, {GameData.Db.Questions.Count} câu hỏi.");
            else
                foreach (var e in errors) Debug.LogError("[Dữ liệu] " + e);
        }

        [MenuItem("MoleculeAR/Xóa tiến độ và log trên máy này", priority = 40)]
        public static void ClearProgress()
        {
            ProgressStore.ResetAll();
            ResultLogger.Clear();
            Debug.Log("[Setup] Đã xóa tiến độ và log tại " + Application.persistentDataPath);
        }
    }
}
