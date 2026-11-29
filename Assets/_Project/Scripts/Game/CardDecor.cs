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
        readonly GameObject _root;
        readonly MoleculeRenderer _model;
        CardHighlight _highlight;
        TextMeshPro _lockLabel;
        bool _placed;

        public CardDecor(string cardId, Transform parent)
        {
            _root = new GameObject("Card " + cardId);
            _root.transform.SetParent(parent, false);
            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(_root.transform, false);
            modelGo.transform.localPosition = new Vector3(0, MoleculeRenderer.HoverHeight, 0);
            _model = modelGo.AddComponent<MoleculeRenderer>();
        }

        public void Place(Vector3 position, Quaternion rotation)
        {
            MoleculeRenderer.Follow(_root.transform, position, rotation, ref _placed);
        }

        public void ShowAtom(Element e, bool visible)
        {
            _model.gameObject.SetActive(visible);
            if (visible) _model.ShowAtom(e);
        }

        public void ShowShells(Element e)
        {
            _model.gameObject.SetActive(true);
            _model.ShowShells(e);
        }

        public void ShowMolecule(MoleculeData m)
        {
            if (m == null) return;
            _model.gameObject.SetActive(true);
            _model.ShowMolecule(m);
        }

        public void HideModel() => _model.gameObject.SetActive(false);

        public void SetHighlight(ValidationState state)
        {
            if (_highlight == null) _highlight = ViewFactory.Ensure().Highlight(_root.transform);
            _highlight.SetState(state);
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
            _model.Clear();
            if (_highlight != null) ViewFactory.Ensure().Release(_highlight);
            Object.Destroy(_root);
        }
    }
}
