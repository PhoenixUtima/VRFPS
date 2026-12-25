using System;
using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Garnir un chargeur à la souris ou au doigt, balle par balle, avec les mêmes prises qu'au casque : une main tient le chargeur devant soi,
    /// l'autre va dans la boîte posée là, en sort une cartouche, et la pousse dans le chargeur.
    /// </summary>
    public partial class DesktopPlayer
    {
        public bool Filling { get; private set; }
        public void StopFilling() => _stopFilling = true;
        bool _stopFilling;
        int _box = -1;
        LooseRounds _loose;
        /// <summary>Main qui tient le chargeur : la main faible ; l'autre prend les cartouches.</summary>
        HandSide FillHand => _holsters && _holsters.LeftHanded ? HandSide.Right : HandSide.Left;

        /// <summary>Chargeur tenu devant soi (repère des yeux, x du côté de sa main).</summary>
        static readonly Vector3 FillMag = new Vector3(0.10f, -0.13f, 0.38f);

        /// <summary>Une cartouche est entre les doigts.</summary>
        public bool RoundHeld => Filling && _loose && _loose.Holds(Other(FillHand));

        /// <summary>« 12 / 30 » du chargeur tenu, et ce qui reste dans la boîte.</summary>
        public string FillLine => Filling && _chest.CarriedMag(FillHand) is MagazineState m
            ? $"{WeaponCatalog.MagazineName(m.Type)}   {m.Rounds} / {m.Capacity}" + (LootDirector.Box(_box) is (Bounds _, AmmoType _, int left) ? $"      boîte : {left}" : "") : null;

        /// <summary>La boîte à l'écran, assez grande pour la souris ou un doigt.</summary>
        public Rect? BoxRect() => Filling && LootDirector.Box(_box) is (Bounds b, AmmoType _, int _) ? Grown(BoundsRect(b)) : null;
        /// <summary>Haut du chargeur tenu, à l'écran.</summary>
        public Rect? MagazineRect() => Filling && _chest.HandMagView(FillHand) is MagazineView v && v ? Grown(PointRect(v.transform.position)) : null;

        Rect? BoundsRect(Bounds b)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var p = Cam.WorldToScreenPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (p.z <= 0f) return null;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return new Rect(min.x, Cam.pixelHeight - max.y, max.x - min.x, max.y - min.y);
        }

        /// <summary>Encore devant la boîte, et il y reste des cartouches (ou celle qu'on tient).</summary>
        bool FillGoing => !_stopFilling && !_frozen && (LootDirector.Box(_box) is (Bounds b, AmmoType _, int _) ? (b.center - Eye.position).magnitude < LootDirector.BoxReach + 0.3f : RoundHeld);

        /// <summary>Sorte de chargeur à garnir avec ces cartouches : le plus avancé d'abord ; null s'ils sont pleins.</summary>
        AmmoType? NextToFill(AmmoType round)
        {
            MagazineState best = null;
            foreach (AmmoType t in Enum.GetValues(typeof(AmmoType)))
                if (WeaponCatalog.RoundOf(t) == round && _mags.Mirror.ToFill(t) is MagazineState m && (best == null || m.Rounds * best.Capacity > best.Rounds * m.Capacity)) best = m;
            return best?.Type;
        }

        IEnumerator FillView(int box)
        {
            if (!(LootDirector.Box(box) is (Bounds _, AmmoType round, int _))) yield break;
            if (NextToFill(round) == null) { Say("Aucun chargeur à garnir"); yield break; }
            // Il faut les deux mains : l'arme retourne à son étui, et en ressort ensuite.
            WeaponLocation? back = null;
            for (int i = 0; i < 2 && MainItem is ItemId item; i++)
            {
                yield return Stow();
                if (_loadout.Held.Holds(item)) yield break; // aucun étui libre : dit à l'écran
                if (back == null && _loadout.Inventory.Contains(item) && WeaponInventory.IsHolster(_loadout.Inventory.Location(item))) back = _loadout.Inventory.Location(item);
            }
            var magHand = FillHand;
            var hand = Other(magHand);
            if (HoldsAnything(magHand) || HoldsAnything(hand)) { Say("Main prise"); yield break; }
            _box = box;
            _stopFilling = false;
            Filling = true;
            WaitBelow(hand);
            while (FillGoing && NextToFill(round) is AmmoType type)
            {
                yield return MoveHand(magHand, () => OnBody(PouchPoint(type)), 0.15f);
                _pad.SetGrip(magHand, true);
                yield return Until(() => _chest.HandMagView(magHand), 0.5f);
                yield return null;
                var view = _chest.HandMagView(magHand);
                if (!view) { _pad.SetGrip(magHand, false); Say("Le chargeur ne vient pas"); break; }
                SetGoal(magHand, HoldMagazine(magHand, view), 0.2f);
                bool was = true;
                while (FillGoing && _chest.CarriedMag(magHand) is MagazineState m && m.Rounds < m.Capacity)
                {
                    bool pressed = PointerHeld && !was;
                    was = PointerHeld;
                    if (pressed && BoxRect() is Rect r && r.Contains(Pointer)) { yield return OneRound(hand, magHand, m); was = true; }
                    else yield return null;
                }
                yield return MoveHand(magHand, () => OnBody(PouchPoint(type)), 0.2f);
                _pad.SetGrip(magHand, false);
                yield return Until(() => !_chest.Carries(magHand) && _mags.Mirror.InHand(magHand) == null, 0.6f);
            }
            foreach (var h in Hands) _pad.SetGrip(h, false);
            bool all = !_stopFilling && NextToFill(round) == null;
            Filling = false;
            if (all) Say("Chargeurs pleins");
            foreach (var h in Hands) Rest(h);
            if (back is WeaponLocation l && !_frozen) yield return DrawOrStow(l);
        }

        /// <summary>Une cartouche : la main va dans la boîte, suit la souris, et pousse la balle dans le chargeur si on la lâche dessus.</summary>
        IEnumerator OneRound(HandSide hand, HandSide magHand, MagazineState mag)
        {
            if (!(LootDirector.Box(_box) is (Bounds b, AmmoType _, int _))) yield break;
            int before = mag.Rounds;
            yield return MoveHand(hand, () => new Pose(b.center + Vector3.up * 0.02f, Upright(hand, Eye.rotation)), 0.16f);
            _pad.SetGrip(hand, true);
            yield return Until(() => _loose.Holds(hand), 0.4f);
            if (!_loose.Holds(hand)) { _pad.SetGrip(hand, false); WaitBelow(hand); yield break; }
            Vector3 Top() => _chest.HandMagView(magHand) is MagazineView v && v ? v.transform.position : Eye.position + Eye.rotation * FillMag;
            // En avant du chargeur : la balle n'y entre pas en passant, seulement lâchée dessus.
            Vector3 Under()
            {
                var eye = Eye;
                float depth = Mathf.Max(0.2f, Vector3.Dot(Top() - eye.position, eye.rotation * Vector3.forward) - 0.1f);
                // Le bout des doigts sous la souris, la paume à côté : on voit le chargeur.
                float aside = hand == HandSide.Right ? 0.055f : -0.055f;
                return Cam.ScreenToWorldPoint(new Vector3(Pointer.x, Cam.pixelHeight - Pointer.y, depth)) + eye.rotation * new Vector3(aside, -0.05f, 0f);
            }
            SetGoal(hand, () => new Pose(Under(), Upright(hand, Eye.rotation)), 0.1f);
            while (FillGoing && PointerHeld && _loose.Holds(hand)) yield return null;
            if (_loose.Holds(hand) && OverMagazine())
            {
                yield return MoveHand(hand, () => new Pose(Top(), Upright(hand, Eye.rotation)), 0.12f);
                yield return Until(() => !_loose.Holds(hand), 0.4f);
                yield return Until(() => !(_chest.CarriedMag(magHand) is MagazineState now) || now.Rounds > before, 0.5f);
            }
            _pad.SetGrip(hand, false); // à côté : elle tombe, et se ramasse
            yield return null;
            WaitBelow(hand);
        }

        bool OverMagazine() => MagazineRect() is Rect r && r.Contains(Pointer);

        /// <summary>Main qui tient le chargeur debout devant soi, son ouverture vers le haut, un peu tournée.</summary>
        Func<Pose> HoldMagazine(HandSide h, MagazineView mag)
        {
            var hand = _avatar.Hand(h);
            var rel = new Pose(Quaternion.Inverse(hand.rotation) * (mag.transform.position - hand.position), Quaternion.Inverse(hand.rotation) * mag.transform.rotation);
            var at = FillMag;
            if (h == HandSide.Left) at.x = -at.x;
            return () =>
            {
                var eye = Eye;
                var rot = eye.rotation * Quaternion.Euler(-18f, h == HandSide.Left ? 60f : -60f, 0f) * Quaternion.Inverse(rel.rotation);
                return new Pose(eye.position + eye.rotation * at - rot * rel.position, rot);
            };
        }
    }
}
