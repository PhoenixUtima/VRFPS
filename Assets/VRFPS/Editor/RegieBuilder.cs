using UnityEditor;
using UnityEngine;
using VRFPS.UI;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Poste de l'opérateur (menu du casque pendant une partie) : trois modèles à lumière cuite (tools/blender/regie.py) et ses deux écrans.
    /// Batch : -executeMethod VRFPS.EditorTools.RegieBuilder.Build
    /// </summary>
    public static class RegieBuilder
    {
        const string Prefab = "Assets/VRFPS/Resources/" + OperatorDesk.Path + ".prefab";

        [MenuItem("VRFPS/Poste de l'opérateur")]
        public static void Build()
        {
            var root = new GameObject("Regie");
            var desk = root.AddComponent<OperatorDesk>();
            var room = new GameObject("Pièce").transform;
            room.SetParent(root.transform, false);
            foreach (var part in new[] { "Mur", "Piece", "Objets" })
            {
                if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/Regie{part}.asset", out var mesh, out _)) throw new System.Exception("Modèle absent : Regie" + part);
                var m = Materials.WithShader("Regie" + part, "VRFPS/Baked");
                m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/VRFPS/Textures/Cuites/Regie_{part}_couleur.png"));
                RangeDecor.Place(part, room, mesh, new[] { m }, Vector3.zero, Quaternion.identity).GetComponent<Renderer>().sharedMaterial = m;
            }
            // Dalles des deux télévisions : 1,066 × 0,590 m avant leur échelle.
            Renderer Screen(string name, Vector3 at, float scale, float power, float blur, float lines)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(room, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                go.transform.localScale = new Vector3(1.066f * scale, 0.590f * scale, 1f);
                var r = go.GetComponent<MeshRenderer>();
                var m = r.sharedMaterial = Materials.WithShader("Regie" + name, "VRFPS/DeskScreen");
                m.SetFloat("_Power", power);
                m.SetFloat("_Blur", blur);
                m.SetFloat("_Lines", lines);
                return r;
            }
            desk.Big = Screen("Menu", new Vector3(0f, 1.9581f, 0.2875f), 1.42f, 0.40f, 1.6f, 0.22f);
            desk.Low = Screen("Camera", new Vector3(0f, 1.0844f, 0.4745f), 0.80f, 0.95f, 0f, 0f);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = OperatorDesk.Layer;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }
    }
}
