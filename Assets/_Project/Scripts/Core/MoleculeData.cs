using System;
using System.Collections.Generic;
using System.Numerics;

namespace MoleculeAR.Core
{
    public enum MoleculeKind { Covalent, IonicUnit, MoleculeCard }

    public enum BondPolarity { Nonpolar, Polar }

    /// <summary>Một nguyên tử trong mô hình, tọa độ đơn vị Å (mục 5.4).</summary>
    public sealed class AtomData
    {
        public Element El;
        public Vector3 Pos;
        public int LonePairs;
    }

    public sealed class BondData
    {
        public int A, B;
        public int Order = 1;
        /// <summary>Có một liên kết cho–nhận trong liên kết này.</summary>
        public bool Dative;
        /// <summary>Chỉ số nguyên tử cho cặp electron (khi Dative).</summary>
        public int Donor = -1;
    }

    /// <summary>Bản ghi trong molecules.json (mục 5.4).</summary>
    public sealed class MoleculeData
    {
        public string Id;
        public string Code;          // "MO-04"
        public string Formula;       // "H₂O"
        public string NameVi;
        public MoleculeKind Kind;
        public string ChapterLesson; // octet, ionic, covalent, hbond
        public List<AtomData> Atoms = new List<AtomData>();
        public List<BondData> Bonds = new List<BondData>();
        public int Sigma;
        public int Pi;
        public int LonePairs;
        public BondPolarity BondPolarity;
        public string ShapeVi;
        public string LewisSprite;
        /// <summary>Kiểu xen phủ orbital minh hoạ ở bài 12: "ss", "sp", "pp" (σ) hoặc "pi"; null nếu không dùng.</summary>
        public string Overlap;
        public int Charge;
        public bool NeedsAssemblyLock;
        public string NoteVi;
        /// <summary>Có thể ghép từ thẻ nguyên tử (không phải chỉ dùng trên thẻ phân tử như HF).</summary>
        public bool Assemblable => Kind != MoleculeKind.MoleculeCard;

        /// <summary>Δχ lớn nhất giữa hai nguyên tử liên kết với nhau.</summary>
        public float MaxDeltaChi
        {
            get
            {
                float best = 0f;
                foreach (var b in Bonds)
                {
                    float d = Math.Abs(Elements.Info(Atoms[b.A].El).Electronegativity - Elements.Info(Atoms[b.B].El).Electronegativity);
                    if (d > best) best = d;
                }
                return best;
            }
        }

        /// <summary>Chỉ số nguyên tử trung tâm: nguyên tử có nhiều liên kết nhất (từ 2 trở lên), -1 nếu không có.</summary>
        public int CentralAtomIndex
        {
            get
            {
                int best = -1, bestDeg = 1;
                for (int i = 0; i < Atoms.Count; i++)
                {
                    int deg = 0;
                    foreach (var b in Bonds) if (b.A == i || b.B == i) deg++;
                    if (deg > bestDeg) { bestDeg = deg; best = i; }
                }
                return best;
            }
        }
    }

    /// <summary>Một ion trong ionic.json (mục 5.2, phụ lục A).</summary>
    public sealed class IonData
    {
        public string Id;       // "Na+"
        public string Label;    // "Na⁺"
        public Element El;
        public int Charge;
        /// <summary>Bán kính ion thật, Å; hiển thị nhân 0,6.</summary>
        public float Radius;
        /// <summary>Lớp electron sau khi tạo ion.</summary>
        public int[] Shells;
        public string EquationVi; // "Na → Na⁺ + 1e"
    }

    public sealed class IonPlacement
    {
        public string IonId;
        public float X;
    }

    public sealed class ElectronTransfer
    {
        public int From, To, Electrons;
    }

    /// <summary>Sơ đồ hợp chất ion IF-01..04 (mục 5.2). Không vẽ liên kết như phân tử.</summary>
    public sealed class IonicCompoundData
    {
        public string Id;
        public string Code;
        public string Formula;
        public string NameVi;
        public List<IonPlacement> Ions = new List<IonPlacement>();
        /// <summary>Cặp thẻ nối nhau khi ghép (dùng làm mẫu cho bộ kiểm tra).</summary>
        public List<(int A, int B)> Links = new List<(int A, int B)>();
        public List<ElectronTransfer> Transfers = new List<ElectronTransfer>();
        public string TransferVi;
        public float DeltaChi;
        public string NoteVi;
    }

    public sealed class CrystalData
    {
        public string Id = "CR-01";
        public float Step = 2.82f;
        public int HalfExtent = 1;
        public string EvenIon = "Cl-";
        public string OddIon = "Na+";
    }

    /// <summary>Thẻ phân tử dùng cho liên kết hydrogen (mục 5.3).</summary>
    public sealed class MoleculeCardData
    {
        public string CardId;
        public string MoleculeId;
    }

    public sealed class HBondPairData
    {
        public string Id;            // "HB-01"
        public string MoleculeA, MoleculeB;
        public bool HasBond;
        public string DonorMolecule; // mã phân tử chứa H cho
        public int DonorH = -1;      // chỉ số H trong phân tử cho
        public int DonorHeavy = -1;  // nguyên tử N/O/F gắn với H
        public string AcceptorMolecule;
        public int AcceptorAtom = -1;
        public string ExplanationVi;
    }

    public sealed class QuizTaskData
    {
        public string TaskId;
        public string Lesson;
        public string PromptVi;
        public List<string> AcceptedIds = new List<string>();
        /// <summary>3 mức gợi ý: khái niệm, số nguyên tử, thẻ cần dùng (mục 10.3).</summary>
        public List<string> HintsVi = new List<string>();
        public bool RequiresAssemblyLock;
        public bool UsesMoleculeCards;
    }

    public sealed class QuizQuestionData
    {
        public string Id;
        public string Lesson;
        public string Level; // biet, hieu, vandung
        public string PromptVi;
        public List<string> Options = new List<string>();
        public int Answer;
        public string ExplanationVi;
    }

    public sealed class LessonData
    {
        public string Id;
        public string TitleVi;
        public string SummaryVi;
        public List<string> TaskIds = new List<string>();
        public List<string> QuestionIds = new List<string>();
    }
}
