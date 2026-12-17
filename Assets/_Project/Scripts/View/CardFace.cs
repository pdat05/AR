using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleculeAR.View
{
    /// <summary>
    /// Mặt thẻ ảo phủ kín thẻ in (marker ArUco), như video mẫu: camera thấy marker thì thẻ lật lên thành thẻ hóa học
    /// kiểu ô bảng tuần hoàn (dải màu theo nhóm nguyên tố, số hiệu, nguyên tử khối, ký hiệu lớn, tên, nhóm và cấu hình electron),
    /// mô hình nổi phía trên có bóng đổ xuống mặt thẻ.
    /// Khi các thẻ ghép thành chất mới, mặt các thẻ thành phần chuyển xám và một thẻ ghép (công thức chất) hiện ở giữa, viền sáng nhấp nháy.
    /// Hệ trục như thẻ: mặt thẻ là mặt phẳng XZ cục bộ, +Y là pháp tuyến, +Z hướng về mép trên.
    /// </summary>
    public sealed class CardFace : MonoBehaviour
    {
        /// <summary>Cạnh mặt thẻ ảo, mét: lớn hơn thẻ in vài mm để che kín mép thẻ dù pose lệch chút ít.</summary>
        public const float Size = CardCatalog.FaceSizeMeters;
        const float Corner = 0.0065f, Border = 0.0012f, Band = 0.0155f;
        const float HaloMargin = 0.009f;

        static readonly Color Ink = new Color32(26, 32, 46, 255);
        static readonly Color Ink2 = new Color32(92, 101, 118, 255);

        static readonly Dictionary<string, CardFace> ByCard = new Dictionary<string, CardFace>();
        static readonly Dictionary<long, Mesh> Meshes = new Dictionary<long, Mesh>();
        static readonly Dictionary<int, Texture2D> Tiles = new Dictionary<int, Texture2D>();
        static Texture2D _halo, _blob;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        string _cardId;
        MeshRenderer _shadow, _glow, _edge, _paper, _modelShadow;
        TextMeshPro _num, _mass, _big, _name, _foot;
        Color _band;
        bool _dimmed, _visible = true, _pulse, _baseSet, _animating;
        Color _glowColor = CardHighlight.ColorFor(ValidationState.Valid);
        float _shownAt = -10f, _hiddenAt = -10f;
        Vector3 _basePos;
        Transform _turnT;
        int _quarter;
        float _turnAngle;

        /// <summary>Thẻ ghép nằm cao hơn mặt các thẻ thành phần chừng này (mét) để đè lên chúng.</summary>
        public const float MergedLift = 0.0022f;
        const float FlipSeconds = 0.45f;
        /// <summary>Thẻ vắng mặt lâu hơn thế này thì lần hiện lại có hiệu ứng lật; mất chốc lát (tay che) thì hiện lại ngay.</summary>
        const float FlipAfterGone = 1.2f;

        /// <summary>
        /// Góc xoay (bội số 90°) của nội dung thẻ quanh pháp tuyến. Mặt thẻ in luôn cùng chiều thẻ giấy (góc 0), để mặt ảo
        /// trùng khít marker. Chỉ thẻ ghép, không có thẻ giấy bên dưới, mới tự xoay chữ cho đọc xuôi từ phía người cầm máy.
        /// </summary>
        public Quaternion Turn => Quaternion.Euler(0f, _quarter * 90f, 0f);

        // ---------------- Tạo ----------------

        /// <summary>Mặt thẻ của một thẻ in (đã tạo bởi ArucoCardTracker), null nếu chưa có.</summary>
        public static CardFace For(string cardId) => cardId != null && ByCard.TryGetValue(cardId, out var f) && f != null ? f : null;

        /// <summary>Tạo mặt thẻ cho thẻ in cardId, nội dung suy từ mã thẻ.</summary>
        public static CardFace CreateForCard(Transform card, string cardId)
        {
            var face = Build(card, "CardFace", 0f, 0);
            face._cardId = cardId;
            ByCard[cardId] = face;
            var c = ContentFor(cardId);
            face.SetContent(c.Number, c.Mass, c.Big, c.Name, c.Foot, c.Band);
            return face;
        }

        /// <summary>
        /// Thẻ ghép của một nhóm thẻ hợp lệ: cao hơn mặt các thẻ thành phần một chút để đè lên chúng,
        /// vẽ sau chúng (thứ tự vẽ cao hơn) và viền sáng nhấp nháy.
        /// </summary>
        public static CardFace CreateMerged(Transform parent)
        {
            var face = Build(parent, "MergedFace", MergedLift, 10);
            face._pulse = true;
            face._glow.enabled = true;
            return face;
        }

        /// <summary>Màu viền sáng nhấp nháy của thẻ ghép: xanh khi đúng, vàng khi chưa đủ, đỏ khi sai.</summary>
        public void SetGlowColor(Color c) => _glowColor = c;

        /// <summary>Chỉ những thẻ trong ids bị làm xám (thuộc một chất đã ghép xong), còn lại trở về bình thường.</summary>
        public static void DimOnly(HashSet<string> ids)
        {
            foreach (var kv in ByCard)
                if (kv.Value != null) kv.Value.SetDimmed(ids.Contains(kv.Key));
        }

        void OnDestroy()
        {
            if (_cardId != null && ByCard.TryGetValue(_cardId, out var f) && f == this) ByCard.Remove(_cardId);
        }

        // ---------------- Nội dung ----------------

        public struct Content
        {
            public string Number, Mass, Big, Name, Foot;
            public Color Band;
        }

        public void SetContent(string number, string mass, string big, string name, string foot, Color band)
        {
            _band = band;
            _num.text = number;
            _mass.text = mass;
            _big.text = big;
            _name.text = name;
            _foot.text = foot;
            ApplyLook();
        }

        public void SetDimmed(bool dimmed)
        {
            if (_dimmed == dimmed) return;
            _dimmed = dimmed;
            ApplyLook();
        }

        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            gameObject.SetActive(visible);
            if (!visible) { _hiddenAt = Time.time; return; }
            if (!_baseSet) { _baseSet = true; _basePos = transform.localPosition; }
            UpdateTurn(true);
            // Thẻ mới xuất hiện thì lật lên; mất chốc lát (ngón tay che marker) thì hiện lại ngay, không lật lại.
            _shownAt = Time.time - _hiddenAt > FlipAfterGone ? Time.time : -10f;
            Animate(Time.time - _shownAt);
        }

        /// <summary>Vị trí nghỉ của thẻ trong hệ cha (thẻ ghép đặt lại mỗi khung hình theo trọng tâm nhóm).</summary>
        public void SetBasePosition(Vector3 p)
        {
            _basePos = p;
            _baseSet = true;
            if (!_animating) transform.localPosition = p;
        }

        /// <summary>
        /// Bóng mờ của mô hình nổi phía trên, đổ xuống mặt thẻ (giúp mắt thấy mô hình lơ lửng ngay trên thẻ).
        /// diameter = 0 để tắt; at là vị trí (x, z) ngay dưới mô hình, tính theo hướng chữ của thẻ (trước khi xoay Turn).
        /// </summary>
        public void SetModelShadow(float diameter, Vector2 at)
        {
            bool on = diameter > 0f;
            if (_modelShadow.enabled != on) _modelShadow.enabled = on;
            if (!on) return;
            var t = _modelShadow.transform;
            var p = new Vector3(at.x, t.localPosition.y, at.y);
            if (t.localPosition != p) t.localPosition = p;
            var s = new Vector3(diameter, 1f, diameter * 0.9f);
            if (t.localScale != s) t.localScale = s;
        }

        void Update()
        {
            UpdateTurn(false);
            Animate(Time.time - _shownAt);
        }

        /// <summary>Thẻ ghép: chọn góc 0/90/180/270° để mép trên của chữ quay ra xa camera; có vùng trễ để không lật qua lật lại ở góc 45°.</summary>
        void UpdateTurn(bool snap)
        {
            var cam = Camera.main;
            var parent = transform.parent;
            if (_cardId == null && cam != null && parent != null)
            {
                var v = parent.InverseTransformPoint(cam.transform.position) - (_baseSet ? _basePos : transform.localPosition);
                var d = new Vector2(v.x, v.z);
                // Nhìn gần như thẳng từ trên xuống thì hướng nào cũng đọc được: giữ hướng cũ.
                if (d.magnitude > 0.3f * Mathf.Abs(v.y) + 0.01f)
                {
                    float want = Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg;
                    if (snap || Mathf.Abs(Mathf.DeltaAngle(_quarter * 90f, want)) > 60f)
                        _quarter = ((Mathf.RoundToInt(want / 90f) % 4) + 4) % 4;
                }
            }
            float target = _quarter * 90f;
            _turnAngle = snap ? target : Mathf.LerpAngle(_turnAngle, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            _turnT.localRotation = Quaternion.Euler(0f, _turnAngle, 0f);
        }

        void Animate(float t)
        {
            // Hiện ra: thẻ dựng đứng ở mép gần người nhìn rồi ngả xuống phủ lên marker như đặt một lá bài
            // (0,45 giây, hơi vượt rồi dừng).
            float k = Mathf.Clamp01(t / FlipSeconds);
            if (k < 1f)
            {
                const float s = 1.2f;
                float u = k - 1f;
                float ease = 1f + (s + 1f) * u * u * u + s * u * u;   // easeOutBack
                var turn = Turn;
                var rot = Quaternion.AngleAxis(Mathf.LerpUnclamped(-80f, 0f, ease), turn * Vector3.right);
                var hinge = turn * new Vector3(0f, 0f, Size * 0.5f);
                transform.localRotation = rot;
                transform.localPosition = _basePos - hinge + rot * hinge;
                transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(ease));
                _animating = true;
            }
            else if (_animating)
            {
                transform.localRotation = Quaternion.identity;
                transform.localPosition = _basePos;
                transform.localScale = Vector3.one;
                _animating = false;
            }
            if (_pulse && _glow.enabled)
            {
                float a = 0.42f + 0.28f * Mathf.Sin(Time.time * 4.2f);
                var c = _glowColor;
                c.a = a;
                MaterialLibrary.SetColor(_glow, c);
            }
        }

        void ApplyLook()
        {
            SetTexture(_paper, Tile(_band, _dimmed));
            MaterialLibrary.SetColor(_edge, _dimmed ? new Color(0.62f, 0.64f, 0.68f) : Darken(_band, 0.38f));
            float a = _dimmed ? 0.22f : 1f;
            _num.color = WithAlpha(Color.white, _dimmed ? 0f : 1f);
            _mass.color = WithAlpha(new Color(1f, 1f, 1f, 0.92f), _dimmed ? 0f : 0.92f);
            _big.color = WithAlpha(Ink, a);
            _name.color = WithAlpha(Ink2, a);
            _foot.color = WithAlpha(Color.Lerp(Darken(_band, 0.25f), Ink2, 0.25f), _dimmed ? 0f : 1f);
            MaterialLibrary.SetColor(_shadow, new Color(0f, 0f, 0f, _dimmed ? 0.16f : 0.32f));
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        // ---------------- Dữ liệu thẻ ----------------

        /// <summary>Nội dung mặt thẻ của một thẻ in.</summary>
        public static Content ContentFor(string cardId)
        {
            if (Elements.TryParseCardId(cardId, out var e))
            {
                var info = Elements.Info(e);
                var shells = info.Shells.Length > 0 ? string.Join(" · ", info.Shells) : "0 electron";
                return new Content
                {
                    Number = AtomicNumber(e).ToString(),
                    Mass = Mass(AtomicMass(e)),
                    Big = info.Symbol,
                    Name = info.NameVi,
                    Foot = Category(e) + "  ·  " + shells,
                    Band = CategoryColor(e),
                };
            }
            var db = GameData.Db;
            var m = db.Molecule(db.MoleculeIdForCard(cardId));
            return MoleculeContent(m, cardId, "Phân tử", MoleculeColor);
        }

        /// <summary>Nội dung thẻ ghép / thẻ phân tử: công thức, tên, phân tử khối, hình dạng.</summary>
        public static Content MoleculeContent(MoleculeData m, string fallback, string kind, Color band)
        {
            if (m == null) return new Content { Number = kind, Mass = "", Big = fallback, Name = "", Foot = "", Band = band };
            float mass = 0f;
            foreach (var a in m.Atoms) mass += AtomicMass(a.El);
            return new Content
            {
                Number = kind,
                Mass = "M " + Mass(mass),
                Big = m.Formula,
                Name = m.NameVi,
                Foot = string.IsNullOrEmpty(m.ShapeVi) ? "" : m.ShapeVi,
                Band = band,
            };
        }

        public static readonly Color MoleculeColor = new Color32(59, 130, 246, 255);
        public static readonly Color IonicColor = new Color32(225, 86, 122, 255);

        static string Mass(float v) => v.ToString(v >= 100f ? "0.0" : "0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        static int AtomicNumber(Element e)
        {
            switch (e)
            {
                case Element.H: case Element.HPlus: return 1;
                case Element.C: return 6;
                case Element.N: return 7;
                case Element.O: return 8;
                case Element.F: return 9;
                case Element.Na: return 11;
                case Element.Mg: return 12;
                case Element.Cl: return 17;
                default: return 0;
            }
        }

        static float AtomicMass(Element e)
        {
            switch (e)
            {
                case Element.H: return 1.008f;
                case Element.HPlus: return 1.007f;
                case Element.C: return 12.011f;
                case Element.N: return 14.007f;
                case Element.O: return 15.999f;
                case Element.F: return 18.998f;
                case Element.Na: return 22.990f;
                case Element.Mg: return 24.305f;
                case Element.Cl: return 35.45f;
                default: return 0f;
            }
        }

        static string Category(Element e)
        {
            switch (e)
            {
                case Element.F: case Element.Cl: return "Halogen";
                case Element.Na: return "Kim loại kiềm";
                case Element.Mg: return "Kim loại kiềm thổ";
                case Element.HPlus: return "Ion dương";
                default: return "Phi kim";
            }
        }

        static Color CategoryColor(Element e)
        {
            switch (e)
            {
                case Element.F: case Element.Cl: return new Color32(14, 165, 198, 255);    // xanh lơ
                case Element.Na: return new Color32(239, 90, 76, 255);                    // san hô
                case Element.Mg: return new Color32(242, 155, 56, 255);                   // cam
                case Element.HPlus: return new Color32(139, 92, 246, 255);                // tím
                default: return new Color32(24, 163, 122, 255);                           // lục bảo
            }
        }

        static Color Darken(Color c, float k) => Color.Lerp(c, Color.black, k);
        static Color Lighten(Color c, float k) => Color.Lerp(c, Color.white, k);

        // ---------------- Dựng hình ----------------

        static CardFace Build(Transform parent, string name, float lift, int order)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, lift, 0f);
            var face = root.AddComponent<CardFace>();
            // Mọi phần hình nằm trong "Turn": xoay theo bội số 90° để chữ đọc xuôi từ phía người nhìn.
            var t = new GameObject("Turn").transform;
            t.SetParent(root.transform, false);
            face._turnT = t;
            float h = Size * 0.5f;

            // Bóng đổ quanh thẻ (tách thẻ ảo khỏi mặt bàn) và viền sáng của thẻ ghép: cùng một ảnh mờ dần ra ngoài.
            float haloSize = Size + 2f * HaloMargin;
            face._shadow = Quad(t, "Shadow", haloSize, 0f, 0.0002f, MaterialLibrary.Glow, order);
            face._shadow.transform.localPosition += new Vector3(0f, 0f, -0.0012f);   // bóng lệch nhẹ về phía người nhìn
            SetTexture(face._shadow, Halo);
            face._glow = Quad(t, "Glow", haloSize, 0f, 0.0004f, MaterialLibrary.Glow, order + 1);
            face._glow.transform.localScale = new Vector3(1.04f, 1f, 1.04f);
            SetTexture(face._glow, Halo);
            face._glow.enabled = false;

            // Mép dày của thẻ: lộ một dải mảnh màu đậm ở mép gần người nhìn, thẻ trông như một tấm thẻ cứng nổi trên bàn.
            face._edge = Quad(t, "Edge", Size, Corner, 0.0005f, MaterialLibrary.CardFace, order);
            face._edge.transform.localPosition += new Vector3(0f, 0f, -0.0011f);
            face._paper = Quad(t, "Paper", Size, Corner, 0.0009f, MaterialLibrary.CardFace, order);
            face._modelShadow = Quad(t, "ModelShadow", 1f, 0f, 0.0012f, MaterialLibrary.Glow, order + 2);
            SetTexture(face._modelShadow, Blob);
            MaterialLibrary.SetColor(face._modelShadow, new Color(0.05f, 0.07f, 0.12f, 0.42f));
            face._modelShadow.enabled = false;

            float bandMid = h - Band * 0.5f + 0.0004f;
            // Ô chữ cao hơn cỡ chữ (TMP tự co chữ theo cả chiều cao dòng): chỉ co khi chữ quá dài so với bề ngang.
            face._num = Text(t, "Number", FontLibrary.Black, 0.085f, new Vector2(-h + 0.0052f + Size * 0.275f, bandMid),
                TextAlignmentOptions.Left, new Vector2(Size * 0.55f, 0.016f), true, order + 3);
            face._mass = Text(t, "Mass", FontLibrary.Bold, 0.06f, new Vector2(h - 0.0052f - Size * 0.225f, bandMid),
                TextAlignmentOptions.Right, new Vector2(Size * 0.45f, 0.012f), true, order + 3);
            face._big = Text(t, "Symbol", FontLibrary.Black, 0.30f, new Vector2(0f, 0.0015f),
                TextAlignmentOptions.Center, new Vector2(Size - 0.010f, 0.045f), true, order + 3);
            face._name = Text(t, "Name", FontLibrary.Bold, 0.068f, new Vector2(0f, -h + 0.0158f),
                TextAlignmentOptions.Center, new Vector2(Size - 0.010f, 0.012f), true, order + 3);
            face._foot = Text(t, "Foot", FontLibrary.Bold, 0.05f, new Vector2(0f, -h + 0.0066f),
                TextAlignmentOptions.Center, new Vector2(Size - 0.010f, 0.009f), true, order + 3);
            return face;
        }

        static TextMeshPro Text(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos,
                                TextAlignmentOptions align, Vector2 box, bool autoSize, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // Nằm phẳng trên mặt thẻ, đọc xuôi khi nhìn từ trên xuống với mép trên thẻ ở phía trên.
            go.transform.localPosition = new Vector3(pos.x, 0.0016f, pos.y);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Cỡ chữ nhỏ (dưới 1) làm bước tự co chữ của TMP (~0,05) quá thô: dựng chữ lớn gấp 10 rồi thu transform 10 lần.
            const float k = 10f;
            go.transform.localScale = Vector3.one / k;
            var t = go.AddComponent<TextMeshPro>();
            t.font = font;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = box * k;
            if (autoSize)
            {
                t.enableAutoSizing = true;
                t.fontSizeMax = size * k;
                t.fontSizeMin = size * k * 0.35f;
            }
            t.fontSize = size * k;
            t.sortingOrder = order;
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        static MeshRenderer Quad(Transform parent, string name, float size, float radius, float y, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = RoundedRect(size, radius);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = order;
            return r;
        }

        static MaterialPropertyBlock _mpb;

        static void SetTexture(Renderer r, Texture tex)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetTexture(BaseMapId, tex);
            _mpb.SetColor(MaterialLibrary.BaseColorId, r.sharedMaterial == MaterialLibrary.CardFace ? Color.white : _mpb.GetColor(MaterialLibrary.BaseColorId));
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Hình vuông bo góc nằm trong mặt XZ (hai mặt), tâm ở gốc, UV phủ cả hình vuông; radius = size/2 cho hình tròn.</summary>
        static Mesh RoundedRect(float size, float radius)
        {
            long key = (long)Mathf.RoundToInt(size * 1e5f) * 100000 + Mathf.RoundToInt(radius * 1e5f);
            if (Meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            const int seg = 8;
            float half = size * 0.5f, inner = half - radius;
            var verts = new List<Vector3> { Vector3.zero };
            // Đi theo chiều kim đồng hồ khi nhìn từ trên xuống (+Z lên trên, +X sang phải): trên phải → dưới phải → dưới trái → trên trái.
            var centers = new[] { new Vector2(inner, inner), new Vector2(inner, -inner), new Vector2(-inner, -inner), new Vector2(-inner, inner) };
            int perCorner = radius > 0f ? seg : 0;
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= perCorner; i++)
                {
                    float a = (c * 90f + (perCorner == 0 ? 45f : i * 90f / seg)) * Mathf.Deg2Rad;
                    float rr = radius > 0f ? radius : 0f;
                    var p = radius > 0f
                        ? new Vector3(centers[c].x + Mathf.Sin(a) * rr, 0f, centers[c].y + Mathf.Cos(a) * rr)
                        : new Vector3(Mathf.Sign(Mathf.Sin(a)) * half, 0f, Mathf.Sign(Mathf.Cos(a)) * half);
                    verts.Add(p);
                }
            int n = verts.Count - 1;
            var tris = new List<int>(n * 6);
            for (int i = 1; i <= n; i++)
            {
                int j = i % n + 1;
                tris.Add(0); tris.Add(i); tris.Add(j);   // mặt trên
                tris.Add(0); tris.Add(j); tris.Add(i);   // mặt dưới
            }
            var normals = new Vector3[verts.Count];
            var uvs = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                normals[i] = Vector3.up;
                uvs[i] = new Vector2(verts[i].x / size + 0.5f, verts[i].z / size + 0.5f);
            }
            var mesh = new Mesh { name = "RoundedRect" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            Meshes[key] = mesh;
            return mesh;
        }

        // ---------------- Ảnh vẽ bằng code ----------------

        /// <summary>Khoảng cách có dấu tới hình vuông bo góc (âm là bên trong), mét.</summary>
        static float RoundedBox(float x, float z, float half, float radius)
        {
            float qx = Mathf.Abs(x) - (half - radius), qz = Mathf.Abs(z) - (half - radius);
            float ox = Mathf.Max(qx, 0f), oz = Mathf.Max(qz, 0f);
            return Mathf.Sqrt(ox * ox + oz * oz) + Mathf.Min(Mathf.Max(qx, qz), 0f) - radius;
        }

        /// <summary>
        /// Nền giấy của thẻ: dải màu nhóm ở trên (chuyển sắc chéo, có vệt sáng), nền trắng ngà ngả màu nhóm rất nhẹ,
        /// viền mảnh cùng màu. Thẻ xám (đã ghép) là bản đã khử màu, sáng hơn.
        /// </summary>
        static Texture2D Tile(Color band, bool dimmed)
        {
            var c32 = (Color32)band;
            int key = ((c32.r << 16) | (c32.g << 8) | c32.b) * 2 + (dimmed ? 1 : 0);
            if (Tiles.TryGetValue(key, out var cached) && cached != null) return cached;
            const int N = 320;
            var px = new Color[N * N];
            float half = Size * 0.5f, bandStart = half - Band;
            var top = Lighten(band, 0.16f);
            var bottom = Darken(band, 0.10f);
            var paperTop = Color.Lerp(Color.white, band, 0.03f);
            var paperBottom = Color.Lerp(new Color(0.93f, 0.945f, 0.96f), band, 0.07f);
            var edge = Darken(band, 0.08f);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float X = (x + 0.5f) / N * Size - half, Z = (y + 0.5f) / N * Size - half;
                float d = RoundedBox(X, Z, half, Corner);
                Color c;
                if (Z > bandStart)
                {
                    float g = Mathf.Clamp01((X + half) / Size * 0.75f + (half - Z) / Band * 0.25f);
                    c = Color.Lerp(top, bottom, g);
                    // Vệt sáng chéo nhẹ trên dải màu.
                    float streak = Mathf.Exp(-Mathf.Pow(((X + half) - (Z - bandStart) * 1.4f - Size * 0.62f) / 0.0045f, 2f));
                    c = Color.Lerp(c, Color.white, 0.16f * streak);
                    // Bóng mảnh ngay dưới dải màu.
                }
                else
                {
                    float t = (Z + half) / (bandStart + half);
                    c = Color.Lerp(paperBottom, paperTop, Mathf.SmoothStep(0f, 1f, t));
                    float under = bandStart - Z;
                    if (under < 0.0012f) c = Color.Lerp(c, Darken(band, 0.3f), 0.22f * (1f - under / 0.0012f));
                }
                if (d > -Border) c = edge;
                else if (d > -Border - 0.0007f) c = Color.Lerp(c, Color.white, 0.55f);   // chỉ sáng bên trong viền
                if (dimmed)
                {
                    float l = c.grayscale;
                    c = Color.Lerp(new Color(l, l, l), new Color(0.86f, 0.87f, 0.89f), 0.55f);
                }
                c.a = 1f;
                px[y * N + x] = c;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "CardTile", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels(px);
            tex.Apply(true, true);
            Tiles[key] = tex;
            return tex;
        }

        /// <summary>Viền mờ quanh hình thẻ bo góc: alpha 1 bên trong, giảm dần ra ngoài (bóng đổ, viền sáng).</summary>
        static Texture2D Halo
        {
            get
            {
                if (_halo != null) return _halo;
                const int N = 160;
                float size = Size + 2f * HaloMargin, half = size * 0.5f;
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float X = (x + 0.5f) / N * size - half, Z = (y + 0.5f) / N * size - half;
                    float d = RoundedBox(X, Z, Size * 0.5f, Corner);
                    float a = d <= 0f ? 1f : Mathf.Exp(-(d * d) / (2f * 0.0028f * 0.0028f));
                    px[y * N + x] = new Color(1f, 1f, 1f, a);
                }
                _halo = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "CardHalo", wrapMode = TextureWrapMode.Clamp };
                _halo.SetPixels(px);
                _halo.Apply(true, true);
                return _halo;
            }
        }

        /// <summary>Đốm tròn mờ (bóng của mô hình nổi).</summary>
        static Texture2D Blob
        {
            get
            {
                if (_blob != null) return _blob;
                const int N = 96;
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dz = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);
                    float a = Mathf.Clamp01(1f - r);
                    px[y * N + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
                _blob = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "ModelShadow", wrapMode = TextureWrapMode.Clamp };
                _blob.SetPixels(px);
                _blob.Apply(true, true);
                return _blob;
            }
        }
    }
}
