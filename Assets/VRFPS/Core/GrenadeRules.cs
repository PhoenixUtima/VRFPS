using System;
using UnityEngine;

namespace VRFPS.Core
{
    public enum GrenadeKind : byte { Frag, Smoke, Molotov, Flash, Impact }

    /// <summary>Grenade et fumigène : où ils se portent, comment ils partent, ce qu'ils font (calculs purs).</summary>
    public static class GrenadeRules
    {
        public const int Kinds = 5;
        /// <summary>Portées au plus, de chaque sorte ; au début d'une manche.</summary>
        public const int Most = 3, AtStart = 1;
        /// <summary>Distance de la main à la grenade portée, et à la goupille de celle que tient l'autre main (m).</summary>
        public const float Reach = 0.085f, PinReach = 0.075f;
        /// <summary>Rayon d'une grenade qui roule (m).</summary>
        public const float Radius = 0.035f;

        /// <summary>De la main qui s'ouvre au résultat (s).</summary>
        public static float Fuse(GrenadeKind kind) => kind == GrenadeKind.Frag ? 3.6f : kind == GrenadeKind.Smoke ? 1.8f : kind == GrenadeKind.Flash ? 2f : 10f; // la bouteille et celle à impact partent au premier choc, bien avant
        public static string Name(GrenadeKind kind) => kind == GrenadeKind.Frag ? "Grenade" : kind == GrenadeKind.Smoke ? "Fumigène" : kind == GrenadeKind.Molotov ? "Molotov" : kind == GrenadeKind.Flash ? "Grenade aveuglante" : "Grenade à impact";
        /// <summary>Part au premier choc, sans attendre sa mèche.</summary>
        public static bool OnContact(GrenadeKind kind) => kind == GrenadeKind.Molotov || kind == GrenadeKind.Impact;

        /// <summary>Sortes tenues par la même touche ou le même bouton : la grenade puis celle à impact ; le fumigène puis l'aveuglante.</summary>
        static GrenadeKind? Second(GrenadeKind first) => first == GrenadeKind.Frag ? GrenadeKind.Impact : first == GrenadeKind.Smoke ? GrenadeKind.Flash : (GrenadeKind?)null;

        /// <summary>Ce que sort un appui de plus sur cette touche ; null : rien de plus, celle en main se range.</summary>
        public static GrenadeKind? Next(GrenadeKind key, GrenadeKind? held, Func<GrenadeKind, int> left)
        {
            if (held != key && held != Second(key) && left(key) > 0) return key;
            return held != Second(key) && Second(key) is GrenadeKind other && left(other) > 0 ? other : (GrenadeKind?)null;
        }
        /// <summary>Au début d'une manche ; les autres se trouvent en ville.</summary>
        public static int Given(GrenadeKind kind) => kind <= GrenadeKind.Smoke ? AtStart : 0;

        /// <summary>Place sur le haut du plastron (repère du buste, origine aux yeux) : la grenade du côté de la main faible, celle qui ne tient pas l'arme ; le molotov au milieu ; celle à impact et l'aveuglante dessous.</summary>
        public static Vector3 Carried(GrenadeKind kind, bool leftHanded)
        {
            float x = kind == GrenadeKind.Frag || kind == GrenadeKind.Impact ? -0.115f : kind == GrenadeKind.Molotov ? 0f : 0.115f;
            return new Vector3(leftHanded ? -x : x, kind >= GrenadeKind.Flash ? -0.535f : -0.41f, 0.045f);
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
        /// <param name="power">Force de la charge : 1 pour une grenade.</param>
        public static float Damage(float distance, float open, float power = 1f)
        {
            distance /= power;
            return open <= 0f || distance >= Blast ? 0f : (distance <= Deadly ? 160f : 95f * (Blast - distance) / (Blast - Deadly)) * open * power;
        }

        /// <summary>Force de celle à impact : elle ne laisse pas le temps de fuir, mais tue de moins loin.</summary>
        public const float ImpactPower = 0.65f;

        // ---------- Aveuglante ----------

        /// <summary>Pleine force jusque-là, plus rien au-delà (m).</summary>
        public const float FlashNear = 4f, FlashFar = 17f;
        /// <summary>Écran blanc au plus fort (s), puis temps pour revoir (s). Les bots perdent leur cible tant de secondes.</summary>
        public const float WhiteFor = 1.3f, WhiteFades = 2.4f, BotBlind = 4f;

        /// <summary>Force de l'éclat dans des yeux à cette distance, qui regardent à tant de degrés de lui : 0 à 1.</summary>
        public static float Flash(float distance, float angle) =>
            Mathf.Clamp01(1f - Mathf.InverseLerp(FlashNear, FlashFar, distance)) * Mathf.Lerp(1f, distance < 2.5f ? 0.55f : 0.25f, Mathf.InverseLerp(50f, 110f, angle));

        /// <summary>Blanc de l'image tant de secondes après l'éclat : il monte une fois, tient, redescend. Au casque, plus doux et plus lent à venir.</summary>
        public static float White(float age, float force, bool headset)
        {
            if (age < 0f || force <= 0f) return 0f;
            float rise = headset ? 0.12f : 0.03f, hold = WhiteFor * force, fall = WhiteFades * Mathf.Lerp(0.4f, 1f, force);
            float k = age < rise ? age / rise : age < rise + hold ? 1f : 1f - (age - rise - hold) / fall;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k)) * Mathf.Clamp01(force * 1.6f) * (headset ? 0.7f : 1f);
        }

        // ---------- Oreilles ----------

        /// <summary>Oreilles qui sifflent : de tout près, et de plus loin pour l'aveuglante (m).</summary>
        public const float EarsBlast = 7f, EarsFlash = 11f, DeafMost = 6f;

        /// <summary>Force de l'assourdissement, 0 à 1. <paramref name="open"/> faux : un mur entre les deux.</summary>
        public static float Deafens(float distance, float reach, bool open) => Mathf.Clamp01(1f - distance / reach) * (open ? 1f : 0.45f);

        /// <summary>Ce qu'il en reste après tant de secondes.</summary>
        public static float DeafAt(float age, float force)
        {
            float last = Mathf.Lerp(1.5f, DeafMost, force);
            return age < 0f || age >= last ? 0f : force * Mathf.SmoothStep(1f, 0f, age / last);
        }

        /// <summary>Coupure des aigus de tout ce qu'on entend (Hz).</summary>
        public static float DeafCutoff(float deaf) => Mathf.Lerp(22000f, 550f, Mathf.Sqrt(Mathf.Clamp01(deaf)));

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
