using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.EditorTools
{
    /// <summary>Autres poignées des armes longues : un maillage par forme, et la main calée dessus (une minute chacune, gardé dans Library).</summary>
    public static class GripFormsBuilder
    {
        [MenuItem("VRFPS/Poignées du magasin")]
        public static void Build()
        {
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                if (!GripShapes.Fits(id)) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuilder.PrefabDir}/Weapons/{id}.prefab").GetComponent<WeaponView>();
                Add(prefab, id);
                EditorUtility.SetDirty(prefab);
                PrefabUtility.SavePrefabAsset(prefab.gameObject);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Remplit les formes de cette arme, prefab ou en construction.</summary>
        public static void Add(WeaponView view, WeaponId id)
        {
            string own = $"{WeaponPrefabBuilder.MeshDir}/{id}.asset";
            MeshFilter Body(WeaponView v)
            {
                foreach (var f in v.GetComponentsInChildren<MeshFilter>(true)) if (AssetDatabase.GetAssetPath(f.sharedMesh) == own) return f;
                return null;
            }
            var body = Body(view);
            if (!body) { Debug.LogError($"[VRFPS] poignées : corps introuvable pour {id}"); return; }
            view.GripBody = body;
            view.ForeAt = GripShapes.FitsFore(id) ? Under(view, body) : Vector3.zero;
            var forms = new List<WeaponView.GripForm>();
            for (int s = 1; s < GripShapes.Count; s++)
            {
                var copy = Object.Instantiate(view.gameObject).GetComponent<WeaponView>();
                copy.name = view.name + " " + GripShapes.Name((GripShape)s);
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var mesh = Shaped(body.sharedMesh, (GripShape)s, $"{WeaponPrefabBuilder.MeshDir}/{id}_Poignee{s}.asset");
                Body(copy).sharedMesh = mesh;
                var fit = GripFit.SolveOnce(copy, out var log);
                Debug.Log(log);
                if (fit == null) { Debug.LogError($"[VRFPS] poignées : main non calée, {copy.name}"); fit = view.HandFit; }
                copy.HandFit = fit;
                GripFit.FitThumbToSelector(copy);
                forms.Add(new WeaponView.GripForm { Mesh = mesh, Fit = copy.HandFit });
                Object.DestroyImmediate(copy.gameObject);
            }
            view.GripForms = forms.ToArray();
        }

        static Mesh Shaped(Mesh from, GripShape shape, string path)
        {
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            from.GetVertices(at);
            from.GetNormals(normals);
            from.GetUVs(0, uv);
            var triangles = new List<int>(BlenderModels.Triangles(from));
            GripShapes.Reshape(at, normals, uv, triangles, shape);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool known = mesh;
            if (known) mesh.Clear(); else mesh = new Mesh();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            mesh.indexFormat = at.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(at);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            MeshLodUtility.GenerateMeshLods(mesh, MeshLodUtility.LodGenerationFlags.DiscardOddLevels, 6);
            mesh.UploadMeshData(false);
            if (known) EditorUtility.SetDirty(mesh); else AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"[VRFPS] {mesh.name} : {triangles.Count / 3} triangles");
            return mesh;
        }

        /// <summary>Dessous du garde-main, devant la main qui soutient.</summary>
        static Vector3 Under(WeaponView view, MeshFilter body)
        {
            var to = view.transform.worldToLocalMatrix;
            float z = to.MultiplyPoint3x4(view.BarrelPoint.position).z + 0.072f, low = float.PositiveInfinity;
            var all = new List<Vector3>();
            WeaponHull.SampleTriangles(body.sharedMesh.vertices, BlenderModels.Triangles(body.sharedMesh), to * body.transform.localToWorldMatrix, all);
            foreach (var p in all) if (Mathf.Abs(p.z - z) < 0.02f && Mathf.Abs(p.x) < 0.010f) low = Mathf.Min(low, p.y);
            Debug.Log($"[VRFPS] {view.name} : petite poignée à y {low:F4}, z {z:F3}");
            return new Vector3(0f, low, z);
        }
    }
}
