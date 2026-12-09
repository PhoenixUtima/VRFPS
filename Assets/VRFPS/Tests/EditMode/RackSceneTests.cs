using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>R2 : un râtelier par poste, derrière la ligne de tir, et le joueur apparaît à côté.</summary>
    public class RackSceneTests
    {
        [Test]
        public void OneRack_In200mLane_BehindTheLine_RigNextToIt()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var racks = all.Select(t => t.GetComponent<WeaponRack>()).Where(r => r).ToArray();
                Assert.AreEqual(1, racks.Length, "un seul coin équipement : relancer SceneBuilder.BuildAll");
                var lane200 = all.First(t => t.name == "Target_200m").position.x;
                Assert.Less(Mathf.Abs(racks[0].transform.position.x - lane200), 1.5f, "dans le couloir des 200 m");
                foreach (var r in racks)
                {
                    Assert.Less(r.transform.position.z, 0f, $"{r.name} derrière la ligne de tir");
                    Assert.AreEqual(System.Enum.GetValues(typeof(WeaponId)).Length, r.Slots.Length);
                    Assert.IsTrue(r.Slots.All(s => s), $"{r.name} : emplacements");
                    foreach (var s in r.Slots) Assert.That(s.position.y, Is.InRange(0.6f, 1.7f), $"{s.name} à hauteur de main");
                }
                var rig = all.First(t => t.name == "XR Rig");
                float nearest = racks.Min(r => Vector3.Distance(Flat(r.transform.position), Flat(rig.position)));
                Assert.Less(nearest, 1.2f, "le joueur apparaît à côté du râtelier");
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
