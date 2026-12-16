#if UNITY_EDITOR
using System.Collections.Generic;
using MoleculeAR.Core;
using MoleculeAR.View;
using UnityEngine;
#if INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Bàn thẻ mô phỏng để thử app trong Editor, khi không có camera (bộ dò ArUco chỉ chạy trên điện thoại). Chỉ có trong Editor, build không chứa lớp này.
    /// Kéo thẻ bằng chuột từ khay (hàng dưới) vào vùng làm việc. Q/E hoặc cuộn chuột: xoay thẻ.
    /// H: che/mở thẻ (giả lập tay che). Như bản thật, chỉ 5 thẻ vào vùng làm việc trước được theo dõi.
    /// Ảnh thẻ trên bàn là marker ArUco mới (Resources/Cards, chép từ cards/aruco/cards). Thẻ được theo dõi hiện mặt thẻ ảo giống khi camera thấy marker.
    /// </summary>
    public sealed class CardSimulator : MonoBehaviour
    {
        public float TrayLineZ = -0.19f;
        public bool LimitToFive = true;
        public Camera Cam;

        sealed class SimCard
        {
            public TrackedCard Card;
            public Transform T;
            public bool Covered;
            public float EnteredAt = float.MaxValue;
            public Renderer Renderer;
            public CardFace Face;
        }

        readonly List<SimCard> _cards = new List<SimCard>();
        SimCard _drag;
        Vector3 _dragOffset;
        static readonly Plane Table = new Plane(Vector3.up, Vector3.zero);
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        MaterialPropertyBlock _mpb;

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
            if (Cam == null) Cam = Camera.main;
            if (Cam != null)
            {
                Cam.transform.position = new Vector3(0f, 0.92f, -0.66f);
                Cam.transform.LookAt(new Vector3(0f, 0f, -0.13f));
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.backgroundColor = new Color(0.36f, 0.28f, 0.21f);
                Cam.nearClipPlane = 0.01f;
            }
            BuildTable();
            int i = 0;
            foreach (var id in CardCatalog.All) CreateCard(id, i++);
        }

        void BuildTable()
        {
            var table = GameObject.CreatePrimitive(PrimitiveType.Quad);
            table.name = "SimTable";
            Destroy(table.GetComponent<Collider>());
            table.transform.SetParent(transform, false);
            table.transform.localPosition = new Vector3(0, -0.001f, -0.05f);
            table.transform.localRotation = Quaternion.Euler(90, 0, 0);
            table.transform.localScale = new Vector3(2.4f, 2.0f, 1);
            var r = table.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Opaque;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor(MaterialLibrary.BaseColorId, new Color(0.47f, 0.36f, 0.26f)); // mặt bàn gỗ
            r.SetPropertyBlock(mpb);

            var line = GameObject.CreatePrimitive(PrimitiveType.Quad);
            line.name = "TrayLine";
            Destroy(line.GetComponent<Collider>());
            line.transform.SetParent(transform, false);
            line.transform.localPosition = new Vector3(0, 0f, TrayLineZ);
            line.transform.localRotation = Quaternion.Euler(90, 0, 0);
            line.transform.localScale = new Vector3(0.6f, 0.004f, 1);
            var lr = line.GetComponent<Renderer>();
            lr.sharedMaterial = MaterialLibrary.Unlit;
            var lm = new MaterialPropertyBlock();
            lm.SetColor(MaterialLibrary.BaseColorId, new Color(1f, 0.8f, 0.2f));
            lr.SetPropertyBlock(lm);
        }

        void CreateCard(string id, int index)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = id;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            int row = index / 6, col = index % 6;
            go.transform.localPosition = new Vector3(-0.19f + col * 0.076f, 0f, -0.24f - row * 0.078f);
            go.transform.localRotation = Quaternion.identity;

            // Quad nằm ngang trong một con, để transform của thẻ có trục Y là pháp tuyến như ImageTarget.
            go.transform.localScale = Vector3.one;
            var visual = go.GetComponent<MeshRenderer>();
            var mf = go.GetComponent<MeshFilter>();
            var child = new GameObject("Face");
            child.transform.SetParent(go.transform, false);
            child.transform.localRotation = Quaternion.Euler(90, 0, 0);
            child.transform.localScale = Vector3.one * CardCatalog.CardSizeMeters;
            child.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = child.AddComponent<MeshRenderer>();
            Destroy(visual);
            Destroy(mf);

            var tex = Resources.Load<Texture2D>("Cards/" + id);
            r.sharedMaterial = MaterialLibrary.CardFace;
            var mpb = new MaterialPropertyBlock();
            if (tex != null) mpb.SetTexture(BaseMapId, tex);
            mpb.SetColor(MaterialLibrary.BaseColorId, Color.white);
            r.SetPropertyBlock(mpb);

            TrackedCard card = id.StartsWith("M-") ? go.AddComponent<MoleculeCard>() : (TrackedCard)go.AddComponent<AtomCard>();
            card.CardId = id;
            var face = CardFace.CreateForCard(go.transform, id);
            face.SetVisible(false);
            _cards.Add(new SimCard { Card = card, T = go.transform, Renderer = r, Face = face });
        }

        void Update()
        {
            if (Cam == null) return;
            HandleInput();

            // Thẻ trong vùng làm việc, không bị che, tối đa 5 thẻ theo thứ tự vào trước.
            var inArea = new List<SimCard>();
            foreach (var c in _cards)
            {
                bool inside = c.T.position.z > TrayLineZ && !c.Covered;
                if (inside && c.EnteredAt == float.MaxValue) c.EnteredAt = Time.time;
                if (!inside) c.EnteredAt = float.MaxValue;
                if (inside) inArea.Add(c);
            }
            inArea.Sort((a, b) => a.EnteredAt.CompareTo(b.EnteredAt));
            for (int i = 0; i < _cards.Count; i++) _cards[i].Card.ExternalTracked = false;
            for (int i = 0; i < inArea.Count; i++)
                inArea[i].Card.ExternalTracked = !LimitToFive || i < CardCatalog.MaxSimultaneous;

            foreach (var c in _cards)
            {
                c.Face.SetVisible(c.Card.ExternalTracked);
                c.Renderer.GetPropertyBlock(_mpb);
                var tint = c.Covered ? new Color(0.3f, 0.3f, 0.3f) : (c.Card.ExternalTracked || c.T.position.z <= TrayLineZ ? Color.white : new Color(1f, 0.6f, 0.6f));
                _mpb.SetColor(MaterialLibrary.BaseColorId, tint);
                c.Renderer.SetPropertyBlock(_mpb);
            }
        }

        void HandleInput()
        {
#if INPUT_SYSTEM
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null) return;
            Vector2 screen = mouse.position.ReadValue();
            bool down = mouse.leftButton.wasPressedThisFrame;
            bool held = mouse.leftButton.isPressed;
            float scroll = mouse.scroll.ReadValue().y;
            bool rotL = kb != null && kb.qKey.wasPressedThisFrame;
            bool rotR = kb != null && kb.eKey.wasPressedThisFrame;
            bool cover = kb != null && kb.hKey.wasPressedThisFrame;
#else
            Vector2 screen = Input.mousePosition;
            bool down = Input.GetMouseButtonDown(0);
            bool held = Input.GetMouseButton(0);
            float scroll = Input.mouseScrollDelta.y;
            bool rotL = Input.GetKeyDown(KeyCode.Q);
            bool rotR = Input.GetKeyDown(KeyCode.E);
            bool cover = Input.GetKeyDown(KeyCode.H);
#endif
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject() && _drag == null) return;

            var ray = Cam.ScreenPointToRay(screen);
            if (!Table.Raycast(ray, out float dist)) return;
            var hit = ray.GetPoint(dist);
            var hover = Pick(hit);

            if (down && hover != null) { _drag = hover; _dragOffset = hover.T.position - hit; }
            if (_drag != null && held)
            {
                var p = hit + _dragOffset;
                _drag.T.position = new Vector3(Mathf.Clamp(p.x, -0.6f, 0.6f), 0f, Mathf.Clamp(p.z, -0.5f, 0.3f));
            }
            if (!held) _drag = null;

            var target = _drag ?? hover;
            if (target != null)
            {
                float yaw = (rotL ? -15f : 0f) + (rotR ? 15f : 0f) + scroll * 0.05f;
                if (Mathf.Abs(yaw) > 0.001f) target.T.Rotate(0f, yaw, 0f, Space.World);
                if (cover) target.Covered = !target.Covered;
            }
        }

        /// <summary>Con trỏ có đang ở trên một thẻ mô phỏng không (để vuốt xoay mô hình không giành thao tác kéo thẻ).</summary>
        public bool IsOverCard(Vector2 screen)
        {
            if (Cam == null) return false;
            var ray = Cam.ScreenPointToRay(screen);
            return Table.Raycast(ray, out float d) && Pick(ray.GetPoint(d)) != null;
        }

        /// <summary>Đặt thẻ lên vùng làm việc, toạ độ cm tính từ giữa bàn.</summary>
        public void Place(string cardId, float xCm, float zCm, float yawDeg = 0)
        {
            foreach (var c in _cards)
            {
                if (c.Card.CardId != cardId) continue;
                c.T.position = new Vector3(xCm / 100f, 0f, 0.05f + zCm / 100f);
                c.T.rotation = Quaternion.Euler(0, yawDeg, 0);
                c.Covered = false;
            }
        }

        /// <summary>Đưa mọi thẻ về khay.</summary>
        public void ResetTray()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                int row = i / 6, col = i % 6;
                _cards[i].T.position = new Vector3(-0.19f + col * 0.076f, 0f, -0.24f - row * 0.078f);
                _cards[i].T.rotation = Quaternion.identity;
                _cards[i].Covered = false;
            }
        }

        SimCard Pick(Vector3 p)
        {
            SimCard best = null;
            float bestD = CardCatalog.CardSizeMeters * 0.5f;
            foreach (var c in _cards)
            {
                var d = new Vector2(c.T.position.x - p.x, c.T.position.z - p.z);
                float m = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
                if (m < bestD) { bestD = m; best = c; }
            }
            return best;
        }
    }
}
#endif
