using System;
using System.Collections.Generic;

namespace MoleculeAR.Core
{
    /// <summary>Nguyên tố có thẻ hoặc có trong dữ liệu (mục 7.4).</summary>
    public enum Element { H, HPlus, C, N, O, F, Cl, Na, Mg }

    /// <summary>Thông tin hiển thị và hóa học của một nguyên tố (mục 4.3).</summary>
    public sealed class ElementInfo
    {
        public Element Element;
        /// <summary>Ký hiệu hiển thị, ví dụ "Cl", "H⁺".</summary>
        public string Symbol;
        /// <summary>Tên tiếng Việt.</summary>
        public string NameVi;
        /// <summary>Màu CPK (Jmol) dạng "#RRGGBB".</summary>
        public string ColorHex;
        /// <summary>Bán kính hiển thị theo quy ước app, đơn vị Å.</summary>
        public float DisplayRadius;
        public float Electronegativity;
        /// <summary>Số electron trên từng lớp, ví dụ Cl = {2, 8, 7}.</summary>
        public int[] Shells;
        public int ValenceElectrons;
        /// <summary>Đầu mút: chỉ nhận một cạnh trong đồ thị (mục 8.2 bước 4).</summary>
        public bool IsTerminal;
        /// <summary>Số cạnh tối đa trước khi báo OverBonded (mục 8.3 bước 4); 0 = không giới hạn ở bước này.</summary>
        public int MaxBonds;
        /// <summary>Số electron mục tiêu: 8, riêng H là 2, H⁺ là 2 sau khi nhận cặp.</summary>
        public int OctetTarget;
        public bool IsMetal;
    }

    public static class Elements
    {
        static readonly Dictionary<Element, ElementInfo> Table = new Dictionary<Element, ElementInfo>
        {
            [Element.H] = new ElementInfo { Element = Element.H, Symbol = "H", NameVi = "Hydrogen", ColorHex = "#FFFFFF", DisplayRadius = 0.25f, Electronegativity = 2.20f, Shells = new[] { 1 }, ValenceElectrons = 1, IsTerminal = true, MaxBonds = 1, OctetTarget = 2 },
            [Element.HPlus] = new ElementInfo { Element = Element.HPlus, Symbol = "H⁺", NameVi = "Ion hydrogen", ColorHex = "#FFFFFF", DisplayRadius = 0.18f, Electronegativity = 2.20f, Shells = new int[0], ValenceElectrons = 0, IsTerminal = true, MaxBonds = 1, OctetTarget = 2 },
            [Element.C] = new ElementInfo { Element = Element.C, Symbol = "C", NameVi = "Carbon", ColorHex = "#909090", DisplayRadius = 0.38f, Electronegativity = 2.55f, Shells = new[] { 2, 4 }, ValenceElectrons = 4, IsTerminal = false, MaxBonds = 4, OctetTarget = 8 },
            [Element.N] = new ElementInfo { Element = Element.N, Symbol = "N", NameVi = "Nitrogen", ColorHex = "#3050F8", DisplayRadius = 0.36f, Electronegativity = 3.04f, Shells = new[] { 2, 5 }, ValenceElectrons = 5, IsTerminal = false, MaxBonds = 3, OctetTarget = 8 },
            [Element.O] = new ElementInfo { Element = Element.O, Symbol = "O", NameVi = "Oxygen", ColorHex = "#FF0D0D", DisplayRadius = 0.34f, Electronegativity = 3.44f, Shells = new[] { 2, 6 }, ValenceElectrons = 6, IsTerminal = false, MaxBonds = 2, OctetTarget = 8 },
            [Element.F] = new ElementInfo { Element = Element.F, Symbol = "F", NameVi = "Fluorine", ColorHex = "#90E050", DisplayRadius = 0.30f, Electronegativity = 3.98f, Shells = new[] { 2, 7 }, ValenceElectrons = 7, IsTerminal = true, MaxBonds = 1, OctetTarget = 8 },
            [Element.Cl] = new ElementInfo { Element = Element.Cl, Symbol = "Cl", NameVi = "Chlorine", ColorHex = "#1FF01F", DisplayRadius = 0.50f, Electronegativity = 3.16f, Shells = new[] { 2, 8, 7 }, ValenceElectrons = 7, IsTerminal = true, MaxBonds = 1, OctetTarget = 8 },
            [Element.Na] = new ElementInfo { Element = Element.Na, Symbol = "Na", NameVi = "Sodium", ColorHex = "#AB5CF2", DisplayRadius = 0.60f, Electronegativity = 0.93f, Shells = new[] { 2, 8, 1 }, ValenceElectrons = 1, IsTerminal = true, MaxBonds = 1, OctetTarget = 8, IsMetal = true },
            [Element.Mg] = new ElementInfo { Element = Element.Mg, Symbol = "Mg", NameVi = "Magnesium", ColorHex = "#8AFF00", DisplayRadius = 0.55f, Electronegativity = 1.31f, Shells = new[] { 2, 8, 2 }, ValenceElectrons = 2, IsTerminal = false, MaxBonds = 2, OctetTarget = 8, IsMetal = true },
        };

        public static ElementInfo Info(Element e) => Table[e];
        public static string Symbol(Element e) => Table[e].Symbol;
        public static bool IsTerminal(Element e) => Table[e].IsTerminal;
        public static IEnumerable<ElementInfo> All => Table.Values;

        /// <summary>Đọc ký hiệu từ JSON hoặc mã thẻ: "H", "H+", "HP", "H⁺", "Cl"...</summary>
        public static Element Parse(string s)
        {
            if (TryParse(s, out var e)) return e;
            throw new FormatException("Không nhận ra nguyên tố: " + s);
        }

        public static bool TryParse(string s, out Element e)
        {
            switch ((s ?? "").Trim())
            {
                case "H": e = Element.H; return true;
                case "H+": case "HP": case "H⁺": case "HPlus": e = Element.HPlus; return true;
                case "C": e = Element.C; return true;
                case "N": e = Element.N; return true;
                case "O": e = Element.O; return true;
                case "F": e = Element.F; return true;
                case "Cl": e = Element.Cl; return true;
                case "Na": e = Element.Na; return true;
                case "Mg": e = Element.Mg; return true;
                default: e = Element.H; return false;
            }
        }

        /// <summary>Lấy nguyên tố từ mã thẻ nguyên tử, ví dụ "Cl-B" → Cl, "HP-A" → H⁺.</summary>
        public static bool TryParseCardId(string cardId, out Element e)
        {
            e = Element.H;
            if (string.IsNullOrEmpty(cardId) || cardId.StartsWith("M-")) return false;
            int dash = cardId.LastIndexOf('-');
            return TryParse(dash > 0 ? cardId.Substring(0, dash) : cardId, out e);
        }

        /// <summary>Nhãn khóa ổn định cho cặp nguyên tố, không phụ thuộc thứ tự: "C-H", "H-O".</summary>
        public static string PairKey(Element a, Element b)
        {
            if (a > b) { var t = a; a = b; b = t; }
            return a + "-" + b;
        }
    }
}
