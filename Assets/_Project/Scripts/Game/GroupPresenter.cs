using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using MoleculeAR.View;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Mô hình hoàn chỉnh của một nhóm thẻ hợp lệ: đặt ở trung điểm các thẻ, cao hơn mặt thẻ 8 cm,
    /// xoay theo yaw của thẻ trung tâm (mục 8.5), phát hiệu ứng khi vừa ghép.
    /// </summary>
    public sealed class GroupPresenter
    {
        readonly GameObject _root;
        readonly MoleculeRenderer _renderer;
        readonly BondAnimator _animator;
        readonly YawTracker _yaw = new YawTracker();
        /// <summary>Thẻ ghép (công thức chất) nằm trên mặt bàn giữa các thẻ thành phần, như video mẫu.</summary>
        readonly CardFace _face;
        /// <summary>Khung kín quanh thẻ ghép, con của thẻ ghép nên lật, ẩn cùng thẻ.</summary>
        readonly CardHighlight _frame;
        JudgeState _border = JudgeState.Ok;
        bool _faceReady;
        float _footprint = 0.08f;
        /// <summary>
        /// Mô hình lùi về phía mép trên chữ của thẻ ghép để không che công thức (chỗ số chỉ số như 2 trong MgCl₂).
        /// Mô hình trên từng thẻ đơn thì nằm giữa thẻ, vì thẻ đơn chỉ có một ký hiệu nguyên tố.
        /// </summary>
        const float ModelBack = MoleculeRenderer.ModelBack;
        /// <summary>Khoảng hở tối thiểu giữa điểm thấp nhất của mô hình và mặt thẻ, mét.</summary>
        const float ModelGap = 0.012f;
        /// <summary>Độ cao tâm mô hình trên mặt thẻ: đủ để phần dưới mô hình không chạm thẻ.</summary>
        float _lift = MoleculeRenderer.HoverHeight;
        readonly List<string> _cardIds = new List<string>();
        string _moleculeId;
        string _anchorId;
        Vector3 _baseForward;
        Vector3 _lastPosition;
        bool _placed;

        public GroupPresenter(string key, Transform parent)
        {
            _root = new GameObject("Model " + key);
            _root.transform.SetParent(parent, false);
            _renderer = _root.AddComponent<MoleculeRenderer>();
            _animator = _root.AddComponent<BondAnimator>();
            _face = CardFace.CreateMerged(_root.transform);
            _frame = CardHighlight.Create(_face.transform);
            _frame.SetJudge(_border);
            _face.SetVisible(false);
        }

        public void Update(CardGroup group, ValidationResult stable, MoleculeDatabase db, CardRegistry registry)
        {
            _cardIds.Clear();
            foreach (var n in group.Nodes) _cardIds.Add(n.CardId);
            var anchor = registry.Get(group.AnchorNode.CardId);
            var up = anchor != null ? anchor.Rotation * Vector3.up : Vector3.up;
            var forward = anchor != null ? anchor.Rotation * Vector3.forward : Vector3.forward;

            if (_moleculeId != stable.MoleculeId)
            {
                _moleculeId = stable.MoleculeId;
                _anchorId = group.AnchorNode.CardId;
                _baseForward = forward;
                _yaw.SetBase(0f);
                var cards = new List<(Element, Vector3)>();
                foreach (var n in group.Nodes)
                {
                    var e = registry.Get(n.CardId);
                    if (e != null) cards.Add((n.Element, e.Position + up * MoleculeRenderer.HoverHeight));
                }
                _lift = LiftFor(_moleculeId, db);
                Place(group, up, forward);
                PlaceFace(group, up);
                var m = db.Molecule(_moleculeId);
                if (m != null)
                {
                    _renderer.ShowMolecule(m);
                    _animator.PlayMolecule(m, cards);
                    var fc = CardFace.MoleculeContent(m, m.Formula, m.Charge != 0 ? "Ion" : "Phân tử", CardFace.MoleculeColor);
                    _face.SetContent(fc.Number, fc.Mass, fc.Big, fc.Name, fc.Foot, fc.Band);
                    float extent = 0f;
                    foreach (var a in m.Atoms) extent = Mathf.Max(extent, a.Pos.ToUnity().magnitude + Elements.Info(a.El).DisplayRadius);
                    _footprint = Mathf.Clamp(extent * 2f * MoleculeRenderer.MoleculeScale, 0.035f, 0.12f);
                    _faceReady = true;
                    _face.SetVisible(true);
                }
                else
                {
                    var c = db.Ionic(_moleculeId);
                    if (c != null)
                    {
                        _renderer.ShowIonic(c, db);
                        _animator.PlayIonic(c, db, cards);
                        _face.SetContent("Hợp chất ion", "", c.Formula, c.NameVi, "Liên kết ion", CardFace.IonicColor);
                        _footprint = 0.09f;
                        _faceReady = true;
                        _face.SetVisible(true);
                    }
                    else { _faceReady = false; _face.SetVisible(false); }
                }
            }
            else if (_anchorId != group.AnchorNode.CardId)
            {
                _anchorId = group.AnchorNode.CardId;
                _baseForward = forward;
                _yaw.SetBase(0f);
            }
            Place(group, up, forward);
            PlaceFace(group, up);
            _frame.transform.localRotation = _face.Turn; // dấu ✓ ✕ ở góc trên phải theo chiều chữ
            _face.SetModelShadow(_renderer.AtHome ? _footprint * _renderer.ViewScale : 0f, new Vector2(0f, ModelBack));
        }

        /// <summary>Độ cao tâm mô hình để phần thấp nhất của mô hình vẫn cách mặt thẻ ModelGap.</summary>
        static float LiftFor(string id, MoleculeDatabase db)
        {
            float depth = 0f;
            var m = db.Molecule(id);
            if (m != null)
                foreach (var a in m.Atoms) depth = Mathf.Max(depth, (a.Pos.ToUnity().magnitude + Elements.Info(a.El).DisplayRadius) * MoleculeRenderer.MoleculeScale);
            else if (db.Ionic(id) is IonicCompoundData c) depth = MoleculeRenderer.IonicDepth(c, db);
            return Mathf.Max(MoleculeRenderer.HoverHeight, depth + ModelGap);
        }

        void Place(CardGroup group, Vector3 up, Vector3 forward)
        {
            var baseFwd = Vector3.ProjectOnPlane(_baseForward, up);
            var curFwd = Vector3.ProjectOnPlane(forward, up);
            float delta = baseFwd.sqrMagnitude > 1e-6f && curFwd.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(baseFwd, curFwd, up) : 0f;
            float applied = _yaw.Update(delta);
            var look = baseFwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(baseFwd.normalized, up) : Quaternion.identity;
            var targetRot = Quaternion.AngleAxis(applied, up) * look;
            // Lùi về phía mép trên chữ của thẻ ghép (thẻ ghép tự xoay chữ về phía người nhìn).
            _lastPosition = group.Centroid.ToUnity() + up * _lift + targetRot * (_face.Turn * new Vector3(0f, 0f, ModelBack));
            MoleculeRenderer.Follow(_root.transform, _lastPosition, targetRot, ref _placed);
        }

        /// <summary>Thẻ ghép nằm đúng trọng tâm nhóm trên mặt bàn, không theo độ trễ / độ lệch của mô hình phía trên.</summary>
        void PlaceFace(CardGroup group, Vector3 up)
        {
            var t = _root.transform;
            var p = group.Centroid.ToUnity() + up * CardFace.MergedLift;
            _face.SetBasePosition(Quaternion.Inverse(t.rotation) * (p - t.position));
        }

        public float SecondsSinceAnyCardLost(CardRegistry registry)
        {
            float worst = 0f;
            foreach (var id in _cardIds)
            {
                var e = registry.Get(id);
                if (e == null) continue;
                worst = Mathf.Max(worst, registry.SecondsSinceLost(e));
            }
            // Nhóm tách ra mà không có thẻ nào mất: giải tán ngay.
            return worst <= 0f ? float.MaxValue : worst;
        }

        OrbitalView _orbital;
        bool _modelHidden;

        /// <summary>Ẩn mô hình nhỏ (vẫn giữ thẻ ghép), ví dụ khi tinh thể NaCl đang mở phía trên nhóm thẻ.</summary>
        public void SetModelHidden(bool hidden)
        {
            _modelHidden = hidden;
            ApplyHidden();
        }

        /// <summary>
        /// Viền thẻ ghép theo kết quả: khung kín đậm và viền sáng cùng màu (xanh đúng, vàng chưa đủ, đỏ sai),
        /// dấu ✓ ✕ ở góc trên phải để vẫn nhận ra khi không phân biệt được màu.
        /// </summary>
        public void SetBorder(JudgeState state)
        {
            _border = state == JudgeState.None ? JudgeState.Ok : state;
            _frame.SetJudge(_border);
            _face.SetGlowColor(CardHighlight.JudgeColor(_border));
        }

        /// <summary>Hoạt động xen phủ orbital: hiện orbital của chất thay cho mô hình bi–que; null thì trở lại bi–que.</summary>
        public void SetOrbital(MoleculeData m)
        {
            if (m == null) { if (_orbital != null) _orbital.Clear(); }
            else
            {
                if (_orbital == null)
                {
                    var go = new GameObject("Orbital");
                    go.transform.SetParent(_root.transform, false);
                    _orbital = go.AddComponent<OrbitalView>();
                }
                _orbital.Show(m);
            }
            ApplyHidden();
        }

        void ApplyHidden() => _renderer.Suppressed = _modelHidden || (_orbital != null && _orbital.CurrentId != null);

        public void SetAlpha(float a)
        {
            _renderer.SetAlpha(a);
            // Đang mờ dần vì mất thẻ: cất thẻ ghép, mặt các thẻ còn thấy trở lại bình thường.
            _face.SetVisible(_faceReady && a >= 0.999f);
        }

        public void Destroy()
        {
            if (_orbital != null) _orbital.Clear();
            _animator.Stop();
            _renderer.Clear();
            Object.Destroy(_root);
        }
    }
}
