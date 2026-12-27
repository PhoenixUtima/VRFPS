using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Forme de la poignée d'une arme longue : de l'apparence, rien d'autre. Écrite dans la peinture enregistrée : ajouter à la fin.</summary>
    public enum GripShape : byte { Own, Straight, Raked, Fingers }

    /// <summary>
    /// Les autres poignées se tirent de celle d'origine (tools/blender/armes.py, pistol_grip) en déplaçant ses points : elles gardent sa matière
    /// cuite et sa peinture. Repère de l'arme : y vers le haut, z vers la bouche.
    /// </summary>
    public static class GripShapes
    {
        public const int Count = 4;
        static readonly string[] Names = { "d'origine", "droite", "inclinee", "repose-doigts" }; // afficheur à segments : sans accent
        public static string Name(GripShape s) => Names[(int)s];

        /// <summary>La mitraillette loge son chargeur dans la poignée, le pistolet aussi.</summary>
        public static bool Fits(WeaponId w) => w == WeaponId.Rifle || w == WeaponId.Carbine || w == WeaponId.Dmr || w == WeaponId.Shotgun || w == WeaponId.Sniper;
        /// <summary>Un garde-main fixe, assez long pour elle devant la main : la petite poignée s'y serre. Celui de la carabine est trop court.</summary>
        public static bool FitsFore(WeaponId w) => w == WeaponId.Rifle || w == WeaponId.Dmr;

        /// <summary>Haut et bas de ce qui bouge (m) ; au-dessus, la carcasse.</summary>
        public const float Top = 0.004f, Bottom = -0.074f;
        const float Lean = 0.19f, Rake = -0.15f, Soft = 0.012f;
        /// <summary>Creux des doigts : un par doigt sous le pontet, à ce pas, profonds d'autant (m).</summary>
        const float Pitch = 0.0185f, FirstBump = -0.0085f, Deep = 0.0019f;

        static float Front(float y) => y > -0.026f ? Mathf.Lerp(0.0118f, 0.0165f, Mathf.InverseLerp(-0.018f, 0.006f, y)) : Mathf.LerpUnclamped(0.0062f, -0.0075f, (-0.026f - y) / 0.038f);
        static float Back(float y) => Mathf.LerpUnclamped(-0.0240f, -0.0462f, -y / 0.060f);

        /// <summary>Ce point est à la poignée.</summary>
        public static bool Holds(Vector3 v) => v.y < Top && v.y > Bottom && Mathf.Abs(v.x) < 0.019f && v.z < Front(v.y) + 0.0035f && v.z > Back(v.y) - 0.008f;

        public static Vector3 Move(Vector3 v, GripShape shape)
        {
            if (shape == GripShape.Own || !Holds(v)) return v;
            float down = Top - v.y;
            if (shape != GripShape.Fingers)
            {
                // Le haut reste raccordé à la carcasse, puis la pente change.
                float along = down < Soft ? down * down / (2f * Soft) : down - Soft * 0.5f;
                v.z += along * (shape == GripShape.Straight ? Lean : Rake);
                return v;
            }
            float front = Front(v.y), middle = (front + Back(v.y)) * 0.5f, near = Mathf.Clamp01((v.z - middle) / (front - middle));
            float fade = Mathf.Clamp01(down / 0.008f) * Mathf.Clamp01((v.y + 0.0665f) / 0.006f);
            float wave = Mathf.Cos((v.y - FirstBump) * 2f * Mathf.PI / Pitch);
            v.z += (wave * Deep + 0.0004f) * near * near * fade;
            v.x *= 1f + wave * 0.030f * near * fade; // la bosse déborde un peu sur les flancs
            return v;
        }

        /// <summary>Le maillage de cette forme : d'abord des triangles assez fins sur la poignée, puis les points déplacés, normales comprises.</summary>
        public static void Reshape(List<Vector3> at, List<Vector3> normals, List<Vector2> uv, List<int> triangles, GripShape shape)
        {
            float most = shape == GripShape.Fingers ? 0.0040f : 0.010f; // en hauteur : c'est le seul sens où la forme change vite
            for (int pass = 0; pass < 6 && Split(at, normals, uv, triangles, most); pass++) { }
            for (int i = 0; i < at.Count; i++)
            {
                var p = at[i];
                if (!Holds(p)) continue;
                var n = normals[i].normalized;
                var side = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var other = Vector3.Cross(n, side);
                const float h = 0.0002f;
                var a = Move(p + side * h, shape) - Move(p - side * h, shape);
                var b = Move(p + other * h, shape) - Move(p - other * h, shape);
                var turned = Vector3.Cross(a, b).normalized;
                if (a.magnitude < 4f * h && b.magnitude < 4f * h && Vector3.Dot(turned, n) > 0.5f) normals[i] = turned;
                at[i] = Move(p, shape);
            }
        }

        /// <summary>Coupe en deux les arêtes trop longues de la poignée, des deux côtés à la fois : pas de fente.</summary>
        static bool Split(List<Vector3> at, List<Vector3> normals, List<Vector2> uv, List<int> triangles, float most)
        {
            var cut = new Dictionary<(int, int), int>();
            int Half(int a, int b)
            {
                Vector3 pa = at[a], pb = at[b];
                if (!Holds((pa + pb) * 0.5f) || Mathf.Abs(pa.y - pb.y) <= most) return -1;
                var key = a < b ? (a, b) : (b, a);
                if (cut.TryGetValue(key, out int m)) return m;
                m = at.Count;
                at.Add((pa + pb) * 0.5f);
                normals.Add((normals[a] + normals[b]).normalized);
                uv.Add((uv[a] + uv[b]) * 0.5f);
                return cut[key] = m;
            }
            var made = new List<int>(triangles.Count);
            void Add(int a, int b, int c) { made.Add(a); made.Add(b); made.Add(c); }
            for (int t = 0; t < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                int ab = Half(a, b), bc = Half(b, c), ca = Half(c, a);
                // Tourner pour que les arêtes coupées viennent en premier.
                for (int turn = 0; turn < 2 && !(ab >= 0 && (bc >= 0 || ca < 0)) && (ab >= 0 || bc >= 0 || ca >= 0); turn++)
                    (a, b, c, ab, bc, ca) = (b, c, a, bc, ca, ab);
                if (ab < 0) Add(a, b, c);
                else if (bc < 0) { Add(a, ab, c); Add(ab, b, c); }
                else if (ca < 0) { Add(ab, b, bc); Add(a, ab, bc); Add(a, bc, c); }
                else { Add(a, ab, ca); Add(ab, b, bc); Add(ca, bc, c); Add(ab, bc, ca); }
            }
            triangles.Clear();
            triangles.AddRange(made);
            return cut.Count > 0;
        }
    }
}
