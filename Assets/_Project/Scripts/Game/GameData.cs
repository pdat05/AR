using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR
{
    /// <summary>Nạp dữ liệu từ Resources/Data một lần cho toàn app.</summary>
    public static class GameData
    {
        static MoleculeDatabase _db;
        static MoleculeValidator _validator;

        public static MoleculeDatabase Db
        {
            get
            {
                if (_db == null) Load();
                return _db;
            }
        }

        public static MoleculeValidator Validator => _validator ?? (_validator = new MoleculeValidator(Db));

        public static void Load()
        {
            string Read(string name)
            {
                var ta = Resources.Load<TextAsset>("Data/" + name);
                if (ta == null) throw new System.IO.FileNotFoundException("Thiếu Resources/Data/" + name + ".json");
                return ta.text;
            }
            _db = MoleculeDatabase.Load(Read("molecules"), Read("ionic"), Read("hbonds"), Read("quiz"));
            _validator = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var errors = DataChecker.Check(_db);
            foreach (var e in errors) Debug.LogError("[Dữ liệu] " + e);
#endif
        }
    }

    /// <summary>Lựa chọn của người dùng giữa hai scene.</summary>
    public static class AppSession
    {
        public enum Mode { Explore, Assemble, Mission }

        public static Mode CurrentMode = Mode.Assemble;
        /// <summary>Trang đang mở ở scene Menu (home, path, results, guide) để quay lại đúng chỗ.</summary>
        public static string MenuPage;
        /// <summary>Bài đang học trong lộ trình (octet, ionic, covalent, hbond) hoặc null.</summary>
        public static string LessonId;
        /// <summary>Mã người tham gia thực nghiệm, ví dụ "A07". Không ghi họ tên.</summary>
        public static string ParticipantId
        {
            get => PlayerPrefs.GetString("participant", "");
            set { PlayerPrefs.SetString("participant", value ?? ""); PlayerPrefs.Save(); }
        }
        /// <summary>"app" hoặc "control".</summary>
        public static string Group
        {
            get => PlayerPrefs.GetString("group", "app");
            set { PlayerPrefs.SetString("group", value ?? "app"); PlayerPrefs.Save(); }
        }
    }
}
