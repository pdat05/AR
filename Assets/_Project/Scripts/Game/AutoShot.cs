using System.Collections;
using System.IO;
using MoleculeAR.AR;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Chụp màn hình tự động để xem thử giao diện. Chạy bản build với tham số <c>-autoshot &lt;thư mục&gt;</c>:
    /// app tự đi qua Menu, Ghép (H₂O, sai thứ tự), Khám phá, Nhiệm vụ, Trắc nghiệm rồi thoát.
    /// Không ảnh hưởng khi chạy bình thường.
    /// </summary>
    public sealed class AutoShot : MonoBehaviour
    {
        string _dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-autoshot") continue;
                var go = new GameObject("AutoShot");
                DontDestroyOnLoad(go);
                go.AddComponent<AutoShot>()._dir = args[i + 1];
                return;
            }
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            yield return Wait(2f);
            yield return Shot("01_menu");

            yield return LoadAr(AppSession.Mode.Assemble);
            var sim = FindAnyObjectByType<CardSimulator>();
            if (sim != null)
            {
                sim.Place("H-A", -7, 0); sim.Place("O-A", 0, 0); sim.Place("H-B", 7, 0);
                yield return Wait(4f);
                yield return Shot("02_ghep_h2o");
                sim.ResetTray();
                sim.Place("O-A", -7, 0); sim.Place("O-B", 0, 0); sim.Place("C-A", 7, 0);
                yield return Wait(2.5f);
                yield return Shot("03_sai_thu_tu");
            }

            yield return LoadAr(AppSession.Mode.Explore);
            sim = FindAnyObjectByType<CardSimulator>();
            if (sim != null) { sim.Place("O-A", 0, 0); yield return Wait(2.5f); }
            yield return Shot("04_kham_pha");

            yield return LoadAr(AppSession.Mode.Mission);
            yield return Wait(1.2f);
            yield return Shot("05_nhiem_vu");
            var quiz = FindAnyObjectByType<QuizManager>();
            if (quiz != null)
            {
                quiz.StartQuestions(GameData.Db.Questions);
                yield return Wait(0.8f);
                yield return Shot("06_trac_nghiem");
                quiz.Choose(1);
                yield return Wait(0.3f);
                quiz.Check();
                yield return Wait(0.8f);
                yield return Shot("07_trac_nghiem_dap_an");
            }

            Debug.Log("[AutoShot] Xong, ảnh ở " + _dir);
            Application.Quit();
        }

        static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        static IEnumerator LoadAr(AppSession.Mode mode)
        {
            AppSession.CurrentMode = mode;
            AppSession.LessonId = null;
            SceneManager.LoadScene("ARMain");
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
