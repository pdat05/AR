using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR
{
    /// <summary>Nạp dữ liệu từ Resources/Data một lần cho toàn app.</summary>
    public static class GameData
    {
        static MoleculeDatabase _db;
        static MoleculeValidator _validator;
        static LessonBook _lessons;

        public static MoleculeDatabase Db
        {
            get
            {
                if (_db == null) Load();
                return _db;
            }
        }

        public static MoleculeValidator Validator => _validator ?? (_validator = new MoleculeValidator(Db));

        /// <summary>Nội dung bài 10, 11, 12 theo SGK.</summary>
        public static LessonBook Lessons
        {
            get
            {
                if (_lessons == null) LoadLessons();
                return _lessons;
            }
        }

        static string Read(string name)
        {
            var ta = Resources.Load<TextAsset>("Data/" + name);
            if (ta == null) throw new System.IO.FileNotFoundException("Thiếu Resources/Data/" + name + ".json");
            return ta.text;
        }

        static void LoadLessons()
        {
            _lessons = LessonBook.Load(Read("lessons"));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (var e in DataChecker.CheckLessons(_lessons, Db)) Debug.LogError("[Bài học] " + e);
#endif
        }

        public static void Load()
        {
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
        public enum Mode { Explore, Assemble, Mission, Lesson, Tutorial }

        public static Mode CurrentMode = Mode.Assemble;
        /// <summary>Trang đang mở ở scene Menu (home, path, results, guide) để quay lại đúng chỗ.</summary>
        public static string MenuPage;
        /// <summary>Bài đang học trong lộ trình (octet, ionic, covalent, hbond), ReviewLesson, hoặc null.</summary>
        public static string LessonId;
        /// <summary>Mã lộ trình đặc biệt: chế độ Ôn tập, chỉ làm lại nhiệm vụ/câu từng sai.</summary>
        public const string ReviewLesson = "__review__";
        /// <summary>Phần đang mở ở chế độ Bài học (b10-intro, b10-1…); bằng ReviewLesson là lượt ôn tập.</summary>
        public static string LessonNode;
    }
}
