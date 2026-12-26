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
        public const float LockedDeg = 15f;
        /// <summary>Levée du levier à partir de laquelle le verrou peut reculer (tolérance : 45° sur 60°).</summary>
        public const float BoltLiftOk = 45f;
        /// <summary>Distance paume - levier pour l'attraper.</summary>
        public const float GrabReach = 0.03f;

        /// <summary>
        /// Arme dont l'action se manœuvre à la main (glissière du pistolet, levier d'armement du fusil d'assaut, pompe,
        /// verrou) : l'insertion d'un chargeur ne chambre pas (choix utilisateur 2026-12-08). Toutes depuis E10.
        /// </summary>
        public static bool ByHand(WeaponId id) => true;

        /// <summary>
        /// Arme à arrêtoir de culasse (pistolet, fusil d'assaut) : B bloque la culasse tirée, ou libère la culasse
        /// bloquée (choix utilisateur 2026-12-09). Pompe et verrou n'en ont pas.
        /// </summary>
        public static bool HasBoltCatch(WeaponId id) => !CyclesByHand(id);

        /// <summary>
        /// Arme à manœuvrer après chaque tir (fusil à pompe, verrou du fusil de précision) : le tir laisse la douille
        /// dans la chambre, sans reprendre de cartouche ; le verrou (ou la pompe) ne reste jamais bloqué ouvert.
        /// </summary>
        public static bool CyclesByHand(WeaponId id) => id == WeaponId.Shotgun || id == WeaponId.Sniper;

        /// <summary>Arme à verrou (levier à lever avant de tirer en arrière) : <see cref="ActionRule.LiftDeg"/> &gt; 0.</summary>
        public static bool BoltAction(WeaponId id) => For(id).LiftDeg > 0f;

        /// <summary>Recul de la main du canon ignoré avant que la pompe ne bouge (visée à deux mains : pas de tremblement).</summary>
        public const float PumpDeadZone = 0.01f;

        public static ActionRule For(WeaponId id) => id.Family() switch
        {
            WeaponId.Pistol => new ActionRule(0.040f, 0.045f),
            WeaponId.Rifle => new ActionRule(0.040f, 0.070f),
            WeaponId.Smg => new ActionRule(0.040f, 0.065f),
            WeaponId.Shotgun => new ActionRule(0.060f, 0.085f),
            _ => new ActionRule(0.060f, 0.090f, 60f),
        };
    }

    public enum ActionEvent : byte { None, Opened, Closed, Lifted, Locked }
}
