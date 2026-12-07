using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Sights;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Optiques en maillages générés (corps usinés, tourelles, colliers, bonnettes), sans marque.
    /// Origine = appui sur le rail, +Z = axe de visée, +Y = dessus. La vitre ou la lentille garde
    /// son shader (ReflexSight / ScopeLens) et ses cotes : seul l'habillage change.
    /// </summary>
    public static class OpticPrefabBuilder
    {
        public const string MeshDir = "Assets/VRFPS/Meshes/Optics";

        const int Met = 0, Worn = 1, Rub = 2, Glass = 3, Steel = 4;

        static Material[] Palette => new[] { Materials.GunMetal, Materials.GunWorn, Materials.GunRubber, Materials.Glass(), Materials.GunSteel };

        public static OpticView[] BuildAll()
        {
            ThermalRendererBuilder.Build();
            var views = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];
            views[(int)Optic.RedDot] = BuildReflex(Optic.RedDot);
            views[(int)Optic.Holo] = BuildReflex(Optic.Holo);
            views[(int)Optic.Scope4x] = BuildScope(Optic.Scope4x);
            views[(int)Optic.Scope8x] = BuildScope(Optic.Scope8x);
            views[(int)Optic.NightVision] = BuildDigital(Optic.NightVision);
            views[(int)Optic.Thermal] = BuildDigital(Optic.Thermal);
            return views;
        }

        static OpticView BuildReflex(Optic type)
        {
            bool holo = type == Optic.Holo;
            var mat = Materials.WithShader("Reflex_" + type, "VRFPS/ReflexSight");
            mat.SetFloat("_DotRadiusDeg", 0.1f);
            // Réticule par défaut ; chaque exemplaire monté reçoit ses propres réglages (SightTuning, bloc de propriétés).
            var look = SightReticles.Default(type);
            mat.SetFloat("_ReticleType", (int)look.Reticle);
            mat.SetFloat("_RingRadiusDeg", SightReticles.RingRadiusDeg(look.Reticle));
            mat.SetColor("_ReticleColor", SightReticles.ToColor(look.Color));

            var root = new GameObject(type.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = type;
            float w = holo ? 0.036f : 0.024f;   // fenêtre
            float h = holo ? 0.026f : 0.024f;
            float y = holo ? 0.034f : 0.03f;
            float len = holo ? 0.085f : 0.045f;
            float z = holo ? 0.02f : 0.012f;
            const float t = 0.004f;              // épaisseur du capot
            float baseTop = holo ? 0.013f : 0.012f;

            var k = new MeshKit();
            // Embase usinée et mâchoires serrant le rail.
            float bw = holo ? 0.034f : 0.028f;
            k.Extrude(Met, Fillet(3, P(-len / 2f, 0f, 0.001f), P(len / 2f, 0f, 0.001f), P(len / 2f, baseTop - 0.004f, 0.002f),
                P(len / 2f - 0.005f, baseTop, 0.002f), P(-len / 2f + 0.005f, baseTop, 0.002f), P(-len / 2f, baseTop - 0.004f, 0.002f)),
                -bw / 2f, bw / 2f, 0.0012f, Worn);
            Clamp(k, 0f, holo ? 0.03f : 0.022f);

            // Capot en arche autour de la fenêtre, barre basse, émetteur.
            float a = w / 2f + t / 2f, top = y + h / 2f + t / 2f, r = holo ? 0.007f : 0.006f;
            var arch = new List<Vector2> { new Vector2(-a, baseTop - 0.001f) };
            arch.AddRange(Arc(new Vector2(-a + r, top - r), r, 180f, 90f, 5));
            arch.AddRange(Arc(new Vector2(a - r, top - r), r, 90f, 0f, 5));
            arch.Add(new Vector2(a, baseTop - 0.001f));
            float hood = holo ? 0.040f : 0.020f;
            ExtrudeZ(k, Met, Band(arch, t), z - hood / 2f, z + hood / 2f, 0.0012f, Worn);
            float barTop = y - h / 2f;
            k.Box(Met, new Vector3(0f, (baseTop + barTop) / 2f, z), new Vector3(w + 2f * t, barTop - baseTop + 0.001f, hood), 0.001f, default, Worn);

            if (holo)
            {
                // Boîtier arrière (électronique), boutons, bouchon de pile moleté.
                k.Box(Met, new Vector3(0f, 0.021f, -0.024f), new Vector3(0.028f, 0.018f, 0.036f), 0.003f, default, Worn);
                for (int i = 0; i < 3; i++)
                    k.Box(Rub, new Vector3(-0.007f + i * 0.007f, 0.019f, -0.0425f), new Vector3(0.005f, 0.006f, 0.002f), 0.0008f);
                k.Lathe(Met, new Vector3(0.016f, 0.011f, 0.032f), Quaternion.Euler(0f, 90f, 0f),
                    new[] { V(0f, 0f), V(0f, 0.0075f), V(0.008f, 0.0075f), V(0.009f, 0.006f), V(0.009f, 0f) }, 32, 30f, 16, 0.08f);
            }
            else
            {
                k.Box(Met, new Vector3(0f, baseTop + 0.003f, -0.012f), new Vector3(0.012f, 0.006f, 0.010f), 0.0015f, default, Worn);
                k.Lathe(Rub, new Vector3(bw / 2f, 0.006f, -0.010f), Quaternion.Euler(0f, 90f, 0f), new[] { V(0f, 0f), V(0f, 0.0028f), V(0.0015f, 0.0028f), V(0.0015f, 0f) }, 14);
                k.Lathe(Rub, new Vector3(bw / 2f, 0.006f, 0.000f), Quaternion.Euler(0f, 90f, 0f), new[] { V(0f, 0f), V(0f, 0.0028f), V(0.0015f, 0.0028f), V(0.0015f, 0f) }, 14);
            }
            k.Build("Body", root.transform, $"{MeshDir}/{type}.asset", Palette);

            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, y, z));
            v.LensRadius = Mathf.Min(w, h) / 2f;
            v.Lens = Quad(v.LensCenter, "Glass", new Vector3(w, h, 1f), mat);
            // Bouton de réglage : celui du milieu à l'arrière (holo), le bouton latéral droit (point rouge).
            v.Button = Point(root, "Button", holo ? new Vector3(0f, 0.019f, -0.0435f) : new Vector3(bw / 2f + 0.0015f, 0.006f, -0.005f));
            return Save(root, type);
        }

        static OpticView BuildScope(Optic type)
        {
            bool x8 = type == Optic.Scope8x;
            var mat = Materials.WithShader("ScopeLens_" + type, "VRFPS/ScopeLens");
            var p = EyeBoxParams.Scope;
            mat.SetFloat("_EyeRelief", p.EyeRelief);
            mat.SetFloat("_ReliefTol", p.ReliefTolerance);
            mat.SetFloat("_EyeRadius", p.Radius);
            mat.SetFloat("_EyeMaskRadius", 0.025f); // l'autre œil (≈ 3 cm) ne voit pas l'image

            var root = new GameObject(type.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = type;
            float axisY = 0.045f;
            float tube = x8 ? 0.30f : 0.24f;
            float objR = x8 ? 0.026f : 0.021f;
            float lensR = x8 ? 0.018f : 0.017f;
            float rear = -tube * 0.45f;
            float lensZ = rear - 0.058f;
            float front = rear + tube + 0.065f;
            float mid = rear + tube * 0.5f;
            const float tubeR = 0.0127f;
            var axis = new Vector3(0f, axisY, 0f);

            var k = new MeshKit();
            // Corps : oculaire, bague de grossissement, tube, selle des tourelles, cloche d'objectif.
            float oc = lensR + 0.0045f;
            float ring0 = lensZ + 0.062f;
            float bell0 = front - (x8 ? 0.075f : 0.06f);
            k.Lathe(Met, axis, default, new[]
            {
                V(lensZ + 0.001f, 0f), V(lensZ + 0.001f, lensR + 0.0015f), V(lensZ + 0.007f, oc), V(lensZ + 0.040f, oc),
                V(lensZ + 0.052f, oc - 0.0015f), V(ring0 - 0.004f, 0.0165f), V(ring0, 0.0165f),
                V(ring0 + 0.016f, 0.0165f), V(ring0 + 0.020f, tubeR), V(mid - 0.026f, tubeR), V(mid - 0.020f, 0.0158f),
                V(mid + 0.020f, 0.0158f), V(mid + 0.026f, tubeR), V(bell0, tubeR), V(bell0 + 0.035f, objR),
                V(front - 0.002f, objR), V(front, objR - 0.0015f), V(front, objR - 0.003f), V(front - 0.006f, objR - 0.003f),
                V(front - 0.006f, 0f),
            }, 40, 35f);
            // Bague de grossissement moletée, bonnette en caoutchouc, verre traité de l'objectif.
            k.Lathe(Rub, axis, default, new[] { V(ring0 + 0.001f, 0f), V(ring0 + 0.001f, 0.0172f), V(ring0 + 0.015f, 0.0172f), V(ring0 + 0.015f, 0f) }, 48, 30f, 24, 0.06f);
            k.Lathe(Rub, axis, default, new[]
            {
                V(lensZ + 0.008f, lensR + 0.001f), V(lensZ - 0.0045f, lensR + 0.001f), V(lensZ - 0.0045f, lensR + 0.005f),
                V(lensZ - 0.001f, lensR + 0.0058f), V(lensZ + 0.008f, lensR + 0.0047f), V(lensZ + 0.008f, lensR + 0.001f),
            }, 40, 35f);
            k.Lathe(Glass, axis, default, new[] { V(front - 0.0055f, objR - 0.003f), V(front - 0.0055f, 0f) }, 40); // face vers l'avant

            // Tourelles : hausse (dessus), dérive (droite), parallaxe (gauche, ×8).
            Turret(k, axis + new Vector3(0f, 0.0125f, mid), Quaternion.Euler(-90f, 0f, 0f), x8 ? 0.012f : 0.010f, x8 ? 0.016f : 0.012f);
            Turret(k, axis + new Vector3(0.0125f, 0f, mid), Quaternion.Euler(0f, 90f, 0f), x8 ? 0.011f : 0.010f, x8 ? 0.012f : 0.010f);
            if (x8) Turret(k, axis + new Vector3(-0.0125f, 0f, mid), Quaternion.Euler(0f, -90f, 0f), 0.013f, 0.008f);

            // Colliers de montage (aux positions d'origine) et mâchoires sur le rail.
            foreach (float rz in new[] { rear + 0.06f, rear + tube - 0.08f })
            {
                k.Tube(Met, axis, default, 0.0158f, tubeR - 0.0002f, rz - 0.0075f, rz + 0.0075f, 0.0012f, 32);
                k.Box(Met, new Vector3(0f, (axisY - tubeR + 0.004f) / 2f, rz), new Vector3(0.022f, axisY - tubeR + 0.004f, 0.015f), 0.0015f, default, Worn);
                Clamp(k, rz, 0.015f);
                for (int sx = -1; sx <= 1; sx += 2)
                    k.Cylinder(Steel, axis + new Vector3(sx * 0.0115f, 0.0105f, rz), Quaternion.Euler(-90f, 0f, 0f), 0.0022f, 0f, 0.0018f, 0.0004f, 10);
            }
            k.Build("Body", root.transform, $"{MeshDir}/{type}.asset", Palette);

            // Lentille oculaire, côté œil, légèrement en retrait du bord de la bonnette.
            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, axisY, lensZ));
            v.LensRadius = lensR;
            v.Lens = Quad(v.LensCenter, "Lens", new Vector3(2f * lensR, 2f * lensR, 1f), mat);
            v.TubeLength = tube + 0.13f;
            // Lentille d'objectif, en retrait dans la cloche, tournée vers l'avant (vue d'une arme tenue à l'envers).
            return Save(root, type);
        }

        /// <summary>
        /// Lunettes vision nocturne et thermique : boîtier épais, objectif (verre sombre au germanium pour la thermique),
        /// bonnette, compartiment pile à droite, trois boutons sur le dessus (celui du milieu : palette / phosphore).
        /// </summary>
        static OpticView BuildDigital(Optic type)
        {
            bool thermal = type == Optic.Thermal;
            var mat = Materials.WithShader("ScopeLens_" + type, "VRFPS/ScopeLens");
            var p = EyeBoxParams.Scope;
            mat.SetFloat("_EyeRelief", p.EyeRelief);
            mat.SetFloat("_ReliefTol", p.ReliefTolerance);
            mat.SetFloat("_EyeRadius", p.Radius);
            mat.SetFloat("_EyeMaskRadius", 0.025f);
            mat.SetFloat("_Mode", ScopeOptics.LensMode(type));
            mat.SetFloat("_Palette", 0f);
            mat.SetColor("_IdleColor", thermal ? new Color(0.03f, 0.03f, 0.03f) : new Color(0.01f, 0.04f, 0.02f));

            var root = new GameObject(type.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = type;
            const float axisY = 0.042f, lensR = 0.016f;
            float objR = thermal ? 0.028f : 0.023f;
            const float back = -0.06f, front = 0.10f, lensZ = -0.092f;
            var axis = new Vector3(0f, axisY, 0f);

            var k = new MeshKit();
            // Boîtier, pied de montage, mâchoires.
            k.Box(Met, new Vector3(0f, axisY, (back + front) / 2f), new Vector3(0.05f, 0.05f, front - back), 0.007f, default, Worn);
            k.Box(Met, new Vector3(0f, 0.009f, 0.01f), new Vector3(0.026f, 0.012f, 0.07f), 0.002f, default, Worn);
            Clamp(k, -0.01f, 0.018f);
            Clamp(k, 0.035f, 0.018f);
            // Objectif : bague, pare-soleil, verre.
            k.Lathe(Met, axis, default, new[]
            {
                V(front - 0.002f, 0f), V(front - 0.002f, objR + 0.002f), V(front + 0.03f, objR + 0.002f),
                V(front + 0.03f, objR - 0.002f), V(front + 0.024f, objR - 0.002f), V(front + 0.024f, 0f),
            }, 40, 35f);
            k.Lathe(thermal ? Rub : Glass, axis, default, new[] { V(front + 0.0245f, objR - 0.002f), V(front + 0.0245f, 0f) }, 40);
            // Oculaire et bonnette en caoutchouc.
            k.Lathe(Met, axis, default, new[] { V(back + 0.002f, 0f), V(back + 0.002f, 0.019f), V(back - 0.018f, 0.018f), V(back - 0.018f, 0f) }, 36, 35f);
            k.Lathe(Rub, axis, default, new[]
            {
                V(back - 0.017f, lensR + 0.001f), V(lensZ - 0.004f, lensR + 0.001f), V(lensZ - 0.004f, lensR + 0.006f),
                V(lensZ, lensR + 0.007f), V(back - 0.017f, 0.0195f), V(back - 0.017f, lensR + 0.001f),
            }, 36, 35f);
            // Compartiment pile (à droite) et bouchon moleté.
            var bat = new Vector3(0.029f, 0.03f, 0f);
            k.Lathe(Met, bat, default, new[] { V(-0.03f, 0f), V(-0.03f, 0.0085f), V(0.05f, 0.0085f), V(0.05f, 0f) }, 24, 35f);
            k.Lathe(Rub, bat, default, new[] { V(0.05f, 0f), V(0.05f, 0.009f), V(0.06f, 0.009f), V(0.06f, 0f) }, 32, 30f, 16, 0.08f);
            // Boutons sur le dessus, à l'arrière.
            const float btnY = axisY + 0.025f + 0.0015f, btnZ = -0.035f;
            for (int i = 0; i < 3; i++)
                k.Box(Rub, new Vector3(-0.01f + i * 0.01f, btnY, btnZ), new Vector3(0.007f, 0.003f, 0.009f), 0.001f);
            k.Build("Body", root.transform, $"{MeshDir}/{type}.asset", Palette);

            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, axisY, lensZ + 0.003f));
            v.LensRadius = lensR;
            v.Lens = Quad(v.LensCenter, "Lens", new Vector3(2f * lensR, 2f * lensR, 1f), mat);
            v.TubeLength = front + 0.03f - lensZ;
            v.Button = Point(root, "Button", new Vector3(0f, btnY, btnZ));
            return Save(root, type);
        }

        static Vector3 P(float z, float y, float r = 0f) => new Vector3(z, y, r);
        static Vector2 V(float z, float r) => new Vector2(z, r);

        /// <summary>Tourelle : embase lisse puis capuchon moleté, le long de l'axe +Z de rot.</summary>
        static void Turret(MeshKit k, Vector3 pos, Quaternion rot, float r, float height)
        {
            k.Lathe(Met, pos, rot, new[] { V(0f, 0f), V(0f, r * 0.85f), V(height * 0.35f, r * 0.85f), V(height * 0.35f, 0f) }, 28);
            k.Lathe(Met, pos, rot, new[]
            {
                V(height * 0.33f, 0f), V(height * 0.33f, r), V(height - 0.0015f, r), V(height, r - 0.0015f), V(height, 0f),
            }, 48, 35f, 24, 0.07f);
            k.Box(Worn, pos + rot * new Vector3(0f, r * 0.55f, height + 0.0002f), new Vector3(0.0012f, r * 0.5f, 0.0006f), 0f, rot);
        }

        /// <summary>Mâchoires de serrage de part et d'autre du rail (largeur 21,2 mm), vis transversale.</summary>
        static void Clamp(MeshKit k, float z, float length)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Met, new Vector3(sx * 0.0127f, 0.0005f, z), new Vector3(0.0034f, 0.009f, length), 0.0008f, default, Worn);
            k.Cylinder(Steel, new Vector3(0.0144f, -0.0015f, z), Quaternion.Euler(0f, 90f, 0f), 0.0032f, 0f, 0.0025f, 0.0005f, 16);
        }

        /// <summary>Profil (x, y) extrudé le long de Z, de z0 à z1.</summary>
        static void ExtrudeZ(MeshKit k, int sub, List<Vector2> xy, float z0, float z1, float c, int edge)
        {
            var conv = new List<Vector2>(xy.Count);
            foreach (var q in xy) conv.Add(new Vector2(-q.x, q.y)); // l'axe « z » du profil devient -X
            k.At(Vector3.zero, Quaternion.Euler(0f, -90f, 0f), () => k.Extrude(sub, conv, z0, z1, c, edge));
        }

        static OpticView Save(GameObject root, Optic type) =>
            PrefabBuilder.Save(root, $"{PrefabBuilder.PrefabDir}/Optics/{type}.prefab").GetComponent<OpticView>();

        static Transform Point(GameObject parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent.transform, false);
            t.localPosition = pos;
            return t;
        }

        static Renderer Quad(Transform parent, string name, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); // visible depuis -Z : côté œil
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }
    }
}
