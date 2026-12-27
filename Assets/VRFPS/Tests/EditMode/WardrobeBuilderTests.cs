using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRFPS.Core;
using VRFPS.EditorTools;
using VRFPS.Shop;

namespace VRFPS.Tests
{
    /// <summary>La penderie montée pour de vrai : tailles, sens, mouvements des fichiers.</summary>
    public class WardrobeBuilderTests
    {
        WardrobeBoard _board;

        [OneTimeSetUp]
        public void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _board = WardrobeBuilder.Build(new GameObject("Essai").transform, Vector3.zero, Quaternion.identity);
        }

        [OneTimeTearDown]
        public void Clean() { if (_board) Object.DestroyImmediate(_board.transform.parent.gameObject); }

        static void Near(Vector3 want, Vector3 got, float far, string what) => Assert.Less(Vector3.Distance(want, got), far, $"{what} : {got:F3} au lieu de {want:F3}");

        [Test]
        public void Pieces_AreAtTheirPlace_InMetres()
        {
            Near(new Vector3(0f, 2.114f, 0.42f), _board.Top.Here.Carriage.position, 0.002f, "chariot de la veste");
            Near(new Vector3(-0.032f, 2.133f, 0.24f), _board.Legs.Here.Carriage.position, 0.002f, "chariot du pantalon");
            Near(new Vector3(-1.145f, 0.611f, 0f), _board.Pushers[5].position, 0.002f, "flèche droite du pantalon, à droite du joueur");
            Near(new Vector3(2.474f, 1.887f, 0f), _board.Plates[0].position, 0.02f, "plaque de la Garde, à gauche");
            Near(new Vector3(0.021f, 1.905f, 0.54f), _board.Helmet.transform.parent.position, 0.005f, "casque au-dessus de la veste");
            Assert.That(_board.Helmet.bounds.center.y, Is.InRange(1.75f, 2.05f), "casque");
        }

        [Test]
        public void Clips_LastWhatTheRulesSay()
        {
            Assert.AreEqual(WardrobeMoves.ArmIn, _board.ArmEnters.length, 0.02f);
            Assert.AreEqual(WardrobeMoves.ArmOut, _board.ArmLeaves.length, 0.02f);
            foreach (var r in new[] { _board.Top, _board.Legs })
            {
                foreach (var c in new[] { r.OutLeft, r.OutRight }) Assert.AreEqual(WardrobeMoves.Rail, c.length, 0.02f, c.name);
                foreach (var c in new[] { r.InLeft, r.InRight }) Assert.AreEqual(WardrobeMoves.Enter, c.length, 0.02f, c.name);
                foreach (var c in new[] { r.OutLeft, r.OutRight, r.InLeft, r.InRight }) Assert.IsTrue(c.legacy, c.name);
            }
        }

        /// <summary>Vers la gauche du joueur : +x ; la course et sa vitesse sont celles des règles, et chaque pièce finit derrière un passage.</summary>
        [Test]
        public void Garments_SlideTheRightWay_AsTheRulesSay()
        {
            foreach (var (rack, run) in new[] { (_board.Top, WardrobeMoves.TopRun), (_board.Legs, WardrobeMoves.LegsRun) })
            {
                float rest = rack.Here.Carriage.position.x;
                foreach (var (gone, come, sign) in new[] { (rack.OutLeft, rack.InLeft, 1f), (rack.OutRight, rack.InRight, -1f) })
                {
                    for (float t = 0f; t < WardrobeMoves.Rail; t += 0.25f)
                    {
                        gone.SampleAnimation(rack.Here.Root, t);
                        Assert.AreEqual(rest + sign * run * WardrobeMoves.Travel(t), rack.Here.Carriage.position.x, 0.03f, $"{gone.name} à {t} s");
                        come.SampleAnimation(rack.Here.Root, t);
                        Assert.AreEqual(rest - sign * run * (1f - WardrobeMoves.Travel(t)), rack.Here.Carriage.position.x, 0.03f, $"{come.name} à {t} s");
                    }
                    come.SampleAnimation(rack.Here.Root, come.length - 1e-4f);
                    Assert.AreEqual(rest, rack.Here.Carriage.position.x, 0.003f, "revenu sous sa place");
                }
                rack.OutLeft.SampleAnimation(rack.Here.Root, 0f);
                Assert.Greater(rest + run, _board.HideLeft);
                Assert.Less(rest - run, -_board.HideRight);
            }
        }

        [Test]
        public void Arm_GoesBehindTheWall()
        {
            var tip = _board.Helmet.transform.parent;
            _board.ArmEnters.SampleAnimation(_board.Arm, _board.ArmEnters.length - 1e-4f);
            Assert.Less(tip.position.z, -0.15f, "casque derrière les volets");
            _board.ArmEnters.SampleAnimation(_board.Arm, 0f);
            Assert.Greater(tip.position.z, 0.45f);
        }

        [Test]
        public void StaysLight()
        {
            bool Spare(Renderer r) => r.transform.IsChildOf(_board.Top.Spare.Root.transform) || r.transform.IsChildOf(_board.Legs.Spare.Root.transform);
            int all = _board.GetComponentsInChildren<Renderer>().Where(r => !Spare(r) && r != _board.Helmet)
                .Sum(r => Triangles(r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh));
            Assert.Less(all, 70000, "une tenue, son bras, ses rails");
            Assert.LessOrEqual(_board.GetComponentsInChildren<Light>().Length, 3);
        }

        static int Triangles(Mesh m) => Enumerable.Range(0, m.subMeshCount).Sum(i => (int)m.GetIndexCount(i) / 3);
    }
}
