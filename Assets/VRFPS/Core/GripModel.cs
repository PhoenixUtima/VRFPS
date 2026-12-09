using UnityEngine;

namespace VRFPS.Core
{
    public enum GrabResult { None, TookGrip, TookBarrel, HandoffGrip, TookFree }
    public enum ReleaseResult { None, ReleasedBarrel, ReleasedGrip, ReturnedToInventory, ReleasedFree }

    /// <summary>
    /// Quelle main tient quelle pièce de l'arme. La prise se fait au contact réel :
    /// les distances sont celles de la paume à la surface de la zone (0 = contact ou dedans).
    /// Une main tient la poignée (elle tire) ; l'autre, la main de soutien, tient soit le canon (zone du garde-main),
    /// soit l'arme n'importe où ailleurs (prise libre, à l'endroit attrapé). Sans main sur la poignée, les deux mains
    /// peuvent tenir le canon et ailleurs (crosse) à la fois (choix utilisateur 2026-12-09) : la prise libre porte.
    /// L'ancre est la pose de l'arme dans le repère de prise de la main de soutien : elle porte l'arme quand
    /// personne ne tient la poignée, et donne le point d'appui de la visée à deux mains en prise libre.
    /// </summary>
    public sealed class GripModel
    {
        public const float ContactTolerance = 0.03f;
        public const float TrackingLossSeconds = 0.5f;

        public HandSide? GripHand { get; private set; }
        public HandSide? BarrelHand { get; private set; }
        public HandSide? FreeHand { get; private set; }
        /// <summary>Main de soutien qui porte : la prise libre, sinon le canon.</summary>
        public HandSide? SupportHand => FreeHand ?? BarrelHand;
        /// <summary>Pose de l'arme dans le repère de prise de la main de soutien (prise libre, ou canon qui porte seul).</summary>
        public Pose? Anchor { get; private set; }

        public bool IsHeld => GripHand.HasValue || SupportHand.HasValue;
        public bool TwoHanded => GripHand.HasValue && BarrelHand.HasValue;
        public HandSide? FiringHand => GripHand;
        public HandSide? AmmoHoloHand => BarrelHand;

        public GripPart PartOf(HandSide hand) =>
            GripHand == hand ? GripPart.Grip : BarrelHand == hand ? GripPart.Barrel : FreeHand == hand ? GripPart.Free : GripPart.None;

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

        /// <summary>Arme ramassée ailleurs : tenue à l'endroit attrapé (ancre = pose de l'arme dans le repère de prise).</summary>
        public void ForceFree(HandSide hand, Pose anchor)
        {
            Clear();
            FreeHand = hand;
            Anchor = anchor;
        }

        /// <summary>Remet un état reçu du réseau.</summary>
        public void Set(HandSide? gripHand, HandSide? barrelHand) => Set(gripHand, barrelHand, null, null);

        public void Set(HandSide? gripHand, HandSide? barrelHand, HandSide? freeHand, Pose? anchor)
        {
            Clear();
            GripHand = gripHand;
            if (barrelHand.HasValue && barrelHand != gripHand) BarrelHand = barrelHand;
            if (freeHand.HasValue && freeHand != gripHand && freeHand != BarrelHand) FreeHand = freeHand;
            if (BarrelHand.HasValue || FreeHand.HasValue) Anchor = anchor;
        }

        public GrabResult TryGrab(HandSide hand, float gripSurfaceDist, float barrelSurfaceDist) =>
            TryGrab(hand, gripSurfaceDist, barrelSurfaceDist, float.PositiveInfinity, Pose.identity);

        /// <summary>
        /// La main presse la gâchette latérale. Poignée, puis canon, puis n'importe où sur l'arme
        /// (<paramref name="bodySurfaceDist"/>) avec l'ancre <paramref name="anchor"/> calculée au moment de la prise.
        /// </summary>
        public GrabResult TryGrab(HandSide hand, float gripSurfaceDist, float barrelSurfaceDist, float bodySurfaceDist, Pose anchor)
        {
            if (!IsHeld || PartOf(hand) != GripPart.None) return GrabResult.None;

            // Une seule autre main tient déjà une pièce (deux mains) : la poignée se reprend toujours, le canon et la
            // prise libre seulement s'ils sont libres.
            bool gripOk = gripSurfaceDist <= ContactTolerance;
            bool barrelOk = barrelSurfaceDist <= ContactTolerance && !BarrelHand.HasValue;

            // À égalité, la pièce libre l'emporte sur la reprise de la poignée de l'autre main.
            bool takeGrip = gripOk && (!barrelOk || gripSurfaceDist < barrelSurfaceDist
                                       || (gripSurfaceDist == barrelSurfaceDist && !GripHand.HasValue));
            if (takeGrip)
            {
                bool handoff = GripHand.HasValue;
                GripHand = hand;
                // Canon + poignée : l'arme suit les deux mains ; seule la prise libre garde son point d'ancrage.
                if (!FreeHand.HasValue) Anchor = null;
                return handoff ? GrabResult.HandoffGrip : GrabResult.TookGrip;
            }
            if (barrelOk)
            {
                BarrelHand = hand;
                if (!FreeHand.HasValue) Anchor = null; // avec la crosse tenue, la prise libre garde son ancre
                return GrabResult.TookBarrel;
            }
            if (bodySurfaceDist <= ContactTolerance && !FreeHand.HasValue)
            {
                FreeHand = hand;
                Anchor = anchor;
                return GrabResult.TookFree;
            }
            return GrabResult.None;
        }

        /// <summary>Nouvelle ancre de la main de soutien (la poignée vient d'être lâchée : l'arme reste où elle est).</summary>
        public void SetAnchor(Pose anchor)
        {
            if (SupportHand.HasValue) Anchor = anchor;
        }

        public ReleaseResult Release(HandSide hand)
        {
            if (GripHand == hand)
            {
                GripHand = null;
                if (SupportHand.HasValue) return ReleaseResult.ReleasedGrip;
                Clear();
                return ReleaseResult.ReturnedToInventory;
            }
            if (BarrelHand == hand)
            {
                BarrelHand = null;
                if (!FreeHand.HasValue) Anchor = null;
                if (IsHeld) return ReleaseResult.ReleasedBarrel;
                Clear();
                return ReleaseResult.ReturnedToInventory;
            }
            if (FreeHand == hand)
            {
                FreeHand = null;
                Anchor = null; // ancre de la main lâchée ; le canon qui reste en reprend une (WeaponRig)
                if (IsHeld) return ReleaseResult.ReleasedFree;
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
            FreeHand = null;
            Anchor = null;
        }

        // ---------- Ancre ----------

        /// <summary>Ancre = pose de l'arme dans le repère de prise : <c>Inverse(handFrame) * weapon</c>.</summary>
        public static Pose AnchorFrom(Pose handFrame, Pose weapon)
        {
            var inv = Quaternion.Inverse(handFrame.rotation);
            return new Pose(inv * (weapon.position - handFrame.position), inv * weapon.rotation);
        }

        /// <summary>Pose de l'arme portée par cette main : <c>handFrame * anchor</c>.</summary>
        public static Pose Carry(Pose handFrame, Pose anchor) =>
            new Pose(handFrame.position + handFrame.rotation * anchor.position, handFrame.rotation * anchor.rotation);

        /// <summary>Position du repère de prise de la main dans le repère de l'arme (là où elle a attrapé).</summary>
        public static Vector3 HandPointInWeapon(Pose anchor) => Quaternion.Inverse(anchor.rotation) * -anchor.position;
    }
}
