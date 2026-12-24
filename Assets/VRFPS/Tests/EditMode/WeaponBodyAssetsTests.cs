using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Enveloppe des armes générées (E12) : quelques pavés qui couvrent tout l'arme, bien moins de vide qu'un pavé unique.</summary>
    public class WeaponBodyAssetsTests
    {
        static WeaponView[] Weapons() =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<WeaponRig>().Prefabs;

        static List<Vector3> Vertices(WeaponView v)
        {
            var pts = new List<Vector3>();
            foreach (var mf in v.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || (v.MuzzleFlash && mf.transform.IsChildOf(v.MuzzleFlash.transform))) continue;
                if (v.MagWellGlow && mf.transform.IsChildOf(v.MagWellGlow.transform)) continue;
                if (System.Array.Exists(v.OtherMagazines, o => o.Model == mf.gameObject)) continue; // tambour, petit chargeur : éteints, l'enveloppe est celle de l'arme d'origine
                var m = v.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var p in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(p));
            }
            return pts;
        }

        static float Volume(Bounds b) => b.size.x * b.size.y * b.size.z;

        [Test]
        public void Weapons_BodyParts_CoverEveryVertex_FewParts()
        {
            foreach (var v in Weapons())
            {
                Assert.IsNotNull(v.BodyParts, v.name);
                Assert.That(v.BodyParts.Length, Is.InRange(2, WeaponHull.MaxParts), v.name);
                foreach (var p in Vertices(v))
                {
                    bool inside = false;
                    foreach (var b in v.BodyParts)
                    {
                        var e = b; e.Expand(0.002f);
                        if (e.Contains(p)) { inside = true; break; }
                    }
                    Assert.IsTrue(inside, $"{v.name} : sommet {p} hors de l'enveloppe");
                }
            }
        }

        [Test]
        public void Weapons_BodyParts_MuchTighterThanOneBox()
        {
            foreach (var v in Weapons())
            {
                var all = new Bounds(v.BodyParts[0].center, Vector3.zero);
                float sum = 0f;
                foreach (var b in v.BodyParts) { all.Encapsulate(b); sum += Volume(b); }
                float limit = v.Id == WeaponId.Pistol ? 0.9f : 0.7f;
                Assert.Less(sum, Volume(all) * limit, $"{v.name} : {sum / Volume(all):P0} du pavé unique");
            }
        }
    }
}
