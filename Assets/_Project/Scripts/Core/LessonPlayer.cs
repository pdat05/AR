using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    /// <summary>Kết quả của một lượt học hoặc một lượt ôn.</summary>
    public sealed class NodeResult
    {
        /// <summary>Số câu đúng ngay lần đầu và số câu đã chấm trong lượt này.</summary>
        public int Right, Total;
        public int Activities;
        public int AddedToReview;
        /// <summary>Chỉ có ở phần "Em đã học".</summary>
        public int Stars;
        /// <summary>Phần kế trong cùng bài, null nếu là phần cuối hoặc lượt ôn.</summary>
        public string NextNodeId;
    }

    /// <summary>
    /// Phát lần lượt các mục của một phần. Câu trả lời sai lần đầu vào Ôn tập và được hỏi lại một lần ở cuối phần;
    /// bài ghép thẻ có lỗi chỉ vào Ôn tập. Lượt ôn: đúng thì rời danh sách, sai thì ở lại.
    /// Phần Mở đầu và Em đã học không có mục: giao diện vẽ theo Node.Kind rồi gọi thẳng Finish.
    /// </summary>
    public sealed class LessonPlayer
    {
        readonly LessonBook _book;
        readonly LessonProgress _progress;
        readonly List<LessonItem> _items;
        readonly List<LessonItem> _wrong = new List<LessonItem>();
        readonly NodeResult _result = new NodeResult();
        readonly int _baseCount;
        bool _graded, _finished;

        public LessonUnit Unit { get; private set; }
        /// <summary>Null khi là lượt ôn.</summary>
        public LessonNode Node { get; }
        public bool IsReview { get; }
        public int Index { get; private set; }
        public int Count => _items.Count;
        public LessonItem Current => Index < _items.Count ? _items[Index] : null;
        /// <summary>Đang hỏi lại câu sai ở cuối phần: không đổi sao và Ôn tập.</summary>
        public bool IsRetry => Index >= _baseCount && Current != null;

        LessonPlayer(LessonBook book, LessonProgress progress, LessonNode node, IEnumerable<LessonItem> items)
        {
            _book = book;
            _progress = progress;
            Node = node;
            IsReview = node == null;
            _items = items.ToList();
            _baseCount = _items.Count;
            Unit = node != null ? book.UnitOfNode(node.Id) : book.UnitOf(Current?.Id);
        }

        public static LessonPlayer ForNode(LessonBook book, LessonProgress progress, string nodeId)
        {
            var node = book.Node(nodeId);
            if (node == null) throw new ArgumentException("Không có phần học " + nodeId, nameof(nodeId));
            return new LessonPlayer(book, progress, node, node.Items);
        }

        /// <summary>Các câu trong Ôn tập, theo thứ tự trong sách. Câu không còn trong nội dung thì bỏ qua.</summary>
        public static LessonPlayer ForReview(LessonBook book, LessonProgress progress) =>
            new LessonPlayer(book, progress, null, book.Items.Where(i => i.Id != null && progress.Review.ContainsKey(i.Id)));

        public bool AnswerQuestion(int option)
        {
            Require(ItemKind.Question);
            bool ok = option == Current.Answer;
            Grade(ok);
            return ok;
        }

        /// <param name="chosen">Loại đã chọn cho từng dòng, cùng thứ tự với Rows.</param>
        public bool AnswerClassify(IReadOnlyList<int> chosen)
        {
            Require(ItemKind.Classify);
            bool ok = chosen.Count == Current.Rows.Count;
            for (int i = 0; ok && i < chosen.Count; i++) ok = chosen[i] == Current.Rows[i].Answer;
            Grade(ok);
            return ok;
        }

        /// <summary>Làm xong hoạt động AR hoặc thử dẫn điện. Chỉ bài ghép (Build) được chấm, đúng khi không có lỗi.</summary>
        public void FinishActivity(int errors)
        {
            if (Current == null || (!Current.UsesAr && Current.Kind != ItemKind.Conductivity))
                throw new InvalidOperationException("Mục hiện tại không phải hoạt động");
            if (_graded) return;
            if (!IsRetry) _result.Activities++;
            if (Current.Kind == ItemKind.Build) Grade(errors == 0);
            else _graded = true;
        }

        /// <summary>Bỏ qua hoạt động: không chấm, không vào Ôn tập. Gọi Next ngay sau đó.</summary>
        public void SkipActivity()
        {
            if (Current == null || (!Current.UsesAr && Current.Kind != ItemKind.Conductivity))
                throw new InvalidOperationException("Chỉ bỏ qua được hoạt động");
            _graded = true;
        }

        /// <summary>Sang mục kế; false khi đã hết.</summary>
        public bool Next()
        {
            if (Current == null) return false;
            Index++;
            _graded = false;
            if (Index == _baseCount && _wrong.Count > 0)
            {
                _items.AddRange(_wrong);
                _wrong.Clear();
            }
            if (IsReview && Current != null) Unit = _book.UnitOf(Current.Id);
            return Current != null;
        }

        /// <summary>Ghi nhận phần đã xong. Gọi sau khi Next trả về false (hoặc ngay với phần không có mục).</summary>
        public NodeResult Finish()
        {
            if (Current != null) throw new InvalidOperationException("Chưa học hết các mục");
            if (_finished || IsReview) return _result;
            _finished = true;
            _progress.NodesDone.Add(Node.Id);
            if (Node.Kind == NodeKind.Summary) _progress.LessonStars[Unit.Id] = _result.Stars = _progress.Score(Unit).Stars;
            int i = Unit.Nodes.IndexOf(Node);
            if (i + 1 < Unit.Nodes.Count) _result.NextNodeId = Unit.Nodes[i + 1].Id;
            return _result;
        }

        void Require(ItemKind kind)
        {
            if (Current == null || Current.Kind != kind) throw new InvalidOperationException("Mục hiện tại không phải " + kind);
        }

        void Grade(bool ok)
        {
            if (_graded) return; // bấm Kiểm tra hai lần chỉ tính một
            _graded = true;
            string id = Current.Id;
            if (IsRetry) return;
            _result.Total++;
            if (ok) _result.Right++;
            if (IsReview)
            {
                if (ok) _progress.Review.Remove(id);
                else _progress.AddReview(id);
                return;
            }
            if (!_progress.FirstTry.ContainsKey(id)) _progress.FirstTry[id] = ok;
            if (ok) return;
            _result.AddedToReview++;
            _progress.AddReview(id);
            if (Current.Kind != ItemKind.Build) _wrong.Add(Current);
        }
    }
}
