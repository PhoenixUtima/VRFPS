using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Maillages du corps de l'avatar (soldat simple, formes chanfreinées), corps de référence aux yeux à 1,65 m, en mètres.
    /// Repère de chaque pièce : origine à l'articulation du haut, la pièce descend le long de −y, avant +z, droite +x.
    /// Botte : origine à la cheville. Casque : origine aux yeux. Musette : origine au point d'accroche, elle va vers −z.
    /// Toutes les pièces sont symétriques en x (un même bras, une même jambe servent à gauche et à droite).
    /// Deux sous-maillages : 0 = Tenue (tissu, teinté), 1 = Équipement (sombre : gilet, sangles, protections, bottes, casque).
    /// Les articulations des membres sont fermées par des calottes centrées sur l'articulation (pas de trou en pliant).
    ///
    /// Triangles par pièce (chaque pièce comptée une fois) :
    ///   Helmet + Head 1140, Neck 168, Torso 1236, Pelvis 612, UpperArm 448, Forearm 596, Thigh 812, Shin 416, Boot 576, Backpack 544
    ///   Total : 6548 triangles (budget 5 000 à 8 000). Corps entier affiché (bras et jambes en double) : 9396.
    /// </summary>
    public static class BodyMeshBuilder
    {
        public const string Folder = "Assets/VRFPS/Meshes/Body";

        public static readonly string[] Parts = { "Helmet", "Head", "Neck", "Torso", "Pelvis", "UpperArm", "Forearm", "Thigh", "Shin", "Boot", "Backpack" };

        /// <summary>Sous-maillages.</summary>
        public const int Outfit = 0, Gear = 1;

        /// <summary>Enregistre un maillage par pièce dans <see cref="Folder"/> (asset remplacé s'il existe : même GUID).</summary>
        public static void BuildMeshes()
        {
            EnsureFolder(Folder);
            int total = 0;
            foreach (var part in Parts)
            {
                var mesh = BuildMesh(part, out int tris);
                total += tris;
                MeshKit.Save(mesh, $"{Folder}/{part}.asset");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRFPS] corps : {Parts.Length} maillages, {total} triangles");
        }

        /// <summary>Maillage d'une pièce, non enregistré (toujours 2 sous-maillages).</summary>
        public static Mesh BuildMesh(string part, out int triangles)
        {
            var k = Kit(part);
            triangles = k.Triangles;
            var mesh = k.ToMesh(part);
            if (mesh.subMeshCount < 2) mesh.subMeshCount = 2;
            return mesh;
        }

        internal static MeshKit Kit(string part)
        {
            var k = new MeshKit();
            switch (part)
            {
                case "Helmet": Helmet(k); break;
                case "Head": Head(k); break;
                case "Neck": Neck(k); break;
                case "Torso": Torso(k); break;
                case "Pelvis": Pelvis(k); break;
                case "UpperArm": UpperArm(k); break;
                case "Forearm": Forearm(k); break;
                case "Thigh": Thigh(k); break;
                case "Shin": Shin(k); break;
                case "Boot": Boot(k); break;
                case "Backpack": Backpack(k); break;
                default: throw new System.ArgumentException($"pièce inconnue : {part}");
            }
            return k;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            string parent = path.Substring(0, cut);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(cut + 1));
        }

        // ---------- Casque ----------

        /// <summary>
        /// Casque enveloppant : bord juste au-dessus des yeux devant, qui descend devant les oreilles et couvre la nuque. Housse de tissu (Tenue),
        /// jonc du bord, rails, support frontal, coque des oreilles et jugulaire (Équipement). Origine aux yeux.
        /// </summary>
        static void Helmet(MeshKit k)
        {
            // Hauteur du bord selon l'angle : devant +2,2 cm, oreilles -4,5 cm, nuque -7,5 cm.
            float Rim(float a)
            {
                float front = Mathf.Sin(a); // 1 devant, -1 derrière
                return front > 0f ? Mathf.Lerp(-0.045f, 0.022f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((front - 0.25f) / 0.45f))) : Mathf.Lerp(-0.045f, -0.075f, -front);
            }
            Vector3 Shell(float u, float v, float grow)
            {
                float a = Angle(u), rim = Rim(a), t = v * 0.5f * Mathf.PI;
                const float top = 0.142f;
                float level = Mathf.Lerp(top, rim, 1f - Mathf.Cos(t));
                // Le crâne s'élargit jusqu'à mi-hauteur puis reste droit.
                float r = Mathf.Pow(Mathf.Sin(Mathf.Min(t * 1.18f, 0.5f * Mathf.PI)), 0.86f);
                float flare = 0.006f * Mathf.Pow(v, 6f);
                return new Vector3((0.112f + grow + flare) * r * Mathf.Cos(a), level + grow * Mathf.Cos(t), -0.072f + (0.134f + grow + flare) * r * Mathf.Sin(a));
            }
            Sheet(k, Outfit, 32, 14, 0.75f, 0.24f, (u, v) => Shell(u, v, 0.0012f * Wrinkle(v * 0.2f, Angle(u), 3f, 60f)));
            Sheet(k, Gear, 32, 6, 0.7f, 0.1f, (u, v) => Shell(u, 1f - 0.45f * v, -0.009f)); // intérieur
            Sheet(k, Gear, 32, 6, 0.75f, 0.03f, (u, v) =>                                       // jonc du bord
            {
                var p = Shell(u, 1f, 0f);
                float w = 2f * Mathf.PI * v, a = Angle(u);
                return p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.0045f * Mathf.Cos(w) - 0.003f) + Vector3.up * (0.0055f * Mathf.Sin(w));
            });
            k.Box(Gear, new Vector3(0f, 0.066f, 0.0585f), new Vector3(0.036f, 0.044f, 0.010f), 0.003f, Quaternion.Euler(-17f, 0f, 0f));
            k.Box(Gear, new Vector3(0f, 0.076f, 0.064f), new Vector3(0.022f, 0.016f, 0.010f), 0.002f, Quaternion.Euler(-17f, 0f, 0f));
            k.Box(Gear, new Vector3(0f, 0.045f, -0.209f), new Vector3(0.050f, 0.050f, 0.022f), 0.005f, Quaternion.Euler(14f, 0f, 0f)); // contrepoids
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Gear, new Vector3(s * 0.1155f, 0.012f, -0.075f), new Vector3(0.009f, 0.016f, 0.115f), 0.003f, Quaternion.Euler(4f, 0f, 0f));
                k.Box(Gear, new Vector3(s * 0.1185f, 0.012f, -0.040f), new Vector3(0.007f, 0.022f, 0.022f), 0.002f, Quaternion.Euler(4f, 0f, 0f));
                // Coque de protection de l'oreille, sous le bord.
                var cup = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.034f), new Vector2(0.012f, 0.033f), new Vector2(0.022f, 0.026f), new Vector2(0.025f, 0f) };
                k.At(new Vector3(s * 0.080f, -0.040f, -0.078f), Quaternion.Euler(0f, s * 90f, 0f), new Vector3(0.85f, 1.15f, 1f), () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, cup, 16, 40f));
                // Jugulaire : de la tempe au menton.
                Ribbon(k, Gear, 0.015f, 0.003f, new Vector3(s, 0f, 0.25f), new Vector3(s * 0.092f, -0.030f, -0.045f), new Vector3(s * 0.082f, -0.075f, -0.030f), new Vector3(s * 0.052f, -0.112f, -0.004f), new Vector3(0f, -0.124f, 0.012f));
            }
        }

        // ---------- Tête ----------

        /// <summary>
        /// Tête en cagoule, sculptée (front, orbites, nez, pommettes, mâchoire, nuque), avec des lunettes de protection enveloppantes. Pièce à part :
        /// le casque peut s'ôter (réglage « Casque »). Origine aux yeux, menton à y -0,12, sommet à +0,115.
        /// </summary>
        static void Head(MeshKit k)
        {
            Vector3 Face(float u, float v)
            {
                float a = Angle(u), y = 0.115f - 0.235f * (0.5f - 0.5f * Mathf.Cos(Mathf.PI * v));
                float h = (y + 0.0025f) / 0.1175f;                              // -1 menton, 1 sommet
                float round = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(h), 2.6f)), 0.5f);
                float jaw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-y - 0.01f) / 0.10f));
                float wide = 0.077f * (1f - 0.24f * jaw), deep = 0.097f * (1f - 0.10f * jaw);
                float x = wide * round * SPow(Mathf.Cos(a), 0.92f), z = -0.082f + 0.014f * jaw + deep * round * SPow(Mathf.Sin(a), 0.94f);
                float front = Mathf.Clamp01(Mathf.Sin(a));
                float Bump(float cx, float cy, float wx, float wy) => Mathf.Exp(-Sq((x - cx) / wx) - Sq((y - cy) / wy)) * front;
                z += 0.024f * Bump(0f, -0.034f, 0.011f, 0.017f) + 0.010f * Bump(0f, -0.012f, 0.009f, 0.020f);     // nez
                z += 0.006f * Bump(0f, 0.022f, 0.050f, 0.010f);                                                   // arcade
                z -= 0.011f * (Bump(0.031f, -0.002f, 0.017f, 0.012f) + Bump(-0.031f, -0.002f, 0.017f, 0.012f));   // orbites
                z += 0.006f * (Bump(0.040f, -0.030f, 0.016f, 0.012f) + Bump(-0.040f, -0.030f, 0.016f, 0.012f));   // pommettes
                z += 0.005f * Bump(0f, -0.068f, 0.022f, 0.010f) + 0.010f * Bump(0f, -0.104f, 0.020f, 0.014f);      // lèvres, menton
                float fold = 0.0016f * Wrinkle(y, a, 5f, 95f) * Mathf.Clamp01((-y - 0.045f) / 0.03f);
                return new Vector3(x * (1f + fold / 0.07f), y, z + fold * Mathf.Sin(a));
            }
            Sheet(k, Gear, 36, 26, 0.5f, 0.27f, Face);
            // Lunettes : masque galbé qui suit le visage, monture en relief autour de l'écran.
            Vector3 Mask(float u, float v, float grow)
            {
                float a = Mathf.Lerp(178f, 2f, u) * Mathf.Deg2Rad;
                float high = 0.026f - 0.010f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 3f);
                float nose = 0.014f * Mathf.Exp(-Sq(Mathf.Cos(a) / 0.16f));
                float y = Mathf.Lerp(0.006f + high + grow, 0.006f - high + nose - grow, v);
                return new Vector3((0.080f + grow * 0.5f) * SPow(Mathf.Cos(a), 0.9f), y, -0.070f + (0.096f + grow) * SPow(Mathf.Sin(a), 0.8f));
            }
            Sheet(k, Gear, 24, 4, 0.2f, 0.05f, (u, v) => Mask(1f - u, v, 0.003f), closed: false);
            for (int edge = 0; edge < 2; edge++)
            {
                int e = edge;
                Sheet(k, Gear, 24, 6, 0.2f, 0.03f, (u, v) =>
                {
                    float w = 2f * Mathf.PI * v;
                    var p = Mask(1f - u, e, 0.003f);
                    var side = new Vector3(p.x, 0f, p.z + 0.070f).normalized;
                    return p + side * (0.005f * Mathf.Cos(w)) + Vector3.up * (0.005f * Mathf.Sin(w));
                }, closed: false);
            }
            Sheet(k, Gear, 28, 4, 0.5f, 0.03f, (u, v) => // sangle des lunettes
            {
                float a = Mathf.Lerp(-182f, 2f, u) * Mathf.Deg2Rad, w = v * 2f - 1f;
                return new Vector3(0.0815f * Mathf.Cos(a), 0.008f - 0.011f * w, -0.079f + 0.101f * Mathf.Sin(a));
            }, closed: false);
        }

        /// <summary>
        /// Cou sous un tour de cou en tissu : origine au bas de la tête (<see cref="VRFPS.Core.BodyDims.RefNeckTopFromEyes"/>), le long de -y jusqu'à la base
        /// (0,10 plus bas, étiré par <see cref="VRFPS.Net.PlayerBody"/>), bas noyé dans le col, haut en dôme dans la tête.
        /// </summary>
        static void Neck(MeshKit k)
        {
            float bottom = -VRFPS.Core.BodyDims.RefNeckLength - 0.012f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.062f, 0.068f, 0.035f, 5);
            rs.Add(R(bottom * 0.45f, 0.068f, 0.073f));
            rs.Add(R(bottom * 0.8f, 0.080f, 0.081f));
            rs.Add(R(bottom, 0.082f, 0.083f));
            rs.Add(Pole(bottom));
            Cloth(k, rs, 24, 18, 1f, 0.0075f, 7f, 75f, Gear, bottom * 0.6f);
        }

        // ---------- Torse ----------

        /// <summary>
        /// Torse de la base du cou (y 0) à y −0,40 (et 3 cm de plus, rentrés dans le bassin) ; largeur 0,36, épaisseur 0,22,
        /// dos à z −0,11, devant à z +0,11. Gilet porte-plaque : panneau avant plat (z 0,11, x ±0,153 à plat entre y −0,058
        /// et −0,332 : le plastron du jeu s'y pose), panneau arrière, ceinture latérale, épaulettes rembourrées, col, poignée.
        /// Épaules aux points x ±0,19, y −0,04 : le haut du bras (calotte) y prend le relais.
        /// </summary>
        static void Torso(MeshKit k)
        {
            Cloth(k, new List<Ring>
            {
                Pole(0.030f, -0.012f),
                R(0.026f, 0.070f, 0.060f, -0.012f),     // trapèzes, sous le col
                R(0.006f, 0.120f, 0.076f, -0.010f),
                R(-0.016f, 0.168f, 0.090f, -0.004f),
                R(-0.040f, 0.186f, 0.098f),             // épaules
                R(-0.075f, 0.187f, 0.100f),
                R(-0.140f, 0.180f, 0.100f),
                R(-0.220f, 0.169f, 0.098f),
                R(-0.300f, 0.161f, 0.096f),
                R(-0.370f, 0.160f, 0.098f),
                R(-0.430f, 0.150f, 0.090f),             // rentré dans le bassin (haut du bassin à y −0,40)
                Pole(-0.430f),
            }, 36, 40, 0.72f, 0.006f, 1f, 42f, Outfit, -0.37f, -0.08f);

            // Col du gilet autour de la base du cou (anneau : dessus, paroi extérieure, dessous noyé, paroi intérieure).
            Loft(k, Gear, new[]
            {
                R(0.035f, 0.064f, 0.052f, -0.012f),
                R(0.035f, 0.076f, 0.064f, -0.012f),
                R(-0.020f, 0.092f, 0.078f, -0.010f),
                R(-0.020f, 0.070f, 0.058f, -0.012f),
                R(0.035f, 0.064f, 0.052f, -0.012f),
            }, 24, 1f);

            // Panneaux du porte-plaque : face avant plate à z +0,11, face arrière à z −0,11 ; ils s'enfoncent dans le tissu.
            k.Box(Gear, new Vector3(0f, -0.195f, 0.080f), new Vector3(0.322f, 0.290f, 0.060f), 0.008f);
            k.Box(Gear, new Vector3(0f, -0.200f, -0.080f), new Vector3(0.322f, 0.300f, 0.060f), 0.008f);
            // Ceinture latérale (relie les deux panneaux sous les bras) : jamais devant le plan z 0,11.
            for (int s = -1; s <= 1; s += 2)
                k.Box(Gear, new Vector3(s * 0.155f, -0.275f, 0f), new Vector3(0.040f, 0.130f, 0.190f), 0.008f);

            // Épaulettes rembourrées : bande qui passe sur l'épaule (section du torse à x 0,115) et plonge dans les panneaux.
            var path = new List<Vector2>
            {
                new Vector2(-0.096f, -0.068f), new Vector2(-0.096f, -0.040f), new Vector2(-0.088f, -0.015f),
                new Vector2(-0.072f, 0.002f), new Vector2(-0.050f, 0.008f), new Vector2(0f, 0.010f),
                new Vector2(0.050f, 0.008f), new Vector2(0.072f, 0.002f), new Vector2(0.088f, -0.015f),
                new Vector2(0.096f, -0.040f), new Vector2(0.096f, -0.068f),
            };
            var strap = Band(path, 0.014f);
            for (int s = -1; s <= 1; s += 2)
                k.At(new Vector3(s * 0.115f, 0f, 0f), Quaternion.Euler(0f, 0f, -s * 11f),
                    () => k.Extrude(Gear, strap, -0.030f, 0.030f, 0.004f));

            // Sangles de fixation cousues : dos et flancs (le devant reste plat pour le plastron du jeu).
            for (int row = 0; row < 6; row++)
            {
                k.Box(Gear, new Vector3(0f, -0.115f - row * 0.038f, -0.1112f), new Vector3(0.270f, 0.022f, 0.004f), 0.0012f);
                if (row < 3)
                    for (int s = -1; s <= 1; s += 2) k.Box(Gear, new Vector3(s * 0.1762f, -0.238f - row * 0.038f, 0f), new Vector3(0.004f, 0.022f, 0.170f), 0.0012f);
            }
            // Radio dans sa poche, au dos à gauche, et son antenne.
            k.Box(Gear, new Vector3(-0.105f, -0.175f, -0.126f), new Vector3(0.062f, 0.125f, 0.032f), 0.006f);
            k.Cylinder(Gear, new Vector3(-0.122f, -0.112f, -0.126f), Quaternion.Euler(-90f, 0f, 0f), 0.0035f, 0f, 0.17f, 0.001f, 8);
            // Poignée de traîne en haut du panneau arrière.
            k.Box(Gear, new Vector3(0f, -0.065f, -0.115f), new Vector3(0.080f, 0.020f, 0.012f), 0.004f);
        }

        // ---------- Bassin ----------

        /// <summary>Bassin du haut (y 0) à y −0,15 (fourche), largeur 0,34 ; hanches à x ±0,10, y −0,08. Ceinturon, boucle, deux poches.</summary>
        static void Pelvis(MeshKit k)
        {
            const float e = 0.75f;
            Cloth(k, new List<Ring>
            {
                Pole(0.030f, -0.004f),
                R(0.030f, 0.140f, 0.084f, -0.004f),     // rentré dans le torse
                R(0.000f, 0.160f, 0.098f),
                R(-0.050f, 0.174f, 0.108f, -0.004f),
                R(-0.100f, 0.180f, 0.112f, -0.008f),
                R(-0.140f, 0.166f, 0.106f, -0.006f),
                R(-0.170f, 0.110f, 0.086f),
                R(-0.182f, 0.050f, 0.055f),
                Pole(-0.186f),
            }, 36, 24, 0.85f, 0.006f, 11f, 48f, Outfit, -0.13f);

            // Ceinturon (anneau : dessus, face, dessous ; le bord intérieur est noyé dans le tissu).
            Loft(k, Gear, new[]
            {
                R(0.004f, 0.155f, 0.093f),
                R(0.004f, 0.176f, 0.111f),
                R(-0.046f, 0.178f, 0.113f),
                R(-0.046f, 0.164f, 0.101f),
            }, 24, e);
            k.Box(Gear, new Vector3(0f, -0.021f, 0.115f), new Vector3(0.060f, 0.042f, 0.012f), 0.003f); // boucle
            for (int s = -1; s <= 1; s += 2)                                                             // poches arrière
                k.Box(Gear, new Vector3(s * 0.120f, -0.030f, -0.111f), new Vector3(0.060f, 0.080f, 0.040f), 0.008f,
                    Quaternion.Euler(0f, -s * 40f, 0f));
        }

        // ---------- Bras ----------

        /// <summary>Bras de l'épaule (origine) au coude (y −0,30) ; calottes centrées sur les deux articulations ; brassard.</summary>
        static void UpperArm(MeshKit k)
        {
            const float L = 0.30f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.062f, 0.066f, 0.058f, 5);
            rs.Add(R(-0.060f, 0.063f, 0.067f));         // deltoïde
            rs.Add(R(-0.130f, 0.057f, 0.062f, 0.002f));
            rs.Add(R(-0.200f, 0.054f, 0.058f, 0.002f));
            rs.Add(R(-0.260f, 0.050f, 0.053f));
            CapBottom(rs, -L, 0.049f, 0.051f, 0.048f, 5);
            Cloth(k, rs, 22, 40, 1f, 0.0055f, 17f, 62f, Outfit, -L, -0.03f);
            k.Box(Outfit, new Vector3(0.062f, -0.105f, 0f), new Vector3(0.014f, 0.085f, 0.075f), 0.004f); // poche de manche
            k.Box(Outfit, new Vector3(0.066f, -0.072f, 0f), new Vector3(0.012f, 0.022f, 0.080f), 0.003f);
        }

        /// <summary>
        /// Avant-bras du coude (origine) au poignet (y −0,27), plus fin vers le poignet ; coudière à l'arrière du coude (−z),
        /// sangle ; manchette ouverte au poignet (rayon intérieur 0,034 sur 3,5 cm) où entre la manchette du gant.
        /// </summary>
        static void Forearm(MeshKit k)
        {
            const float L = 0.27f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.048f, 0.050f, 0.048f, 5);
            rs.Add(R(-0.050f, 0.051f, 0.051f));
            rs.Add(R(-0.110f, 0.048f, 0.047f));
            rs.Add(R(-0.170f, 0.042f, 0.041f));
            rs.Add(R(-0.222f, 0.039f, 0.038f));
            Cloth(k, rs, 22, 34, 1f, 0.005f, 23f, 70f, Outfit, -0.02f, -0.19f);
            // Manchette : épaulement, face, chanfrein, tranche, paroi intérieure, fond.
            rs = new List<Ring> { R(-0.214f, 0.034f, 0.033f), R(-0.216f, 0.0405f, 0.0395f) };
            rs.Add(R(-L + 0.003f, 0.040f, 0.039f));
            rs.Add(R(-L, 0.038f, 0.037f));
            rs.Add(R(-L, 0.034f, 0.034f));
            rs.Add(R(-0.235f, 0.034f, 0.034f));
            rs.Add(Pole(-0.235f));
            Loft(k, Outfit, rs, 16, 1f);

            // Coudière : palet bombé à l'arrière du coude, un peu sous l'articulation.
            var pad = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.036f), new Vector2(0.008f, 0.034f), new Vector2(0.016f, 0.024f), new Vector2(0.019f, 0f) };
            k.At(new Vector3(0f, -0.020f, -0.038f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.85f, 1.35f, 1f),
                () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, pad, 14, 40f));
            Strap(k, -0.066f, -0.084f, 0.0520f, 0.0515f, 22);
        }

        // ---------- Jambe ----------

        /// <summary>Cuisse de la hanche (origine) au genou (y −0,45) ; poches cargo des deux côtés ; genouillère et sa sangle.</summary>
        static void Thigh(MeshKit k)
        {
            const float L = 0.45f, e = 0.9f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.090f, 0.096f, 0.080f, 5);
            rs.Add(R(-0.070f, 0.092f, 0.098f));
            rs.Add(R(-0.180f, 0.084f, 0.090f, 0.004f));
            rs.Add(R(-0.300f, 0.073f, 0.078f, 0.004f));
            rs.Add(R(-0.390f, 0.064f, 0.067f));
            CapBottom(rs, -L, 0.062f, 0.065f, 0.060f, 5);
            Cloth(k, rs, 26, 50, 0.95f, 0.007f, 31f, 46f, Outfit, -L, -0.02f);

            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Outfit, new Vector3(s * 0.080f, -0.225f, 0.005f), new Vector3(0.034f, 0.140f, 0.110f), 0.005f);  // poche
                k.Box(Outfit, new Vector3(s * 0.085f, -0.160f, 0.005f), new Vector3(0.030f, 0.028f, 0.116f), 0.004f);  // rabat
            }

            // Genouillère : palet bombé devant le genou (à cheval sur l'articulation), sangle au-dessus.
            var pad = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.045f), new Vector2(0.010f, 0.043f), new Vector2(0.020f, 0.032f), new Vector2(0.025f, 0f) };
            k.At(new Vector3(0f, -0.455f, 0.050f), Quaternion.identity, new Vector3(1.05f, 1.45f, 1f),
                () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, pad, 16, 40f));
            Strap(k, -0.402f, -0.422f, 0.0655f, 0.0685f, 26, e);
        }

        /// <summary>Tibia du genou (origine) à la cheville (y −0,44), mollet à l'arrière ; sangle basse de la genouillère.</summary>
        static void Shin(MeshKit k)
        {
            const float L = 0.44f, e = 0.9f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.060f, 0.063f, 0.058f, 5);
            rs.Add(R(-0.060f, 0.061f, 0.066f, -0.006f));
            rs.Add(R(-0.130f, 0.062f, 0.069f, -0.012f)); // mollet
            rs.Add(R(-0.230f, 0.057f, 0.062f, -0.008f));
            rs.Add(R(-0.310f, 0.059f, 0.063f, -0.005f)); // le tissu retombe sur la botte
            rs.Add(R(-0.345f, 0.058f, 0.063f, -0.004f));
            rs.Add(R(-0.365f, 0.044f, 0.050f, -0.004f));
            rs.Add(R(-L, 0.033f, 0.035f));
            rs.Add(Pole(-L));
            Cloth(k, rs, 24, 48, 0.95f, 0.0065f, 41f, 52f, Outfit, -0.33f, -0.03f);
            Strap(k, -0.062f, -0.080f, 0.0625f, 0.0675f, 24, e, -0.006f);
        }

        /// <summary>
        /// Botte : origine à la cheville, pied vers +z (talon z −0,055, pointe z +0,218), semelle épaisse jusqu'à y −0,08 ;
        /// tige montante jusqu'à y +0,105 ; bas du pantalon (Tenue) blousé sur la tige.
        /// </summary>
        static void Boot(MeshKit k)
        {
            var upper = Fillet(3,
                new Vector3(-0.055f, -0.062f, 0.012f),   // talon, bas
                new Vector3(0.200f, -0.062f, 0.015f),    // pointe, bas
                new Vector3(0.212f, -0.040f, 0.020f),    // pointe, haut
                new Vector3(0.110f, -0.012f, 0.030f),    // cou-de-pied
                new Vector3(0.045f, 0.025f, 0.012f),     // devant de la cheville
                new Vector3(-0.050f, 0.025f, 0.012f));   // arrière de la cheville
            k.Extrude(Gear, upper, -0.046f, 0.046f, 0.010f);
            var sole = Fillet(2,
                new Vector3(-0.058f, -0.080f, 0.008f),
                new Vector3(0.212f, -0.080f, 0.012f),
                new Vector3(0.218f, -0.056f, 0.012f),
                new Vector3(-0.060f, -0.056f, 0.006f));
            k.Extrude(Gear, sole, -0.051f, 0.051f, 0.004f);
            // Languette lacée sur le cou-de-pied (pente de 30°).
            k.Box(Gear, new Vector3(0f, 0.009f, 0.079f), new Vector3(0.044f, 0.008f, 0.075f), 0.003f, Quaternion.Euler(30f, 0f, 0f));
            // Tige (cylindre vertical ovale).
            k.At(new Vector3(0f, 0f, -0.004f), Quaternion.Euler(-90f, 0f, 0f), new Vector3(1f, 1.12f, 1f),
                () => k.Cylinder(Gear, Vector3.zero, Quaternion.identity, 0.050f, -0.030f, 0.105f, 0.006f, 18));
            // Lacets croisés sur le cou-de-pied et la tige.
            for (int i = 0; i < 5; i++)
                k.Box(Gear, new Vector3(0f, 0.012f + i * 0.019f, 0.083f - i * 0.0085f), new Vector3(0.040f, 0.0045f, 0.006f), 0.0015f, Quaternion.Euler(0f, 0f, i % 2 == 0 ? 11f : -11f));
        }

        // ---------- Musette ----------

        /// <summary>
        /// Musette (sac fermé) : origine au point d'accroche sur le dos, corps de 0,22 × 0,15 × 0,084 vers −z, centré en
        /// hauteur sur l'origine ; rabat (Tenue) ; deux sangles à boucle et deux pattes d'accroche (Équipement).
        /// </summary>
        static void Backpack(MeshKit k)
        {
            k.Box(Outfit, new Vector3(0f, 0f, -0.042f), new Vector3(0.220f, 0.150f, 0.084f), 0.014f);
            var flap = Band(new List<Vector2>
            {
                new Vector2(-0.004f, 0.078f), new Vector2(-0.074f, 0.080f), new Vector2(-0.087f, 0.068f), new Vector2(-0.088f, 0.005f),
            }, 0.007f);
            k.Extrude(Outfit, flap, -0.113f, 0.113f, 0.003f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 0.060f;
                k.Box(Gear, new Vector3(x, 0.086f, -0.042f), new Vector3(0.022f, 0.004f, 0.072f), 0.0012f);   // sur le rabat
                k.Box(Gear, new Vector3(x, 0.040f, -0.0935f), new Vector3(0.022f, 0.070f, 0.004f), 0.0012f);  // devant du rabat
                k.Box(Gear, new Vector3(x, -0.035f, -0.0858f), new Vector3(0.022f, 0.070f, 0.004f), 0.0012f); // sur le corps
                k.Box(Gear, new Vector3(x, 0.004f, -0.0940f), new Vector3(0.030f, 0.022f, 0.006f), 0.0015f);  // boucle
                k.Box(Gear, new Vector3(s * 0.070f, 0.088f, -0.004f), new Vector3(0.030f, 0.040f, 0.008f), 0.002f); // patte d'accroche
            }
        }

        // ---------- Volumes balayés (sections en super-ellipse) ----------

        /// <summary>Section horizontale : centre (0, Y, Z), demi-axes Ax (x) et Az (z). Ax = Az = 0 : pôle (ferme la pièce).</summary>
        internal struct Ring
        {
            public float Y, Z, Ax, Az;
            public Ring(float y, float ax, float az, float z) { Y = y; Ax = ax; Az = az; Z = z; }
        }

        static Ring R(float y, float ax, float az, float z = 0f) => new Ring(y, ax, az, z);
        static Ring Pole(float y, float z = 0f) => new Ring(y, 0f, 0f, z);

        /// <summary>Calotte du haut : demi-ellipsoïde centrée en y0 (rayons ax, az, hauteur h), du pôle vers l'équateur.</summary>
        static void CapTop(List<Ring> rs, float y0, float ax, float az, float h, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = 0.5f * Mathf.PI * (1f - i / (float)steps);
                float c = i == steps ? 1f : Mathf.Cos(a);
                rs.Add(R(y0 + h * Mathf.Sin(a), ax * c, az * c));
            }
        }

        /// <summary>Calotte du bas : de l'équateur (en y0) vers le pôle.</summary>
        static void CapBottom(List<Ring> rs, float y0, float ax, float az, float h, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = 0.5f * Mathf.PI * i / steps;
                float c = i == steps ? 0f : Mathf.Cos(a);
                rs.Add(R(y0 - h * Mathf.Sin(a), ax * c, az * c));
            }
        }

        /// <summary>Sangle (Équipement) autour d'un membre entre y0 (haut) et y1 : 3 à 4 mm au-dessus du tissu, bord intérieur noyé.</summary>
        static void Strap(MeshKit k, float y0, float y1, float ax, float az, int nu, float e = 1f, float z = 0f)
        {
            Loft(k, Gear, new[]
            {
                R(y0, ax - 0.004f, az - 0.004f, z),
                R(y0, ax + 0.004f, az + 0.004f, z),
                R(y1, ax + 0.004f, az + 0.004f, z),
                R(y1, ax - 0.004f, az - 0.004f, z),
            }, nu, e);
        }

        static float Sq(float v) => v * v;
        static float Angle(float u) => -0.5f * Mathf.PI + 2f * Mathf.PI * u;

        /// <summary>Plis de tissu : crêtes fines et creux larges, qui tournent autour du membre sans se répéter (à peu près de -0,5 à 0,6).</summary>
        static float Wrinkle(float y, float a, float seed, float per)
        {
            float one = Mathf.Sin(per * y + 1.7f * Mathf.Sin(a + seed) + 0.9f * Mathf.Sin(2f * a - 1.3f * seed));
            float two = Mathf.Sin(per * 0.61f * y - 2.1f * Mathf.Sin(a - 0.7f * seed) + 0.6f * Mathf.Sin(3f * a + seed) + seed);
            float three = Mathf.Sin(per * 1.9f * y + 2.6f * Mathf.Sin(a + 2f * seed));
            return 0.6f * Sq(1f - Mathf.Abs(one)) + 0.45f * Sq(1f - Mathf.Abs(two)) + 0.12f * three - 0.35f;
        }

        /// <summary>Volume de tissu : les sections de <paramref name="rs"/>, lissées, plus des plis serrés près des hauteurs <paramref name="joints"/>.</summary>
        static void Cloth(MeshKit k, List<Ring> rs, int nu, int nv, float e, float fold, float seed, float per, int sub, params float[] joints)
        {
            var at = new float[rs.Count];
            for (int i = 1; i < rs.Count; i++)
                at[i] = at[i - 1] + Vector2.Distance(new Vector2(rs[i - 1].Y, Mathf.Max(rs[i - 1].Ax, rs[i - 1].Az)), new Vector2(rs[i].Y, Mathf.Max(rs[i].Ax, rs[i].Az)));
            float length = at[at.Length - 1], widest = 0f;
            foreach (var r in rs) widest = Mathf.Max(widest, r.Ax + r.Az);
            Ring Along(float v)
            {
                float d = Mathf.Clamp01(v) * length;
                int i = 0;
                while (i < rs.Count - 2 && at[i + 1] < d) i++;
                float t = at[i + 1] > at[i] ? (d - at[i]) / (at[i + 1] - at[i]) : 0f;
                return new Ring(Mathf.Lerp(rs[i].Y, rs[i + 1].Y, t), Mathf.Lerp(rs[i].Ax, rs[i + 1].Ax, t), Mathf.Lerp(rs[i].Az, rs[i + 1].Az, t), Mathf.Lerp(rs[i].Z, rs[i + 1].Z, t));
            }
            Sheet(k, sub, nu, nv, Mathf.PI * widest, length, (u, v) =>
            {
                Ring r = Along(v), up = Along(v - 0.02f), low = Along(v + 0.02f);
                if (v > 0f && v < 1f) r = new Ring(r.Y, (r.Ax * 2f + up.Ax + low.Ax) / 4f, (r.Az * 2f + up.Az + low.Az) / 4f, r.Z);
                float a = Angle(u), near = 0.4f;
                foreach (var j in joints) near += Mathf.Exp(-Sq((r.Y - j) / 0.07f));
                float size = widest > 0f ? Mathf.Clamp01(1.6f * (r.Ax + r.Az) / widest) : 0f;
                float grow = fold * Mathf.Min(near, 1.1f) * size * Wrinkle(r.Y, a, seed, per);
                return new Vector3((r.Ax + (r.Ax > 0f ? grow : 0f)) * SPow(Mathf.Cos(a), e), r.Y, r.Z + (r.Az + (r.Az > 0f ? grow : 0f)) * SPow(Mathf.Sin(a), e));
            });
        }

        /// <summary>
        /// Surface f(u, v), u autour (comme <see cref="Angle"/>) ou de gauche à droite, v du haut vers le bas ; normales mesurées sur la surface même.
        /// w et h : sa taille en mètres pour la texture.
        /// </summary>
        static void Sheet(MeshKit k, int sub, int nu, int nv, float w, float h, System.Func<float, float, Vector3> f, bool closed = true)
        {
            var id = new int[(nu + 1) * (nv + 1)];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv, d = 0.35f / nu, g = 0.35f / nv;
                    float at = Mathf.Clamp(v, 0.02f / nv, 1f - 0.02f / nv); // un pôle prend la normale d'à côté
                    float u0 = closed ? u - d : Mathf.Max(0f, u - d), u1 = closed ? u + d : Mathf.Min(1f, u + d);
                    var n = Vector3.Cross(f(u1, at) - f(u0, at), f(u, Mathf.Min(1f, at + g)) - f(u, Mathf.Max(0f, at - g)));
                    id[j * (nu + 1) + i] = k.V(f(closed && i == nu ? 0f : u, v), n.sqrMagnitude > 1e-20f ? n.normalized : v < 0.5f ? Vector3.up : Vector3.down, new Vector2(u * w, v * h));
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * (nu + 1) + i, b = a + nu + 1;
                    k.Quad(sub, id[a], id[a + 1], id[b + 1], id[b]);
                }
        }

        /// <summary>Sangle plate le long de points, tournée vers <paramref name="outward"/>.</summary>
        static void Ribbon(MeshKit k, int sub, float width, float thick, Vector3 outward, params Vector3[] path)
        {
            for (int i = 0; i + 1 < path.Length; i++)
            {
                var along = path[i + 1] - path[i];
                k.Box(sub, (path[i] + path[i + 1]) * 0.5f, new Vector3(width, thick, along.magnitude + thick), thick * 0.3f, Quaternion.LookRotation(along, outward));
            }
        }

        static float SPow(float v, float e) => v == 0f ? 0f : Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        /// <summary>Point u (sur nu) d'une section ; u = 0 au milieu du dos (couture côté −z).</summary>
        static Vector3 RP(Ring r, int u, int nu, float e)
        {
            float a = -0.5f * Mathf.PI + 2f * Mathf.PI * u / nu;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            if (Mathf.Abs(c) < 1e-6f) c = 0f;
            if (Mathf.Abs(s) < 1e-6f) s = 0f;
            return new Vector3(r.Ax * SPow(c, e), r.Y, r.Z + r.Az * SPow(s, e));
        }

        /// <summary>
        /// Surface balayée par une suite de sections (exposant e &lt; 1 : section plus carrée). Le profil se parcourt
        /// comme celui de MeshKit.Lathe : de haut en bas pour une paroi extérieure, vers l'extérieur sur un dessus, vers
        /// l'intérieur sur un dessous (et de bas en haut pour une paroi intérieure). Arêtes vives au-delà de smoothDeg.
        /// </summary>
        static void Loft(MeshKit k, int sub, IList<Ring> rs, int nu, float e, float smoothDeg = 50f)
        {
            float v = 0f;
            var ia = new int[nu + 1];
            var ib = new int[nu + 1];
            for (int j = 0; j < rs.Count - 1; j++)
            {
                var a = rs[j];
                var b = rs[j + 1];
                float len = Vector2.Distance(new Vector2(a.Y, Mathf.Max(a.Ax, a.Az)), new Vector2(b.Y, Mathf.Max(b.Ax, b.Az)));
                if (len < 1e-7f) continue;
                for (int u = 0; u <= nu; u++)
                {
                    float uv = u / (float)nu;
                    ia[u] = k.V(RP(a, u, nu, e), RingNormal(rs, j, j, u, nu, e, smoothDeg), new Vector2(uv * Mathf.PI * (a.Ax + a.Az), v));
                    ib[u] = k.V(RP(b, u, nu, e), RingNormal(rs, j, j + 1, u, nu, e, smoothDeg), new Vector2(uv * Mathf.PI * (b.Ax + b.Az), v + len));
                }
                for (int u = 0; u < nu; u++) k.Quad(sub, ia[u], ia[u + 1], ib[u + 1], ib[u]);
                v += len;
            }
        }

        /// <summary>Normale de la bande j au sommet u de la section i (i = j ou j + 1), lissée avec la bande voisine si l'angle est faible.</summary>
        static Vector3 RingNormal(IList<Ring> rs, int j, int i, int u, int nu, float e, float smoothDeg)
        {
            var n = StripNormal(rs, j, i, u, nu, e);
            int other = i == j ? j - 1 : j + 1;
            if (other < 0 || other >= rs.Count - 1) return n;
            var m = StripNormal(rs, other, i, u, nu, e);
            if (n == Vector3.zero) return m;
            if (m == Vector3.zero) return n;
            return Vector3.Angle(n, m) < smoothDeg ? (n + m).normalized : n;
        }

        static Vector3 StripNormal(IList<Ring> rs, int j, int i, int u, int nu, float e)
        {
            var d = RP(rs[j + 1], u, nu, e) - RP(rs[j], u, nu, e);
            if (d.sqrMagnitude < 1e-14f) return Vector3.zero;
            var t = RP(rs[i], u + 1, nu, e) - RP(rs[i], u - 1, nu, e);
            if (t.sqrMagnitude < 1e-12f)
            {
                int o = i == j ? j + 1 : j; // section réduite à un point : tangente prise sur l'autre section
                t = RP(rs[o], u + 1, nu, e) - RP(rs[o], u - 1, nu, e);
            }
            return Vector3.Cross(t, d).normalized;
        }
    }
}
