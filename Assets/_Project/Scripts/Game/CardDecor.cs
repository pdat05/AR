using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Phần hiển thị gắn với một thẻ: nguyên tử nổi (AT), mô hình lớp electron (BR), mô hình phân tử của thẻ phân tử,
    /// khung CardHighlight theo trạng thái, nhãn mảnh đã khóa.
    /// </summary>
    public sealed class CardDecor
    {
        /// <summary>
        /// Mô hình nổi sát thẻ nhưng lùi về phía mép trên (ModelBack), để không che ký hiệu và công thức in giữa thẻ.
        /// Nhìn nghiêng thì vật càng cao càng trông lùi ra sau, nên chỉ nâng vừa đủ để phần dưới mô hình không chạm thẻ.
        /// </summary>
        static readonly Vector3 AtomSpot = new Vector3(0f, 0.03f, MoleculeRenderer.ModelBack);
        /// <summary>Mô hình lớp electron: vòng ngoài nghiêng 20° nên cần cao hơn một chút để không cắt mặt thẻ.</summary>
        static readonly Vector3 ShellSpot = new Vector3(0f, 0.04f, MoleculeRenderer.ModelBack);
        /// <summary>Phân tử của thẻ phân tử có nguyên tử nằm dưới tâm nên nâng cao hơn nguyên tử đơn.</summary>
        static readonly Vector3 MoleculeSpot = new Vector3(0f, MoleculeRenderer.HoverHeight, MoleculeRenderer.ModelBack);

        readonly string _cardId;
        readonly GameObject _root;
        readonly MoleculeRenderer _model;
        readonly IonTransferView _ion;
        /// <summary>Mặt thẻ đang ghi ion (Na⁺) sau khi nhường/nhận electron: cất thẻ thì trả về mặt thẻ nguyên tử.</summary>
        bool _ionFace;
        float _footprint;
        bool _bob, _spotInit;
        Vector3 _spotBase = AtomSpot, _spot;
        CardHighlight _highlight;
        TextMeshPro _lockLabel;

        public CardDecor(string cardId, Transform parent)
        {
            _cardId = cardId;
            _root = new GameObject("Card " + cardId);
            _root.transform.SetParent(parent, false);
            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(_root.transform, false);
            modelGo.transform.localPosition = AtomSpot;
            _model = modelGo.AddComponent<MoleculeRenderer>();
            _ion = modelGo.AddComponent<IonTransferView>();
        }

        /// <summary>Hiệu ứng nhường/nhận electron đang chạy trên thẻ này.</summary>
        public bool TransferPlaying => _ion.IsPlaying;

        /// <summary>
        /// Mô hình lớp electron của hoạt động nhường/nhận electron. Đi qua IonTransferView thay cho ShowShells,
        /// để mô hình ion đã tạo không bị vẽ đè lại thành nguyên tử.
        /// </summary>
        public void ShowIonAtom(Element e)
        {
            _model.gameObject.SetActive(true);
            _bob = false;
            _spotBase = ShellSpot;
            _footprint = 0.035f;
            _ion.ShowAtom(e);
        }

        /// <summary>Chạy hiệu ứng thành ion và đổi mặt thẻ sang ký hiệu ion (Na⁺) với lớp electron mới (2 · 8).</summary>
        public void PlayTransfer(IonData ion, System.Action onDone)
        {
            _ion.Play(ion, onDone);
            var face = CardFace.For(_cardId);
            if (face == null) return;
            var c = CardFace.ContentFor(_cardId);
            face.SetContent(c.Number, c.Mass, ion.Label, "Ion " + c.Name, string.Join(" · ", ion.Shells), c.Band);
            _ionFace = true;
        }

        void RestoreFace()
        {
            if (!_ionFace) return;
            _ionFace = false;
            var face = CardFace.For(_cardId);
            if (face == null) return;
            var c = CardFace.ContentFor(_cardId);
            face.SetContent(c.Number, c.Mass, c.Big, c.Name, c.Foot, c.Band);
        }

        public void Place(Vector3 position, Quaternion rotation)
        {
            // Vị trí thẻ đã qua CardPoseFilter: làm mượt thêm lần nữa thì khung và mô hình chạy sau mặt thẻ khi kéo nhanh.
            _root.transform.SetPositionAndRotation(position, rotation);
            // Mô hình nổi ngay giữa thẻ,
            // lơ lửng nhè nhẹ (biên độ 2,5 mm, chu kỳ 3 giây) và đổ bóng xuống mặt thẻ ảo ngay bên dưới.
            var face = CardFace.For(_cardId);
            var target = (face != null ? face.Turn : Quaternion.identity) * _spotBase;
            if (_bob) target += new Vector3(0f, 0.0025f * Mathf.Sin(Time.time * 2.1f + _cardId.GetHashCode() % 7), 0f);
            _spot = _spotInit ? Vector3.Lerp(_spot, target, 1f - Mathf.Exp(-10f * Time.deltaTime)) : target;
            _spotInit = true;
            _model.transform.localPosition = _spot;
            if (face != null)
                face.SetModelShadow(_footprint > 0f && _model.AtHome ? _footprint * _model.ViewScale : 0f, new Vector2(_spotBase.x, _spotBase.z));
        }

        public void ShowAtom(Element e, bool visible)
        {
            _model.gameObject.SetActive(visible);
            _bob = true;
            _spotBase = AtomSpot;
            _footprint = visible ? Elements.Info(e).DisplayRadius * 2f * MoleculeRenderer.MoleculeScale * 1.25f : 0f;
            if (visible) _model.ShowAtom(e);
        }

        public void ShowShells(Element e)
        {
            if (_ionFace || _ion.IsPlaying) { _ion.ResetToAtom(); RestoreFace(); }
            _model.gameObject.SetActive(true);
            _bob = false;
            _spotBase = ShellSpot;
            _footprint = 0.035f;   // bóng của hạt nhân
            _model.ShowShells(e);
        }

        public void ShowMolecule(MoleculeData m)
        {
            if (m == null) return;
            _model.gameObject.SetActive(true);
            _bob = true;
            _spotBase = MoleculeSpot;
            _footprint = 0.075f;
            _model.ShowMolecule(m);
        }

        OrbitalView _orbital;

        /// <summary>Thẻ phân tử (HF) trong hoạt động xen phủ orbital: orbital thay cho mô hình bi–que; null thì trở lại.</summary>
        public void ShowOrbital(MoleculeData m)
        {
            if (m == null)
            {
                if (_orbital == null || _orbital.CurrentId == null) return;
                _orbital.Clear();
                _model.Suppressed = false;
                return;
            }
            if (_orbital == null)
            {
                var go = new GameObject("Orbital");
                go.transform.SetParent(_model.transform, false);
                _orbital = go.AddComponent<OrbitalView>();
            }
            _orbital.Show(m);
            _model.Suppressed = _orbital.CurrentId != null;
        }

        public void HideModel()
        {
            _model.gameObject.SetActive(false);
            _footprint = 0f;
            CardFace.For(_cardId)?.SetModelShadow(0f, Vector2.zero);
        }

        CardHighlight Highlight()
        {
            if (_highlight != null) return _highlight;
            _highlight = ViewFactory.Ensure().Highlight(_root.transform);
            _highlight.Outset = -0.0035f; // khung nằm trong mép thẻ in: thẻ đặt sát nhau vẫn là các khung riêng
            return _highlight;
        }

        public void SetHighlight(ValidationState state) => Highlight().SetState(state);

        /// <summary>Khung kín một màu quanh riêng thẻ này.</summary>
        public void SetBox(Color c)
        {
            var face = CardFace.For(_cardId);
            Highlight().transform.localRotation = face != null ? face.Turn : Quaternion.identity;
            _highlight.SetBox(c);
        }

        /// <summary>Bỏ khung quanh thẻ (thẻ thuộc chất đã ghép: viền màu chỉ bao thẻ ghép).</summary>
        public void ClearHighlight() => _highlight?.Hide();

        /// <summary>Khung chấm của chế độ Bài học, dấu ✓ ✕ quay theo chiều chữ trên mặt thẻ ảo.</summary>
        public void SetJudge(JudgeState state)
        {
            Highlight();
            var face = CardFace.For(_cardId);
            _highlight.transform.localRotation = face != null ? face.Turn : Quaternion.identity;
            _highlight.SetJudge(state);
        }

        public void SetLocked(LockedFragment fragment)
        {
            if (fragment == null)
            {
                if (_lockLabel != null) _lockLabel.gameObject.SetActive(false);
                return;
            }
            if (_lockLabel == null)
            {
                _lockLabel = UIFactory.CreateWorldLabel(_root.transform, "LockLabel", 0.1f);
                _lockLabel.transform.localPosition = new Vector3(0, 0.02f, -0.05f);
                _lockLabel.color = UIFactory.Warn;
            }
            _lockLabel.gameObject.SetActive(true);
            _lockLabel.text = "Đã khóa +" + string.Join(" ", System.Linq.Enumerable.Select(fragment.Counts, kv => kv.Value + " " + Elements.Symbol(kv.Key)));
        }

        public void Destroy()
        {
            if (_orbital != null) _orbital.Clear();
            _ion.ResetToAtom();
            RestoreFace();
            CardFace.For(_cardId)?.SetModelShadow(0f, Vector2.zero);
            _model.Clear();
            if (_highlight != null) ViewFactory.Ensure().Release(_highlight);
            Object.Destroy(_root);
        }
    }
}
