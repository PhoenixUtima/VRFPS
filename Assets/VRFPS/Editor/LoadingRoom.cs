using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRFPS.Net;
using VRFPS.UI;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Photographie la télévision de la planque pour l'écran de chargement, et range avec elle la place de l'écran dans l'image. À refaire si la planque change :
    /// Unity -batchmode -quit -executeMethod VRFPS.EditorTools.LoadingRoom.Shoot
    /// </summary>
    public static class LoadingRoom
    {
        const string Photo = "Assets/VRFPS/Resources/VRFPS/Veillee_Piece.jpg", Look = "Assets/VRFPS/Resources/VRFPS/Veillee.mat";
        const int Wide = 2160, High = 900;

        public static void Shoot()
        {
            EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/" + SessionBootstrap.MenuScene + ".unity");
            var face = Object.FindAnyObjectByType<TapeFace>(FindObjectsInactive.Include).transform;
            var cam = new GameObject("Photo").AddComponent<Camera>();
            // Rien que la télévision et son meuble, devant un mur entier de la même brique : ceux de la planque sont en ruine et laissent voir le jour.
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (!r.name.StartsWith("Television")) r.enabled = false;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) l.enabled = false;
            var brick = AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Materials/MenuBrick.mat");
            var kit = new MeshKit();
            kit.At(face.position, face.rotation, () => kit.Box(0, new Vector3(0f, 0f, 0.29f), new Vector3(7f, 4f, 0.1f), 0f));
            kit.Build("Mur de la photo", null, "Assets/VRFPS/Meshes/MurPhoto.asset", new[] { brick });
            Light Lamp(Vector3 at, float power, Color color, float angle)
            {
                var l = new GameObject("Lampe").AddComponent<Light>();
                l.type = LightType.Spot;
                l.transform.position = face.position + face.rotation * at;
                l.transform.rotation = Quaternion.LookRotation(face.position + face.forward * 0.1f - l.transform.position);
                (l.intensity, l.color, l.spotAngle, l.innerSpotAngle, l.range, l.shadows) = (power, color, angle, angle * 0.3f, 8f, LightShadows.Soft);
                return l;
            }
            Lamp(new Vector3(0.7f, 1.7f, -2.0f), 5f, new Color(1f, 0.90f, 0.78f), 110f);
            Lamp(new Vector3(-1.6f, 0.9f, -1.8f), 1.8f, new Color(0.80f, 0.88f, 1f), 110f);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.24f);
            // De face, un peu plus bas que le milieu de l'écran : le meuble se voit.
            cam.transform.SetPositionAndRotation(face.position - face.forward * 1.25f + Vector3.down * 0.08f, face.rotation);
            cam.fieldOfView = 41f;
            cam.aspect = Wide / (float)High;
            cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(Wide * 2, High * 2, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            var half = new Vector3(1.066f, 0.59f, 0f) * 0.5f; // la dalle (tools/blender/meubles.py)
            Vector3 low = cam.WorldToViewportPoint(face.position - face.rotation * half), top = cam.WorldToViewportPoint(face.position + face.rotation * half);
            var small = RenderTexture.GetTemporary(Wide, High, 0);
            Graphics.Blit(rt, small);
            RenderTexture.active = small;
            var image = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Wide, High), 0, 0);
            RenderTexture.active = null;
            AssetDatabase.DeleteAsset("Assets/VRFPS/Meshes/MurPhoto.asset");
            File.WriteAllBytes(Photo, image.EncodeToJPG(92));
            AssetDatabase.ImportAsset(Photo);
            var i = (TextureImporter)AssetImporter.GetAtPath(Photo);
            i.npotScale = TextureImporterNPOTScale.None;
            i.maxTextureSize = 2048;
            i.wrapMode = TextureWrapMode.Clamp;
            i.mipmapEnabled = true;
            i.SaveAndReimport();
            var m = AssetDatabase.LoadAssetAtPath<Material>(Look);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("VRFPS/Veillee")), Look);
            m.shader = Shader.Find("VRFPS/Veillee");
            m.SetTexture("_Room", AssetDatabase.LoadAssetAtPath<Texture2D>(Photo));
            m.SetVector("_Screen", new Vector4(low.x, low.y, top.x - low.x, top.y - low.y));
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("ZA écran " + m.GetVector("_Screen").ToString("F4"));
        }
    }
}
