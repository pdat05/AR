using System.Collections.Generic;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Lưới tinh thể NaCl 3 × 3 × 3 (phụ lục B): ô (i, j, k) từ −1 đến 1,
    /// tổng chẵn là Cl⁻ (13 ion), tổng lẻ là Na⁺ (14 ion). Tọa độ Å.
    /// </summary>
    public static class CrystalLayout
    {
        public struct Site
        {
            public string IonId;
            public Vector3 Position;
            public int I, J, K;
        }

        public static List<Site> Generate(CrystalData c)
        {
            var sites = new List<Site>();
            int h = c.HalfExtent;
            for (int i = -h; i <= h; i++)
            for (int j = -h; j <= h; j++)
            for (int k = -h; k <= h; k++)
            {
                bool even = ((i + j + k) % 2 + 2) % 2 == 0;
                sites.Add(new Site
                {
                    IonId = even ? c.EvenIon : c.OddIon,
                    Position = new Vector3(i, j, k) * c.Step,
                    I = i, J = j, K = k,
                });
            }
            return sites;
        }
    }
}
