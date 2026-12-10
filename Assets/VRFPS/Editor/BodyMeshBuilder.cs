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
        /// Casque à rebord : coque (intérieur, rebord, extérieur en une révolution), centre de la tête 0,07 derrière et
        /// 0,03 au-dessus des yeux ; bord à 2 cm au-dessus des yeux. Bandeau de tissu, support frontal, rails latéraux.
        /// </summary>
        static void Helmet(MeshKit k)
        {
            var shell = new List<Vector2>
            {
                new Vector2(0.104f, 0f),        // intérieur, du sommet vers le bord
                new Vector2(0.098f, 0.034f),
                new Vector2(0.082f, 0.066f),
                new Vector2(0.055f, 0.090f),
                new Vector2(0.020f, 0.100f),
                new Vector2(0.000f, 0.101f),
                new Vector2(-0.006f, 0.104f),   // dessous du rebord
                new Vector2(-0.009f, 0.122f),
                new Vector2(-0.004f, 0.126f),   // tranche du rebord
                new Vector2(0.004f, 0.114f),    // dessus du rebord, puis extérieur jusqu'au sommet
                new Vector2(0.030f, 0.113f),
                new Vector2(0.062f, 0.100f),
                new Vector2(0.090f, 0.075f),
                new Vector2(0.108f, 0.042f),
                new Vector2(0.116f, 0f),
            };
            // Axe de révolution vertical (local +Z → +Y), ovale : plus long d'avant en arrière.
            const float baseY = 0.02f, cz = -0.07f, sx = 0.92f, sz = 1.08f;
            k.At(new Vector3(0f, baseY, cz), Quaternion.Euler(-90f, 0f, 0f), new Vector3(sx, sz, 1f),
                () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, shell, 20, 40f));

            // Bandeau de tissu autour du dôme (entre h 0,034 et 0,054 au-dessus du bord).
            float rLo = 0.1114f, rHi = 0.1033f;
            Loft(k, Outfit, new[]
            {
                R(baseY + 0.054f, (rHi - 0.004f) * sx, (rHi - 0.004f) * sz, cz),
                R(baseY + 0.054f, (rHi + 0.003f) * sx, (rHi + 0.003f) * sz, cz),
                R(baseY + 0.034f, (rLo + 0.003f) * sx, (rLo + 0.003f) * sz, cz),
                R(baseY + 0.034f, (rLo - 0.004f) * sx, (rLo - 0.004f) * sz, cz),
            }, 20, 1f);

            // Support frontal (vision nocturne) et rails latéraux.
            k.Box(Gear, new Vector3(0f, 0.068f, 0.047f), new Vector3(0.045f, 0.035f, 0.012f), 0.003f, Quaternion.Euler(-20f, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
                k.Box(Gear, new Vector3(s * 0.101f, 0.052f, -0.065f), new Vector3(0.010f, 0.016f, 0.09f), 0.003f,
                    Quaternion.Euler(0f, 0f, -s * 8f));
        }

        // ---------- Tête ----------

        /// <summary>
        /// Tête en cagoule sous le casque (sinon le casque flotte au-dessus du col chez les autres), pièce à part pour que
        /// le casque puisse s'ôter (réglage « Casque ») : ellipsoïde de révolution du menton (y −0,12) au sommet (y +0,11),
        /// centre 0,07 derrière les yeux, bandeau de lunettes devant les yeux. Origine aux yeux. Le cou est une pièce à part.
        /// </summary>
        static void Head(MeshKit k)
        {
            const float cz = -0.07f;
            var head = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI * i / 10f; // du menton (bas) au sommet
                head.Add(new Vector2(-0.005f - 0.115f * Mathf.Cos(a), 0.085f * Mathf.Sin(a)));
            }
            k.At(new Vector3(0f, 0f, cz), Quaternion.Euler(-90f, 0f, 0f), new Vector3(0.88f, 1.08f, 1f),
                () => k.Lathe(Outfit, Vector3.zero, Quaternion.identity, head, 18, 60f));
            k.Box(Gear, new Vector3(0f, 0.004f, cz + 0.088f), new Vector3(0.13f, 0.032f, 0.022f), 0.006f);
        }

        /// <summary>
        /// Cou : origine au bas de la tête (<see cref="VRFPS.Core.BodyDims.RefNeckTopFromEyes"/>), le long de −y jusqu'à la base du cou
        /// (0,10 plus bas, étiré par <see cref="VRFPS.Net.PlayerBody"/>), bas noyé dans le col, haut en dôme dans la tête : penché, il ne dépasse pas sous le menton.
        /// </summary>
        static void Neck(MeshKit k)
        {
            const float r = 0.050f, dome = 0.035f;
            float bottom = -VRFPS.Core.BodyDims.RefNeckLength - 0.012f;
            var neck = new List<Vector2> { new Vector2(bottom, 0f), new Vector2(bottom, r) };
            for (int i = 0; i <= 5; i++)
            {
                float a = Mathf.PI * 0.5f * i / 5f;
                neck.Add(new Vector2(dome * Mathf.Sin(a), r * Mathf.Cos(a)));
            }
            k.Lathe(Outfit, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), neck, 14, 60f);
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
            Loft(k, Outfit, new[]
            {
                Pole(0.006f, -0.010f),
                R(0.006f, 0.100f, 0.065f, -0.010f),     // dessus des épaules, presque plat
                R(-0.004f, 0.150f, 0.085f, -0.006f),
                R(-0.018f, 0.172f, 0.096f, -0.002f),
                R(-0.040f, 0.180f, 0.100f),             // largeur 0,36 à hauteur des épaules
                R(-0.075f, 0.178f, 0.100f),
                R(-0.140f, 0.174f, 0.100f),
                R(-0.220f, 0.164f, 0.097f),
                R(-0.300f, 0.155f, 0.094f),
                R(-0.370f, 0.150f, 0.092f),
                R(-0.430f, 0.140f, 0.085f),             // rentré dans le bassin (haut du bassin à y −0,40)
                Pole(-0.430f),
            }, 24, 0.6f);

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

            // Poignée de traîne en haut du panneau arrière.
            k.Box(Gear, new Vector3(0f, -0.065f, -0.115f), new Vector3(0.080f, 0.020f, 0.012f), 0.004f);
        }

        // ---------- Bassin ----------

        /// <summary>Bassin du haut (y 0) à y −0,15 (fourche), largeur 0,34 ; hanches à x ±0,10, y −0,08. Ceinturon, boucle, deux poches.</summary>
        static void Pelvis(MeshKit k)
        {
            const float e = 0.75f;
            Loft(k, Outfit, new[]
            {
                Pole(0.030f, -0.004f),
                R(0.030f, 0.140f, 0.084f, -0.004f),     // rentré dans le torse
                R(0.000f, 0.158f, 0.096f),
                R(-0.050f, 0.168f, 0.102f),
                R(-0.100f, 0.166f, 0.100f),
                R(-0.135f, 0.145f, 0.092f),
                R(-0.155f, 0.095f, 0.075f),
                R(-0.165f, 0.040f, 0.050f),
                Pole(-0.168f),
            }, 24, e);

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
            CapTop(rs, 0f, 0.050f, 0.050f, 0.045f, 4);
            rs.Add(R(-0.060f, 0.049f, 0.047f));
            rs.Add(R(-0.150f, 0.045f, 0.043f));
            rs.Add(R(-0.240f, 0.041f, 0.040f));
            CapBottom(rs, -L, 0.040f, 0.040f, 0.040f, 4);
            Loft(k, Outfit, rs, 16, 1f);
            Strap(k, -0.088f, -0.106f, 0.0475f, 0.0455f, 16); // brassard
        }

        /// <summary>
        /// Avant-bras du coude (origine) au poignet (y −0,27), plus fin vers le poignet ; coudière à l'arrière du coude (−z),
        /// sangle ; manchette ouverte au poignet (rayon intérieur 0,034 sur 3,5 cm) où entre la manchette du gant.
        /// </summary>
        static void Forearm(MeshKit k)
        {
            const float L = 0.27f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.040f, 0.040f, 0.040f, 4);
            rs.Add(R(-0.050f, 0.042f, 0.040f));
            rs.Add(R(-0.110f, 0.039f, 0.037f));
            rs.Add(R(-0.180f, 0.033f, 0.031f));
            rs.Add(R(-0.215f, 0.031f, 0.030f));
            // Manchette : épaulement, face, chanfrein, tranche, paroi intérieure, fond.
            rs.Add(R(-0.222f, 0.040f, 0.039f));
            rs.Add(R(-L + 0.003f, 0.040f, 0.039f));
            rs.Add(R(-L, 0.038f, 0.037f));
            rs.Add(R(-L, 0.034f, 0.034f));
            rs.Add(R(-0.235f, 0.034f, 0.034f));
            rs.Add(Pole(-0.235f));
            Loft(k, Outfit, rs, 16, 1f);

            // Coudière : palet bombé à l'arrière du coude, un peu sous l'articulation.
            var pad = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.036f), new Vector2(0.008f, 0.034f), new Vector2(0.016f, 0.024f), new Vector2(0.019f, 0f) };
            k.At(new Vector3(0f, -0.020f, -0.028f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.85f, 1.35f, 1f),
                () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, pad, 14, 40f));
            Strap(k, -0.068f, -0.082f, 0.0405f, 0.0385f, 16);
        }

        // ---------- Jambe ----------

        /// <summary>Cuisse de la hanche (origine) au genou (y −0,45) ; poches cargo des deux côtés ; genouillère et sa sangle.</summary>
        static void Thigh(MeshKit k)
        {
            const float L = 0.45f, e = 0.9f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.078f, 0.080f, 0.070f, 4);
            rs.Add(R(-0.080f, 0.079f, 0.081f));
            rs.Add(R(-0.200f, 0.070f, 0.072f, 0.003f));
            rs.Add(R(-0.320f, 0.060f, 0.062f));
            rs.Add(R(-0.400f, 0.053f, 0.055f));
            rs.Add(R(-L, 0.052f, 0.054f));
            CapBottom(rs, -L, 0.052f, 0.054f, 0.052f, 4);
            Loft(k, Outfit, rs, 18, e);

            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Outfit, new Vector3(s * 0.060f, -0.220f, 0.005f), new Vector3(0.030f, 0.120f, 0.090f), 0.005f);  // poche
                k.Box(Outfit, new Vector3(s * 0.064f, -0.163f, 0.005f), new Vector3(0.026f, 0.022f, 0.096f), 0.004f);  // rabat
            }

            // Genouillère : palet bombé devant le genou (à cheval sur l'articulation), sangle au-dessus.
            var pad = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.045f), new Vector2(0.010f, 0.043f), new Vector2(0.020f, 0.032f), new Vector2(0.025f, 0f) };
            k.At(new Vector3(0f, -0.455f, 0.038f), Quaternion.identity, new Vector3(0.9f, 1.3f, 1f),
                () => k.Lathe(Gear, Vector3.zero, Quaternion.identity, pad, 16, 40f));
            Strap(k, -0.405f, -0.420f, 0.054f, 0.056f, 18, e);
        }

        /// <summary>Tibia du genou (origine) à la cheville (y −0,44), mollet à l'arrière ; sangle basse de la genouillère.</summary>
        static void Shin(MeshKit k)
        {
            const float L = 0.44f, e = 0.9f;
            var rs = new List<Ring>();
            CapTop(rs, 0f, 0.050f, 0.052f, 0.050f, 4);
            rs.Add(R(-0.060f, 0.050f, 0.054f, -0.006f));
            rs.Add(R(-0.130f, 0.049f, 0.055f, -0.010f));
            rs.Add(R(-0.240f, 0.043f, 0.046f, -0.006f));
            rs.Add(R(-0.340f, 0.036f, 0.038f, -0.002f));
            rs.Add(R(-0.420f, 0.033f, 0.035f));
            rs.Add(R(-L, 0.033f, 0.035f));
            rs.Add(Pole(-L));
            Loft(k, Outfit, rs, 16, e);
            Strap(k, -0.062f, -0.076f, 0.050f, 0.054f, 16, e, -0.006f);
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
            // Bas du pantalon blousé sur la tige.
            Loft(k, Outfit, new[]
            {
                R(0.140f, 0.040f, 0.042f, -0.002f),
                R(0.110f, 0.057f, 0.063f, -0.004f),
                R(0.085f, 0.055f, 0.061f, -0.004f),
                R(0.080f, 0.045f, 0.050f, -0.004f),
            }, 18, 1f);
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
