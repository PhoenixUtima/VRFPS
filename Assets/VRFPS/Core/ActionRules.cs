namespace VRFPS.Core
{
    /// <summary>Constantes d'un geste de manœuvre (mètres, degrés).</summary>
    public readonly struct ActionRule
    {
        /// <summary>Course à atteindre pour ouvrir (éjecter).</summary>
        public readonly float Threshold;
        /// <summary>Course maximale de la pièce.</summary>
        public readonly float MaxTravel;
        /// <summary>Angle de levée du verrou (0 = pas de levée).</summary>
        public readonly float LiftDeg;

        public ActionRule(float threshold, float maxTravel, float liftDeg = 0f)
        {
            Threshold = threshold;
            MaxTravel = maxTravel;
            LiftDeg = liftDeg;
        }
    }

    /// <summary>Gestes de manœuvre par arme : culasse, levier d'armement, pompe, verrou. Réglables au casque.</summary>
    public static class ActionRules
    {
        /// <summary>Sous cette course, la pièce est revenue en place.</summary>
        public const float HomeEpsilon = 0.005f;
        /// <summary>Sous cet angle, le verrou est rabaissé (fermé).</summary>
        public const float LockedDeg = 10f;
        /// <summary>Distance paume - levier pour l'attraper.</summary>
        public const float GrabReach = 0.03f;

        /// <summary>
        /// Arme dont l'action se manœuvre à la main (culasse du pistolet, pompe du fusil à pompe) : l'insertion d'un
        /// chargeur ne chambre pas (choix utilisateur 2026-12-08) ; les autres gardent le chambrage provisoire d'E4.
        /// </summary>
        public static bool ByHand(WeaponId id) => id == WeaponId.Pistol || id == WeaponId.Shotgun;

        /// <summary>
        /// Arme à manœuvrer après chaque tir (fusil à pompe ; le verrou s'y ajoutera en E9) : le tir laisse la douille
        /// dans la chambre, sans reprendre de cartouche.
        /// </summary>
        public static bool CyclesByHand(WeaponId id) => id == WeaponId.Shotgun;

        /// <summary>Recul de la main du canon ignoré avant que la pompe ne bouge (visée à deux mains : pas de tremblement).</summary>
        public const float PumpDeadZone = 0.01f;

        public static ActionRule For(WeaponId id) => id switch
        {
            WeaponId.Pistol => new ActionRule(0.040f, 0.045f),
            WeaponId.Rifle => new ActionRule(0.040f, 0.070f),
            WeaponId.Shotgun => new ActionRule(0.060f, 0.085f),
            _ => new ActionRule(0.070f, 0.090f, 60f),
        };
    }

    public enum ActionEvent : byte { None, Opened, Closed }
}
