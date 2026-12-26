using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>R3 : les casiers (viseurs, accessoires) et les râteliers à chargeurs, près du râtelier, à portée du joueur qui apparaît.</summary>
    public class LockerSceneTests
    {
        [Test]
        public void LockersAndMagazines_NextToRack_RigBetween()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var lockers = all.Select(t => t.GetComponent<OpticLocker>()).Where(l => l).ToArray();
                var racks = all.Select(t => t.GetComponent<WeaponRack>()).Where(r => r).ToArray();
                Assert.AreEqual(2, lockers.Length, "viseurs d'un côté, accessoires de l'autre : relancer SceneBuilder.BuildAll");
                CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(Optic)).Cast<Optic>().Where(o => o != Optic.None), lockers.SelectMany(l => l.Holds), "chaque objet une fois");
                Assert.IsTrue(lockers.All(l => l.Holds.Select(o => OpticRules.PlaceOf(o) == MountPlace.Rail).Distinct().Count() == 1), "pas de mélange");
                foreach (var l in lockers)
                {
                    Assert.AreEqual(l.Holds.Length, l.Slots.Length, "un emplacement par objet");
                    Assert.IsTrue(l.Slots.All(s => s), $"{l.name} : emplacements");
                    foreach (var s in l.Slots) Assert.That(s.position.y, Is.InRange(0.8f, 1.6f), $"{s.name} à hauteur de main");
                    Assert.Less(l.transform.position.z, 0f, $"{l.name} derrière la ligne de tir");
                    Assert.Less(racks.Min(r => Vector3.Distance(Flat(r.transform.position), Flat(l.transform.position))), 2.1f,
                        $"{l.name} près d'un râtelier");
                }
                var rig = all.First(t => t.name == "XR Rig");
                var mags = all.Select(t => t.GetComponent<MagazineRack>()).Single(m => m);
                CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(AmmoType)).Cast<AmmoType>().Where(t => t != AmmoType.Shell12), MagazineRack.Types, "un râtelier par chargeur");
                Assert.AreEqual(MagazineRack.Types.Length, mags.Slots.Length);
                for (int i = 0; i < mags.Slots.Length; i++)
                {
                    Assert.That(mags.Slots[i].position.y, Is.InRange(0.8f, 1.6f), $"{mags.Slots[i].name} à hauteur de main");
                    for (int j = 0; j < i; j++) Assert.Greater(Vector3.Distance(mags.Slots[i].position, mags.Slots[j].position), RackRules.ReturnReach);
                }
                Assert.Less(Vector3.Distance(Flat(mags.transform.position), Flat(rig.position)), 1.5f);
                Assert.Less(lockers.Max(l => Vector3.Distance(Flat(l.transform.position), Flat(rig.position))), 1.5f,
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
