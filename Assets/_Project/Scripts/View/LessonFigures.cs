using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Hình minh hoạ trong màn đọc của bài học (FIG trong demo/che-do-hoc.html), dựng bằng UIFactory.
    /// Mã hình: <see cref="Core.LessonBook.FigureIds"/>. Số liệu chép đúng từ demo và SGK.
    /// Hình là một thẻ trắng viền xám, rộng theo khung cha (khung chuẩn 1080 − 2 × 54), cao theo nội dung.
    /// </summary>
    public static class LessonFigures
    {
        static readonly Color HeadFill = UIFactory.Hex("#f2f8ef");
        static readonly Color SoftFill = UIFactory.Hex("#f6f8fc");
        /// <summary>Tỉ lệ từ đơn vị SVG của demo sang đơn vị canvas.</summary>
        const float DotScale = 2.4f;

        /// <summary>Dựng hình vào parent, trả về thẻ hình; null nếu không có hình này.</summary>
        public static RectTransform Build(string figure, RectTransform parent)
        {
            switch (figure)
            {
                case "dots": return Dots(parent);
                case "ionize": return Ionize(parent);
                case "charges": return Charges(parent);
                case "nacl": return NaCl(parent);
                case "dchi": return DeltaChi(parent);
                case "eb": return BondEnergy(parent);
                default:
                    Debug.LogError("[Bài học] Không có hình " + figure);
                    return null;
            }
        }

        // ---------------- Từng hình ----------------

        /// <summary>Bảng 10.1: biểu diễn electron hoá trị của nguyên tử các nhóm A.</summary>
        static RectTransform Dots(RectTransform parent)
        {
            var groups = new (string Name, int Valence, string[] Atoms)[]
            {
                ("IA", 1, new[] { "H", "Li", "Na" }), ("IIA", 2, new[] { "", "Be", "Mg" }), ("IIIA", 3, new[] { "", "B", "Al" }),
                ("IVA", 4, new[] { "", "C", "Si" }), ("VA", 5, new[] { "", "N", "P" }), ("VIA", 6, new[] { "", "O", "S" }),
                ("VIIA", 7, new[] { "", "F", "Cl" }), ("VIIIA", 8, new[] { "He", "Ne", "Ar" }),
            };
            var card = Card(parent, "dots", 20);
            var table = Table(card);
            const float first = 1.3f;

            var head = Row(table);
            Cell(head, "Nhóm", first, true);
            foreach (var g in groups) Cell(head, g.Name, 1, true);

            var val = Row(table);
            Cell(val, "e hoá trị", first, true);
            foreach (var g in groups) Cell(val, g.Valence.ToString(), 1, false);

            for (int r = 0; r < 3; r++)
            {
                var row = Row(table);
                Cell(row, r == 1 ? "Biểu diễn" : "", first, true);   // ô gộp 3 dòng: chữ ở dòng giữa
                foreach (var g in groups)
                {
                    var c = Cell(row, null, 1, false);
                    string sym = g.Atoms[r];
                    LewisDots(c, sym, sym == "He" ? 2 : g.Valence);
                }
            }
            Caption(card, "Bảng 10.1. Biểu diễn electron hoá trị của một số nguyên tử");
            return card;
        }

        /// <summary>Sự tạo thành cation Na⁺ và anion Cl⁻.</summary>
        static RectTransform Ionize(RectTransform parent)
        {
            var card = Card(parent, "ionize", 20);
            IonRow(card, ("Na", "1s²2s²2p⁶3s¹", "Nguyên tử sodium"), ("Na⁺", "1s²2s²2p⁶", "Cation sodium"), "nhường e");
            IonRow(card, ("Cl", "1s²2s²2p⁶3s²3p⁵", "Nguyên tử chlorine"), ("Cl⁻", "1s²2s²2p⁶3s²3p⁶", "Anion chloride"), "nhận e");
            Caption(card, "Sự tạo thành ion dương (cation) và ion âm (anion)");
            return card;
        }

        /// <summary>Bảng cation, anion thường gặp.</summary>
        static RectTransform Charges(RectTransform parent)
        {
            var card = Card(parent, "charges", 20);
            var table = Table(card);
            var w = new[] { 1.431f, 1.091f, 1.285f, 1.043f };
            var head = Row(table);
            Cell(head, "Cation", w[0] + w[1], true);
            Cell(head, "Anion", w[2] + w[3], true);
            foreach (var r in new[]
            {
                new[] { "Na → Na⁺ + 1e", "sodium", "Cl + 1e → Cl⁻", "chloride" },
                new[] { "Mg → Mg²⁺ + 2e", "magnesium", "F + 1e → F⁻", "fluoride" },
                new[] { "Al → Al³⁺ + 3e", "aluminium", "S + 2e → S²⁻", "sulfide" },
            })
            {
                var row = Row(table);
                for (int k = 0; k < 4; k++) Cell(row, r[k], w[k], false);
            }
            Caption(card, "Các ion thường có cấu hình electron bền của khí hiếm gần nhất trong bảng tuần hoàn");
            return card;
        }

        static RectTransform NaCl(RectTransform parent)
        {
            var card = Card(parent, "nacl", 12);
            UIFactory.Label(card, "Na · + ·Cl → Na⁺ + Cl⁻ → NaCl", UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center);
            Caption(card, "Na nhường 1 electron cho Cl");
            return card;
        }

        /// <summary>Bảng 12.1: hiệu độ âm điện và loại liên kết.</summary>
        static RectTransform DeltaChi(RectTransform parent)
        {
            var card = Card(parent, "dchi", 20);
            var table = Table(card);
            var w = new[] { 2.2f, 1.3f, 1.3f };
            var head = Row(table);
            Cell(head, "Cặp electron liên kết", w[0], true);
            Cell(head, "Δχ", w[1], true);
            Cell(head, "Loại liên kết", w[2], true);
            foreach (var r in new[]
            {
                new[] { "Không bị hút lệch về nguyên tử nào", "0 ≤ Δχ < 0,4", "CHT không phân cực" },
                new[] { "Bị hút lệch về nguyên tử có độ âm điện lớn hơn", "0,4 ≤ Δχ < 1,7", "CHT phân cực" },
                new[] { "Chuyển hẳn về nguyên tử nhận electron", "Δχ ≥ 1,7", "Ion" },
            })
            {
                var row = Row(table);
                Cell(row, r[0], w[0], false, TextAlignmentOptions.Left);
                Cell(row, r[1], w[1], false);
                Cell(row, r[2], w[2], false);
            }
            Caption(card, "Bảng 12.1. Hiệu độ âm điện và loại liên kết");
            return card;
        }

        /// <summary>Bảng 12.2: năng lượng liên kết trung bình, hai cột cặp.</summary>
        static RectTransform BondEnergy(RectTransform parent)
        {
            var d = new (string Bond, int E)[]
            {
                ("F–F", 159), ("Cl–Cl", 243), ("Br–Br", 193), ("I–I", 151), ("H–F", 569), ("H–Cl", 432), ("H–Br", 366), ("H–I", 299), ("H–H", 436),
                ("C–C", 346), ("C=C", 612), ("C≡C", 835), ("C–H", 418), ("C=O", 732), ("O=O", 494), ("N≡N", 945), ("N–H", 386), ("O–H", 459),
            };
            var card = Card(parent, "eb", 20);
            var table = Table(card);
            var head = Row(table);
            foreach (var h in new[] { "Liên kết", "E<sub>b</sub> (kJ/mol)", "Liên kết", "E<sub>b</sub> (kJ/mol)" }) Cell(head, h, 1, true);
            for (int k = 0; k < 9; k++)
            {
                var row = Row(table);
                Cell(row, d[k].Bond, 1, false);
                Cell(row, d[k].E.ToString(), 1, false);
                Cell(row, d[k + 9].Bond, 1, false);
                Cell(row, d[k + 9].E.ToString(), 1, false);
            }
            Caption(card, "Bảng 12.2. Năng lượng liên kết trung bình của một số liên kết");
            return card;
        }

        // ---------------- Khối dựng chung ----------------

        static RectTransform Card(RectTransform parent, string name, float spacing)
        {
            var card = UIFactory.CardBox(parent, "Figure " + name, 28, spacing);
            card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            return card;
        }

        static void Caption(RectTransform card, string text) =>
            UIFactory.Label(card, text, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text3);

        /// <summary>Bảng kẻ ô: nền màu đường kẻ, các ô cách nhau 3 đơn vị để lộ đường kẻ.</summary>
        static RectTransform Table(RectTransform card)
        {
            var rt = UIFactory.Box(card, "Table", UIFactory.Line, 20).rectTransform;
            UIFactory.Vertical(rt, 3, 3);
            return rt;
        }

        static RectTransform Row(RectTransform table)
        {
            var r = UIFactory.Empty(table, "Row");
            UIFactory.Horizontal(r, 3, 0, false);
            return r;
        }

        /// <summary>Một ô: bề rộng theo tỉ lệ weight của dòng, cao theo chữ (chữ dài thì xuống dòng).</summary>
        static RectTransform Cell(RectTransform row, string text, float weight, bool head, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = UIFactory.Box(row, "Cell", head ? HeadFill : UIFactory.Surface, 12).rectTransform;
            var v = UIFactory.Vertical(rt, 0, 0, false, TextAnchor.MiddleCenter);
            UIFactory.Pad(v, 8, 8, 14, 14);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 0;
            le.preferredWidth = 0;   // chia bề rộng chỉ theo tỉ lệ, không theo độ dài chữ
            le.flexibleWidth = weight;
            if (text != null)
                UIFactory.Label(rt, text, UIFactory.FontTiny, head ? Weight.Black : Weight.Bold, align, head ? UIFactory.Text2 : UIFactory.Text);
            return rt;
        }

        /// <summary>Kí hiệu nguyên tố và các dấu chấm electron hoá trị, đặt như hàm lewisDots của demo.</summary>
        static void LewisDots(RectTransform cell, string sym, int n)
        {
            // Khung cao cố định là con trong cột của ô, nên dòng cao đủ chỗ cho chấm trên và dưới (ô trống vẫn cao bằng).
            var box = UIFactory.Empty(cell, "Lewis");
            UIFactory.Size(box, 32 * DotScale, 32 * DotScale);
            if (sym == "") return;
            var t = UIFactory.Label(box, sym, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center);
            UIFactory.Anchor(t.rectTransform, 0, 0, 1, 1);

            // Trên, phải, dưới, trái (trục y của SVG hướng xuống). 1–4 electron: mỗi phía một; 5–8: ghép đôi lần lượt.
            var pos = new[] { new Vector2(0, -1), new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0) };
            var cnt = new int[4];
            for (int k = 0; k < n; k++) cnt[n <= 4 ? k : (k < 4 ? k : k - 4)]++;
            if (sym == "He") cnt = new[] { 0, 2, 0, 0 };
            var sprite = UIFactory.IconSprite("circle");
            for (int side = 0; side < 4; side++)
            {
                var p = pos[side];
                float cx = p.x * (sym.Length > 1 ? 16 : 12), cy = p.y * 12;
                for (int j = 0; j < cnt[side]; j++)
                {
                    float off = cnt[side] == 2 ? (j > 0 ? 3 : -3) : 0;
                    float x = cx + (p.y != 0 ? off : 0), y = cy + (p.x != 0 ? off : 0);
                    var dot = new GameObject("e", typeof(RectTransform), typeof(Image));
                    dot.transform.SetParent(box, false);
                    var img = dot.GetComponent<Image>();
                    img.sprite = sprite;
                    img.color = UIFactory.Primary;
                    img.raycastTarget = false;
                    var drt = img.rectTransform;
                    drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
                    drt.sizeDelta = Vector2.one * 3.8f * DotScale;
                    drt.anchoredPosition = new Vector2(x, -y) * DotScale;
                }
            }
        }

        /// <summary>Một dòng nguyên tử → ion: hai ô chữ và nhãn "nhường e / nhận e" ở giữa.</summary>
        static void IonRow(RectTransform card, (string Sym, string Config, string Name) from, (string Sym, string Config, string Name) to, string verb)
        {
            var row = UIFactory.Box(card, "IonRow", SoftFill, 36).rectTransform;
            var h = UIFactory.Horizontal(row, 14, 0, false);
            UIFactory.Pad(h, 22, 22, 22, 22);
            IonBox(row, from);
            var mid = UIFactory.Label(row, verb + "\n→", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, UIFactory.Purple);
            UIFactory.Width(mid, 150);
            IonBox(row, to);
        }

        static void IonBox(RectTransform row, (string Sym, string Config, string Name) ion)
        {
            var box = UIFactory.Empty(row, "Ion " + ion.Sym);
            UIFactory.Vertical(box, 4, 0, false, TextAnchor.UpperCenter);
            var le = box.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 0;
            le.preferredWidth = 0;
            le.flexibleWidth = 1;
            UIFactory.Label(box, ion.Sym, UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center);
            UIFactory.Label(box, ion.Config, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
            UIFactory.Label(box, ion.Name, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text3);
        }
    }
}
