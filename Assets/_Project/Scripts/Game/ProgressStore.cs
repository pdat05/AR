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
        /// <summary>Tiến độ chế độ học theo SGK (bài 10–12).</summary>
        const string LessonKey = "progress.v2";
        const string TutorialKey = "tutorial.settled";

        static Dictionary<string, int> _taskStars;
        static Dictionary<string, bool> _answers;
        static HashSet<string> _lessonsDone;

        static LessonProgress _lessonProgress;

        /// <summary>Tiến độ 3 bài học. Sau khi thay đổi thì gọi <see cref="SaveLessons"/>.</summary>
        public static LessonProgress Lessons
        {
            get
            {
                if (_lessonProgress != null) return _lessonProgress;
                try { _lessonProgress = LessonProgress.FromJson(PlayerPrefs.GetString(LessonKey, "")); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Không đọc được tiến độ bài học, tạo mới: " + e.Message);
                    _lessonProgress = new LessonProgress();
                }
                return _lessonProgress;
            }
        }

        /// <summary>Đã làm xong hoặc đã chọn bỏ qua hướng dẫn dùng thẻ. Xoá tiến độ thì hướng dẫn hiện lại từ đầu.</summary>
        public static bool TutorialSettled
        {
            get => PlayerPrefs.GetInt(TutorialKey, 0) == 1;
            set { PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Trang chủ mời làm hướng dẫn trước Bài 10: người học mới, chưa xong phần nào và chưa làm hay bỏ qua hướng dẫn.</summary>
        public static bool OfferTutorial => !TutorialSettled && Lessons.NodesDone.Count == 0;

        public static void SaveLessons()
        {
            PlayerPrefs.SetString(LessonKey, Lessons.ToJson());
            PlayerPrefs.Save();
        }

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

        /// <summary>Nhiệm vụ cần ôn: đã làm xong nhưng chưa đạt 3 sao (từng sai ít nhất một lần).</summary>
        public static bool TaskNeedsReview(string taskId)
        {
            int s = Stars(taskId);
            return s >= 0 && s < 3;
        }

        /// <summary>Câu trắc nghiệm cần ôn: đã trả lời và sai.</summary>
        public static bool QuestionNeedsReview(string questionId) => Answer(questionId) == false;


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

        /// <summary>Tỉ lệ câu trắc nghiệm phải đúng để qua bài.</summary>
        public const float PassRatio = 0.5f;

        /// <summary>Số câu đúng tối thiểu để qua bài có <paramref name="total"/> câu (2 câu → 1, 4 câu → 2).</summary>
        public static int PassCount(int total) => Mathf.CeilToInt(total * PassRatio);

        /// <summary>Trọng số phần ghép thẻ AR trong điểm bài; phần còn lại là câu hỏi (trắc nghiệm + câu hỏi tại chỗ).</summary>
        public const float ArWeight = 0.6f;

        /// <summary>
        /// Điểm bài thang 10 = 6 × (sao ghép thẻ / sao tối đa) + 4 × (câu đúng / số câu).
        /// Số câu gồm trắc nghiệm của bài và các câu hỏi tại chỗ đã được hỏi sau mỗi lần ghép đúng.
        /// Bài không có nhiệm vụ ghép (octet) tính hoàn toàn theo câu hỏi.
        /// </summary>
        public static float LessonScore(LessonData lesson)
        {
            Ensure();
            int maxStars = lesson.TaskIds.Count * 3;
            int stars = lesson.TaskIds.Sum(id => Mathf.Max(0, Stars(id)));
            var ids = lesson.QuestionIds.Concat(lesson.TaskIds.Select(InSituQuestion.IdFor).Where(_answers.ContainsKey)).ToList();
            int correct = ids.Count(id => Answer(id) == true);
            float quiz = ids.Count > 0 ? (float)correct / ids.Count : 0f;
            if (maxStars == 0) return 10f * quiz;
            return 10f * (ArWeight * stars / maxStars + (1f - ArWeight) * quiz);
        }

        /// <summary>"8,5" — một chữ số thập phân, dấu phẩy kiểu Việt.</summary>
        public static string FormatScore(float score) => score.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        /// <summary>Bài đầu luôn mở; bài sau chỉ mở khi bài ngay trước đã xong (đạt trắc nghiệm).</summary>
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
            PlayerPrefs.DeleteKey(LessonKey);
            PlayerPrefs.DeleteKey(TutorialKey);
            PlayerPrefs.Save();
            _lessonProgress = null;
            _taskStars = null;
            Ensure();
        }
    }
}
