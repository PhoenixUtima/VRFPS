using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.EditorTools;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Main en pose crosse sur les 4 armes générées : elle épouse la poignée sans la traverser, index en sécurité sur
    /// le flanc droit hors du pontet, ou pulpe sur la détente. Mesures physiques sur une copie de l'arme (GripProbe).
    /// </summary>
    public class GripFitTests
    {
        /// <summary>« Rifle 1 » : avec la poignée droite du magasin (GripShape).</summary>
        static readonly string[] Names =
        {
            "Pistol", "Rifle", "Shotgun", "Sniper", "Rifle 1", "Rifle 2", "Rifle 3", "Carbine 1", "Carbine 2", "Carbine 3", "Dmr 1", "Dmr 2", "Dmr 3",
            "Shotgun 1", "Shotgun 2", "Shotgun 3", "Sniper 1", "Sniper 2", "Sniper 3",
        };
        static WeaponView s_changed;

        [TearDown]
        public void PutAway() { if (s_changed) Object.DestroyImmediate(s_changed.gameObject); }

        static WeaponView Load(string name)
        {
            var words = name.Split(' ');
            var own = Prefab(words[0]);
            if (words.Length == 1) return own;
            s_changed = Object.Instantiate(own);
            s_changed.name = name;
            VRFPS.Shop.GripKit.Set(s_changed, new PaintJob().With((GripShape)int.Parse(words[1]), false));
            Assert.AreNotSame(own.GripBody.sharedMesh, s_changed.GripBody.sharedMesh);
            return s_changed;
        }

        static WeaponView Prefab(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab").GetComponent<WeaponView>();

        static Matrix4x4[] Pose(WeaponView v, HandSide side, float touch)
        {
            var a = new float[HandJoint.Count];
            HandPoses.Crosse(0f, touch, a, v.HandFit);
            var m = new Matrix4x4[HandSkeleton.BoneCount];
            GripFit.Bones(side, GripFit.Root(v, v.HandFit, side), a, m);
            return m;
        }

        /// <summary>Pire enfoncement d'une phalange (m, positif = dedans) et nom de la phalange.</summary>
        static float WorstPenetration(GripProbe p, HandSide side, Matrix4x4[] m, int b0, int b1, out int worst)
        {
            float depth = 0f; worst = -1;
            for (int b = b0; b <= b1; b++)
            {
                var l = GripFit.LinkOf(side, m, b);
                float d = p.Inside((l.A + l.B) * 0.5f) ? l.R : -p.Clearance(l.A, l.B, l.R);
                if (d > depth) { depth = d; worst = b; }
            }
            return depth;
        }

        static int PalmInside(GripProbe p, WeaponView v, HandSide side)
        {
            var root = GripFit.Root(v, v.HandFit, side);
            int n = 0;
            foreach (var pv in GripFit.PalmVertices(side))
                if (p.Inside(root.position + root.rotation * pv)) n++;
            return n;
        }

        [TestCaseSource(nameof(Names))]
        public void Weapon_HasATriggerPoint_AndAHandFit(string name)
        {
            var v = Load(name);
            Assert.IsTrue(v.TriggerPoint, "repère de la détente");
            Assert.AreEqual(0f, v.TriggerPoint.localPosition.x, 1e-4f, "dans le plan de l'arme");
            Assert.Greater(v.TriggerPoint.localPosition.z, 0.02f, "devant la poignée");
            Assert.IsTrue(v.HandFit != null && v.HandFit.IsValid, "pose crosse calée");
        }

        [TestCaseSource(nameof(Names))]
        public void OnTrigger_IndexPadRestsOnTheTrigger_TipDoesNotPokeThrough(string name)
        {
            var v = Load(name);
            var m = Pose(v, HandSide.Right, 1f);
            var trigger = GripFit.WeaponLocal(v, v.TriggerPoint);
            Assert.LessOrEqual(GripFit.IndexTipSurfaceDistance(HandSide.Right, m, trigger), 0.004f, "bout de l'index posé sur la queue de détente");
            Assert.Less(Vector3.Distance(GripFit.IndexPad(HandSide.Right, m), trigger), 0.008f, "plutôt avec la pulpe");
            // Le bout du gant peut dépasser un peu à gauche de la queue de détente, dans l'ouverture du pontet.
            Assert.GreaterOrEqual(GripFit.IndexTip(HandSide.Right, m).x, GripFit.TipLeftLimit - 0.002f, "le bout de l'index ne ressort pas loin à gauche");
            using (var p = new GripProbe(v.gameObject))
                Assert.Less(WorstPenetration(p, HandSide.Right, m, HandSkeleton.FingerBone(0, 0), HandSkeleton.FingerBone(0, 2), out _), 0.001f,
                    "l'index ne traverse pas la détente");
        }

        [TestCaseSource(nameof(Names))]
        public void Safe_IndexLiesFlatOnTheRightFlank_OutOfTheGuard(string name)
        {
            var v = Load(name);
            var m = Pose(v, HandSide.Right, 0f);
            using (var p = new GripProbe(v.gameObject))
            {
                for (int j = 0; j < 3; j++)
                {
                    var l = GripFit.LinkOf(HandSide.Right, m, HandSkeleton.FingerBone(0, j));
                    Assert.GreaterOrEqual(Mathf.Min(l.A.x, l.B.x) - l.R, 0.006f, $"phalange {j + 1} hors du pontet (côté droit)");
                    float c = p.Clearance(l.A, l.B, l.R);
                    Assert.GreaterOrEqual(c, -0.001f, $"phalange {j + 1} ne traverse pas la carcasse");
                    if (j > 0) Assert.LessOrEqual(c, 0.005f, $"phalange {j + 1} posée sur le flanc"); // les vraies carcasses ont du relief (creux, commandes)
                }
            }
        }

        [TestCaseSource(nameof(Names))]
        public void WrappedFingers_TouchTheGrip_WithoutGoingThrough(string name)
        {
            var v = Load(name);
            var m = Pose(v, HandSide.Right, 0f);
            using (var p = new GripProbe(v.gameObject))
            {
                for (int f = 1; f < 4; f++)
                {
                    float touching = float.MaxValue;
                    for (int j = 0; j < 3; j++)
                    {
                        var l = GripFit.LinkOf(HandSide.Right, m, HandSkeleton.FingerBone(f, j));
                        Assert.IsFalse(p.Inside((l.A + l.B) * 0.5f), $"doigt {f} phalange {j + 1} noyée");
                        float c = p.Clearance(l.A, l.B, l.R);
                        Assert.GreaterOrEqual(c, -0.001f, $"doigt {f} phalange {j + 1} dans l'arme");
                        touching = Mathf.Min(touching, c);
                    }
                    Assert.LessOrEqual(touching, 0.002f, $"doigt {f} posé sur la poignée");
                }
            }
        }

        [TestCaseSource(nameof(Names))]
        public void ThumbAndPalm_DoNotGoThroughTheWeapon(string name)
        {
            var v = Load(name);
            using (var p = new GripProbe(v.gameObject))
            {
                var m = Pose(v, HandSide.Right, 0f);
                Assert.Less(WorstPenetration(p, HandSide.Right, m, HandSkeleton.ThumbCmc, HandSkeleton.ThumbCmc, out _), GripFit.ThumbBaseSquashMax + 0.0005f, "base du pouce");
                Assert.Less(WorstPenetration(p, HandSide.Right, m, HandSkeleton.ThumbMcp, HandSkeleton.ThumbIp, out int b), 0.001f, $"pouce (os {b})");
                Assert.Less(GripFit.LinkOf(HandSide.Right, m, HandSkeleton.ThumbIp).B.x, 0f, "pouce sur le flanc gauche");
                Assert.AreEqual(0, PalmInside(p, v, HandSide.Right), "sommets de la paume dans l'arme");
            }
        }

        [TestCaseSource(nameof(Names))]
        public void LeftHand_Mirrored_StaysOutOfTheWeapon(string name)
        {
            var v = Load(name);
            using (var p = new GripProbe(v.gameObject))
            {
                foreach (float touch in new[] { 0f, 1f })
                {
                    var m = Pose(v, HandSide.Left, touch);
                    Assert.Less(WorstPenetration(p, HandSide.Left, m, HandSkeleton.ThumbCmc, HandSkeleton.ThumbCmc, out _), GripFit.ThumbBaseSquashMax + 0.0025f, $"contact {touch} : base du pouce");
                    Assert.Less(WorstPenetration(p, HandSide.Left, m, HandSkeleton.ThumbMcp, HandSkeleton.BoneCount - 1, out int b), 0.0025f, $"contact {touch} : os {b}");
                }
                Assert.LessOrEqual(PalmInside(p, v, HandSide.Left), 3, "paume gauche");
            }
        }
    }
}
