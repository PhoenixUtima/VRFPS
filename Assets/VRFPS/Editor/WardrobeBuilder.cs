using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Shop;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Penderie motorisée du magasin de l'accueil : modèles et mouvements faits dans Blender (docs/preparation/unity/penderie), montés ici sur leurs
    /// rails. Cotes en mètres dans le repère de la penderie : x compté vers la droite du joueur, y depuis le sol, z depuis le mur.
    /// </summary>
    public static class WardrobeBuilder
    {
        public const string Models = "Assets/VRFPS/Models/Penderie", Textures = "Assets/VRFPS/Textures/Penderie";
        /// <summary>Hauteur et distance au mur des deux rails.</summary>
        static readonly Vector2 TopRail = new Vector2(2.20415f, 0.42f), LegsRail = new Vector2(2.22323f, 0.24f);
        /// <summary>Bouts des rails : dans le réduit derrière le mur de gauche, et dans la gaine de brique à droite.</summary>
        public const float RailFrom = -3.60f, RailTo = 1.90f;
        static readonly float[] Brackets = { -2.3465f, -1.4465f, -0.5465f, 0.3535f };
        /// <summary>Boutons : colonnes de gauche et de droite ; hauteurs du casque, de la veste, du pantalon.</summary>
        static readonly float[] ButtonX = { -0.66977f, 1.14502f }, ButtonY = { 1.8703f, 1.34712f, 0.61139f };
        /// <summary>Maillons par chaîne et leur pas ; un sur deux est tourné d'un quart de tour.</summary>
        const int TopLinks = 17, LegsLinks = 40;
        const float TopStep = 0.02422f, LegsStep = 0.02421f, LinkTurn = 48f;
        /// <summary>Point de la tête du combattant posé sur l'ancre du bras.</summary>
        static readonly Vector3 HeadPoint = new Vector3(0f, 1.715f, 0.02f);

        static readonly string[] Still = { "Bras", "Veste", "Pantalon", "Rail", "Boutons", "Gyrophares", "Plaques" };
        static readonly string[] Moving = { "Bras@Rentre", "Bras@Sort", "Veste@Sort_VersGauche", "Veste@Sort_VersDroite", "Veste@Entre_VersGauche", "Veste@Entre_VersDroite",
            "Pantalon@Sort_VersGauche", "Pantalon@Sort_VersDroite", "Pantalon@Entre_VersGauche", "Pantalon@Entre_VersDroite" };

        /// <summary>De la page (x vers la droite du joueur) au repère d'Unity.</summary>
        static Vector3 At(float right, float y, float z) => new Vector3(-right, y, z);

        /// <param name="at">Au sol, contre le mur, sous le milieu de la veste.</param>
        /// <param name="turn">+z vers le joueur.</param>
        public static WardrobeBoard Build(Transform room, Vector3 at, Quaternion turn)
        {
            Import();
            var root = new GameObject("Penderie").transform;
            root.SetParent(room, false);
            root.localPosition = at;
            root.localRotation = turn;
            var board = root.gameObject.AddComponent<WardrobeBoard>();
            var look = Looks(out var head, out var headLook);

            Rails(root, look);
            var arm = Model("Bras", root, look);
            board.Arm = arm;
            board.ArmEnters = Clip("Bras@Rentre", arm);
            board.ArmLeaves = Clip("Bras@Sort", arm);
            board.Helmet = RangeDecor.Place("Casque", Find(arm, "Ancre_Casque"), head, new[] { headLook }, -HeadPoint, Quaternion.identity).GetComponent<Renderer>();
            board.Top = Rack("Veste", root, look, Chain("PenderieChaineVeste", TopLinks, TopStep));
            board.Legs = Rack("Pantalon", root, look, Chain("PenderieChainePantalon", LegsLinks, LegsStep));
            Buttons(board, root, look);
            Plates(board, root, look);
            Beacons(board, root, look);
            WholeLight(root);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.lightProbeUsage = LightProbeUsage.Off;
            return board;
        }

        // ---------- Pièces ----------

        static void Rails(Transform root, Dictionary<string, Material> look)
        {
            var from = Asset("Rail");
            Mesh rail = Shape(from, "Rail_Troncon"), bracket = Shape(from, "Rail_Support");
            var parts = new List<CombineInstance>();
            foreach (var r in new[] { TopRail, LegsRail })
            {
                for (float x = RailFrom; x < RailTo - 1e-3f; x += 1f)
                {
                    float w = Mathf.Min(1f, RailTo - x);
                    parts.Add(new CombineInstance { mesh = rail, transform = Matrix4x4.TRS(At(x + w * 0.5f, r.x, r.y), Quaternion.identity, new Vector3(w, 1f, 1f)) });
                }
                foreach (float x in Brackets) parts.Add(new CombineInstance { mesh = bracket, transform = Matrix4x4.Translate(At(x, r.x, r.y)) });
            }
            RangeDecor.Place("Rails", root, Join("PenderieRails", parts), new[] { look["PenderieMur"] }, Vector3.zero, Quaternion.identity);
        }

        /// <summary>Une chaîne en un seul maillage ; le haut est à l'origine.</summary>
        static Mesh Chain(string name, int links, float step)
        {
            var link = Shape(Asset("Rail"), "Maillon");
            var parts = new List<CombineInstance>();
            for (int i = 0; i < links; i++)
                parts.Add(new CombineInstance { mesh = link, transform = Matrix4x4.TRS(Vector3.down * ((i + 0.5f) * step), Quaternion.Euler(0f, -(LinkTurn + i % 2 * 90f), 0f), Vector3.one) });
            return Join(name, parts);
        }

        static Mesh Join(string name, List<CombineInstance> parts)
        {
            var all = new Mesh { indexFormat = IndexFormat.UInt32 };
            all.CombineMeshes(parts.ToArray(), true, true);
            var kept = BlenderModels.Keep(all, $"{RangeDecor.MeshDir}/{name}.asset");
            Object.DestroyImmediate(all);
            return kept;
        }

        static WardrobeBoard.Rack Rack(string piece, Transform root, Dictionary<string, Material> look, Mesh chain)
        {
            WardrobeBoard.Hanger Hang(string name)
            {
                var go = Model(piece, root, look);
                go.name = name;
                foreach (var side in new[] { "Chaine_G", "Chaine_D" })
                    RangeDecor.Place("Maillons", Find(go, side), chain, new[] { look["PenderieAttaches"] }, Vector3.zero, Quaternion.identity);
                return new WardrobeBoard.Hanger { Root = go, Carriage = Find(go, "Chariot"), Cloth = Find(go, "M_" + piece).GetComponent<Renderer>(), All = go.GetComponentsInChildren<Renderer>(true) };
            }
            var rack = new WardrobeBoard.Rack { Here = Hang(piece), Spare = Hang(piece + " suivant") };
            rack.OutLeft = Clip(piece + "@Sort_VersGauche", rack.Here.Root);
            rack.OutRight = Clip(piece + "@Sort_VersDroite", rack.Here.Root);
            rack.InLeft = Clip(piece + "@Entre_VersGauche", rack.Here.Root);
            rack.InRight = Clip(piece + "@Entre_VersDroite", rack.Here.Root);
            return rack;
        }

        static void Buttons(WardrobeBoard board, Transform root, Dictionary<string, Material> look)
        {
            var from = Asset("Boutons");
            var mats = new[] { look["PenderieMur"] };
            board.Pushers = new Transform[6];
            for (int row = 0; row < 3; row++)
                for (int side = 0; side < 2; side++)
                {
                    var at = At(ButtonX[side], ButtonY[row], 0f);
                    RangeDecor.Place("Boitier", root, Shape(from, "Boitier"), mats, at, Quaternion.identity);
                    board.Pushers[row * 2 + side] = RangeDecor.Place("Poussoir", root, Shape(from, side == 0 ? "Poussoir_G" : "Poussoir_D"), mats, at, Quaternion.identity).transform;
                }
        }

        static void Plates(WardrobeBoard board, Transform root, Dictionary<string, Material> look)
        {
            var go = Model("Plaques", root, look);
            var names = new[] { "Garde", "Veilleurs", "Homme", "Femme" };
            board.Plates = names.Select(n => Find(go, "Plaque_" + n)).ToArray();
            board.PlateLamps = names.Select(n => Find(go, "Voyant_" + n).GetComponent<Renderer>()).ToArray();
        }

        static void Beacons(WardrobeBoard board, Transform root, Dictionary<string, Material> look)
        {
            var go = Model("Gyrophares", root, look);
            WardrobeBoard.Beacon Beacon(string name, Color glow, float turn)
            {
                var lamp = new GameObject("Feu").AddComponent<Light>();
                lamp.transform.SetParent(Find(go, "Lumiere_" + name), false);
                lamp.transform.localRotation = Quaternion.LookRotation(Vector3.left); // réflecteur au repos : vers la droite du joueur
                lamp.type = LightType.Spot; // compte comme un point, mais on voit le faisceau tourner
                lamp.spotAngle = 115f;
                lamp.innerSpotAngle = 40f;
                lamp.range = 2.2f;
                lamp.intensity = 0f;
                lamp.color = glow;
                lamp.shadows = LightShadows.None;
                lamp.enabled = false;
                lamp.gameObject.AddComponent<UniversalAdditionalLightData>();
                return new WardrobeBoard.Beacon { Turning = Find(go, "Tourne_" + name), Lamp = lamp, Glass = Find(go, "M_Verre_" + name).GetComponent<Renderer>(), Glow = glow, Turn = turn };
            }
            board.Red = Beacon("Rouge", new Color(1f, 0.045f, 0.018f), 0.85f);
            board.Green = Beacon("Vert", new Color(0.06f, 1f, 0.16f), 1.9f);
        }

        /// <summary>Un projecteur sur toute la tenue, du casque aux chevilles.</summary>
        static void WholeLight(Transform root)
        {
            var l = new GameObject("Lampe de la penderie").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = At(-0.35f, 2.55f, 2.1f);
            l.transform.localRotation = Quaternion.LookRotation(At(0.15f, 1.25f, 0.3f) - l.transform.localPosition);
            l.type = LightType.Spot;
            l.spotAngle = 88f;
            l.innerSpotAngle = 46f;
            l.range = 4.5f;
            l.intensity = 5.0f;
            l.color = ShopBuilder.White;
            l.shadows = LightShadows.None;
            l.gameObject.AddComponent<UniversalAdditionalLightData>();
        }

        // ---------- Matières ----------

        static Dictionary<string, Material> Looks(out Mesh head, out Material headLook)
        {
            var all = new Dictionary<string, Material>();
            foreach (var set in new[] { "PenderieBras", "PenderieMur", "PenderieAttaches", "PenderieGyro", "PenderiePlaques" })
                all[set] = Materials.Cooked(set, Picture(set, "Couleur"), Picture(set, "Normale"), Picture(set, "Masque"));
            all["PenderieLampe"] = Materials.Get("PenderieLampe", new Color(0.30f, 0.13f, 0.03f), emissive: true, smoothness: 0.7f);
            all["GyroVerreRouge"] = Glass("GyroVerreRouge", new Color(0.80f, 0.012f, 0.008f));
            all["GyroVerreVert"] = Glass("GyroVerreVert", new Color(0.012f, 0.50f, 0.055f));
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>().Visual.GetComponent<PlayerBody>();
            var man = body.Fighters[0];
            all["BodyOutfit"] = man.Material;
            head = man.Head;
            headLook = man.HeadMaterial ? man.HeadMaterial : man.Material;
            return all;
        }

        static Texture2D Picture(string set, string kind)
        {
            string path = $"{Textures}/{set}_{kind}.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return t ? t : throw new System.Exception("Image absente : " + path);
        }

        /// <summary>Verre teinté, transparent ; la couleur donnée est linéaire.</summary>
        static Material Glass(string name, Color linear)
        {
            var c = linear.gamma;
            var m = Materials.Get(name, new Color(c.r, c.g, c.b, 0.55f), emissive: true, smoothness: 0.92f);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------- Modèles ----------

        static GameObject Asset(string file)
        {
            string path = $"{Models}/Penderie_{file}.fbx";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return go ? go : throw new System.Exception("Modèle absent : " + path);
        }

        static Transform Find(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            throw new System.Exception($"{root.name} : pièce absente : {name}");
        }

        static Mesh Shape(GameObject root, string name) => Find(root, name).GetComponent<MeshFilter>().sharedMesh;

        /// <summary>Copie du modèle dans la scène, avec les matières du jeu (celles du fichier n'ont que leur nom).</summary>
        static GameObject Model(string file, Transform root, Dictionary<string, Material> look)
        {
            var go = Object.Instantiate(Asset(file), root, false);
            go.name = file;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            // « Modèle@Mouvement » : Unity ajoute un lecteur qui joue le premier mouvement au départ. Ici, c'est WardrobeBoard qui pose les pièces.
            foreach (var a in go.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(a);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m && look.TryGetValue(m.name, out var ours) ? ours : throw new System.Exception($"{file}, {r.name} : matière inconnue : {(m ? m.name : "aucune")}")).ToArray();
                if (r is SkinnedMeshRenderer skin)
                {
                    var box = skin.localBounds;
                    box.Expand(0.8f); // les os s'éloignent de la pose de départ
                    skin.localBounds = box;
                }
            }
            return go;
        }

        /// <summary>Mouvement d'un fichier « Modèle@Mouvement » ; s'assure qu'il bouge bien les pièces de ce modèle.</summary>
        static AnimationClip Clip(string file, GameObject on)
        {
            string path = $"{Models}/Penderie_{file}.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (!clip) throw new System.Exception("Mouvement absent : " + path);
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (b.path.Length > 0 && !on.transform.Find(b.path)) throw new System.Exception($"{file} bouge une pièce qui n'existe pas : {b.path}");
            return clip;
        }

        // ---------- Import ----------

        /// <summary>Règle l'import des fichiers ; ne réimporte que ce qui n'est pas encore réglé.</summary>
        public static void Import()
        {
            foreach (var f in Still) SetModel($"{Models}/Penderie_{f}.fbx", false);
            foreach (var f in Moving) SetModel($"{Models}/Penderie_{f}.fbx", true);
            foreach (var path in Directory.GetFiles(Textures, "*.png")) SetPicture(path.Replace('\\', '/'));
        }

        const string Mark = "penderie-1"; // à changer avec les réglages

        static void SetModel(string path, bool moves)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter m)) throw new System.Exception("Fichier absent : " + path);
            if (m.userData == Mark) return;
            m.userData = Mark;
            m.globalScale = 1f;
            m.useFileScale = true;
            m.preserveHierarchy = true; // même racine partout : les mouvements retrouvent leurs pièces
            m.importCameras = m.importLights = m.importVisibility = m.importBlendShapes = m.importConstraints = false;
            m.addCollider = m.generateSecondaryUV = false;
            m.isReadable = path.EndsWith("_Rail.fbx"); // assemblé en maillages plus grands
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.materialImportMode = moves ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            bool bones = moves || path.EndsWith("_Bras.fbx") || path.EndsWith("_Veste.fbx") || path.EndsWith("_Pantalon.fbx");
            m.animationType = bones ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            m.importAnimation = moves;
            if (moves)
            {
                m.animationCompression = ModelImporterAnimationCompression.Off;
                m.animationWrapMode = WrapMode.ClampForever;
            }
            m.SaveAndReimport();
        }

        static void SetPicture(string path)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            if (t.userData == Mark) return;
            t.userData = Mark;
            bool normal = path.EndsWith("_Normale.png"), mask = path.EndsWith("_Masque.png");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = !normal && !mask;
            t.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.alphaIsTransparency = false;
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            var phone = t.GetPlatformTextureSettings("Android");
            phone.overridden = true;
            phone.maxTextureSize = 1024;
            phone.format = TextureImporterFormat.ASTC_6x6;
            t.SetPlatformTextureSettings(phone);
            t.SaveAndReimport();
        }
    }
}
