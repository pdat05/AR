using System.Collections.Generic;
using System.Linq;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Lưu tiến độ học (C-802): sao của từng nhiệm vụ, câu trắc nghiệm đúng/sai, bài đã xong.
    /// Lưu trong PlayerPrefs dạng JSON, tắt app mở lại vẫn còn.
    /// </summary>
    public static class ProgressStore
    {
        const string Key = "progress.v1";

        static Dictionary<string, int> _taskStars;
        static Dictionary<string, bool> _answers;
        static HashSet<string> _lessonsDone;

        static void Ensure()
        {
            if (_taskStars != null) return;
            _taskStars = new Dictionary<string, int>();
            _answers = new Dictionary<string, bool>();
            _lessonsDone = new HashSet<string>();
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var root = MiniJson.Obj(MiniJson.Parse(json));
                if (root.TryGetValue("tasks", out var t))
                    foreach (var kv in MiniJson.Obj(t)) _taskStars[kv.Key] = (int)(double)kv.Value;
                if (root.TryGetValue("answers", out var a))
                    foreach (var kv in MiniJson.Obj(a)) _answers[kv.Key] = (bool)kv.Value;
                foreach (var l in MiniJson.StrList(root, "lessonsDone")) _lessonsDone.Add(l);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Không đọc được tiến độ, tạo mới: " + e.Message);
            }
        }

        static void Save()
        {
            var root = new Dictionary<string, object>
            {
                ["tasks"] = _taskStars.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["answers"] = _answers.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["lessonsDone"] = _lessonsDone.ToList(),
            };
            PlayerPrefs.SetString(Key, MiniJson.Serialize(root));
            PlayerPrefs.Save();
        }

        public static int Stars(string taskId)
        {
            Ensure();
            return _taskStars.TryGetValue(taskId, out var s) ? s : -1;
        }

        /// <summary>Lưu sao cao nhất đạt được.</summary>
        public static void SaveTask(string taskId, int stars)
        {
            Ensure();
            if (!_taskStars.TryGetValue(taskId, out var old) || stars > old) _taskStars[taskId] = stars;
            Save();
        }

        public static void SaveAnswer(string questionId, bool correct)
        {
            Ensure();
            _answers[questionId] = correct;
            Save();
        }

        public static bool? Answer(string questionId)
        {
            Ensure();
            return _answers.TryGetValue(questionId, out var c) ? c : (bool?)null;
        }

        /// <summary>Câu sai cần ôn lại.</summary>
        public static List<string> WrongQuestions()
        {
            Ensure();
            return _answers.Where(kv => !kv.Value).Select(kv => kv.Key).OrderBy(k => k).ToList();
        }

        public static void MarkLessonDone(string lessonId)
        {
            Ensure();
            _lessonsDone.Add(lessonId);
            Save();
        }

        public static bool LessonDone(string lessonId)
        {
            Ensure();
            return _lessonsDone.Contains(lessonId);
        }

        /// <summary>Bài được mở khi bài trước đã xong; người học vẫn có thể bỏ qua để mở bài sau.</summary>
        public static bool LessonUnlocked(MoleculeDatabase db, string lessonId)
        {
            int i = db.Lessons.FindIndex(l => l.Id == lessonId);
            return i <= 0 || LessonDone(db.Lessons[i - 1].Id);
        }

        public static int TotalStars()
        {
            Ensure();
            return _taskStars.Values.Sum();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(Key);
            _taskStars = null;
            Ensure();
        }
    }
}
