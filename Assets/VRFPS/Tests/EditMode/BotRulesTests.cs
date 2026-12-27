using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Corps touché par un rayon, santé, décisions de tir des bots.</summary>
    public class BotRulesTests
    {
        static readonly Pose Eyes = new Pose(new Vector3(0f, 1.65f, 10f), Quaternion.Euler(0f, 180f, 0f));

        static HitZone? Shoot(Vector3 from, Vector3 at, Pose? eyes = null) =>
            BodyHit.Ray(from, (at - from).normalized, eyes ?? Eyes, 0f, 100f, out _, out var z) ? z : (HitZone?)null;

        [Test]
        public void Ray_FindsTheZone()
        {
            var gun = new Vector3(0f, 1.5f, 0f);
            Assert.AreEqual(HitZone.Head, Shoot(gun, new Vector3(0f, 1.65f, 10f)));
            Assert.AreEqual(HitZone.Torso, Shoot(gun, new Vector3(0f, 1.2f, 10f)));
            Assert.AreEqual(HitZone.Legs, Shoot(gun, new Vector3(0f, 0.4f, 10f)));
        }

        [Test]
        public void Ray_Leaning_LegsStayBehind()
        {
            var gun = new Vector3(0f, 1.5f, 0f);
            var aside = new Vector3(0.28f, 0f, 0f);
            HitZone? At(Vector3 p) => BodyHit.Ray(gun, (p - gun).normalized, Eyes, 0f, 100f, out _, out var z, aside) ? z : (HitZone?)null;
            Assert.AreEqual(HitZone.Head, At(new Vector3(0f, 1.65f, 10f)));
            Assert.AreEqual(HitZone.Legs, At(new Vector3(-0.25f, 0.4f, 10f)), "les pieds n'ont pas bougé");
            Assert.IsNull(At(new Vector3(0f, 0.4f, 10f)), "rien sous la tête");
        }

        /// <summary>Allongé face au tireur : la tête et les épaules seulement ; de côté, tout le corps, au ras du sol.</summary>
        [Test]
        public void Ray_Lying_FollowsTheBody()
        {
            var eyes = new Pose(new Vector3(0f, 0.42f, 10f), Quaternion.Euler(0f, 180f, 0f));
            HitZone? At(Vector3 gun, Vector3 p) => BodyHit.Ray(gun, (p - gun).normalized, eyes, 0f, 100f, out _, out var z, default, Vector3.forward) ? z : (HitZone?)null;
            var front = new Vector3(0f, 1.5f, 0f);
            var side = new Vector3(-10f, 0.3f, 11f);
            Assert.AreEqual(HitZone.Head, At(front, new Vector3(0f, 0.42f, 10f)));
            Assert.IsNull(At(front, new Vector3(0f, 0.9f, 10f)), "plus rien à hauteur de buste");
            Assert.AreEqual(HitZone.Torso, At(side, new Vector3(0f, 0.2f, 10.45f)));
            Assert.AreEqual(HitZone.Legs, At(side, new Vector3(0f, 0.12f, 11.2f)));
            Assert.IsNull(At(side, new Vector3(0f, 0.5f, 11.2f)), "au-dessus des jambes");
        }

        [Test]
        public void Level_ChangesSkill_NeverHealth()
        {
            foreach (BotKind k in System.Enum.GetValues(typeof(BotKind)))
            {
                BotSkill easy = BotKinds.Skill(k, BotLevel.Easy), normal = BotKinds.Skill(k), hard = BotKinds.Skill(k, BotLevel.Hard);
                Assert.Greater(easy.Reaction, normal.Reaction);
                Assert.Greater(normal.Reaction, hard.Reaction);
                Assert.Greater(easy.SettledError, normal.SettledError);
                Assert.Greater(normal.SettledError, hard.SettledError);
                Assert.Less(easy.Sight, normal.Sight);
                Assert.Less(normal.Sight, hard.Sight);
            }
            Assert.AreEqual((int)BotLevel.Normal, SessionValues.Defaults.Get(SettingId.BotLevel), "comme avant");
            Assert.IsFalse(SessionRules.IsPersonal(SettingId.BotLevel), "l'hôte décide");
        }

        [Test]
        public void Ray_Misses_Beside_Above_Behind_AndTooFar()
        {
            var gun = new Vector3(0f, 1.5f, 0f);
            Assert.IsNull(Shoot(gun, new Vector3(0.5f, 1.2f, 10f)));
            Assert.IsNull(Shoot(gun, new Vector3(0f, 2.0f, 10f)));
            Assert.IsNull(Shoot(gun, new Vector3(0f, 1.2f, -10f)));
            Assert.IsFalse(BodyHit.Ray(gun, Vector3.forward, Eyes, 0f, 5f, out _, out _), "mur avant lui");
        }

        [Test]
        public void Ray_DistanceIsWhereItEnters()
        {
            Assert.IsTrue(BodyHit.Ray(new Vector3(0f, 1.2f, 0f), Vector3.forward, Eyes, 0f, 100f, out float d, out _));
            Assert.AreEqual(10f + BodyHit.HeadBack - BodyHit.TorsoRadius, d, 0.01f);
        }

        [Test]
        public void Ray_Crouched_PassesOverhead()
        {
            var low = new Pose(new Vector3(0f, 1.0f, 10f), Eyes.rotation);
            Assert.IsNull(Shoot(new Vector3(0f, 1.5f, 0f), new Vector3(0f, 1.5f, 10f), low));
            Assert.AreEqual(HitZone.Head, Shoot(new Vector3(0f, 1.5f, 0f), low.position, low));
        }

        [Test]
        public void Ray_FromAbove_Hits() =>
            Assert.AreEqual(HitZone.Head, Shoot(new Vector3(0f, 10f, 10.07f), new Vector3(0f, 0f, 10.07f)));

        [Test]
        public void Vitality_OutOnce_AndRecovers()
        {
            var v = new Vitality();
            Assert.IsFalse(v.Hit(60f, 10f));
            v.Recover(12f, 1f);
            Assert.AreEqual(40f, v.Health, "trop tôt");
            v.Recover(10f + Vitality.RecoverAfter, 1f);
            Assert.AreEqual(Vitality.RecoverTo, v.Health, "le reste vient d'un bandage");
            Assert.IsTrue(v.Hit(200f, 20f));
            Assert.IsFalse(v.Hit(200f, 21f), "déjà hors de combat");
            v.Recover(100f, 1f);
            Assert.IsTrue(v.Out, "ne se relève pas seul");
            v.Restore();
            Assert.AreEqual(Vitality.Max, v.Health);
        }

        [Test]
        public void Damage_HeadCountsMore() =>
            Assert.That(Vitality.Damage(30f, HitZone.Head), Is.GreaterThan(Vitality.Damage(30f, HitZone.Torso))
                .And.GreaterThan(Vitality.Damage(30f, HitZone.Legs)));

        /// <summary>Distances demandées pour un joueur couché, droit devant un bot normal ; la difficulté les suit.</summary>
        [Test]
        public void LowPlayer_IsSeenFrom()
        {
            var s = new BotSkill();
            float From(Posture p, bool grass = false, bool moves = false, float loud = 0f, bool followed = false) => s.SightAt(0f) * s.Share(p, grass, moves, loud, followed);
            Assert.AreEqual(60f, From(Posture.Standing), 0.5f);
            Assert.AreEqual(33f, From(Posture.Crouched), 0.5f);
            Assert.AreEqual(20f, From(Posture.Lying, grass: true), 0.5f, "caché dans l'herbe");
            Assert.AreEqual(30f, From(Posture.Lying), 0.5f, "sur la route");
            Assert.AreEqual(35f, From(Posture.Lying, moves: true), 0.5f, "en rampant");
            Assert.AreEqual(60f, From(Posture.Lying, grass: true, loud: 1f), 0.5f, "il vient de tirer");
            Assert.AreEqual(42f, From(Posture.Lying, grass: true, loud: 0.3f), 0.5f, "avec un silencieux");
            Assert.Greater(From(Posture.Lying, grass: true, followed: true), 60f, "déjà repéré, il ne disparaît pas");
            Assert.Less(BotKinds.Skill(BotKind.Runner, BotLevel.Easy).SightAt(0f), BotKinds.Skill(BotKind.Runner, BotLevel.Hard).SightAt(0f));
            var eyes = new Pose(Vector3.zero, Quaternion.identity);
            var behind = new Vector3(0f, 0f, -2.8f);
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, behind, s.Share(Posture.Lying, true, false, 0f, false)), "immobile dans le dos");
            Assert.IsTrue(BotBrain.CanNotice(s, eyes, behind, s.Share(Posture.Lying, true, true, 0f, false), BotSkill.HearCrawl), "il rampe : entendu");
        }

        static BotBrain Brain() => new BotBrain(WeaponCatalog.Get(WeaponId.Rifle), new BotSkill(), 7);

        [Test]
        public void Brain_WaitsItsReaction_ThenFiresBursts()
        {
            var b = Brain();
            int shots = 0;
            float first = -1f;
            for (float t = 0f; t < 5f; t += 0.02f)
                if (b.Tick(t, true)) { if (first < 0f) first = t; shots++; }
            Assert.AreEqual(0.6f, first, 0.05f);
            Assert.That(shots, Is.InRange(6, 20), "des rafales, pas un tir continu");
        }

        [Test]
        public void Brain_LosesSight_ReactsAgain()
        {
            var b = Brain();
            for (float t = 0f; t < 1f; t += 0.02f) b.Tick(t, true);
            Assert.IsFalse(b.Tick(1f, false));
            for (float t = 1.02f; t < 1.5f; t += 0.02f) Assert.IsFalse(b.Tick(t, true), "pas encore réagi");
        }

        [Test]
        public void Brain_EmptyMagazine_Reloads()
        {
            var b = Brain();
            float t = 0f;
            while (b.Rounds > 0 && t < 120f) { b.Tick(t, true); t += 0.02f; }
            Assert.IsTrue(b.Reloading(t));
            Assert.IsFalse(b.Tick(t, true));
            b.Tick(t + WeaponCatalog.Get(WeaponId.Rifle).ReloadSeconds + 0.1f, false);
            Assert.AreEqual(WeaponCatalog.Get(WeaponId.Rifle).MagazineSize, b.Rounds);
        }

        [Test]
        public void Brain_AimSettles()
        {
            var b = Brain();
            b.Tick(0f, true);
            Assert.AreEqual(4f, b.Error(0f), 0.01f);
            Assert.AreEqual(1.2f, b.Error(10f), 0.01f);
            float still = 0f, moving = 0f;
            for (int i = 0; i < 400; i++)
            {
                still = Mathf.Max(still, Vector3.Angle(b.Aim(10f, Vector3.right, 0f), Vector3.right));
                moving = Mathf.Max(moving, Vector3.Angle(b.Aim(10f, Vector3.right, 1f), Vector3.right));
            }
            Assert.Less(still, 0.91f, "arrêté");
            Assert.That(moving, Is.InRange(still + 0.2f, 1.51f), "moins juste en marchant");
        }

        [Test]
        public void Notice_InFront_OrVeryClose()
        {
            var s = new BotSkill();
            var eyes = new Pose(Vector3.zero, Quaternion.identity);
            Assert.IsTrue(BotBrain.CanNotice(s, eyes, new Vector3(5f, 0f, 30f)));
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, new Vector3(0f, 0f, -30f)), "dans le dos");
            Assert.IsTrue(BotBrain.CanNotice(s, eyes, new Vector3(0f, 0f, -3f)), "entendu de près");
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, new Vector3(0f, 0f, 200f)));
        }

        [Test]
        public void Notice_FarOnlyStraightAhead_LessWhenCrouched_AndNotAtOnce()
        {
            var s = new BotSkill();
            var eyes = new Pose(Vector3.zero, Quaternion.identity);
            Vector3 At(float degrees, float meters) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * meters;
            Assert.IsTrue(BotBrain.CanNotice(s, eyes, At(0f, 55f)), "en face");
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, At(0f, 75f)), "trop loin");
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, At(50f, 45f)), "loin, du coin de l'œil");
            Assert.IsTrue(BotBrain.CanNotice(s, eyes, At(50f, 18f)));
            Assert.IsFalse(BotBrain.CanNotice(s, eyes, At(0f, 45f), s.CrouchFactor), "accroupi");
            Assert.Less(BotBrain.NoticeSeconds(s, 5f), 0.2f);
            Assert.Greater(BotBrain.NoticeSeconds(s, 55f), 1f);
        }

        [Test]
        public void Menu_BotsFromNoneToFour()
        {
            Assert.IsTrue(SessionRules.IsActive(SettingId.Bots));
            Assert.AreEqual(0, SessionRules.Default(SettingId.Bots));
            Assert.AreEqual(9, SessionRules.Clamp(SettingId.Bots, 99), "10 places, dont un joueur");
        }
    }
}
