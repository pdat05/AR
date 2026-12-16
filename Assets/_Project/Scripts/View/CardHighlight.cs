using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Prefab 8 "CardHighlight": khung 4 góc quanh thẻ như Figma, màu theo trạng thái nhóm (chế độ Ghép thẻ, <see cref="SetState"/>).
    /// Chế độ Bài học dùng <see cref="SetJudge"/>: khung kín xanh lá / vàng / đỏ và dấu ✓ ✕ ở góc trên phải,
    /// để vẫn nhận ra đúng sai khi không phân biệt được màu. Đặt làm con của thẻ (mặt thẻ là mặt phẳng XZ cục bộ).
    /// </summary>
    public sealed class CardHighlight : MonoBehaviour
    {
        [SerializeField] List<MeshRenderer> _bars = new List<MeshRenderer>();

        public static readonly Color JudgeGreen = new Color32(0x3C, 0xC1, 0x3B, 255);
        public static readonly Color JudgeRed = new Color32(0xFF, 0x5A, 0x5F, 255);
        public static readonly Color JudgeYellow = new Color32(0xFF, 0xC3, 0x1F, 255);

        const float FrameThick = 0.003f;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static Texture2D _check, _close, _circle;
        static MaterialPropertyBlock _mpb;

        GameObject _judgeRoot;
        readonly List<MeshRenderer> _frame = new List<MeshRenderer>();
        MeshRenderer _badge, _mark;
        JudgeState _judge = JudgeState.None;
        bool _cornersOn = true;

        /// <summary>
        /// Khung kín nằm cách mép mặt thẻ ảo bao nhiêu mét (dương: ra ngoài). Khung của từng thẻ in đặt âm để nằm gọn trong thẻ:
        /// hai thẻ đặt sát nhau vẫn là hai khung riêng, không dính thành một. Đặt trước lần dựng khung đầu tiên.
        /// </summary>
        public float Outset = 0.004f;

        public static CardHighlight Create(Transform parent = null)
        {
            var go = new GameObject("CardHighlight");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CardHighlight>();
            float half = CardCatalog.FaceSizeMeters * 0.5f + 0.004f;   // ngoài mép mặt thẻ ảo
            float arm = 0.018f, thick = 0.0025f;
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            foreach (var c in corners)
            {
                // Mỗi góc gồm một thanh ngang và một thanh dọc.
                view.AddBar(go.transform, new Vector3(c.x * (half - arm / 2), 0.001f, c.y * half), new Vector3(arm, 0.001f, thick));
                view.AddBar(go.transform, new Vector3(c.x * half, 0.001f, c.y * (half - arm / 2)), new Vector3(thick, 0.001f, arm));
            }
            return view;
        }

        void AddBar(Transform parent, Vector3 pos, Vector3 size)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Corner";
            var col = bar.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = pos;
            bar.transform.localScale = size;
            var r = bar.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Unlit;
            _bars.Add(r);
        }

        public void SetState(ValidationState state)
        {
            ShowCorners(true);
            if (_judgeRoot != null) _judgeRoot.SetActive(false);
            _judge = JudgeState.None;
            var c = ColorFor(state);
            foreach (var r in _bars) MaterialLibrary.SetColor(r, c);
        }

        /// <summary>Ẩn cả 4 góc lẫn khung chấm: thẻ đã ghép thành chất, viền màu nằm trên thẻ ghép.</summary>
        public void Hide()
        {
            ShowCorners(false);
            if (_judgeRoot != null) _judgeRoot.SetActive(false);
            _judge = JudgeState.None;
        }

        /// <summary>Khung kín một màu, không dấu (Ghép thẻ: tổ hợp ngoài phạm vi, màu xám).</summary>
        public void SetBox(Color c)
        {
            ShowCorners(false);
            EnsureJudge();
            _judgeRoot.SetActive(true);
            _judge = (JudgeState)(-1); // lần SetJudge sau tô lại màu
            foreach (var r in _frame) MaterialLibrary.SetColor(r, c);
            _badge.gameObject.SetActive(false);
            _mark.gameObject.SetActive(false);
        }

        /// <summary>Khung chấm (Bài học, và nhóm thẻ chưa đủ / sai ở chế độ Ghép thẻ). None thì ẩn hẳn khung.</summary>
        public void SetJudge(JudgeState state)
        {
            ShowCorners(false);
            if (state == JudgeState.None)
            {
                if (_judgeRoot != null) _judgeRoot.SetActive(false);
                _judge = state;
                return;
            }
            EnsureJudge();
            _judgeRoot.SetActive(true);
            if (_judge == state) return;
            _judge = state;
            var c = JudgeColor(state);
            foreach (var r in _frame) MaterialLibrary.SetColor(r, c);
            // Vàng (chưa đủ thẻ) không có dấu: chỉ đúng và sai mới có ✓ ✕.
            bool mark = state != JudgeState.Partial;
            _badge.gameObject.SetActive(mark);
            _mark.gameObject.SetActive(mark);
            if (!mark) return;
            SetQuad(_badge, _circle, c);
            SetQuad(_mark, state == JudgeState.Ok ? _check : _close, Color.white);
        }

        public static Color JudgeColor(JudgeState state) =>
            state == JudgeState.Ok ? JudgeGreen : state == JudgeState.Wrong ? JudgeRed : state == JudgeState.Partial ? JudgeYellow : Color.clear;

        void ShowCorners(bool on)
        {
            if (_cornersOn == on) return;
            _cornersOn = on;
            foreach (var r in _bars) if (r != null) r.enabled = on;
        }

        /// <summary>Dựng khung kín và dấu góc lần đầu cần (prefab gốc chỉ có 4 góc).</summary>
        void EnsureJudge()
        {
            if (_judgeRoot != null) return;
            if (_check == null)
            {
                _check = Resources.Load<Texture2D>("Icons/check");
                _close = Resources.Load<Texture2D>("Icons/close");
                _circle = Resources.Load<Texture2D>("Icons/circle");
            }
            _judgeRoot = new GameObject("Judge");
            _judgeRoot.transform.SetParent(transform, false);
            float half = CardCatalog.FaceSizeMeters * 0.5f + Outset;
            float len = 2f * half + FrameThick;
            // Nằm cao hơn mặt thẻ ảo một chút để không bị mặt thẻ che.
            _frame.Add(Bar(_judgeRoot.transform, new Vector3(0f, 0.0016f, half), new Vector3(len, 0.001f, FrameThick)));
            _frame.Add(Bar(_judgeRoot.transform, new Vector3(0f, 0.0016f, -half), new Vector3(len, 0.001f, FrameThick)));
            _frame.Add(Bar(_judgeRoot.transform, new Vector3(half, 0.0016f, 0f), new Vector3(FrameThick, 0.001f, len)));
            _frame.Add(Bar(_judgeRoot.transform, new Vector3(-half, 0.0016f, 0f), new Vector3(FrameThick, 0.001f, len)));
            // Dấu tròn ở góc trên phải (trục +Z là mép trên chữ, +X bên phải khi nhìn từ phía người cầm máy).
            var corner = new Vector3(half, 0f, half);
            _badge = FlatQuad(_judgeRoot.transform, "Badge", corner + new Vector3(0f, 0.0022f, 0f), 0.017f, 60);
            _mark = FlatQuad(_judgeRoot.transform, "Mark", corner + new Vector3(0f, 0.0026f, 0f), 0.011f, 61);
        }

        static MeshRenderer Bar(Transform parent, Vector3 pos, Vector3 size)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Frame";
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = pos;
            bar.transform.localScale = size;
            var r = bar.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Unlit;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static MeshRenderer FlatQuad(Transform parent, string name, Vector3 pos, float size, int order)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // nằm ngửa trên mặt thẻ, đầu ảnh hướng về mép trên
            q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingOrder = order;
            return r;
        }

        static void SetQuad(Renderer r, Texture tex, Color c)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            if (tex != null) _mpb.SetTexture(BaseMapId, tex);
            _mpb.SetColor(MaterialLibrary.BaseColorId, c);
            r.SetPropertyBlock(_mpb);
        }

        public static Color ColorFor(ValidationState state)
        {
            switch (state)
            {
                case ValidationState.Valid: return new Color(0.2f, 0.9f, 0.4f);
                case ValidationState.Incomplete: return new Color(1f, 0.8f, 0.2f);
                case ValidationState.WrongStructure:
                case ValidationState.OverBonded: return new Color(1f, 0.3f, 0.3f);
                case ValidationState.Unsupported: return new Color(0.7f, 0.7f, 0.75f);
                default: return new Color(1f, 1f, 1f, 0.8f);
            }
        }
    }
}
