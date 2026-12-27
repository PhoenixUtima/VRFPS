using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une façon de casser la vitre de la caméra : image, point du premier et du second choc (part de l'image, bas à gauche), étendue du premier.</summary>
    public readonly struct GlassBreak
    {
        public readonly string Name;
        public readonly Vector2 First, Second;
        /// <summary>Jusqu'où le premier choc fend la vitre, en part de la largeur.</summary>
        public readonly float Reach;
        /// <summary>L'objectif sort de son logement au second choc.</summary>
        public readonly bool Loose;
        /// <summary>Morceaux au sol devant la caméra, et leur taille au plus (m).</summary>
        public readonly int Shards;
        public readonly float Size;

        public GlassBreak(string name, Vector2 first, Vector2 second, float reach, int shards = 60, float size = 0.017f, bool loose = false) =>
            (Name, First, Second, Reach, Shards, Size, Loose) = (name, first, second, reach, shards, size, loose);
    }

    /// <summary>
    /// La caméra portée de celui qui tombe : elle tombe avec lui, sa vitre se fend au premier choc et casse au second, puis plus de signal (calculs purs).
    /// Une casse de plus : ses deux images (tools/casses/faire.py) et une ligne ici.
    /// </summary>
    public static class BreakRules
    {
        /// <summary>Durées (s) : chute, rebond entre les deux chocs, fissures qui courent, repos au sol avant la perte du signal.</summary>
        public const float Fall = 0.7f, Rebound = 0.36f, Spread = 0.1f, Rest = 1.1f;
        /// <summary>Le signal lâche juste avant la fin (s).</summary>
        public const float Lost = 0.3f;
        public const float FirstHit = Fall, SecondHit = Fall + Rebound, Whole = SecondHit + Rest;
        /// <summary>Hauteur de la caméra couchée (m), et son inclinaison (degrés) : l'horizon presque debout, le sol à gauche.</summary>
        public const float Lies = 0.11f, Roll = 84f, Up = 7f;

        static Vector2 At(float x, float y) => new Vector2(x / 1600f, 1f - y / 900f);

        public static readonly GlassBreak[] All =
        {
            new GlassBreak("impact", At(1090, 330), At(1090, 330), 0.27f),
            new GlassBreak("coin", At(60, 800), At(60, 800), 0.47f),
            new GlassBreak("toile", At(1010, 400), At(1010, 400), 0.27f, 45),
            new GlassBreak("tombee", At(700, 470), At(700, 470), 0.27f, 80, 0.022f),
            new GlassBreak("double", At(1130, 270), At(460, 610), 0.39f),
            new GlassBreak("felure", At(640, -30), At(640, -30), 0.40f, 45),
            new GlassBreak("miettes", At(860, 430), At(860, 430), 0.19f, 170, 0.0055f),
            new GlassBreak("deboite", At(1640, 330), At(1640, 330), 0.39f, 40, 0.017f, true),
        };

        /// <summary>Au hasard, jamais deux fois la même de suite.</summary>
        /// <param name="last">La précédente ; −1 : aucune.</param>
        /// <param name="dice">0 à 1.</param>
        public static int Next(int last, float dice)
        {
            bool any = last < 0 || last >= All.Length;
            int count = any ? All.Length : All.Length - 1, n = Mathf.Min(count - 1, (int)(Mathf.Clamp01(dice) * count));
            return !any && n >= last ? n + 1 : n;
        }

        /// <summary>Jusqu'où vont les fissures (part de la largeur) après le premier choc ; 0 : vitre intacte.</summary>
        public static float FirstFront(in GlassBreak b, float t) => t < FirstHit ? 0f : 0.02f + b.Reach * Mathf.Clamp01((t - FirstHit + 0.012f) / Spread);
        /// <summary>Et après le second : toute la vitre.</summary>
        public static float SecondFront(float t) => t < SecondHit ? 0f : 0.05f + 2f * Mathf.Clamp01((t - SecondHit + 0.012f) / Spread);

        /// <summary>Avancement de la chute, 0 à 1 : hauteur, puis bascule sur le côté.</summary>
        public static float Drop(float t) => Mathf.Pow(Mathf.Clamp01(t / Fall), 2.1f);
        public static float Tilt(float t) => Mathf.Pow(Mathf.Clamp01(t / Fall), 1.7f);

        /// <summary>Rebond entre les deux chocs : 0 au sol, 1 au plus haut.</summary>
        public static float Bounce(float t)
        {
            float k = (t - FirstHit) / Rebound;
            return k <= 0f || k >= 1f ? 0f : 4f * k * (1f - k);
        }

        /// <summary>Tremblement qui suit chaque choc, −1 à 1.</summary>
        public static float Ring(float t)
        {
            if (t < FirstHit) return 0f;
            return t < SecondHit ? 0.5f * Mathf.Exp(-(t - FirstHit) * 16f) * Mathf.Cos((t - FirstHit) * 60f) : Mathf.Exp(-(t - SecondHit) * 9f) * Mathf.Cos((t - SecondHit) * 40f);
        }
    }
}
