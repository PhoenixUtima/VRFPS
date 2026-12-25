using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Desktop
{
    /// <summary>Meubles à la souris ou au doigt : touche d'une main tenue, elle s'y accroche et il suit le corps ; un appui court le renverse ou le relève.</summary>
    public partial class DesktopPlayer
    {
        /// <summary>Portée d'un bras qui pousse (m).</summary>
        const float PushReach = 1.9f;
        /// <summary>Une main pousse un meuble : la souris tourne la tête, pas le bras.</summary>
        public bool Pushing { get; private set; }

        int AimedFurniture(out Vector3 point) => FurnitureMover.Aimed(Eye.position, Eye.rotation * Vector3.forward, PushReach, out point);

        /// <summary>Pousse tant que la touche est tenue. La seconde main peut s'y ajouter : à deux, le meuble tourne avec elles.</summary>
        IEnumerator Push(HandSide hand)
        {
            var other = Other(hand);
            Pushing = true;
            yield return Clutch(hand);
            while (Wants(hand) && FurnitureMover.Holds(hand))
            {
                if (Wants(other) && !FurnitureMover.Holds(other) && !HoldsAnything(other)) yield return Clutch(other);
                else if (!Wants(other) && FurnitureMover.Holds(other)) { _pad.SetGrip(other, false); Rest(other); }
                yield return null;
            }
            foreach (var h in Hands) if (_loadout.HandFree(h)) _pad.SetGrip(h, false);
            yield return null;
            Pushing = false;
            foreach (var h in Hands) if (_loadout.HandFree(h)) Rest(h);
            if (MainItem.HasValue) yield return Support();
        }

        bool Wants(HandSide h) => Arms[(int)h].HasValue && !_frozen;

        /// <summary>La main va au meuble regardé, se ferme dessus, et reste à la même place devant le corps.</summary>
        IEnumerator Clutch(HandSide h)
        {
            if (AimedFurniture(out var point) < 0) yield break;
            if (_loadout.Held.GrippedBy(h) == null && !_loadout.HandFree(h)) { _pad.SetGrip(h, false); yield return null; } // il lâche le garde-main
            if (HoldsAnything(h)) yield break;
            yield return MoveHand(h, () => new Pose(point, Upright(h, Eye.rotation)), 0.15f);
            Pose Body() => new Pose(_rigRoot.position, Quaternion.Euler(0f, Eye.rotation.eulerAngles.y, 0f));
            var body = Body();
            var turn = Quaternion.Inverse(body.rotation);
            var held = new Pose(turn * (point - body.position), turn * Upright(h, Eye.rotation));
            SetGoal(h, () => { var b = Body(); return new Pose(b.position + b.rotation * held.position, b.rotation * held.rotation); }, 0f);
            yield return null;
            _pad.SetGrip(h, true);
            yield return null;
            if (!FurnitureMover.Holds(h)) _pad.SetGrip(h, false);
        }

        /// <summary>Appui court : une main sur le meuble, et il bascule devant soi ; couché, il se relève.</summary>
        IEnumerator Topple(HandSide h, int index, Vector3 point)
        {
            if (MainItem.HasValue) DropSupport();
            yield return MoveHand(h, () => new Pose(point, Upright(h, Eye.rotation)), 0.15f);
            if (!FurnitureMover.Tip(index, Vector3.ProjectOnPlane(Eye.rotation * Vector3.forward, Vector3.up))) Say(FurnitureMoves.Tips(City.Current.Furnishing.Get(index).Kind) ? "Pas la place" : "Trop lourd à renverser");
            yield return new WaitForSeconds(0.25f);
            if (MainItem.HasValue) yield return Support();
        }
    }
}
