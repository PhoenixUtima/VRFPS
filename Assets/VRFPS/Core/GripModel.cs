namespace VRFPS.Core
{
    public enum GrabResult { None, TookGrip, TookBarrel, HandoffGrip }
    public enum ReleaseResult { None, ReleasedBarrel, ReleasedGrip, ReturnedToInventory }

    /// <summary>
    /// Quelle main tient quelle pièce de l'arme. La prise se fait au contact réel :
    /// les distances sont celles de la paume à la surface de la zone (0 = contact ou dedans).
    /// </summary>
    public sealed class GripModel
    {
        public const float ContactTolerance = 0.03f;
        public const float TrackingLossSeconds = 0.5f;

        public HandSide? GripHand { get; private set; }
        public HandSide? BarrelHand { get; private set; }

        public bool IsHeld => GripHand.HasValue || BarrelHand.HasValue;
        public bool TwoHanded => GripHand.HasValue && BarrelHand.HasValue;
        public HandSide? FiringHand => GripHand;
        public HandSide? AmmoHoloHand => BarrelHand;

        public GripPart PartOf(HandSide hand) =>
            GripHand == hand ? GripPart.Grip : BarrelHand == hand ? GripPart.Barrel : GripPart.None;

        /// <summary>Arme sortie de l'inventaire : elle arrive par la poignée dans cette main.</summary>
        public void ForceGrip(HandSide hand)
        {
            Clear();
            GripHand = hand;
        }

        /// <summary>Arme ramassée par le canon : elle pend depuis cette main.</summary>
        public void ForceBarrel(HandSide hand)
        {
            Clear();
            BarrelHand = hand;
        }

        /// <summary>Remet un état reçu du réseau.</summary>
        public void Set(HandSide? gripHand, HandSide? barrelHand)
        {
            GripHand = gripHand;
            BarrelHand = barrelHand == gripHand ? null : barrelHand;
        }

        public GrabResult TryGrab(HandSide hand, float gripSurfaceDist, float barrelSurfaceDist)
        {
            if (!IsHeld || PartOf(hand) != GripPart.None) return GrabResult.None;

            bool gripOk = gripSurfaceDist <= ContactTolerance;
            bool barrelOk = barrelSurfaceDist <= ContactTolerance && !BarrelHand.HasValue;

            // À égalité, la pièce libre l'emporte sur la reprise de la poignée de l'autre main.
            bool takeGrip = gripOk && (!barrelOk || gripSurfaceDist < barrelSurfaceDist
                                       || (gripSurfaceDist == barrelSurfaceDist && !GripHand.HasValue));
            if (takeGrip)
            {
                bool handoff = GripHand.HasValue;
                GripHand = hand;
                return handoff ? GrabResult.HandoffGrip : GrabResult.TookGrip;
            }
            if (barrelOk)
            {
                BarrelHand = hand;
                return GrabResult.TookBarrel;
            }
            return GrabResult.None;
        }

        public ReleaseResult Release(HandSide hand)
        {
            if (GripHand == hand)
            {
                GripHand = null;
                if (BarrelHand.HasValue) return ReleaseResult.ReleasedGrip;
                Clear();
                return ReleaseResult.ReturnedToInventory;
            }
            if (BarrelHand == hand)
            {
                BarrelHand = null;
                if (GripHand.HasValue) return ReleaseResult.ReleasedBarrel;
                Clear();
                return ReleaseResult.ReturnedToInventory;
            }
            return ReleaseResult.None;
        }

        public ReleaseResult TrackingLost(HandSide hand) => Release(hand);

        public void Clear()
        {
            GripHand = null;
            BarrelHand = null;
        }
    }
}
