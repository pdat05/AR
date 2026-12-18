using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Sinh mô hình từ dữ liệu JSON (mục 4): phân tử (MO), sơ đồ ion (IF), ion đơn (IO), nguyên tử nổi (AT),
    /// nguyên tử có lớp electron (BR). Gốc mô hình có scale theo tỉ lệ (1 Å = 0,03 m với phân tử),
    /// mọi con dùng tọa độ Å.
    /// </summary>
    public sealed class MoleculeRenderer : MonoBehaviour
    {
        public const float MoleculeScale = 0.026f;  // nhỏ lại để mô hình lọt gọn trong mặt thẻ 7 cm
        public const float IonicScale = 0.02f;
        public const float CrystalScale = 0.015f;
        public const float IonDisplayFactor = 0.6f;
        /// <summary>Sơ đồ ion rộng nhất chừng này (mét): MgCl₂, Na₂O có ba ion, để cỡ gốc thì rộng gấp đôi thẻ.</summary>
        public const float IonicMaxWidth = 0.10f;

        /// <summary>Cỡ vẽ của sơ đồ ion: như IonicScale, thu nhỏ khi sơ đồ rộng quá IonicMaxWidth.</summary>
        public static float IonicScaleFor(IonicCompoundData c, MoleculeDatabase db)
        {
            float half = 0f;
            foreach (var p in c.Ions) half = Mathf.Max(half, Mathf.Abs(p.X) + db.Ions[p.IonId].Radius * IonDisplayFactor);
            return half > 0f ? Mathf.Min(IonicScale, IonicMaxWidth / (2f * half)) : IonicScale;
        }

        /// <summary>Bán kính vẽ lớn nhất của các ion, mét: phần sơ đồ thò xuống dưới tâm.</summary>
        public static float IonicDepth(IonicCompoundData c, MoleculeDatabase db)
        {
            float r = 0f;
            foreach (var p in c.Ions) r = Mathf.Max(r, db.Ions[p.IonId].Radius * IonDisplayFactor);
            return r * IonicScaleFor(c, db);
        }
        /// <summary>Cỡ riêng cho mô hình lớp electron (Bohr) để cả vòng ngoài cùng vẫn nằm trong thẻ.</summary>
        public const float ShellScale = 0.016f;
        /// <summary>Mô hình phân tử nổi 4 cm trên mặt thẻ: sát thẻ mà nguyên tử phía dưới không chạm thẻ.</summary>
        public const float HoverHeight = 0.04f;
        /// <summary>Mô hình lùi về phía mép trên chữ của thẻ chừng này (mét), để không che ký hiệu, công thức giữa thẻ.</summary>
        public const float ModelBack = 0.03f;

        /// <summary>Tốc độ bám mượt của mô hình theo thẻ: cao = bám sát, thấp = mượt hơn nhưng trễ hơn.</summary>
        public const float TrackLambda = 16f;

        /// <summary>Cho mô hình bám theo thẻ một cách mượt, giảm rung do Vuforia nhận diện giật.</summary>
        public static void Follow(Transform t, Vector3 pos, Quaternion rot, ref bool placed)
        {
            if (!placed) { t.SetPositionAndRotation(pos, rot); placed = true; return; }
            float k = 1f - Mathf.Exp(-TrackLambda * Mathf.Max(1e-4f, Time.deltaTime));
            t.SetPositionAndRotation(Vector3.Lerp(t.position, pos, k), Quaternion.Slerp(t.rotation, rot, k));
        }

        public bool ShowLonePairs = true;
        public bool ShowPartialCharges = true;
        public bool ShowDativeArrows = true;

        /// <summary>Góc xoay và mức phóng to do người dùng vuốt/chụm (ModelViewControl), áp cho mọi mô hình.</summary>
        public static Quaternion UserRotation = Quaternion.identity;
        public static float UserZoom = 1f;
        /// <summary>Tắt với mô hình cần giữ hướng cố định (cặp liên kết hydrogen).</summary>
        public bool ApplyUserView = true;
        float _baseScale = MoleculeScale;

        void SetScale(float s) { _baseScale = s; Content.localScale = Vector3.one * s; }

        /// <summary>
        /// Cầm bằng tay (HandInteraction): khi HandHeld, mô hình đi theo điểm chụm tay (HandWorldPos).
        /// Thả ra thì mô hình ở lại đúng chỗ đặt, tính theo hệ trục của thẻ (thẻ di chuyển thì mô hình đi cùng).
        /// HandTurn, HandScale cũng giữ lại; ReturnHome() (nút Đặt lại) đưa mô hình trượt về trên thẻ.
        /// </summary>
        public bool HandHeld;
        public Vector3 HandWorldPos;
        public Quaternion HandTurn = Quaternion.identity;
        public float HandScale = 1f;
        Vector3 _handOffsetLocal;   // vị trí đặt so với gốc mô hình, theo hệ trục của thẻ
        bool _returning;

        public Transform ContentTransform => _content;

        /// <summary>Mô hình đang ở đúng chỗ của nó trên thẻ (không bị tay cầm, kéo đi hay ẩn): dùng để vẽ bóng đổ xuống thẻ.</summary>
        public bool AtHome => _content != null && isActiveAndEnabled && _content.gameObject.activeSelf && !Suppressed && !HandHeld && !_returning
                              && _handOffsetLocal.sqrMagnitude < 1e-5f;

        /// <summary>Hệ số phóng to hiện tại do người dùng (chụm ngón, tay kéo giãn).</summary>
        public float ViewScale => ApplyUserView ? UserZoom * HandScale : 1f;

        /// <summary>Ẩn mô hình trên thẻ vì cùng chất đã được lấy ra đặt vào không gian (HandInteraction quản lý).</summary>
        public bool Suppressed;
        /// <summary>Bản sao đã đặt vào không gian (gắn anchor), không thuộc thẻ nào.</summary>
        public bool WorldPlaced { get; private set; }

        /// <summary>
        /// Tạo bản sao mô hình đang hiển thị, đặt đúng chỗ đang thấy, làm con của parent (anchor).
        /// Màu của nguyên tử/liên kết nằm trong MaterialPropertyBlock (Instantiate không chép) nên chép tay.
        /// </summary>
        public MoleculeRenderer CloneToWorld(Transform parent)
        {
            if (_content == null) return null;
            SetAlpha(1f);
            var go = Instantiate(gameObject, _content.position, transform.rotation, parent);
            go.name = "Placed " + CurrentId;
            foreach (var mb in go.GetComponents<MonoBehaviour>())
                if (!(mb is MoleculeRenderer)) Destroy(mb);
            // Chỉ lấy mô hình: bỏ các phần khác gắn cùng gốc (thẻ ghép CardFace của nhóm...).
            foreach (Transform child in go.transform)
                if (child.name != "Content") Destroy(child.gameObject);
            var r = go.GetComponent<MoleculeRenderer>();
            r._content = go.transform.Find("Content");
            r._content.localPosition = Vector3.zero;
            r._content.gameObject.SetActive(true);
            r.CurrentId = CurrentId;
            r._baseScale = _baseScale;
            r.HandTurn = HandTurn;
            r.HandScale = HandScale;
            r.HandHeld = false;
            r.Suppressed = false;
            r.ApplyUserView = ApplyUserView;
            r.WorldPlaced = true;
            var src = _content.GetComponentsInChildren<Renderer>(true);
            var dst = r._content.GetComponentsInChildren<Renderer>(true);
            var mpb = new MaterialPropertyBlock();
            for (int i = 0; i < Mathf.Min(src.Length, dst.Length); i++)
            {
                src[i].GetPropertyBlock(mpb);
                dst[i].SetPropertyBlock(mpb);
            }
            return r;
        }

        /// <summary>Bỏ phần lệch do tay kéo: mô hình về sát gốc ngay (không trượt).</summary>
        public void ClearHandOffset()
        {
            HandHeld = false;
            _handOffsetLocal = Vector3.zero;
            _returning = false;
            if (_content != null) _content.localPosition = Vector3.zero;
        }

        public void ReturnHome()
        {
            HandHeld = false;
            HandTurn = Quaternion.identity;
            HandScale = 1f;
            _returning = true;
        }

        void LateUpdate()
        {
            if (_content == null) return;
            if (_content.gameObject.activeSelf == Suppressed) _content.gameObject.SetActive(!Suppressed);
            if (ApplyUserView)
            {
                _content.localRotation = HandTurn * UserRotation;
                _content.localScale = Vector3.one * (_baseScale * UserZoom * HandScale);
            }
            if (HandHeld)
            {
                _returning = false;
                _handOffsetLocal = Quaternion.Inverse(transform.rotation) * (HandWorldPos - transform.position);
            }
            else if (_returning)
            {
                _handOffsetLocal = Vector3.Lerp(_handOffsetLocal, Vector3.zero, 1f - Mathf.Exp(-8f * Time.deltaTime));
                if (_handOffsetLocal.sqrMagnitude < 1e-6f) { _handOffsetLocal = Vector3.zero; _returning = false; }
            }
            _content.position = transform.position + transform.rotation * _handOffsetLocal;
        }

        public string CurrentId { get; private set; }
        public readonly List<AtomView> Atoms = new List<AtomView>();
        public readonly List<BondView> Bonds = new List<BondView>();
        public readonly List<ElectronDot> LonePairDots = new List<ElectronDot>();
        /// <summary>Các lớp electron từ trong ra ngoài (ShowShells, ShowIonShells).</summary>
        public readonly List<ShellRing> Rings = new List<ShellRing>();

        Transform _content;
        float _alpha = 1f;

        Transform Content
        {
            get
            {
                if (_content == null)
                {
                    _content = new GameObject("Content").transform;
                    _content.SetParent(transform, false);
                }
                return _content;
            }
        }

        ViewFactory F => ViewFactory.Ensure();

        public void Clear()
        {
            if (_content != null) F.ReleaseTree(_content);
            Atoms.Clear();
            Bonds.Clear();
            LonePairDots.Clear();
            Rings.Clear();
            CurrentId = null;
            _alpha = 1f;
        }

        // ---------------- Phân tử ----------------

        public void ShowMolecule(MoleculeData m, float scale = MoleculeScale)
        {
            if (CurrentId == m.Id) return;
            Clear();
            CurrentId = m.Id;
            SetScale(scale);

            foreach (var a in m.Atoms)
            {
                var v = F.Atom(Content);
                v.Setup(a.El, Elements.Info(a.El).DisplayRadius);
                v.transform.localPosition = a.Pos.ToUnity();
                Atoms.Add(v);
            }

            var hint = PlaneHint(m);
            foreach (var b in m.Bonds)
            {
                var bond = F.Bond(Content);
                bond.Setup(m.Atoms[b.A].Pos.ToUnity(), m.Atoms[b.B].Pos.ToUnity(), b.Order,
                    Elements.Info(m.Atoms[b.A].El).ColorHex.ToColor(), Elements.Info(m.Atoms[b.B].El).ColorHex.ToColor(), hint);
                Bonds.Add(bond);

                if (b.Dative && ShowDativeArrows && b.Donor >= 0)
                {
                    int acc = b.Donor == b.A ? b.B : b.A;
                    var arrow = F.Arrow(Content);
                    var side = Vector3.Cross((m.Atoms[acc].Pos - m.Atoms[b.Donor].Pos).ToUnity().normalized, hint).normalized * 0.32f;
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.up * 0.32f;
                    arrow.Setup(m.Atoms[b.Donor].Pos.ToUnity(), m.Atoms[acc].Pos.ToUnity(),
                        Elements.Info(m.Atoms[b.Donor].El).DisplayRadius, Elements.Info(m.Atoms[acc].El).DisplayRadius, side);
                }
            }

            if (ShowLonePairs) BuildLonePairs(m);
            if (ShowPartialCharges && m.BondPolarity == BondPolarity.Polar) BuildPartialCharges(m);
            if (m.Charge != 0)
            {
                var label = F.Charge(Content);
                label.Setup("[" + m.Formula + "]", Vector3.up * (MaxExtent(m) + 0.7f), ChargeLabel.Positive);
            }
        }

        /// <summary>
        /// Hướng xếp các trụ của liên kết bội. Phân tử thẳng nằm trên trục X và C₂H₄ nằm trong mặt XY,
        /// nên dùng trục Y: các trụ nằm trong mặt phẳng phân tử.
        /// </summary>
        static Vector3 PlaneHint(MoleculeData m) => Vector3.up;

        static float MaxExtent(MoleculeData m)
        {
            float r = 0f;
            foreach (var a in m.Atoms) r = Mathf.Max(r, a.Pos.ToUnity().magnitude + Elements.Info(a.El).DisplayRadius);
            return r;
        }

        /// <summary>Cặp electron riêng: hai chấm đặt ngoài nguyên tử, hướng ra xa các liên kết (B-503).</summary>
        void BuildLonePairs(MoleculeData m)
        {
            for (int i = 0; i < m.Atoms.Count; i++)
            {
                int pairs = m.Atoms[i].LonePairs;
                if (pairs == 0) continue;
                var center = m.Atoms[i].Pos.ToUnity();
                var bondDirs = new List<Vector3>();
                foreach (var b in m.Bonds)
                {
                    if (b.A != i && b.B != i) continue;
                    int other = b.A == i ? b.B : b.A;
                    bondDirs.Add((m.Atoms[other].Pos.ToUnity() - center).normalized);
                }
                foreach (var dir in LonePairDirections(bondDirs, pairs))
                {
                    float r = Elements.Info(m.Atoms[i].El).DisplayRadius + 0.14f;
                    var perp = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized * 0.07f;
                    foreach (var s in new[] { -1f, 1f })
                    {
                        var dot = F.Dot(Content);
                        dot.Setup(center + dir * r + perp * s, ElectronDot.Default);
                        LonePairDots.Add(dot);
                    }
                }
            }
        }

        /// <summary>Hướng các cặp riêng: phân bố đều quanh nguyên tử, tránh hướng liên kết.</summary>
        public static List<Vector3> LonePairDirections(List<Vector3> bondDirs, int pairs)
        {
            var result = new List<Vector3>();
            var sum = Vector3.zero;
            foreach (var d in bondDirs) sum += d;
            Vector3 away = sum.sqrMagnitude > 1e-4f ? -sum.normalized : (bondDirs.Count > 0 ? Vector3.Cross(bondDirs[0], Vector3.forward).normalized : Vector3.up);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.up;

            if (pairs == 1) { result.Add(away); return result; }

            // Trục để xoay: vuông góc với "away" và với liên kết đầu tiên.
            Vector3 axis = bondDirs.Count > 0 ? Vector3.Cross(away, bondDirs[0]) : Vector3.Cross(away, Vector3.right);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.Cross(away, Vector3.up);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.forward;
            axis.Normalize();

            if (bondDirs.Count == 1)
            {
                // Nguyên tử đầu mút (Cl trong HCl, O trong CO₂...): xếp các cặp trên nón quanh trục ngược liên kết.
                var back = -bondDirs[0];
                var perp = Vector3.Cross(back, Mathf.Abs(back.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                for (int k = 0; k < pairs; k++)
                {
                    var spin = Quaternion.AngleAxis(k * 360f / pairs, back) * perp;
                    result.Add((back * 0.35f + spin).normalized);
                }
                return result;
            }
            if (bondDirs.Count == 0)
            {
                for (int k = 0; k < pairs; k++) result.Add(Quaternion.AngleAxis(k * 360f / pairs, Vector3.up) * Vector3.right);
                return result;
            }
            // Hai cặp (O trong H₂O): tách đều quanh hướng "away" trong mặt phẳng vuông góc mặt phân tử, như hình tứ diện.
            // Phải xoay quanh trục nằm TRONG mặt phân tử (vuông góc với "away"): xoay quanh pháp tuyến thì hai cặp vẫn nằm
            // cùng mặt phẳng với hai liên kết, phân tử dẹt như chữ X.
            var normal = Vector3.Cross(bondDirs[0], bondDirs[1]);
            if (normal.sqrMagnitude > 1e-4f)
            {
                var inPlane = Vector3.Cross(normal, away);
                if (inPlane.sqrMagnitude > 1e-4f) axis = inPlane.normalized;
            }
            for (int k = 0; k < pairs; k++)
            {
                float angle = (k - (pairs - 1) / 2f) * 109.5f / Mathf.Max(1, pairs - 1);
                result.Add(Quaternion.AngleAxis(angle, axis) * away);
            }
            return result;
        }

        /// <summary>Điện tích riêng phần δ⁺/δ⁻ trên liên kết phân cực, cực âm ở nguyên tử có độ âm điện lớn hơn (B-902).</summary>
        void BuildPartialCharges(MoleculeData m)
        {
            var sign = new int[m.Atoms.Count];
            foreach (var b in m.Bonds)
            {
                float ea = Elements.Info(m.Atoms[b.A].El).Electronegativity, eb = Elements.Info(m.Atoms[b.B].El).Electronegativity;
                if (Mathf.Abs(ea - eb) < 0.4f) continue;
                if (ea > eb) { sign[b.A]--; sign[b.B]++; } else { sign[b.A]++; sign[b.B]--; }
            }
            for (int i = 0; i < m.Atoms.Count; i++)
            {
                if (sign[i] == 0) continue;
                var label = F.Charge(Content);
                var pos = m.Atoms[i].Pos.ToUnity();
                var outward = pos.sqrMagnitude > 1e-4f ? pos.normalized : Vector3.down;
                label.Setup(sign[i] < 0 ? "δ⁻" : "δ⁺", pos + outward * 0.15f + Vector3.up * (Elements.Info(m.Atoms[i].El).DisplayRadius + 0.5f),
                    sign[i] < 0 ? ChargeLabel.Negative : ChargeLabel.Positive);
            }
        }

        // ---------------- Hợp chất ion ----------------

        public void ShowIonic(IonicCompoundData c, MoleculeDatabase db)
        {
            if (CurrentId == c.Id) return;
            Clear();
            CurrentId = c.Id;
            SetScale(IonicScaleFor(c, db));
            foreach (var p in c.Ions)
            {
                var ion = db.Ions[p.IonId];
                var v = F.Atom(Content);
                v.Setup(ion.El, ion.Radius * IonDisplayFactor, ion.Label);
                v.transform.localPosition = new Vector3(p.X, 0, 0);
                Atoms.Add(v);
                var charge = F.Charge(Content);
                charge.Setup(ChargeLabel.Format(ion.Charge), new Vector3(p.X + ion.Radius * IonDisplayFactor * 0.8f, ion.Radius * IonDisplayFactor * 0.8f, 0),
                    ion.Charge > 0 ? ChargeLabel.Positive : ChargeLabel.Negative);
            }
            var tag = F.Charge(Content);
            tag.Setup("Sơ đồ ion", new Vector3(0, -2.0f, 0), new Color(1f, 1f, 1f, 0.85f));
        }


        // ---------------- Nguyên tử đơn (AT) và lớp electron (BR) ----------------

        public void ShowAtom(Element e)
        {
            if (CurrentId == "atom:" + e) return;
            Clear();
            CurrentId = "atom:" + e;
            SetScale(MoleculeScale);
            var v = F.Atom(Content);
            v.Setup(e, Elements.Info(e).DisplayRadius);
            Atoms.Add(v);
        }

        /// <summary>Mô hình Bohr cho chế độ Khám phá: hạt nhân và các lớp electron, chấm mờ là chỗ còn thiếu tới octet.</summary>
        public void ShowShells(Element e)
        {
            if (CurrentId == "shell:" + e) return;
            Clear();
            CurrentId = "shell:" + e;
            SetScale(ShellScale);
            var info = Elements.Info(e);
            int missing = info.IsMetal || info.Shells.Length == 0 ? 0 : Mathf.Max(0, info.OctetTarget - info.Shells[info.Shells.Length - 1]);
            BuildShells(e, info.Shells, missing);
        }

        /// <summary>Mô hình lớp electron của ion: số electron theo ion, kèm điện tích.</summary>
        public void ShowIonShells(IonData ion)
        {
            if (CurrentId == "ion:" + ion.Id) return;
            Clear();
            CurrentId = "ion:" + ion.Id;
            SetScale(ShellScale);
            BuildShells(ion.El, ion.Shells, 0);
            float r = ShellRadius(ion.Shells.Length - 1);
            F.Charge(Content).Setup(ion.Label, new Vector3(r * 0.8f, r * 0.9f, 0),
                ion.Charge > 0 ? ChargeLabel.Positive : ChargeLabel.Negative, 7f);
        }

        /// <summary>Các vòng sít nhau để cả vòng ngoài cùng của Cl/Na (3 lớp) vẫn nằm trong thẻ 7 cm.</summary>
        static float ShellRadius(int k) => 0.8f + 0.5f * k;

        void BuildShells(Element e, int[] shells, int missing)
        {
            var nucleus = F.Atom(Content);
            nucleus.Setup(e, 0.5f);
            Atoms.Add(nucleus);
            for (int k = 0; k < shells.Length; k++)
            {
                var ring = F.Shell(Content);
                ring.Setup(ShellRadius(k), shells[k], k == shells.Length - 1 ? missing : 0);
                ring.transform.localRotation = Quaternion.Euler(20f, 0, 0);
                Rings.Add(ring);
            }
        }

        // ---------------- Hiệu ứng ----------------

        public void SetAlpha(float a)
        {
            if (Mathf.Approximately(a, _alpha)) return;
            _alpha = a;
            foreach (var v in Atoms) v.SetAlpha(a);
            foreach (var b in Bonds) b.SetAlpha(a);
        }

        public Transform ContentRoot => Content;
    }
}
