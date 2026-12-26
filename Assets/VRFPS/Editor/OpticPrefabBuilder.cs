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
            views[(int)Optic.NightVision] = BuildNightVision();
            views[(int)Optic.Thermal] = BuildThermal();
            views[(int)Optic.Suppressor] = BuildSuppressor();
            views[(int)Optic.Flashlight] = BuildFlashlight();
            views[(int)Optic.Laser] = BuildLaser();
            return views;
        }

        static OpticView BuildReflex(Optic type)
        {
            bool holo = type == Optic.Holo;
            var mat = Materials.WithShader("Reflex_" + type, "VRFPS/ReflexSight");
            mat.SetFloat("_DotRadiusDeg", 0.11f);
            mat.SetFloat("_Intensity", 5f);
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
                k.Box(Met, new Vector3(0f, 0.0165f, -0.024f), new Vector3(0.028f, 0.0115f, 0.036f), 0.003f, default, Worn);
                for (int i = 0; i < 3; i++)
                    k.Box(Rub, new Vector3(-0.007f + i * 0.007f, 0.0165f, -0.0425f), new Vector3(0.005f, 0.006f, 0.002f), 0.0008f);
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
            v.Button = Point(root, "Button", holo ? new Vector3(0f, 0.0165f, -0.0435f) : new Vector3(bw / 2f + 0.0015f, 0.006f, -0.005f));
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
            mat.SetFloat("_ReticleStyle", x8 ? 1f : 0f);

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

        const int Alu = 5, Ir = 6;
        const float DigitalAxisY = 0.042f, DigitalLensR = 0.016f, DigitalLensZ = -0.092f;

        /// <summary>Corps, usure, caoutchouc, verre d'objectif, acier, alu des mâchoires, lentille infrarouge.</summary>
        static Material[] DigitalPalette(bool thermal) => new[]
        {
            thermal ? Materials.GunPolymer : Materials.GunPolymerOd, Materials.GunWorn, Materials.GunRubber,
            thermal ? Materials.Get("Germanium", new Color(0.11f, 0.09f, 0.13f), smoothness: 0.98f)
                    : Materials.Get("NvGlass", new Color(0.04f, 0.10f, 0.07f), smoothness: 0.96f),
            Materials.GunSteel, Materials.GunMetal, Materials.Get("IrLens", new Color(0.20f, 0.02f, 0.02f), smoothness: 0.9f),
        };

        /// <summary>Vue, lentille oculaire (écran de l'appareil) et point du bouton palette / phosphore.</summary>
        static OpticView DigitalView(GameObject root, Optic type, float front, Vector3 button)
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
            var v = root.GetComponent<OpticView>();
            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, DigitalAxisY, DigitalLensZ + 0.003f));
            v.LensRadius = DigitalLensR;
            v.Lens = Quad(v.LensCenter, "Lens", new Vector3(2f * DigitalLensR, 2f * DigitalLensR, 1f), mat);
            v.TubeLength = front - DigitalLensZ;
            v.Button = Point(root, "Button", button);
            return Save(root, type);
        }

        /// <summary>Bonnette en caoutchouc évasée autour de l'écran (de z0 jusqu'à l'œil), plus ou moins enveloppante.</summary>
        static void Eyecup(MeshKit k, Vector3 axis, float z0, float flare)
        {
            const float r = DigitalLensR, lz = DigitalLensZ;
            k.Lathe(Rub, axis, default, new[]
            {
                V(z0, r + 0.001f), V(lz - 0.004f, r + 0.001f), V(lz - 0.004f, r + flare),
                V(lz + 0.002f, r + flare + 0.0012f), V(z0, 0.0205f), V(z0, r + 0.001f),
            }, 40, 35f);
        }

        /// <summary>
        /// Vision nocturne : lunette tubulaire à tube intensificateur, polymère vert olive. Gros objectif à verre
        /// teinté et bague de mise au point moletée, carter de tube nervuré, molette marche/arrêt à droite, bouchon de
        /// pile sur le dessus, illuminateur infrarouge sur le flanc gauche, bonnette enveloppante, embase haute.
        /// </summary>
        static OpticView BuildNightVision()
        {
            var root = new GameObject(Optic.NightVision.ToString());
            root.AddComponent<OpticView>().Type = Optic.NightVision;
            const float y = DigitalAxisY, back = -0.075f, front = 0.143f, housR = 0.0245f, objR = 0.034f;
            var axis = new Vector3(0f, y, 0f);
            var k = new MeshKit();

            // Corps : oculaire, carter du tube intensificateur, col, cloche d'objectif, verre en retrait.
            k.Lathe(Met, axis, default, new[]
            {
                V(back, 0f), V(back, 0.0195f), V(-0.062f, 0.0205f), V(-0.054f, housR), V(0.036f, housR), V(0.046f, 0.021f),
                V(0.072f, 0.021f), V(0.092f, objR), V(front - 0.003f, objR), V(front, objR - 0.003f), V(front - 0.008f, objR - 0.0045f),
                V(front - 0.008f, 0f),
            }, 48, 35f);
            k.Lathe(Glass, axis, default, new[] { V(front - 0.0075f, objR - 0.0045f), V(front - 0.0075f, 0f) }, 48);
            k.Lathe(Rub, axis, default, new[] { V(0.097f, 0f), V(0.097f, objR + 0.0014f), V(0.126f, objR + 0.0014f), V(0.126f, 0f) }, 56, 30f, 40, 0.05f); // mise au point
            k.Lathe(Rub, axis, default, new[] { V(-0.073f, 0f), V(-0.073f, 0.0212f), V(-0.064f, 0.0212f), V(-0.064f, 0f) }, 40, 30f, 28, 0.06f);   // dioptrie
            foreach (float z in new[] { -0.036f, -0.012f, 0.012f })
                k.Tube(Worn, axis, default, housR + 0.0012f, housR - 0.001f, z - 0.0018f, z + 0.0018f, 0.0005f, 40);           // nervures
            Eyecup(k, axis, back + 0.001f, 0.011f);

            // Molette marche/arrêt (droite), bouchon de pile (dessus, à l'avant), bouton phosphore (dessus, à l'arrière).
            Turret(k, axis + new Vector3(housR - 0.002f, 0f, -0.018f), Quaternion.Euler(0f, 90f, 0f), 0.0095f, 0.011f);
            Turret(k, axis + new Vector3(0f, housR - 0.002f, 0.018f), Quaternion.Euler(-90f, 0f, 0f), 0.0085f, 0.013f);
            var button = new Vector3(0f, y + housR + 0.003f, -0.034f);
            k.Box(Met, button - new Vector3(0f, 0.0025f, 0f), new Vector3(0.016f, 0.004f, 0.016f), 0.0015f, default, Worn);
            k.Lathe(Rub, button, Quaternion.Euler(-90f, 0f, 0f), new[] { V(-0.001f, 0f), V(-0.001f, 0.0052f), V(0.002f, 0.0048f), V(0.0032f, 0.003f), V(0.0036f, 0f) }, 20, 40f);

            // Illuminateur infrarouge sur le flanc gauche : collier, corps, tête évasée, lentille rouge sombre.
            var ir = new Vector3(-0.036f, y + 0.008f, 0f);
            k.Box(Met, new Vector3(-0.027f, y + 0.006f, 0.035f), new Vector3(0.012f, 0.008f, 0.02f), 0.002f, default, Worn);
            k.Lathe(Met, ir, default, new[]
            {
                V(0f, 0f), V(0f, 0.0075f), V(0.05f, 0.0075f), V(0.056f, 0.0105f), V(0.078f, 0.0105f), V(0.078f, 0.008f), V(0.074f, 0.008f), V(0.074f, 0f),
            }, 28, 35f);
            k.Lathe(Ir, ir, default, new[] { V(0.0745f, 0.008f), V(0.0745f, 0f) }, 28);
            k.Lathe(Rub, ir, default, new[] { V(0.006f, 0f), V(0.006f, 0.0082f), V(0.014f, 0.0082f), V(0.014f, 0f) }, 28, 30f, 18, 0.08f);

            // Embase haute sous le carter, mâchoires et levier de blocage rapide à droite.
            k.Box(Met, new Vector3(0f, (y - housR + 0.006f) * 0.5f + 0.004f, 0.005f), new Vector3(0.024f, y - housR + 0.004f, 0.075f), 0.002f, default, Worn);
            Clamp(k, -0.015f, 0.02f, Alu);
            Clamp(k, 0.028f, 0.02f, Alu);
            k.Box(Alu, new Vector3(0.0175f, 0.002f, 0.006f), new Vector3(0.004f, 0.006f, 0.036f), 0.0012f, Quaternion.Euler(0f, -8f, 0f));
            k.Build("Body", root.transform, $"{MeshDir}/{Optic.NightVision}.asset", DigitalPalette(false));
            return DigitalView(root, Optic.NightVision, front, button);
        }

        /// <summary>
        /// Thermique : boîtier anguleux en polymère noir, pare-soleil carré autour d'un verre au germanium (reflets
        /// violets), clapet de protection ouvert vers le haut, trois boutons et une molette crantée sur le dessus,
        /// trappe de pile sur le flanc droit, cache de prise sur le gauche, embase intégrée à levier.
        /// </summary>
        static OpticView BuildThermal()
        {
            var root = new GameObject(Optic.Thermal.ToString());
            root.AddComponent<OpticView>().Type = Optic.Thermal;
            const float y = DigitalAxisY, back = -0.064f, body = 0.088f, front = 0.116f, w = 0.054f, h = 0.058f;
            var axis = new Vector3(0f, y, 0f);
            var k = new MeshKit();

            // Boîtier à pans coupés, arête dorsale, oculaire rond.
            k.Box(Met, new Vector3(0f, y, (back + body) * 0.5f), new Vector3(w, h, body - back), 0.011f);
            k.Box(Met, new Vector3(0f, y + h * 0.5f + 0.002f, -0.012f), new Vector3(0.03f, 0.006f, 0.09f), 0.0025f);
            k.Lathe(Met, axis, default, new[] { V(back + 0.003f, 0f), V(back + 0.003f, 0.021f), V(back - 0.012f, 0.0198f), V(back - 0.012f, 0f) }, 40, 35f);
            k.Lathe(Rub, axis, default, new[] { V(back - 0.011f, 0f), V(back - 0.011f, 0.0208f), V(back - 0.002f, 0.0208f), V(back - 0.002f, 0f) }, 40, 30f, 30, 0.06f);
            Eyecup(k, axis, back - 0.012f, 0.007f);

            // Pare-soleil carré, bague de l'objectif, verre au germanium en retrait.
            const float t = 0.004f, hw = 0.033f, hood = front - body;
            float hz = body + hood * 0.5f;
            k.Box(Met, new Vector3(0f, y + hw - t * 0.5f, hz), new Vector3(2f * hw, t, hood), 0.0015f);
            k.Box(Met, new Vector3(0f, y - hw + t * 0.5f, hz), new Vector3(2f * hw, t, hood), 0.0015f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Met, new Vector3(sx * (hw - t * 0.5f), y, hz), new Vector3(t, 2f * hw - 2f * t, hood), 0.0015f);
            k.Box(Met, new Vector3(0f, y, body + 0.001f), new Vector3(2f * hw, 2f * hw, 0.004f), 0.001f);
            k.Lathe(Alu, axis, default, new[] { V(body, 0f), V(body, 0.0285f), V(body + 0.009f, 0.0285f), V(body + 0.009f, 0.0255f), V(body + 0.006f, 0.0255f), V(body + 0.006f, 0f) }, 48, 35f);
            k.Lathe(Glass, axis, default, new[] { V(body + 0.0065f, 0.0255f), V(body + 0.0065f, 0f) }, 48);

            // Clapet de protection ouvert : charnière en haut du pare-soleil, volet relevé, légèrement penché vers l'avant.
            var hinge = new Vector3(0f, y + hw + 0.002f, front - 0.003f);
            k.Cylinder(Steel, hinge + new Vector3(-0.02f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.0025f, 0f, 0.04f, 0.0005f, 12);
            var flap = Quaternion.Euler(105f, 0f, 0f);
            k.Box(Rub, hinge + flap * new Vector3(0f, 0f, -hw), new Vector3(2f * hw - 0.004f, 0.004f, 2f * hw - 0.004f), 0.002f, flap);

            // Commandes sur le dessus : trois boutons (celui du milieu = palette), molette crantée devant.
            float top = y + h * 0.5f + 0.005f;
            for (int i = 0; i < 3; i++)
                k.Box(Rub, new Vector3(0f, top + 0.0015f, -0.046f + i * 0.013f), new Vector3(0.011f, 0.003f, 0.009f), 0.0012f);
            var button = new Vector3(0f, top + 0.003f, -0.033f);
            k.Lathe(Alu, new Vector3(0f, top - 0.001f, 0.022f), Quaternion.Euler(-90f, 0f, 0f), new[]
            {
                V(0f, 0f), V(0f, 0.0105f), V(0.009f, 0.0105f), V(0.0105f, 0.009f), V(0.0105f, 0f),
            }, 48, 35f, 30, 0.07f);

            // Trappe de pile (droite) avec son loquet, cache de prise en caoutchouc (gauche).
            k.Box(Met, new Vector3(w * 0.5f + 0.002f, y - 0.004f, -0.005f), new Vector3(0.004f, 0.032f, 0.07f), 0.0015f);
            k.Box(Alu, new Vector3(w * 0.5f + 0.0045f, y - 0.004f, 0.022f), new Vector3(0.003f, 0.012f, 0.008f), 0.0008f);
            k.Box(Rub, new Vector3(-w * 0.5f - 0.0012f, y - 0.01f, -0.04f), new Vector3(0.0025f, 0.014f, 0.02f), 0.001f);

            // Embase intégrée, mâchoires et levier de blocage rapide à gauche.
            k.Box(Met, new Vector3(0f, (y - h * 0.5f) * 0.5f + 0.004f, 0.005f), new Vector3(0.03f, y - h * 0.5f + 0.002f, 0.07f), 0.002f);
            Clamp(k, -0.012f, 0.02f, Alu);
            Clamp(k, 0.026f, 0.02f, Alu);
            k.Box(Alu, new Vector3(-0.0175f, 0.002f, 0.007f), new Vector3(0.004f, 0.006f, 0.034f), 0.0012f, Quaternion.Euler(0f, 8f, 0f));
            k.Build("Body", root.transform, $"{MeshDir}/{Optic.Thermal}.asset", DigitalPalette(true));
            return DigitalView(root, Optic.Thermal, front, button);
        }

        /// <summary>Silencieux : tube de 17 cm, noix moletée côté canon, rainures de refroidissement, bout percé. Origine au bout du canon, +Z vers l'avant.</summary>
        static OpticView BuildSuppressor()
        {
            var root = new GameObject(Optic.Suppressor.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = Optic.Suppressor;
            const float len = 0.17f, r = 0.0165f, hole = 0.0052f;
            var k = new MeshKit();
            k.Lathe(Met, Vector3.zero, default, new[]
            {
                V(0.001f, 0f), V(0.001f, 0.0115f), V(0.018f, 0.0115f), V(0.021f, r - 0.001f), V(0.022f, r), V(0.052f, r), V(0.0535f, r - 0.0012f), V(0.0565f, r - 0.0012f), V(0.058f, r),
                V(len - 0.030f, r), V(len - 0.0285f, r - 0.0012f), V(len - 0.0255f, r - 0.0012f), V(len - 0.024f, r),
                V(len - 0.002f, r), V(len, r - 0.002f), V(len, hole + 0.001f), V(len - 0.001f, hole), V(len - 0.012f, hole), V(len - 0.012f, 0f),
            }, 40, 35f);
            k.Lathe(Rub, Vector3.zero, default, new[] { V(0.003f, 0f), V(0.003f, 0.0132f), V(0.016f, 0.0132f), V(0.016f, 0f) }, 48, 30f, 26, 0.07f);
            for (int i = 0; i < 6; i++) // méplats
                k.Box(Worn, Quaternion.Euler(0f, 0f, i * 60f) * new Vector3(0f, r - 0.0002f, len - 0.0125f), new Vector3(0.007f, 0.0009f, 0.014f), 0.0003f, Quaternion.Euler(0f, 0f, i * 60f));
            k.Build("Body", root.transform, $"{MeshDir}/{Optic.Suppressor}.asset", Palette);
            v.LensCenter = Point(root, "Axis", Vector3.zero);
            v.TubeLength = len;
            return Save(root, Optic.Suppressor);
        }

        /// <summary>Embase commune aux accessoires de côté : origine sur la face d'appui, l'accessoire s'étend vers +X.</summary>
        static void SideFoot(MeshKit k, float half)
        {
            k.Box(Met, new Vector3(0.0030f, 0f, 0f), new Vector3(0.0064f, 0.0200f, half * 2f), 0.0012f, default, Worn);
            for (int sy = -1; sy <= 1; sy += 2)
                k.Box(Met, new Vector3(0.0018f, sy * 0.0105f, 0f), new Vector3(0.0052f, 0.0040f, half * 1.6f), 0.0009f, default, Worn);
            k.Cylinder(Steel, new Vector3(0.0062f, 0f, -half * 0.55f), Quaternion.Euler(0f, 90f, 0f), 0.0034f, 0f, 0.0022f, 0.0005f, 16);
        }

        static Renderer GlowDisc(GameObject root, string mat, Color color, Vector3 at, float r)
        {
            var k = new MeshKit();
            k.Cylinder(0, Vector3.zero, default, r, 0f, 0.0004f, 0f, 24);
            var go = k.Build("Glow", root.transform, $"{MeshDir}/{root.name}_Glow.asset", new[] { Materials.Get(mat, color, true, 0.9f) });
            go.transform.localPosition = at;
            var g = go.GetComponent<Renderer>();
            g.shadowCastingMode = ShadowCastingMode.Off;
            g.enabled = false;
            return g;
        }

        /// <summary>Lampe d'arme : corps moleté de 9 cm, tête à ailettes et couronne crénelée, bouton arrière en caoutchouc.</summary>
        static OpticView BuildFlashlight()
        {
            var root = new GameObject(Optic.Flashlight.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = Optic.Flashlight;
            const float x = 0.0205f, r = 0.0112f, head = 0.0140f, z0 = -0.046f, z1 = 0.044f;
            var at = new Vector3(x, 0f, 0f);
            var k = new MeshKit();
            SideFoot(k, 0.017f);
            for (int s = -1; s <= 1; s += 2) // deux colliers
                k.Tube(Met, new Vector3(x, 0f, s * 0.011f), default, r + 0.0022f, r - 0.0004f, -0.0036f, 0.0036f, 0.0006f, 32);
            k.Box(Met, new Vector3(0.0085f, 0f, 0f), new Vector3(0.0070f, 0.0110f, 0.028f), 0.0010f, default, Worn);
            k.Lathe(Met, at, default, new[]
            {
                V(z0 + 0.006f, 0f), V(z0 + 0.006f, r - 0.0010f), V(z0 + 0.0072f, r), V(-0.018f, r), V(-0.017f, r - 0.0008f), V(-0.0162f, r - 0.0008f), V(-0.0152f, r), V(0.0165f, r), V(0.022f, head - 0.0006f),
                V(0.0230f, head), V(0.0256f, head), V(0.0262f, head - 0.0014f), V(0.0282f, head - 0.0014f), V(0.0288f, head), V(0.0314f, head), V(0.0320f, head - 0.0014f), V(0.0340f, head - 0.0014f), V(0.0346f, head),
                V(z1 - 0.001f, head), V(z1, head - 0.0010f), V(z1, head - 0.0024f), V(z1 - 0.0040f, head - 0.0030f), V(z1 - 0.0045f, 0f),
            }, 40, 35f);
            k.Lathe(Rub, at, default, new[] { V(z0, 0f), V(z0 + 0.0008f, 0.0062f), V(z0 + 0.0030f, 0.0078f), V(z0 + 0.0070f, 0.0078f), V(z0 + 0.0070f, 0f) }, 28, 40f);
            for (int i = 0; i < 10; i++) // moletage
            {
                var turn = Quaternion.Euler(0f, 0f, i * 36f);
                k.Box(Met, at + turn * new Vector3(0f, r + 0.0001f, -0.028f), new Vector3(0.0028f, 0.0008f, 0.016f), 0.0002f, turn, Worn);
            }
            for (int i = 0; i < 6; i++) // créneaux de la tête
            {
                var turn = Quaternion.Euler(0f, 0f, i * 60f);
                k.Box(Worn, at + turn * new Vector3(0f, head - 0.0014f, z1 + 0.0008f), new Vector3(0.0050f, 0.0022f, 0.0022f), 0.0004f, turn);
            }
            k.Cylinder(Glass, at, default, head - 0.0030f, z1 - 0.0044f, z1 - 0.0038f, 0f, 28);
            k.Build("Body", root.transform, $"{MeshDir}/{Optic.Flashlight}.asset", Palette);
            v.LensCenter = Point(root, "Axis", new Vector3(x, 0f, z0));
            v.TubeLength = z1 - z0;
            var beam = root.AddComponent<SideBeam>();
            beam.Glow = GlowDisc(root, "LampLensLit", new Color(1f, 0.96f, 0.86f), new Vector3(x, 0f, z1 - 0.0036f), head - 0.0034f);
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(x, 0f, z1);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 44f;
            lamp.innerSpotAngle = 10f;
            lamp.color = new Color(1f, 0.95f, 0.86f);
            lamp.intensity = 260f;
            lamp.range = SideBeam.LampReach;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            beam.Lamp = lamp;
            beam.enabled = false;
            return Save(root, Optic.Flashlight);
        }

        /// <summary>Laser d'arme : petit boîtier usiné, fenêtre ronde à l'avant, molettes de réglage, bouton à l'arrière.</summary>
        static OpticView BuildLaser()
        {
            var root = new GameObject(Optic.Laser.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = Optic.Laser;
            const float x = 0.0155f, half = 0.027f, w = 0.0085f, h = 0.0115f;
            var k = new MeshKit();
            SideFoot(k, 0.015f);
            k.At(new Vector3(x, 0f, 0f), Quaternion.identity, () => k.Extrude(Met, Fillet(3, P(-half, -h, 0.003f), P(half - 0.006f, -h, 0.002f), P(half, -h + 0.005f, 0.002f), P(half, h - 0.005f, 0.002f),
                P(half - 0.006f, h, 0.002f), P(-half, h, 0.003f)), -w, w, 0.0016f, Worn));
            k.Tube(Steel, new Vector3(x, 0f, 0f), default, 0.0060f, 0.0040f, half - 0.001f, half + 0.0025f, 0.0005f, 28);
            k.Cylinder(Glass, new Vector3(x, 0f, 0f), default, 0.0042f, half, half + 0.0008f, 0f, 24);
            k.Cylinder(Rub, new Vector3(x, 0f, 0f), default, 0.0058f, -half - 0.0022f, -half + 0.001f, 0.0008f, 24);
            k.Cylinder(Steel, new Vector3(x, h, 0.010f), Quaternion.Euler(-90f, 0f, 0f), 0.0034f, -0.001f, 0.0010f, 0.0003f, 18);
            k.Cylinder(Steel, new Vector3(x + w, 0f, 0.010f), Quaternion.Euler(0f, 90f, 0f), 0.0034f, -0.001f, 0.0010f, 0.0003f, 18);
            for (int i = 0; i < 4; i++)
                k.Box(Rub, new Vector3(x + w + 0.0001f, 0f, -0.006f - i * 0.0042f), new Vector3(0.0005f, 0.0140f, 0.0016f), 0f);
            k.Build("Body", root.transform, $"{MeshDir}/{Optic.Laser}.asset", Palette);
            v.LensCenter = Point(root, "Axis", new Vector3(x, 0f, -half));
            v.TubeLength = half * 2f;
            var beam = root.AddComponent<SideBeam>();
            beam.Glow = GlowDisc(root, "LaserLensLit", new Color(1f, 0.08f, 0.05f), new Vector3(x, 0f, half + 0.0009f), 0.0036f);
            beam.Dot = Materials.WithShader("LaserDot", "VRFPS/LaserDot");
            beam.enabled = false;
            return Save(root, Optic.Laser);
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
        static void Clamp(MeshKit k, float z, float length, int sub = Met)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(sub, new Vector3(sx * 0.0127f, 0.0005f, z), new Vector3(0.0034f, 0.009f, length), 0.0008f, default, Worn);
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
