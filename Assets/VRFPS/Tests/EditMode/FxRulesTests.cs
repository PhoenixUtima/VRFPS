using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Règles des effets : table d'éjection, choix d'effet, effacement des marques, ancrage.</summary>
    public class FxRulesTests
    {
        static readonly WeaponId[] Weapons = { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Sniper };

        // ---------- Table d'éjection ----------

        [Test]
        public void Ejection_PortIsOnTheRight_AboveGrip_BehindMuzzle()
        {
            foreach (var id in Weapons)
            {
                var e = FxRules.Ejection(id);
                Assert.Greater(e.Port.x, 0f, $"{id} : fenêtre à droite");
                Assert.Greater(e.Port.y, 0.04f, $"{id} : au-dessus de la poignée");
                Assert.Less(e.Port.y, 0.12f, $"{id} : sur la carcasse");
                Assert.Greater(e.Port.z, -0.05f, $"{id} : pas dans la crosse");
                Assert.Less(e.Port.z, 0.15f, $"{id} : loin derrière la bouche");
            }
        }

        [Test]
        public void Ejection_ThrowsRightAndUp_WithSpin()
        {
            foreach (var id in Weapons)
            {
                var e = FxRules.Ejection(id);
                Assert.Greater(e.Velocity.x, 0.5f, $"{id} : vers la droite");
                Assert.Greater(e.Velocity.y, 0.2f, $"{id} : vers le haut");
                Assert.LessOrEqual(e.Velocity.z, 0f, $"{id} : jamais vers l'avant");
                Assert.Greater(e.Spin, 5f, $"{id} : la douille culbute");
            }
        }

        [Test]
        public void Ejection_CasingKind_ByWeapon()
        {
            Assert.AreEqual(CasingKind.Pistol, FxRules.Ejection(WeaponId.Pistol).Kind);
            Assert.AreEqual(CasingKind.Rifle, FxRules.Ejection(WeaponId.Rifle).Kind);
            Assert.AreEqual(CasingKind.Shell, FxRules.Ejection(WeaponId.Shotgun).Kind);
            Assert.AreEqual(CasingKind.Sniper, FxRules.Ejection(WeaponId.Sniper).Kind);
        }

        [Test]
        public void EjectsOnShot_NotForShotgun_DouilleAuPompage()
        {
            Assert.IsFalse(FxRules.EjectsOnShot(WeaponId.Shotgun));
            Assert.IsTrue(FxRules.EjectsOnShot(WeaponId.Pistol));
            Assert.IsTrue(FxRules.EjectsOnShot(WeaponId.Rifle));
            Assert.IsFalse(FxRules.EjectsOnShot(WeaponId.Sniper), "douille éjectée au verrou (E9)");
        }

        [Test]
        public void Ejection_RandomVelocity_StaysInJitterBox_AndVaries()
        {
            var e = FxRules.Ejection(WeaponId.Rifle);
            var lo = FxRules.EjectVelocity(e, 0f, 0f, 0f);
            var hi = FxRules.EjectVelocity(e, 1f, 1f, 1f);
            var mid = FxRules.EjectVelocity(e, 0.5f, 0.5f, 0.5f);
            Assert.AreEqual(e.Velocity.x, mid.x, 1e-5f);
            Assert.AreEqual(e.Velocity - e.Jitter, lo);
            Assert.AreEqual(e.Velocity + e.Jitter, hi);
            Assert.Greater(lo.x, 0f, "même au minimum, la douille part à droite");
            Assert.Greater(lo.y, 0f, "même au minimum, la douille monte");
        }

        [Test]
        public void CasingSizes_AreRealistic()
        {
            var (l9, r9) = FxRules.CasingSize(CasingKind.Pistol);
            var (l556, _) = FxRules.CasingSize(CasingKind.Rifle);
            var (l308, r308) = FxRules.CasingSize(CasingKind.Sniper);
            var (l12, r12) = FxRules.CasingSize(CasingKind.Shell);
            Assert.AreEqual(0.019f, l9, 0.002f);
            Assert.AreEqual(0.045f, l556, 0.003f);
            Assert.AreEqual(0.051f, l308, 0.003f);
            Assert.AreEqual(0.07f, l12, 0.005f);
            Assert.Greater(r12, r308);
            Assert.Greater(r308, r9 * 0.9f);
        }

        [Test]
        public void Bounce_CountsOnlyFirstFew_AndFastEnough()
        {
            Assert.IsTrue(FxRules.CountsAsBounce(0, 2f));
            Assert.IsTrue(FxRules.CountsAsBounce(FxRules.MaxBounceEvents - 1, 1f));
            Assert.IsFalse(FxRules.CountsAsBounce(FxRules.MaxBounceEvents, 2f), "au-delà de 3 rebonds, plus de tintement");
            Assert.IsFalse(FxRules.CountsAsBounce(0, FxRules.MinBounceSpeed * 0.5f), "douille qui roule : pas de tintement");
            Assert.LessOrEqual(FxRules.MaxBounceEvents, 3);
            Assert.GreaterOrEqual(FxRules.MaxBounceEvents, 2);
        }

        // ---------- Bouche du canon ----------

        [Test]
        public void Muzzle_ShapeByWeapon()
        {
            var pistol = FxRules.Muzzle(WeaponId.Pistol);
            var rifle = FxRules.Muzzle(WeaponId.Rifle);
            var shotgun = FxRules.Muzzle(WeaponId.Shotgun);
            var sniper = FxRules.Muzzle(WeaponId.Sniper);
            Assert.Less(pistol.FlashSize, rifle.FlashSize, "pistolet : petit");
            Assert.Greater(shotgun.ConeAngle, rifle.ConeAngle * 2f, "fusil à pompe : large");
            Assert.Greater(shotgun.PetalCount, rifle.PetalCount);
            Assert.IsTrue(sniper.SideJets, "fusil de précision : jets latéraux du frein de bouche");
            Assert.IsFalse(rifle.SideJets || pistol.SideJets || shotgun.SideJets);
            Assert.Greater(sniper.FlashSize, rifle.FlashSize, "fusil de précision : gros");
            foreach (var id in Weapons)
            {
                var m = FxRules.Muzzle(id);
                Assert.Greater(m.LightIntensity, 0f);
                Assert.Greater(m.LightRange, 1f);
                Assert.That(m.SmokePuffs, Is.InRange(1, 6), "quelques volutes, pas un nuage");
                Assert.Less(m.SmokeSize, 0.12f, "fumée petite près de l'œil");
            }
        }

        [Test]
        public void Light_LastsBetween40And60ms_AndFades()
        {
            Assert.That(FxRules.LightSeconds, Is.InRange(0.04f, 0.06f));
            Assert.AreEqual(1f, FxRules.LightFactor(0f), 1e-4f);
            Assert.Less(FxRules.LightFactor(FxRules.LightSeconds * 0.5f), 1f);
            Assert.AreEqual(0f, FxRules.LightFactor(FxRules.LightSeconds), 1e-4f);
            Assert.AreEqual(0f, FxRules.LightFactor(1f), 1e-4f);
            Assert.Less(FxRules.FlashFollowSeconds, 0.1f, "l'éclair ne suit l'arme que quelques ms");
        }

        // ---------- Impacts ----------

        [Test]
        public void Impact_Steel_GivesSparksChipsAndDarkMark()
        {
            foreach (var id in Weapons)
            {
                var r = FxRules.Impact(id, ImpactSurface.Steel);
                Assert.AreEqual(ImpactKind.Sparks, r.Kind, id.ToString());
                Assert.Greater(r.Sparks, 0);
                Assert.Greater(r.Chips, 0);
                Assert.Greater(r.GlowSize, 0f);
                Assert.AreEqual(0, r.Dust);
                Assert.AreEqual(0, r.Clods);
                Assert.That(r.MarkLife, Is.InRange(8f, 10f), "la marque s'efface en 8 à 10 s");
            }
        }

        [Test]
        public void Impact_Ground_GivesDustClodsAndMark()
        {
            foreach (var id in Weapons)
            {
                var r = FxRules.Impact(id, ImpactSurface.Ground);
                Assert.AreEqual(ImpactKind.Dirt, r.Kind, id.ToString());
                Assert.Greater(r.Dust, 0);
                Assert.Greater(r.Clods, 0);
                Assert.AreEqual(0, r.Sparks);
                Assert.Greater(r.MarkSize, 0f);
                Assert.That(r.MarkLife, Is.InRange(6f, 10f));
            }
        }

        [Test]
        public void Impact_ShotgunPellets_AreSeveralSmallOnes()
        {
            foreach (var s in new[] { ImpactSurface.Steel, ImpactSurface.Ground })
            {
                var pellet = FxRules.Impact(WeaponId.Shotgun, s);
                var rifle = FxRules.Impact(WeaponId.Rifle, s);
                Assert.Less(pellet.MarkSize, rifle.MarkSize, s.ToString());
                Assert.Less(pellet.Sparks + pellet.Dust, rifle.Sparks + rifle.Dust, s.ToString());
                // 8 plombs restent dans le même ordre de grandeur qu'une balle de fusil de précision.
                var sniper = FxRules.Impact(WeaponId.Sniper, s);
                Assert.LessOrEqual(8 * (pellet.Sparks + pellet.Chips + pellet.Dust + pellet.Clods),
                    3 * (sniper.Sparks + sniper.Chips + sniper.Dust + sniper.Clods), s.ToString());
            }
        }

        [Test]
        public void Impact_SniperIsBiggestBullet()
        {
            var sniper = FxRules.Impact(WeaponId.Sniper, ImpactSurface.Steel);
            var pistol = FxRules.Impact(WeaponId.Pistol, ImpactSurface.Steel);
            Assert.Greater(sniper.Sparks, pistol.Sparks);
            Assert.Greater(sniper.MarkSize, pistol.MarkSize);
        }

        [Test]
        public void DistanceScale_KeepsFarEffectsVisible_Bounded()
        {
            Assert.AreEqual(1f, FxRules.DistanceScale(2f), 1e-4f);
            Assert.AreEqual(1f, FxRules.DistanceScale(10f), 0.25f);
            Assert.Greater(FxRules.DistanceScale(100f), FxRules.DistanceScale(25f));
            Assert.LessOrEqual(FxRules.DistanceScale(1000f), FxRules.MaxDistanceScale);
        }

        // ---------- Marques ----------

        [Test]
        public void MarkAlpha_FullThenFadesToZero()
        {
            const float life = 9f;
            Assert.AreEqual(1f, FxRules.MarkAlpha(0f, life), 1e-4f);
            Assert.AreEqual(1f, FxRules.MarkAlpha(life * 0.4f, life), 1e-4f, "bien visible d'abord");
            float a1 = FxRules.MarkAlpha(life * 0.7f, life), a2 = FxRules.MarkAlpha(life * 0.9f, life);
            Assert.Less(a1, 1f);
            Assert.Less(a2, a1, "s'efface progressivement");
            Assert.AreEqual(0f, FxRules.MarkAlpha(life, life), 1e-4f);
            Assert.AreEqual(0f, FxRules.MarkAlpha(life + 5f, life), 1e-4f);
            Assert.IsFalse(FxRules.MarkExpired(life - 0.01f, life));
            Assert.IsTrue(FxRules.MarkExpired(life, life));
        }

        [Test]
        public void MarkAnchor_SkipsNonUniformScale_ToFollowWithoutShear()
        {
            var target = new GameObject("Target").transform;
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(target, false);
            var plate = new GameObject("Plate").transform;
            plate.SetParent(pivot, false);
            plate.localScale = new Vector3(0.6f, 0.8f, 0.03f);
            var ground = new GameObject("Ground").transform;
            ground.localScale = new Vector3(40f, 0.1f, 260f);
            var crate = new GameObject("Crate").transform;
            try
            {
                Assert.AreSame(pivot, FxRules.MarkAnchor(plate), "plaque étirée → son parent (le pivot qui bascule)");
                Assert.IsNull(FxRules.MarkAnchor(ground), "sol étiré sans parent → monde");
                Assert.AreSame(crate, FxRules.MarkAnchor(crate), "échelle uniforme → l'objet touché");
                Assert.IsNull(FxRules.MarkAnchor(null));
            }
            finally
            {
                Object.DestroyImmediate(target.gameObject);
                Object.DestroyImmediate(ground.gameObject);
                Object.DestroyImmediate(crate.gameObject);
            }
        }
    }
}
