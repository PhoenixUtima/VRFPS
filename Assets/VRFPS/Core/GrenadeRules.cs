using System;
using UnityEngine;

namespace VRFPS.Core
{
    public enum GrenadeKind : byte { Frag, Smoke, Molotov }

    /// <summary>Grenade et fumigène : où ils se portent, comment ils partent, ce qu'ils font (calculs purs).</summary>
    public static class GrenadeRules
    {
        public const int Kinds = 3;
        /// <summary>Portées au plus, de chaque sorte ; au début d'une manche.</summary>
        public const int Most = 3, AtStart = 1;
        /// <summary>Distance de la main à la grenade portée, et à la goupille de celle que tient l'autre main (m).</summary>
        public const float Reach = 0.085f, PinReach = 0.075f;
        /// <summary>Rayon d'une grenade qui roule (m).</summary>
        public const float Radius = 0.035f;

        /// <summary>De la main qui s'ouvre au résultat (s).</summary>
        public static float Fuse(GrenadeKind kind) => kind == GrenadeKind.Frag ? 3.6f : kind == GrenadeKind.Smoke ? 1.8f : 10f; // la bouteille casse au premier choc, bien avant
        public static string Name(GrenadeKind kind) => kind == GrenadeKind.Frag ? "Grenade" : kind == GrenadeKind.Smoke ? "Fumigène" : "Molotov";
        /// <summary>Au début d'une manche ; un molotov se trouve en ville.</summary>
        public static int Given(GrenadeKind kind) => kind == GrenadeKind.Molotov ? 0 : AtStart;

        /// <summary>Place sur le haut du plastron (repère du buste, origine aux yeux) : la grenade du côté de la main faible, celle qui ne tient pas l'arme ; le molotov au milieu.</summary>
        public static Vector3 Carried(GrenadeKind kind, bool leftHanded)
        {
            float x = kind == GrenadeKind.Frag ? -0.115f : kind == GrenadeKind.Smoke ? 0.115f : 0f;
            return new Vector3(leftHanded ? -x : x, -0.41f, 0.045f);
        }

        // ---------- Lancer ----------

        /// <summary>À l'écran : vitesse du lancer (m/s), et de combien il part au-dessus du regard (degrés).</summary>
        public const float ScreenThrow = 14f, ScreenLift = 14f;
        /// <summary>Au casque, le bras d'un joueur va moins vite que celui d'un lanceur : vitesse de la main multipliée, et la plus grande (m/s).</summary>
        public const float HandBoost = 2.1f, Fastest = 17f;

        /// <summary>Le plus vite, course du lanceur comprise (m/s).</summary>
        public const float Swiftest = 24f;

        /// <summary>Au casque : la main (dans la ville) porte déjà la course du corps ; seul le geste du bras est amplifié.</summary>
        public static Vector3 HandThrow(Vector3 palm, Vector3 body) => WithBody(Vector3.ClampMagnitude((palm - body) * HandBoost, Fastest), body);
        /// <summary>Ce qu'on lance garde la vitesse du lanceur : plus loin en courant, plus court en reculant, dévié de côté.</summary>
        public static Vector3 WithBody(Vector3 arm, Vector3 body) => Vector3.ClampMagnitude(arm + body, Swiftest);

        // ---------- Explosion ----------

        /// <summary>Mortelle jusque-là, sans effet au-delà (m) ; portes et vitres cèdent, meubles renversés (m).</summary>
        public const float Deadly = 2.8f, Blast = 10f, DoorBlast = 3.2f, GlassBlast = 7f, FurnitureBlast = 3f;

        /// <param name="open">Part du corps que rien ne cache, 0 à 1.</param>
        public static float Damage(float distance, float open) =>
            open <= 0f || distance >= Blast ? 0f : (distance <= Deadly ? 160f : 95f * (Blast - distance) / (Blast - Deadly)) * open;

        // ---------- Molotov ----------

        /// <summary>Rayon de la flaque de feu (m), et sa durée au sec (s).</summary>
        public const float FireRadius = 2.5f, FireLasts = 8f;

        // ---------- Fumée ----------

        public const float CloudRadius = 4.2f, CloudGrows = 3f, CloudLasts = 17f, CloudFades = 4f, CloudHeight = 1.3f;
        /// <summary>Épaisseur de fumée qui cache quelqu'un (m).</summary>
        public const float Hides = 1.3f;

        /// <summary>Rayon du nuage tant de secondes après son départ (m) ; 0 : dissipé.</summary>
        public static float CloudAt(float age)
        {
            if (age <= 0f || age >= CloudLasts + CloudFades) return 0f;
            float grown = CloudRadius * Mathf.Sqrt(Mathf.Clamp01(age / CloudGrows));
            return age <= CloudLasts ? grown : grown * (1f - (age - CloudLasts) / CloudFades);
        }

        /// <summary>Longueur du regard, d'un point à l'autre, prise dans une boule de fumée (m).</summary>
        public static float Through(Vector3 from, Vector3 to, Vector3 middle, float radius)
        {
            var way = to - from;
            float length = way.magnitude;
            if (length < 1e-4f || radius <= 0f) return 0f;
            way /= length;
            float along = Vector3.Dot(middle - from, way);
            float off = (middle - from).sqrMagnitude - along * along, half = radius * radius - off;
            if (half <= 0f) return 0f;
            half = Mathf.Sqrt(half);
            return Mathf.Max(0f, Mathf.Min(length, along + half) - Mathf.Max(0f, along - half));
        }
    }

    /// <summary>Grenade en l'air : tombe, rebondit, roule, s'arrête. Le même calcul sur chaque machine, à pas fixes.</summary>
    public struct GrenadeFlight
    {
        public const float Step = 1f / 90f;
        const float Bounce = 0.34f, Slide = 0.68f, Still = 0.45f;

        public Vector3 At, Speed;
        public bool Resting;
        /// <summary>Vitesse du dernier choc (m/s), à remettre à zéro une fois entendu.</summary>
        public float Hit;

        /// <param name="cast">Premier obstacle d'une boule depuis un point, dans une direction : sa distance et sa normale.</param>
        public void Move(Func<Vector3, Vector3, float, (float distance, Vector3 normal)?> cast)
        {
            if (Resting) return;
            Speed += Vector3.down * (9.81f * Step);
            float left = Speed.magnitude * Step;
            for (int i = 0; i < 3 && left > 1e-5f; i++)
            {
                var way = Speed.normalized;
                if (!(cast(At, way, left + 0.002f) is (float distance, Vector3 normal))) { At += way * left; return; }
                float gone = Mathf.Clamp(distance - 0.002f, 0f, left);
                At += way * gone;
                left -= gone;
                float into = Vector3.Dot(Speed, normal);
                if (into >= 0f) return;
                Hit = Mathf.Max(Hit, -into);
                var along = Speed - normal * into;
                Speed = along * (into < -0.6f ? Slide : 0.97f) - normal * (into < -0.6f ? into * Bounce : 0f);
                left *= 0.5f;
                if (normal.y > 0.7f && Speed.magnitude < Still) { Resting = true; Speed = Vector3.zero; return; }
            }
        }
    }
}
