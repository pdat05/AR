using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Sinh 8 prefab và dùng object pool cho Atom, Bond, ElectronDot (mục 4.4).
    /// Nếu chưa gán prefab (chưa chạy Setup Project) thì dựng bằng code, kết quả giống nhau.
    /// </summary>
    public sealed class ViewFactory : MonoBehaviour
    {
        public static ViewFactory Instance { get; private set; }

        public AtomView AtomPrefab;
        public BondView BondPrefab;
        public ElectronDot ElectronDotPrefab;
        public ShellRing ShellRingPrefab;
        public DativeArrow DativeArrowPrefab;
        public ChargeLabel ChargeLabelPrefab;
        public HBondDash HBondDashPrefab;
        public CardHighlight CardHighlightPrefab;

        readonly Dictionary<Type, Stack<Component>> _pool = new Dictionary<Type, Stack<Component>>();
        Transform _poolRoot;

        public static ViewFactory Ensure()
        {
            if (Instance != null) return Instance;
            var found = FindAnyObjectByType<ViewFactory>();
            if (found != null) { Instance = found; return found; }
            return new GameObject("ViewFactory").AddComponent<ViewFactory>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _poolRoot = new GameObject("Pool").transform;
            _poolRoot.SetParent(transform, false);
            _poolRoot.gameObject.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        T Take<T>(T prefab, Func<Transform, T> create, Transform parent) where T : Component
        {
            if (_pool.TryGetValue(typeof(T), out var stack))
            {
                while (stack.Count > 0)
                {
                    var c = stack.Pop() as T;
                    if (c == null) continue;
                    c.transform.SetParent(parent, false);
                    c.transform.localPosition = Vector3.zero;
                    c.transform.localRotation = Quaternion.identity;
                    c.gameObject.SetActive(true);
                    return c;
                }
            }
            var made = prefab != null ? Instantiate(prefab, parent, false) : create(parent);
            made.gameObject.SetActive(true);
            return made;
        }

        public AtomView Atom(Transform parent) => Take(AtomPrefab, AtomView.Create, parent);
        public BondView Bond(Transform parent) => Take(BondPrefab, BondView.Create, parent);
        public ElectronDot Dot(Transform parent) => Take(ElectronDotPrefab, ElectronDot.Create, parent);
        public ShellRing Shell(Transform parent) => Take(ShellRingPrefab, ShellRing.Create, parent);
        public DativeArrow Arrow(Transform parent) => Take(DativeArrowPrefab, DativeArrow.Create, parent);
        public ChargeLabel Charge(Transform parent) => Take(ChargeLabelPrefab, p => ChargeLabel.Create(p), parent);
        public HBondDash Dash(Transform parent) => Take(HBondDashPrefab, HBondDash.Create, parent);
        public CardHighlight Highlight(Transform parent) => Take(CardHighlightPrefab, CardHighlight.Create, parent);

        /// <summary>Trả đối tượng về pool (Atom, Bond, ElectronDot...) thay vì Destroy.</summary>
        public void Release(Component c)
        {
            if (c == null) return;
            var type = c.GetType();
            if (!_pool.TryGetValue(type, out var stack)) _pool[type] = stack = new Stack<Component>();
            if (c is AtomView a) a.SetAlpha(1f);
            if (c is BondView b) b.SetAlpha(1f);
            c.transform.SetParent(_poolRoot, false);
            stack.Push(c);
        }

        /// <summary>Trả về pool mọi view con của root (theo đúng loại component), rồi xóa phần còn lại.</summary>
        public void ReleaseTree(Transform root)
        {
            if (root == null) return;
            var views = new List<Component>();
            foreach (Transform child in root)
            {
                // Không dùng "??" với đối tượng Unity (null giả trong Editor).
                if (child.TryGetComponent<AtomView>(out var a)) views.Add(a);
                else if (child.TryGetComponent<BondView>(out var b)) views.Add(b);
                else if (child.TryGetComponent<ElectronDot>(out var d)) views.Add(d);
                else if (child.TryGetComponent<ChargeLabel>(out var l)) views.Add(l);
                else if (child.TryGetComponent<DativeArrow>(out var r)) views.Add(r);
                else if (child.TryGetComponent<ShellRing>(out var s)) views.Add(s);
                else if (child.TryGetComponent<HBondDash>(out var h)) views.Add(h);
                else if (child.TryGetComponent<CardHighlight>(out var c)) views.Add(c);
            }
            foreach (var v in views) Release(v);
            var leftovers = new List<GameObject>();
            foreach (Transform child in root) leftovers.Add(child.gameObject);
            foreach (var go in leftovers) Destroy(go);
        }
    }
}
