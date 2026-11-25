using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>Màn hình debug vẽ cạnh và khoảng cách (cm) giữa các thẻ trên AR (A-403).</summary>
    public sealed class DebugGraphView : MonoBehaviour
    {
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
        readonly List<TextMeshPro> _labels = new List<TextMeshPro>();

        public void Draw(IEnumerable<CardGroup> groups)
        {
            int k = 0;
            foreach (var g in groups)
            foreach (var e in g.Edges)
            {
                var a = g.Nodes[e.A].Position.ToUnity() + UnityEngine.Vector3.up * 0.005f;
                var b = g.Nodes[e.B].Position.ToUnity() + UnityEngine.Vector3.up * 0.005f;
                var line = Line(k);
                line.SetPosition(0, a);
                line.SetPosition(1, b);
                var label = Label(k);
                label.text = $"{System.Numerics.Vector3.Distance(g.Nodes[e.A].Position, g.Nodes[e.B].Position) * 100f:0.0} cm";
                label.transform.position = (a + b) * 0.5f + UnityEngine.Vector3.up * 0.015f;
                k++;
            }
            for (int i = 0; i < _lines.Count; i++)
            {
                _lines[i].gameObject.SetActive(i < k);
                _labels[i].gameObject.SetActive(i < k);
            }
        }

        LineRenderer Line(int i)
        {
            while (_lines.Count <= i)
            {
                var go = new GameObject("Edge" + _lines.Count);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.widthMultiplier = 0.003f;
                lr.sharedMaterial = MaterialLibrary.Unlit;
                lr.startColor = lr.endColor = Color.cyan;
                _lines.Add(lr);
                var label = UIFactory.CreateWorldLabel(transform, "Dist" + _labels.Count, 0.08f);
                label.color = Color.cyan;
                _labels.Add(label);
            }
            return _lines[i];
        }

        TextMeshPro Label(int i) => _labels[i];
    }
}
