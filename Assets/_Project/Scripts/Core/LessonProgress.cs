using System;
using System.Collections.Generic;
using System.Linq;
using static MoleculeAR.Core.MiniJson;

namespace MoleculeAR.Core
{
    /// <summary>Số câu đúng ngay lần đầu của một bài và số sao tương ứng.</summary>
    public struct UnitScore
    {
        public int Right, Total, Stars;
    }

    /// <summary>
    /// Tiến độ học: phần đã xong, sao từng bài, kết quả lần đầu của từng câu, danh sách Ôn tập.
    /// Chỉ giữ dữ liệu và luật mở khoá; việc lưu xuống máy do ProgressStore lo.
    /// </summary>
    public sealed class LessonProgress
    {
        public const float ThreeStars = 0.9f, TwoStars = 0.7f;

        public readonly HashSet<string> NodesDone = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Sao của bài đã học xong: mã bài → 1..3.</summary>
        public readonly Dictionary<string, int> LessonStars = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Mã câu → đúng ngay lần đầu.</summary>
        public readonly Dictionary<string, bool> FirstTry = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>Câu cần ôn: mã câu → số lần sai.</summary>
        public readonly Dictionary<string, int> Review = new Dictionary<string, int>(StringComparer.Ordinal);

        public int TotalStars => LessonStars.Values.Sum();

        public bool UnitDone(LessonUnit u) => u != null && u.Nodes.Count > 0 && NodesDone.Contains(u.Nodes[u.Nodes.Count - 1].Id);

        /// <summary>Bài đầu luôn mở; bài sau mở khi học xong phần "Em đã học" của bài trước.</summary>
        public bool UnitOpen(LessonBook book, string unitId)
        {
            int i = book.Units.FindIndex(u => u.Id == unitId);
            return i == 0 || (i > 0 && UnitDone(book.Units[i - 1]));
        }

        /// <summary>Phần đầu mở cùng bài; phần sau mở khi phần ngay trước đã xong.</summary>
        public bool NodeOpen(LessonBook book, string nodeId)
        {
            var u = book.UnitOfNode(nodeId);
            if (u == null || !UnitOpen(book, u.Id)) return false;
            int i = u.Nodes.FindIndex(n => n.Id == nodeId);
            return i == 0 || NodesDone.Contains(u.Nodes[i - 1].Id);
        }

        /// <summary>Phần học tiếp theo, null khi đã học hết.</summary>
        public string NextNode(LessonBook book) =>
            book.Nodes.FirstOrDefault(n => !NodesDone.Contains(n.Id) && NodeOpen(book, n.Id))?.Id;

        /// <summary>Tính trên các câu của bài đã được chấm; bài chưa có câu nào được chấm (bỏ qua hết) tính 3 sao.</summary>
        public UnitScore Score(LessonUnit u)
        {
            var s = new UnitScore();
            foreach (var item in u.Nodes.SelectMany(n => n.Items))
            {
                if (item.Id == null || !FirstTry.TryGetValue(item.Id, out var ok)) continue;
                s.Total++;
                if (ok) s.Right++;
            }
            float ratio = s.Total == 0 ? 1f : (float)s.Right / s.Total;
            s.Stars = ratio >= ThreeStars ? 3 : ratio >= TwoStars ? 2 : 1;
            return s;
        }

        internal void AddReview(string itemId) => Review[itemId] = (Review.TryGetValue(itemId, out var n) ? n : 0) + 1;

        // ---------------- JSON ----------------

        public string ToJson() => Serialize(new Dictionary<string, object>
        {
            ["nodesDone"] = NodesDone.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            ["stars"] = LessonStars.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
            ["firstTry"] = FirstTry.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
            ["review"] = Review.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
        });

        /// <summary>Chuỗi rỗng cho tiến độ mới; JSON hỏng thì ném FormatException để nơi gọi quyết định.</summary>
        public static LessonProgress FromJson(string json)
        {
            var p = new LessonProgress();
            if (string.IsNullOrEmpty(json)) return p;
            var root = Obj(Parse(json));
            if (root == null) throw new FormatException("Tiến độ phải là một đối tượng JSON");
            foreach (var id in StrList(root, "nodesDone")) p.NodesDone.Add(id);
            foreach (var kv in Section(root, "stars")) if (kv.Value is double s) p.LessonStars[kv.Key] = Math.Max(1, Math.Min(3, (int)s));
            foreach (var kv in Section(root, "firstTry")) if (kv.Value is bool b) p.FirstTry[kv.Key] = b;
            foreach (var kv in Section(root, "review")) if (kv.Value is double n) p.Review[kv.Key] = Math.Max(1, (int)n);
            return p;
        }

        static Dictionary<string, object> Section(Dictionary<string, object> root, string key) =>
            root.TryGetValue(key, out var v) && Obj(v) is Dictionary<string, object> d ? d : new Dictionary<string, object>();
    }
}
