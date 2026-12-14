using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Ba dạng công thức của một chất: công thức electron, công thức Lewis, công thức cấu tạo (infoCard trong demo/che-do-hoc.html).
    /// Ảnh nằm trong Resources/Lewis, nét sáng nên đặt trên nền tối. Hợp chất ion chỉ có ảnh Lewis thì ẩn hàng nút.
    /// </summary>
    public sealed class FormulaPanel : MonoBehaviour
    {
        static readonly (string Prefix, string Label)[] Forms = { ("electron_", "Công thức electron"), ("lewis_", "Lewis"), ("struct_", "Cấu tạo") };

        readonly Button[] _tabs = new Button[Forms.Length];
        readonly Sprite[] _sprites = new Sprite[Forms.Length];
        RectTransform _tabRow;
        Image _picture, _frame;
        int _form = 1; // mở đầu bằng Lewis như bản demo; người học đổi thì giữ lựa chọn cho chất sau

        /// <summary>Cột bên phải ảnh, để bảng thông tin đặt lời mô tả.</summary>
        public RectTransform Side { get; private set; }

        public static FormulaPanel Create(Transform parent, float pictureSize)
        {
            var root = UIFactory.Empty(parent, "FormulaPanel");
            UIFactory.Vertical(root, 18);
            var p = root.gameObject.AddComponent<FormulaPanel>();
            p.Build(root, pictureSize);
            return p;
        }

        void Build(RectTransform root, float size)
        {
            var track = UIFactory.Box(root, "Tabs", UIFactory.Line, 28);
            _tabRow = track.rectTransform;
            UIFactory.Horizontal(_tabRow, 6, 6, false);
            for (int i = 0; i < Forms.Length; i++)
            {
                int k = i;
                var box = UIFactory.Box(_tabRow, "Tab " + Forms[i].Label, UIFactory.Surface, 24);
                box.raycastTarget = true;
                UIFactory.Pad(UIFactory.Vertical(box.rectTransform, 0, 0, false, TextAnchor.MiddleCenter), 8, 8, 14, 14);
                UIFactory.Width(box, 0, Forms[i].Label.Length > 10 ? 1.6f : 1f); // "Công thức electron" cần ô rộng hơn
                UIFactory.Label(box.transform, Forms[i].Label, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center).textWrappingMode = TextWrappingModes.NoWrap;
                _tabs[i] = box.gameObject.AddComponent<Button>();
                _tabs[i].transition = Selectable.Transition.None;
                _tabs[i].onClick.AddListener(() => Select(k));
            }

            var row = UIFactory.Empty(root, "Row");
            var h = UIFactory.Horizontal(row, 32, 0, false);
            h.childAlignment = TextAnchor.UpperLeft;
            h.childForceExpandHeight = false;
            _frame = UIFactory.Box(row, "Frame", UIFactory.Hex("#1d2333"), 32);
            UIFactory.Width(_frame, size);
            UIFactory.Size(_frame, size, size);
            var go = new GameObject("Picture", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_frame.transform, false);
            _picture = go.GetComponent<Image>();
            _picture.preserveAspect = true;
            _picture.raycastTarget = false;
            UIFactory.Anchor(_picture.rectTransform, 0, 0, 1, 1, 10);
            Side = UIFactory.Empty(row, "Side");
            UIFactory.Vertical(Side, 0);
            UIFactory.Width(Side, 0, 1);
        }

        /// <summary>Nạp ảnh của một chất (mã như "H2O"); null thì chỉ còn cột mô tả.</summary>
        public void Show(string moleculeId)
        {
            int found = 0;
            for (int i = 0; i < Forms.Length; i++)
            {
                _sprites[i] = moleculeId == null ? null : Load(Forms[i].Prefix + moleculeId.ToLowerInvariant());
                if (_sprites[i] != null) found++;
            }
            _tabRow.gameObject.SetActive(found > 1);
            for (int i = 0; i < Forms.Length; i++) _tabs[i].gameObject.SetActive(_sprites[i] != null);
            _frame.gameObject.SetActive(found > 0);
            if (found > 0) Draw(_sprites[_form] != null ? _form : Array.FindIndex(_sprites, s => s != null));
        }

        void Select(int form)
        {
            _form = form;
            Draw(form);
        }

        void Draw(int form)
        {
            _picture.sprite = _sprites[form];
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = i == form;
                _tabs[i].GetComponent<Image>().color = on ? UIFactory.Surface : new Color(1, 1, 1, 0);
                _tabs[i].GetComponentInChildren<TextMeshProUGUI>(true).color = on ? UIFactory.Primary : UIFactory.Text2;
            }
        }

        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        static Sprite Load(string name)
        {
            if (_cache.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Lewis/" + name);
            if (s == null)
            {
                var tex = Resources.Load<Texture2D>("Lewis/" + name);
                if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            if (s != null) s.name = name;
            _cache[name] = s;
            return s;
        }
    }
}
