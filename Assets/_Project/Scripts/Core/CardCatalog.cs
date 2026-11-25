using System.Collections.Generic;

namespace MoleculeAR.Core
{
    /// <summary>Bộ 21 thẻ (mục 6). Tên target trong Vuforia trùng với mã thẻ.</summary>
    public static class CardCatalog
    {
        public static readonly string[] CoreAtomCards =
        {
            "H-A", "H-B", "H-C", "H-D", "O-A", "O-B", "C-A", "C-B", "N-A", "N-B", "Cl-A", "Cl-B",
        };

        public static readonly string[] ExtendedAtomCards = { "HP-A", "Na-A", "Na-B", "Mg-A" };

        public static readonly string[] MoleculeCards = { "M-H2O-A", "M-H2O-B", "M-NH3-A", "M-HF-A", "M-CH4-A" };

        public static IEnumerable<string> AtomCards
        {
            get
            {
                foreach (var c in CoreAtomCards) yield return c;
                foreach (var c in ExtendedAtomCards) yield return c;
            }
        }

        public static IEnumerable<string> All
        {
            get
            {
                foreach (var c in AtomCards) yield return c;
                foreach (var c in MoleculeCards) yield return c;
            }
        }

        /// <summary>Chiều rộng khai báo trong Target Manager, mét (vùng marker 6 × 6 cm).</summary>
        public const float MarkerWidthMeters = 0.06f;
        /// <summary>Cạnh thẻ in, mét.</summary>
        public const float CardSizeMeters = 0.07f;
        /// <summary>Số target theo dõi đồng thời tối đa.</summary>
        public const int MaxSimultaneous = 5;
    }
}
