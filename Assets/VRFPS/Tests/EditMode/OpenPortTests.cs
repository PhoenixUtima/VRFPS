using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Réalisme plus, armes longues (étape 15.5, 2026-12-10) : la fenêtre d'éjection du fusil d'assaut, du précision et du
    /// fusil à pompe (même défaut vu en photo) est un vrai trou dans la carcasse ; la balle de chambre se voit dedans au
    /// contrôle de chambre ; culasse fermée, on voit la culasse par la fenêtre. Rayons tirés de la droite (x +0,10) vers l'axe, dans le repère de l'arme, contre les
    /// maillages visibles (test rayon/triangle, deux faces).
    /// </summary>
    public class OpenPortTests
    {
        static readonly WeaponId[] Longs = { WeaponId.Rifle, WeaponId.Sniper, WeaponId.Shotgun };

        /// <summary>Flanc extérieur de la carcasse à hauteur de la fenêtre (x, repère de l'arme).</summary>
        static float OuterWall(WeaponId id) => id == WeaponId.Rifle ? 0.0115f : id == WeaponId.Shotgun ? 0.0145f : 0.016f;

        /// <summary>Volet ouvert, comme après le premier tir.</summary>
        static WeaponView Load(WeaponId id)
        {
            var v = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab")).GetComponent<WeaponView>();
            if (v.Cover) v.Cover.Place(1f);
            return v;
        }

        /// <summary>Neuve, l'arme a son volet fermé : il couvre toute la fenêtre, sans dépasser du flanc de plus de 2 mm.</summary>
        [Test]
        public void Prefab_Cover_StartsClosed_OverTheWholePort([Values(WeaponId.Rifle, WeaponId.Dmr, WeaponId.Carbine)] WeaponId id)
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab").GetComponent<WeaponView>();
            Assert.IsNotNull(v.Cover);
            var t = v.Cover.Moving;
            Assert.Less(Quaternion.Angle(t.localRotation, Quaternion.identity), 0.1f, "fermé");
            var b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
            var (lo, hi) = (t.localPosition + b.min, t.localPosition + b.max);
            Assert.LessOrEqual(lo.y, 0.0680f); Assert.GreaterOrEqual(hi.y, 0.0844f);
            Assert.LessOrEqual(lo.z, 0.0020f); Assert.GreaterOrEqual(hi.z, 0.0580f);
            Assert.Less(hi.x, 0.0145f);
        }

        /// <summary>Pose comme en jeu (ActionAnimator.Place) : pièce mobile à la course, levier levé, culasse vue dans la fenêtre.</summary>
        static void Pose(WeaponView v, float travel) =>
            ActionAnimator.Place(v, v.HandleStaysForward ? 0f : travel, travel, travel > 0f ? ActionRules.For(v.Id).LiftDeg : 0f);

        /// <summary>z extrême (repère de l'arme) des maillages visibles sous <paramref name="under"/>.</summary>
        static float ExtremeZ(WeaponView v, Transform under, bool max)
        {
            float best = max ? float.NegativeInfinity : float.PositiveInfinity;
            foreach (var mf in under.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var m = v.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var p in mf.sharedMesh.vertices)
                {
                    float z = m.MultiplyPoint3x4(p).z;
                    best = max ? Mathf.Max(best, z) : Mathf.Min(best, z);
                }
            }
            return best;
        }

        /// <summary>
        /// Bug 15.5 (2026-12-10) : la culasse vue par la fenêtre recule par translation (ses détails ne se tassent pas) de
        /// la course voulue, et au contrôle de chambre un jour reste entre sa face et l'arrière de la balle.
        /// </summary>
        [Test]
        public void Prefab_PressCheck_BoltSlidesBack_NotSquashed_GapBeforeRound([ValueSource(nameof(Longs))] WeaponId id)
        {
            var v = Load(id);
            try
            {
                Pose(v, 0f);
                float closedFront = ExtremeZ(v, v.EjectionBolt, true);
                const float travel = 0.025f;
                Pose(v, travel);
                foreach (var mf in v.EjectionBolt.GetComponentsInChildren<MeshFilter>())
                    Assert.AreEqual(1f, mf.transform.lossyScale.z / v.transform.lossyScale.z, 1e-4f, $"{id} : culasse pas tassée ({mf.name})");
                float front = ExtremeZ(v, v.EjectionBolt, true);
                Assert.AreEqual(closedFront - travel, front, 2e-4f, $"{id} : la culasse recule de la course");
                v.ChamberRound.SetActive(true);
                float roundRear = ExtremeZ(v, v.ChamberRound.transform, false);
                Assert.Greater(roundRear - front, 0.001f, $"{id} : un jour devant la balle (face {front:0.0000}, balle {roundRear:0.0000})");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        /// <summary>Premier maillage visible touché par le rayon (repère de l'arme) ; null si rien.</summary>
        static Transform FirstHit(WeaponView v, Vector3 from, Vector3 to, out Vector3 point)
        {
            var root = v.transform;
            var dir = (to - from).normalized;
            float best = float.PositiveInfinity;
            Transform hit = null;
            foreach (var mf in v.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                if (!mf.sharedMesh || !r || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var vs = mf.sharedMesh.vertices;
                var tri = mf.sharedMesh.triangles;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(vs[tri[i]]);
                    var b = m.MultiplyPoint3x4(vs[tri[i + 1]]);
                    var c = m.MultiplyPoint3x4(vs[tri[i + 2]]);
                    if (Ray(from, dir, a, b, c, out float t) && t < best) { best = t; hit = mf.transform; }
                }
            }
            point = from + dir * best;
            return hit;
        }

        /// <summary>Möller–Trumbore, deux faces.</summary>
        static bool Ray(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            var e1 = b - a;
            var e2 = c - a;
            var p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inv = 1f / det;
            var s = o - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f) return false;
            var q = Vector3.Cross(s, e1);
            float w = Vector3.Dot(d, q) * inv;
            if (w < 0f || u + w > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 0f;
        }

        static string Name(Transform t) => t ? t.name : "rien";

        /// <summary>Centre de la fenêtre (y, z), d'après la culasse vue dans la fenêtre (origine à l'arrière de la fenêtre).</summary>
        static Vector3 PortCenter(WeaponView v)
        {
            var p = v.EjectionBolt.localPosition;
            return new Vector3(0f, p.y, p.z + v.EjectionPortLength / 2f);
        }

        [Test]
        public void Prefab_Port_IsARealHole([ValueSource(nameof(Longs))] WeaponId id)
        {
            var v = Load(id);
            try
            {
                ActionAnimator.ShowAtRest(v, new ChamberState(new ItemId(1), id) { BoltLocked = true });
                var at = PortCenter(v);
                var hit = FirstHit(v, at + Vector3.right * 0.10f, at, out var p);
                Assert.IsTrue(hit == null || p.x <= 0f,
                    $"{id} culasse reculée : le rayon entre par la fenêtre (touché {Name(hit)} à x {p.x:0.0000})");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        [Test]
        public void Prefab_PressCheck_RoundSeenThroughPort([ValueSource(nameof(Longs))] WeaponId id)
        {
            var v = Load(id);
            try
            {
                const float travel = 0.025f; // contrôle de chambre : sous le seuil d'éjection
                Assert.Less(travel, ActionRules.For(id).Threshold);
                Pose(v, travel);
                v.ChamberRound.SetActive(true);
                var rb = v.ChamberRound.GetComponentInChildren<Renderer>().bounds;
                float roundY = v.transform.InverseTransformPoint(rb.center).y;
                float z = v.EjectionBolt.localPosition.z + v.EjectionPortLength - travel / 2f; // dans la partie découverte
                var at = new Vector3(0f, roundY, z);
                var hit = FirstHit(v, at + Vector3.right * 0.10f, at, out var p);
                Assert.IsTrue(hit && hit.IsChildOf(v.ChamberRound.transform), $"{id} : on voit d'abord la balle (touché {Name(hit)})");
                Assert.Less(p.x, OuterWall(id) - 0.0015f, $"{id} : la balle est dans la carcasse, pas devant (x {p.x:0.0000})");
                Assert.AreEqual(0f, v.transform.InverseTransformPoint(rb.center).x, 0.0005f, $"{id} : balle dans l'axe du canon");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        [Test]
        public void Prefab_BoltClosed_PortShowsBolt([ValueSource(nameof(Longs))] WeaponId id)
        {
            var v = Load(id);
            try
            {
                ActionAnimator.ShowAtRest(v, new ChamberState(new ItemId(1), id));
                var at = PortCenter(v);
                var hit = FirstHit(v, at + Vector3.right * 0.10f, at, out var p);
                Assert.IsTrue(hit && (hit.IsChildOf(v.EjectionBolt) || hit.IsChildOf(v.ActionMoving)),
                    $"{id} culasse fermée : on voit la culasse par la fenêtre (touché {Name(hit)})");
                Assert.Less(p.x, OuterWall(id) - 0.0015f, $"{id} : la culasse est dans la carcasse (x {p.x:0.0000})");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }
    }
}
