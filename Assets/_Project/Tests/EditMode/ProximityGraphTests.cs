using System.Linq;
using System.Numerics;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    public class ProximityGraphTests
    {
        [Test]
        public void ConnectsBelowThreshold_SplitsAbove()
        {
            var g = new ProximityGraph();
            Assert.AreEqual(1, g.Build(Layout(("H", 0, 0), ("H", 8.4f, 0))).Count);
            g.Reset();
            Assert.AreEqual(2, g.Build(Layout(("H", 0, 0), ("H", 8.6f, 0))).Count);
        }

        [Test]
        public void Hysteresis_KeepsEdgeUntilDisconnectThreshold()
        {
            var g = new ProximityGraph();
            var cards = Layout(("O", 0, 0), ("H", 7, 0));
            Assert.AreEqual(1, g.Build(cards).Count);

            cards[1].Position = new Vector3(0.095f, 0, 0); // 9,5 cm: giữa hai ngưỡng
            Assert.AreEqual(1, g.Build(cards).Count, "Cạnh đã có chỉ bị xóa khi vượt ngưỡng tách");

            cards[1].Position = new Vector3(0.11f, 0, 0);  // 11 cm
            Assert.AreEqual(2, g.Build(cards).Count);

            cards[1].Position = new Vector3(0.095f, 0, 0); // quay lại 9,5 cm: chưa đủ để nối mới
            Assert.AreEqual(2, g.Build(cards).Count);
        }

        [Test]
        public void SingleThreshold_WhenDisconnectEqualsConnect()
        {
            var g = new ProximityGraph { DisconnectThreshold = 0.085f };
            var cards = Layout(("O", 0, 0), ("H", 7, 0));
            g.Build(cards);
            cards[1].Position = new Vector3(0.095f, 0, 0);
            Assert.AreEqual(2, g.Build(cards).Count);
        }

        [Test]
        public void TerminalAcceptsOnlyOneEdge()
        {
            var groups = new ProximityGraph().Build(Layout(Line(7, "H", "H", "H").ToArray()));
            Assert.AreEqual(2, groups.Count);
            Assert.AreEqual(2, groups[0].Nodes.Count);
            Assert.AreEqual(1, groups[0].Edges.Count);
        }

        [Test]
        public void CentralEdgesFirst_PreventsFakeHH()
        {
            // H sát nhau (60°) vẫn phải nối với C, không nối H–H.
            var groups = new ProximityGraph().Build(Layout(Around("C", 7, ("H", 0), ("H", 60), ("H", 120), ("H", 180)).ToArray()));
            Assert.AreEqual(1, groups.Count);
            var g = groups[0];
            Assert.AreEqual(4, g.Edges.Count);
            Assert.IsTrue(g.Edges.All(e => g.Nodes[e.A].Element == Element.C || g.Nodes[e.B].Element == Element.C));
            Assert.AreEqual(Element.C, g.Nodes[g.CentralIndex].Element);
        }

        [Test]
        public void InvisibleCardsAreIgnored()
        {
            var cards = Layout(("O", 0, 0), ("H", 7, 0), ("H", -7, 0));
            cards[2].IsVisible = false;
            var groups = new ProximityGraph().Build(cards);
            Assert.AreEqual(1, groups.Count);
            Assert.AreEqual(2, groups[0].Nodes.Count);
        }

        [Test]
        public void CentroidAndCentralIndex()
        {
            var groups = new ProximityGraph().Build(Layout(Line(7, "H", "O", "H").ToArray()));
            var g = groups[0];
            Assert.AreEqual(0.07f, g.Centroid.X, 1e-5f);
            Assert.AreEqual(Element.O, g.AnchorNode.Element);

            var h2 = new ProximityGraph().Build(Layout(Line(7, "H", "H").ToArray()))[0];
            Assert.AreEqual(-1, h2.CentralIndex);
            Assert.AreEqual("H-A", h2.AnchorNode.CardId);
        }

        [Test]
        public void EdgeChangesCountedForFlickerExperiment()
        {
            var g = new ProximityGraph();
            var cards = Layout(("O", 0, 0), ("H", 7, 0));
            g.Build(cards);
            Assert.AreEqual(1, g.LastEdgeChanges);
            g.Build(cards);
            Assert.AreEqual(0, g.LastEdgeChanges);
        }
    }
}
