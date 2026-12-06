using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Sights;

namespace VRFPS.EditorTools
{
    /// <summary>Optiques en formes simples. Origine = appui sur le rail, +Z = axe de visée, +Y = dessus.</summary>
    public static class OpticPrefabBuilder
    {
        public static OpticView[] BuildAll()
        {
            var views = new OpticView[5];
            views[(int)Optic.RedDot] = BuildReflex(Optic.RedDot);
            views[(int)Optic.Holo] = BuildReflex(Optic.Holo);
            views[(int)Optic.Scope4x] = BuildScope(Optic.Scope4x);
            views[(int)Optic.Scope8x] = BuildScope(Optic.Scope8x);
            return views;
        }

        static Material Body => Materials.Get("OpticBody", new Color(0.07f, 0.07f, 0.075f), smoothness: 0.35f);

        static OpticView BuildReflex(Optic type)
        {
            bool holo = type == Optic.Holo;
            var mat = Materials.WithShader("Reflex_" + type, "VRFPS/ReflexSight");
            mat.SetFloat("_DotRadiusDeg", 0.1f);
            mat.SetFloat("_RingRadiusDeg", holo ? 1.08f : 0f);

            var root = new GameObject(type.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = type;
            float w = holo ? 0.036f : 0.024f;   // fenêtre
            float h = holo ? 0.026f : 0.024f;
            float y = holo ? 0.034f : 0.03f;
            float len = holo ? 0.085f : 0.045f;
            float z = holo ? 0.02f : 0.012f;

            Box(root, "Base", new Vector3(0f, 0.006f, 0f), new Vector3(0.03f, 0.012f, len));
            float t = 0.004f; // épaisseur du cadre
            Box(root, "FrameTop", new Vector3(0f, y + h / 2f + t / 2f, z), new Vector3(w + 2f * t, t, 0.02f));
            Box(root, "FrameLeft", new Vector3(-w / 2f - t / 2f, y, z), new Vector3(t, h + 2f * t, 0.02f));
            Box(root, "FrameRight", new Vector3(w / 2f + t / 2f, y, z), new Vector3(t, h + 2f * t, 0.02f));
            if (holo) Box(root, "Hood", new Vector3(0f, y + h / 2f + t, z - 0.03f), new Vector3(w + 2f * t, t, 0.03f));
            Box(root, "Riser", new Vector3(0f, (y - h / 2f) / 2f + 0.006f, z - 0.01f), new Vector3(0.02f, y - h / 2f - 0.006f, 0.03f));

            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, y, z));
            v.LensRadius = Mathf.Min(w, h) / 2f;
            v.Lens = Quad(v.LensCenter, "Glass", new Vector3(w, h, 1f), mat);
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

            var root = new GameObject(type.ToString());
            var v = root.AddComponent<OpticView>();
            v.Type = type;
            float axisY = 0.045f;
            float tube = x8 ? 0.30f : 0.24f;
            float objR = x8 ? 0.026f : 0.021f;
            float lensR = x8 ? 0.018f : 0.017f;
            float rear = -tube * 0.45f;

            Box(root, "RingRear", new Vector3(0f, axisY / 2f, rear + 0.06f), new Vector3(0.026f, axisY, 0.015f));
            Box(root, "RingFront", new Vector3(0f, axisY / 2f, rear + tube - 0.08f), new Vector3(0.026f, axisY, 0.015f));
            Cyl(root, "Tube", new Vector3(0f, axisY, rear + tube / 2f), 0.0127f, tube);
            Cyl(root, "Objective", new Vector3(0f, axisY, rear + tube + 0.03f), objR, 0.07f);
            Cyl(root, "Ocular", new Vector3(0f, axisY, rear - 0.03f), lensR + 0.003f, 0.06f);
            Cyl(root, "Turret", new Vector3(0f, axisY + 0.018f, rear + tube * 0.5f), 0.011f, 0.02f, vertical: true);

            // Lentille oculaire, côté œil, légèrement en retrait du bord du tube.
            v.LensCenter = Point(root, "LensCenter", new Vector3(0f, axisY, rear - 0.058f));
            v.LensRadius = lensR;
            v.Lens = Quad(v.LensCenter, "Lens", new Vector3(2f * lensR, 2f * lensR, 1f), mat);
            v.TubeLength = tube + 0.13f;
            return Save(root, type);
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

        static void Box(GameObject parent, string name, Vector3 pos, Vector3 size) =>
            Prim(PrimitiveType.Cube, parent, name, pos, size, Quaternion.identity);

        static void Cyl(GameObject parent, string name, Vector3 pos, float radius, float length, bool vertical = false) =>
            Prim(PrimitiveType.Cylinder, parent, name, pos, new Vector3(radius * 2f, length / 2f, radius * 2f),
                vertical ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f));

        static void Prim(PrimitiveType type, GameObject parent, string name, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Body;
        }
    }
}
