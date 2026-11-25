using System.Collections;
using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Hiệu ứng khi chất chuyển sang Đúng: nguyên tử bay từ thẻ vào vị trí chuẩn,
    /// rồi cặp electron dùng chung chạy vào giữa liên kết (B-601) hoặc electron chuyển từ kim loại sang phi kim (B-703).
    /// </summary>
    [RequireComponent(typeof(MoleculeRenderer))]
    public sealed class BondAnimator : MonoBehaviour
    {
        public float FlySeconds = 0.6f;
        public float ElectronSeconds = 1.2f;
        public bool PlayElectronEffect = true;

        MoleculeRenderer _renderer;
        Coroutine _running;
        readonly List<ElectronDot> _fx = new List<ElectronDot>();

        void Awake() => _renderer = GetComponent<MoleculeRenderer>();

        public void Stop()
        {
            if (_running != null) StopCoroutine(_running);
            _running = null;
            ClearFx();
        }

        /// <summary>Phát hiệu ứng cho phân tử vừa ghép. cardPositions: vị trí thế giới của từng thẻ trong nhóm.</summary>
        public void PlayMolecule(MoleculeData m, IList<(Element El, Vector3 World)> cardPositions)
        {
            Stop();
            _running = StartCoroutine(MoleculeRoutine(m, cardPositions));
        }

        public void PlayIonic(IonicCompoundData c, MoleculeDatabase db, IList<(Element El, Vector3 World)> cardPositions)
        {
            Stop();
            _running = StartCoroutine(IonicRoutine(c, db, cardPositions));
        }

        IEnumerator FlyIn(IList<Vector3> targets, IList<(Element El, Vector3 World)> cards)
        {
            var atoms = _renderer.Atoms;
            var used = new bool[cards?.Count ?? 0];
            var starts = new Vector3[atoms.Count];
            var root = _renderer.ContentRoot;
            for (int i = 0; i < atoms.Count; i++)
            {
                starts[i] = targets[i];
                if (cards == null) continue;
                int best = -1;
                float bestD = float.MaxValue;
                for (int k = 0; k < cards.Count; k++)
                {
                    if (used[k] || cards[k].El != atoms[i].Element) continue;
                    float d = Vector3.Distance(root.InverseTransformPoint(cards[k].World), targets[i]);
                    if (d < bestD) { bestD = d; best = k; }
                }
                if (best >= 0)
                {
                    used[best] = true;
                    starts[i] = root.InverseTransformPoint(cards[best].World);
                }
            }
            foreach (var b in _renderer.Bonds) b.gameObject.SetActive(false);
            foreach (var d in _renderer.LonePairDots) d.gameObject.SetActive(false);
            for (float t = 0; t < FlySeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / FlySeconds);
                for (int i = 0; i < atoms.Count; i++) atoms[i].transform.localPosition = Vector3.Lerp(starts[i], targets[i], k);
                yield return null;
            }
            for (int i = 0; i < atoms.Count; i++) atoms[i].transform.localPosition = targets[i];
            foreach (var b in _renderer.Bonds) b.gameObject.SetActive(true);
            foreach (var d in _renderer.LonePairDots) d.gameObject.SetActive(true);
        }

        IEnumerator MoleculeRoutine(MoleculeData m, IList<(Element, Vector3)> cards)
        {
            var targets = new List<Vector3>();
            foreach (var a in m.Atoms) targets.Add(a.Pos.ToUnity());
            yield return FlyIn(targets, cards);
            if (!PlayElectronEffect) yield break;

            // Mỗi liên kết: số cặp electron = bậc liên kết; hai electron của một cặp chạy từ hai nguyên tử vào giữa.
            var f = ViewFactory.Ensure();
            var moves = new List<(ElectronDot Dot, Vector3 From, Vector3 To)>();
            foreach (var b in m.Bonds)
            {
                var pa = targets[b.A];
                var pb = targets[b.B];
                var mid = (pa + pb) * 0.5f;
                var dir = (pb - pa).normalized;
                var side = Vector3.Cross(dir, Vector3.forward);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.up;
                side.Normalize();
                for (int p = 0; p < b.Order; p++)
                {
                    float off = (p - (b.Order - 1) / 2f) * 0.16f;
                    bool dativePair = b.Dative && p == 0;
                    // Cặp cho–nhận: cả hai electron đến từ nguyên tử cho.
                    var fromA = dativePair && b.Donor == b.B ? pb : pa;
                    var fromB = dativePair && b.Donor == b.A ? pa : pb;
                    foreach (var (from, s) in new[] { (fromA, -1f), (fromB, 1f) })
                    {
                        var dot = f.Dot(_renderer.ContentRoot);
                        dot.Setup(from, dativePair ? DativeArrow.ArrowColor : ElectronDot.Shared, 0.07f);
                        moves.Add((dot, from, mid + side * off + dir * s * 0.05f));
                        _fx.Add(dot);
                    }
                }
            }
            yield return Move(moves, ElectronSeconds);
            yield return new WaitForSeconds(0.8f);
            ClearFx();
            _running = null;
        }

        IEnumerator IonicRoutine(IonicCompoundData c, MoleculeDatabase db, IList<(Element, Vector3)> cards)
        {
            var targets = new List<Vector3>();
            foreach (var p in c.Ions) targets.Add(new Vector3(p.X, 0, 0));
            yield return FlyIn(targets, cards);
            if (!PlayElectronEffect) yield break;

            // Electron chuyển từ cation sang anion theo mục 5.2.
            var f = ViewFactory.Ensure();
            var moves = new List<(ElectronDot, Vector3, Vector3)>();
            foreach (var t in c.Transfers)
            {
                for (int e = 0; e < t.Electrons; e++)
                {
                    var from = targets[t.From] + Vector3.up * (0.25f * e);
                    var to = targets[t.To] + Vector3.up * (db.Ions[c.Ions[t.To].IonId].Radius * MoleculeRenderer.IonDisplayFactor + 0.1f) + Vector3.right * (0.18f * e);
                    var dot = f.Dot(_renderer.ContentRoot);
                    dot.Setup(from, ElectronDot.Default, 0.12f);
                    moves.Add((dot, from, to));
                    _fx.Add(dot);
                }
            }
            yield return Move(moves, ElectronSeconds * 1.3f, arc: 0.8f);
            yield return new WaitForSeconds(0.8f);
            ClearFx();
            _running = null;
        }

        static IEnumerator Move(List<(ElectronDot Dot, Vector3 From, Vector3 To)> moves, float seconds, float arc = 0f)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                foreach (var (dot, from, to) in moves)
                    if (dot != null) dot.transform.localPosition = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
                yield return null;
            }
        }

        void ClearFx()
        {
            var f = ViewFactory.Instance;
            foreach (var d in _fx) if (d != null && f != null) f.Release(d);
            _fx.Clear();
        }

        void OnDisable() => Stop();
    }
}
