using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Fx
{
    public enum CasingKind : byte { Pistol, Rifle, Shell, Sniper }
    public enum ImpactKind : byte { Sparks, Dirt }

    /// <summary>
    /// Éjection d'une douille, en repère local de l'arme : origine = poignée, +Z = bouche, +Y = dessus, +X = droite.
    /// </summary>
    public readonly struct EjectionSpec
    {
        /// <summary>Fenêtre d'éjection (m).</summary>
        public readonly Vector3 Port;
        /// <summary>Vitesse moyenne (m/s) et écart aléatoire ± par axe.</summary>
        public readonly Vector3 Velocity, Jitter;
        /// <summary>Culbute moyenne (rad/s) autour de l'axe vertical de l'arme.</summary>
        public readonly float Spin;
        public readonly CasingKind Kind;

        public EjectionSpec(Vector3 port, Vector3 velocity, Vector3 jitter, float spin, CasingKind kind)
        { Port = port; Velocity = velocity; Jitter = jitter; Spin = spin; Kind = kind; }
    }

    /// <summary>Forme de l'éclair, lumière et fumée à la bouche du canon.</summary>
    public readonly struct MuzzleProfile
    {
        /// <summary>Diamètre de l'étoile vue de face (m).</summary>
        public readonly float FlashSize;
        /// <summary>Pétales du cône (quads croisés) : longueur, largeur (m), ouverture (°), nombre.</summary>
        public readonly float PetalLength, PetalWidth, ConeAngle;
        public readonly int PetalCount;
        /// <summary>Jets latéraux du frein de bouche.</summary>
        public readonly bool SideJets;
        public readonly float LightIntensity, LightRange;
        public readonly int SmokePuffs;
        public readonly float SmokeSize;

        public MuzzleProfile(float flashSize, float petalLength, float petalWidth, float coneAngle, int petalCount, bool sideJets,
            float lightIntensity, float lightRange, int smokePuffs, float smokeSize)
        {
            FlashSize = flashSize; PetalLength = petalLength; PetalWidth = petalWidth; ConeAngle = coneAngle; PetalCount = petalCount;
            SideJets = sideJets; LightIntensity = lightIntensity; LightRange = lightRange; SmokePuffs = smokePuffs; SmokeSize = smokeSize;
        }
    }

    /// <summary>Recette d'un impact (une balle ou un plomb) : nombres de particules, éclat, marque.</summary>
    public readonly struct ImpactRecipe
    {
        public readonly ImpactKind Kind;
        public readonly int Sparks, Chips, Dust, Clods;
        /// <summary>Taille de l'éclat lumineux (m, acier), de la marque (m), durée de vie de la marque (s).</summary>
        public readonly float GlowSize, MarkSize, MarkLife;

        public ImpactRecipe(ImpactKind kind, int sparks, int chips, int dust, int clods, float glowSize, float markSize, float markLife)
        { Kind = kind; Sparks = sparks; Chips = chips; Dust = dust; Clods = clods; GlowSize = glowSize; MarkSize = markSize; MarkLife = markLife; }
    }

    /// <summary>Règles pures des effets (testées sans scène).</summary>
    public static class FxRules
    {
        // ---------- Plafonds et durées ----------
        public const int MaxCasings = 120;
        /// <summary>Durée au sol avant disparition (s) ; réglable plus tard dans le menu (rester / disparaître / durée).</summary>
        public const float CasingLife = 45f;
        /// <summary>Portée paume → douille pour l'attraper avec la gâchette latérale (m).</summary>
        public const float CasingGrabReach = 0.07f;
        /// <summary>
        /// Douille tenue, dans le repère de prise de la main (centre du poing, +Y côté pouce, +Z vers l'avant) : elle
        /// dépasse du poing côté pouce, debout (son axe Z suit le +Y de la main). À régler au casque.
        /// </summary>
        public static readonly Pose HeldCasingPose = new Pose(new Vector3(0f, 0.03f, 0.006f), Quaternion.Euler(-90f, 0f, 0f));
        public const int MaxMarks = 48;
        public const int FlashesPerWeapon = 4;
        /// <summary>Tintements signalés par douille (les rebonds suivants sont silencieux).</summary>
        public const int MaxBounceEvents = 3;
        /// <summary>Vitesse de choc minimale pour un tintement (une douille qui roule ne tinte pas).</summary>
        public const float MinBounceSpeed = 0.4f;
        public const float LightSeconds = 0.05f;
        /// <summary>L'éclair et la fumée suivent l'arme pendant ce temps, puis restent dans le monde.</summary>
        public const float FlashFollowSeconds = 0.06f;
        /// <summary>Après ce temps, l'éclair (pétales, étoile, lumière) est fini et retourne au pool.</summary>
        public const float FlashSeconds = 0.1f;
        public const float MaxDistanceScale = 5f;

        // ---------- Douilles ----------

        /// <summary>
        /// Fenêtres d'éjection calées sur les maillages de WeaponPrefabBuilder (flanc droit de la carcasse, juste à
        /// l'extérieur). Le fusil de précision éjecte au tir (simplification) ; le fusil à pompe au pompage (E8).
        /// </summary>
        /// <summary>Douille éjectée au tir : non pour une arme à manœuvrer après chaque tir (douille gardée en chambre).</summary>
        public static bool EjectsOnShot(WeaponId id) => !ActionRules.CyclesByHand(id);

        public static EjectionSpec Ejection(WeaponId id) => id.Family() switch
        {
            WeaponId.Pistol => new EjectionSpec(new Vector3(0.015f, 0.061f, 0.032f), new Vector3(1.8f, 1.6f, -0.3f),
                new Vector3(0.5f, 0.5f, 0.25f), 18f, CasingKind.Pistol),
            WeaponId.Rifle => new EjectionSpec(new Vector3(0.015f, 0.0765f, 0.03f), new Vector3(2.6f, 1.0f, -0.4f),
                new Vector3(0.6f, 0.4f, 0.3f), 25f, CasingKind.Rifle),
            WeaponId.Smg => new EjectionSpec(new Vector3(0.015f, 0.0765f, 0.03f), new Vector3(2.2f, 1.2f, -0.2f),
                new Vector3(0.6f, 0.4f, 0.3f), 22f, CasingKind.Pistol),
            WeaponId.Shotgun => new EjectionSpec(new Vector3(0.017f, 0.071f, 0.04f), new Vector3(1.6f, 0.9f, -0.2f),
                new Vector3(0.4f, 0.3f, 0.2f), 12f, CasingKind.Shell),
            _ => new EjectionSpec(new Vector3(0.016f, 0.079f, 0.025f), new Vector3(1.2f, 0.8f, -0.3f),
                new Vector3(0.3f, 0.3f, 0.15f), 10f, CasingKind.Sniper),
        };

        /// <summary>Vitesse locale tirée au hasard : r ∈ [0, 1] par axe (0 = minimum, 1 = maximum).</summary>
        public static Vector3 EjectVelocity(in EjectionSpec e, float rx, float ry, float rz) =>
            e.Velocity + new Vector3(e.Jitter.x * (2f * rx - 1f), e.Jitter.y * (2f * ry - 1f), e.Jitter.z * (2f * rz - 1f));

        /// <summary>Longueur et rayon (m) : 9 mm, 5,56, 12/70, 7,62×51.</summary>
        public static (float length, float radius) CasingSize(CasingKind kind) => kind switch
        {
            CasingKind.Pistol => (0.019f, 0.0049f),
            CasingKind.Rifle => (0.045f, 0.0048f),
            CasingKind.Shell => (0.070f, 0.0104f),
            _ => (0.051f, 0.006f),
        };

        /// <summary>Cartouche entière (balle comprise, E11) : longueur et rayon (m).</summary>
        public static (float length, float radius) RoundSize(CasingKind kind) => kind switch
        {
            CasingKind.Pistol => (0.0297f, 0.0049f),
            CasingKind.Rifle => (0.0574f, 0.0048f),
            CasingKind.Shell => (0.070f, 0.0104f),
            _ => (0.0711f, 0.006f),
        };

        public static bool CountsAsBounce(int bouncesSoFar, float impactSpeed) =>
            bouncesSoFar < MaxBounceEvents && impactSpeed >= MinBounceSpeed;

        // ---------- Bouche du canon ----------

        public static MuzzleProfile Muzzle(WeaponId id) => id.Family() switch
        {
            //                                     étoile  pétale  larg.  cône  nb  jets   lum.  portée fumée taille
            WeaponId.Pistol => new MuzzleProfile(0.07f, 0.07f, 0.035f, 7f, 3, false, 1.6f, 2.5f, 2, 0.045f),
            WeaponId.Rifle => new MuzzleProfile(0.10f, 0.15f, 0.05f, 8f, 4, false, 2.5f, 3.5f, 3, 0.055f),
            WeaponId.Smg => new MuzzleProfile(0.08f, 0.09f, 0.04f, 8f, 3, false, 1.8f, 2.8f, 2, 0.045f),
            WeaponId.Shotgun => new MuzzleProfile(0.14f, 0.17f, 0.08f, 24f, 7, false, 3.5f, 4.5f, 4, 0.075f),
            _ => new MuzzleProfile(0.13f, 0.17f, 0.06f, 5f, 4, true, 4.0f, 5.0f, 4, 0.075f),
        };

        /// <summary>Intensité relative de la lumière de bouche : 1 au tir, décroissance rapide, 0 après LightSeconds.</summary>
        public static float LightFactor(float age)
        {
            if (age >= LightSeconds) return 0f;
            float k = 1f - Mathf.Max(0f, age) / LightSeconds;
            return k * k;
        }

        // ---------- Impacts ----------

        public static ImpactRecipe Impact(WeaponId id, ImpactSurface surface)
        {
            if (surface == ImpactSurface.Steel)
                return id.Family() switch
                {
                    WeaponId.Pistol or WeaponId.Smg => new ImpactRecipe(ImpactKind.Sparks, 8, 3, 0, 0, 0.10f, 0.018f, 9f),
                    WeaponId.Rifle => new ImpactRecipe(ImpactKind.Sparks, 12, 4, 0, 0, 0.13f, 0.024f, 9f),
                    WeaponId.Shotgun => new ImpactRecipe(ImpactKind.Sparks, 3, 1, 0, 0, 0.07f, 0.011f, 9f),
                    _ => new ImpactRecipe(ImpactKind.Sparks, 18, 6, 0, 0, 0.18f, 0.030f, 9f),
                };
            if (surface == ImpactSurface.Body) // petite bouffée de poussière sur le tissu, sans marque
                return new ImpactRecipe(ImpactKind.Dirt, 0, 0, id == WeaponId.Shotgun ? 1 : 3, 0, 0f, 0f, 0f);
            if (surface == ImpactSurface.Wood) // éclats d'une porte ; pas de marque : elle resterait en l'air quand le battant tourne
                return new ImpactRecipe(ImpactKind.Dirt, 0, 0, id == WeaponId.Shotgun ? 1 : 3, id == WeaponId.Shotgun ? 2 : 6, 0f, 0f, 0f);
            return id.Family() switch
            {
                WeaponId.Pistol or WeaponId.Smg => new ImpactRecipe(ImpactKind.Dirt, 0, 0, 5, 4, 0f, 0.06f, 8f),
                WeaponId.Rifle => new ImpactRecipe(ImpactKind.Dirt, 0, 0, 6, 5, 0f, 0.07f, 8f),
                WeaponId.Shotgun => new ImpactRecipe(ImpactKind.Dirt, 0, 0, 2, 1, 0f, 0.035f, 8f),
                _ => new ImpactRecipe(ImpactKind.Dirt, 0, 0, 8, 7, 0f, 0.09f, 8f),
            };
        }

        /// <summary>
        /// Grossissement des particules d'impact avec la distance au tireur : une étincelle de 1 cm à 50 m ferait
        /// moins d'un pixel. 1 jusqu'à 12 m, puis proportionnel, plafonné.
        /// </summary>
        public static float DistanceScale(float distance) => Mathf.Clamp(distance / 12f, 1f, MaxDistanceScale);

        // ---------- Marques ----------

        /// <summary>Opacité d'une marque : pleine pendant la première moitié de sa vie, puis s'efface en douceur.</summary>
        public static float MarkAlpha(float age, float life)
        {
            if (age >= life) return 0f;
            float fadeStart = life * 0.5f;
            if (age <= fadeStart) return 1f;
            float t = (age - fadeStart) / (life - fadeStart);
            return 1f - t * t * (3f - 2f * t);
        }

        public static bool MarkExpired(float age, float life) => age >= life;

        /// <summary>
        /// Parent d'une marque : l'objet touché, ou son premier ancêtre d'échelle uniforme (sinon la marque, tournée
        /// au hasard, serait cisaillée). Null = rester dans le monde.
        /// </summary>
        public static Transform MarkAnchor(Transform hit)
        {
            for (var t = hit; t; t = t.parent)
                if (IsUniform(t.lossyScale)) return t;
            return null;
        }

        static bool IsUniform(Vector3 s)
        {
            float x = Mathf.Abs(s.x), y = Mathf.Abs(s.y), z = Mathf.Abs(s.z);
            float max = Mathf.Max(x, Mathf.Max(y, z)), min = Mathf.Min(x, Mathf.Min(y, z));
            return min > 1e-6f && max / min < 1.02f;
        }
    }
}
