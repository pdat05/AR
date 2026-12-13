using System;
using System.Collections.Generic;
using System.Linq;
using static MoleculeAR.Core.MiniJson;

namespace MoleculeAR.Core
{
    public enum ItemKind { Read, Question, Classify, Activity, Build, Conductivity }

    public enum ActivityKind { None, Shells, Assemble, Lose, Gain, Crystal, Orbital }

    /// <summary>Phần thông tin mở sẵn sau khi ghép đúng.</summary>
    public enum ShowKind { None, Formula, DeltaChi }

    public enum NodeKind { Intro, Section, Summary }

    /// <summary>Một dòng của câu phân loại: chất, chỉ số loại đúng, lời giải thích.</summary>
    public sealed class ClassifyRow
    {
        public string Label;
        public int Answer;
        public string Note;
    }

    /// <summary>Một mục trong bài: đoạn đọc, câu hỏi hoặc hoạt động. Chỉ các trường của loại tương ứng có giá trị.</summary>
    public sealed class LessonItem
    {
        /// <summary>Mã câu ("q11-5b"); đoạn đọc và hoạt động không chấm thì null.</summary>
        public string Id;
        public ItemKind Kind;

        // Read
        public string Title, Definition, Know;
        /// <summary>Tên hình minh hoạ: một trong <see cref="LessonBook.FigureIds"/>, hoặc null.</summary>
        public string Figure;
        public List<string> Paragraphs = new List<string>();

        // Question, Classify, Build
        public string Text, SgkLabel, Explanation;
        public List<string> Options = new List<string>();
        public int Answer = -1;
        public List<string> Categories = new List<string>();
        public List<ClassifyRow> Rows = new List<ClassifyRow>();

        // Activity, Build
        public ActivityKind Activity;
        /// <summary>Shells: các thẻ cần quét theo thứ tự. Lose, Gain: một nguyên tố.</summary>
        public List<Element> Elements = new List<Element>();
        /// <summary>Số electron nhường hoặc nhận.</summary>
        public int Electrons;
        /// <summary>Mã chất cần ghép: Assemble có một, Build có một hoặc nhiều.</summary>
        public List<string> Targets = new List<string>();
        public ShowKind Show;
        public string Hint, Done;

        public bool UsesAr => Kind == ItemKind.Activity || Kind == ItemKind.Build;
        /// <summary>Có tính vào sao và Ôn tập.</summary>
        public bool IsGraded => Id != null;
    }

    /// <summary>Một phần trong lộ trình. Mở đầu và tổng kết không có mục, nội dung nằm ở <see cref="LessonUnit"/>.</summary>
    public sealed class LessonNode
    {
        public string Id, Title, Page;
        public NodeKind Kind;
        public List<LessonItem> Items = new List<LessonItem>();
    }

    public sealed class LessonUnit
    {
        public string Id, Title, Pages, ColorHex, IntroQuestion, CanDo;
        public int No;
        public List<string> Goals = new List<string>();
        public List<string> Summary = new List<string>();
        public List<LessonNode> Nodes = new List<LessonNode>();
    }

    /// <summary>Nội dung 3 bài 10, 11, 12 đọc từ lessons.json.</summary>
    public sealed class LessonBook
    {
        public static readonly string[] FigureIds = { "dots", "ionize", "charges", "nacl", "dchi", "eb" };

        public readonly List<LessonUnit> Units = new List<LessonUnit>();

        public IEnumerable<LessonNode> Nodes => Units.SelectMany(u => u.Nodes);
        public IEnumerable<LessonItem> Items => Nodes.SelectMany(n => n.Items);

        public LessonUnit Unit(string unitId) => Units.FirstOrDefault(u => u.Id == unitId);
        public LessonNode Node(string nodeId) => Nodes.FirstOrDefault(n => n.Id == nodeId);
        public LessonUnit UnitOfNode(string nodeId) => Units.FirstOrDefault(u => u.Nodes.Any(n => n.Id == nodeId));
        public LessonItem FindItem(string itemId) => itemId == null ? null : Items.FirstOrDefault(i => i.Id == itemId);

        /// <summary>Bài chứa câu hỏi có mã này.</summary>
        public LessonUnit UnitOf(string itemId) =>
            itemId == null ? null : Units.FirstOrDefault(u => u.Nodes.Any(n => n.Items.Any(i => i.Id == itemId)));

        // ---------------- Đọc JSON ----------------

        public static LessonBook Load(string json)
        {
            var book = new LessonBook();
            foreach (var o in Arr(Obj(Parse(json))?["lessons"]))
            {
                var d = Obj(o);
                var intro = Obj(Value(d, "intro"));
                var unit = new LessonUnit
                {
                    Id = Str(d, "id"), No = Int(d, "no"), Title = Str(d, "title"), Pages = Str(d, "pages"), ColorHex = Str(d, "color"),
                    IntroQuestion = Str(intro, "q"), CanDo = Str(d, "canDo"), Goals = StrList(d, "goals"), Summary = StrList(d, "summary"),
                };
                unit.Nodes.Add(new LessonNode { Id = unit.Id + "-intro", Kind = NodeKind.Intro, Title = "Mở đầu", Page = Str(intro, "page") });
                foreach (var s in Arr(Value(d, "sections")))
                {
                    var sd = Obj(s);
                    var node = new LessonNode { Id = Str(sd, "id"), Kind = NodeKind.Section, Title = Str(sd, "title"), Page = Str(sd, "page") };
                    foreach (var i in Arr(Value(sd, "items"))) node.Items.Add(ParseItem(Obj(i), node.Id));
                    unit.Nodes.Add(node);
                }
                unit.Nodes.Add(new LessonNode { Id = unit.Id + "-sum", Kind = NodeKind.Summary, Title = "Em đã học", Page = unit.Pages });
                book.Units.Add(unit);
            }
            return book;
        }

        static object Value(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out var v) ? v : null;

        static LessonItem ParseItem(Dictionary<string, object> d, string nodeId)
        {
            var item = new LessonItem
            {
                Id = Str(d, "id"), Kind = ParseKind(Str(d, "t"), nodeId),
                Title = Str(d, "title"), Paragraphs = StrList(d, "p"), Definition = Str(d, "def"), Figure = Str(d, "fig"), Know = Str(d, "know"),
                Text = Str(d, "text"), SgkLabel = Str(d, "sgk"), Explanation = Str(d, "ex"),
                Options = StrList(d, "opts"), Answer = Int(d, "a", -1), Categories = StrList(d, "cats"),
                Electrons = Int(d, "n"), Targets = StrList(d, "targets"), Show = ParseShow(Str(d, "show"), nodeId),
                Hint = Str(d, "hint"), Done = Str(d, "done"),
            };
            foreach (var r in Arr(Value(d, "rows")))
            {
                var row = Arr(r);
                if (row.Count != 3) throw new FormatException($"{nodeId}: dòng phân loại cần [tên, đáp án, giải thích]");
                item.Rows.Add(new ClassifyRow { Label = row[0] as string, Answer = row[1] is double a ? (int)a : -1, Note = row[2] as string });
            }
            if (item.Kind == ItemKind.Activity) item.Activity = ParseActivity(Str(d, "kind"), nodeId);
            foreach (var e in StrList(d, "els")) item.Elements.Add(Core.Elements.Parse(e));
            if (Str(d, "el") is string el) item.Elements.Add(Core.Elements.Parse(el));
            if (Str(d, "target") is string target) item.Targets.Add(target);
            return item;
        }

        static ItemKind ParseKind(string s, string nodeId)
        {
            switch (s)
            {
                case "read": return ItemKind.Read;
                case "q": return ItemKind.Question;
                case "cls": return ItemKind.Classify;
                case "ar": return ItemKind.Activity;
                case "build": return ItemKind.Build;
                case "conduct": return ItemKind.Conductivity;
                default: throw new FormatException($"{nodeId}: loại mục không hợp lệ: {s}");
            }
        }

        static ActivityKind ParseActivity(string s, string nodeId)
        {
            switch (s)
            {
                case "shells": return ActivityKind.Shells;
                case "assemble": return ActivityKind.Assemble;
                case "lose": return ActivityKind.Lose;
                case "gain": return ActivityKind.Gain;
                case "crystal": return ActivityKind.Crystal;
                case "orbital": return ActivityKind.Orbital;
                default: throw new FormatException($"{nodeId}: hoạt động không hợp lệ: {s}");
            }
        }

        static ShowKind ParseShow(string s, string nodeId)
        {
            switch (s)
            {
                case null: return ShowKind.None;
                case "formula": return ShowKind.Formula;
                case "dchi": return ShowKind.DeltaChi;
                default: throw new FormatException($"{nodeId}: show không hợp lệ: {s}");
            }
        }
    }
}
