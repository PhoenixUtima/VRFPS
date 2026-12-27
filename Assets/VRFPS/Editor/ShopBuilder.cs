using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Range;
using VRFPS.Shop;

namespace VRFPS.EditorTools
{
    /// <summary>Le magasin du stand : un atelier de brique sous un enduit usé, ouvert vers le pas de tir, derrière les tireurs.</summary>
    public static class ShopBuilder
    {
        public const float Width = 9f, Depth = 7f, Height = 3f, Door = 3.4f;
        /// <summary>Milieu de la pièce au sol ; l'entrée est du côté +z.</summary>
        public static readonly Vector3 At = new Vector3(0f, 0f, -10.2f);

        public static void Build(Transform parent)
        {
            var root = new GameObject("Magasin").transform;
            root.SetParent(parent, false);
            root.localPosition = At;
            var room = root.gameObject.AddComponent<ShopRoom>();
            room.Panel = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            room.Paint = Materials.WithShader("WeaponPaint", "VRFPS/WeaponPaint");
            float x = Width * 0.5f, z = Depth * 0.5f, top = RangeDecor.PadTop;
            const float thick = 0.12f;
            const int green = 0, wood = 1, metal = 2, lamp = 3, concrete = 4, brick = 5;
            var mats = new[] { Materials.SteelGreen, Materials.Wood, Materials.GunPolymer, Materials.Get("ShopLamp", new Color(1f, 0.93f, 0.80f), emissive: true), Materials.Concrete,
                Materials.Textured("MenuBrick", "Brick", 1.25f, new Color(0.8f, 0.8f, 0.8f)), Materials.Textured("ShopPlaster", "PlasterWorn", 2f, new Color(0.62f, 0.60f, 0.55f), normalScale: 0.5f) };

            var k = new MeshKit();
            k.Box(concrete, new Vector3(0f, top - 0.1f, 0.75f), new Vector3(Width + 0.3f, 0.2f, Depth + 1.5f), 0.02f); // dalle, jusqu'au pas de tir
            void Wall(string name, Vector3 center, Vector3 size)
            {
                k.Box(brick, center, size, 0.006f);
                var box = new GameObject(name).AddComponent<BoxCollider>();
                box.transform.SetParent(root, false);
                box.center = center;
                box.size = size;
            }
            Wall("MurFond", new Vector3(0f, Height * 0.5f, -z), new Vector3(Width, Height, thick));
            foreach (int s in new[] { -1, 1 })
            {
                Wall("MurCote", new Vector3(s * x, Height * 0.5f, 0f), new Vector3(thick, Height, Depth));
                float w = (Width - Door) * 0.5f;
                Wall("MurDevant", new Vector3(s * (Door * 0.5f + w * 0.5f), Height * 0.5f, z), new Vector3(w, Height, thick));
                k.Box(metal, new Vector3(s * (Door * 0.5f - 0.03f), Height * 0.42f, z), new Vector3(0.09f, Height * 0.84f, 0.17f), 0.008f); // montants
            }
            k.Box(brick, new Vector3(0f, Height * 0.92f, z), new Vector3(Door, Height * 0.16f, thick), 0.006f);
            k.Box(metal, new Vector3(0f, Height * 0.84f - 0.03f, z), new Vector3(Door, 0.06f, 0.17f), 0.008f);
            k.Box(green, new Vector3(0f, Height + 0.05f, 0.15f), new Vector3(Width + 0.5f, 0.1f, Depth + 0.8f), 0.01f); // toit
            for (float beam = -z + 1f; beam < z; beam += 1.67f) k.Box(metal, new Vector3(0f, Height - 0.08f, beam), new Vector3(Width - 0.1f, 0.14f, 0.07f), 0.006f);
            foreach (int s in new[] { -1, 1 }) // réglettes
            {
                k.Box(metal, new Vector3(s * 2.2f, Height - 0.19f, -0.4f), new Vector3(0.18f, 0.06f, 2.4f), 0.008f);
                k.Box(lamp, new Vector3(s * 2.2f, Height - 0.225f, -0.4f), new Vector3(0.10f, 0.03f, 2.3f), 0.006f);
            }

            // Comptoir, au fond.
            k.Box(wood, new Vector3(0f, 0.98f, -z + 0.75f), new Vector3(3.4f, 0.05f, 0.62f), 0.008f);
            k.Box(green, new Vector3(0f, 0.48f, -z + 0.72f), new Vector3(3.3f, 0.94f, 0.5f), 0.01f);
            // Établi de peinture, à gauche en entrant (+x).
            k.Box(wood, new Vector3(x - 0.42f, 0.88f, -0.2f), new Vector3(0.7f, 0.06f, 2.3f), 0.008f);
            foreach (float leg in new[] { -1.25f, 0.85f }) k.Box(metal, new Vector3(x - 0.42f, 0.43f, leg), new Vector3(0.6f, 0.86f, 0.06f), 0.006f);
            k.Cylinder(metal, new Vector3(x - 0.52f, 0f, -0.2f), Quaternion.Euler(-90f, 0f, 0f), 0.17f, 0.91f, 0.935f, 0.004f); // plateau tournant
            var cans = new[] { green, metal, wood, green, metal };
            for (int i = 0; i < cans.Length; i++) k.Cylinder(cans[i], new Vector3(x - 0.22f, 0f, -1.2f + (i > 2 ? 1.72f : 0f) + i * 0.11f), Quaternion.Euler(-90f, 0f, 0f), 0.035f, 0.91f, 1.1f, 0.006f, 16); // bombes
            // Étagères de caisses, de part et d'autre du comptoir.
            foreach (int s in new[] { -1, 1 })
                for (int shelf = 0; shelf < 3; shelf++)
                {
                    float y = 0.55f + shelf * 0.62f;
                    k.Box(metal, new Vector3(s * (x - 1.15f), y, -z + 0.32f), new Vector3(1.5f, 0.03f, 0.42f), 0.004f);
                    for (int b = 0; b < 3; b++)
                    {
                        float high = 0.20f + 0.07f * ((b + shelf + (s > 0 ? 1 : 0)) % 3);
                        k.Box((b + shelf) % 2 == 0 ? green : wood, new Vector3(s * (x - 1.15f) + (b - 1) * 0.46f, y + 0.016f + high * 0.5f, -z + 0.3f), new Vector3(0.36f, high, 0.28f), 0.008f);
                    }
                }
            // Cadre de la glace, à droite en entrant (−x).
            const float gw = 1.2f, gh = 2.05f, gy = 1.14f, gz = 0.55f;
            float gx = -x + thick * 0.5f + 0.05f;
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(metal, new Vector3(gx, gy, gz + s * (gw * 0.5f + 0.04f)), new Vector3(0.08f, gh + 0.16f, 0.08f), 0.01f);
                k.Box(metal, new Vector3(gx, gy + s * (gh * 0.5f + 0.04f), gz), new Vector3(0.08f, 0.08f, gw), 0.01f);
            }
            k.Build("Piece", root, $"{RangeDecor.MeshDir}/ShopRoom.asset", mats);
            // Faits dans Blender (tools/blender/auvent.py) : la pièce nue d'un côté, les meubles et la marchandise de l'autre.
            if (BlenderModels.TryLoad($"{RangeDecor.MeshDir}/ShopProps.asset", out var goods, out var look))
                RangeDecor.Place("Meubles", root, goods, new[] { look }, Vector3.zero, Quaternion.identity);

            Solid(root, "Dalle", new Vector3(0f, top - 0.1f, 0.75f), new Vector3(Width + 0.3f, 0.2f, Depth + 1.5f));
            Solid(root, "Comptoir", new Vector3(0f, 0.5f, -z + 0.74f), new Vector3(3.4f, 1f, 0.62f));
            Solid(root, "Etabli", new Vector3(x - 0.42f, 0.455f, -0.2f), new Vector3(0.7f, 0.91f, 2.3f));
            foreach (int s in new[] { -1, 1 }) Solid(root, "Etagere", new Vector3(s * (x - 1.15f), 1f, -z + 0.3f), new Vector3(1.5f, 2f, 0.45f));

            // Écrans : l'objet regarde là où regarde le joueur.
            room.TableModel = CounterModel();
            var table = (GameObject)PrefabUtility.InstantiatePrefab(room.TableModel.gameObject, root);
            table.name = "Plateau";
            room.Table = table.GetComponent<CounterBoard>();
            room.Table.Sides.SetActive(false);
            room.Table.Stamp.gameObject.SetActive(false);
            const float tilt = 38f, big = 1.15f; // penché vers le client, comme un étal
            float rise = 0.475f * big * Mathf.Sin(tilt * Mathf.Deg2Rad);
            table.transform.localPosition = new Vector3(0f, 1.015f + rise + 0.075f * big * Mathf.Cos(tilt * Mathf.Deg2Rad), -z + 0.60f);
            table.transform.localRotation = Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(90f - tilt, 0f, 0f);
            table.transform.localScale = Vector3.one * big;
            room.Bench = Frame(root, "EcranEtabli", new Vector3(x - 0.13f, 1.98f, -0.2f), Vector3.right);
            room.Dress = Frame(root, "EcranTenue", new Vector3(gx, 1.45f, gz - gw * 0.5f - 0.52f), Vector3.left);
            room.Stand = new GameObject("Tournant").transform;
            room.Stand.SetParent(root, false);
            room.Stand.localPosition = new Vector3(x - 0.52f, 1.14f, -0.2f);
            room.Entry = new GameObject("Entree").transform;
            room.Entry.SetParent(root, false);
            room.Entry.localPosition = new Vector3(0f, 0f, 1.9f);
            room.Entry.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Glace";
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.transform.SetParent(root, false);
            glass.transform.localPosition = new Vector3(gx + 0.012f, gy, gz);
            glass.transform.localRotation = Quaternion.LookRotation(Vector3.left);
            glass.transform.localScale = new Vector3(gw, gh, 1f);
            var face = glass.GetComponent<MeshRenderer>();
            var mirror = Materials.WithShader("ShopMirror", "Universal Render Pipeline/Unlit");
            mirror.SetColor("_BaseColor", new Color(0.9f, 0.93f, 0.92f));
            face.sharedMaterial = mirror;
            face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var m = glass.AddComponent<ShopMirror>();
            m.Glass = face;
            m.Size = new Vector2(gw, gh);

            var sign = new GameObject("Enseigne").AddComponent<TextMeshPro>();
            sign.transform.SetParent(root, false);
            sign.transform.localPosition = new Vector3(0f, Height * 0.92f, z + thick * 0.5f + 0.012f);
            sign.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            sign.rectTransform.sizeDelta = new Vector2(3f, 0.4f);
            sign.fontSize = 3.2f;
            sign.fontStyle = FontStyles.Bold;
            sign.characterSpacing = 12f;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = new Color(0.94f, 0.88f, 0.76f);
            sign.text = "MAGASIN";

            foreach (int s in new[] { -1, 1 })
            {
                var l = new GameObject("Lampe").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = new Vector3(s * 2.2f, Height - 0.5f, -0.4f);
                l.type = LightType.Point;
                l.range = 7f;
                l.intensity = 7f;
                l.color = new Color(1f, 0.93f, 0.80f);
                l.shadows = LightShadows.None;
                l.gameObject.AddComponent<UniversalAdditionalLightData>();
            }
        }

        /// <summary>Plateau du comptoir : le bois, les afficheurs et les pots de tools/blender/comptoir.py, les objets du jeu et les tissus posés dessus.</summary>
        static CounterBoard CounterModel()
        {
            const string path = "Assets/VRFPS/Prefabs/ShopCounter.prefab";
            var root = new GameObject("ShopCounter");
            var board = root.AddComponent<CounterBoard>();
            board.Segments = Materials.WithShader("ShopSegments", "VRFPS/Segments");
            board.Panel = AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Materials/MenuPanel.mat");
            board.PaidInk = AssetDatabase.LoadAssetAtPath<Texture2D>(ProceduralTextures.Dir + "/Menu/EncrePaye.png");
            GameObject Piece(string mesh, string name)
            {
                if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/{mesh}.asset", out var m, out var look)) throw new System.Exception("Modèle absent : " + mesh);
                return RangeDecor.Place(name, root.transform, m, new[] { look }, Vector3.zero, Quaternion.identity);
            }
            Piece("ShopCounter", "Plateau");
            board.Sides = Piece("ShopCounterSides", "Cotes");
            board.Foot = Piece("ShopCounterFoot", "Bequille");
            board.Stamp = Piece("ShopStamp", "Tampon").transform;

            // Objets du jeu, un peu plus grands que nature ; place en millimètres du plateau.
            void Prop(string mesh, string set, float x, float y, float size, float turn, float up = 0.002f)
            {
                var m = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/VRFPS/Meshes/{mesh}.asset");
                var look = AssetDatabase.LoadAssetAtPath<Material>($"Assets/VRFPS/Materials/Cuit_{set}.mat");
                if (!m || !look) throw new System.Exception("Objet absent : " + mesh);
                var rot = Quaternion.Euler(0f, 0f, turn) * Quaternion.Euler(0f, 180f, 0f);
                var c = rot * m.bounds.center * size;
                float deep = Mathf.Abs((rot * m.bounds.extents).z) * size;
                RangeDecor.Place(m.name, root.transform, m, new[] { look }, new Vector3((x - 800f) * 0.001f - c.x, (450f - y) * 0.001f - c.y, -up - deep - c.z), rot, size);
            }
            float Mid(int i) => 122f + i * 196f;
            Prop("Ammo/Magazine_Pistol9", "Chargeur_Pistol9", Mid(0) - 32f, 116f, 1.15f, -4f);
            Prop("Ammo/Magazine_Pistol9", "Chargeur_Pistol9", Mid(0) + 30f, 116f, 1.15f, 10f);
            Prop("Held/Bandage", "Main_Bandage", Mid(1) - 40f, 116f, 1.35f, -12f);
            Prop("Held/Bandage", "Main_Bandage", Mid(1) + 42f, 116f, 1.35f, 20f);
            Prop("Held/Fumigene", "Main_Fumigene", Mid(2) - 34f, 118f, 1.15f, -8f);
            Prop("Held/Fumigene", "Main_Fumigene", Mid(2) + 36f, 118f, 1.15f, 14f);
            var askew = new[] { 1.5f, -3f, 2f, -1f, 4f, -2.5f };
            for (int i = 0; i < 6; i++) Prop("Held/Planche", "Main_Planche", Mid(3) - 45f + i % 3 * 45f, 34f + i * 5 % 17, 0.26f, 90f + askew[i], 0.002f + i / 3 * 0.009f + i % 3 * 0.0012f);
            Prop("Held/Plaque", "Main_Plaque", Mid(4), 116f, 0.60f, -7f);
            Prop("Held/Grenade", "Main_Grenade", Mid(5), 116f, 1.3f, 28f);

            // Morceaux de tissu, un par motif, coins à peine relevés.
            var cloth = Materials.WithShader("ShopCloth", "Universal Render Pipeline/Lit");
            cloth.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ProceduralTextures.Dir + "/Menu/Motifs.png"));
            cloth.SetFloat("_Smoothness", 0.08f);
            RangeDecor.Place("Tissus", root.transform, Cloths(), new[] { cloth }, Vector3.zero, Quaternion.identity);
            var made = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return made.GetComponent<CounterBoard>();
        }

        static Mesh Cloths()
        {
            const int nx = 12, ny = 8;
            var turns = new[] { 1.2f, -0.8f, 0.5f, 1.6f, -1.1f };
            var at = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int n = 0; n < turns.Length; n++)
            {
                var turn = Quaternion.Euler(0f, 0f, turns[n]);
                int first = at.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float u = (float)i / nx, v = (float)j / ny, a = Mathf.Abs(u - 0.5f) * 2f, b = Mathf.Abs(v - 0.5f) * 2f;
                        float lift = 0.0022f + 0.010f * Mathf.Pow(a * b, 6f) + 0.0008f * Mathf.Sin(u * 7f + n) * Mathf.Sin(v * 5f + n * 2f);
                        at.Add(new Vector3((143f + n * 234f - 800f) * 0.001f, (450f - 597f) * 0.001f, -lift) + turn * new Vector3((u - 0.5f) * 0.198f, (v - 0.5f) * 0.116f, 0f));
                        uv.Add(new Vector2((n + 0.01f + 0.98f * u) / turns.Length, v));
                    }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int p = first + j * (nx + 1) + i;
                        tris.AddRange(new[] { p, p + nx + 1, p + 1, p + 1, p + nx + 1, p + nx + 2 });
                    }
            }
            const string path = RangeDecor.MeshDir + "/ShopCloths.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
            mesh.Clear();
            mesh.SetVertices(at);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static GameObject Frame(Transform root, string name, Vector3 at, Vector3 look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(look);
            return go;
        }

        static void Solid(Transform root, string name, Vector3 center, Vector3 size)
        {
            var box = new GameObject(name).AddComponent<BoxCollider>();
            box.transform.SetParent(root, false);
            box.center = center;
            box.size = size;
        }
    }
}
