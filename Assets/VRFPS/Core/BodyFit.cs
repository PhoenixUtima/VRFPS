using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Réglages du corps d'un joueur (page Joueur du menu), en mètres : main forte, place et sensibilité du plastron et
    /// de l'étui du pistolet. Partagés en réseau (les autres voient le plastron et l'étui au bon endroit).
    /// </summary>
    public readonly struct BodyFit
    {
        public bool LeftHanded { get; }
        /// <summary>Décalage du plastron dans le repère du corps (y : plus haut, z : plus loin devant).</summary>
        public Vector3 ChestOffset { get; }
        /// <summary>Distance de prise d'une poche (m).</summary>
        public float PouchReach { get; }
        /// <summary>Étui de cuisse plus haut (m, négatif = plus bas).</summary>
        public float ThighRaise { get; }
        /// <summary>Écart de l'étui de cuisse à l'axe du corps (m).</summary>
        public float ThighSide { get; }
        /// <summary>Distance de prise et de rangement de l'étui de cuisse (m).</summary>
        public float ThighReach { get; }

        BodyFit(bool left, Vector3 chest, float pouchReach, float thighRaise, float thighSide, float thighReach)
        {
            LeftHanded = left;
            ChestOffset = chest;
            PouchReach = pouchReach;
            ThighRaise = thighRaise;
            ThighSide = thighSide;
            ThighReach = thighReach;
        }

        public static BodyFit From(SessionValues v) => new BodyFit(
            v.Get(SettingId.LeftHanded) != 0,
            new Vector3(0f, SessionRules.OffsetMeters(SettingId.ChestHeight, v.Get(SettingId.ChestHeight)),
                SessionRules.OffsetMeters(SettingId.ChestDistance, v.Get(SettingId.ChestDistance))),
            SessionRules.Meters(SettingId.ChestReach, v.Get(SettingId.ChestReach)),
            SessionRules.OffsetMeters(SettingId.ThighHeight, v.Get(SettingId.ThighHeight)),
            SessionRules.Meters(SettingId.ThighSide, v.Get(SettingId.ThighSide)),
            SessionRules.Meters(SettingId.ThighReach, v.Get(SettingId.ThighReach)));

        /// <summary>Réglages d'origine (droitier, plastron et étui à leur place de base).</summary>
        public static BodyFit Default { get; } = From(SessionValues.Defaults);
    }
}
