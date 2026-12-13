using System;
using System.Linq;
using System.Text;

namespace MoleculeAR.Core
{
    /// <summary>Cấu hình electron theo phân lớp cho các nguyên tử và ion có tối đa 18 electron.</summary>
    public static class ElectronConfig
    {
        static readonly (string Name, int Capacity)[] Subshells = { ("1s", 2), ("2s", 2), ("2p", 6), ("3s", 2), ("3p", 6) };
        const string Superscripts = "⁰¹²³⁴⁵⁶⁷⁸⁹";

        /// <summary>11 → "1s²2s²2p⁶3s¹". Không có electron (H⁺) → "1s⁰".</summary>
        public static string Of(int electrons)
        {
            if (electrons < 0 || electrons > 18) throw new ArgumentOutOfRangeException(nameof(electrons));
            if (electrons == 0) return "1s⁰";
            var sb = new StringBuilder();
            foreach (var (name, capacity) in Subshells)
            {
                if (electrons == 0) break;
                int n = Math.Min(electrons, capacity);
                sb.Append(name).Append(Superscripts[n]);
                electrons -= n;
            }
            return sb.ToString();
        }

        public static string Of(Element e) => Of(Elements.Info(e).Shells.Sum());
        public static string Of(IonData ion) => Of(ion.Shells.Sum());

        /// <summary>Khí hiếm có cùng số electron ("Ne"), null nếu chưa đạt cấu hình khí hiếm.</summary>
        public static string NobleGas(int electrons) => electrons == 2 ? "He" : electrons == 10 ? "Ne" : electrons == 18 ? "Ar" : null;
    }
}
