using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Modèles faits dans Blender (tools/blender) : pour un maillage « Assets/VRFPS/Meshes/X/Y.asset », le fichier « tools/blender/modeles/X/Y.vm » remplace le
    /// dessin calculé, avec sa matière cuite (couleur, relief, métal/ombre/lissé). Même asset, mêmes repères : le jeu ne voit pas la différence.
    /// </summary>
    public static class BlenderModels
    {
        const string From = "Assets/VRFPS/Meshes/", Files = "tools/blender/modeles/", Textures = "Assets/VRFPS/Textures/Cuites/";

        static string FileOf(string assetPath) => assetPath.StartsWith(From) ? Files + Path.ChangeExtension(assetPath.Substring(From.Length), ".vm") : null;

        public static bool Has(string assetPath) => FileOf(assetPath) is string f && File.Exists(f);

        /// <summary>Le modèle de Blender pour ce maillage, s'il existe, avec ses niveaux de détail.</summary>
        public static bool TryLoad(string assetPath, out Mesh mesh, out Material look)
        {
            mesh = null;
            look = null;
            if (!Has(assetPath)) return false;
            using var r = new BinaryReader(File.OpenRead(FileOf(assetPath)));
            var kind = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (kind == "VM2\0") { mesh = Tiled(r, assetPath); return true; }
            if (kind != "VM1\0") throw new InvalidDataException(FileOf(assetPath));
            var set = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            int verts = r.ReadInt32(), count = r.ReadInt32();
            var v = new Vector3[verts];
            var n = new Vector3[verts];
            var uv = new Vector2[verts];
            for (int i = 0; i < verts; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).normalized;
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            }
            var t = new int[count];
            for (int i = 0; i < count; i++) t[i] = r.ReadInt32();
            for (int i = 0; i < count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); // Blender tourne les faces dans l'autre sens
            // Asset rempli sur place (même GUID) : copier un maillage à niveaux de détail garde l'ancienne forme à l'écran.
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool known = mesh;
            if (known) mesh.Clear(); else mesh = new Mesh();
            mesh.name = Path.GetFileNameWithoutExtension(assetPath);
            mesh.indexFormat = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            // De loin, Unity dessine une version allégée du même maillage.
            if (count / 3 > 600) MeshLodUtility.GenerateMeshLods(mesh, MeshLodUtility.LodGenerationFlags.DiscardOddLevels, 6);
            mesh.UploadMeshData(false);
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
            if (known) EditorUtility.SetDirty(mesh); else AssetDatabase.CreateAsset(mesh, assetPath);
            look = Look(set);
            return true;
        }

        /// <summary>Grande architecture : textures répétées (UV en mètres), un sous-maillage par matière du jeu.</summary>
        static Mesh Tiled(BinaryReader r, string assetPath)
        {
            int verts = r.ReadInt32(), subs = r.ReadInt32();
            var v = new Vector3[verts];
            var n = new Vector3[verts];
            var uv = new Vector2[verts];
            for (int i = 0; i < verts; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).normalized;
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool known = mesh;
            if (known) mesh.Clear(); else mesh = new Mesh();
            mesh.name = Path.GetFileNameWithoutExtension(assetPath);
            mesh.indexFormat = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs;
            var used = new int[subs];
            for (int s = 0; s < subs; s++)
            {
                used[s] = r.ReadInt32();
                var t = new int[r.ReadInt32()];
                for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32();
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                mesh.SetTriangles(t, s);
            }
            s_used[assetPath] = used;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
            if (known) EditorUtility.SetDirty(mesh); else AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        /// <summary>Matières que chaque grand maillage utilise, dans l'ordre de ses sous-maillages.</summary>
        static readonly Dictionary<string, int[]> s_used = new Dictionary<string, int[]>();

        /// <summary>Les matières de ce grand maillage, choisies dans celles du jeu.</summary>
        public static Material[] Pick(string assetPath, IList<Material> mats) => System.Array.ConvertAll(s_used[assetPath], i => mats[i]);

        /// <summary>Matières à montrer sur ce maillage : la sienne s'il vient de Blender, sinon celles données.</summary>
        public static Material[] LooksOf(Mesh mesh, Material[] mats)
        {
            var path = AssetDatabase.GetAssetPath(mesh);
            if (!Has(path)) return mats;
            if (s_used.ContainsKey(path)) return Pick(path, mats);
            using var r = new BinaryReader(File.OpenRead(FileOf(path)));
            r.ReadBytes(4);
            return new[] { Look(Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()))) };
        }

        /// <summary>Triangles de la forme complète, sans les versions allégées qui la suivent.</summary>
        public static int[] Triangles(Mesh m)
        {
            if (m.lodCount <= 1) return m.triangles;
            var all = new List<int>();
            for (int s = 0; s < m.subMeshCount; s++) all.AddRange(m.GetTriangles(s, 0, true));
            return all.ToArray();
        }

        /// <summary>Versions simplifiées d'un maillage articulé (corps, gants) : sans elles, un robot à 100 m coûte autant qu'à un mètre.</summary>
        public static void Lighter(Mesh mesh) => MeshLodUtility.GenerateMeshLods(mesh, MeshLodUtility.LodGenerationFlags.DiscardOddLevels, 6);

        /// <summary>Range une forme (et ses versions allégées) dans cet asset, rempli sur place.</summary>
        public static Mesh Keep(Mesh from, string assetPath)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool known = mesh;
            if (known) mesh.Clear(); else mesh = new Mesh();
            mesh.name = Path.GetFileNameWithoutExtension(assetPath);
            mesh.indexFormat = from.vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(from.vertices);
            mesh.SetNormals(from.normals);
            mesh.SetTangents(from.tangents);
            mesh.SetUVs(0, from.uv);
            mesh.SetTriangles(from.triangles, 0);
            mesh.RecalculateBounds();
            if (from.triangles.Length / 3 > 600) MeshLodUtility.GenerateMeshLods(mesh, MeshLodUtility.LodGenerationFlags.DiscardOddLevels, 6);
            mesh.UploadMeshData(false);
            if (known) EditorUtility.SetDirty(mesh); else AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        static readonly Dictionary<string, Material> s_looks = new Dictionary<string, Material>();

        /// <summary>La même matière dans une autre couleur (« _1 », « _2 ») : relief et masque partagés.</summary>
        public static Material Coat(string set, string coat) => File.Exists($"{Textures}{set}{coat}_couleur.png")
            ? Materials.Cooked("Cuit_" + set + coat, Texture(set + coat, "couleur"), Texture(set, "relief"), Texture(set, "masque")) : Look(set);

        /// <summary>La même matière, teintée par le jeu (tôle grise d'une voiture).</summary>
        public static Material Tinted(string set, string name, Color tint)
        {
            var m = Materials.Cooked($"Cuit_{set}_{name}", Texture(set, "couleur"), Texture(set, "relief"), Texture(set, "masque"));
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Matière cuite d'un objet.</summary>
        public static Material Look(string set)
        {
            if (s_looks.TryGetValue(set, out var m) && m) return m;
            if (!File.Exists($"{Textures}{set}_masque.png")) return null; // lumière cuite : une seule image (RegieBuilder)
            m = Materials.Cooked("Cuit_" + set, Texture(set, "couleur"), Texture(set, "relief"), Texture(set, "masque"));
            return s_looks[set] = m;
        }

        public static bool HasSet(string set) => File.Exists($"{Textures}{set}_couleur.png");

        /// <summary>Les trois images d'une matière cuite : couleur, relief, masque.</summary>
        public static (Texture2D color, Texture2D normal, Texture2D mask) Set(string set) =>
            (Texture(set, "couleur"), Texture(set, "relief"), Texture(set, "masque"));

        /// <summary>Matière répétée, cuite sur une plaque (tools/blender/matiere.py) ; side : ce qu'elle couvre, en mètres. Rien : elle n'existe pas.</summary>
        public static Material Repeated(string set, float side)
        {
            if (!HasSet(set)) return null;
            var m = Materials.Cooked("Cuit_" + set, Texture(set, "couleur"), Texture(set, "relief"), Texture(set, "masque"));
            m.SetTextureScale("_BaseMap", Vector2.one / side);
            m.SetTextureScale("_MainTex", Vector2.one / side);
            return m;
        }

        static Texture2D Texture(string set, string kind)
        {
            var path = $"{Textures}{set}_{kind}.png";
            if (!AssetImporter.GetAtPath(path)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); // réglages : TextureImportRules
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
