using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;
using Progress = VRFPS.Core.Progress;

namespace VRFPS.Tests
{
    public class GripShapesTests
    {
        [Test]
        public void PaintJob_KeepsShapeAndForeGrip_BesidesThePaint()
        {
            var j = new PaintJob().With(PaintZone.Grip, 31, 7).With(GripShape.Fingers, true);
            Assert.AreEqual((GripShape.Fingers, true, 31, 7), (j.Grip, j.Fore, j.Color(PaintZone.Grip), j.Pattern(PaintZone.Grip)));
            j = j.With(PaintZone.Grip, 0, 0);
            Assert.IsTrue(j.Bare, "plus de peinture");
            Assert.AreEqual((GripShape.Fingers, true), (j.Grip, j.Fore));
            Assert.AreEqual(j.Raw, j.Unpainted.Raw);
            Assert.AreEqual(GripShape.Own, ShopRules.Clean(new PaintJob(7ul << 40)).Grip, "forme inconnue");

            var p = new Progress();
            p.SetPaint("Rifle", j);
            Assert.AreEqual(j.Raw, Progress.Read(p.Write()).Paint("Rifle").Raw, "gardée sans peinture");
        }

        [Test]
        public void EveryLongGun_HasItsForms_LightEnough_JoinedToTheFrame()
        {
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab").GetComponent<WeaponView>();
                Assert.AreEqual(GripShapes.Fits(id) ? GripShapes.Count - 1 : 0, v.GripForms.Length, id.ToString());
                Assert.AreEqual(GripShapes.FitsFore(id), v.ForeAt != Vector3.zero, id + " à l'avant");
                if (!GripShapes.Fits(id)) continue;
                int own = VRFPS.EditorTools.BlenderModels.Triangles(v.GripBody.sharedMesh).Length;
                var box = v.GripBody.sharedMesh.bounds;
                foreach (var f in v.GripForms)
                {
                    Assert.Less(VRFPS.EditorTools.BlenderModels.Triangles(f.Mesh).Length, own + 9000 * 3, f.Mesh.name);
                    Assert.Greater(f.Mesh.lodCount, 1, f.Mesh.name);
                    Assert.Less(Vector3.Distance(box.max, f.Mesh.bounds.max) + Vector3.Distance(box.min, f.Mesh.bounds.min), 0.02f, "même encombrement");
                }
            }
        }

        [Test]
        public void Move_LeavesTheTopAlone_LeansTheBottom()
        {
            var top = new Vector3(0.01f, 0.0039f, 0f);
            foreach (GripShape s in System.Enum.GetValues(typeof(GripShape))) Assert.Less(Vector3.Distance(top, GripShapes.Move(top, s)), 0.0005f, s.ToString());
            var low = new Vector3(0f, -0.065f, -0.03f);
            Assert.Greater(GripShapes.Move(low, GripShape.Straight).z, low.z + 0.008f);
            Assert.Less(GripShapes.Move(low, GripShape.Raked).z, low.z - 0.006f);
        }
    }
}
