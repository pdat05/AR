using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Câu hỏi tại chỗ: hỏi ngay sau khi ghép đúng, về chính phân tử đang nổi trên thẻ.
    /// Mọi câu đều trả lời được bằng cách quan sát mô hình AR: liên kết π là các que song song,
    /// cặp electron riêng là các chấm, liên kết phân cực có nhãn δ⁺/δ⁻.
    /// </summary>
    public sealed class InSituQuestion
    {
        public enum Kind { Pi, LonePairs, Polarity, Sigma }

        public Kind Type;
        public string PromptVi;
        public List<string> Options;
        public int Answer;
        public string ExplanationVi;

        /// <summary>Mã lưu kết quả: "AR-T04". Tách khỏi câu trắc nghiệm "Q.." để thống kê riêng.</summary>
        public static string IdFor(string taskId) => "AR-" + taskId;

        public static bool IsInSituId(string id) => id != null && id.StartsWith("AR-");

        /// <summary>
        /// Chọn loại câu theo thứ tự "dễ thấy trên mô hình": π, cặp electron riêng, phân cực, σ.
        /// <paramref name="seed"/> (thứ tự nhiệm vụ) xoay vòng để các nhiệm vụ liền nhau không hỏi cùng một kiểu.
        /// Trả về null với chất không phải phân tử cộng hóa trị (hợp chất ion, cặp thẻ phân tử).
        /// </summary>
        public static InSituQuestion For(MoleculeData m, int seed)
        {
            if (m == null || m.Kind != MoleculeKind.Covalent) return null;
            var kinds = new List<Kind>();
            if (m.Pi > 0) kinds.Add(Kind.Pi);
            if (m.LonePairs > 0) kinds.Add(Kind.LonePairs);
            kinds.Add(Kind.Polarity);
            kinds.Add(Kind.Sigma);
            var kind = kinds[((seed % kinds.Count) + kinds.Count) % kinds.Count];
            return Build(m, kind);
        }

        public static InSituQuestion Build(MoleculeData m, Kind kind)
        {
            switch (kind)
            {
                case Kind.Pi:
                    return Count(kind, $"Quan sát mô hình {m.Formula}: phân tử có bao nhiêu liên kết π?", m.Pi,
                        $"{m.Formula} có {m.Pi} liên kết π. Mỗi liên kết đôi có 1 π, liên kết ba có 2 π (các que song song trên mô hình).");
                case Kind.LonePairs:
                    return Count(kind, $"Quan sát mô hình {m.Formula}: có tất cả bao nhiêu cặp electron riêng?", m.LonePairs,
                        $"{m.Formula} có {m.LonePairs} cặp electron riêng ({LonePairsWhere(m)}), là các cặp chấm không tham gia liên kết.");
                case Kind.Polarity:
                    bool polar = m.BondPolarity == BondPolarity.Polar;
                    return new InSituQuestion
                    {
                        Type = kind,
                        PromptVi = $"Liên kết trong phân tử {m.Formula} là liên kết cộng hóa trị phân cực hay không phân cực?",
                        Options = new List<string> { "Phân cực", "Không phân cực" },
                        Answer = polar ? 0 : 1,
                        ExplanationVi = polar
                            ? "Phân cực: hai nguyên tử chênh lệch độ âm điện, cặp electron chung lệch về nguyên tử có độ âm điện lớn hơn (nhãn δ⁻ trên mô hình)."
                            : "Không phân cực: các nguyên tử có độ âm điện bằng hoặc gần bằng nhau, cặp electron chung không lệch (mô hình không có nhãn δ).",
                    };
                default:
                    return Count(Kind.Sigma, $"Quan sát mô hình {m.Formula}: phân tử có bao nhiêu liên kết σ?", m.Sigma,
                        $"{m.Formula} có {m.Sigma} liên kết σ. Giữa hai nguyên tử luôn có đúng 1 liên kết σ, dù là liên kết đơn, đôi hay ba.");
            }
        }

        /// <summary>Câu hỏi số: 4 lựa chọn liền nhau quanh đáp án, không âm, xếp tăng dần.</summary>
        static InSituQuestion Count(Kind kind, string prompt, int answer, string explanation)
        {
            int start = System.Math.Max(0, answer - 1);
            var values = Enumerable.Range(start, 4).ToList();
            return new InSituQuestion
            {
                Type = kind,
                PromptVi = prompt,
                Options = values.Select(v => v.ToString()).ToList(),
                Answer = values.IndexOf(answer),
                ExplanationVi = explanation,
            };
        }

        static string LonePairsWhere(MoleculeData m)
        {
            var parts = m.Atoms.Where(a => a.LonePairs > 0)
                .GroupBy(a => a.El)
                .Select(g => g.Count() == 1 ? $"{g.Count() * g.First().LonePairs} trên {Elements.Symbol(g.Key)}"
                                            : $"{g.Sum(a => a.LonePairs)} trên {g.Count()} nguyên tử {Elements.Symbol(g.Key)}");
            return string.Join(", ", parts);
        }
    }
}
