using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Pistolet perfectionné (étape 2, 2026-12-10) : canon entier qui recule puis bascule, balle dans le canon.</summary>
    public class BarrelTiltTests
    {
        [Test]
        public void Pose_Rest_Nothing()
        {
            var (back, deg) = BarrelTilt.Pose(0f);
            Assert.AreEqual(0f, back);
            Assert.AreEqual(0f, deg);
        }

        [Test]
        public void Pose_FirstMillimetres_RecoilsWithSlide_NoTilt()
        {
            var (back, deg) = BarrelTilt.Pose(0.002f);
            Assert.AreEqual(0.002f, back, 1e-6f);
            Assert.AreEqual(0f, deg);
        }

        [Test]
        public void Pose_SlideBack_StopsTilted()
        {
            var (back, deg) = BarrelTilt.Pose(ActionRules.For(WeaponId.Pistol).MaxTravel);
            Assert.AreEqual(BarrelTilt.Unlock, back, 1e-6f);
            Assert.AreEqual(BarrelTilt.MaxDeg, deg, 1e-6f);
            Assert.AreEqual(BarrelTilt.MaxDeg / 2f, BarrelTilt.Pose(BarrelTilt.Unlock + BarrelTilt.TiltTravel / 2f).deg, 1e-4f);
        }

        static WeaponView LoadPistol() =>
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Pistol.prefab")).GetComponent<WeaponView>();

        [Test]
        public void Prefab_WholeBarrel_FromChamberToMuzzle_RoundInside()
        {
            var v = LoadPistol();
            try
            {
                Assert.IsNotNull(v.TiltingBarrel, "canon mobile");
                Assert.IsFalse(v.TiltingBarrel.IsChildOf(v.ActionMoving), "le canon n'est pas sur la glissière");
                var b = new Bounds(v.transform.InverseTransformPoint(v.TiltingBarrel.position), Vector3.zero);
                foreach (var r in v.TiltingBarrel.GetComponentsInChildren<MeshFilter>())
                    foreach (var p in r.sharedMesh.vertices) b.Encapsulate(v.transform.InverseTransformPoint(r.transform.TransformPoint(p)));
                Assert.LessOrEqual(b.min.z, 0f, "le canon commence à la chambre (plus de bague seule en l'air)");
                Assert.GreaterOrEqual(b.max.z, 0.158f, "et va jusqu'à la bouche");
                Assert.IsTrue(v.ChamberRound.transform.IsChildOf(v.TiltingBarrel), "la balle chambrée suit le canon");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        [Test]
        public void Prefab_SlideLocked_BarrelRearDrops_MuzzleRises()
        {
            var v = LoadPistol();
            try
            {
                var rearLocal = v.TiltingBarrel.InverseTransformPoint(v.transform.TransformPoint(new Vector3(0f, 0.058f, -0.004f)));
                var muzzleLocal = v.TiltingBarrel.InverseTransformPoint(v.transform.TransformPoint(new Vector3(0f, 0.058f, 0.16f)));
                float rear0 = v.TiltingBarrel.TransformPoint(rearLocal).y;
                float z0 = v.TiltingBarrel.TransformPoint(rearLocal).z;
                var dir0 = v.TiltingBarrel.TransformPoint(muzzleLocal) - v.TiltingBarrel.TransformPoint(rearLocal);
                var locked = new ChamberState(new ItemId(1), WeaponId.Pistol) { BoltLocked = true };
                ActionAnimator.ShowAtRest(v, locked);
                var rear1 = v.TiltingBarrel.TransformPoint(rearLocal);
                var dir1 = v.TiltingBarrel.TransformPoint(muzzleLocal) - rear1;
                Assert.Less(rear1.y, rear0 - 0.002f, "l'arrière du canon s'abaisse");
                Assert.AreEqual(z0 - BarrelTilt.Unlock, rear1.z, 5e-4f, "après avoir reculé de 3 mm");
                Assert.Greater(dir1.normalized.y, dir0.normalized.y, "la bouche se relève un peu");
                ActionAnimator.ShowAtRest(v, new ChamberState(new ItemId(1), WeaponId.Pistol));
                Assert.AreEqual(rear0, v.TiltingBarrel.TransformPoint(rearLocal).y, 1e-5f, "retour au repos");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }
    }
}
