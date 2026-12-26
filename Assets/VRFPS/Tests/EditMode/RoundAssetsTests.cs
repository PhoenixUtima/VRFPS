using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Cartouches générées (E11) : vraies cartouches partout, haut des chargeurs, fenêtre de chargement à la main.</summary>
    public class RoundAssetsTests
    {
        static WeaponRig Rig() =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<WeaponRig>();

        static Mesh MeshOf(GameObject go) => go.GetComponentInChildren<MeshFilter>(true).sharedMesh;

        static readonly AmmoType[] MagTypes = { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 };

        [Test]
        public void RoundMeshes_HaveCaseBulletPrimer_AndRealLength()
        {
            foreach (var (t, len) in new[] { (AmmoType.Pistol9, 0.0297f), (AmmoType.Rifle556, 0.0574f), (AmmoType.Sniper308, 0.0711f), (AmmoType.Shell12, 0.070f) })
            {
                var m = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/VRFPS/Meshes/Ammo/Round_{t}.asset");
                Assert.IsNotNull(m, t.ToString());
                Assert.AreEqual(VRFPS.EditorTools.RoundMeshes.Mats(t).Length, m.subMeshCount, $"{t} : une matière par morceau");
                Assert.AreEqual(len, m.bounds.size.z, 0.0015f, $"{t} : longueur");
                Assert.Greater(m.vertexCount, 600, $"{t} : assez de détail");
            }
        }

        [Test]
        public void ChamberRounds_AreRealRounds()
        {
            foreach (var v in Rig().Prefabs)
            {
                var ammo = WeaponCatalog.RoundOf(WeaponCatalog.Get(v.Id).Ammo);
                Assert.IsNotNull(v.ChamberRound, v.name);
                Assert.AreEqual("Round_" + ammo, MeshOf(v.ChamberRound).name, v.name);
                Assert.IsFalse(v.ChamberRound.activeSelf, v.name);
            }
        }

        [Test]
        public void ChamberPort_OnRightSide_ExceptShotgun()
        {
            foreach (var v in Rig().Prefabs)
            {
                if (v.Id == WeaponId.Shotgun) { Assert.IsNull(v.ChamberPort, "fusil à pompe : fenêtre de chargement à part"); continue; }
                Assert.IsNotNull(v.ChamberPort, v.name);
                Assert.Greater(v.ChamberPort.localPosition.x, 0.008f, $"{v.name} : à droite");
                Assert.Greater(v.ChamberPort.localPosition.y, 0.02f, $"{v.name} : au niveau de la culasse");
            }
        }

        [Test]
        public void Magazines_TwoTopRounds_Staggered_NoPlaceholder()
        {
            foreach (var t in MagTypes)
            {
                var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Ammo/Magazine_{t}.prefab").GetComponent<MagazineView>();
                Assert.AreEqual(2, v.TopRounds.Length, t.ToString());
                Assert.IsNotNull(v.TopRounds[0], t.ToString());
                Assert.IsNotNull(v.TopRounds[1], t.ToString());
                Assert.AreEqual("Round_" + t, MeshOf(v.TopRounds[0]).name);
                var a = v.TopRounds[0].transform.localPosition;
                var b = v.TopRounds[1].transform.localPosition;
                Assert.Less(a.z * b.z, 0f, $"{t} : deux rangs, de part et d'autre");
                Assert.Greater(v.RoundTopY, v.RoundSecondY, t.ToString());
                float r = t == AmmoType.Sniper308 ? 0.006f : 0.0048f;
                Assert.Greater(v.RoundTopY + r, 0f, $"{t} : celle du dessus affleure les lèvres");
                Assert.Less(v.RoundTopY, 0f, $"{t} : elle est dans le chargeur, pas posée dessus");
                Assert.Greater(v.TopRounds[0].transform.TransformDirection(Vector3.forward).x, 0.99f, $"{t} : pointe vers l'avant (+x)");
            }
        }

        [Test]
        public void ShellAndBandolier_UseRealShell()
        {
            Assert.AreEqual("Round_Shell12", MeshOf(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Ammo/Shell.prefab")).name);
            var belt = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Ammo/Bandolier.prefab");
            Assert.AreEqual("Round_Shell12", belt.transform.Find("Loop0").GetComponent<MeshFilter>().sharedMesh.name);
        }

        [Test]
        public void LooseRoundPrefabs_HavePhysics()
        {
            foreach (var t in MagTypes)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Ammo/Round_{t}.prefab");
                Assert.IsNotNull(go, t.ToString());
                Assert.IsNotNull(go.GetComponent<Rigidbody>(), t.ToString());
                var c = go.GetComponent<CapsuleCollider>();
                Assert.AreEqual(2, c.direction);
                Assert.AreEqual(RoundLength(t), c.height, 0.002f);
            }
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var loose = player.GetComponent<VRFPS.Weapons.LooseRounds>();
            Assert.IsNotNull(loose, "LooseRounds sur le joueur");
            foreach (var t in MagTypes) Assert.IsNotNull(loose.Rounds[(int)t], "cartouche tombée " + t);
        }

        static float RoundLength(AmmoType t) => t == AmmoType.Pistol9 ? 0.0297f : t == AmmoType.Rifle556 ? 0.0574f : 0.0711f;

        [Test]
        public void FxLibrary_HasLiveRoundMeshes()
        {
            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>("Assets/VRFPS/Resources/VRFPS/FxLibrary.asset");
            for (int k = 0; k < 4; k++) Assert.IsNotNull(lib.RoundMeshes[k], ((CasingKind)k).ToString());
            Assert.AreEqual("Round_Shell12", lib.RoundMeshes[(int)CasingKind.Shell].name);
            Assert.AreEqual(lib.RoundMeshes[(int)CasingKind.Rifle].subMeshCount, lib.RoundMats.Length);
            foreach (var m in lib.RoundMats) Assert.IsNotNull(m);
        }
    }
}
