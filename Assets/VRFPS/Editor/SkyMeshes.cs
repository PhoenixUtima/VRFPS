using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Avions du ciel de la ville et épave, dessinés par code : formes à nous, sans marque ni cocarde d'un vrai pays. Nez vers +z.</summary>
    public static class SkyMeshes
    {
        const string MeshDir = "Assets/VRFPS/Meshes/Sky", PrefabDir = "Assets/VRFPS/Prefabs/Sky";

        public static void Fill(CitySky sky)
        {
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(PrefabDir);
            sky.Jet = Save(Jet());
            sky.Cargo = Save(Cargo());
            sky.Wreck = Save(Wreck());
        }

        static GameObject Save(GameObject go)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{go.name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Material Skin => CarMeshes.Weathered("JetGrey", new Color(0.23f, 0.26f, 0.29f), 0.42f);
        static Material Belly => CarMeshes.Weathered("JetDark", new Color(0.10f, 0.11f, 0.125f), 0.42f);
        static Material Burnt => CarMeshes.Weathered("JetBurnt", new Color(0.15f, 0.125f, 0.11f), 0.22f);
        static Material Bare => CarMeshes.Weathered("JetBare", new Color(0.33f, 0.31f, 0.29f), 0.5f);
        static Material Canopy => Materials.Get("CityCarGlass", new Color(0.10f, 0.13f, 0.15f), smoothness: 0.93f);

        /// <summary>Aile : quatre coins vus de dessus (x, z), épaisse au bord intérieur, fine au bout. <paramref name="stand"/> : dérive, x devient la hauteur.</summary>
        static void Wing(MeshKit k, int sub, Vector2 rootLead, Vector2 rootTrail, Vector2 tipTrail, Vector2 tipLead, float root, float tip, float rise = 0f, bool stand = false)
        {
            Vector3 P(Vector2 p, float t, float y) => stand ? new Vector3(t, p.x, p.y) : new Vector3(p.x, y + t, p.y);
            foreach (int s in new[] { -1, 1 })
            {
                // Dessus bombé : une arête au premier tiers.
                Vector2 rm = Vector2.Lerp(rootLead, rootTrail, 0.35f), tm = Vector2.Lerp(tipLead, tipTrail, 0.35f);
                Vector3 a = P(rootLead, 0f, 0f), b = P(rm, s * root, 0f), c = P(rootTrail, 0f, 0f), d = P(tipLead, 0f, rise), e = P(tm, s * tip, rise), f = P(tipTrail, 0f, rise);
                var up = (stand ? Vector3.right : Vector3.up) * s;
                Flat(k, sub, up, a, b, e, d);
                Flat(k, sub, up, b, c, f, e);
                Flat(k, sub, stand ? Vector3.up : new Vector3(Mathf.Sign(tipLead.x - rootLead.x), 0f, 0f), d, e, f);
            }
        }

        static void Flat(MeshKit k, int sub, Vector3 near, params Vector3[] p)
        {
            var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            if (Vector3.Dot(n, near) < 0f) n = -n;
            k.Face(sub, n, p);
        }

        static Vector2 Mirror(Vector2 p, int s) => new Vector2(p.x * s, p.y);

        static Vector2[] V(params float[] zr)
        {
            var all = new Vector2[zr.Length / 2];
            for (int i = 0; i < all.Length; i++) all[i] = new Vector2(zr[2 * i], zr[2 * i + 1]);
            return all;
        }

        /// <summary>Modèle fait dans Blender (tools/blender/aero.py), s'il existe.</summary>
        static bool Made(string file, string name, Transform under, out GameObject part)
        {
            part = BlenderModels.TryLoad($"{MeshDir}/{file}.asset", out var mesh, out var look) ? CityMesher.Show(name, under, mesh, look) : null;
            return part;
        }

        /// <summary>Chasseur biréacteur d'une quinzaine de mètres.</summary>
        static GameObject Jet()
        {
            var made = new GameObject("Jet");
            if (Made("Jet", "Corps", made.transform, out _)) return made;
            Object.DestroyImmediate(made);
            var k = new MeshKit(); // 0 peau, 1 sombre, 2 verrière, 3 métal nu
            JetFront(k, true);
            JetBack(k);
            foreach (int s in new[] { -1, 1 }) JetWing(k, s);
            var go = new GameObject("Jet");
            k.Build("Corps", go.transform, MeshDir + "/Jet.asset", new[] { Skin, Belly, Canopy, Bare }, false);
            return go;
        }

        static void JetFront(MeshKit k, bool nose)
        {
            k.At(Vector3.zero, Quaternion.identity, new Vector3(1f, 0.92f, 1f), () =>
            {
                k.Lathe(0, Vector3.zero, V(-1f, 0f, -1f, 0.86f, 1f, 0.84f, 3.2f, 0.7f, 5f, 0.52f, 6.2f, 0.34f), 20);
                if (nose) k.Lathe(1, Vector3.zero, V(6.2f, 0.34f, 7.2f, 0.17f, 7.8f, 0.05f, 8.3f, 0f), 16);
            });
            // Verrière et bosse dorsale.
            k.At(new Vector3(0f, 0.5f, 3.1f), Quaternion.identity, new Vector3(0.62f, 0.95f, 1f), () => k.Lathe(2, Vector3.zero, V(-1.7f, 0f, -1.2f, 0.42f, -0.2f, 0.62f, 0.7f, 0.5f, 1.6f, 0f), 18));
            k.At(new Vector3(0f, 0.45f, -0.4f), Quaternion.identity, new Vector3(0.75f, 0.8f, 1f), () => k.Lathe(0, Vector3.zero, V(-2.6f, 0f, -1.5f, 0.42f, 1.4f, 0.6f, 2.2f, 0.5f, 2.3f, 0f), 16));
            foreach (int s in new[] { -1, 1 })
            {
                // Entrées d'air carrées de chaque côté du nez, et leur trou noir.
                k.Box(0, new Vector3(s * 1.05f, -0.15f, 0.3f), new Vector3(0.72f, 0.95f, 3.4f), 0.1f);
                k.Box(1, new Vector3(s * 1.07f, -0.15f, 2.02f), new Vector3(0.56f, 0.78f, 0.06f), 0.02f);
                // Apex : prolonge l'aile vers le nez.
                Wing(k, 0, new Vector2(s * 0.7f, 4.2f), new Vector2(s * 0.7f, 0.4f), new Vector2(s * 1.75f, 0.4f), new Vector2(s * 1.5f, 1.2f), 0.07f, 0.05f);
            }
        }

        static void JetBack(MeshKit k)
        {
            k.Box(0, new Vector3(0f, -0.05f, -2.9f), new Vector3(2.3f, 0.95f, 4.6f), 0.3f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Lathe(0, new Vector3(s * 0.62f, -0.05f, 0f), V(-6.1f, 0.5f, -5f, 0.58f, -3f, 0.6f, -1f, 0.5f), 18);
                k.Lathe(3, new Vector3(s * 0.62f, -0.05f, 0f), V(-6.9f, 0.4f, -6.1f, 0.5f), 18);
                k.Lathe(1, new Vector3(s * 0.62f, -0.05f, 0f), V(-6.2f, 0f, -6.2f, 0.42f, -6.9f, 0.38f), 18); // tuyère, vue de derrière
                k.At(new Vector3(s * 1.0f, 0.35f, 0f), Quaternion.Euler(0f, 0f, -s * 16f), () => Wing(k, 0, new Vector2(0f, -3.1f), new Vector2(0f, -5.9f), new Vector2(2.5f, -6.3f), new Vector2(2.5f, -5.2f), 0.09f, 0.03f, stand: true));
                Wing(k, 0, new Vector2(s * 1.1f, -4.7f), new Vector2(s * 1.1f, -6.5f), new Vector2(s * 3.1f, -7.3f), new Vector2(s * 3.1f, -6.4f), 0.07f, 0.03f);
            }
        }

        static void JetWing(MeshKit k, int s)
        {
            Wing(k, 0, new Vector2(s * 1.1f, 1f), new Vector2(s * 1.1f, -3.6f), new Vector2(s * 5.1f, -3.4f), new Vector2(s * 5.1f, -1.9f), 0.13f, 0.04f, -0.12f);
            // Missile au bout de l'aile, un autre dessous sur son pylône.
            k.Lathe(3, new Vector3(s * 5.15f, -0.12f, 0f), V(-4f, 0f, -4f, 0.08f, -1.2f, 0.08f, -0.8f, 0f), 8);
            k.Box(1, new Vector3(s * 3f, -0.28f, -1.6f), new Vector3(0.08f, 0.34f, 1.3f), 0.02f);
            k.Lathe(3, new Vector3(s * 3f, -0.5f, 0f), V(-3.2f, 0f, -3.2f, 0.11f, 0f, 0.11f, 0.5f, 0f), 10);
        }

        /// <summary>Avion de transport à quatre hélices, ailes hautes, une trentaine de mètres.</summary>
        static GameObject Cargo()
        {
            var go = new GameObject("Cargo");
            if (Made("Cargo", "Corps", go.transform, out _))
            {
                int i = 0;
                foreach (float x in new[] { -10.4f, -5.4f, 5.4f, 10.4f })
                    if (Made("Helice0", "Hélice " + i++, go.transform, out var blades)) blades.transform.localPosition = new Vector3(x, 1.72f + Mathf.Abs(x) * 0.026f, 5.6f);
                return go;
            }
            var k = new MeshKit();
            k.Lathe(0, Vector3.zero, V(-15f, 0f, -14.6f, 0.4f, -9f, 1.55f, -4f, 2.1f, 9f, 2.1f, 11.6f, 1.75f, 13.2f, 0.95f, 13.9f, 0f), 26);
            k.At(new Vector3(0f, 1.05f, 11.3f), Quaternion.identity, new Vector3(1.2f, 0.75f, 1f), () => k.Lathe(2, Vector3.zero, V(-1.2f, 0f, -0.9f, 0.8f, 0.6f, 0.8f, 1.5f, 0f), 14));
            foreach (int s in new[] { -1, 1 })
            {
                k.At(new Vector3(0f, 1.9f, 0f), () => Wing(k, 0, new Vector2(0f, 4f), new Vector2(0f, -0.9f), new Vector2(s * 19.5f, 0.4f), new Vector2(s * 19.5f, 2.7f), 0.34f, 0.12f, 0.5f));
                Wing(k, 0, new Vector2(0f, -11.2f), new Vector2(0f, -14.4f), new Vector2(s * 7.6f, -14.2f), new Vector2(s * 7.6f, -12.7f), 0.16f, 0.06f, 0.2f);
                k.Box(0, new Vector3(s * 2.1f, -1.4f, 0.8f), new Vector3(0.9f, 1.1f, 7f), 0.35f); // trains
            }
            Wing(k, 0, new Vector2(1f, -9.6f), new Vector2(1f, -14.6f), new Vector2(7.6f, -15.4f), new Vector2(7.6f, -13f), 0.2f, 0.08f, stand: true);
            foreach (float x in new[] { -10.4f, -5.4f, 5.4f, 10.4f })
                k.Lathe(1, new Vector3(x, 1.72f + Mathf.Abs(x) * 0.026f, 0f), V(0f, 0.25f, 1.2f, 0.55f, 4.6f, 0.62f, 5.5f, 0.42f, 6.1f, 0f), 16);
            k.Build("Corps", go.transform, MeshDir + "/Cargo.asset", new[] { Skin, Belly, Canopy, Bare }, false);
            int n = 0;
            foreach (float x in new[] { -10.4f, -5.4f, 5.4f, 10.4f })
            {
                var p = new MeshKit();
                for (int i = 0; i < 4; i++) p.At(Vector3.zero, Quaternion.Euler(0f, 0f, i * 90f), () => p.Box(0, new Vector3(0f, 1.15f, 0f), new Vector3(0.28f, 1.9f, 0.05f), 0.02f, Quaternion.Euler(0f, 20f, 0f)));
                var blade = p.Build("Hélice " + n, go.transform, $"{MeshDir}/Helice{n}.asset", new[] { Belly }, false);
                blade.transform.localPosition = new Vector3(x, 1.72f + Mathf.Abs(x) * 0.026f, 5.6f);
                n++;
            }
            return go;
        }

        /// <summary>
        /// Le chasseur après sa chute : nez planté et brûlé, arrière cassé de travers, une aile debout, l'autre plus loin, et la terre labourée.
        /// Assez gros pour s'abriter derrière.
        /// </summary>
        static GameObject Wreck()
        {
            var go = new GameObject("Wreck");
            var mats = new[] { Burnt, Burnt, Burnt, Bare };
            Transform Part(string name, Vector3 at, Vector3 turn, System.Action<MeshKit> shape, IList<Material> look, params (Vector3 c, Vector3 s)[] boxes)
            {
                Transform part;
                if (Made("Epave" + name, name, go.transform, out var made)) part = made.transform;
                else
                {
                    var k = new MeshKit();
                    shape(k);
                    part = k.Build(name, go.transform, $"{MeshDir}/Epave{name}.asset", look).transform;
                }
                part.localPosition = at;
                part.localRotation = Quaternion.Euler(turn);
                foreach (var (c, s) in boxes)
                {
                    var box = part.gameObject.AddComponent<BoxCollider>();
                    box.center = c;
                    box.size = s;
                }
                return part;
            }
            Part("Avant", new Vector3(0.2f, 0.5f, 1.2f), new Vector3(13f, 8f, 24f), k => JetFront(k, false), mats, (new Vector3(0f, 0.1f, 1.7f), new Vector3(2.3f, 1.5f, 5.6f)));
            Part("Arriere", new Vector3(-0.9f, 0.75f, -0.6f), new Vector3(-9f, -21f, -13f), k => { JetBack(k); }, new[] { Skin, Burnt, Burnt, Bare }, (new Vector3(0f, 0.1f, -3.6f), new Vector3(2.4f, 1.3f, 5.6f)));
            // Plantée dans la terre par son emplanture arrachée (à 1,35 m de son repère), l'autre à plat, le bout au sol.
            var stuck = new Vector3(8f, 24f, 63f);
            Part("AileDebout", new Vector3(3.1f, -0.25f, -2.9f) - Quaternion.Euler(stuck) * new Vector3(1.35f, 0f, -1.4f), stuck, k => JetWing(k, 1), new[] { Skin, Belly, Burnt, Bare }, (new Vector3(3f, 0f, -1.7f), new Vector3(4f, 0.3f, 3.4f)));
            Part("AileTombee", new Vector3(-3.2f, 0.40f, 2.2f), new Vector3(2f, 140f, -5f), k => JetWing(k, 1), mats, (new Vector3(3f, 0f, -1.7f), new Vector3(4f, 0.3f, 3.4f)));
            // Terre soulevée tout autour et débris.
            Part("Terre", Vector3.zero, Vector3.zero, k =>
            {
                var rng = new System.Random(5);
                float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
                k.Lathe(0, new Vector3(0f, -0.35f, 0f), Quaternion.Euler(-90f, 0f, 0f), V(0f, 6.4f, 0.4f, 5.2f, 0.52f, 4.2f, 0.4f, 2.6f, 0.38f, 0f), 28, 60f);
                for (int i = 0; i < 26; i++)
                {
                    float a = R(0f, 6.28f), far = R(3.6f, 6.2f), size = R(0.2f, 0.7f);
                    k.Box(0, new Vector3(Mathf.Cos(a) * far, R(0f, 0.15f), Mathf.Sin(a) * far), new Vector3(size, size * 0.6f, size * 0.8f), size * 0.15f, Quaternion.Euler(R(0f, 90f), R(0f, 360f), R(0f, 90f)));
                }
                for (int i = 0; i < 22; i++)
                {
                    float a = R(0f, 6.28f), far = R(2.5f, 7.5f);
                    k.Box(1, new Vector3(Mathf.Cos(a) * far, R(0.05f, 0.25f), Mathf.Sin(a) * far), new Vector3(R(0.2f, 1f), 0.02f, R(0.15f, 0.6f)), 0.005f, Quaternion.Euler(R(-40f, 40f), R(0f, 360f), R(-40f, 40f)));
                }
            }, new[] { Materials.Dirt, Burnt });
            return go;
        }
    }
}
