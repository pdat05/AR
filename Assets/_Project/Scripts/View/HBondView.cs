using MoleculeAR.AR;
using MoleculeAR.Core;
using TMPro;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Cảnh liên kết hydrogen HB-01..04 (mục 5.3): mỗi thẻ phân tử hiện mô hình của nó;
    /// khi hai thẻ gần nhau, vẽ nét đứt từ H cho đến nguyên tử nhận, hoặc báo "không có liên kết hydrogen".
    /// Mô hình của phân tử cho được xoay để H hướng về nguyên tử nhận.
    /// </summary>
    public sealed class HBondView : MonoBehaviour
    {
        MoleculeRenderer _a, _b;
        HBondDash _dash;
        TextMeshPro _label;
        HBondPairData _pair;
        string _aMol, _bMol;
        // Vị trí thẻ đã làm mượt (giảm rung do Vuforia) và nhãn đang hiện (chỉ dựng lại chuỗi khi đổi cặp).
        Vector3 _cardA, _cardB;
        bool _tracking;
        string _labelKey;

        public HBondPairData Pair => _pair;

        void EnsureParts()
        {
            if (_a == null) _a = new GameObject("MoleculeA").AddComponent<MoleculeRenderer>();
            if (_b == null) _b = new GameObject("MoleculeB").AddComponent<MoleculeRenderer>();
            _a.ApplyUserView = _b.ApplyUserView = false; // giữ hướng để nét đứt nối đúng nguyên tử
            _a.transform.SetParent(transform, false);
            _b.transform.SetParent(transform, false);
            _a.ShowPartialCharges = _b.ShowPartialCharges = true;
            if (_dash == null) _dash = ViewFactory.Ensure().Dash(transform);
            if (_label == null) _label = UIFactory.CreateWorldLabel(transform, "HBondLabel", 0.12f);
        }

        /// <summary>Cập nhật mỗi khung hình với hai thẻ phân tử (vị trí thế giới) và cặp tra trong hbonds.json.</summary>
        public void Show(MoleculeData molA, Vector3 cardA, MoleculeData molB, Vector3 cardB, HBondPairData pair, Vector3 up)
        {
            EnsureParts();
            gameObject.SetActive(true);
            _pair = pair;

            bool changed = false;
            if (_aMol != molA.Id) { _a.Clear(); _a.ShowMolecule(molA); _aMol = molA.Id; changed = true; }
            if (_bMol != molB.Id) { _b.Clear(); _b.ShowMolecule(molB); _bMol = molB.Id; changed = true; }
            if (!_tracking || changed) { _cardA = cardA; _cardB = cardB; _tracking = true; }
            else
            {
                float k = 1f - Mathf.Exp(-MoleculeRenderer.TrackLambda * Mathf.Max(1e-4f, Time.deltaTime));
                _cardA = Vector3.Lerp(_cardA, cardA, k);
                _cardB = Vector3.Lerp(_cardB, cardB, k);
            }
            cardA = _cardA;
            cardB = _cardB;
            _a.transform.position = cardA + up * MoleculeRenderer.HoverHeight;
            _b.transform.position = cardB + up * MoleculeRenderer.HoverHeight;

            if (pair == null || !pair.HasBond)
            {
                _a.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(cardB - cardA, up), up);
                _b.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(cardA - cardB, up), up);
                _dash.gameObject.SetActive(false);
                SetLabel(pair == null ? "none" : "no:" + pair.Id,
                    pair == null ? "Cặp này chưa có trong bài học." : "Không có liên kết hydrogen\n" + pair.ExplanationVi,
                    new Color(1f, 0.8f, 0.5f));
                _label.transform.position = (_a.transform.position + _b.transform.position) * 0.5f + up * 0.05f;
                return;
            }

            // Xác định renderer nào là phân tử cho (khi hai phân tử giống nhau thì A cho).
            bool aIsDonor = molA.Id == pair.DonorMolecule;
            var donorR = aIsDonor ? _a : _b;
            var accR = aIsDonor ? _b : _a;
            var donor = aIsDonor ? molA : molB;
            var acceptor = aIsDonor ? molB : molA;

            // Xoay phân tử cho để vector (nguyên tử nặng → H) chỉ về phía nguyên tử nhận.
            var hLocal = donor.Atoms[pair.DonorH].Pos.ToUnity() - donor.Atoms[pair.DonorHeavy].Pos.ToUnity();
            var toAcc = accR.transform.position - donorR.transform.position;
            donorR.transform.rotation = Quaternion.FromToRotation(hLocal.normalized, toAcc.normalized);
            // Phân tử nhận hướng cặp electron riêng (ngược các liên kết) về phía H.
            var accAtom = acceptor.Atoms[pair.AcceptorAtom].Pos.ToUnity();
            var bondSum = Vector3.zero;
            foreach (var b in acceptor.Bonds)
            {
                if (b.A != pair.AcceptorAtom && b.B != pair.AcceptorAtom) continue;
                int o = b.A == pair.AcceptorAtom ? b.B : b.A;
                bondSum += (acceptor.Atoms[o].Pos.ToUnity() - accAtom).normalized;
            }
            var lonePairDir = bondSum.sqrMagnitude > 1e-4f ? -bondSum.normalized : Vector3.left;
            accR.transform.rotation = Quaternion.FromToRotation(lonePairDir, -toAcc.normalized);

            var hWorld = donorR.ContentRoot.TransformPoint(donor.Atoms[pair.DonorH].Pos.ToUnity());
            var accWorld = accR.ContentRoot.TransformPoint(accAtom);
            var dir = (accWorld - hWorld).normalized;
            _dash.Setup(hWorld + dir * 0.006f, accWorld - dir * 0.01f);
            SetLabel("yes:" + pair.Id, "Liên kết hydrogen\n" + pair.ExplanationVi, HBondDash.DashColor);
            _label.transform.position = (hWorld + accWorld) * 0.5f + up * 0.035f;
        }

        void SetLabel(string key, string text, Color color)
        {
            if (_labelKey == key) return;
            _labelKey = key;
            _label.text = text;
            _label.color = color;
        }

        public void Hide()
        {
            _pair = null;
            _tracking = false;
            gameObject.SetActive(false);
        }
    }
}
