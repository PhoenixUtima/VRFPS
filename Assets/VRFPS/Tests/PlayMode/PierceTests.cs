using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Un corps derrière un mur : la matière, l'épaisseur et l'arme décident de ce qu'il reçoit.</summary>
    public class PierceTests
    {
        sealed class Dummy : ICombatant
        {
            public float Hurt;
            public Pose Eyes => new Pose(new Vector3(500f, 1.65f, 504f), Quaternion.identity);
            public float FeetY => 0f;
            public bool Alive => true;
            public bool IsBot => false;
            public ulong Id => 99999;
            public void ServerHit(float damage, Vector3 from, ICombatant shooter = null, bool vest = false) => Hurt += damage;
            public void ServerReturn(Pose at, float health = Vitality.Max) { }
        }

        readonly Dummy _body = new Dummy();
        readonly List<GameObject> _walls = new List<GameObject>();
        List<Vector3> _points;
        List<byte> _kinds;

        [SetUp] public void Up() => Ballistics.Register(_body);
        [TearDown] public void Down() { Ballistics.Unregister(_body); Clear(); }
        void Clear() { foreach (var w in _walls) Object.DestroyImmediate(w); _walls.Clear(); }

        void Wall(CityMat mat, float thick, float z = 2f, float yaw = 0f) =>
            _walls.Add(CityMesher.Collide("Mur", null, new[] { new CityPiece(mat, Vector3.up, new Vector3(3f, 4f, thick)) }, new Vector3(500f, 0f, 500f + z), Quaternion.Euler(0f, yaw, 0f)));

        float Fire(WeaponId with)
        {
            Physics.SyncTransforms();
            _body.Hurt = 0f;
            _points = new List<Vector3>();
            _kinds = new List<byte>();
            Ballistics.Pellet(WeaponCatalog.Get(with), new Vector3(500f, 1.2f, 500f), Vector3.forward, null, 0, _points, new List<Vector3>(), _kinds);
            Clear();
            return _body.Hurt;
        }

        [Test]
        public void ThinWallsWeaken_ThickOnesStop()
        {
            float open = Fire(WeaponId.Rifle);
            Assert.Greater(open, 10f);
            Wall(CityMat.PlasterGrey, 0.16f);
            Assert.AreEqual(open * 0.65f, Fire(WeaponId.Rifle), 0.1f);
            Assert.AreEqual(3, _points.Count, "entrée, sortie, corps");
            Wall(CityMat.PlasterGrey, 0.16f, yaw: 50f);
            Assert.That(Fire(WeaponId.Rifle), Is.InRange(open * 0.4f, open * 0.6f), "de biais");
            Wall(CityMat.MetalRust, 0.08f);
            Assert.AreEqual(open * 0.55f, Fire(WeaponId.Rifle), 0.1f);
            Assert.AreEqual((byte)ImpactSurface.Steel, _kinds[0]);
            Wall(CityMat.Wood, 1f);
            Assert.AreEqual(open * 0.35f, Fire(WeaponId.Rifle), 0.1f);
            foreach (var hard in new[] { CityMat.Concrete, CityMat.Brick }) { Wall(hard, 0.16f); Assert.AreEqual(0f, Fire(WeaponId.Rifle)); }
            Wall(CityMat.PlasterGrey, 0.16f);
            Wall(CityMat.Brick, 0.25f, 3f);
            Assert.AreEqual(0f, Fire(WeaponId.Sniper), "la brique derrière l'arrête");
        }

        [Test]
        public void WeakRoundsStayInside_StrongOnesGoOn()
        {
            float pistol = Fire(WeaponId.Pistol), sniper = Fire(WeaponId.Sniper);
            for (int i = 0; i < 4; i++) Wall(CityMat.MetalGreen, 0.1f, 1f + i * 0.6f);
            Assert.AreEqual(0f, Fire(WeaponId.Pistol));
            for (int i = 0; i < 4; i++) Wall(CityMat.MetalGreen, 0.1f, 1f + i * 0.6f);
            Assert.Greater(Fire(WeaponId.Sniper), sniper * 0.2f);
            Wall(CityMat.PlasterGrey, 0.16f);
            Assert.That(Fire(WeaponId.Pistol), Is.InRange(pistol * 0.5f, pistol * 0.6f));
        }
    }
}
