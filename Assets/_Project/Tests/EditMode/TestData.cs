using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using MoleculeAR.Core;

namespace MoleculeAR.Tests
{
    /// <summary>Đọc dữ liệu thật từ Assets/_Project/Resources/Data và dựng bố cục thẻ cho test.</summary>
    public static class TestData
    {
        static MoleculeDatabase _db;

        public static MoleculeDatabase Db => _db ?? (_db = Load());

        static LessonBook _lessons;

        public static LessonBook Lessons => _lessons ?? (_lessons = LessonBook.Load(File.ReadAllText(Path.Combine(DataDirectory(), "lessons.json"))));

        public static string DataDirectory()
        {
            const string rel = "Assets/_Project/Resources/Data";
            var roots = new List<string>();
            var env = Environment.GetEnvironmentVariable("MOLECULE_AR_ROOT");
            if (!string.IsNullOrEmpty(env)) roots.Add(env);
            roots.Add(Directory.GetCurrentDirectory());
            roots.Add(AppContext.BaseDirectory);
            foreach (var start in roots)
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    var candidate = Path.Combine(dir.FullName, rel);
                    if (File.Exists(Path.Combine(candidate, "molecules.json"))) return candidate;
                    dir = dir.Parent;
                }
            }
            throw new FileNotFoundException("Không tìm thấy " + rel + ". Đặt biến MOLECULE_AR_ROOT về thư mục project.");
        }

        public static MoleculeDatabase Load()
        {
            var d = DataDirectory();
            string Read(string f) => File.ReadAllText(Path.Combine(d, f));
            return MoleculeDatabase.Load(Read("molecules.json"), Read("ionic.json"), Read("hbonds.json"), Read("quiz.json"));
        }

        /// <summary>Tạo bố cục thẻ: mỗi phần tử là (nguyên tố, x cm, y cm). Mã thẻ tự sinh theo thứ tự.</summary>
        public static List<CardNode> Layout(params (string El, float X, float Y)[] cards)
        {
            var list = new List<CardNode>();
            var counter = new Dictionary<string, int>();
            foreach (var c in cards)
            {
                counter[c.El] = counter.TryGetValue(c.El, out var n) ? n + 1 : 0;
                var el = Elements.Parse(c.El);
                string id = (el == Element.HPlus ? "HP" : c.El) + "-" + (char)('A' + counter[c.El]);
                list.Add(new CardNode(id, el, new Vector3(c.X / 100f, 0f, c.Y / 100f)));
            }
            return list;
        }

        /// <summary>Thẻ đặt quanh tâm theo các góc (độ), bán kính r cm.</summary>
        public static List<(string, float, float)> Around(string center, float r, params (string El, float Deg)[] ring)
        {
            var list = new List<(string, float, float)> { (center, 0f, 0f) };
            foreach (var (el, deg) in ring)
            {
                double rad = deg * Math.PI / 180.0;
                list.Add((el, (float)(r * Math.Cos(rad)), (float)(r * Math.Sin(rad))));
            }
            return list;
        }

        /// <summary>Thẻ xếp thẳng hàng, cách nhau step cm.</summary>
        public static List<(string, float, float)> Line(float step, params string[] els)
        {
            var list = new List<(string, float, float)>();
            for (int i = 0; i < els.Length; i++) list.Add((els[i], i * step, 0f));
            return list;
        }
    }
}
