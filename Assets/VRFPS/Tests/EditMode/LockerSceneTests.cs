using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>R3 : un casier de viseurs par poste, près du râtelier, à portée du joueur qui apparaît.</summary>
    public class LockerSceneTests
    {
        [Test]
        public void OneLocker_NextToRack_RigBetween()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var lockers = all.Select(t => t.GetComponent<OpticLocker>()).Where(l => l).ToArray();
                var racks = all.Select(t => t.GetComponent<WeaponRack>()).Where(r => r).ToArray();
                Assert.AreEqual(1, lockers.Length, "un seul coin équipement : relancer SceneBuilder.BuildAll");
                foreach (var l in lockers)
                {
                    Assert.AreEqual(System.Enum.GetValues(typeof(Optic)).Length - 1, l.Slots.Length, "un emplacement par viseur");
                    Assert.IsTrue(l.Slots.All(s => s), $"{l.name} : emplacements");
                    foreach (var s in l.Slots) Assert.That(s.position.y, Is.InRange(0.8f, 1.6f), $"{s.name} à hauteur de main");
                    Assert.Less(l.transform.position.z, 0f, $"{l.name} derrière la ligne de tir");
                    Assert.Less(racks.Min(r => Vector3.Distance(Flat(r.transform.position), Flat(l.transform.position))), 1.5f,
                        $"{l.name} près d'un râtelier");
                }
                var rig = all.First(t => t.name == "XR Rig");
                Assert.Less(lockers.Min(l => Vector3.Distance(Flat(l.transform.position), Flat(rig.position))), 1.5f,
                    "le joueur apparaît à portée du casier");
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
