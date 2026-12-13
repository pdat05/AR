using System;
using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Hiệu ứng nguyên tử nhường hoặc nhận electron rồi thành ion (bài 11 mục I), chạy trên mô hình lớp electron.
    /// Nhường: electron lớp ngoài bay ra xa, vòng ngoài mờ dần. Nhận: electron bay từ ngoài vào đúng chỗ trống.
    /// Gắn cùng GameObject với MoleculeRenderer. Nơi gọi dùng <see cref="ShowAtom"/> mỗi khung hình thay cho
    /// MoleculeRenderer.ShowShells để không ghi đè mô hình ion.
    /// </summary>
    [RequireComponent(typeof(MoleculeRenderer))]
    public sealed class IonTransferView : MonoBehaviour
    {
        public float LoseSeconds = 1.2f, GainSeconds = 1.5f;

        MoleculeRenderer _renderer;
        readonly List<(ElectronDot Dot, Vector3 From, Vector3 To)> _moves = new List<(ElectronDot, Vector3, Vector3)>();
        ShellRing _outer;
        IonData _ion;
        Action _done;
        float _time;

        public bool IsPlaying { get; private set; }
        /// <summary>Ion đang hiện sau khi chạy xong, null khi còn là nguyên tử.</summary>
        public IonData ShownIon { get; private set; }

        MoleculeRenderer Renderer => _renderer ? _renderer : (_renderer = GetComponent<MoleculeRenderer>());

        /// <summary>Hiện nguyên tử, trừ khi nguyên tố này đang chạy hiệu ứng hoặc đã thành ion.</summary>
        public void ShowAtom(Element e)
        {
            if ((IsPlaying || ShownIon != null) && _ion.El == e) return;
            ResetToAtom();
            Renderer.ShowShells(e);
        }

        /// <summary>Chạy hiệu ứng; onDone gọi một lần khi mô hình đã thành ion. Đang chạy thì bỏ qua.</summary>
        public void Play(IonData ion, Action onDone = null)
        {
            if (IsPlaying) return;
            ResetToAtom();
            _ion = ion;
            _done = onDone;
            _time = 0f;
            IsPlaying = true;
            Renderer.ShowShells(ion.El);
            foreach (var r in Renderer.Rings) r.DegreesPerSecond = 0f; // đứng yên để electron bay đúng chỗ

            var shells = Elements.Info(ion.El).Shells;
            int k = shells.Length - 1, n = Mathf.Abs(ion.Charge);
            _outer = Renderer.Rings[k];
            for (int j = 0; j < n; j++)
            {
                // Nhường: các electron cuối của lớp ngoài. Nhận: các chỗ trống, nằm ngay sau electron có sẵn.
                int slot = ion.Charge > 0 ? shells[k] - 1 - j : shells[k] + j;
                var at = Renderer.ContentRoot.InverseTransformPoint(_outer.DotPosition(slot));
                var away = at + at.normalized * 2.2f + Vector3.up * (1.2f + 0.4f * j);
                var dot = ViewFactory.Ensure().Dot(Renderer.ContentRoot);
                if (ion.Charge > 0) { _outer.SetDotVisible(slot, false); _moves.Add((dot, at, away)); }
                else _moves.Add((dot, away, at));
            }
            Apply(0f);
        }

        /// <summary>Bỏ hiệu ứng và ion, về lại trạng thái nguyên tử (thẻ bị cất hoặc đổi hoạt động).</summary>
        public void ResetToAtom()
        {
            bool had = IsPlaying || ShownIon != null;
            IsPlaying = false;
            ShownIon = null;
            _done = null;
            ClearDots();
            if (had) Renderer.Clear();
        }

        void Update()
        {
            if (!IsPlaying) return;
            _time += Time.deltaTime;
            float t = Mathf.Clamp01(_time / (_ion.Charge > 0 ? LoseSeconds : GainSeconds));
            Apply(t);
            if (t >= 1f) Finish();
        }

        void Apply(float t)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            bool lose = _ion.Charge > 0;
            foreach (var (dot, from, to) in _moves)
            {
                var c = ElectronDot.Default;
                c.a *= lose ? 1f - Mathf.InverseLerp(0.6f, 1f, t) : Mathf.InverseLerp(0f, 0.25f, t);
                dot.Setup(Vector3.Lerp(from, to, k), c, 0.1f);
            }
            if (lose) _outer.SetRingAlpha(1f - Mathf.InverseLerp(0.4f, 1f, t));
        }

        void Finish()
        {
            // Giữ góc quay của các vòng còn lại để electron không nhảy chỗ khi đổi sang mô hình ion.
            var turns = new List<Quaternion>();
            foreach (var r in Renderer.Rings) turns.Add(r.transform.localRotation);
            ClearDots();
            IsPlaying = false;
            ShownIon = _ion;
            Renderer.ShowIonShells(_ion);
            for (int i = 0; i < Renderer.Rings.Count; i++) Renderer.Rings[i].transform.localRotation = turns[i];
            var done = _done;
            _done = null;
            done?.Invoke();
        }

        void ClearDots()
        {
            var f = ViewFactory.Instance;
            foreach (var m in _moves) if (m.Dot != null && f != null) f.Release(m.Dot);
            _moves.Clear();
        }

        void OnDisable()
        {
            if (IsPlaying) ResetToAtom(); // thẻ mất dấu giữa chừng: làm lại từ đầu
        }
    }
}
