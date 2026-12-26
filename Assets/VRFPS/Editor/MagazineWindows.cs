using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Bandes transparentes des chargeurs (<see cref="MagazineWindow"/>), sur les deux flancs (±z ; pointe des balles vers +x, haut en y = 0).
    /// Une rangée par balle. Rien pour la pompe : on ne voit jamais ses cartouches.
    /// </summary>
    public static class MagazineWindows
    {
        const string Dir = "Assets/VRFPS/Meshes/Ammo", MaterialPath = "Assets/VRFPS/Materials/MagazineWindow.mat", Name = "Bande";

        /// <summary>Point de la bande : milieu à cette part de sa longueur, et direction du dos vers la pointe.</summary>
        delegate (Vector2 at, Vector2 across) Path(float k);

        public static void Fit(Transform model, AmmoType type)
        {
            var old = model.Find(Name);
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(Name);
            go.transform.SetParent(model, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(type);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Coat();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<MagazineWindow>();
        }

        static Material Coat()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m) return m;
            m = new Material(Shader.Find("VRFPS/MagazineWindow"));
            AssetDatabase.CreateAsset(m, MaterialPath);
            return m;
        }

        static Path Straight(float x, float top, float bottom) => k => (new Vector2(x, Mathf.Lerp(-top, -bottom, k)), Vector2.right);

        static Mesh MeshOf(AmmoType type)
        {
            var p = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Strip(Path path, float half, float flank, float from, float to, int steps)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int first = p.Count;
                    for (int i = 0; i <= steps; i++)
                    {
                        float k = i / (float)steps;
                        var (at, across) = path(k);
                        var next = path(Mathf.Min(1f, k + 0.01f)).at; var prev = path(Mathf.Max(0f, k - 0.01f)).at;
                        var down = (next - prev).normalized;
                        for (int e = -1; e <= 1; e += 2)
                        {
                            var q = at + across * (e * half);
                            p.Add(new Vector3(q.x, q.y, side * flank));
                            n.Add(new Vector3(0f, 0f, side));
                            t.Add(new Vector4(down.x, down.y, 0f, 1f));
                            uv.Add(new Vector2(e < 0 ? 0f : 1f, Mathf.Lerp(from, to, k)));
                        }
                        if (i == 0) continue;
                        int a = first + i * 2 - 2;
                        // Sens des faces : selon que la bande descend ou tourne dans l'autre sens.
                        if (side > 0 == (across.x * down.y - across.y * down.x > 0f)) tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                        else tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                    }
                }
            }
            int rounds = WeaponCatalog.MagazineCapacity(type);
            switch (type)
            {
                case AmmoType.Pistol9: Strip(Straight(0f, 0.014f, 0.110f), 0.0100f, 0.01215f, 0f, rounds, 1); break;
                case AmmoType.Smg9: Strip(Straight(0f, 0.014f, 0.190f), 0.0100f, 0.01215f, 0f, rounds, 1); break;
                case AmmoType.RifleShort: Strip(Straight(-0.0140f, 0.014f, 0.081f), 0.0110f, 0.01175f, 0f, rounds, 1); break;
                case AmmoType.Sniper308: Strip(Straight(-0.0160f, 0.016f, 0.081f), 0.0140f, 0.01135f, 0f, rounds, 1); break;
                case AmmoType.Rifle556:
                {
                    // Même courbe que le corps : droit, puis un arc de 39 cm.
                    const float R = 0.39f, flat = 0.060f, end = 0.111f, top = 0.012f, f = -0.0178f;
                    Strip(k =>
                    {
                        float s = Mathf.Lerp(top - flat, end, k), a = Mathf.Max(0f, s) / R;
                        var across = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        return (new Vector2(R * (1f - Mathf.Cos(a)), -flat - R * Mathf.Sin(a) - Mathf.Min(0f, s)) + across * f, across);
                    }, 0.0085f, 0.01150f, 0f, rounds, 14);
                    break;
                }
                case AmmoType.RifleDrum:
                {
                    // Le col, puis les cartouches rangées en rond contre la face du tambour.
                    const int neck = 11;
                    Strip(Straight(-0.0140f, 0.014f, 0.068f), 0.0110f, 0.01150f, 0f, neck, 1);
                    var hub = new Vector2(0.0020f, -0.1360f);
                    Strip(k =>
                    {
                        float a = Mathf.Lerp(20f, 340f, k) * Mathf.Deg2Rad;
                        var outward = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
                        return (hub + outward * 0.0262f, outward);
                    }, 0.0102f, 0.03640f, neck, rounds, 40);
                    break;
                }
                default: throw new System.ArgumentOutOfRangeException(nameof(type));
            }
            string file = $"{Dir}/Magazine_{type}_Bande.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
            bool made = !mesh;
            if (made) mesh = new Mesh();
            mesh.Clear();
            mesh.name = $"Magazine_{type}_Bande";
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetTangents(t); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            if (made) AssetDatabase.CreateAsset(mesh, file); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Refait seulement les chargeurs, et leurs bandes sur les armes, sans refabriquer les armes.</summary>
        public static void Patch()
        {
            foreach (AmmoType type in System.Enum.GetValues(typeof(AmmoType)))
            {
                if (WeaponCatalog.RoundOf(type) == AmmoType.Shell12) continue;
                WeaponPrefabBuilder.BuildMagazine(type);
            }
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                string path = $"{PrefabBuilder.PrefabDir}/Weapons/{id}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                bool any = false;
                foreach (AmmoType type in System.Enum.GetValues(typeof(AmmoType)))
                    if (root.transform.Find("Magazine_" + type) is Transform m && m) { Fit(m, type); any = true; }
                if (any) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("BANDES OK");
        }
    }
}
